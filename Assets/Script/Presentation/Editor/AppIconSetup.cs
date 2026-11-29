using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// <c>ISD/Apply App Icons</c>. Assets/Art/AppIcon의 PNG를 Player Settings 아이콘에 넣는다.
    /// 기본(Default Icon)·Android = AppIcon_512, iOS 전 슬롯 = AppIcon_iOS_1024(알파 없음, 앱스토어 규격).
    /// Android 적응형(Adaptive)은 배경 = AppIcon_512, 전경 = 투명 이미지. 전용 레이어 그림이 오면 그 두 장만 바꾸면 된다.
    /// 기본 아이콘이 비어 있으면 에디터가 켜질 때 한 번 자동으로 적용한다.
    /// </summary>
    [InitializeOnLoad]
    static class AppIconSetup
    {
        const string Folder = "Assets/Art/AppIcon/";
        const string MainPath = Folder + "AppIcon_512.png";
        const string IosPath = Folder + "AppIcon_iOS_1024.png";
        const string AdaptiveForegroundPath = Folder + "AppIcon_Adaptive_Foreground_Empty.png";

        static AppIconSetup()
        {
            EditorApplication.delayCall += () =>
            {
                var current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
                bool empty = current == null || current.Length == 0 || current[0] == null;
                if (empty && AssetDatabase.LoadAssetAtPath<Texture2D>(MainPath) != null) Apply();
            };
        }

        [MenuItem("ISD/Apply App Icons")]
        public static void Apply()
        {
            var main = Load(MainPath);
            var ios = Load(IosPath);
            var foreground = Load(AdaptiveForegroundPath);
            if (main == null || ios == null || foreground == null)
            {
                Debug.LogError($"[AppIconSetup] {Folder} 에 아이콘 PNG가 없다.");
                return;
            }

            // Default Icon: 모든 플랫폼의 대체 아이콘(PC 빌드 포함).
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown, IconKind.Any);
            var defaults = new Texture2D[Mathf.Max(1, sizes.Length)];
            for (int i = 0; i < defaults.Length; i++) defaults[i] = main;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, defaults, IconKind.Any);

            int iosCount = FillPlatform(NamedBuildTarget.iOS, ios, null);
            int android = FillPlatform(NamedBuildTarget.Android, main, foreground);

            AssetDatabase.SaveAssets();
            Debug.Log($"[AppIconSetup] 아이콘 적용: 기본 1, iOS {iosCount}칸, Android {android}칸.");
            if (iosCount == 0) Debug.LogWarning("[AppIconSetup] iOS 아이콘 칸을 찾지 못했다(iOS 빌드 모듈 미설치?).");
            if (android == 0) Debug.LogWarning("[AppIconSetup] Android 아이콘 칸을 찾지 못했다(Android 빌드 모듈 미설치?).");
        }

        // 플랫폼의 모든 아이콘 종류·크기 칸을 채운다. 2레이어 칸(Android Adaptive)은 [배경, 전경].
        static int FillPlatform(NamedBuildTarget target, Texture2D image, Texture2D foreground)
        {
            int filled = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var icon in icons)
                {
                    if (icon.maxLayerCount >= 2 && foreground != null) icon.SetTextures(image, foreground);
                    else icon.SetTexture(image);
                    filled++;
                }
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
            return filled;
        }

        // 아이콘 원본은 압축·밉맵 없이 둔다. Unity가 빌드 때 각 크기로 줄인다.
        static Texture2D Load(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool dirty = importer.textureType != TextureImporterType.Default
                    || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || importer.npotScale != TextureImporterNPOTScale.None
                    || importer.maxTextureSize < 1024;
                if (dirty)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.maxTextureSize = 1024;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
