using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Real-world dimensions (metres) and tuning values shared by every system.
    /// All level content lives in playfield-local space, so these sizes are the
    /// sizes the player sees on the real table at playfield scale 1.
    /// </summary>
    public static class GameConfig
    {
        // Playfield
        public const float PlayfieldWidth = 0.56f;   // local X
        public const float PlayfieldDepth = 0.42f;   // local Z
        public const float MinPlayfieldScale = 0.6f;
        public const float MaxPlayfieldScale = 2.0f;

        // Marble
        public const float MarbleRadius = 0.0125f;
        public const float MarbleMass = 0.03f;
        public const float LaunchSpeed = 0.16f;
        /// <summary>Deceleration (m/s^2) while rolling on the real table: cloth/wood is "slower" than the virtual track.</summary>
        public const float TableRollingResistance = 0.22f;

        // Track geometry
        public const float StartHeight = 0.08f;
        public const float StartSize = 0.08f;
        public const float RampLength = 0.24f;       // horizontal footprint
        public const float BridgeLength = 0.18f;
        public const float TrackWidth = 0.07f;
        public const float PlankThickness = 0.006f;
        public const float RailHeight = 0.018f;
        public const float RailThickness = 0.005f;

        public const float BumperRadius = 0.026f;
        public const float BumperHeight = 0.032f;
        public const float BumperMinSpeed = 0.75f;

        public const float BoosterLength = 0.10f;
        public const float BoosterWidth = 0.065f;
        public const float BoosterSpeed = 0.95f;

        public const float CoinRadius = 0.012f;
        public const float GoalRadius = 0.036f;
        public const float GoalCaptureRadius = 0.032f;

        // Physics (applied at runtime by GameManager)
        public const float Gravity = 4.5f;            // reduced "slow-motion" gravity reads better on camera
        public const float FixedTimeStep = 1f / 120f;
        public const float ContactOffset = 0.002f;
        public const float BounceThreshold = 0.12f;

        // Build rules
        public const float SnapDistance = 0.055f;
        public const float SnapHeightTolerance = 0.012f;
        public const float RotateStep = 15f;
        public const float MaxSnappedYawOffset = 45f;

        // Run rules
        public const float MaxRunTime = 25f;
        public const float StuckSpeed = 0.025f;
        public const float StuckTime = 1.6f;
        public const float FallDepth = 0.12f;

        // Scoring
        public const int CoinScore = 100;
        public const int GoalScore = 500;
        public const int SparePieceScore = 50;
        public const int RealHitScore = 50;

        // Colours (virtual objects blue as in the Phase I sketches, real obstacles orange)
        public static readonly Color TrackColor = new Color(0.25f, 0.52f, 0.95f);
        public static readonly Color RailColor = new Color(0.62f, 0.80f, 1.00f);
        public static readonly Color StartColor = new Color(0.20f, 0.42f, 0.85f);
        public static readonly Color GoalColor = new Color(0.25f, 0.85f, 0.45f);
        public static readonly Color MarbleColor = new Color(0.95f, 0.22f, 0.25f);
        public static readonly Color BumperColor = new Color(0.95f, 0.25f, 0.75f);
        public static readonly Color BoosterColor = new Color(1.00f, 0.60f, 0.10f);
        public static readonly Color CoinColor = new Color(1.00f, 0.80f, 0.20f);
        public static readonly Color GateColor = new Color(1.00f, 0.85f, 0.15f);
        public static readonly Color SwitchColor = new Color(0.95f, 0.30f, 0.20f);
        public static readonly Color ObstacleColor = new Color(1.00f, 0.55f, 0.15f);
        public static readonly Color ValidColor = new Color(0.20f, 1.00f, 0.40f, 0.45f);
        public static readonly Color InvalidColor = new Color(1.00f, 0.20f, 0.20f, 0.45f);
        public static readonly Color SelectColor = new Color(1.00f, 1.00f, 1.00f, 0.9f);
    }
}
