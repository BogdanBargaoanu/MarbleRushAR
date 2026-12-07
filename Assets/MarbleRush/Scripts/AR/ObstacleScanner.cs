using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Reconstructs an approximate box collider for a real object from the ARCore Depth API.
    /// A grid of depth raycasts around the screen centre is sampled over several frames; points
    /// clearly above the table are clustered around the centre and fitted with a camera-aligned box.
    /// Depth only sees the front of the object, so the hidden depth is assumed to be about as deep
    /// as the object is wide (good for mugs, bottles, boxes).
    /// </summary>
    public class ObstacleScanner : MonoBehaviour
    {
        public ARServices AR;
        public bool Scanning { get; private set; }
        public float Progress { get; private set; }

        const int Grid = 13;
        const int Frames = 8;
        const float MinHeight = 0.012f;
        const float ClusterRadius = 0.13f;

        struct Sample
        {
            public Vector3 Local;
            public float ScreenDist;
        }

        public void Scan(Playfield field, Action<bool, Vector2, float, Vector3> done)
        {
            if (Scanning) return;
            StartCoroutine(Run(field, done));
        }

        IEnumerator Run(Playfield field, Action<bool, Vector2, float, Vector3> done)
        {
            Scanning = true;
            Progress = 0f;
            var samples = new List<Sample>();
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float span = Mathf.Min(Screen.width, Screen.height) * 0.5f;

            for (int f = 0; f < Frames; f++)
            {
                // Jitter the grid every frame for denser coverage.
                var jitter = new Vector2(UnityEngine.Random.value - 0.5f, UnityEngine.Random.value - 0.5f) * (span / Grid);
                for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                {
                    var sp = center + jitter + new Vector2((x / (Grid - 1f) - 0.5f) * span, (y / (Grid - 1f) - 0.5f) * span);
                    if (!AR.RaycastDepth(sp, out var world)) continue;
                    var local = field.ToLocal(world);
                    if (local.y < MinHeight || local.y > 0.4f) continue;
                    if (!field.InsideBounds(local, 0.03f)) continue;
                    samples.Add(new Sample { Local = local, ScreenDist = (sp - center).magnitude });
                }
                Progress = (f + 1f) / Frames;
                yield return null;
            }

            Scanning = false;
            if (samples.Count < 8)
            {
                done(false, default, 0f, default);
                yield break;
            }

            // Seed = the object point closest to the screen centre (where the reticle points).
            samples.Sort((a, b) => a.ScreenDist.CompareTo(b.ScreenDist));
            var seed = samples[0].Local;
            var cluster = new List<Vector3>();
            foreach (var s in samples)
            {
                var d = new Vector2(s.Local.x - seed.x, s.Local.z - seed.z).magnitude;
                if (d < ClusterRadius) cluster.Add(s.Local);
            }
            if (cluster.Count < 8)
            {
                done(false, default, 0f, default);
                yield break;
            }

            // Camera-aligned frame on the table: u = right, v = away from the camera.
            var camFwd = field.transform.InverseTransformDirection(AR.Cam.transform.forward);
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude < 1e-4f) camFwd = Vector3.forward;
            camFwd.Normalize();
            float yaw = Mathf.Atan2(camFwd.x, camFwd.z) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, -yaw, 0f);

            var us = new List<float>();
            var vs = new List<float>();
            var hs = new List<float>();
            foreach (var p in cluster)
            {
                var q = rot * new Vector3(p.x, 0f, p.z);
                us.Add(q.x);
                vs.Add(q.z);
                hs.Add(p.y);
            }
            us.Sort(); vs.Sort(); hs.Sort();
            float uMin = Pct(us, 0.04f), uMax = Pct(us, 0.96f);
            float vMin = Pct(vs, 0.04f), vMax = Pct(vs, 0.96f);
            float height = Pct(hs, 0.95f) + 0.004f;

            float width = Mathf.Max(0.02f, uMax - uMin) + 0.008f;
            float depth = Mathf.Max(vMax - vMin + 0.008f, width * 0.9f);
            float uc = (uMin + uMax) * 0.5f;
            float vc = vMin + depth * 0.5f - 0.004f;
            var centerLocal = Quaternion.Euler(0f, yaw, 0f) * new Vector3(uc, 0f, vc);

            done(true, new Vector2(centerLocal.x, centerLocal.z), yaw, new Vector3(width, height, depth));
        }

        static float Pct(List<float> sorted, float p)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(p * (sorted.Count - 1)), 0, sorted.Count - 1);
            return sorted[i];
        }
    }
}
