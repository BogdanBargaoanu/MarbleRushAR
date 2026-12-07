using UnityEngine;

namespace MarbleRush
{
    /// <summary>
    /// Central registry of materials (created as assets by the editor setup so their
    /// shaders are included in builds) plus runtime-generated sprites and physics materials.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameAssets : MonoBehaviour
    {
        public static GameAssets I { get; private set; }

        [Header("Lit materials")]
        public Material Track;
        public Material Rail;
        public Material Start;
        public Material Goal;
        public Material GoalInner;
        public Material Flag;
        public Material Marble;
        public Material Bumper;
        public Material BumperTop;
        public Material Booster;
        public Material BoosterArrow;
        public Material Coin;
        public Material Gate;
        public Material Switch;
        public Material Fence;

        [Header("Special shaders")]
        public Material Ghost;
        public Material ShadowCatcher;
        public Material Grid;
        public Material Line;
        public Material Particle;
        public Material ObstacleFill;

        public PhysicsMaterial MarblePhysics { get; private set; }
        public PhysicsMaterial TrackPhysics { get; private set; }
        public PhysicsMaterial GroundPhysics { get; private set; }
        public PhysicsMaterial BumperPhysics { get; private set; }
        public PhysicsMaterial ObstaclePhysics { get; private set; }

        public Sprite RoundedSprite { get; private set; }
        public Sprite CircleSprite { get; private set; }
        public Sprite StarSprite { get; private set; }
        public Font UIFont { get; private set; }

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
            EnsureDefaults();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        public void EnsureDefaults()
        {
            Track = Track ? Track : Lit(GameConfig.TrackColor, 0.6f);
            Rail = Rail ? Rail : Lit(GameConfig.RailColor, 0.5f);
            Start = Start ? Start : Lit(GameConfig.StartColor, 0.5f);
            Goal = Goal ? Goal : Lit(GameConfig.GoalColor, 0.5f);
            GoalInner = GoalInner ? GoalInner : Lit(new Color(0.05f, 0.12f, 0.08f), 0.2f);
            Flag = Flag ? Flag : Lit(new Color(1f, 0.35f, 0.2f), 0.3f, emission: new Color(0.3f, 0.06f, 0.03f));
            Marble = Marble ? Marble : Lit(GameConfig.MarbleColor, 0.92f, 0.1f);
            Bumper = Bumper ? Bumper : Lit(GameConfig.BumperColor, 0.7f, emission: GameConfig.BumperColor * 0.25f);
            BumperTop = BumperTop ? BumperTop : Lit(Color.white, 0.8f);
            Booster = Booster ? Booster : Lit(new Color(0.18f, 0.18f, 0.22f), 0.6f);
            BoosterArrow = BoosterArrow ? BoosterArrow : Lit(GameConfig.BoosterColor, 0.6f, emission: GameConfig.BoosterColor * 0.6f);
            Coin = Coin ? Coin : Lit(GameConfig.CoinColor, 0.85f, 0.9f, GameConfig.CoinColor * 0.25f);
            Gate = Gate ? Gate : Lit(GameConfig.GateColor, 0.5f, emission: GameConfig.GateColor * 0.15f);
            Switch = Switch ? Switch : Lit(GameConfig.SwitchColor, 0.5f, emission: GameConfig.SwitchColor * 0.3f);
            Fence = Fence ? Fence : Lit(new Color(0.75f, 0.85f, 1f), 0.5f);

            Ghost = Ghost ? Ghost : Special("MarbleRush/Ghost", GameConfig.ValidColor);
            ShadowCatcher = ShadowCatcher ? ShadowCatcher : Special("MarbleRush/ShadowCatcher", Color.black);
            Grid = Grid ? Grid : Special("MarbleRush/PlaneGrid", new Color(0.4f, 0.75f, 1f, 0.6f));
            Line = Line ? Line : Special("MarbleRush/Particle", Color.white);
            Particle = Particle ? Particle : Special("MarbleRush/Particle", Color.white);
            ObstacleFill = ObstacleFill ? ObstacleFill : Special("MarbleRush/Ghost", new Color(1f, 0.55f, 0.15f, 0.18f));
            if (Particle.mainTexture == null)
                Particle = new Material(Particle) { mainTexture = SpriteFactory.SoftDot(64) };

            MarblePhysics = Phys("Marble", 0.45f, 0.35f, 0.15f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Maximum);
            TrackPhysics = Phys("Track", 0.35f, 0.3f, 0.05f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);
            GroundPhysics = Phys("Ground", 0.5f, 0.45f, 0.1f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);
            BumperPhysics = Phys("Bumper", 0.1f, 0.1f, 0.9f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
            ObstaclePhysics = Phys("Obstacle", 0.08f, 0.08f, 0.7f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);

            UIFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RoundedSprite = SpriteFactory.RoundedRect(64, 22);
            CircleSprite = SpriteFactory.Circle(128);
            StarSprite = SpriteFactory.Star(128);
        }

        static PhysicsMaterial Phys(string name, float dyn, float stat, float bounce, PhysicsMaterialCombine friction,
            PhysicsMaterialCombine bounceCombine)
        {
            return new PhysicsMaterial(name)
            {
                dynamicFriction = dyn,
                staticFriction = stat,
                bounciness = bounce,
                frictionCombine = friction,
                bounceCombine = bounceCombine,
            };
        }

        public static Material Lit(Color c, float smoothness, float metallic = 0f, Color? emission = null)
        {
            var m = new Material(Shader.Find("Standard")) { color = c };
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        public static Material Special(string shader, Color c)
        {
            var s = Shader.Find(shader);
            if (s == null) s = Shader.Find("Sprites/Default");
            var m = new Material(s);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        /// <summary>Clone of the ghost material with a specific tint.</summary>
        public Material GhostTinted(Color c)
        {
            var m = new Material(Ghost);
            m.SetColor("_Color", c);
            return m;
        }
    }
}
