using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data.Editor
{
    /// <summary>
    /// content.json(Tools/ContentImport/xlsx_to_json.py의 출력)을 ContentTable 에셋으로 옮기는 에디터 도구.
    /// 에셋이 이미 있으면 내용만 바꿔 GUID를 유지한다(씬/프리팹 참조가 끊기지 않는다).
    ///
    /// Data 계층의 Editor 전용 — 런타임 빌드에 들어가지 않는다.
    /// </summary>
    public static class ContentImporter
    {
        public const string JsonPath = "Docs/콘텐츠테이블/content.json";
        public const string AssetPath = "Assets/Script/Data/ContentTable.asset";

        // JsonUtility는 최상위 배열과 Dictionary를 못 읽어서 래퍼가 필요하다.
        [Serializable]
        class Root
        {
            public List<ContentEventRow> events = new();
            public List<ContentEffectRow> effects = new();
            public List<ContentRumourRow> rumours = new();
        }

        [MenuItem("ISD/Content/Import content.json")]
        public static void Import()
        {
            // Application.dataPath = <프로젝트>/Assets
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string jsonFile = Path.Combine(projectRoot, JsonPath);
            if (!File.Exists(jsonFile))
            {
                Debug.LogError($"[ContentImporter] {JsonPath}가 없다. 먼저 python Tools/ContentImport/xlsx_to_json.py 를 실행한다.");
                return;
            }

            var root = JsonUtility.FromJson<Root>(File.ReadAllText(jsonFile, System.Text.Encoding.UTF8));
            if (root == null || root.events.Count == 0)
            {
                Debug.LogError("[ContentImporter] content.json을 읽지 못했거나 사건이 비어 있다.");
                return;
            }

            var table = AssetDatabase.LoadAssetAtPath<ContentTable>(AssetPath);
            bool created = table == null;
            if (created) table = ScriptableObject.CreateInstance<ContentTable>();

            table.SetRows(root.events, root.effects, root.rumours);

            if (created) AssetDatabase.CreateAsset(table, AssetPath);
            else EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ContentImporter] {(created ? "생성" : "갱신")}: {AssetPath} (사건 {root.events.Count}, 효과 {root.effects.Count}, 소문 {root.rumours.Count})");
        }
    }
}
