using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Invisible collider standing in for a real object on the table (mug, book...).
    /// Created from depth data (ObstacleScanner) or as a manual proxy box. Only a thin
    /// orange outline is drawn so the real object stays visible through the camera feed.
    /// </summary>
    public class RealObstacle : Placeable
    {
        public Vector3 Size { get; private set; }
        public bool FromDepth { get; private set; }

        BoxCollider m_Collider;
        LineRenderer m_Outline;
        GameObject m_Fill;
        float m_Flash;

        public override Vector3 FootprintHalf => new Vector3(Size.x * 0.5f, Size.y * 0.5f, Size.z * 0.5f);
        public override Vector3 FootprintCenter => new Vector3(0f, Size.y * 0.5f, 0f);
        public override Color BaseColor => GameConfig.ObstacleColor;

        public static bool ShowFill = true;

        public static RealObstacle Create(Playfield field, Vector2 localXZ, float yaw, Vector3 size, bool fromDepth)
        {
            var go = new GameObject(fromDepth ? "RealObstacle (depth)" : "RealObstacle (proxy)");
            go.transform.SetParent(field.ObstaclesRoot, false);
            var o = go.AddComponent<RealObstacle>();
            o.Field = field;
            o.FromDepth = fromDepth;
            o.Build(size);
            o.SetPose(localXZ, yaw);
            return o;
        }

        void Build(Vector3 size)
        {
            var a = GameAssets.I;
            var colGo = Shapes.Empty(transform, "Collider");
            m_Collider = colGo.AddComponent<BoxCollider>();
            m_Collider.sharedMaterial = a.ObstaclePhysics;
            colGo.AddComponent<PlayfieldSolid>();

            m_Fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_Fill.name = "Fill";
            Object.DestroyImmediate(m_Fill.GetComponent<Collider>());
            m_Fill.transform.SetParent(transform, false);
            var fr = m_Fill.GetComponent<MeshRenderer>();
            fr.sharedMaterial = a.ObstacleFill;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;
            m_Fill.AddComponent<NoGhost>();

            m_Outline = Shapes.WireBox(transform, Vector3.one, a.Line, GameConfig.ObstacleColor, 0.0018f);
            SetSize(size);
            CacheRenderers();
        }

        public void SetSize(Vector3 size)
        {
            size.x = Mathf.Clamp(size.x, 0.02f, 0.4f);
            size.z = Mathf.Clamp(size.z, 0.02f, 0.4f);
            size.y = Mathf.Clamp(size.y, 0.015f, 0.4f);
            Size = size;
            m_Collider.size = size;
            m_Collider.center = new Vector3(0f, size.y * 0.5f, 0f);
            m_Fill.transform.localScale = size * 1.002f;
            m_Fill.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            m_Fill.SetActive(ShowFill);
            Shapes.SetWireBox(m_Outline, size);
            RefreshSelectionRing();
        }

        public void Flash() => m_Flash = 1f;

        void Update()
        {
            if (m_Fill.activeSelf != ShowFill) m_Fill.SetActive(ShowFill);
            if (m_Flash > 0f)
            {
                m_Flash = Mathf.Max(0f, m_Flash - Time.deltaTime * 2.5f);
            }
            var baseColor = IsGhost ? (IsValid ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.25f, 0.25f)) : GameConfig.ObstacleColor;
            var c = Color.Lerp(baseColor, Color.white, m_Flash);
            m_Outline.startColor = m_Outline.endColor = c;
            float pulse = 0.0018f + Mathf.Sin(Time.time * 3f) * 0.0004f + m_Flash * 0.003f;
            m_Outline.widthMultiplier = pulse * Field.transform.lossyScale.x;
        }
    }
}
