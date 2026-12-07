using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>A virtual building piece (ramp, bridge, bumper, booster).</summary>
    public class Piece : Placeable
    {
        public PieceType Type { get; private set; }
        public bool HasEntry { get; private set; }
        public Socket Entry { get; private set; }
        public bool HasExit { get; private set; }
        public Socket Exit { get; private set; }

        /// <summary>The exit socket this piece is snapped to (null when free).</summary>
        public SocketRef SnappedTo { get; set; }

        Vector3 m_FootHalf, m_FootCenter;

        public override Vector3 FootprintHalf => m_FootHalf;
        public override Vector3 FootprintCenter => m_FootCenter;

        public override Color BaseColor
        {
            get
            {
                switch (Type)
                {
                    case PieceType.Bumper: return GameConfig.BumperColor;
                    case PieceType.Booster: return GameConfig.BoosterColor;
                    default: return GameConfig.TrackColor;
                }
            }
        }

        public static string DisplayName(PieceType t)
        {
            switch (t)
            {
                case PieceType.Ramp: return "Ramp";
                case PieceType.Bridge: return "Bridge";
                case PieceType.Bumper: return "Bumper";
                default: return "Booster";
            }
        }

        public static Piece Create(PieceType type, Playfield field)
        {
            var go = new GameObject(DisplayName(type));
            go.transform.SetParent(field.PiecesRoot, false);
            var piece = go.AddComponent<Piece>();
            piece.Field = field;
            piece.Type = type;
            piece.Build();
            return piece;
        }

        void Build()
        {
            var a = GameAssets.I;
            float W = GameConfig.TrackWidth, T = GameConfig.PlankThickness, H = GameConfig.StartHeight;
            float RH = GameConfig.RailHeight, RT = GameConfig.RailThickness;

            switch (Type)
            {
                case PieceType.Ramp:
                {
                    float L = GameConfig.RampLength;
                    float slope = Mathf.Sqrt(L * L + H * H);
                    float angle = Mathf.Atan2(H, L) * Mathf.Rad2Deg;
                    var rot = Quaternion.Euler(angle, 0f, 0f);
                    var up = rot * Vector3.up;
                    var topCenter = new Vector3(0f, H * 0.5f, 0f);
                    Solid(Shapes.Box(transform, "Plank", topCenter - up * (T * 0.5f), rot, new Vector3(W, T, slope + 0.004f), a.Track, true, a.TrackPhysics));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var railPos = topCenter + up * ((RH - T) * 0.5f) + new Vector3(s * (W + RT) * 0.5f, 0f, 0f) + rot * new Vector3(0, 0, 0.006f);
                        Solid(Shapes.Box(transform, "Rail", railPos, rot, new Vector3(RT, RH + T, slope - 0.03f), a.Rail, true, a.TrackPhysics));
                        // Support leg under the high end (visual only).
                        float legH = H - 0.006f;
                        Shapes.Box(transform, "Leg", new Vector3(s * W * 0.38f, legH * 0.5f, -L * 0.5f + 0.012f), Quaternion.identity,
                            new Vector3(0.008f, legH, 0.008f), a.Rail, false);
                    }
                    HasEntry = true; Entry = new Socket { LocalPos = new Vector3(0f, H, -L * 0.5f), LocalYaw = 0f };
                    HasExit = true; Exit = new Socket { LocalPos = new Vector3(0f, 0f, L * 0.5f), LocalYaw = 0f };
                    m_FootCenter = new Vector3(0f, H * 0.5f, 0f);
                    m_FootHalf = new Vector3(W * 0.5f + RT, H * 0.5f, L * 0.5f - 0.014f);
                    break;
                }
                case PieceType.Bridge:
                {
                    float L = GameConfig.BridgeLength;
                    Solid(Shapes.Box(transform, "Deck", new Vector3(0f, H - T * 0.5f, 0f), Quaternion.identity,
                        new Vector3(W, T, L + 0.004f), a.Track, true, a.TrackPhysics));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Solid(Shapes.Box(transform, "Rail", new Vector3(s * (W + RT) * 0.5f, H + (RH - T) * 0.5f, 0f), Quaternion.identity,
                            new Vector3(RT, RH + T, L - 0.02f), a.Rail, true, a.TrackPhysics));
                        for (int e = -1; e <= 1; e += 2)
                        {
                            float legH = H - T;
                            Shapes.Box(transform, "Pillar", new Vector3(s * W * 0.38f, legH * 0.5f, e * (L * 0.5f - 0.015f)), Quaternion.identity,
                                new Vector3(0.009f, legH, 0.009f), a.Rail, false);
                        }
                    }
                    HasEntry = true; Entry = new Socket { LocalPos = new Vector3(0f, H, -L * 0.5f), LocalYaw = 0f };
                    HasExit = true; Exit = new Socket { LocalPos = new Vector3(0f, H, L * 0.5f), LocalYaw = 0f };
                    m_FootCenter = new Vector3(0f, H * 0.5f, 0f);
                    m_FootHalf = new Vector3(W * 0.5f + RT, H * 0.5f, L * 0.5f - 0.012f);
                    break;
                }
                case PieceType.Bumper:
                {
                    float R = GameConfig.BumperRadius, BH = GameConfig.BumperHeight;
                    var body = Shapes.Cylinder(transform, "Body", new Vector3(0f, BH * 0.5f, 0f), R, BH, a.Bumper, true, a.BumperPhysics);
                    Solid(body);
                    var cap = Shapes.Cylinder(transform, "Cap", new Vector3(0f, BH + 0.002f, 0f), R * 0.75f, 0.004f, a.BumperTop, false);
                    cap.transform.SetParent(body.transform, true);
                    var ring = Shapes.Cylinder(transform, "Ring", new Vector3(0f, BH * 0.5f, 0f), R * 1.06f, BH * 0.35f, a.BumperTop, false);
                    ring.transform.SetParent(body.transform, true);
                    var bumper = body.AddComponent<Bumper>();
                    bumper.Visual = body.transform;
                    m_FootCenter = new Vector3(0f, BH * 0.5f, 0f);
                    m_FootHalf = new Vector3(R, BH * 0.5f, R);
                    break;
                }
                case PieceType.Booster:
                {
                    float L = GameConfig.BoosterLength, BW = GameConfig.BoosterWidth;
                    Shapes.Box(transform, "Pad", new Vector3(0f, 0.001f, 0f), Quaternion.identity, new Vector3(BW, 0.002f, L), a.Booster, false);
                    var arrows = new List<Renderer>();
                    for (int i = 0; i < 3; i++)
                    {
                        float z = -L * 0.3f + i * L * 0.3f;
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var bar = Shapes.Box(transform, "Chevron", new Vector3(s * BW * 0.17f, 0.0025f, z), Quaternion.Euler(0f, -s * 45f, 0f),
                                new Vector3(0.006f, 0.002f, BW * 0.45f), a.BoosterArrow, false);
                            arrows.Add(bar.GetComponent<Renderer>());
                        }
                    }
                    var trig = Shapes.Empty(transform, "Trigger", new Vector3(0f, 0.02f, 0f));
                    var box = trig.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(BW, 0.04f, L);
                    trig.AddComponent<PlayfieldSolid>();
                    var booster = trig.AddComponent<Booster>();
                    booster.Arrows = arrows;
                    HasEntry = true; Entry = new Socket { LocalPos = new Vector3(0f, 0f, -L * 0.5f), LocalYaw = 0f };
                    HasExit = true; Exit = new Socket { LocalPos = new Vector3(0f, 0f, L * 0.5f), LocalYaw = 0f };
                    m_FootCenter = new Vector3(0f, 0.01f, 0f);
                    m_FootHalf = new Vector3(BW * 0.5f, 0.01f, L * 0.5f - 0.01f);
                    break;
                }
            }
            CacheRenderers();
        }

        static void Solid(GameObject go) => go.AddComponent<PlayfieldSolid>();

        /// <summary>Exit socket transformed into playfield-local space.</summary>
        public bool TryGetExitLocal(out Vector3 pos, out float yaw)
        {
            pos = default; yaw = 0f;
            if (!HasExit) return false;
            pos = transform.localPosition + transform.localRotation * Exit.LocalPos;
            yaw = Yaw + Exit.LocalYaw;
            return true;
        }

        public Vector3 EntryLocalOffset(float yaw) => Quaternion.Euler(0f, yaw, 0f) * new Vector3(Entry.LocalPos.x, 0f, Entry.LocalPos.z);
    }

    /// <summary>Identifies an exit socket in the playfield (start platform or a piece).</summary>
    public class SocketRef
    {
        public Placeable Owner;      // null for the start platform
        public Vector3 LocalPos;     // playfield-local, y = height
        public float Yaw;
    }
}
