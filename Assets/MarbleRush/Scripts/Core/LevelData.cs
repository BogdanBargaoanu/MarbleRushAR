using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    public enum PieceType { Ramp, Bridge, Bumper, Booster }

    /// <summary>Static definition of one level, in playfield-local metres.</summary>
    public class LevelDef
    {
        public string Name;
        public string Goal;
        public Vector2 StartPos;
        public float StartYaw;
        public Vector2 GoalPos;
        public List<Vector3> Coins = new List<Vector3>();
        public int PieceBudget;
        public int ParPieces;
        public PieceType[] Allowed;
        public bool ObstacleTools;
        public bool RequiresObstacle;

        // Optional gate puzzle
        public bool HasGate;
        public Vector2 SwitchPos;
        public float SwitchYaw;

        public string BuildHint;
    }

    public static class LevelData
    {
        static List<LevelDef> s_Levels;

        public static IReadOnlyList<LevelDef> Levels
        {
            get
            {
                if (s_Levels == null) s_Levels = Create();
                return s_Levels;
            }
        }

        static float CoinY => GameConfig.MarbleRadius + 0.002f;

        static List<LevelDef> Create()
        {
            var list = new List<LevelDef>();

            // Level 1 - Tutorial: one ramp from the start platform rolls the marble straight into the cup.
            list.Add(new LevelDef
            {
                Name = "1 - Tutorial",
                Goal = "Place one ramp at the start platform and roll the marble into the goal cup.",
                StartPos = new Vector2(-0.20f, 0f),
                StartYaw = 90f,
                GoalPos = new Vector2(0.21f, 0f),
                Coins = { new Vector3(0.11f, CoinY, 0f), new Vector3(0.155f, CoinY, 0f) },
                PieceBudget = 2,
                ParPieces = 1,
                Allowed = new[] { PieceType.Ramp, PieceType.Bridge },
                BuildHint = "Select Ramp, then tap next to the start platform (S). It snaps into place.",
            });

            // Level 2 - Obstacle: the cup is off to the side; a real object has to deflect the marble.
            list.Add(new LevelDef
            {
                Name = "2 - Real Obstacle",
                Goal = "Put a real object (mug, book) on the table, register it, and bounce the marble off it into the cup.",
                StartPos = new Vector2(-0.20f, -0.10f),
                StartYaw = 90f,
                GoalPos = new Vector2(0.13f, 0.13f),
                Coins = { new Vector3(0.10f, CoinY, -0.10f), new Vector3(0.13f, CoinY, 0.04f) },
                PieceBudget = 2,
                ParPieces = 1,
                Allowed = new[] { PieceType.Ramp, PieceType.Bridge },
                ObstacleTools = true,
                RequiresObstacle = true,
                BuildHint = "Place a real object in the marble's path, then tap Scan Object (or Add Box) to register it.",
            });

            // Level 3 - Chain: switch opens the gate, a booster turns the marble into the fenced cup.
            list.Add(new LevelDef
            {
                Name = "3 - Chain Reaction",
                Goal = "Roll over the switch to open the gate, then steer into the fenced cup with a booster or bumper.",
                StartPos = new Vector2(-0.20f, 0.12f),
                StartYaw = 90f,
                GoalPos = new Vector2(0.20f, -0.12f),
                Coins = { new Vector3(0.155f, CoinY, 0.12f), new Vector3(0.20f, CoinY, 0.0f) },
                PieceBudget = 4,
                ParPieces = 2,
                Allowed = new[] { PieceType.Ramp, PieceType.Bridge, PieceType.Bumper, PieceType.Booster },
                ObstacleTools = true,
                HasGate = true,
                SwitchPos = new Vector2(0.10f, 0.12f),
                SwitchYaw = 90f,
                BuildHint = "The gate opens when the marble rolls over the red switch. Boosters set the marble's direction.",
            });

            return list;
        }
    }
}
