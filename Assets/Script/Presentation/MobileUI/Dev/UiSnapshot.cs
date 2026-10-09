using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 개발용 레이아웃 스냅샷. 루트 캔버스를 잠깐 ScreenSpaceCamera로 바꿔 RenderTexture(9:16 · 9:21 · 4:5)에 그린 뒤
    /// PNG로 저장하고 모든 설정을 되돌린다. 플레이 모드에서 <c>execute_code</c>로 부른다.
    /// CanvasScaler는 RT 크기를 모르므로 잠시 끄고, Expand 규칙(min(w/1080, h/1920))대로 scaleFactor를 직접 넣는다.
    /// </summary>
    public static class UiSnapshot
    {
        const float ReferenceWidth = 1080f;
        const float ReferenceHeight = 1920f;

        static readonly (string name, int w, int h)[] Shots =
        {
            ("9x16", 1080, 1920),
            ("9x21", 1080, 2520),
            ("4x5", 1080, 1350),
        };

        /// <summary>세 비율로 찍어 <c>directory/label_비율.png</c>로 저장한다. 저장한 경로 목록을 돌려준다.</summary>
        public static string[] Capture(string directory, string label)
        {
            Directory.CreateDirectory(directory);

            Canvas canvas = FindRootCanvas();
            if (canvas == null) throw new System.InvalidOperationException("루트 캔버스를 찾을 수 없다.");
            var scaler = canvas.GetComponent<CanvasScaler>();

            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            bool oldScalerEnabled = scaler != null && scaler.enabled;
            bool oldDisabled = SafeAreaFitter.Disabled;

            var paths = new string[Shots.Length];
            try
            {
                SafeAreaFitter.Disabled = true;
                for (int i = 0; i < Shots.Length; i++)
                {
                    var (name, w, h) = Shots[i];
                    paths[i] = Path.Combine(directory, $"{label}_{name}.png");
                    CaptureOne(canvas, scaler, w, h, paths[i]);
                }
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                if (scaler != null) scaler.enabled = oldScalerEnabled;
                SafeAreaFitter.Disabled = oldDisabled;
                RefreshLayout(canvas);
            }
            return paths;
        }

        static Canvas FindRootCanvas()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.GetComponent<CanvasScaler>() != null) return c;
            return null;
        }

        static void CaptureOne(Canvas canvas, CanvasScaler scaler, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var camObject = new GameObject("UiSnapshotCamera");
            var cam = camObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x1B, 0x14, 0x10, 0xFF);
            cam.cullingMask = ~0; // 씬에는 3D 오브젝트가 없다. 캔버스 레이어가 UI가 아니어도 그려지게 전부 포함한다.
            cam.targetTexture = rt;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 10f;
            cam.enabled = false;

            var previousActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                if (scaler != null) scaler.enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                canvas.scaleFactor = Mathf.Min(w / ReferenceWidth, h / ReferenceHeight);

                RefreshLayout(canvas);

                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                cam.targetTexture = null;
                Object.DestroyImmediate(camObject);
                rt.Release();
                Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }

        // 의존 순서대로 두 번: SafeArea → 캔버스 갱신 → 열·분할·커버. 한 번에 안 맞는 경우(RT 크기 반영 지연)를 위해 반복한다.
        static void RefreshLayout(Canvas canvas)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var f in canvas.GetComponentsInChildren<SafeAreaFitter>(true)) f.Apply();
                Canvas.ForceUpdateCanvases();
                foreach (var c in canvas.GetComponentsInChildren<ContentColumn>(true)) c.Apply();
                Canvas.ForceUpdateCanvases();
                foreach (var l in canvas.GetComponentsInChildren<ShopOpsLayout>(true)) l.Apply();
                Canvas.ForceUpdateCanvases();
                foreach (var c in canvas.GetComponentsInChildren<CoverImage>(true)) c.Apply();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
