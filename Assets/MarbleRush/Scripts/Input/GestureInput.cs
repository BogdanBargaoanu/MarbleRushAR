using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace MarbleRush
{
    /// <summary>
    /// Turns raw touches (or the mouse in the editor) into the gestures from the
    /// Phase I interaction table: tap, one-finger drag, long press, two-finger twist and pinch.
    /// Touches that start on UI are ignored.
    /// </summary>
    public class GestureInput : MonoBehaviour
    {
        public event Action<Vector2> Tap;
        public event Action<Vector2> DragBegin;
        public event Action<Vector2> Drag;
        public event Action<Vector2> DragEnd;
        public event Action<Vector2> LongPress;
        public event Action<float> Twist;          // degrees, positive = counter-clockwise on screen
        public event Action<float> Pinch;          // scale ratio since last frame
        public event Action TwoFingerBegin;
        public event Action TwoFingerEnd;

        const float DragThresholdInches = 0.08f;
        const float LongPressTime = 0.6f;

        bool m_Down, m_Dragging, m_LongFired, m_Blocked, m_TwoFinger;
        Vector2 m_StartPos;
        float m_StartTime;
        float m_PrevAngle, m_PrevDist;

        float DragThreshold => Mathf.Max(12f, (Screen.dpi > 0 ? Screen.dpi : 160f) * DragThresholdInches);

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
        }

        void Update()
        {
            var touches = Touch.activeTouches;
            if (touches.Count > 0) HandleTouches(touches);
            else if (m_TwoFinger) EndTwoFinger();
            else HandlePointer();
        }

        void HandleTouches(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            if (touches.Count >= 2)
            {
                var a = touches[0].screenPosition;
                var b = touches[1].screenPosition;
                var d = b - a;
                float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                float dist = d.magnitude;
                if (!m_TwoFinger)
                {
                    // A drag in progress ends when the second finger lands.
                    if (m_Dragging) DragEnd?.Invoke(touches[0].screenPosition);
                    m_Dragging = false;
                    m_Down = false;
                    m_TwoFinger = true;
                    m_Blocked = IsOverUI(a) || IsOverUI(b);
                    m_PrevAngle = angle;
                    m_PrevDist = dist;
                    if (!m_Blocked) TwoFingerBegin?.Invoke();
                    return;
                }
                if (m_Blocked) return;
                float dAngle = Mathf.DeltaAngle(m_PrevAngle, angle);
                if (Mathf.Abs(dAngle) > 0.01f) Twist?.Invoke(dAngle);
                if (m_PrevDist > 1f && dist > 1f) Pinch?.Invoke(dist / m_PrevDist);
                m_PrevAngle = angle;
                m_PrevDist = dist;
                return;
            }

            if (m_TwoFinger)
            {
                // Wait until all fingers lift before accepting new one-finger gestures.
                var t = touches[0];
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    EndTwoFinger();
                return;
            }

            var touch = touches[0];
            bool pressed = touch.phase != UnityEngine.InputSystem.TouchPhase.Ended && touch.phase != UnityEngine.InputSystem.TouchPhase.Canceled;
            Pointer(touch.screenPosition, pressed);
        }

        void EndTwoFinger()
        {
            if (!m_Blocked) TwoFingerEnd?.Invoke();
            m_TwoFinger = false;
            m_Blocked = false;
            m_Down = false;
            m_Dragging = false;
        }

        void HandlePointer()
        {
            var mouse = Mouse.current;
            if (mouse == null) { if (m_Down) Pointer(m_StartPos, false); return; }
            var pos = mouse.position.ReadValue();
            Pointer(pos, mouse.leftButton.isPressed);

            // Editor helpers: scroll wheel = rotate 15 degrees, Ctrl+scroll = resize.
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !IsOverUI(pos))
            {
                var kb = Keyboard.current;
                if (kb != null && kb.ctrlKey.isPressed) Pinch?.Invoke(scroll > 0 ? 1.05f : 1f / 1.05f);
                else Twist?.Invoke(scroll > 0 ? GameConfig.RotateStep : -GameConfig.RotateStep);
            }
        }

        void Pointer(Vector2 pos, bool pressed)
        {
            if (pressed && !m_Down)
            {
                m_Down = true;
                m_Dragging = false;
                m_LongFired = false;
                m_StartPos = pos;
                m_StartTime = Time.unscaledTime;
                m_Blocked = IsOverUI(pos);
                return;
            }
            if (!m_Down) return;

            if (pressed)
            {
                if (m_Blocked) return;
                if (!m_Dragging && !m_LongFired && (pos - m_StartPos).magnitude > DragThreshold)
                {
                    m_Dragging = true;
                    DragBegin?.Invoke(m_StartPos);
                }
                if (m_Dragging) Drag?.Invoke(pos);
                else if (!m_LongFired && Time.unscaledTime - m_StartTime > LongPressTime)
                {
                    m_LongFired = true;
                    LongPress?.Invoke(pos);
                }
                return;
            }

            // Released
            m_Down = false;
            if (m_Blocked) { m_Blocked = false; return; }
            if (m_Dragging) DragEnd?.Invoke(pos);
            else if (!m_LongFired) Tap?.Invoke(pos);
            m_Dragging = false;
        }

        static readonly List<RaycastResult> s_Results = new List<RaycastResult>();

        public static bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screenPos };
            s_Results.Clear();
            es.RaycastAll(data, s_Results);
            return s_Results.Count > 0;
        }
    }
}
