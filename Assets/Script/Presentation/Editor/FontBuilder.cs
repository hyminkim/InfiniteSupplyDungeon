using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// <c>ISD/Art/Build Font Asset</c>. Galmuri11 계열 TTF에서 동적 SDF 폰트 에셋을 만들고 TMP 기본 폰트로 지정한다.
    /// 글리프는 쓰일 때 채워지는 Dynamic 방식이라 한글 전체를 미리 구울 필요가 없다. 이미 있으면 다시 만들지 않는다(GUID 유지).
    /// </summary>
    public static class FontBuilder
    {
        public const string FontFolder = "Assets/Art/Shared/Fonts";
        public const string RegularAsset = FontFolder + "/Galmuri11 SDF.asset";
        public const string BoldAsset = FontFolder + "/Galmuri11-Bold SDF.asset";

        public const string SymbolTtf = FontFolder + "/NotoSansSymbols-Regular.ttf";
        public const string SymbolAsset = FontFolder + "/NotoSansSymbols SDF.asset";
        public const string SymbolChars = "\u2699"; // 톱니바퀴. Galmuri에 없는 글리프만 굽는다(OFL)

        /// <summary>옵션 버튼의 ⚙ 전용 정적 SDF 폰트 에셋. 없으면 만든다(Static이라 빌드가 원본 TTF 없이도 글리프를 갖는다).</summary>
        public static TMP_FontAsset EnsureSymbolFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SymbolAsset);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(SymbolTtf);
            if (font == null) { Debug.LogError($"[FontBuilder] {SymbolTtf} 를 찾을 수 없다."); return null; }

            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 8, GlyphRenderMode.SDFAA, 256, 256, AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: false);
            if (asset == null) { Debug.LogError("[FontBuilder] 심볼 폰트 에셋을 만들지 못했다."); return null; }
            asset.name = "NotoSansSymbols SDF";
            bool added = asset.TryAddCharacters(SymbolChars, out string missing);
            if (!added || asset.characterTable.Count == 0) { Debug.LogError("[FontBuilder] 심볼 글리프를 굽지 못했다. 누락: " + missing); return null; }
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(asset, SymbolAsset);
            asset.atlasTextures[0].name = "NotoSansSymbols SDF Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = "NotoSansSymbols SDF Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        [MenuItem("ISD/Art/Build Font Asset")]
        public static void Build()
        {
            var regular = BuildOne(FontFolder + "/Galmuri11.ttf", RegularAsset);
            BuildOne(FontFolder + "/Galmuri11-Bold.ttf", BoldAsset);
            EnsureSymbolFont();
            if (regular != null) SetTmpDefault(regular);
            AssetDatabase.SaveAssets();
            Debug.Log("[FontBuilder] Galmuri11 SDF 폰트 에셋을 준비하고 TMP 기본 폰트로 지정했다.");
        }

        static TMP_FontAsset BuildOne(string ttfPath, string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null)
            {
                Debug.LogError($"[FontBuilder] {ttfPath} 를 찾을 수 없다.");
                return null;
            }

            var asset = TMP_FontAsset.CreateFontAsset(font, 36, 5, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            if (asset == null)
            {
                Debug.LogError($"[FontBuilder] {ttfPath} 에서 폰트 에셋을 만들지 못했다.");
                return null;
            }

            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            asset.name = name;
            AssetDatabase.CreateAsset(asset, assetPath);

            if (asset.atlasTextures != null && asset.atlasTextures.Length > 0 && asset.atlasTextures[0] != null)
            {
                asset.atlasTextures[0].name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            }
            if (asset.material != null)
            {
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void SetTmpDefault(TMP_FontAsset font)
        {
            var settings = TMP_Settings.instance;
            if (settings == null)
            {
                Debug.LogWarning("[FontBuilder] TMP Settings를 찾을 수 없어 기본 폰트를 지정하지 못했다.");
                return;
            }
            var so = new SerializedObject(settings);
            var property = so.FindProperty("m_defaultFontAsset");
            property.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }
    }
}
