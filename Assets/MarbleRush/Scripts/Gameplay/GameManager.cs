using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MarbleRush
{
    public enum GameState { Title, Scanning, Placing, Building, Playing, Result }

    public struct RunResult
    {
        public bool Success;
        public string Reason;
        public int Stars;
        public int Score;
        public int Coins, CoinsTotal;
        public int PiecesUsed, ParPieces;
        public int RealHits;
        public float Time;
        public bool HasNext;
    }

    /// <summary>
    /// Game flow from the Phase I diagram: scan table -> place playfield -> build track ->
    /// play (simulate) -> result and score -> retry / next level.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public ARServices AR;
        public BuildController Build;
        public GestureInput Gestures;
        public UIManager UI;
        public ObstacleScanner Scanner;

        public GameState State { get; private set; } = GameState.Title;
        public Playfield Field { get; private set; }
        public LevelDef Level { get; private set; }
        public int LevelIndex { get; private set; }
        public int Score { get; private set; }
        public int CoinsCollected { get; private set; }
        public int RealHits { get; private set; }
        public float RunTime { get; private set; }

        /// <summary>When true the title screen and AR placement are skipped (automated tests).</summary>
        public bool AutoTest { get; set; }

        Reticle m_Reticle;
        ARAnchor m_Anchor;
        ARPlane m_PlacementPlane;
        float m_StuckTimer;
        float m_LastRealToast;
        bool m_GoalReached;
        bool m_ResultShown;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Physics.gravity = new Vector3(0f, -GameConfig.Gravity, 0f);
            Time.fixedDeltaTime = GameConfig.FixedTimeStep;
            Physics.defaultContactOffset = GameConfig.ContactOffset;
            Physics.bounceThreshold = GameConfig.BounceThreshold;
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 2.5f;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start()
        {
            m_Reticle = Reticle.Create();
            Gestures.Tap += OnTap;
            Gestures.Drag += OnDrag;
            Gestures.DragBegin += OnDragBegin;
            Gestures.Twist += OnTwist;
            Gestures.Pinch += OnPinch;
            Build.Message += msg => UI?.Flash(msg);
            Build.Changed += RefreshBuildUI;
            AR.SetOcclusion(PlayerPrefs.GetInt("mr_occlusion", 1) == 1);
            RealObstacle.ShowFill = PlayerPrefs.GetInt("mr_fill", 1) == 1;
            if (!AutoTest) EnterTitle();
        }

        // ================================================================== state transitions

        public void EnterTitle()
        {
            Build.Active = false;
            Build.ClearAll();
            if (Field != null) { Field.Marble.Freeze(); Field.ResetLevelState(); }
            State = GameState.Title;
            UI?.ShowTitle(true);
            UI?.ApplyState(this);
        }

        public void StartLevel(int index)
        {
            LevelIndex = Mathf.Clamp(index, 0, LevelData.Levels.Count - 1);
            Level = LevelData.Levels[LevelIndex];
            UI?.ShowTitle(false);
            AudioManager.Play(Sfx.Click);
            if (Field == null)
            {
                State = GameState.Scanning;
                AR.SetPlanesVisible(true);
                AR.SetPlaneDetection(true);
                UI?.ApplyState(this);
                return;
            }
            LoadLevelIntoField(clearPieces: true);
            EnterBuilding();
        }

        void LoadLevelIntoField(bool clearPieces)
        {
            if (clearPieces) Field.ClearPieces();
            Field.BuildLevel(Level);
            Score = 0;
            CoinsCollected = 0;
            RealHits = 0;
            RunTime = 0f;
        }

        void PlacePlayfield(Pose pose, ARPlane plane)
        {
            m_PlacementPlane = plane;
            Field = Playfield.Create();
            // Face the player: local +z points away from the camera, so the start is on the left.
            var fwd = Vector3.ProjectOnPlane(pose.position - AR.Cam.transform.position, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            Field.transform.SetPositionAndRotation(pose.position, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            Field.SetScale(1f);
            Field.BuildLevel(Level);
            Tween.PopIn(Field.transform, 0.35f);
            AudioManager.Play(Sfx.Pop);
            Haptics.Light();
            Fx.Ring(pose.position, new Color(0.6f, 0.85f, 1f), 0.15f);
            State = GameState.Placing;
            m_Reticle.Hide();
            UI?.ApplyState(this);
        }

        /// <summary>Confirms the playfield pose and anchors it to the real table.</summary>
        public void ConfirmPlacement()
        {
            if (State != GameState.Placing || Field == null) return;
            var pose = new Pose(Field.transform.position, Field.transform.rotation);
            m_Anchor = AR.CreateAnchor(pose, m_PlacementPlane);
            if (m_Anchor != null) Field.transform.SetParent(m_Anchor.transform, true);
            AR.SetPlanesVisible(false);
            AudioManager.Play(Sfx.Placed);
            Haptics.Medium();
            LoadLevelIntoField(clearPieces: false);
            EnterBuilding();
        }

        /// <summary>Re-anchoring (risk mitigation for drift): lets the player move the playfield again.</summary>
        public void ReAnchor()
        {
            if (Field == null) return;
            if (State == GameState.Playing) StopRun();
            Build.Active = false;
            Build.ClearAll();
            Field.transform.SetParent(null, true);
            if (m_Anchor != null) Destroy(m_Anchor.gameObject);
            m_Anchor = null;
            AR.SetPlanesVisible(true);
            AR.SetPlaneDetection(true);
            State = GameState.Placing;
            UI?.ShowTitle(false);
            UI?.ApplyState(this);
        }

        void EnterBuilding()
        {
            State = GameState.Building;
            m_GoalReached = false;
            m_ResultShown = false;
            Field.SetGridVisible(true);
            Field.ResetLevelState();
            Build.Active = true;
            UI?.HideResult();
            UI?.ApplyState(this);
            UI?.SetHint(BuildHint());
            RefreshBuildUI();
        }

        string BuildHint()
        {
            if (Level.RequiresObstacle && Field.ObstacleCount() == 0)
                return "Place a real object (mug, book) on the table in the marble's path, then tap Scan Object or Add Box.";
            return Level.BuildHint;
        }

        public void Play()
        {
            if (State != GameState.Building) return;
            if (Level.RequiresObstacle && Field.ObstacleCount() == 0)
            {
                UI?.Flash("Register a real object first: put a mug on the table and tap Scan Object.");
                AudioManager.Play(Sfx.Fail, 0.4f, 1.6f);
                return;
            }
            Build.Active = false;
            Build.ClearAll();
            Field.ResetLevelState();
            Field.SetGridVisible(true, 0.15f);
            Score = 0;
            CoinsCollected = 0;
            RealHits = 0;
            RunTime = 0f;
            m_StuckTimer = 0f;
            m_GoalReached = false;
            m_ResultShown = false;
            State = GameState.Playing;
            Field.Marble.Launch(Field.LaunchVelocityWorld);
            AudioManager.Play(Sfx.Launch);
            Haptics.Light();
            UI?.ApplyState(this);
            UI?.SetHint("Go!");
        }

        public void StopRun()
        {
            if (State != GameState.Playing) return;
            Field.Marble.Freeze();
            EnterBuilding();
        }

        public void Retry()
        {
            if (Field == null) return;
            AudioManager.Play(Sfx.Click);
            EnterBuilding();
        }

        public void NextLevel()
        {
            if (LevelIndex + 1 >= LevelData.Levels.Count) { EnterTitle(); return; }
            LevelIndex++;
            Level = LevelData.Levels[LevelIndex];
            AudioManager.Play(Sfx.Click);
            LoadLevelIntoField(clearPieces: true);
            EnterBuilding();
        }

        public void RestartLevel()
        {
            if (Field == null) return;
            Build.ClearAll();
            LoadLevelIntoField(clearPieces: true);
            EnterBuilding();
        }

        // ================================================================== obstacle registration

        public void ScanObstacle()
        {
            if (State != GameState.Building || Scanner.Scanning) return;
            if (!AR.DepthAvailable)
            {
                UI?.Flash("Depth is not available on this device - use Add Box around the real object.");
                return;
            }
            Build.CancelPending();
            var replace = Build.Selected as RealObstacle;
            UI?.SetHint("Scanning... keep the real object under the reticle.");
            AudioManager.Play(Sfx.Click);
            Scanner.Scan(Field, (ok, pos, yaw, size) =>
            {
                if (!ok)
                {
                    UI?.Flash("No object found under the reticle. Aim at the object or use Add Box.");
                    AudioManager.Play(Sfx.Fail, 0.4f, 1.6f);
                    UI?.SetHint(BuildHint());
                    return;
                }
                if (replace != null) { Build.Select(null); Destroy(replace.gameObject); }
                var o = RealObstacle.Create(Field, pos, yaw, size, true);
                Tween.PopIn(o.transform, 0.3f);
                AudioManager.Play(Sfx.Pop);
                Haptics.Medium();
                Build.AdoptObstacle(o);
                OnObstacleRegistered(o);
            });
        }

        public void OnObstacleRegistered(RealObstacle o)
        {
            UI?.Toast("Real object registered", o.transform.position + Vector3.up * o.Size.y * Field.Scale);
            UI?.SetHint(BuildHint());
            RefreshBuildUI();
        }

        // ================================================================== gameplay events

        public void OnCoin(Coin c)
        {
            CoinsCollected++;
            Score += GameConfig.CoinScore;
            UI?.Toast("+" + GameConfig.CoinScore, c.transform.position);
        }

        public void OnRealObjectHit(Vector3 point)
        {
            if (State != GameState.Playing) return;
            if (RealHits < 3) { RealHits++; Score += GameConfig.RealHitScore; }
            if (Time.time - m_LastRealToast > 0.6f)
            {
                m_LastRealToast = Time.time;
                UI?.Toast("Real hit! +" + GameConfig.RealHitScore, point);
            }
        }

        public void OnBumperHit(Vector3 point) => UI?.Toast("Boing!", point);
        public void OnBoost() { }
        public void OnSwitch() => UI?.Toast("Gate open!", Field.Gate != null ? Field.Gate.Door.position : Field.transform.position);

        public void OnGoalReached(Vector3 pos)
        {
            if (State != GameState.Playing || m_GoalReached) return;
            m_GoalReached = true;
            AudioManager.Play(Sfx.Fanfare);
            Haptics.Strong();
            Fx.Confetti(pos);
            Fx.Ring(pos, GameConfig.GoalColor, 0.06f * Field.Scale);
            UI?.SetHint("Goal!");
            Tween.Delay(1.1f, () => { if (this != null) Finish(true, "Goal reached!"); });
        }

        void Update()
        {
            switch (State)
            {
                case GameState.Title:
                    UpdateScanReticle(showOnly: true);
                    break;
                case GameState.Scanning:
                    UpdateScanReticle(showOnly: false);
                    break;
                case GameState.Placing:
                    UI?.SetHint("Drag to move, pinch to resize, twist to rotate the playfield. Then tap Start Building.");
                    break;
                case GameState.Building:
                    UpdateBuildReticle();
                    break;
                case GameState.Playing:
                    m_Reticle.Hide();
                    UpdateRun();
                    break;
                case GameState.Result:
                    m_Reticle.Hide();
                    break;
            }
            UI?.UpdateHud(this);
        }

        void UpdateScanReticle(bool showOnly)
        {
            if (!AR.Ready)
            {
                m_Reticle.Hide();
                if (!showOnly) UI?.SetHint(AR.Status);
                return;
            }
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (Field == null && AR.RaycastPlane(center, out var pose, out _))
            {
                m_Reticle.Show(pose.position, pose.up, 1f, Color.white);
                if (!showOnly) UI?.SetHint("Tap on the grid to place the playfield.");
            }
            else
            {
                m_Reticle.Hide();
                if (!showOnly) UI?.SetHint(AR.Fallback ? "Click on the table to place the playfield." : "Move the phone slowly to scan the table.");
            }
        }

        void UpdateBuildReticle()
        {
            if (Build.PendingNew != null || Field == null) { m_Reticle.Hide(); return; }
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (Field.RaycastTable(AR.Cam.ScreenPointToRay(center), out var local) && Field.InsideBounds(local, 0.05f))
                m_Reticle.Show(Field.ToWorld(local), Field.transform.up, Field.Scale * 0.6f, new Color(1f, 1f, 1f, 0.7f));
            else m_Reticle.Hide();
        }

        void UpdateRun()
        {
            if (m_GoalReached) return;
            RunTime += Time.deltaTime;
            var marble = Field.Marble;
            var local = Field.ToLocal(marble.transform.position);
            if (local.y < -GameConfig.FallDepth)
            {
                Finish(false, "The marble fell off the table.");
                return;
            }
            float speed = marble.Body.linearVelocity.magnitude / Field.Scale;
            if (speed < GameConfig.StuckSpeed && RunTime > 0.6f) m_StuckTimer += Time.deltaTime;
            else m_StuckTimer = 0f;
            if (m_StuckTimer > GameConfig.StuckTime)
            {
                Finish(false, "The marble stopped before the goal.");
                return;
            }
            if (RunTime > GameConfig.MaxRunTime) Finish(false, "Time is up.");
        }

        void Finish(bool success, string reason)
        {
            if (m_ResultShown || State != GameState.Playing) return;
            m_ResultShown = true;
            State = GameState.Result;
            int pieces = Build.PiecesUsed;
            var r = new RunResult
            {
                Success = success,
                Reason = reason,
                Coins = CoinsCollected,
                CoinsTotal = Field.Coins.Count,
                PiecesUsed = pieces,
                ParPieces = Level.ParPieces,
                RealHits = RealHits,
                Time = RunTime,
                HasNext = LevelIndex + 1 < LevelData.Levels.Count,
            };
            if (success)
            {
                r.Stars = 1 + (CoinsCollected >= Field.Coins.Count ? 1 : 0) + (pieces <= Level.ParPieces ? 1 : 0);
                Score += GameConfig.GoalScore + Mathf.Max(0, Level.PieceBudget - pieces) * GameConfig.SparePieceScore;
                string key = "mr_stars_" + LevelIndex;
                if (r.Stars > PlayerPrefs.GetInt(key, 0)) PlayerPrefs.SetInt(key, r.Stars);
            }
            else
            {
                Field.Marble.Freeze();
                AudioManager.Play(Sfx.Fail);
                Haptics.Medium();
            }
            r.Score = Score;
            LastResult = r;
            UI?.ApplyState(this);
            UI?.ShowResult(r);
        }

        public RunResult LastResult { get; private set; }

        // ================================================================== placement gestures

        void OnTap(Vector2 screen)
        {
            if (State == GameState.Scanning && AR.Ready)
            {
                if (AR.RaycastPlane(screen, out var pose, out var plane) ||
                    AR.RaycastPlane(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out pose, out plane))
                    PlacePlayfield(pose, plane);
            }
        }

        Vector3 m_DragOffset;

        void OnDragBegin(Vector2 screen)
        {
            if (State != GameState.Placing || Field == null) return;
            m_DragOffset = Vector3.zero;
            if (RaycastForField(screen, out var p)) m_DragOffset = Field.transform.position - p;
        }

        void OnDrag(Vector2 screen)
        {
            if (State != GameState.Placing || Field == null) return;
            if (RaycastForField(screen, out var p))
                Field.transform.position = p + m_DragOffset;
        }

        bool RaycastForField(Vector2 screen, out Vector3 world)
        {
            if (AR.RaycastPlane(screen, out var pose, out var plane))
            {
                world = pose.position;
                if (plane != null) m_PlacementPlane = plane;
                return true;
            }
            var ray = AR.Cam.ScreenPointToRay(screen);
            var pl = new Plane(Vector3.up, Field.transform.position);
            if (pl.Raycast(ray, out float e)) { world = ray.GetPoint(e); return true; }
            world = default;
            return false;
        }

        void OnTwist(float degrees)
        {
            if (State != GameState.Placing || Field == null) return;
            Field.transform.Rotate(0f, -degrees, 0f, Space.World);
        }

        void OnPinch(float ratio)
        {
            if (State != GameState.Placing || Field == null) return;
            Field.SetScale(Field.Scale * ratio);
        }

        // ================================================================== UI helpers

        void RefreshBuildUI()
        {
            UI?.RefreshBuild(this);
        }

        // ================================================================== automation hooks (play mode tests)

        public void DebugPlaceField(Vector3 position, Quaternion rotation, int level)
        {
            LevelIndex = level;
            Level = LevelData.Levels[level];
            if (Field == null) Field = Playfield.Create();
            Field.transform.SetPositionAndRotation(position, rotation);
            Field.SetScale(1f);
            LoadLevelIntoField(clearPieces: true);
            Field.ClearObstacles();
            EnterBuilding();
        }

        public Piece DebugAddPiece(PieceType type, Vector2 local, float yaw)
        {
            var p = Piece.Create(type, Field);
            p.SetGhost(true, true);
            Build.ApplyPose(p, local, yaw, keepSnap: false);
            p.SetGhost(false, true);
            RefreshBuildUI();
            return p;
        }

        public RealObstacle DebugAddObstacle(Vector2 local, float yaw, Vector3 size)
        {
            var o = RealObstacle.Create(Field, local, yaw, size, false);
            RefreshBuildUI();
            return o;
        }
    }
}
