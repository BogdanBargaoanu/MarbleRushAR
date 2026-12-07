using System;
using System.Collections;
using UnityEngine;

namespace MarbleRush
{
    /// <summary>Minimal coroutine tweens used for pop, punch and dissolve animations.</summary>
    public class Tween : MonoBehaviour
    {
        static Tween s_Runner;

        static Tween Runner
        {
            get
            {
                if (s_Runner == null)
                {
                    var go = new GameObject("[Tween]");
                    DontDestroyOnLoad(go);
                    s_Runner = go.AddComponent<Tween>();
                }
                return s_Runner;
            }
        }

        public static Coroutine Run(float duration, Action<float> step, Action done = null)
        {
            return Runner.StartCoroutine(Routine(duration, step, done));
        }

        public static Coroutine Delay(float seconds, Action done)
        {
            return Runner.StartCoroutine(DelayRoutine(seconds, done));
        }

        static IEnumerator Routine(float duration, Action<float> step, Action done)
        {
            float t = 0f;
            while (t < duration)
            {
                step(t / duration);
                yield return null;
                t += Time.deltaTime;
            }
            step(1f);
            done?.Invoke();
        }

        static IEnumerator DelayRoutine(float seconds, Action done)
        {
            yield return new WaitForSeconds(seconds);
            done?.Invoke();
        }

        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        /// <summary>"Pop" in from zero scale with overshoot.</summary>
        public static void PopIn(Transform tr, float duration = 0.3f)
        {
            if (tr == null) return;
            var target = tr.localScale;
            tr.localScale = Vector3.zero;
            Run(duration, p => { if (tr) tr.localScale = target * EaseOutBack(p); });
        }

        /// <summary>Quick squash-and-stretch punch.</summary>
        public static void Punch(Transform tr, Vector3 baseScale, float amount = 0.25f, float duration = 0.25f)
        {
            if (tr == null) return;
            Run(duration, p =>
            {
                if (!tr) return;
                float s = Mathf.Sin(p * Mathf.PI) * amount * (1f - p);
                tr.localScale = new Vector3(baseScale.x * (1f + s), baseScale.y * (1f - s * 0.6f), baseScale.z * (1f + s));
            }, () => { if (tr) tr.localScale = baseScale; });
        }
    }
}
