using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Lives on the AR plane prefab. Fades the animated grid in while scanning and out
    /// once the playfield is placed.
    /// </summary>
    public class PlaneVisual : MonoBehaviour
    {
        public static bool GlobalVisible = true;

        MeshRenderer m_Renderer;
        LineRenderer m_Line;
        Material m_Mat;
        Color m_BaseColor;
        Color m_LineColor;
        float m_Alpha;

        void Awake()
        {
            m_Renderer = GetComponent<MeshRenderer>();
            m_Line = GetComponent<LineRenderer>();
            if (m_Renderer != null)
            {
                m_Mat = m_Renderer.material;
                m_BaseColor = m_Mat.HasProperty("_Color") ? m_Mat.GetColor("_Color") : Color.white;
            }
            if (m_Line != null) m_LineColor = m_Line.startColor;
        }

        void Update()
        {
            float target = GlobalVisible ? 1f : 0f;
            m_Alpha = Mathf.MoveTowards(m_Alpha, target, Time.deltaTime * 2.5f);
            bool show = m_Alpha > 0.001f;
            if (m_Renderer != null)
            {
                m_Renderer.enabled = show;
                if (m_Mat != null && show)
                {
                    var c = m_BaseColor;
                    c.a *= m_Alpha;
                    m_Mat.SetColor("_Color", c);
                }
            }
            if (m_Line != null)
            {
                m_Line.enabled = show;
                var lc = m_LineColor;
                lc.a *= m_Alpha;
                m_Line.startColor = m_Line.endColor = lc;
            }
        }
    }
}
