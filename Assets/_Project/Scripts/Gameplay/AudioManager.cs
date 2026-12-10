using System.Collections.Generic;
using UnityEngine;

namespace BizarreBrigade.Gameplay
{
    public enum SfxKind
    {
        Coin,
        Diamond,
        Heart,
        Shoot,
        Hit,
        Crit,
        PlayerHurt,
        Bump,
        ShopBuy,
        ShopReroll,
        ChestOpen,
        ParryPrompt,
        RedPrompt,
        ParryClash,
        DodgeWhoosh,
        ExtremeEvasion,
        ChainTrigger,
        ChainFinisher
    }

    /// <summary>
    /// Zero-dependency procedural chiptune/arcade SFX synthesizer with AudioSource pooling
    /// and per-sound cooldown deduplication to prevent audio clipping during coin vacuums.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const int SampleRate = 22050;
        private const int PoolSize = 12;

        private readonly Dictionary<SfxKind, AudioClip> _clips = new Dictionary<SfxKind, AudioClip>();
        private readonly Dictionary<SfxKind, float> _lastPlayedTime = new Dictionary<SfxKind, float>();
        private readonly List<AudioSource> _sources = new List<AudioSource>(PoolSize);
        private int _nextSourceIdx;
        private float _coinChainTimer;
        private int _coinChainCount;

        public bool IsMuted { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureAudioListener();
            BuildSourcePool();
            SynthesizeAllClips();
        }

        private void Update()
        {
            if (_coinChainTimer > 0f)
            {
                _coinChainTimer -= Time.unscaledDeltaTime;
                if (_coinChainTimer <= 0f) _coinChainCount = 0;
            }

            if (Input.GetKeyDown(KeyCode.M))
            {
                IsMuted = !IsMuted;
            }
        }

