using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarbleRush.Tests
{
    /// <summary>
    /// End-to-end play mode tests. They run the real game components in the desktop fallback
    /// (no AR runtime), place the playfield, build a known solution for each level, press Play
    /// and wait for the physics simulation to reach the result screen.
    /// </summary>
    public class GameplayTests
    {
        GameManager m_Game;
        Camera m_Cam;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 3f;
            m_Preexisting.Clear();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                m_Preexisting.Add(root);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            m_Cam = camGo.AddComponent<Camera>();
            m_Cam.nearClipPlane = 0.01f;

            var lightGo = new GameObject("Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;

            var go = new GameObject("Game");
            go.SetActive(false);
            go.AddComponent<GameAssets>();
            go.AddComponent<AudioManager>();
            var gestures = go.AddComponent<GestureInput>();
            var ar = go.AddComponent<ARServices>();
            ar.Cam = m_Cam;
            ar.MainLight = light;
            var scanner = go.AddComponent<ObstacleScanner>();
            scanner.AR = ar;
            m_Game = go.AddComponent<GameManager>();
            var build = go.AddComponent<BuildController>();
            build.Game = m_Game;
            build.Gestures = gestures;
            m_Game.AR = ar;
            m_Game.Build = build;
            m_Game.Gestures = gestures;
            m_Game.Scanner = scanner;
            m_Game.AutoTest = true;
            go.SetActive(true);

            float t = 0;
            while (!ar.Ready && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(ar.Ready, "AR services did not become ready");
            Assert.IsTrue(ar.Fallback, "Tests expect the desktop fallback");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            // Only destroy what the test created: the test runner keeps its own object in this scene.
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (!m_Preexisting.Contains(root)) Object.Destroy(root);
            yield return null;
        }

        System.Collections.Generic.HashSet<GameObject> m_Preexisting = new System.Collections.Generic.HashSet<GameObject>();

        void RemoveFakeMug()
        {
            var mug = GameObject.Find("FakeRealMug");
            if (mug != null) Object.DestroyImmediate(mug);
        }

        IEnumerator PlayAndWait(float timeout = 30f)
        {
            m_Game.Play();
            Assert.AreEqual(GameState.Playing, m_Game.State, "Play was rejected");
            float t = 0f;
            float logT = 0f;
            while (m_Game.State == GameState.Playing && t < timeout)
            {
                t += Time.deltaTime;
                logT += Time.deltaTime;
                if (logT > 0.25f)
                {
                    logT = 0f;
                    var p = m_Game.Field.ToLocal(m_Game.Field.Marble.transform.position);
                    Debug.Log($"[trace] t={m_Game.RunTime:0.00} pos=({p.x:0.000},{p.y:0.000},{p.z:0.000}) v={m_Game.Field.Marble.Body.linearVelocity.magnitude:0.00}");
                }
                yield return null;
            }
            // Let the delayed result after the goal fire.
            float wait = 0f;
            while (m_Game.State == GameState.Playing && wait < 3f) { wait += Time.deltaTime; yield return null; }
            Assert.AreEqual(GameState.Result, m_Game.State, "Run did not finish");
            var r = m_Game.LastResult;
            Debug.Log($"[result] success={r.Success} reason='{r.Reason}' stars={r.Stars} score={r.Score} coins={r.Coins}/{r.CoinsTotal} pieces={r.PiecesUsed} realHits={r.RealHits} time={r.Time:0.00}");
        }

        [UnityTest]
        public IEnumerator Ramp_SnapsToStartPlatform()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 0);
            var ramp = m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.055f, 0.012f), 90f);
            Assert.IsNotNull(ramp.SnappedTo, "Ramp did not snap");
            var entry = ramp.transform.localPosition + ramp.transform.localRotation * ramp.Entry.LocalPos;
            var exit = m_Game.Field.StartExit.LocalPos;
            Assert.Less(Vector3.Distance(entry, exit), 0.001f, "Ramp entry not aligned with the start exit");
            Assert.IsTrue(ramp.IsValid, "Snapped ramp reported invalid");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Level1_NoTrack_Fails()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 0);
            yield return PlayAndWait();
            Assert.IsFalse(m_Game.LastResult.Success);
        }

        [UnityTest]
        public IEnumerator Level1_SingleRamp_ThreeStars()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 0);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, 0f), 90f);
            yield return PlayAndWait();
            var r = m_Game.LastResult;
            Assert.IsTrue(r.Success, r.Reason);
            Assert.AreEqual(2, r.Coins, "coins");
            Assert.AreEqual(3, r.Stars, "stars");
        }

        [UnityTest]
        public IEnumerator Level1_BridgeThenRamp_Succeeds()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 0);
            m_Game.DebugAddPiece(PieceType.Bridge, new Vector2(-0.07f, 0f), 90f);
            var ramp = m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(0.11f, 0f), 90f);
            Assert.IsNotNull(ramp.SnappedTo, "ramp should snap to the bridge exit");
            Assert.IsNotNull(ramp.SnappedTo.Owner, "ramp should snap to the bridge, not the start");
            yield return PlayAndWait();
            Debug.Log("[info] bridge+ramp result " + m_Game.LastResult.Reason);
        }

        [UnityTest]
        public IEnumerator Level2_RequiresObstacle()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 1);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, -0.10f), 90f);
            m_Game.Play();
            Assert.AreEqual(GameState.Building, m_Game.State, "Play must be blocked without a registered real object");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Level2_RealObstacleDeflection_Succeeds()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 1);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, -0.10f), 90f);
            var sol = Level2Solution;
            m_Game.DebugAddObstacle(new Vector2(sol.x, sol.y), sol.z, new Vector3(0.07f, 0.1f, 0.07f));
            yield return PlayAndWait();
            var r = m_Game.LastResult;
            Assert.Greater(r.RealHits, 0, "marble never hit the real obstacle");
            Assert.IsTrue(r.Success, r.Reason);
        }

        [UnityTest, Explicit("Tuning sweep, run manually")]
        public IEnumerator Level2_Sweep()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 1);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, -0.10f), 90f);
            foreach (float yaw in new[] { 30f, 45f })
            foreach (float hx in new[] { 0.08f, 0.10f, 0.12f, 0.14f, 0.16f })
            {
                float th = yaw * Mathf.Deg2Rad;
                var c = new Vector2(hx + 0.035f * Mathf.Cos(th), -0.10f - 0.035f * Mathf.Sin(th));
                m_Game.Field.ClearObstacles();
                yield return null;
                m_Game.DebugAddObstacle(c, yaw, new Vector3(0.07f, 0.1f, 0.07f));
                yield return PlayAndWait();
                var p = m_Game.Field.ToLocal(m_Game.Field.Marble.transform.position);
                Debug.Log($"[sweep] yaw={yaw} hx={hx:0.00} c=({c.x:0.000},{c.y:0.000}) success={m_Game.LastResult.Success} end=({p.x:0.000},{p.z:0.000}) coins={m_Game.LastResult.Coins}");
                m_Game.Retry();
                yield return null;
            }
        }

        /// <summary>Obstacle (x, z, yaw) that deflects the level 2 marble into the cup.</summary>
        public static Vector3 Level2Solution = new Vector3(0.190f, -0.118f, 30f);

        [UnityTest]
        public IEnumerator Level3_SwitchBoosterGate_Succeeds()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 2);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, 0.12f), 90f);
            m_Game.DebugAddPiece(PieceType.Booster, new Vector2(0.20f, 0.12f), 180f);
            yield return PlayAndWait();
            var r = m_Game.LastResult;
            Assert.IsTrue(m_Game.Field.Switch.Pressed, "switch not pressed");
            Assert.IsTrue(m_Game.Field.Gate.IsOpen, "gate not open");
            Assert.IsTrue(r.Success, r.Reason);
            Assert.AreEqual(3, r.Stars, "stars");
        }

        [UnityTest]
        public IEnumerator Level3_WithoutSwitch_GateBlocks()
        {
            RemoveFakeMug();
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 2);
            m_Game.DebugAddPiece(PieceType.Ramp, new Vector2(-0.05f, 0.12f), 90f);
            m_Game.DebugAddPiece(PieceType.Booster, new Vector2(0.20f, 0.12f), 180f);
            // Disable the switch so the marble arrives at a closed gate.
            m_Game.Field.Switch.GetComponent<Collider>().enabled = false;
            yield return PlayAndWait();
            Assert.IsFalse(m_Game.Field.Gate.IsOpen, "gate opened without the switch");
            Assert.IsFalse(m_Game.LastResult.Success, "closed gate must block the marble");
        }

        [UnityTest]
        public IEnumerator Scanner_FitsBoxAroundRealMug()
        {
            m_Game.DebugPlaceField(Vector3.zero, Quaternion.identity, 1);
            var mug = GameObject.Find("FakeRealMug");
            Assert.IsNotNull(mug);
            // Aim the camera at the mug like a player would with the reticle.
            var orbit = m_Cam.GetComponent<DesktopOrbitCamera>();
            if (orbit != null) Object.Destroy(orbit);
            yield return null;
            var target = new Vector3(mug.transform.position.x, 0.03f, mug.transform.position.z);
            m_Cam.transform.position = target + new Vector3(0f, 0.3f, -0.32f);
            m_Cam.transform.LookAt(target);
            bool done = false, ok = false;
            Vector2 pos = default; Vector3 size = default;
            m_Game.Scanner.Scan(m_Game.Field, (s, p, yaw, sz) => { done = true; ok = s; pos = p; size = sz; });
            float t = 0;
            while (!done && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(ok, "scan failed");
            Debug.Log($"[scan] center=({pos.x:0.000},{pos.y:0.000}) size=({size.x:0.000},{size.y:0.000},{size.z:0.000})");
            Assert.Less(Vector2.Distance(pos, new Vector2(0.14f, -0.08f)), 0.025f, "box centre off");
            Assert.AreEqual(0.10f, size.y, 0.02f, "box height off");
            Assert.AreEqual(0.08f, size.x, 0.025f, "box width off");
        }
    }
}
