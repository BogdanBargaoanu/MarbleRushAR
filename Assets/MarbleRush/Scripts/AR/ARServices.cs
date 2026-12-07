using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace MarbleRush
{
    /// <summary>
    /// Thin wrapper over AR Foundation (plane detection, raycasts, anchors, depth/occlusion,
    /// light estimation). When no AR runtime is available (desktop editor without XR
    /// Simulation, unsupported phone) it switches to a "desktop fallback" with a virtual table
    /// so the whole game loop can still be exercised.
    /// </summary>
    public class ARServices : MonoBehaviour
    {
        public ARSession Session;
        public XROrigin Origin;
        public ARRaycastManager Raycaster;
        public ARPlaneManager Planes;
        public ARAnchorManager Anchors;
        public AROcclusionManager Occlusion;
        public ARCameraManager CameraManager;
        public Camera Cam;
        public Light MainLight;

        public bool Ready { get; private set; }
        public bool Fallback { get; private set; }
        public string Status { get; private set; } = "Starting AR...";

        public bool Tracking => Fallback || ARSession.state == ARSessionState.SessionTracking;

        public bool DepthAvailable
        {
            get
            {
                if (Fallback) return true;
                if (Occlusion == null || Occlusion.descriptor == null) return false;
                return Occlusion.descriptor.environmentDepthImageSupported == Supported.Supported &&
                       Occlusion.currentEnvironmentDepthMode != EnvironmentDepthMode.Disabled;
            }
        }

        static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();
        Bounds m_FallbackTable;
        float m_BaseLightIntensity = 1f;

        void Awake()
        {
            if (Cam == null) Cam = Camera.main;
            if (MainLight != null) m_BaseLightIntensity = MainLight.intensity;
        }

        IEnumerator Start()
        {
            if (Session == null || !XRLoaderActive())
            {
                EnterFallback("No AR runtime active - desktop fallback with a virtual table.");
                yield break;
            }

            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
                yield return ARSession.CheckAvailability();

            if (ARSession.state == ARSessionState.NeedsInstall)
            {
                Status = "Installing Google Play Services for AR...";
                yield return ARSession.Install();
            }

            if (ARSession.state == ARSessionState.Unsupported)
            {
                EnterFallback("This device does not support ARCore - desktop fallback.");
                yield break;
            }

            Session.enabled = true;
            if (CameraManager != null)
            {
                CameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor |
                                                        LightEstimation.AmbientSphericalHarmonics | LightEstimation.MainLightIntensity;
                CameraManager.frameReceived += OnFrame;
            }
            Status = "AR ready";
            Ready = true;
        }

        void OnDestroy()
        {
            if (CameraManager != null) CameraManager.frameReceived -= OnFrame;
        }

        static bool XRLoaderActive()
        {
            var settings = XRGeneralSettings.Instance;
            return settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
        }

        void EnterFallback(string reason)
        {
            Debug.Log("[MarbleRush] " + reason);
            Status = reason;
            Fallback = true;
            if (Session != null) Session.enabled = false;
            if (CameraManager != null)
            {
                var bg = CameraManager.GetComponent<ARCameraBackground>();
                if (bg != null) bg.enabled = false;
                CameraManager.enabled = false;
            }
            if (Occlusion != null) Occlusion.enabled = false;
            if (Planes != null) Planes.enabled = false;
            if (Cam != null)
            {
                var tpd = Cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if (tpd != null) tpd.enabled = false;
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
                Cam.transform.SetPositionAndRotation(new Vector3(0f, 0.42f, -0.46f), Quaternion.Euler(40f, 0f, 0f));
                Cam.gameObject.AddComponent<DesktopOrbitCamera>();
            }
            BuildFallbackRoom();
            Ready = true;
        }

        void BuildFallbackRoom()
        {
            var root = new GameObject("FallbackRoom (virtual table)");
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Table";
            table.transform.SetParent(root.transform);
            table.transform.localScale = new Vector3(1.2f, 0.04f, 0.8f);
            table.transform.position = new Vector3(0f, -0.02f, 0.05f);
            table.GetComponent<Renderer>().sharedMaterial = GameAssets.Lit(new Color(0.55f, 0.38f, 0.25f), 0.25f);
            Destroy(table.GetComponent<Collider>());
            m_FallbackTable = new Bounds(new Vector3(0f, 0f, 0.05f), new Vector3(1.2f, 0.01f, 0.8f));

            // A "real" mug on the virtual table so depth scanning can be tested on desktop.
            var mug = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mug.name = "FakeRealMug";
            mug.transform.SetParent(root.transform);
            mug.transform.localScale = new Vector3(0.08f, 0.05f, 0.08f);
            mug.transform.position = new Vector3(0.14f, 0.05f, -0.08f);
            mug.GetComponent<Renderer>().sharedMaterial = GameAssets.Lit(new Color(0.9f, 0.9f, 0.85f), 0.6f);
            Destroy(mug.GetComponent<Collider>());
            var mc = mug.AddComponent<MeshCollider>();
            mc.convex = true;
            mug.AddComponent<FakeRealObject>();
        }

        // ------------------------------------------------------------------ queries

        public bool HasHorizontalPlane
        {
            get
            {
                if (Fallback) return true;
                if (Planes == null) return false;
                foreach (var p in Planes.trackables)
                    if (p.alignment == PlaneAlignment.HorizontalUp) return true;
                return false;
            }
        }

        /// <summary>Raycast against detected horizontal planes (or the virtual table in fallback).</summary>
        public bool RaycastPlane(Vector2 screen, out Pose pose, out ARPlane plane)
        {
            pose = default;
            plane = null;
            if (Fallback)
            {
                var ray = Cam.ScreenPointToRay(screen);
                var p = new Plane(Vector3.up, Vector3.zero);
                if (p.Raycast(ray, out float enter))
                {
                    var hit = ray.GetPoint(enter);
                    if (Mathf.Abs(hit.x - m_FallbackTable.center.x) < m_FallbackTable.extents.x &&
                        Mathf.Abs(hit.z - m_FallbackTable.center.z) < m_FallbackTable.extents.z)
                    {
                        pose = new Pose(hit, Quaternion.identity);
                        return true;
                    }
                }
                return false;
            }
            if (Raycaster == null || !Raycaster.Raycast(screen, s_Hits, TrackableType.PlaneWithinPolygon)) return false;
            foreach (var h in s_Hits)
            {
                var pl = Planes != null ? Planes.GetPlane(h.trackableId) : null;
                if (pl != null && pl.alignment != PlaneAlignment.HorizontalUp) continue;
                pose = h.pose;
                plane = pl;
                return true;
            }
            return false;
        }

        /// <summary>Raycast against the environment depth map (real objects).</summary>
        public bool RaycastDepth(Vector2 screen, out Vector3 world)
        {
            world = default;
            if (Fallback)
            {
                var ray = Cam.ScreenPointToRay(screen);
                foreach (var h in Physics.RaycastAll(ray, 3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponent<FakeRealObject>() != null) { world = h.point; return true; }
                }
                // Table surface (so the scanner can tell "object" from "table").
                var p = new Plane(Vector3.up, Vector3.zero);
                if (p.Raycast(ray, out float e)) { world = ray.GetPoint(e); return true; }
                return false;
            }
            if (Raycaster == null || !Raycaster.Raycast(screen, s_Hits, TrackableType.Depth)) return false;
            world = s_Hits[0].pose.position;
            return true;
        }

        public ARAnchor CreateAnchor(Pose pose, ARPlane plane)
        {
            if (Fallback || Anchors == null) return null;
            if (plane != null)
            {
                var a = Anchors.AttachAnchor(plane, pose);
                if (a != null) return a;
            }
            var go = new GameObject("PlayfieldAnchor");
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return go.AddComponent<ARAnchor>();
        }

        public void SetPlanesVisible(bool visible)
        {
            PlaneVisual.GlobalVisible = visible;
        }

        public void SetPlaneDetection(bool on)
        {
            if (Planes == null || Fallback) return;
            Planes.requestedDetectionMode = on ? PlaneDetectionMode.Horizontal : PlaneDetectionMode.None;
        }

        public void SetOcclusion(bool on)
        {
            if (Occlusion == null || Fallback) return;
            Occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Medium;
            Occlusion.requestedOcclusionPreferenceMode = on ? OcclusionPreferenceMode.PreferEnvironmentOcclusion : OcclusionPreferenceMode.NoOcclusion;
        }

        public void ResetSession()
        {
            if (Session != null && !Fallback) Session.Reset();
        }

        // ------------------------------------------------------------------ light estimation

        void OnFrame(ARCameraFrameEventArgs args)
        {
            var le = args.lightEstimation;
            if (MainLight != null)
            {
                if (le.mainLightIntensityLumens.HasValue)
                    MainLight.intensity = Mathf.Lerp(MainLight.intensity, Mathf.Clamp(le.averageMainLightBrightness ?? 1f, 0.4f, 1.6f) * m_BaseLightIntensity, 0.1f);
                else if (le.averageBrightness.HasValue)
                    MainLight.intensity = Mathf.Lerp(MainLight.intensity, Mathf.Clamp(le.averageBrightness.Value * 2f, 0.4f, 1.6f) * m_BaseLightIntensity, 0.1f);
                if (le.colorCorrection.HasValue)
                    MainLight.color = Color.Lerp(MainLight.color, le.colorCorrection.Value, 0.1f);
            }
            if (le.ambientSphericalHarmonics.HasValue)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientProbe = le.ambientSphericalHarmonics.Value;
            }
        }
    }

    /// <summary>Marks a desktop-fallback object that the depth scanner treats as "real".</summary>
    public class FakeRealObject : MonoBehaviour { }
}
