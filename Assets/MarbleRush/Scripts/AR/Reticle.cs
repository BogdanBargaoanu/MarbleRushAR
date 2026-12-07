using UnityEngine;

namespace MarbleRush
{
    /// <summary>Placement reticle (sketch element H) that sits on the plane under the screen centre.</summary>
    public class Reticle : MonoBehaviour
    {
        LineRenderer m_Ring, m_Inner;
        LineRenderer m_CrossA, m_CrossB;
        bool m_Visible;
        Color m_Color = Color.white;

        public static Reticle Create()
        {
            var go = new GameObject("Reticle");
            var r = go.AddComponent<Reticle>();
            r.Build();
            go.SetActive(false);
            return r;
        }

        void Build()
        {
            var mat = GameAssets.I.Line;
            m_Ring = Shapes.Circle(transform, "Ring", 0.035f, mat, Color.white, 0.003f);
            m_Inner = Shapes.Circle(transform, "Inner", 0.004f, mat, Color.white, 0.003f, 16);
            m_CrossA = Line(mat, new Vector3(-0.05f, 0, 0), new Vector3(-0.022f, 0, 0), new Vector3(0.022f, 0, 0), new Vector3(0.05f, 0, 0));
            m_CrossB = Line(mat, new Vector3(0, 0, -0.05f), new Vector3(0, 0, -0.022f), new Vector3(0, 0, 0.022f), new Vector3(0, 0, 0.05f));
        }

        LineRenderer Line(Material mat, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            var go = Shapes.Empty(transform, "Cross");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = mat;
            lr.widthMultiplier = 0.0025f;
            lr.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Two segments drawn as one strip with a transparent gap in the middle.
            lr.positionCount = 4;
            lr.SetPositions(new[] { Flip(a0), Flip(a1), Flip(b0), Flip(b1) });
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.33f), new GradientAlphaKey(0f, 0.34f),
                        new GradientAlphaKey(0f, 0.66f), new GradientAlphaKey(1f, 0.67f), new GradientAlphaKey(1f, 1f) });
            lr.colorGradient = g;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lr;
        }

        static Vector3 Flip(Vector3 v) => new Vector3(v.x, v.z, 0f);

        public void Show(Vector3 position, Vector3 up, float scale, Color color)
        {
            if (!m_Visible) { gameObject.SetActive(true); m_Visible = true; }
            transform.position = position + up * 0.002f;
            var fwd = Vector3.ProjectOnPlane(Camera.main != null ? Camera.main.transform.forward : Vector3.forward, up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(fwd, up);
            float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.05f;
            transform.localScale = Vector3.one * scale * pulse;
            if (color != m_Color)
            {
                m_Color = color;
                m_Ring.startColor = m_Ring.endColor = color;
                m_Inner.startColor = m_Inner.endColor = color;
            }
            m_Ring.widthMultiplier = m_Inner.widthMultiplier = 0.003f * scale;
            m_CrossA.widthMultiplier = m_CrossB.widthMultiplier = 0.0025f * scale;
        }

        public void Hide()
        {
            if (!m_Visible) return;
            gameObject.SetActive(false);
            m_Visible = false;
        }
    }
}
