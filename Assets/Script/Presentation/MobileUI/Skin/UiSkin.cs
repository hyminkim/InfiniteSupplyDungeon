using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 스프라이트 키(파일명, 확장자 제외) → 스프라이트 표. Sample/Final 두 벌을 <c>ISD/Art/Rebuild Skins</c>가 만든다.
    /// 화면 코드는 스프라이트를 직접 참조하지 않고 키만 쓰므로, 정식 아트는 같은 파일명으로 넣기만 하면 교체된다.
    /// </summary>
    [CreateAssetMenu(fileName = "UiSkin", menuName = "InfiniteSupplyDungeon/UI Skin")]
    public sealed class UiSkin : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string key;
            public Sprite sprite;
        }

        public List<Entry> entries = new List<Entry>();
        public TMP_FontAsset font;

        Dictionary<string, Sprite> lookup;
        int lookupCount = -1;

        /// <summary>키에 해당하는 스프라이트. 없으면 null.</summary>
        public Sprite Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (lookup == null || lookupCount != entries.Count)
            {
                lookup = new Dictionary<string, Sprite>();
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.key)) lookup[e.key] = e.sprite;
                lookupCount = entries.Count;
            }
            return lookup.TryGetValue(key, out var sprite) ? sprite : null;
        }

        void OnValidate() => lookup = null;
    }
}
