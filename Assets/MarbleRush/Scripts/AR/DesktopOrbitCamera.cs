using UnityEngine;
using UnityEngine.InputSystem;

namespace MarbleRush
{
    /// <summary>Desktop fallback only: right-drag orbits, WASD/QE moves, so parallax can be checked without a phone.</summary>
    public class DesktopOrbitCamera : MonoBehaviour
    {
        Vector3 m_Target = new Vector3(0f, 0f, 0.02f);
        float m_Yaw, m_Pitch = 40f, m_Distance = 0.62f;

        void Start()
        {
            var e = transform.eulerAngles;
            m_Yaw = e.y;
            m_Pitch = e.x;
            m_Distance = Vector3.Distance(transform.position, m_Target);
        }

        void LateUpdate()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var d = mouse.delta.ReadValue();
                m_Yaw += d.x * 0.25f;
                m_Pitch = Mathf.Clamp(m_Pitch - d.y * 0.25f, 10f, 85f);
            }
            if (kb != null)
            {
                var rot = Quaternion.Euler(0f, m_Yaw, 0f);
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed) move += rot * Vector3.forward;
                if (kb.sKey.isPressed) move -= rot * Vector3.forward;
                if (kb.dKey.isPressed) move += rot * Vector3.right;
                if (kb.aKey.isPressed) move -= rot * Vector3.right;
                m_Target += move * 0.4f * Time.deltaTime;
                if (kb.eKey.isPressed) m_Distance = Mathf.Max(0.2f, m_Distance - 0.5f * Time.deltaTime);
                if (kb.qKey.isPressed) m_Distance = Mathf.Min(2f, m_Distance + 0.5f * Time.deltaTime);
            }
            var q = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            transform.SetPositionAndRotation(m_Target - q * Vector3.forward * m_Distance, q);
        }
    }
}
