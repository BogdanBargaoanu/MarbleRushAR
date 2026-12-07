using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>A track connection point in the owner's local space.</summary>
    public struct Socket
    {
        public Vector3 LocalPos;   // y is the track surface height
        public float LocalYaw;     // direction the track runs through the socket
    }

    /// <summary>
    /// Anything the player can select, move, rotate and delete on the playfield:
    /// virtual track pieces and registered real-object proxies.
    /// All placement maths is done in playfield-local space (x/z on the table, y up).
    /// </summary>
    public abstract class Placeable : MonoBehaviour
    {
        public Playfield Field { get; set; }

        /// <summary>Yaw in degrees relative to the playfield.</summary>
        public float Yaw { get; protected set; }

        public bool IsGhost { get; private set; }
        public bool IsValid { get; private set; } = true;

        /// <summary>Half-size of the overlap box in local space (x, y, z) and its local centre.</summary>
        public abstract Vector3 FootprintHalf { get; }
        public abstract Vector3 FootprintCenter { get; }
        public abstract Color BaseColor { get; }

        readonly List<Renderer> m_Renderers = new List<Renderer>();
        readonly List<Material[]> m_Originals = new List<Material[]>();
        Material m_GhostMat;
        LineRenderer m_Selection;

        protected virtual void Awake() { }

        /// <summary>Must be called once the visual hierarchy is built.</summary>
        protected void CacheRenderers()
        {
            m_Renderers.Clear();
            m_Originals.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is ParticleSystemRenderer || r.GetComponent<NoGhost>() != null) continue;
                m_Renderers.Add(r);
                m_Originals.Add(r.sharedMaterials);
            }
        }

        public Vector2 LocalPos2
        {
            get { var p = Field.ToLocal(transform.position); return new Vector2(p.x, p.z); }
        }

        /// <summary>Sets the pose on the playfield (local x/z and yaw).</summary>
        public virtual void SetPose(Vector2 localXZ, float yaw)
        {
            Yaw = Mathf.Repeat(yaw, 360f);
            transform.localPosition = new Vector3(localXZ.x, 0f, localXZ.y);
            transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        public void SetGhost(bool ghost, bool valid)
        {
            IsValid = valid;
            if (ghost)
            {
                if (m_GhostMat == null) m_GhostMat = GameAssets.I.GhostTinted(GameConfig.ValidColor);
                m_GhostMat.SetColor("_Color", valid ? GameConfig.ValidColor : GameConfig.InvalidColor);
                if (!IsGhost)
                {
                    for (int i = 0; i < m_Renderers.Count; i++)
                    {
                        if (m_Renderers[i] == null) continue;
                        var mats = new Material[m_Originals[i].Length];
                        for (int k = 0; k < mats.Length; k++) mats[k] = m_GhostMat;
                        m_Renderers[i].sharedMaterials = mats;
                        m_Renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
            else if (IsGhost)
            {
                for (int i = 0; i < m_Renderers.Count; i++)
                {
                    if (m_Renderers[i] == null) continue;
                    m_Renderers[i].sharedMaterials = m_Originals[i];
                    m_Renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }
            IsGhost = ghost;
            OnGhostChanged(ghost);
        }

        protected virtual void OnGhostChanged(bool ghost) { }

        public void SetSelected(bool selected)
        {
            if (selected && m_Selection == null)
            {
                var half = FootprintHalf;
                m_Selection = Shapes.Circle(transform, "Selection",
                    Mathf.Max(half.x, half.z) * 1.15f + 0.01f, GameAssets.I.Line, GameConfig.SelectColor, 0.0025f);
                m_Selection.transform.localPosition = new Vector3(FootprintCenter.x, 0.002f, FootprintCenter.z);
            }
            if (m_Selection != null) m_Selection.gameObject.SetActive(selected);
        }

        protected void RefreshSelectionRing()
        {
            if (m_Selection == null) return;
            bool active = m_Selection.gameObject.activeSelf;
            Destroy(m_Selection.gameObject);
            m_Selection = null;
            if (active) SetSelected(true);
        }

        /// <summary>True when the footprint overlaps any other solid playfield element.</summary>
        public bool Overlaps(Placeable ignoreA = null)
        {
            Physics.SyncTransforms();
            var center = transform.TransformPoint(FootprintCenter);
            var half = Vector3.Scale(FootprintHalf, transform.lossyScale);
            var hits = Physics.OverlapBox(center, half, transform.rotation, ~0, QueryTriggerInteraction.Collide);
            foreach (var h in hits)
            {
                if (h.transform.IsChildOf(transform)) continue;
                var el = h.GetComponentInParent<PlayfieldSolid>();
                if (el == null) continue; // ground, marble, unrelated colliders
                var other = h.GetComponentInParent<Placeable>();
                if (other != null && other == ignoreA) continue;
                return true;
            }
            return false;
        }

        /// <summary>True when all four footprint corners lie on the playfield.</summary>
        public bool InsidePlayfield()
        {
            var c = FootprintCenter;
            var h = FootprintHalf;
            float hw = GameConfig.PlayfieldWidth * 0.5f, hd = GameConfig.PlayfieldDepth * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var local = Field.ToLocal(transform.TransformPoint(new Vector3(c.x + sx * h.x, 0f, c.z + sz * h.z)));
                if (Mathf.Abs(local.x) > hw + 0.005f || Mathf.Abs(local.z) > hd + 0.005f) return false;
            }
            return true;
        }

        public virtual void OnDeleted()
        {
            var b = new Bounds(transform.TransformPoint(FootprintCenter), Vector3.Scale(FootprintHalf, transform.lossyScale) * 2f);
            Fx.Dissolve(b.center, b.extents, BaseColor);
            AudioManager.Play(Sfx.Dissolve);
            Haptics.Medium();
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            var tr = transform;
            var start = tr.localScale;
            Tween.Run(0.3f, p =>
            {
                if (!tr) return;
                tr.localScale = Vector3.Lerp(start, new Vector3(start.x * 0.2f, start.y * 0.05f, start.z * 0.2f), Tween.EaseOutCubic(p));
            }, () => { if (tr) Destroy(tr.gameObject); });
        }
    }

    /// <summary>Marker for the collider that represents the real table surface.</summary>
    public class TableSurface : MonoBehaviour { }

    /// <summary>Marker for colliders that block placement of other pieces.</summary>
    public class PlayfieldSolid : MonoBehaviour { }

    /// <summary>Marker for renderers that keep their material in ghost mode.</summary>
    public class NoGhost : MonoBehaviour { }
}
