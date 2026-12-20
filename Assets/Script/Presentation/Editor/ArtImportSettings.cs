using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// <c>ISD/Art/Apply Import Settings</c>. Assets/Art/Sample · Final의 모든 PNG를 단일 스프라이트로 통일한다.
    /// Sample은 AI 이미지를 줄인 것이라 Bilinear, Final은 정식 도트 아트라 Point.
    /// 단 Final/Illustrations, Final/Icons(256px로 줄인 아이콘이라 UI에서 비정수 배율로 줄어 그려진다),
    /// Final/Loading의 loading_bg_*(레이어 배경, 비정수 배율)는 Point면 일렁이므로 Bilinear. 나머지 로딩 스프라이트는 Point.
    /// Final/Title의 title_bg_*·title_logo(리샘플된 공식 아트, 비정수 배율)도 Bilinear.
    /// Final/Combat의 전투 연출 큰 그림(Cutin_*, Battle_*, Scene_Battle_*, AllySprite_*·MonsterSprite_*·CloudSprite_*, 비정수 배율)도 Bilinear. ui_*·icon_*은 Point.
    /// 파일명이 _soft로 끝나는 PNG(부드러운 그라데이션, 예: loading_smith_shadow_soft)는 어느 폴더든 Bilinear.
    /// 압축은 기본 없음. 단 Android에서는 Bilinear로 그리는 512px 이상 그림만 ASTC 6x6(<see cref="ApplyAndroidCompression"/>).
    /// 9-slice 보더는 Tools/ArtCrop/slices.json(Sample)·slices_final.json(Final) (키 = 루트 아래 경로, 값 = [L,B,R,T])에서 읽는다.
    /// </summary>
    public static class ArtImportSettings
    {
        const string SamplePath = "Assets/Art/Sample";
        const string FinalPath = "Assets/Art/Final";
        const string FinalIllustrationsPath = "Assets/Art/Final/Illustrations/";
        const string FinalIconsPath = "Assets/Art/Final/Icons/";
        const string FinalLoadingPath = "Assets/Art/Final/Loading/";
        const string FinalTitlePath = "Assets/Art/Final/Title/";
        const string FinalCombatPath = "Assets/Art/Final/Combat/";
        static readonly string[] CombatIllustrationPrefixes = { "Cutin_", "Battle_", "Scene_Battle_", "AllySprite_", "MonsterSprite_", "CloudSprite_" };

        [MenuItem("ISD/Art/Apply Import Settings")]
        public static void Apply()
        {
            var sampleBorders = LoadBorders("slices.json");
            var finalBorders = LoadBorders("slices_final.json");
            int count = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                count += ApplyFolder(SamplePath, FilterMode.Bilinear, sampleBorders);
                count += ApplyFolder(FinalPath, FilterMode.Point, finalBorders);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            Debug.Log($"[ArtImportSettings] {count}개 PNG에 임포트 설정을 적용했다.");
        }

        static int ApplyFolder(string root, FilterMode filter, Dictionary<string, Vector4> borders)
        {
            if (!AssetDatabase.IsValidFolder(root)) return 0;
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;

                string relative = path.Substring(root.Length + 1);
                borders.TryGetValue(relative, out var border);

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);

                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                // 일러스트·아이콘·타이틀 배경은 비정수 배율로 줄여 그려지므로 Point 샘플링이면 일렁인다.
                importer.filterMode = UsesBilinear(path) ? FilterMode.Bilinear : filter;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;
                ApplyAndroidCompression(importer, path);

                importer.SaveAndReimport();
                count++;
            }
            return count;
        }

        // 큰 일러스트는 압축 없이 RGBA32로 두면 한 장이 수 MB라, 씬이 전부 참조하는 지금 구조에선 시작이 느리고 폰 메모리가 빠듯하다.
        // 그래서 Android에서만 ASTC로 압축한다. 도트 아트(Point)는 블록 압축에 픽셀이 뭉개지므로 Bilinear로 그리는 그림 중
        // 한 변이 LargeIllustrationMinSide 이상인 것만 대상이다(256px 아이콘은 여기서 빠진다). 다른 플랫폼은 건드리지 않는다.
        const int LargeIllustrationMinSide = 512;

        static void ApplyAndroidCompression(TextureImporter importer, string path)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            bool large = UsesBilinear(path) && Mathf.Max(width, height) >= LargeIllustrationMinSide;

            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = large;
            if (large)
            {
                android.maxTextureSize = importer.maxTextureSize;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.compressionQuality = (int)TextureCompressionQuality.Best;
            }
            importer.SetPlatformTextureSettings(android);
        }

        static bool UsesBilinear(string path)
        {
            // 이름이 _soft로 끝나는 파일은 부드러운 그라데이션(그림자·후광)이라 Point면 계단이 진다 → Bilinear.
            if (Path.GetFileNameWithoutExtension(path).EndsWith("_soft", System.StringComparison.Ordinal)) return true;
            if (path.StartsWith(FinalIllustrationsPath, System.StringComparison.Ordinal)) return true;
            if (path.StartsWith(FinalIconsPath, System.StringComparison.Ordinal)) return true;
            if (path.StartsWith(FinalTitlePath, System.StringComparison.Ordinal)) return true;
            if (path.StartsWith(FinalCombatPath, System.StringComparison.Ordinal))
            {
                string name = Path.GetFileName(path);
                foreach (var prefix in CombatIllustrationPrefixes)
                    if (name.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            }
            return path.StartsWith(FinalLoadingPath, System.StringComparison.Ordinal)
                && Path.GetFileName(path).StartsWith("loading_bg_", System.StringComparison.Ordinal);
        }

        // slices.json은 {"경로": [L,B,R,T], ...} 모양이라 JsonUtility로는 못 읽는다. 정규식으로 충분하다.
        static Dictionary<string, Vector4> LoadBorders(string fileName)
        {
            var result = new Dictionary<string, Vector4>();
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "ArtCrop", fileName));
            if (!File.Exists(file))
            {
                Debug.LogWarning($"[ArtImportSettings] {file} 가 없어 9-slice 보더를 적용하지 않는다.");
                return result;
            }

            var regex = new Regex("\"([^\"]+)\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]");
            foreach (Match m in regex.Matches(File.ReadAllText(file)))
            {
                float V(int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
                result[m.Groups[1].Value] = new Vector4(V(2), V(3), V(4), V(5));
            }
            return result;
        }
    }
}
