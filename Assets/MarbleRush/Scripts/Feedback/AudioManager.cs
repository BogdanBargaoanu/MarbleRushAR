using System.Collections.Generic;
using UnityEngine;

namespace MarbleRush
{
    public enum Sfx
    {
        Pop, Tick, Click, Launch, Impact, RealImpact, Boing, Boost, Coin, Switch, Gate, Fanfare, Star, Fail, Dissolve, Placed
    }

    /// <summary>Plays the procedural sound effects through a small pool of AudioSources.</summary>
    [DefaultExecutionOrder(-150)]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        public bool Enabled
        {
            get => m_Enabled;
            set
            {
                m_Enabled = value;
                PlayerPrefs.SetInt("mr_sound", value ? 1 : 0);
                if (!value && m_Rolling != null) m_Rolling.volume = 0f;
            }
        }

        bool m_Enabled = true;
        readonly Dictionary<Sfx, AudioClip> m_Clips = new Dictionary<Sfx, AudioClip>();
        readonly List<AudioSource> m_Pool = new List<AudioSource>();
        AudioSource m_Rolling;
        int m_Next;

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
            m_Enabled = PlayerPrefs.GetInt("mr_sound", 1) == 1;

            m_Clips[Sfx.Pop] = ProceduralAudio.Pop();
            m_Clips[Sfx.Tick] = ProceduralAudio.Tick();
            m_Clips[Sfx.Click] = ProceduralAudio.Click();
            m_Clips[Sfx.Launch] = ProceduralAudio.Launch();
            m_Clips[Sfx.Impact] = ProceduralAudio.Impact();
            m_Clips[Sfx.RealImpact] = ProceduralAudio.RealImpact();
            m_Clips[Sfx.Boing] = ProceduralAudio.Boing();
            m_Clips[Sfx.Boost] = ProceduralAudio.Boost();
            m_Clips[Sfx.Coin] = ProceduralAudio.Coin();
            m_Clips[Sfx.Switch] = ProceduralAudio.SwitchOn();
            m_Clips[Sfx.Gate] = ProceduralAudio.GateOpen();
            m_Clips[Sfx.Fanfare] = ProceduralAudio.Fanfare();
            m_Clips[Sfx.Star] = ProceduralAudio.Star();
            m_Clips[Sfx.Fail] = ProceduralAudio.Fail();
            m_Clips[Sfx.Dissolve] = ProceduralAudio.Dissolve();
            m_Clips[Sfx.Placed] = ProceduralAudio.Placed();

            for (int i = 0; i < 10; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                m_Pool.Add(src);
            }

            m_Rolling = gameObject.AddComponent<AudioSource>();
            m_Rolling.clip = ProceduralAudio.Rolling();
            m_Rolling.loop = true;
            m_Rolling.volume = 0f;
            m_Rolling.playOnAwake = false;
            m_Rolling.Play();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        public static void Play(Sfx sfx, float volume = 1f, float pitch = 1f)
        {
            if (I == null || !I.m_Enabled) return;
            var src = I.m_Pool[I.m_Next];
            I.m_Next = (I.m_Next + 1) % I.m_Pool.Count;
            src.pitch = pitch;
            src.PlayOneShot(I.m_Clips[sfx], Mathf.Clamp01(volume));
        }

        /// <summary>Drives the rolling loop; call every frame with 0 when the marble is not rolling.</summary>
        public static void SetRolling(float speed, bool grounded)
        {
            if (I == null || I.m_Rolling == null) return;
            float target = I.m_Enabled && grounded ? Mathf.Clamp01(speed / 0.9f) * 0.55f : 0f;
            I.m_Rolling.volume = Mathf.MoveTowards(I.m_Rolling.volume, target, Time.deltaTime * 4f);
            I.m_Rolling.pitch = 0.7f + Mathf.Clamp01(speed / 1.2f) * 0.8f;
        }
    }
}
