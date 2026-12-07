using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>Bounces the marble away with a guaranteed minimum speed.</summary>
    public class Bumper : MonoBehaviour
    {
        public Transform Visual;
        Vector3 m_RestScale;
        Material m_Mat;
        float m_Flash;

        void Start()
        {
            m_RestScale = Visual.localScale;
            var r = Visual.GetComponent<Renderer>();
            m_Mat = r.material; // instance so the flash is per-bumper
        }

        void OnCollisionEnter(Collision c)
        {
            var marble = c.rigidbody != null ? c.rigidbody.GetComponent<Marble>() : null;
            if (marble == null) return;
            var rb = c.rigidbody;
            var center = transform.position;
            var dir = rb.position - center;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = -rb.linearVelocity;
            dir.y = 0f;
            dir.Normalize();
            float speed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
            float scale = marble.FieldScale;
            float target = Mathf.Max(speed * 1.05f, GameConfig.BumperMinSpeed * scale);
            var v = dir * target;
            v.y = rb.linearVelocity.y;
            rb.linearVelocity = v;

            Vector3 contact = c.contactCount > 0 ? c.GetContact(0).point : rb.position;
            Tween.Punch(Visual, m_RestScale, 0.35f, 0.3f);
            m_Flash = 1f;
            Fx.Burst(contact, GameConfig.BumperColor, 20, 0.4f);
            Fx.Ring(new Vector3(center.x, contact.y, center.z), GameConfig.BumperColor, GameConfig.BumperRadius * scale);
            AudioManager.Play(Sfx.Boing, 0.9f, Random.Range(0.95f, 1.08f));
            Haptics.Medium();
            GameManager.I?.OnBumperHit(contact);
        }

        void Update()
        {
            if (m_Mat == null || m_Flash <= 0f) return;
            m_Flash = Mathf.Max(0f, m_Flash - Time.deltaTime * 3f);
            m_Mat.SetColor("_EmissionColor", Color.Lerp(GameConfig.BumperColor * 0.25f, Color.white * 1.5f, m_Flash));
        }
    }

    /// <summary>Accelerates the marble and steers it along the pad's direction.</summary>
    public class Booster : MonoBehaviour
    {
        public List<Renderer> Arrows;
        float m_Cooldown;
        readonly List<Material> m_ArrowMats = new List<Material>();

        void Start()
        {
            foreach (var r in Arrows) m_ArrowMats.Add(r.material);
        }

        void OnTriggerEnter(Collider other)
        {
            var marble = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Marble>() : null;
            if (marble == null) return;
            if (Time.time > m_Cooldown)
            {
                m_Cooldown = Time.time + 0.4f;
                AudioManager.Play(Sfx.Boost, 0.8f);
                Haptics.Light();
                Fx.Burst(other.transform.position, GameConfig.BoosterColor, 16, 0.3f);
                GameManager.I?.OnBoost();
            }
            Push(marble.Body, marble.FieldScale);
        }

        void OnTriggerStay(Collider other)
        {
            var marble = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Marble>() : null;
            if (marble == null) return;
            Push(marble.Body, marble.FieldScale);
        }

        void Push(Rigidbody rb, float scale)
        {
            var fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            var v = rb.linearVelocity;
            float vf = Mathf.Max(Vector3.Dot(v, fwd), GameConfig.BoosterSpeed * scale);
            // Pull the marble onto the pad's centre line so the exit direction is predictable.
            float offset = Vector3.Dot(rb.position - transform.position, right);
            float vl = -offset * 14f;
            rb.linearVelocity = fwd * vf + right * vl + Vector3.up * Mathf.Min(v.y, 0.05f);
        }

        void Update()
        {
            // Chevrons light up in sequence to show the boost direction.
            int n = m_ArrowMats.Count / 2;
            if (n == 0) return;
            float t = Time.time * 3f;
            for (int i = 0; i < m_ArrowMats.Count; i++)
            {
                int row = i / 2;
                float k = Mathf.Clamp01(Mathf.Sin((t - row * 0.7f) * Mathf.PI) * 0.5f + 0.5f);
                m_ArrowMats[i].SetColor("_EmissionColor", GameConfig.BoosterColor * Mathf.Lerp(0.2f, 1.6f, k));
            }
        }
    }

    /// <summary>Collectable coin.</summary>
    public class Coin : MonoBehaviour
    {
        public bool Collected { get; private set; }
        public Transform Visual;
        Vector3 m_RestScale;

        void Start() => m_RestScale = Visual.localScale;

        void Update()
        {
            if (!Collected) Visual.Rotate(0f, 0f, 140f * Time.deltaTime, Space.Self);
        }

        void OnTriggerEnter(Collider other)
        {
            if (Collected) return;
            var marble = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Marble>() : null;
            if (marble == null) return;
            Collected = true;
            AudioManager.Play(Sfx.Coin, 0.9f);
            Haptics.Light();
            Fx.Burst(transform.position, GameConfig.CoinColor, 18, 0.25f, 0.006f, 0.5f, -0.05f);
            GameManager.I?.OnCoin(this);
            var tr = Visual;
            var start = tr.localPosition;
            Tween.Run(0.35f, p =>
            {
                if (!tr) return;
                tr.localScale = m_RestScale * (1f - p);
                tr.localPosition = start + Vector3.up * 0.03f * Tween.EaseOutCubic(p);
            }, () => { if (tr) tr.gameObject.SetActive(false); });
        }

        public void ResetCoin()
        {
            Collected = false;
            Visual.gameObject.SetActive(true);
            Visual.localScale = m_RestScale == Vector3.zero ? Visual.localScale : m_RestScale;
            Visual.localPosition = Vector3.zero;
        }
    }

    /// <summary>Floor switch that opens the gate when the marble rolls over it.</summary>
    public class GateSwitch : MonoBehaviour
    {
        public Transform Button;
        public Gate Gate;
        public bool Pressed { get; private set; }
        Material m_Mat;
        Vector3 m_ButtonRest;

        void Start()
        {
            m_Mat = Button.GetComponent<Renderer>().material;
            m_ButtonRest = Button.localPosition;
        }

        void OnTriggerEnter(Collider other)
        {
            if (Pressed) return;
            var marble = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Marble>() : null;
            if (marble == null) return;
            Pressed = true;
            Button.localPosition = m_ButtonRest - Vector3.up * 0.003f;
            m_Mat.color = GameConfig.GoalColor;
            m_Mat.SetColor("_EmissionColor", GameConfig.GoalColor * 0.8f);
            AudioManager.Play(Sfx.Switch);
            Haptics.Light();
            Fx.Burst(transform.position + Vector3.up * 0.01f, GameConfig.GoalColor, 14, 0.2f);
            Gate?.Open();
            GameManager.I?.OnSwitch();
        }

        public void ResetSwitch()
        {
            Pressed = false;
            if (m_Mat == null) return;
            Button.localPosition = m_ButtonRest;
            m_Mat.color = GameConfig.SwitchColor;
            m_Mat.SetColor("_EmissionColor", GameConfig.SwitchColor * 0.3f);
        }
    }

    /// <summary>Lift gate that rises when the switch is pressed.</summary>
    public class Gate : MonoBehaviour
    {
        public Transform Door;
        public Collider DoorCollider;
        public bool IsOpen { get; private set; }
        Vector3 m_ClosedPos;
        bool m_Init;

        void Init()
        {
            if (m_Init || Door == null) return;
            m_Init = true;
            m_ClosedPos = Door.localPosition;
        }

        void Start() => Init();

        public void Open()
        {
            Init();
            if (IsOpen) return;
            IsOpen = true;
            DoorCollider.enabled = false;
            AudioManager.Play(Sfx.Gate, 0.8f);
            var door = Door;
            var from = m_ClosedPos;
            var to = m_ClosedPos + Vector3.up * 0.045f; // lift gate: rises so the marble rolls underneath
            Tween.Run(0.45f, p => { if (door) door.localPosition = Vector3.Lerp(from, to, Tween.EaseOutCubic(p)); });
        }

        public void Close()
        {
            Init();
            IsOpen = false;
            DoorCollider.enabled = true;
            Door.localPosition = m_ClosedPos;
        }
    }

    /// <summary>Goal cup: captures the marble when it rolls in.</summary>
    public class GoalCup : MonoBehaviour
    {
        public Transform Flag;

        void Update()
        {
            if (Flag != null) Flag.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2f) * 12f, 0f);
        }

        void OnTriggerEnter(Collider other)
        {
            var marble = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Marble>() : null;
            if (marble == null || marble.Captured) return;
            marble.Capture(transform);
            GameManager.I?.OnGoalReached(transform.position);
        }
    }
}
