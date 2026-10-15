using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 씬에 하나 두는 스킨 창구. Final 스킨의 스프라이트를 먼저 쓰고, 비어 있으면 Sample 스킨으로 폴백한다.
    /// 편집 모드 미리보기에서도 <see cref="Current"/>를 찾을 수 있도록 <c>FindAnyObjectByType</c>으로 지연 해석한다.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkinProvider : MonoBehaviour
    {
        [SerializeField] UiSkin finalSkin;
        [SerializeField] UiSkin sampleSkin;

        static SkinProvider current;
        readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>지금 쓰는 스킨 창구. 없으면 씬에서 찾는다(편집 모드 포함).</summary>
        public static SkinProvider Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<SkinProvider>(FindObjectsInactive.Include);
                return current;
            }
        }

        void Awake() => current = this;
        void OnEnable() => current = this;

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        /// <summary>Final 스프라이트가 있으면 그것, 없으면 Sample. 둘 다 없으면 경고를 한 번만 남기고 null.</summary>
        public Sprite Get(string key)
        {
            Sprite sprite = finalSkin != null ? finalSkin.Find(key) : null;
            if (sprite == null && sampleSkin != null) sprite = sampleSkin.Find(key);
            if (sprite == null && !string.IsNullOrEmpty(key) && warned.Add(key))
                Debug.LogWarning($"[SkinProvider] 스프라이트 키 '{key}'를 찾을 수 없다.", this);
            return sprite;
        }

        /// <summary>Final 또는 Sample 스킨에 이 키의 스프라이트가 있는지. 경고를 남기지 않는다.</summary>
        public bool Has(string key)
        {
            if (finalSkin != null && finalSkin.Find(key) != null) return true;
            return sampleSkin != null && sampleSkin.Find(key) != null;
        }

        public TMP_FontAsset Font
        {
            get
            {
                if (finalSkin != null && finalSkin.font != null) return finalSkin.font;
                return sampleSkin != null ? sampleSkin.font : null;
            }
        }
    }
}
