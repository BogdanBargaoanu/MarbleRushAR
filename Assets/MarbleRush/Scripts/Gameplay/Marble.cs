using UnityEngine;

namespace MarbleRush
{
    /// <summary>The physics marble: rolling sound, collision feedback and goal capture.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Marble : MonoBehaviour
    {
        public Rigidbody Body { get; private set; }
        public bool Captured { get; private set; }
        public bool Rolling => !Body.isKinematic && !Captured;
        public float FieldScale = 1f;

        float m_LastContact = -10f;
        float m_LastImpactSound;
        TrailRenderer m_Trail;

        public static Marble Create(Transform parent)
        {
            var a = GameAssets.I;
            var go = Shapes.Sphere(parent, "Marble", Vector3.zero, GameConfig.MarbleRadius, a.Marble, true);
            go.GetComponent<SphereCollider>().sharedMaterial = a.MarblePhysics;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = GameConfig.MarbleMass;
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.25f;
            rb.maxAngularVelocity = 300f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.isKinematic = true;
            var m = go.AddComponent<Marble>();

            // A thin trail makes the trajectory readable in the recording.
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = a.Line;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.003f;
            trail.widthMultiplier = GameConfig.MarbleRadius * 1.2f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.6f, 0.6f), 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            m.m_Trail = trail;
            return m;
        }

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
        }

        public void ResetTo(Vector3 worldPos, float scale)
        {
            FieldScale = scale;
            Captured = false;
            Body.isKinematic = true;
            Body.position = worldPos;
            transform.position = worldPos;
            transform.localScale = Vector3.one * GameConfig.MarbleRadius * 2f;
            if (m_Trail != null)
            {
                m_Trail.emitting = false;
                m_Trail.Clear();
                m_Trail.widthMultiplier = GameConfig.MarbleRadius * 1.2f * scale;
            }
            gameObject.SetActive(true);
        }

        public void Launch(Vector3 velocity)
        {
            Captured = false;
            Body.isKinematic = false;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
            if (m_Trail != null) { m_Trail.Clear(); m_Trail.emitting = true; }
        }

        public void Freeze()
        {
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            if (m_Trail != null) m_Trail.emitting = false;
        }

        /// <summary>Called by the goal: stop physics and animate the marble into the cup.</summary>
        public void Capture(Transform cup)
        {
            Captured = true;
            var startPos = transform.position;
            Freeze();
            var tr = transform;
            var target = cup.position + cup.up * (GameConfig.MarbleRadius * 0.3f * FieldScale);
            Tween.Run(0.35f, p =>
            {
                if (!tr) return;
                var pos = Vector3.Lerp(startPos, target, Tween.EaseOutCubic(p));
                pos += cup.up * Mathf.Sin(p * Mathf.PI) * 0.01f * FieldScale;
                tr.position = pos;
            });
        }

        void Update()
        {
            if (!Rolling)
            {
                AudioManager.SetRolling(0f, false);
                return;
            }
            bool grounded = Time.time - m_LastContact < 0.08f;
            float speed = Body.linearVelocity.magnitude / Mathf.Max(0.1f, FieldScale);
            AudioManager.SetRolling(speed, grounded);
        }

        float m_TableContact = -10f;

        void OnCollisionStay(Collision c)
        {
            m_LastContact = Time.time;
            if (c.collider.GetComponent<TableSurface>() != null) m_TableContact = Time.time;
        }

        /// <summary>Rolling resistance on the real table: the marble slows down and stops on its own.</summary>
        void FixedUpdate()
        {
            if (!Rolling || Time.time - m_TableContact > 0.05f) return;
            var v = Body.linearVelocity;
            var h = new Vector3(v.x, 0f, v.z);
            float s = h.magnitude;
            if (s < 1e-4f) return;
            float ns = Mathf.Max(0f, s - GameConfig.TableRollingResistance * FieldScale * Time.fixedDeltaTime);
            float k = ns / s;
            Body.linearVelocity = h * k + Vector3.up * v.y;
            Body.angularVelocity *= k; // keep spin consistent so friction does not re-accelerate it
        }

        void OnCollisionEnter(Collision c)
        {
            m_LastContact = Time.time;
            if (!Rolling) return;
            float impact = c.relativeVelocity.magnitude / Mathf.Max(0.1f, FieldScale);
            Vector3 point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            Vector3 normal = c.contactCount > 0 ? c.GetContact(0).normal : Vector3.up;

            var obstacle = c.collider.GetComponentInParent<RealObstacle>();
            if (obstacle != null)
            {
                if (impact > 0.05f)
                {
                    AudioManager.Play(Sfx.RealImpact, Mathf.Clamp01(impact * 1.4f), Random.Range(0.92f, 1.08f));
                    Fx.Sparks(point, normal);
                    Haptics.Strong();
                    obstacle.Flash();
                    GameManager.I?.OnRealObjectHit(point);
                }
                return;
            }

            if (c.collider.GetComponent<TableSurface>() != null) m_TableContact = Time.time;
            if (c.collider.GetComponentInParent<Bumper>() != null) return; // bumper handles its own feedback

            if (impact > 0.2f && Time.time - m_LastImpactSound > 0.08f)
            {
                m_LastImpactSound = Time.time;
                AudioManager.Play(Sfx.Impact, Mathf.Clamp01(impact * 0.8f), Random.Range(0.9f, 1.1f));
                if (impact > 0.4f)
                {
                    Fx.Burst(point, new Color(0.8f, 0.9f, 1f), 8, 0.15f, 0.004f, 0.3f);
                    Haptics.Light();
                }
            }
        }
    }
}
