using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.Audio.Editor
{
    /// <summary>
    /// <c>ISD/Audio/Build Sound Table</c>. Assets/Audio/Resources/SoundTable.asset 을 만들거나 내용을 다시 채운다.
    /// 이미 있으면 같은 에셋에 덮어써서 GUID를 유지한다(멱등). 키 ↔ 파일 대응은 여기가 단일 진실이다.
    /// </summary>
    public static class SoundTableBuilder
    {
        const string Bgm = "Assets/Audio/BGM/";
        const string Sfx = "Assets/Audio/SFX/";

        struct Row
        {
            public string key;
            public float volume;
            public string[] files;
        }

        static readonly Row[] Rows =
        {
            new Row { key = SoundKeys.BgmTitle, volume = 0.5f, files = new[] { Bgm + "bgm_title.ogg" } },
            // 순서가 곧 날짜 교대 순서: 홀수 날 = King's Feast, 짝수 날 = The Old Tower Inn.
            new Row { key = SoundKeys.BgmShop, volume = 0.45f, files = new[] { Bgm + "bgm_shop_kings_feast.wav", Bgm + "bgm_shop_old_tower_inn.wav" } },
            new Row { key = SoundKeys.BgmNight, volume = 0.55f, files = new[] { Bgm + "bgm_night_battle_march.wav" } },
            new Row { key = SoundKeys.SfxClick, volume = 0.8f, files = new[] { Sfx + "sfx_ui_click.ogg" } },
            new Row { key = SoundKeys.SfxSwitch, volume = 0.8f, files = new[] { Sfx + "sfx_ui_switch.ogg" } },
            new Row { key = SoundKeys.SfxTick, volume = 0.5f, files = new[] { Sfx + "sfx_ui_tick.ogg" } },
            new Row { key = SoundKeys.SfxOpenBusiness, volume = 0.9f, files = new[] { Sfx + "sfx_ui_open_business.ogg" } },
            new Row { key = SoundKeys.SfxReceipt, volume = 0.8f, files = new[] { Sfx + "sfx_eco_receipt.ogg" } },
        };

        [MenuItem("ISD/Audio/Build Sound Table")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Audio/Resources"))
                AssetDatabase.CreateFolder("Assets/Audio", "Resources");

            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(SoundTable.AssetPath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<SoundTable>();
                AssetDatabase.CreateAsset(table, SoundTable.AssetPath);
            }

            var so = new SerializedObject(table);
            var entries = so.FindProperty("entries");
            entries.arraySize = Rows.Length;
            var missing = new List<string>();
            for (int i = 0; i < Rows.Length; i++)
            {
                var element = entries.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("key").stringValue = Rows[i].key;
                element.FindPropertyRelative("volume").floatValue = Rows[i].volume;
                var clips = element.FindPropertyRelative("clips");
                clips.arraySize = Rows[i].files.Length;
                for (int c = 0; c < Rows[i].files.Length; c++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Rows[i].files[c]);
                    if (clip == null) missing.Add(Rows[i].files[c]);
                    clips.GetArrayElementAtIndex(c).objectReferenceValue = clip;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();

            foreach (var path in missing) Debug.LogError($"[SoundTableBuilder] {path} 를 찾을 수 없다.");
            Debug.Log($"[SoundTableBuilder] SoundTable 항목 {Rows.Length}개를 채웠다({SoundTable.AssetPath}).");
        }
    }
}
