using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 저장 한 판(불변): 시드 + 매개변수 지문 + 지금까지 확정한 명령 목록. 불러오기는 같은 시드로 새 세션을 만들어 명령을 순서대로 다시 적용한다
    /// (<see cref="SaveReplayer"/>). 시뮬레이션이 결정적이라 이것만으로 같은 세계가 복원된다.
    /// </summary>
    public sealed class SaveGame
    {
        /// <summary>저장 형식 버전. 읽는 쪽이 모르는 버전이면 불러오지 않는다. 2: 던전 노르마 규칙 — 1판의 명령 재생은 새 규칙에서 같은 세계를 만들지 못한다.</summary>
        public const int CurrentVersion = 2;

        public int Version { get; }
        public int Seed { get; }
        /// <summary>저장 당시 시뮬레이션 매개변수의 지문(<see cref="PlayLogHeader.ComputeParamsHash"/>). 밸런스가 바뀐 빌드를 가려내는 용도다.</summary>
        public string ParamsHash { get; }
        /// <summary>마지막으로 확정(밤 시작)한 날.</summary>
        public int Day { get; }
        public IReadOnlyList<PlayAction> Actions { get; }

        public SaveGame(int version, int seed, string paramsHash, int day, IEnumerable<PlayAction> actions)
        {
            Version = version;
            Seed = seed;
            ParamsHash = paramsHash ?? "";
            Day = day;
            var copy = new List<PlayAction>();
            if (actions != null) copy.AddRange(actions);
            Actions = copy.AsReadOnly();
        }
    }
}
