using System;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.Audio
{
    /// <summary>
    /// 소리 키 → 오디오 클립 표. 클립을 들고 있으므로 Presentation 전용이다.
    /// 에셋은 <c>ISD/Audio/Build Sound Table</c>이 만든다(Resources 아래라 어느 씬에서 시작해도 <see cref="AudioManager"/>가 읽는다).
    /// </summary>
    public sealed class SoundTable : ScriptableObject
    {
        public const string ResourceName = "SoundTable";
        public const string AssetPath = "Assets/Audio/Resources/SoundTable.asset";

        [Serializable]
        public sealed class Entry
        {
            public string key;
            [Tooltip("효과음은 이 중 하나를 무작위로 고른다. 영업 준비 음악은 순서가 곧 날짜 교대 순서다.")]
            public AudioClip[] clips = new AudioClip[0];
            [Range(0f, 1f)] public float volume = 1f;
        }

        [SerializeField] Entry[] entries = new Entry[0];

        [Header("사용자 음량 기본값(첫 실행, 옵션에서 바꾸기 전)")]
        [Tooltip("배경음 기본 음량. 옵션 슬라이더의 처음 위치다.")]
        [Range(0f, 1f)] [SerializeField] float defaultBgmVolume = 1f;
        [Tooltip("효과음 기본 음량. 옵션 슬라이더의 처음 위치다.")]
        [Range(0f, 1f)] [SerializeField] float defaultSfxVolume = 1f;

        public Entry[] Entries => entries;
        public float DefaultBgmVolume => defaultBgmVolume;
        public float DefaultSfxVolume => defaultSfxVolume;

        public Entry Find(string key)
        {
            if (entries == null || string.IsNullOrEmpty(key)) return null;
            foreach (var entry in entries)
                if (entry != null && entry.key == key) return entry;
            return null;
        }
    }
}
