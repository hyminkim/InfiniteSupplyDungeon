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
    /// 9-slice 보더는 Tools/ArtCrop/slices.json(Sample)·slices_final.json(Final) (키 = 루트 아래 경로, 값 = [L,B,R,T])에서 읽는다.
    /// </summary>
    public static class ArtImportSettings
    {
        const string SamplePath = "Assets/Art/Sample";
        const string FinalPath = "Assets/Art/Final";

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
                importer.filterMode = filter;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;

                importer.SaveAndReimport();
                count++;
            }
            return count;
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
