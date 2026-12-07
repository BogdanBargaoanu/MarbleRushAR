using UnityEngine;

namespace MarbleRush
{
    /// <summary>One-shot particle effects built in code (sparks, bursts, confetti, dissolve).</summary>
    public static class Fx
    {
        /// <summary>World-space scale multiplier so effects follow the playfield scale.</summary>
        public static float Scale = 1f;

        static ParticleSystem Create(Vector3 pos, string name, float lifetime, int maxParticles)
        {
            var go = new GameObject("FX_" + name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GameAssets.I != null ? GameAssets.I.Particle : null;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void FadeOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
        }

        /// <summary>Generic radial burst.</summary>
        public static void Burst(Vector3 pos, Color color, int count = 18, float speed = 0.35f, float size = 0.008f,
            float lifetime = 0.45f, float gravity = 0.1f)
        {
            float s = Scale;
            var ps = Create(pos, "Burst", lifetime, count);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f * s, speed * s);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f * s, size * s);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = gravity;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.005f * s;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            FadeOut(ps);
            ps.Play();
        }

        /// <summary>Bright fast sparks thrown out along a surface normal (real-object hits).</summary>
        public static void Sparks(Vector3 pos, Vector3 normal, int count = 22)
        {
            float s = Scale;
            var ps = Create(pos, "Sparks", 0.35f, count);
            ps.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * s, 0.7f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.002f * s, 0.005f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.5f, 0.1f));
            main.gravityModifier = 0.6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.002f * s;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1.5f;
            FadeOut(ps);
            ps.Play();
        }

        /// <summary>Colourful confetti fountain for reaching the goal.</summary>
        public static void Confetti(Vector3 pos)
        {
            float s = Scale;
            var ps = Create(pos, "Confetti", 1.6f, 120);
            ps.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * s, 0.9f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f * s, 0.009f * s);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.25f),
                new GradientColorKey(new Color(0.3f, 0.9f, 0.4f), 0.5f), new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.75f),
                new GradientColorKey(new Color(0.9f, 0.4f, 1f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            main.gravityModifier = 0.25f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.01f * s;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 70), new ParticleSystem.Burst(0.25f, 50) });
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f * s;
            noise.frequency = 2f;
            FadeOut(ps);
            ps.Play();
        }

        /// <summary>Soft upward fizz used when a piece is deleted.</summary>
        public static void Dissolve(Vector3 pos, Vector3 extents, Color color)
        {
            float s = Scale;
            var ps = Create(pos, "Dissolve", 0.7f, 50);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f * s, 0.08f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.003f * s, 0.008f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = -0.05f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = extents * 2f;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });
            FadeOut(ps);
            ps.Play();
        }

        /// <summary>Expanding ring flash on the ground (bumper hit, placement).</summary>
        public static void Ring(Vector3 pos, Color color, float radius = 0.04f)
        {
            float s = Scale;
            var ps = Create(pos, "Ring", 0.35f, 30);
            ps.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 3f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f * s);
            main.startColor = color;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.004f * s;
            shape.radiusThickness = 0f;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
            FadeOut(ps);
            ps.Play();
        }
    }
}
