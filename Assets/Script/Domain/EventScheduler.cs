using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 이벤트 충격 발동·지속·소멸을 관리한다(기획서 §7, Docs/밸런스_공식.md § 이벤트 충격).
    /// 매일 정확히 한 번 발동 판정을 굴리고, 활성 이벤트의 퍼센트포인트 합으로 공급/수요/위험도
    /// 배율을 계산해 준다. 실제 적용(marketStock·demand·risk에 곱하는 것)은 이 클래스의 몫이
    /// 아니다 — Stage 7 3~5단계에서 MarketModel/EconomySimulation/CombatResolver가 이 클래스의
    /// getter를 불러 쓴다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EventScheduler
    {
        /// <summary>이번 Advance에서 발동한 이벤트가 없을 때의 FiredEventId 값.</summary>
        public const int NoEvent = -1;

        readonly SimulationParameters p;
        readonly EventDefinitionData[] definitions;

        // 활성 이벤트 목록. 매일 도는 경로(§4-3 성능 감각)라 List/LINQ 없이 배열 + 카운트로
        // 직접 관리한다. p.MaxConcurrentEvents가 이 배열 길이의 상한이자 ActiveCount의 상한이다
        // (Advance ③에서 ActiveCount < p.MaxConcurrentEvents일 때만 새로 추가하므로 넘치지 않는다).
        readonly ActiveEvent[] active;
        int activeCount;

        readonly List<int> firedPhraseIds = new List<int>();
        readonly List<int> firedAmbiguousPhraseIds = new List<int>();
        readonly List<int> emptyPhraseIds = new List<int>(); // FiredPhraseIds/FiredAmbiguousPhraseIds가 항상 같은 타입을 돌려주게 하는 재사용 빈 목록

        public int FiredEventId { get; private set; } = NoEvent;

        /// <summary>
        /// 오늘 발동한 이벤트의 문구 풀. 발동한 이벤트가 없으면 빈 목록이다.
        ///
        /// ⚠️ 재사용 버퍼다 — <see cref="Advance"/>가 매일 이 목록의 내용을 덮어쓴다
        /// (<c>ItemTally.Builder</c>와 같은 이유로 매일 도는 경로에서 새 List를 만들지 않으려는
        /// 것). 그래서 이 값은 "다음 Advance 호출 전까지"만 유효하다 — 그날 안에 한 번 읽고
        /// 쓰는 용도(<c>NewsModel.SelectRumours</c>가 그날 바로 소비)라면 안전하지만, 나중에 다시
        /// 읽으려고 이 목록 자체를 들고 있으면 안 된다. 들고 있어야 한다면 호출자가 직접 복사해야
        /// 한다.
        /// </summary>
        public IReadOnlyList<int> FiredPhraseIds { get; private set; }

        /// <summary>
        /// 오늘 발동한 이벤트의 모호한 문구 풀(<see cref="EventDefinitionData.AmbiguousPhraseIds"/>). 발동이 없거나
        /// 비어 있으면 빈 목록. <see cref="FiredPhraseIds"/>와 같은 재사용 버퍼 규칙이 적용된다.
        /// </summary>
        public IReadOnlyList<int> FiredAmbiguousPhraseIds { get; private set; }

        public int ActiveCount => activeCount;

        struct ActiveEvent
        {
            public EventDefinitionData Definition;
            public int RemainingTurns;
        }

        public EventScheduler(SimulationParameters parameters, EventDefinitionData[] definitions = null)
        {
            p = parameters;
            // null이면 빈 배열로 취급한다 — EventTable.asset이 아직 준비되지 않았어도(또는
            // events가 비어 있어도) EventScheduler 자체는 만들 수 있어야 한다(NewsModel과 같은 관례).
            this.definitions = definitions ?? Array.Empty<EventDefinitionData>();

            active = new ActiveEvent[Math.Max(1, p.MaxConcurrentEvents)];
            FiredPhraseIds = emptyPhraseIds;
            FiredAmbiguousPhraseIds = emptyPhraseIds;
        }

        /// <summary>
        /// 하루치 이벤트 판정. 순서: ①지속 턴 감소·만료 제거 → ②rng 소비(definitions가 비어
        /// 있으면 0회, 있으면 항상 2회) → ③발동 조건 검사 → ④발동이면 활성 목록에 추가.
        /// </summary>
        public void Advance(Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            // ① 지속 턴을 먼저 깎고, 0이 된 항목을 압축 제거한다. 이번에 새로 발동하는 이벤트는
            // 오늘 갓 추가되므로 이 단계에서 같이 깎이지 않는다(아래 ④에서 DurationTurns 그대로 추가).
            int w = 0;
            for (int i = 0; i < activeCount; i++)
            {
                int remaining = active[i].RemainingTurns - 1;
                if (remaining <= 0) continue;

                active[w].Definition = active[i].Definition;
                active[w].RemainingTurns = remaining;
                w++;
            }
            activeCount = w;

            // ② ★ rng 소비 규칙은 두 가지로 나뉜다 — 이유가 서로 다르다.
            //   (a) definitions가 비어 있으면(아직 이벤트를 하나도 authoring하지 않았으면) rng를
            //       전혀 부르지 않고 바로 반환한다. NewsModel.cs:96-98과 같은 이유다 — "이벤트
            //       테이블이 비어 있는지"가 이후 난수열을 흔들면, 나중에 이벤트를 채워 넣는 순간
            //       그 전까지의 모든 결정성 시드가 깨진다. 이 클래스는 발동 판정을 위해 rng를
            //       부르므로, 판정할 이벤트가 원천적으로 없을 때는 NewsModel의 "후보가 없으면
            //       rng를 부르지 않는다"와 정확히 같은 상황이다.
            //   (b) definitions가 하나라도 있으면 roll·pick을 항상 이 순서로, 발동 여부와
            //       무관하게 정확히 두 번씩 뽑는다. rng 호출 횟수가 분기(발동/미발동, 상한 도달
            //       여부)에 따라 달라지면 같은 시드로 돌려도 이후 난수열이 어긋난다 —
            //       CombatResolver.cs:42-44와 같은 이유로 이 경로에서 가장 중요한 불변식이다.
            //       pick이 아래에서 버려지는 경우(미발동, 상한 도달)에도 반드시 호출은 한다.
            //       (a)와 (b)가 다른 이유: (a)는 "판정할 이벤트가 없다"는 구조적 사실이라 매일
            //       똑같이 유지되므로 호출 횟수가 갈릴 일이 없고, (b)는 "이벤트가 있는데 이번엔
            //       발동했는지"라는 매일 달라지는 결과라 호출 횟수를 고정해 둬야 한다.
            if (definitions.Length == 0)
            {
                FiredEventId = NoEvent;
                FiredPhraseIds = emptyPhraseIds;
                FiredAmbiguousPhraseIds = emptyPhraseIds;
                return;
            }

            int roll = rng.Next(10000);
            int pick = rng.Next(Math.Max(1, definitions.Length));

            bool canFire = definitions.Length > 0 && activeCount < p.MaxConcurrentEvents;
            bool fired = roll < p.EventDailyChancePerMyriad && canFire;

            if (fired)
            {
                var def = definitions[pick];
                active[activeCount].Definition = def;
                active[activeCount].RemainingTurns = def.DurationTurns;
                activeCount++;

                FiredEventId = def.EventId;
                firedPhraseIds.Clear();
                var ids = def.PhraseIds;
                for (int i = 0; i < ids.Length; i++)
                    firedPhraseIds.Add(ids[i]);
                FiredPhraseIds = firedPhraseIds;

                firedAmbiguousPhraseIds.Clear();
                var ambiguous = def.AmbiguousPhraseIds;
                for (int i = 0; i < ambiguous.Length; i++)
                    firedAmbiguousPhraseIds.Add(ambiguous[i]);
                FiredAmbiguousPhraseIds = firedAmbiguousPhraseIds;
            }
            else
            {
                FiredEventId = NoEvent;
                FiredPhraseIds = emptyPhraseIds;
                FiredAmbiguousPhraseIds = emptyPhraseIds;
            }
        }

        /// <summary>재료 material에 걸린 공급 충격 배율(%). 100 = 무변화.</summary>
        public int SupplyMultiplierPercent(ItemId material)
        {
            int sum = 0;
            for (int i = 0; i < activeCount; i++)
            {
                var def = active[i].Definition;
                if (def.Variable == ShockVariable.Supply && def.TargetItem == material)
                    sum += def.IntensityPercent;
            }
            // 확정 3: 중첩은 퍼센트포인트 덧셈이다(곱셈이 아니다) — 합산 후에 한 번만 클램프한다.
            return Clamp(100 + sum, p.EventSupplyFloorPercent, p.EventSupplyCeilingPercent);
        }

        /// <summary>완제품 product에 걸린 수요 충격 배율(%). 100 = 무변화.</summary>
        public int DemandMultiplierPercent(ItemId product)
        {
            int sum = 0;
            for (int i = 0; i < activeCount; i++)
            {
                var def = active[i].Definition;
                if (def.Variable == ShockVariable.Demand && def.TargetItem == product)
                    sum += def.IntensityPercent;
            }
            return Clamp(100 + sum, p.EventDemandFloorPercent, p.EventDemandCeilingPercent);
        }

        /// <summary>
        /// 확정 4: 위험도 이벤트 충격은 턴제 일시 보정이다. 반환값은
        /// <see cref="CombatResolver.Resolve"/> 호출 한 번에만 쓰는 값이고, 절대
        /// <see cref="DungeonState.Danger"/>에 다시 쓰지 않는다(Danger는 매일 오르는 영구 상태라,
        /// 여기 값을 써 넣으면 durationTurns가 의미를 잃는다). Danger는 long이므로 호출자가 int로 클램프해서 넘긴다.
        /// 상태를 바꾸지 않는 순수 함수다 — 몇 번을 불러도 같은 riskLevel에 같은 결과를 준다.
        /// </summary>
        public int EffectiveRisk(int riskLevel)
        {
            int sum = 0;
            for (int i = 0; i < activeCount; i++)
            {
                var def = active[i].Definition;
                if (def.Variable == ShockVariable.Risk)
                    sum += def.IntensityPercent;
            }

            // riskLevel이 DungeonRiskCap(최대 1,000,000)까지 갈 수 있고 sum과의 곱이 int를
            // 오버플로할 수 있어 long으로 계산한다 — DungeonState.NextRiskLevel과 같은 이유.
            long bonus = (long)riskLevel * sum / 100;
            bonus = Math.Min(bonus, p.EventRiskBonusCap);
            return (int)Math.Max(1, riskLevel + bonus);
        }

        static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
