using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// <c>ISD/Art/Rebuild Skins</c>. Assets/Art/Sample 아래 모든 스프라이트로 SampleSkin, Assets/Art/Final 아래로 FinalSkin을
    /// (다시) 만든다. 키 = 파일명(확장자 제외). 한 폴더 트리 안에서 키가 겹치면 에러. 두 스킨 모두에 폰트를 넣는다.
    /// </summary>
    public static class SkinBuilder
    {
        public const string SkinFolder = "Assets/Art/Skins";
        public const string SampleSkinPath = SkinFolder + "/SampleSkin.asset";
        public const string FinalSkinPath = SkinFolder + "/FinalSkin.asset";

        [MenuItem("ISD/Art/Rebuild Skins")]
        public static void Rebuild()
        {
            if (!AssetDatabase.IsValidFolder(SkinFolder)) AssetDatabase.CreateFolder("Assets/Art", "Skins");

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontBuilder.RegularAsset);
            if (font == null) Debug.LogWarning("[SkinBuilder] Galmuri11 SDF 에셋이 없다. 먼저 ISD/Art/Build Font Asset을 실행하세요.");

            int sample = Build("Assets/Art/Sample", SampleSkinPath, font);
            int final = Build("Assets/Art/Final", FinalSkinPath, font);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SkinBuilder] SampleSkin {sample}개, FinalSkin {final}개 스프라이트를 담았다.");
        }

        static int Build(string root, string assetPath, TMP_FontAsset font)
        {
            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(assetPath);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<UiSkin>();
                AssetDatabase.CreateAsset(skin, assetPath);
            }

            var entries = new List<UiSkin.Entry>();
            var seen = new Dictionary<string, string>();
            if (AssetDatabase.IsValidFolder(root))
            {
                var paths = new List<string>();
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
                    paths.Add(AssetDatabase.GUIDToAssetPath(guid));
                paths.Sort(System.StringComparer.Ordinal);

                foreach (var path in paths)
                {
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (sprite == null) continue;
                    string key = Path.GetFileNameWithoutExtension(path);
                    if (seen.TryGetValue(key, out var other))
                    {
                        Debug.LogError($"[SkinBuilder] 키 '{key}' 가 중복이다: {other} / {path}");
                        continue;
                    }
                    seen[key] = path;
                    entries.Add(new UiSkin.Entry { key = key, sprite = sprite });
                }
            }

            skin.entries = entries;
            skin.font = font;
            EditorUtility.SetDirty(skin);
            return entries.Count;
        }
    }
}
