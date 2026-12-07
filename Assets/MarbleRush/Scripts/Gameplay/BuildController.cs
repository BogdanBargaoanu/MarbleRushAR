using System;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Build-phase interaction: placing new pieces from the toolbar, selecting, dragging
    /// (with ghost preview and socket snapping), twisting to rotate in 15 degree steps,
    /// long-press / button delete, and editing real-object proxy boxes.
    /// </summary>
    public class BuildController : MonoBehaviour
    {
        public GameManager Game;
        public GestureInput Gestures;

        public bool Active { get; set; }
        public Placeable Selected { get; private set; }
        public Placeable PendingNew { get; private set; }
        public PieceType? PendingType { get; private set; }

        public event Action Changed;   // selection / piece count changed
        public event Action<string> Message;

        Playfield Field => Game.Field;
        Camera Cam => Game.AR.Cam;

        bool m_Dragging;
        Placeable m_DragTarget;
        Vector2 m_DragOffset;
        Vector2 m_RevertPos;
        float m_RevertYaw;
        SocketRef m_RevertSnap;
        float m_TwistAccum;
        bool m_Twisting;

        void OnEnable()
        {
            Gestures.Tap += OnTap;
            Gestures.DragBegin += OnDragBegin;
            Gestures.Drag += OnDrag;
            Gestures.DragEnd += OnDragEnd;
            Gestures.LongPress += OnLongPress;
            Gestures.Twist += OnTwist;
            Gestures.Pinch += OnPinch;
            Gestures.TwoFingerBegin += OnTwoBegin;
            Gestures.TwoFingerEnd += OnTwoEnd;
        }

        void OnDisable()
        {
            Gestures.Tap -= OnTap;
            Gestures.DragBegin -= OnDragBegin;
            Gestures.Drag -= OnDrag;
            Gestures.DragEnd -= OnDragEnd;
            Gestures.LongPress -= OnLongPress;
            Gestures.Twist -= OnTwist;
            Gestures.Pinch -= OnPinch;
            Gestures.TwoFingerBegin -= OnTwoBegin;
            Gestures.TwoFingerEnd -= OnTwoEnd;
        }

        // ------------------------------------------------------------------ public API (toolbar / buttons)

        public int PiecesUsed => Field != null ? Field.Pieces().Count : 0;
        public int PiecesLeft => Game.Level == null ? 0 : Game.Level.PieceBudget - PiecesUsed;

        public void BeginPlace(PieceType type)
        {
            if (!Active || Field == null) return;
            if (PendingType == type) { CancelPending(); return; }
            CancelPending();
            if (PiecesLeft <= 0)
            {
                Message?.Invoke("No pieces left - delete one first (long press).");
                AudioManager.Play(Sfx.Fail, 0.4f, 1.6f);
                return;
            }
            Select(null);
            var piece = Piece.Create(type, Field);
            PendingNew = piece;
            PendingType = type;
            piece.SetGhost(true, false);
            piece.SnappedTo = null;
            FollowReticle();
            AudioManager.Play(Sfx.Click);
            Changed?.Invoke();
        }

        public void BeginAddBox()
        {
            if (!Active || Field == null) return;
            CancelPending();
            Select(null);
            var o = RealObstacle.Create(Field, Vector2.zero, 0f, new Vector3(0.08f, 0.1f, 0.08f), false);
            o.SetGhost(true, false);
            PendingNew = o;
            PendingType = null;
            FollowReticle();
            AudioManager.Play(Sfx.Click);
            Message?.Invoke("Move the box over the real object and tap to register it. Pinch to resize.");
            Changed?.Invoke();
        }

        public void CancelPending()
        {
            if (PendingNew != null) Destroy(PendingNew.gameObject);
            PendingNew = null;
            PendingType = null;
            Changed?.Invoke();
        }

        public void Select(Placeable p)
        {
            if (Selected != null && Selected) Selected.SetSelected(false);
            Selected = p;
            if (Selected != null) Selected.SetSelected(true);
            Changed?.Invoke();
        }

        public void DeleteSelected()
        {
            if (Selected == null) return;
            var p = Selected;
            Select(null);
            p.transform.SetParent(null, true); // leaves the piece list immediately
            p.OnDeleted();
            Changed?.Invoke();
        }

        public void RotateSelected(float degrees)
        {
            var target = PendingNew != null ? PendingNew : Selected;
            if (target == null) return;
            bool wasGhost = target.IsGhost;
            if (!wasGhost) StoreRevert(target);
            ApplyPose(target, target.LocalPos2, target.Yaw + degrees, keepSnap: true);
            AudioManager.Play(Sfx.Tick);
            Haptics.Light();
            if (!wasGhost) CommitOrRevert(target, silent: true);
        }

        public void ResizeSelected(Vector3 delta)
        {
            if (!(Selected is RealObstacle o)) return;
            o.SetSize(o.Size + delta);
            AudioManager.Play(Sfx.Tick);
        }

        /// <summary>Called after a scan to select the new obstacle.</summary>
        public void AdoptObstacle(RealObstacle o)
        {
            CancelPending();
            Select(o);
        }

        public void ClearAll()
        {
            CancelPending();
            Select(null);
            m_Dragging = false;
            m_DragTarget = null;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (!Active || Field == null) return;
            if (PendingNew != null && !m_Dragging) FollowReticle();
        }

        void FollowReticle()
        {
            if (PendingNew == null) return;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (!Field.RaycastTable(Cam.ScreenPointToRay(center), out var local)) return;
            ApplyPose(PendingNew, new Vector2(local.x, local.z), PendingNew.Yaw, keepSnap: false);
        }

        // ------------------------------------------------------------------ gestures

        Placeable PickAt(Vector2 screen)
        {
            var ray = Cam.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 5f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var p = h.collider.GetComponentInParent<Placeable>();
                if (p != null && p != PendingNew && p.transform.parent != null) return p;
            }
            // Generous fallback: nearest placeable footprint to the touched table point.
            if (Field.RaycastTable(ray, out var local))
            {
                Placeable best = null;
                float bestD = 0.035f;
                foreach (Transform t in Field.PiecesRoot) Consider(t, local, ref best, ref bestD);
                foreach (Transform t in Field.ObstaclesRoot) Consider(t, local, ref best, ref bestD);
                return best;
            }
            return null;
        }

        void Consider(Transform t, Vector3 local, ref Placeable best, ref float bestD)
        {
            var p = t.GetComponent<Placeable>();
            if (p == null || p == PendingNew) return;
            var c = Field.ToLocal(p.transform.TransformPoint(p.FootprintCenter));
            float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(local.x, local.z)) -
                      Mathf.Min(p.FootprintHalf.x, p.FootprintHalf.z);
            if (d < bestD) { bestD = d; best = p; }
        }

        void OnTap(Vector2 screen)
        {
            if (!Active || Field == null) return;
            if (PendingNew != null)
            {
                if (Field.RaycastTable(Cam.ScreenPointToRay(screen), out var local))
                    ApplyPose(PendingNew, new Vector2(local.x, local.z), PendingNew.Yaw, keepSnap: false);
                TryCommitPending();
                return;
            }
            var picked = PickAt(screen);
            if (picked != null)
            {
                Select(picked == Selected ? null : picked);
                AudioManager.Play(Sfx.Tick);
            }
            else Select(null);
        }

        void TryCommitPending()
        {
            var p = PendingNew;
            if (p == null) return;
            if (!p.IsValid)
            {
                Message?.Invoke(p is RealObstacle ? "The box overlaps something - move it." : "Can't place here: overlapping or off the table.");
                AudioManager.Play(Sfx.Fail, 0.35f, 1.8f);
                Haptics.Light();
                return;
            }
            PendingNew = null;
            PendingType = null;
            p.SetGhost(false, true);
            Tween.PopIn(p.transform, 0.28f);
            AudioManager.Play(Sfx.Pop);
            Haptics.Light();
            Fx.Ring(p.transform.position, p.BaseColor, 0.05f * Field.Scale);
            Select(p);
            if (p is RealObstacle) Game.OnObstacleRegistered(p as RealObstacle);
            Changed?.Invoke();
        }

        void OnDragBegin(Vector2 screen)
        {
            if (!Active || Field == null) return;
            Placeable target = PendingNew;
            if (target == null)
            {
                target = PickAt(screen);
                if (target == null) return;
                Select(target);
                StoreRevert(target);
                target.SetGhost(true, true);
            }
            m_Dragging = true;
            m_DragTarget = target;
            if (Field.RaycastTable(Cam.ScreenPointToRay(screen), out var local))
                m_DragOffset = target.LocalPos2 - new Vector2(local.x, local.z);
            else m_DragOffset = Vector2.zero;
            if (target == PendingNew) m_DragOffset = Vector2.zero;
        }

        void OnDrag(Vector2 screen)
        {
            if (!m_Dragging || m_DragTarget == null) return;
            if (!Field.RaycastTable(Cam.ScreenPointToRay(screen), out var local)) return;
            ApplyPose(m_DragTarget, new Vector2(local.x, local.z) + m_DragOffset, m_DragTarget.Yaw, keepSnap: false);
        }

        void OnDragEnd(Vector2 screen)
        {
            if (!m_Dragging) return;
            m_Dragging = false;
            var t = m_DragTarget;
            m_DragTarget = null;
            if (t == null) return;
            if (t == PendingNew) return; // new pieces are committed by a tap
            CommitOrRevert(t, silent: false);
        }

        void OnLongPress(Vector2 screen)
        {
            if (!Active || Field == null || PendingNew != null) return;
            var p = PickAt(screen);
            if (p == null) return;
            Select(p);
            DeleteSelected();
        }

        void OnTwoBegin()
        {
            m_TwistAccum = 0f;
            var target = PendingNew != null ? PendingNew : Selected;
            if (!Active || target == null) return;
            m_Twisting = true;
            if (!target.IsGhost)
            {
                StoreRevert(target);
                target.SetGhost(true, true);
            }
        }

        void OnTwoEnd()
        {
            if (!m_Twisting) return;
            m_Twisting = false;
            var target = Selected;
            if (target != null && target != PendingNew && target.IsGhost) CommitOrRevert(target, silent: true);
        }

        void OnTwist(float degrees)
        {
            if (!Active) return;
            var target = PendingNew != null ? PendingNew : Selected;
            if (target == null) return;
            m_TwistAccum += degrees;
            bool mouseStep = Mathf.Abs(Mathf.Abs(degrees) - GameConfig.RotateStep) < 0.01f;
            while (Mathf.Abs(m_TwistAccum) >= GameConfig.RotateStep)
            {
                float step = Mathf.Sign(m_TwistAccum) * GameConfig.RotateStep;
                m_TwistAccum -= step;
                // Counter-clockwise on screen = counter-clockwise seen from above = negative Unity yaw.
                if (mouseStep && !m_Twisting) RotateSelected(-step);
                else
                {
                    ApplyPose(target, target.LocalPos2, target.Yaw - step, keepSnap: true);
                    AudioManager.Play(Sfx.Tick);
                    Haptics.Light();
                }
            }
        }

        void OnPinch(float ratio)
        {
            if (!Active) return;
            var target = PendingNew != null ? PendingNew : Selected;
            if (target is RealObstacle o)
            {
                var s = o.Size;
                o.SetSize(new Vector3(s.x * ratio, s.y, s.z * ratio));
                ApplyPose(o, o.LocalPos2, o.Yaw, keepSnap: false);
            }
        }

        // ------------------------------------------------------------------ pose, snapping, validation

        void StoreRevert(Placeable p)
        {
            m_RevertPos = p.LocalPos2;
            m_RevertYaw = p.Yaw;
            m_RevertSnap = (p as Piece)?.SnappedTo;
        }

        void CommitOrRevert(Placeable p, bool silent)
        {
            if (p.IsValid)
            {
                p.SetGhost(false, true);
                if (!silent) { AudioManager.Play(Sfx.Placed); Haptics.Light(); }
            }
            else
            {
                p.SetPose(m_RevertPos, m_RevertYaw);
                if (p is Piece piece) piece.SnappedTo = m_RevertSnap;
                p.SetGhost(false, true);
                Message?.Invoke("Invalid position - piece moved back.");
                AudioManager.Play(Sfx.Fail, 0.35f, 1.8f);
            }
            Changed?.Invoke();
        }

        /// <summary>Positions a placeable, applying socket snapping for track pieces, then validates.</summary>
        public void ApplyPose(Placeable p, Vector2 desired, float yaw, bool keepSnap)
        {
            yaw = Mathf.Round(yaw / GameConfig.RotateStep) * GameConfig.RotateStep;
            if (p is Piece piece && piece.HasEntry)
            {
                SocketRef snap = null;
                if (keepSnap && piece.SnappedTo != null) snap = piece.SnappedTo;
                else
                {
                    var entry = desired + ToXZ(piece.EntryLocalOffset(yaw));
                    float best = GameConfig.SnapDistance;
                    foreach (var s in Field.ExitSockets(piece))
                    {
                        if (Mathf.Abs(s.LocalPos.y - piece.Entry.LocalPos.y) > GameConfig.SnapHeightTolerance) continue;
                        if (s.Owner is Piece op && op.SnappedTo != null && op.SnappedTo.Owner == piece) continue;
                        float d = Vector2.Distance(entry, new Vector2(s.LocalPos.x, s.LocalPos.z));
                        if (d < best) { best = d; snap = s; }
                    }
                }
                if (snap != null)
                {
                    float rel = Mathf.Clamp(Mathf.DeltaAngle(snap.Yaw, yaw), -GameConfig.MaxSnappedYawOffset, GameConfig.MaxSnappedYawOffset);
                    if (!keepSnap && piece.SnappedTo != snap) rel = 0f; // first snap aligns with the track
                    yaw = snap.Yaw + Mathf.Round(rel / GameConfig.RotateStep) * GameConfig.RotateStep;
                    desired = new Vector2(snap.LocalPos.x, snap.LocalPos.z) - ToXZ(piece.EntryLocalOffset(yaw));
                    if (piece.SnappedTo != snap && piece.IsGhost) AudioManager.Play(Sfx.Tick, 0.6f, 1.4f);
                }
                piece.SnappedTo = snap;
                p.SetPose(desired, yaw);
                bool valid = p.InsidePlayfield() && !p.Overlaps(snap?.Owner);
                p.SetGhost(p.IsGhost, valid);
                return;
            }

            p.SetPose(desired, yaw);
            bool ok = p.InsidePlayfield() && !p.Overlaps();
            p.SetGhost(p.IsGhost, ok);
        }

        static Vector2 ToXZ(Vector3 v) => new Vector2(v.x, v.z);
    }
}
