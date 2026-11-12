using System;
using System.Collections.Generic;
using System.IO;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 저장 파일(<c>persistentDataPath/save.json</c> 하나) 입출력. <see cref="SaveGame"/> ↔ JsonUtility DTO 변환을 맡는다.
    /// 쓰기는 <c>.tmp</c>에 먼저 쓰고 옮겨서 도중에 꺼져도 파일이 깨지지 않게 한다(옮기기 직전에 꺼지면 읽을 때 .tmp로 되돌아간다).
    /// 입출력 예외는 경고로 남기고 호출자에게 던지지 않는다. 모든 메서드에 디렉터리를 받는 오버로드가 있어 테스트는 임시 폴더를 쓴다.
    /// </summary>
    public static class SaveStore
    {
        const string TmpSuffix = ".tmp";
        public const string BrokenFileName = "save.broken.json";

        [Serializable]
        sealed class ActionDto
        {
            public int kind;
            public int day;
            public int phase;
            /// <summary>품목, 수량이 번갈아 들어간다.</summary>
            public int[] items;
            /// <summary>연구 번호. -1이면 없음.</summary>
            public int research;
            public long cost;
            /// <summary>FuturesOpen: 배율 × 10 / 만기. FuturesChoice: 계약 번호 / 선택(-1이면 없음). 옛 저장에는 없어 0으로 읽힌다(선물 종류가 아니면 쓰이지 않는다).</summary>
            public int leverage10;
            public int term;
            public int contractId;
            public int choice;
        }

        [Serializable]
        sealed class SaveDto
        {
            public int version;
            public int seed;
            public string paramsHash;
            public int day;
            public ActionDto[] actions;
        }

        static string DefaultDirectory => Application.persistentDataPath;

        // ── 기본 경로 ─────────────────────────────────────────────
        public static bool Exists() => Exists(DefaultDirectory);
        public static void Write(SaveGame save) => Write(DefaultDirectory, save);
        public static bool TryLoad(out SaveGame save) => TryLoad(DefaultDirectory, out save);
        public static void Delete() => Delete(DefaultDirectory);
        public static void MoveAsideBroken() => MoveAsideBroken(DefaultDirectory);

        // ── 디렉터리 지정 ─────────────────────────────────────────
        static string MainPath(string dir) => Path.Combine(dir, SaveSlot.FileName);

        public static bool Exists(string dir)
        {
            try { return File.Exists(MainPath(dir)) || File.Exists(MainPath(dir) + TmpSuffix); }
            catch (Exception e) { Debug.LogWarning("[SaveStore] 존재 확인 실패: " + e.Message); return false; }
        }

        public static void Write(string dir, SaveGame save)
        {
            if (save == null) return;
            try
            {
                Directory.CreateDirectory(dir);
                string path = MainPath(dir);
                string tmp = path + TmpSuffix;
                File.WriteAllText(tmp, JsonUtility.ToJson(ToDto(save)));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { Debug.LogWarning("[SaveStore] 저장 실패: " + e.Message); }
        }

        public static bool TryLoad(string dir, out SaveGame save)
        {
            save = null;
            try
            {
                string path = MainPath(dir);
                if (!File.Exists(path)) path += TmpSuffix; // 옮기기 직전에 꺼진 경우
                if (!File.Exists(path)) return false;

                var dto = JsonUtility.FromJson<SaveDto>(File.ReadAllText(path));
                if (dto == null || dto.actions == null) return false;
                if (dto.version != SaveGame.CurrentVersion)
                {
                    Debug.LogWarning($"[SaveStore] 저장 버전이 다르다: {dto.version} (지원 {SaveGame.CurrentVersion})");
                    return false;
                }
                save = FromDto(dto);
                return save != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] 불러오기 실패: " + e.Message);
                save = null;
                return false;
            }
        }

        public static void Delete(string dir)
        {
            try
            {
                string path = MainPath(dir);
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + TmpSuffix)) File.Delete(path + TmpSuffix);
            }
            catch (Exception e) { Debug.LogWarning("[SaveStore] 삭제 실패: " + e.Message); }
        }

        public static void MoveAsideBroken(string dir)
        {
            try
            {
                string path = MainPath(dir);
                if (!File.Exists(path)) path += TmpSuffix;
                if (!File.Exists(path)) return;
                string broken = Path.Combine(dir, BrokenFileName);
                if (File.Exists(broken)) File.Delete(broken);
                File.Move(path, broken);
                Delete(dir); // 남은 .tmp까지 치운다.
            }
            catch (Exception e) { Debug.LogWarning("[SaveStore] 깨진 저장 치우기 실패: " + e.Message); }
        }

        // ── 변환 ─────────────────────────────────────────────────
        static SaveDto ToDto(SaveGame save)
        {
            var actions = new ActionDto[save.Actions.Count];
            for (int i = 0; i < actions.Length; i++)
            {
                var a = save.Actions[i];
                var items = new int[a.Items.Count * 2];
                for (int k = 0; k < a.Items.Count; k++)
                {
                    items[k * 2] = (int)a.Items[k].Item;
                    items[k * 2 + 1] = a.Items[k].Quantity;
                }
                actions[i] = new ActionDto
                {
                    kind = (int)a.Kind,
                    day = a.Day,
                    phase = (int)a.Phase,
                    items = items,
                    research = a.Research.HasValue ? (int)a.Research.Value : -1,
                    cost = a.Cost,
                    leverage10 = a.Leverage10,
                    term = a.Term,
                    contractId = a.ContractId,
                    choice = a.Choice.HasValue ? (int)a.Choice.Value : -1,
                };
            }
            return new SaveDto { version = save.Version, seed = save.Seed, paramsHash = save.ParamsHash, day = save.Day, actions = actions };
        }

        static SaveGame FromDto(SaveDto dto)
        {
            var actions = new List<PlayAction>(dto.actions.Length);
            foreach (var a in dto.actions)
            {
                if (a == null || !Enum.IsDefined(typeof(PlayActionKind), a.kind) || !Enum.IsDefined(typeof(GamePhase), a.phase)) return null;
                var raw = a.items ?? new int[0];
                if (raw.Length % 2 != 0) return null;
                var items = new List<ItemAmount>(raw.Length / 2);
                for (int k = 0; k < raw.Length; k += 2)
                {
                    if (!Enum.IsDefined(typeof(ItemId), raw[k])) return null;
                    items.Add(new ItemAmount((ItemId)raw[k], raw[k + 1]));
                }
                ResearchId? research = null;
                if (a.research >= 0)
                {
                    if (!Enum.IsDefined(typeof(ResearchId), a.research)) return null;
                    research = (ResearchId)a.research;
                }
                FuturesShortfallChoice? choice = null;
                if ((PlayActionKind)a.kind == PlayActionKind.FuturesChoice)
                {
                    if (!Enum.IsDefined(typeof(FuturesShortfallChoice), a.choice)) return null;
                    choice = (FuturesShortfallChoice)a.choice;
                }
                actions.Add(new PlayAction((PlayActionKind)a.kind, a.day, (GamePhase)a.phase, items.AsReadOnly(), research, a.cost,
                    a.leverage10, a.term, a.contractId, choice));
            }
            return new SaveGame(dto.version, dto.seed, dto.paramsHash, dto.day, actions);
        }
    }
}