        public void Play(SfxKind kind, float volume = 0.35f)
        {
            if (IsMuted || !_clips.TryGetValue(kind, out AudioClip clip) || clip == null) return;

            float minCooldown = GetMinCooldown(kind);
            float now = Time.unscaledTime;
            if (_lastPlayedTime.TryGetValue(kind, out float last) && now - last < minCooldown)
                return;
            _lastPlayedTime[kind] = now;

            float pitch = 1f;
            if (kind == SfxKind.Coin)
            {
                _coinChainTimer = 0.25f;
                pitch = Mathf.Min(1.5f, 1f + _coinChainCount * 0.03f);
                _coinChainCount = Mathf.Min(16, _coinChainCount + 1);
            }
            else if (kind == SfxKind.Hit || kind == SfxKind.Shoot)
            {
                pitch = Random.Range(0.94f, 1.08f);
            }

            AudioSource src = _sources[_nextSourceIdx];
            _nextSourceIdx = (_nextSourceIdx + 1) % _sources.Count;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        private static float GetMinCooldown(SfxKind kind)
        {
            return kind switch
            {
                SfxKind.Shoot => 0.07f,
                SfxKind.Hit => 0.045f,
                SfxKind.Coin => 0.035f,
                SfxKind.Crit => 0.05f,
                _ => 0.02f
            };
        }

        private void EnsureAudioListener()
        {
            if (FindObjectOfType<AudioListener>() == null)
            {
                gameObject.AddComponent<AudioListener>();
            }
        }

        private void BuildSourcePool()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sources.Add(src);
            }
        }

        private void SynthesizeAllClips()
        {
            _clips[SfxKind.Coin] = CreateSweepClip("SFX_Coin", 0.11f, 880f, 1320f, 0.45f);
            _clips[SfxKind.Diamond] = CreateArpeggioClip("SFX_Diamond", new[] { 1046f, 1318f, 1568f }, 0.06f, 0.55f);
            _clips[SfxKind.Heart] = CreateArpeggioClip("SFX_Heart", new[] { 523f, 659f }, 0.08f, 0.50f);
            _clips[SfxKind.Shoot] = CreateSweepClip("SFX_Shoot", 0.06f, 520f, 220f, 0.25f);
            _clips[SfxKind.Hit] = CreateSweepClip("SFX_Hit", 0.055f, 190f, 85f, 0.40f);
            _clips[SfxKind.Crit] = CreateSweepClip("SFX_Crit", 0.09f, 440f, 920f, 0.48f);
            _clips[SfxKind.PlayerHurt] = CreateSweepClip("SFX_Hurt", 0.16f, 160f, 65f, 0.60f);
            _clips[SfxKind.Bump] = CreateSweepClip("SFX_Bump", 0.12f, 210f, 460f, 0.50f);
            _clips[SfxKind.ShopBuy] = CreateArpeggioClip("SFX_Buy", new[] { 659f, 987f }, 0.065f, 0.50f);
            _clips[SfxKind.ShopReroll] = CreateArpeggioClip("SFX_Reroll", new[] { 330f, 440f, 587f }, 0.04f, 0.40f);
            _clips[SfxKind.ChestOpen] = CreateArpeggioClip("SFX_Chest", new[] { 523f, 659f, 784f, 1046f }, 0.055f, 0.55f);
            _clips[SfxKind.ParryPrompt] = CreateChordClip("SFX_ParryPrompt", 0.16f, new[] { 1568f, 2349f, 3136f }, 0.36f, sweepTo: 1.04f);
            _clips[SfxKind.RedPrompt] = CreateSweepClip("SFX_RedPrompt", 0.15f, 1040f, 340f, 0.45f);
            _clips[SfxKind.ParryClash] = CreateMetallicClashClip("SFX_ParryClash", 0.32f, 0.70f);
            _clips[SfxKind.DodgeWhoosh] = CreateSweepClip("SFX_DodgeWhoosh", 0.11f, 320f, 880f, 0.35f);
            _clips[SfxKind.ExtremeEvasion] = CreateTimeWarpClip("SFX_ExtremeEvasion", 0.38f, 0.65f);
            _clips[SfxKind.ChainTrigger] = CreateChordClip("SFX_ChainTrigger", 0.28f, new[] { 130f, 523f, 784f, 1175f }, 0.52f, sweepTo: 1.18f);
            _clips[SfxKind.ChainFinisher] = CreateMetallicClashClip("SFX_ChainFinisher", 0.42f, 0.72f);
        }

        private static AudioClip CreateChordClip(string clipName, float duration, float[] freqs, float amp, float sweepTo = 1f)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float[] phases = new float[freqs.Length];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float mult = Mathf.Lerp(1f, sweepTo, t);
                float env = Mathf.Pow(1f - t, 1.5f) * Mathf.Clamp01(t * 45f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    phases[k] += (2f * Mathf.PI * freqs[k] * mult) / SampleRate;
                    sum += Mathf.Sin(phases[k]) / freqs.Length;
                }
                data[i] = Mathf.Clamp(sum * amp * env, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMetallicClashClip(string clipName, float duration, float amp)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float[] freqs = { 105f, 932f, 1480f, 2217f, 3190f };
            float[] phases = new float[freqs.Length];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float hitEnv = t < 0.08f ? (1f - t / 0.08f) : 0f;
                float ringEnv = Mathf.Exp(-t * 9.5f) * Mathf.Clamp01(t * 80f);
                float bassPhase = phases[0];
                phases[0] += (2f * Mathf.PI * Mathf.Lerp(140f, 55f, Mathf.Min(1f, t * 4f))) / SampleRate;
                float metal = 0f;
                for (int k = 1; k < freqs.Length; k++)
                {
                    phases[k] += (2f * Mathf.PI * freqs[k]) / SampleRate;
                    metal += Mathf.Sin(phases[k]) / (freqs.Length - 1);
                }
                float val = Mathf.Sin(bassPhase) * hitEnv * 0.65f + metal * ringEnv * 0.85f;
                data[i] = Mathf.Clamp(val * amp, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTimeWarpClip(string clipName, float duration, float amp)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float subPhase = 0f, highPhase = 0f, chimePhase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                subPhase += (2f * Mathf.PI * Mathf.Lerp(260f, 48f, t)) / SampleRate;
                highPhase += (2f * Mathf.PI * Mathf.Lerp(1800f, 420f, t)) / SampleRate;
                chimePhase += (2f * Mathf.PI * 1975f) / SampleRate;
                float env = Mathf.Exp(-t * 4.5f) * Mathf.Clamp01(t * 60f);
                float chimeEnv = t > 0.04f ? Mathf.Exp(-(t - 0.04f) * 8f) : 0f;
                float val = (Mathf.Sin(subPhase) * 0.55f + Mathf.Sin(highPhase) * 0.25f) * env + Mathf.Sin(chimePhase) * 0.35f * chimeEnv;
                data[i] = Mathf.Clamp(val * amp, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSweepClip(string clipName, float duration, float startFreq, float endFreq, float amp)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = (1f - t) * Mathf.Clamp01(t * 20f);
                data[i] = Mathf.Sin(phase) * amp * env;
            }

            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateArpeggioClip(string clipName, float[] notes, float noteDur, float amp)
        {
            int perNote = Mathf.Max(64, Mathf.RoundToInt(SampleRate * noteDur));
            int total = perNote * notes.Length;
            float[] data = new float[total];
            float phase = 0f;

            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                for (int i = 0; i < perNote; i++)
                {
                    float t = (float)i / perNote;
                    phase += (2f * Mathf.PI * freq) / SampleRate;
                    float env = (1f - t * 0.75f) * Mathf.Clamp01(t * 25f);
                    data[n * perNote + i] = Mathf.Sin(phase) * amp * env;
                }
            }

            var clip = AudioClip.Create(clipName, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
