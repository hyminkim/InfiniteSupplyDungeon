using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InfiniteSupplyDungeon.Presentation.Audio
{
    /// <summary>
    /// 배경음악 + 효과음. DontDestroyOnLoad 싱글턴이며 씬에 놓지 않는다 — 어느 씬을 먼저 열어도
    /// <see cref="Ensure"/>(첫 씬 로드 직전 자동 호출)가 <c>Resources/SoundTable</c>을 읽어 만든다. 중복은 스스로 지운다.
    /// 배경음악은 AudioSource 둘로 크로스페이드하고(약 0.8초, 실시간), 같은 곡을 다시 부르면 아무 일도 하지 않는다.
    /// 모든 시간은 unscaled라 일시정지와 상관없다. 사용자 음량(배경음·효과음 따로, 0~1)은 PlayerPrefs에 남아 다음 실행에도 유지된다
    /// (<see cref="BgmVolume"/>, <see cref="SfxVolume"/>). 처음 실행 기본값은 SoundTable 에셋의 인스펙터에서 정한다.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public const float CrossfadeSeconds = 0.8f;
        public const float DuckFactor = 0.5f;
        const float DuckSeconds = 0.3f;
        const int SfxVoices = 6;

        /// <summary>사용자 음량 저장 키(PlayerPrefs, 0~1).</summary>
        public const string BgmVolumeKey = "isd.audio.bgm";
        public const string SfxVolumeKey = "isd.audio.sfx";

        sealed class Channel
        {
            public AudioSource source;
            public float entryVolume;
            public float gain;
            public float targetGain;
            public float fadeSeconds = CrossfadeSeconds;
        }

        static AudioManager instance;
        static bool quitting;

        [SerializeField] SoundTable table;

        Channel[] channels;
        Channel active;
        string bgmKey;
        int bgmVariant = -1;

        float duck = 1f;
        float duckTarget = 1f;

        float bgmVolume = 1f;
        float sfxVolume = 1f;

        AudioSource[] sfxVoices;
        int nextVoice;
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        AudioListener ownListener;

        public static AudioManager Instance => instance;

        /// <summary>지금 재생 중(또는 페이드인 중)인 배경음악 키. 없으면 null.</summary>
        public string CurrentBgmKey => bgmKey;
        public int CurrentBgmVariant => bgmVariant;
        public bool IsDucked => duckTarget < 1f;

        /// <summary>배경음 사용자 음량(0~1). 바꾸면 바로 들리고 저장된다.</summary>
        public static float BgmVolume
        {
            get => instance != null ? instance.bgmVolume : PlayerPrefs.GetFloat(BgmVolumeKey, 1f);
            set
            {
                float v = Mathf.Clamp01(value);
                if (instance != null) instance.bgmVolume = v;
                PlayerPrefs.SetFloat(BgmVolumeKey, v);
            }
        }

        /// <summary>효과음 사용자 음량(0~1). 다음 효과음부터 적용되고 저장된다.</summary>
        public static float SfxVolume
        {
            get => instance != null ? instance.sfxVolume : PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
            set
            {
                float v = Mathf.Clamp01(value);
                if (instance != null) instance.sfxVolume = v;
                PlayerPrefs.SetFloat(SfxVolumeKey, v);
            }
        }

        /// <summary>음량 조절을 끝냈을 때 디스크에 확정한다(슬라이더를 놓을 때, 옵션 창을 닫을 때).</summary>
        public static void SaveVolumes() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoCreate() => Ensure();

        /// <summary>매니저가 없으면 만든다. 소리 표를 못 읽으면 경고만 남기고 소리 없이 돈다.</summary>
        public static AudioManager Ensure()
        {
            if (instance != null) return instance;
            if (quitting || !Application.isPlaying) return null;
            var go = new GameObject("AudioManager");
            return go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);

            if (table == null) table = Resources.Load<SoundTable>(SoundTable.ResourceName);
            if (table == null) Debug.LogWarning("[AudioManager] Resources/SoundTable 을 찾지 못했다. ISD/Audio/Build Sound Table 을 실행하세요. 소리 없이 진행한다.");

            // 저장된 사용자 음량. 없으면(첫 실행) 소리 표의 기본값.
            bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, table != null ? table.DefaultBgmVolume : 1f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, table != null ? table.DefaultSfxVolume : 1f));

            channels = new Channel[2];
            for (int i = 0; i < channels.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                channels[i] = new Channel { source = source };
            }

            sfxVoices = new AudioSource[SfxVoices];
            for (int i = 0; i < sfxVoices.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                sfxVoices[i] = source;
            }

            // 캔버스만 있는 씬에는 카메라(= AudioListener)가 없다. 다른 리스너가 없을 때만 우리 것을 켠다.
            ownListener = gameObject.AddComponent<AudioListener>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            UpdateListener();
        }

        void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }

        void OnApplicationQuit() => quitting = true;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => UpdateListener();

        void UpdateListener()
        {
            if (ownListener == null) return;
            bool other = false;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (listener != ownListener && listener.enabled) { other = true; break; }
            ownListener.enabled = !other;
        }

        // ── 배경음악 ────────────────────────────────────────────

        /// <summary>
        /// 배경음악을 바꾼다(크로스페이드). 이미 같은 곡(키 + variant)이면 아무 일도 하지 않는다.
        /// <paramref name="variant"/>는 표에 곡이 여럿일 때 고르는 번호(곡 수로 나눈 나머지).
        /// </summary>
        public void PlayBgm(string key, int variant = 0)
        {
            var entry = table != null ? table.Find(key) : null;
            if (entry == null || entry.clips == null || entry.clips.Length == 0)
            {
                Debug.LogWarning($"[AudioManager] 배경음악 '{key}' 가 표에 없거나 클립이 비었다.");
                return;
            }
            int index = ((variant % entry.clips.Length) + entry.clips.Length) % entry.clips.Length;
            if (bgmKey == key && bgmVariant == index && active != null) return;
            var clip = entry.clips[index];
            if (clip == null) return;

            if (active != null)
            {
                active.targetGain = 0f;
                active.fadeSeconds = CrossfadeSeconds;
            }
            var next = channels[0] == active ? channels[1] : channels[0];
            next.source.Stop();
            next.source.clip = clip;
            next.source.loop = true;
            next.entryVolume = entry.volume;
            next.gain = 0f;
            next.targetGain = 1f;
            next.fadeSeconds = CrossfadeSeconds;
            next.source.volume = 0f;
            next.source.Play();
            active = next;
            bgmKey = key;
            bgmVariant = index;
        }

        public void StopBgm(float fade = CrossfadeSeconds)
        {
            foreach (var channel in channels)
            {
                channel.targetGain = 0f;
                channel.fadeSeconds = Mathf.Max(0.01f, fade);
            }
            active = null;
            bgmKey = null;
            bgmVariant = -1;
        }

        /// <summary>true면 배경음악 음량을 절반으로 낮춘다(결산 창이 떠 있는 동안).</summary>
        public void SetBgmDucked(bool ducked) => duckTarget = ducked ? DuckFactor : 1f;

        void Update()
        {
            if (channels == null) return;
            float dt = Time.unscaledDeltaTime;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * (1f - DuckFactor) / DuckSeconds);
            foreach (var channel in channels)
            {
                if (channel.source.clip == null) continue;
                channel.gain = Mathf.MoveTowards(channel.gain, channel.targetGain, dt / channel.fadeSeconds);
                channel.source.volume = channel.entryVolume * channel.gain * duck * bgmVolume;
                if (channel.gain <= 0f && channel.targetGain <= 0f && channel.source.isPlaying)
                {
                    channel.source.Stop();
                    channel.source.clip = null;
                }
            }
        }

        // ── 효과음 ──────────────────────────────────────────────

        /// <summary>효과음을 한 번 재생한다. 클립이 여럿이면 무작위로 하나.</summary>
        public void PlaySfx(string key)
        {
            if (sfxVoices == null) return;
            var entry = table != null ? table.Find(key) : null;
            if (entry == null || entry.clips == null || entry.clips.Length == 0) return;
            var clip = entry.clips[entry.clips.Length == 1 ? 0 : Random.Range(0, entry.clips.Length)];
            if (clip == null) return;
            if (sfxVolume <= 0f) return;
            var voice = sfxVoices[nextVoice];
            nextVoice = (nextVoice + 1) % sfxVoices.Length;
            voice.PlayOneShot(clip, entry.volume * sfxVolume);
        }

        /// <summary>같은 키를 <paramref name="minInterval"/>초(실시간) 안에 다시 부르면 무시한다(슬라이더 틱 등).</summary>
        public void PlaySfxThrottled(string key, float minInterval)
        {
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(key, out var last) && now - last < minInterval) return;
            lastPlayed[key] = now;
            PlaySfx(key);
        }

        // ── 정적 편의 함수(매니저가 없으면 만들고, 못 만들면 조용히 무시) ──

        public static void Sfx(string key) => Ensure()?.PlaySfx(key);
        public static void SfxThrottled(string key, float minInterval) => Ensure()?.PlaySfxThrottled(key, minInterval);
        public static void Bgm(string key, int variant = 0) => Ensure()?.PlayBgm(key, variant);
        public static void Duck(bool ducked) => Ensure()?.SetBgmDucked(ducked);
    }
}
