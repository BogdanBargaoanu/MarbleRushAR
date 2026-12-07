using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Root of all virtual content. Anchored once on the detected table plane; every
    /// piece, obstacle and the marble are children so they share the anchor (limits drift).
    /// </summary>
    public class Playfield : MonoBehaviour
    {
        public Transform ContentRoot { get; private set; }
        public Transform PiecesRoot { get; private set; }
        public Transform ObstaclesRoot { get; private set; }
        public Marble Marble { get; private set; }

        public LevelDef Level { get; private set; }
        public Transform StartPlatform { get; private set; }
        public Vector3 MarbleSpawnLocal { get; private set; }
        public SocketRef StartExit { get; private set; }
        public Transform GoalTransform { get; private set; }
        public readonly List<Coin> Coins = new List<Coin>();
        public GateSwitch Switch { get; private set; }
        public Gate Gate { get; private set; }

        public float Scale => transform.localScale.x;

        GameObject m_Grid;
        LineRenderer m_Border;

        public static Playfield Create()
        {
            var go = new GameObject("Playfield");
            var pf = go.AddComponent<Playfield>();
            pf.Init();
            return pf;
        }

        void Init()
        {
            var a = GameAssets.I;
            ContentRoot = Shapes.Empty(transform, "Level").transform;
            PiecesRoot = Shapes.Empty(transform, "Pieces").transform;
            ObstaclesRoot = Shapes.Empty(transform, "RealObstacles").transform;

            float w = GameConfig.PlayfieldWidth, d = GameConfig.PlayfieldDepth;

            // Physical table surface inside the playfield (the real table, made solid for the marble).
            var ground = Shapes.Empty(transform, "TableCollider", new Vector3(0f, -0.01f, 0f));
            var gc = ground.AddComponent<BoxCollider>();
            gc.size = new Vector3(w + 0.05f, 0.02f, d + 0.05f);
            gc.sharedMaterial = a.GroundPhysics;
            ground.AddComponent<TableSurface>();

            // Transparent quad that only darkens where virtual objects cast shadows on the real table.
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name = "ShadowCatcher";
            Object.DestroyImmediate(shadow.GetComponent<Collider>());
            shadow.transform.SetParent(transform, false);
            shadow.transform.localPosition = new Vector3(0f, 0.0005f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(w + 0.3f, d + 0.3f, 1f);
            var sr = shadow.GetComponent<MeshRenderer>();
            sr.sharedMaterial = a.ShadowCatcher;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = true;

            // Faint build grid (sketch element C) and the playfield border.
            m_Grid = GameObject.CreatePrimitive(PrimitiveType.Quad);
            m_Grid.name = "BuildGrid";
            Object.DestroyImmediate(m_Grid.GetComponent<Collider>());
            m_Grid.transform.SetParent(transform, false);
            m_Grid.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            m_Grid.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            m_Grid.transform.localScale = new Vector3(w, d, 1f);
            var gr = m_Grid.GetComponent<MeshRenderer>();
            gr.material = new Material(a.Grid);
            gr.material.SetColor("_Color", new Color(0.55f, 0.8f, 1f, 0.35f));
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gr.receiveShadows = false;

            var borderGo = Shapes.Empty(transform, "Border", new Vector3(0f, 0.0015f, 0f));
            m_Border = borderGo.AddComponent<LineRenderer>();
            m_Border.useWorldSpace = false;
            m_Border.loop = true;
            m_Border.sharedMaterial = a.Line;
            m_Border.startColor = m_Border.endColor = new Color(0.6f, 0.85f, 1f, 0.9f);
            m_Border.widthMultiplier = 0.0025f;
            m_Border.alignment = LineAlignment.TransformZ;
            borderGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            m_Border.positionCount = 4;
            m_Border.SetPositions(new[]
            {
                new Vector3(-w / 2, -d / 2, 0), new Vector3(w / 2, -d / 2, 0), new Vector3(w / 2, d / 2, 0), new Vector3(-w / 2, d / 2, 0)
            });
            m_Border.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Marble = Marble.Create(transform);
            Marble.gameObject.SetActive(false);
        }

        public void SetScale(float s)
        {
            s = Mathf.Clamp(s, GameConfig.MinPlayfieldScale, GameConfig.MaxPlayfieldScale);
            transform.localScale = Vector3.one * s;
            Fx.Scale = s;
            m_Border.widthMultiplier = 0.0025f * s;
        }

        public void SetGridVisible(bool visible, float alpha = 0.35f)
        {
            m_Grid.SetActive(visible);
            if (visible) m_Grid.GetComponent<MeshRenderer>().material.SetColor("_Color", new Color(0.55f, 0.8f, 1f, alpha));
        }

        public Vector3 ToLocal(Vector3 world) => transform.InverseTransformPoint(world);
        public Vector3 ToWorld(Vector3 local) => transform.TransformPoint(local);

        /// <summary>Intersects a ray with the playfield's table plane, returning playfield-local coordinates.</summary>
        public bool RaycastTable(Ray ray, out Vector3 local)
        {
            var plane = new Plane(transform.up, transform.position);
            if (plane.Raycast(ray, out float enter))
            {
                local = ToLocal(ray.GetPoint(enter));
                local.y = 0f;
                return true;
            }
            local = default;
            return false;
        }

        public bool InsideBounds(Vector3 local, float margin = 0f)
        {
            return Mathf.Abs(local.x) <= GameConfig.PlayfieldWidth * 0.5f + margin &&
                   Mathf.Abs(local.z) <= GameConfig.PlayfieldDepth * 0.5f + margin;
        }

        public Vector3 MarbleSpawnWorld => ToWorld(MarbleSpawnLocal);

        public Vector3 LaunchVelocityWorld
        {
            get
            {
                var dir = transform.TransformDirection(Quaternion.Euler(0f, Level.StartYaw, 0f) * Vector3.forward);
                return dir.normalized * GameConfig.LaunchSpeed * Scale;
            }
        }

        // ------------------------------------------------------------------ level building

        public void BuildLevel(LevelDef level)
        {
            Level = level;
            foreach (Transform t in ContentRoot) Destroy(t.gameObject);
            Coins.Clear();
            Switch = null;
            Gate = null;
            var a = GameAssets.I;

            // Start platform: a tower with walls on three sides; the open side is the exit.
            float S = GameConfig.StartSize, H = GameConfig.StartHeight;
            var start = Shapes.Empty(ContentRoot, "StartPlatform", new Vector3(level.StartPos.x, 0f, level.StartPos.y));
            start.transform.localRotation = Quaternion.Euler(0f, level.StartYaw, 0f);
            StartPlatform = start.transform;
            Solid(Shapes.Box(start.transform, "Tower", new Vector3(0f, H * 0.5f, 0f), Quaternion.identity, new Vector3(S, H, S), a.Start, true, a.TrackPhysics));
            float wallH = 0.016f, wallT = 0.005f;
            Solid(Shapes.Box(start.transform, "WallBack", new Vector3(0f, H + wallH * 0.5f, -S * 0.5f + wallT * 0.5f), Quaternion.identity, new Vector3(S, wallH, wallT), a.Rail, true, a.TrackPhysics));
            for (int s = -1; s <= 1; s += 2)
                Solid(Shapes.Box(start.transform, "WallSide", new Vector3(s * (S * 0.5f - wallT * 0.5f), H + wallH * 0.5f, 0f), Quaternion.identity, new Vector3(wallT, wallH, S), a.Rail, true, a.TrackPhysics));
            Shapes.Box(start.transform, "Stripe", new Vector3(0f, H * 0.6f, S * 0.5f + 0.0005f), Quaternion.identity, new Vector3(S * 0.7f, 0.008f, 0.001f), a.BumperTop, false);
            MarbleSpawnLocal = start.transform.localPosition + start.transform.localRotation * new Vector3(0f, H + GameConfig.MarbleRadius + 0.0005f, -0.012f);
            StartExit = new SocketRef
            {
                Owner = null,
                LocalPos = start.transform.localPosition + start.transform.localRotation * new Vector3(0f, H, S * 0.5f),
                Yaw = level.StartYaw,
            };

            // Goal cup with flag.
            var goal = Shapes.Empty(ContentRoot, "GoalCup", new Vector3(level.GoalPos.x, 0f, level.GoalPos.y));
            GoalTransform = goal.transform;
            float R = GameConfig.GoalRadius;
            Shapes.Cylinder(goal.transform, "Cup", new Vector3(0f, 0.006f, 0f), R, 0.012f, a.Goal, false);
            var inner = Shapes.Cylinder(goal.transform, "Hole", new Vector3(0f, 0.0062f, 0f), R * 0.78f, 0.0122f, a.GoalInner, false);
            inner.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var flagRoot = Shapes.Empty(goal.transform, "FlagRoot", new Vector3(R * 0.95f, 0f, 0f));
            Shapes.Box(flagRoot.transform, "Pole", new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.003f, 0.1f, 0.003f), a.BumperTop, false);
            Shapes.Box(flagRoot.transform, "Flag", new Vector3(0.017f, 0.088f, 0f), Quaternion.identity, new Vector3(0.032f, 0.02f, 0.002f), a.Flag, false);
            var trigGo = Shapes.Empty(goal.transform, "GoalTrigger", new Vector3(0f, 0.03f, 0f));
            var cap = trigGo.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.radius = GameConfig.GoalCaptureRadius;
            cap.height = 0.07f;
            cap.direction = 1;
            trigGo.AddComponent<PlayfieldSolid>();
            var cup = trigGo.AddComponent<GoalCup>();
            cup.Flag = flagRoot.transform;

            // Coins
            foreach (var c in level.Coins)
            {
                var coinGo = Shapes.Empty(ContentRoot, "Coin", c);
                var sc = coinGo.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 0.016f;
                var vis = Shapes.Cylinder(coinGo.transform, "Visual", Vector3.zero, GameConfig.CoinRadius, 0.003f, a.Coin, false);
                vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var coin = coinGo.AddComponent<Coin>();
                coin.Visual = vis.transform;
                Coins.Add(coin);
            }

            if (level.HasGate) BuildGate(level, a);

            ResetMarble();
        }

        void BuildGate(LevelDef level, GameAssets a)
        {
            // Fence around the goal, open on the +z side and closed by a lift gate.
            float f = 0.055f, h = 0.03f, t = 0.006f;
            var fence = Shapes.Empty(ContentRoot, "Fence", new Vector3(level.GoalPos.x, 0f, level.GoalPos.y));
            for (int s = -1; s <= 1; s += 2)
                Solid(Shapes.Box(fence.transform, "FenceSide", new Vector3(s * f, h * 0.5f, 0f), Quaternion.identity, new Vector3(t, h, 2f * f + t), a.Fence, true, a.TrackPhysics));
            Solid(Shapes.Box(fence.transform, "FenceBack", new Vector3(0f, h * 0.5f, -f), Quaternion.identity, new Vector3(2f * f, h, t), a.Fence, true, a.TrackPhysics));
            for (int s = -1; s <= 1; s += 2)
                Solid(Shapes.Box(fence.transform, "GatePost", new Vector3(s * f, 0.035f, f), Quaternion.identity, new Vector3(0.009f, 0.07f, 0.009f), a.Gate, true, a.TrackPhysics));
            Shapes.Box(fence.transform, "GateBeam", new Vector3(0f, 0.072f, f), Quaternion.identity, new Vector3(2f * f + 0.009f, 0.006f, 0.009f), a.Gate, false);

            var gateGo = Shapes.Empty(fence.transform, "Gate", Vector3.zero);
            var door = Shapes.Box(gateGo.transform, "Door", new Vector3(0f, h * 0.5f, f), Quaternion.identity, new Vector3(2f * f - 0.009f, h, 0.004f), a.Gate, true, a.TrackPhysics);
            Solid(door);
            var gate = gateGo.AddComponent<Gate>();
            gate.Door = door.transform;
            gate.DoorCollider = door.GetComponent<Collider>();
            Gate = gate;

            // Switch
            var sw = Shapes.Empty(ContentRoot, "Switch", new Vector3(level.SwitchPos.x, 0f, level.SwitchPos.y));
            sw.transform.localRotation = Quaternion.Euler(0f, level.SwitchYaw, 0f);
            Shapes.Box(sw.transform, "Base", new Vector3(0f, 0.001f, 0f), Quaternion.identity, new Vector3(0.05f, 0.002f, 0.05f), a.Booster, false);
            var button = Shapes.Box(sw.transform, "Button", new Vector3(0f, 0.003f, 0f), Quaternion.identity, new Vector3(0.034f, 0.003f, 0.034f), a.Switch, false);
            var trig = Shapes.Empty(sw.transform, "SwitchTrigger", new Vector3(0f, 0.015f, 0f));
            var bc = trig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.05f, 0.03f, 0.05f);
            trig.AddComponent<PlayfieldSolid>();
            var gs = trig.AddComponent<GateSwitch>();
            gs.Button = button.transform;
            gs.Gate = gate;
            Switch = gs;
        }

        static void Solid(GameObject go) => go.AddComponent<PlayfieldSolid>();

        // ------------------------------------------------------------------ runtime state

        public void ResetMarble()
        {
            Marble.ResetTo(MarbleSpawnWorld, Scale);
        }

        public void ResetLevelState()
        {
            foreach (var c in Coins) c.ResetCoin();
            Switch?.ResetSwitch();
            Gate?.Close();
            ResetMarble();
        }

        public void ClearPieces()
        {
            foreach (Transform t in PiecesRoot) Destroy(t.gameObject);
        }

        public void ClearObstacles()
        {
            foreach (Transform t in ObstaclesRoot) Destroy(t.gameObject);
        }

        public List<Piece> Pieces()
        {
            var list = new List<Piece>();
            foreach (Transform t in PiecesRoot)
            {
                var p = t.GetComponent<Piece>();
                if (p != null && !p.IsGhost && t.gameObject.activeSelf) list.Add(p);
            }
            return list;
        }

        public int ObstacleCount()
        {
            int n = 0;
            foreach (Transform t in ObstaclesRoot)
            {
                var o = t.GetComponent<RealObstacle>();
                if (o != null && !o.IsGhost) n++;
            }
            return n;
        }

        /// <summary>All exit sockets a new piece could connect to (start platform + placed pieces).</summary>
        public List<SocketRef> ExitSockets(Piece except)
        {
            var list = new List<SocketRef> { StartExit };
            foreach (var p in Pieces())
            {
                if (p == except) continue;
                if (p.TryGetExitLocal(out var pos, out var yaw))
                    list.Add(new SocketRef { Owner = p, LocalPos = pos, Yaw = yaw });
            }
            return list;
        }
    }
}
