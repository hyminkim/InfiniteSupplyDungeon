using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.Audio.Editor
{
    /// <summary>
    /// Assets/Audio 아래 오디오의 가져오기 설정을 강제한다.
    /// BGM: Vorbis, Streaming, 품질 0.5, 미리 불러오기 끔. SFX: Vorbis, Decompress On Load, 품질 0.7.
    /// 가져올 때마다 자동으로 적용되고(AssetPostprocessor), 메뉴로 전체를 다시 적용할 수도 있다.
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        public const string BgmFolder = "Assets/Audio/BGM/";
        public const string SfxFolder = "Assets/Audio/SFX/";

        void OnPreprocessAudio()
        {
            if (assetImporter is AudioImporter importer) Apply(importer, assetPath);
        }

        /// <summary>설정이 바뀌었으면 true.</summary>
        static bool Apply(AudioImporter importer, string path)
        {
            bool bgm = path.StartsWith(BgmFolder);
            bool sfx = path.StartsWith(SfxFolder);
            if (!bgm && !sfx) return false;

            var settings = new AudioImporterSampleSettings
            {
                loadType = bgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = bgm ? 0.5f : 0.7f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                preloadAudioData = false,
            };

            var before = importer.defaultSampleSettings;
            bool changed = before.loadType != settings.loadType
                || before.compressionFormat != settings.compressionFormat
                || !Mathf.Approximately(before.quality, settings.quality)
                || before.preloadAudioData
                || importer.forceToMono;

            importer.defaultSampleSettings = settings;
            importer.loadInBackground = bgm;
            importer.forceToMono = false;
            return changed;
        }

        [MenuItem("ISD/Audio/Apply Import Settings")]
        public static void ApplyAll()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is AudioImporter importer && Apply(importer, path))
                {
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AudioImportSettings] {changed}개 오디오의 가져오기 설정을 다시 적용했다.");
        }
    }
}
