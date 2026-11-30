using ProjectFrontier.Settings;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Synthesizes procedural PCM audio clips (pickup blip, milestone sting, lose sting, ambient bed, UI click)
    /// and routes all playback through a headless-compatible gain layer with pause ducking (-6 dB).
    /// </summary>
    public class SynthAudioManager : MonoBehaviour
    {
        public static SynthAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;
        private const float BaseAmbientGain = 0.22f;
        private const float BaseSfxGain = 0.55f;

        private float _musicVolume = 0.8f;
        private float _sfxVolume = 0.85f;
        // #151: volumes persist as optional PlayerPrefs fields (no save-version change). Saved only when a value changes.
        private readonly PlayerPrefsVolumeStore _volumeStore = new PlayerPrefsVolumeStore();
        private float _pauseDuck = 1f;

        private AudioSource _ambientSource;
        private AudioSource _sfxSource;

        private AudioClip _pickupClip;
        private AudioClip _milestoneClip;
        private AudioClip _loseClip;
        private AudioClip _uiClickClip;
        private AudioClip _ambientClip;
        private AudioClip _swingClip, _hitClip, _hurtClip;

        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                float v = AudioVolumePrefs.Clamp01(value);
                if (v == _musicVolume) return;
                _musicVolume = v;
                ApplyGains();
                AudioVolumePrefs.Save(_volumeStore, _musicVolume, _sfxVolume);
            }
        }

        public float SfxVolume
        {
            get => _sfxVolume;
            set
            {
                float v = AudioVolumePrefs.Clamp01(value);
                if (v == _sfxVolume) return;
                _sfxVolume = v;
                ApplyGains();
                AudioVolumePrefs.Save(_volumeStore, _musicVolume, _sfxVolume);
            }
        }

        public AudioSource AmbientSource => _ambientSource;
        public AudioSource SfxSource => _sfxSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.playOnAwake = false;
            _ambientSource.spatialBlend = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            AudioVolumePrefs.Load(_volumeStore, _musicVolume, _sfxVolume, out float music, out float sfx);
            _musicVolume = music;
            _sfxVolume = sfx;

            GenerateClips();
            ApplyGains();

            _ambientSource.clip = _ambientClip;
            _ambientSource.Play();
        }

        public void SetPaused(bool paused)
        {
            // -6 dB duck (~0.5 linear gain) kept separate from slider gain so sliders never break ducking.
            _pauseDuck = paused ? 0.5f : 1f;
            ApplyGains();
        }

        private void ApplyGains()
        {
            if (_ambientSource != null)
            {
                _ambientSource.volume = BaseAmbientGain * _musicVolume * _pauseDuck;
            }
            if (_sfxSource != null)
            {
                _sfxSource.volume = BaseSfxGain * _sfxVolume;
            }
        }

        public void PlayPickup()
        {
            if (_sfxSource == null || _pickupClip == null) return;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_pickupClip, 1f);
        }

        public void PlayMilestone()
        {
            if (_sfxSource == null || _milestoneClip == null) return;
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_milestoneClip, 1f);
        }

        public void PlayLose()
        {
            if (_sfxSource == null || _loseClip == null) return;
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_loseClip, 1f);
        }

        public void PlayUiClick()
        {
            if (_sfxSource == null || _uiClickClip == null) return;
            _sfxSource.pitch = Random.Range(0.96f, 1.04f);
            _sfxSource.PlayOneShot(_uiClickClip, 0.7f);
        }

        private void GenerateClips()
        {
            _pickupClip = CreatePickupBlip();
            _milestoneClip = CreateTriadSting("MilestoneSting", new[] { 523.25f, 659.25f, 783.99f });
            _loseClip = CreateTriadSting("LoseSting", new[] { 392.00f, 349.23f, 293.66f });
            _uiClickClip = CreateUiClick();
            _ambientClip = CreateAmbientBed();
            _swingClip = CreateSweep("Swing", 0.09f, 1800f, 500f, 0.5f, 77);
            _hitClip = CreateThud("Hit", 0.08f, 220f, 90f, 0.8f);
            _hurtClip = CreateThud("Hurt", 0.14f, 330f, 140f, 0.6f);
        }

        /// <summary>Sword swing whoosh (#22). Clips are made once; playing allocates nothing.</summary>
        public void PlaySwing() => PlayCombat(_swingClip, 0.55f, 0.08f);
        /// <summary>Something got hit (#22).</summary>
        public void PlayHit() => PlayCombat(_hitClip, 0.9f, 0.1f);
        /// <summary>The player got hurt (#22).</summary>
        public void PlayHurt() => PlayCombat(_hurtClip, 0.8f, 0.04f);

        private void PlayCombat(AudioClip clip, float volume, float pitchJitter)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = Random.Range(1f - pitchJitter, 1f + pitchJitter);
            _sfxSource.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateSweep(string name, float seconds, float fromHz, float toHz, float gain, int seed)
        {
            int len = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float k = Mathf.Lerp(fromHz, toHz, u) / SampleRate * 6f;
                lp = Mathf.Lerp(lp, white, Mathf.Clamp01(k));
                data[i] = lp * Mathf.Sin(u * Mathf.PI) * gain;
            }
            ApplyEdgeFade(data, 0.004f);
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThud(string name, float seconds, float fromHz, float toHz, float gain)
        {
            int len = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[len];
            var rng = new System.Random(len);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                phase += 2f * Mathf.PI * Mathf.Lerp(fromHz, toHz, u) / SampleRate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * (1f - u) * 0.35f;
                data[i] = (Mathf.Sin(phase) + noise) * Mathf.Pow(1f - u, 2f) * gain;
            }
            ApplyEdgeFade(data, 0.003f);
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePickupBlip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.095f);
            float[] data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float freq = Mathf.Lerp(880f, 1320f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float decay = Mathf.Pow(1f - u, 1.6f);
                data[i] = Mathf.Sin(phase) * decay * 0.75f;
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create("PickupBlip", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTriadSting(string name, float[] freqs)
        {
            float noteDur = 0.14f;
            float step = 0.10f;
            float totalDur = step * (freqs.Length - 1) + noteDur + 0.05f;
            int len = Mathf.RoundToInt(SampleRate * totalDur);
            float[] data = new float[len];

            for (int n = 0; n < freqs.Length; n++)
            {
                int start = Mathf.RoundToInt(n * step * SampleRate);
                int nLen = Mathf.RoundToInt(noteDur * SampleRate);
                float freq = freqs[n];
                for (int i = 0; i < nLen && start + i < len; i++)
                {
                    float u = (float)i / nLen;
                    float env = Mathf.Sin(Mathf.Min(u * 10f, 1f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 1.3f);
                    float t = (float)i / SampleRate;
                    float s = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.18f;
                    data[start + i] += s * env * 0.45f;
                }
            }

            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateUiClick()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.022f);
            float[] data = new float[len];
            System.Random rng = new System.Random(1337);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.32f);
                float ping = Mathf.Sin(2f * Mathf.PI * 1100f * i / SampleRate) * 0.35f;
                data[i] = (lp * 0.65f + ping) * (1f - u);
            }
            ApplyEdgeFade(data, 0.004f);
            var clip = AudioClip.Create("UiClick", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientBed()
        {
            int len = SampleRate * 5; // 5-second seamless loop
            float[] data = new float[len];
            System.Random rng = new System.Random(4242);
            float brown = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.985f + white * 0.035f, -0.6f, 0.6f);
                float t = (float)i / SampleRate;
                float swell = Mathf.Sin(2f * Mathf.PI * 0.2f * t) * 0.5f + 0.5f;
                float pad = (Mathf.Sin(2f * Mathf.PI * 146.83f * t) + Mathf.Sin(2f * Mathf.PI * 220.0f * t) * 0.5f) * 0.08f * (0.5f + 0.5f * swell);
                data[i] = brown * 0.45f + pad;
            }
            // Crossfade tail into head for seamless looping
            int xfade = Mathf.RoundToInt(SampleRate * 0.15f);
            for (int i = 0; i < xfade; i++)
            {
                float a = (float)i / xfade;
                data[i] = Mathf.Lerp(data[len - xfade + i], data[i], a);
            }
            var clip = AudioClip.Create("VillageAmbientBed", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void ApplyEdgeFade(float[] data, float seconds)
        {
            int fadeSamples = Mathf.Min(data.Length / 2, Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds)));
            for (int i = 0; i < fadeSamples; i++)
            {
                float g = (float)i / fadeSamples;
                data[i] *= g;
                data[data.Length - 1 - i] *= g;
            }
        }
    }
}
