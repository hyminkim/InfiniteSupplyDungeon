using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>적용 중인 사건 1건(<see cref="EventDirector.ActiveEvents"/>의 원소). 남은 기간은 그 사건 기간형 효과들의 남은 기간 중 최댓값이다(§5.11-6).</summary>
    public sealed class ActiveEvent
    {
        internal readonly List<ActiveEffect> Effects;

        public string EventId { get; }

        /// <summary>효과 적용 중인 날수. 아직 남은 효과 중 가장 긴 것. 0이 되면 사건이 <c>ActiveEvents</c>에서 제거되므로 읽는 값은 항상 1 이상이다.</summary>
        public int RemainingDays
        {
            get
            {
                int max = 0;
                foreach (var effect in Effects) if (effect.Remaining > max) max = effect.Remaining;
                return max;
            }
        }

        internal ActiveEvent(string eventId, List<ActiveEffect> effects)
        {
            EventId = eventId;
            Effects = effects;
        }
    }

    /// <summary>적용 중인 효과 1건. 기간은 효과마다 따로 줄어 따로 끝난다(§5.12-3 "0이 된 효과는 제거").</summary>
    internal sealed class ActiveEffect
    {
        public readonly EffectSpec Spec;
        /// <summary>1 + v — 곱 적용에 쓰는 효과 하나의 배율(§5.12-1).</summary>
        public readonly double Multiplier;
        public int Remaining;
        /// <summary>
        /// 대기 중 — 사건을 뽑은 날에는 효과가 적용되지 않고, 다음 날 아침(<see cref="EventDirector.BeginMorning"/>)부터 켜진다(소문이 하루 먼저 도는 지연).
        /// 대기 중인 효과는 기간을 줄이지 않고 <see cref="EventDirector"/>의 배율 계산에서도 빠진다.
        /// </summary>
        public bool Pending = true;

        public ActiveEffect(EffectSpec spec, double multiplier)
        {
            Spec = spec;
            Multiplier = multiplier;
            Remaining = spec.DurationDays;
        }
    }

    /// <summary>
    /// 사건 레이어(명세 v1.1 §5.11 사건·소문 선정, §5.12 사건 효과 적용). 순서 ⑤에서 <see cref="BeginMorning"/>으로 기간을 줄이고
    /// <see cref="Advance"/>로 새 사건을 뽑아 <c>ActiveEvents</c>에 등록하며, 동시에 <see cref="IEffectModifiers"/> 구현체로서 계산 모델이 부르는 효과 배율 E를 돌려준다.
    /// 효과가 어디서 오는지 모르는 엔진(Engine/*)과 사건 데이터를 아는 이 클래스 사이의 유일한 접점이 <see cref="IEffectModifiers"/>다.
    ///
    /// 효과 지연(경제 개편): 날 t에 뽑은 사건의 효과는 그날은 적용되지 않고(영업·밤 모두) t+1 아침부터 DurationDays일 동안 적용된다.
    /// 소문(t)이 먼저 돌고 효과(t+1~)가 따라오는 구조다. 대기 중 효과는 <see cref="ActiveEvents"/>에는 올라 있어 재선정·소문 충돌을 막지만
    /// 배율 E에는 곱해지지 않는다. 매일 아침 <see cref="Advance"/>보다 먼저 <see cref="BeginMorning"/>을 불러야 한다.
    ///
    /// 선정 규칙(§5.11): (BeginMorning: 기간 차감·만료 제거, 대기 효과 개시) → ⑤-2 발생 수 N_evt 추첨 → ⑤-3 후보 풀(등장 조건 충족, 적용 중인 사건과 그 사건과 소문이
    /// 겹치는 사건 제외) → ⑤-4 풀에서 균등 무작위로 1개 고르고 소문이 겹치는 사건을 풀에서 탈락 → N_evt번 또는 풀이 빌 때까지 반복
    /// → ⑤-5 고른 사건마다 연결 소문 중 1개를 균등 무작위로 공시 → ⑤-6 기간형 효과를 <c>ActiveEvents</c>에 대기 상태로 등록
    /// (거짓 소문이면 등록하지 않는다 — 소문과 사건 ID는 그대로 공시된다).
    ///
    /// 난수 규율(결정성): <see cref="Advance"/> 한 번의 난수 소비 순서는 고정이다.
    /// (1) 발생 수 추첨 NextDouble() 정확히 1회(누적 확률 구간으로 0/1/2/3을 정한다),
    /// (2) 뽑힌 사건마다 순서대로 [사건 Next(풀 크기) 1회 → 그 사건의 소문 Next(연결 소문 수) 1회]. 연결 소문이 1개여도 Next(1)을 부른다
    /// (분기와 무관하게 호출 수가 같아야 결정성 검증이 쉽다). 풀이 비어 멈추면 거기서 끝이다. 풀은 사건 배열 순서를 유지한다.
    /// (3) falseRate &gt; 0이면 뽑힌 사건마다 순서대로 거짓 소문 판정 NextDouble() 1회(&lt; falseRate면 효과 미등록). falseRate가 0이면 호출하지 않는다.
    /// 야간 전투 노이즈의 난수는 이 호출보다 앞서 EndDay에서 소비된다(EconomySimulation 주석 참조).
    ///
    /// 판단(명세 공백):
    /// - EVT-000(1일 차 고정 사건, §2.3)은 풀에 들이지 않는다 — 등장 조건이 '일차 = 1'이라 2일 차 이후에는 어차피 만족되지 않지만 조건 문법과 무관하게 막는다.
    /// - 효과가 '없음'뿐인 사건, 연결 소문이 하나도 없는 사건도 풀에서 뺀다(공시할 소문이 없으면 §5.11-5를 따를 수 없다).
    /// - 이번 빌드는 기간형 5종(채굴량·길드 생산량·장비 파손율·원정 피로도·완제품 유입량)만 적용한다. 그 밖의 종류(즉시형 4종 포함)가
    ///   생성자에 들어오면 조용히 무시하지 않고 <see cref="NotSupportedException"/>으로 거부한다.
    /// - 효과 값은 float이라 (decimal)로 옮겨 1 + v를 구한다(-0.3f가 -0.30000001...로 번지지 않게).
    /// - 등장 조건의 D(위험도)는 소수 위험도를 내림해 비교한다. 이번 빌드의 조건은 전부 일차 조건이라 영향이 없다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EventDirector : IEffectModifiers
    {
        /// <summary>1일 차 고정 사건(§2.3, 효과 없음).</summary>
        public const string FixedEventId = "EVT-000";

        readonly EventSpec[] events;
        readonly Dictionary<string, int> indexOfEvent = new Dictionary<string, int>();
        readonly List<EffectSpec>[] periodicEffectsOf;   // 사건 인덱스 -> 구현된 기간형 효과(없음 제외)
        readonly RumourSpec[] rumours;
        readonly Dictionary<string, RumourSpec> rumourById = new Dictionary<string, RumourSpec>();
        readonly RumourSpec[][] rumoursOf;               // 사건 인덱스 -> 그 사건을 가리키는 소문들(소문 배열 순서)
        readonly int[][] conflictsOf;                    // 사건 인덱스 -> 소문이 하나라도 겹치는 다른 사건들
        readonly bool[] eligible;                        // 풀에 들어갈 수 있는 사건
        readonly double[] countWeights;

        readonly List<ActiveEvent> activeEvents = new List<ActiveEvent>();
        readonly List<string> todayEventIds = new List<string>();
        readonly List<string> todayFalseEventIds = new List<string>();
        readonly List<string> todayRumourIds = new List<string>();
        readonly List<RumourSpec> todayRumourSpecs = new List<RumourSpec>();

        /// <summary>효과 적용 중인 사건들(§5.11 입력 <c>ActiveEvents</c>). 기간형 효과가 있는 사건만 오른다.</summary>
        public IReadOnlyList<ActiveEvent> ActiveEvents => activeEvents;

        /// <summary>오늘 새로 고른 사건 ID들(가장 최근 선정만). 개발·시뮬레이션·테스트 전용 — 플레이어에게 사건 ID를 내보내지 않는다(기획서 §4.3).</summary>
        public IReadOnlyList<string> TodayEventIds => todayEventIds;

        /// <summary>오늘 뽑은 사건 중 거짓 소문이라 효과가 등록되지 않은 사건 ID들(가장 최근 선정만). 개발·시뮬레이션·테스트 전용 — 플레이어에게 내보내지 않는다.</summary>
        public IReadOnlyList<string> TodayFalseEventIds => todayFalseEventIds;

        /// <summary>오늘 공시된 소문 ID들(가장 최근 선정만).</summary>
        public IReadOnlyList<string> TodayRumourIds => todayRumourIds;

        /// <summary>오늘 공시된 소문 정의들. <see cref="RumourSpec.LinkedEventIds"/>는 플레이어에게 내보내면 안 되는 정보다.</summary>
        public IReadOnlyList<RumourSpec> TodayRumourSpecs => todayRumourSpecs;

        public EventDirector(IReadOnlyList<EventSpec> events, IReadOnlyList<EffectSpec> effects, IReadOnlyList<RumourSpec> rumours,
            SimulationParameters parameters)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            if (rumours == null) throw new ArgumentNullException(nameof(rumours));
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));

            var weights = parameters.EventCountWeights;
            if (weights == null || weights.Length != 4)
                throw new ArgumentException("EventCountWeights는 발생 수 0/1/2/3 네 칸이어야 한다.", nameof(parameters));
            double weightSum = 0;
            foreach (var w in weights)
            {
                if (double.IsNaN(w) || w < 0) throw new ArgumentException("EventCountWeights에 음수·NaN이 있다.", nameof(parameters));
                weightSum += w;
            }
            if (weightSum <= 0) throw new ArgumentException("EventCountWeights의 합이 0이다.", nameof(parameters));
            countWeights = (double[])weights.Clone();

            this.events = new EventSpec[events.Count];
            periodicEffectsOf = new List<EffectSpec>[events.Count];
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i] ?? throw new ArgumentException($"events[{i}]가 null이다.", nameof(events));
                if (!indexOfEvent.TryAdd(e.Id, i)) throw new ArgumentException($"사건 ID가 중복이다: {e.Id}.", nameof(events));
                this.events[i] = e;
                periodicEffectsOf[i] = new List<EffectSpec>();
            }

            foreach (var f in effects)
            {
                if (f == null) throw new ArgumentException("effects에 null이 있다.", nameof(effects));
                if (!indexOfEvent.TryGetValue(f.EventId, out int ei))
                    throw new ArgumentException($"효과가 알 수 없는 사건 {f.EventId}를 가리킨다.", nameof(effects));
                if (f.Kind == EffectKind.None) continue;
                if (!IsImplementedPeriodic(f.Kind))
                    throw new NotSupportedException(
                        $"사건 {f.EventId}의 효과 종류 {f.Kind}는 이번 빌드에서 구현되지 않았다(기간형 5종만 지원: 채굴량·길드 생산량·장비 파손율·원정 피로도·완제품 유입량).");
                ValidatePeriodic(f);
                periodicEffectsOf[ei].Add(f);
            }

            this.rumours = new RumourSpec[rumours.Count];
            var rumourLists = new List<RumourSpec>[events.Count];
            for (int i = 0; i < rumourLists.Length; i++) rumourLists[i] = new List<RumourSpec>();
            for (int i = 0; i < rumours.Count; i++)
            {
                var r = rumours[i] ?? throw new ArgumentException($"rumours[{i}]가 null이다.", nameof(rumours));
                if (!rumourById.TryAdd(r.Id, r)) throw new ArgumentException($"소문 ID가 중복이다: {r.Id}.", nameof(rumours));
                this.rumours[i] = r;
                foreach (var eventId in r.LinkedEventIds)
                {
                    if (!indexOfEvent.TryGetValue(eventId, out int ei))
                        throw new ArgumentException($"소문 {r.Id}이 알 수 없는 사건 {eventId}를 가리킨다.", nameof(rumours));
                    if (!rumourLists[ei].Contains(r)) rumourLists[ei].Add(r);
                }
            }

            rumoursOf = new RumourSpec[events.Count][];
            for (int i = 0; i < rumoursOf.Length; i++) rumoursOf[i] = rumourLists[i].ToArray();

            // 소문이 하나라도 겹치는 사건 쌍(자기 자신 제외).
            conflictsOf = new int[events.Count][];
            for (int i = 0; i < conflictsOf.Length; i++)
            {
                var set = new SortedSet<int>();
                foreach (var r in rumoursOf[i])
                    foreach (var eventId in r.LinkedEventIds)
                    {
                        int other = indexOfEvent[eventId];
                        if (other != i) set.Add(other);
                    }
                var array = new int[set.Count];
                set.CopyTo(array);
                conflictsOf[i] = array;
            }

            eligible = new bool[events.Count];
            for (int i = 0; i < eligible.Length; i++)
                eligible[i] = this.events[i].Id != FixedEventId && periodicEffectsOf[i].Count > 0 && rumoursOf[i].Length > 0;
        }

        /// <summary>이 빌드가 적용하는 기간형 효과 종류인가. 콘텐츠 변환기(App)의 통과 목록과 같은 5종이다.</summary>
        public static bool IsImplementedPeriodic(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.MiningYield:
                case EffectKind.GuildOutput:
                case EffectKind.EquipmentBreakRate:
                case EffectKind.ExpeditionFatigue:
                case EffectKind.ProductInflow:
                    return true;
                default:
                    return false;
            }
        }

        static void ValidatePeriodic(EffectSpec f)
        {
            if (f.DurationDays < 1)
                throw new ArgumentException($"사건 {f.EventId}의 기간형 효과 {f.Kind}는 적용 기간이 1일 이상이어야 한다(값 {f.DurationDays}).");
            if (float.IsNaN(f.Value) || float.IsInfinity(f.Value))
                throw new ArgumentException($"사건 {f.EventId}의 효과 {f.Kind} 값이 NaN·무한이다.");

            bool ok;
            switch (f.Kind)
            {
                case EffectKind.MiningYield:
                case EffectKind.GuildOutput:
                    ok = f.Target.IsItem && ItemIds.IsMaterial(f.Target.Item);
                    break;
                case EffectKind.EquipmentBreakRate:
                    ok = f.Target.IsItem && (f.Target.Item == ItemId.IronSword || f.Target.Item == ItemId.LeatherArmor);
                    break;
                case EffectKind.ExpeditionFatigue:
                    ok = f.Target.Scope == EffectScope.Expedition;
                    break;
                case EffectKind.ProductInflow:
                    ok = f.Target.IsItem && ItemIds.IsProduct(f.Target.Item);
                    break;
                default:
                    ok = false;
                    break;
            }
            if (!ok) throw new ArgumentException($"사건 {f.EventId}의 효과 {f.Kind}에 맞지 않는 대상이다: {f.Target}.");
        }

        // ── 1일 차 (§2.3) ────────────────────────────────────────

        /// <summary>
        /// 1일 차 아침: 사건 선정을 생략하고 고정 사건 EVT-000과 그 소문(EVT-000에 연결된 첫 소문, 데이터상 RUM-000)을 공시한다.
        /// 적용 중인 사건은 없고 난수를 쓰지 않는다. EVT-000이 데이터에 없으면(작은 테스트 픽스처) 공시도 비어 있다.
        /// </summary>
        public void StartDay1()
        {
            activeEvents.Clear();
            ClearToday();
            if (!indexOfEvent.TryGetValue(FixedEventId, out int fixedIndex)) return;

            todayEventIds.Add(FixedEventId);
            if (rumoursOf[fixedIndex].Length > 0) AddRumour(rumoursOf[fixedIndex][0]);
        }

        // ── ⑤ 사건·소문 선정 ─────────────────────────────────────

        /// <summary>
        /// 아침 시작: 이미 켜진 효과의 기간을 1 줄이고 0이 된 효과를, 효과가 다 사라진 사건을 제거한 뒤(§5.12-3),
        /// 어제 뽑아 대기 중이던 효과를 켠다(Remaining = DurationDays로 시작). 순서가 이래야 어제 뽑은 효과가 오늘 곧바로 한 번 줄지 않는다.
        /// 2일 차 이후 아침마다 <see cref="Advance"/>보다 먼저 한 번 부른다. 난수를 쓰지 않는다.
        /// </summary>
        public void BeginMorning()
        {
            for (int i = activeEvents.Count - 1; i >= 0; i--)
            {
                var active = activeEvents[i];
                for (int k = active.Effects.Count - 1; k >= 0; k--)
                {
                    var effect = active.Effects[k];
                    if (effect.Pending) continue;
                    effect.Remaining--;
                    if (effect.Remaining <= 0) active.Effects.RemoveAt(k);
                }
                if (active.Effects.Count == 0) activeEvents.RemoveAt(i);
            }

            foreach (var active in activeEvents)
                foreach (var effect in active.Effects) effect.Pending = false;
        }

        /// <summary>
        /// 순서 ⑤: 발생 수 추첨 → 후보 풀 → 순차 선택 → 소문 선택 → 효과 등록(대기). 2일 차 이후 아침마다 <see cref="BeginMorning"/> 다음에 한 번 부른다.
        /// falseRate는 거짓 소문 비율(0이면 판정 난수를 쓰지 않는다). 난수 소비 순서는 클래스 주석 참조.
        /// </summary>
        public void Advance(int day, double danger, Random rng, double falseRate = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            ClearToday();

            // ⑤-2 발생 수 추첨 — 난수 정확히 1회.
            int count = DrawEventCount(rng);

            // ⑤-3 후보 풀: 등장 조건 충족 + 적용 중인 사건·그와 소문이 겹치는 사건 제외.
            var blocked = new bool[events.Length];
            foreach (var active in activeEvents)
            {
                int ai = indexOfEvent[active.EventId];
                blocked[ai] = true;
                foreach (int other in conflictsOf[ai]) blocked[other] = true;
            }

            long dangerFloor = (long)Math.Floor(danger);
            var pool = new List<int>();
            for (int i = 0; i < events.Length; i++)
            {
                if (!eligible[i] || blocked[i]) continue;
                if (ConditionsHold(events[i], day, dangerFloor)) pool.Add(i);
            }

            // ⑤-4·⑤-5 순차 선택 + 소문 선택.
            var picked = new List<int>();
            for (int n = 0; n < count && pool.Count > 0; n++)
            {
                int chosen = pool[rng.Next(pool.Count)];
                picked.Add(chosen);

                var linked = rumoursOf[chosen];
                AddRumour(linked[rng.Next(linked.Length)]);
                todayEventIds.Add(events[chosen].Id);

                var conflicts = conflictsOf[chosen];
                pool.RemoveAll(e => e == chosen || Array.IndexOf(conflicts, e) >= 0);
            }

            // ⑤-6 효과 적용 등록: 기간형 효과를 가진 사건을 ActiveEvents에 대기 상태로 올린다.
            // 거짓 소문이면 소문만 공시되고 효과는 등록하지 않는다(재선정 차단도 없다).
            foreach (int chosen in picked)
            {
                if (falseRate > 0 && rng.NextDouble() < falseRate)
                {
                    todayFalseEventIds.Add(events[chosen].Id);
                    continue;
                }
                var effects = new List<ActiveEffect>();
                foreach (var spec in periodicEffectsOf[chosen])
                    effects.Add(new ActiveEffect(spec, (double)(1m + (decimal)spec.Value)));
                activeEvents.Add(new ActiveEvent(events[chosen].Id, effects));
            }
        }

        int DrawEventCount(Random rng)
        {
            double sum = 0;
            foreach (var w in countWeights) sum += w;

            double u = rng.NextDouble() * sum;
            double cumulative = 0;
            int lastPositive = 0;
            for (int i = 0; i < countWeights.Length; i++)
            {
                if (countWeights[i] <= 0) continue;
                lastPositive = i;
                cumulative += countWeights[i];
                if (u < cumulative) return i;
            }
            return lastPositive; // 부동소수 오차로 u가 합계에 닿은 경우.
        }

        static bool ConditionsHold(EventSpec spec, int day, long danger)
        {
            foreach (var condition in spec.Conditions)
                if (!condition.IsSatisfied(day, danger)) return false;
            return true;
        }

        void ClearToday()
        {
            todayEventIds.Clear();
            todayFalseEventIds.Clear();
            todayRumourIds.Clear();
            todayRumourSpecs.Clear();
        }

        void AddRumour(RumourSpec rumour)
        {
            todayRumourIds.Add(rumour.Id);
            todayRumourSpecs.Add(rumour);
        }

        // ── 조회 ─────────────────────────────────────────────────

        /// <summary>ID로 소문 정의를 찾는다. 없으면 null.</summary>
        public RumourSpec RumourSpecOf(string rumourId)
            => rumourId != null && rumourById.TryGetValue(rumourId, out var spec) ? spec : null;

        // ── IEffectModifiers (§5.12-1 곱 적용) ───────────────────

        /// <summary>E^mine_i — 원재료 i(마석 포함)의 채굴량 배율.</summary>
        public double Mining(ItemId raw) => Combined(EffectKind.MiningYield, true, raw);

        /// <summary>E^output_j — 원재료 i(마석 포함)로 만드는 완제품의 길드 생산량 배율.</summary>
        public double GuildOutput(ItemId raw) => Combined(EffectKind.GuildOutput, true, raw);

        /// <summary>E^break_j — 장비(철검/가죽 갑옷)의 파손율 배율. 상한 1.0은 호출하는 쪽(⑪)이 건다.</summary>
        public double Break(ItemId equipment) => Combined(EffectKind.EquipmentBreakRate, true, equipment);

        /// <summary>E^fatigue — 원정 피로도 배율.</summary>
        public double Fatigue() => Combined(EffectKind.ExpeditionFatigue, false, default);

        /// <summary>E^inflow_j — 완제품 j의 길드 가공 산출량 배율.</summary>
        public double Inflow(ItemId product) => Combined(EffectKind.ProductInflow, true, product);

        /// <summary>
        /// 지금 적용 중인(대기 제외) 효과가 품목을 직접 대상으로 삼는 품목 표시. 배율 계산(<see cref="Combined"/>)과 같은 기준이다.
        /// 시세 고시 시점에 불러 그날 시세에 반영된 사건 효과의 표식으로 굳힌다. 품목 대상이 아닌 효과(원정 피로도 등)는 표시하지 않는다.
        /// 남은 기간·배율·사건 ID는 내보내지 않는다.
        /// </summary>
        public bool[] ActiveEffectItems()
        {
            var marks = new bool[ItemIds.Count];
            foreach (var active in activeEvents)
                foreach (var effect in active.Effects)
                {
                    if (effect.Pending) continue;
                    var target = effect.Spec.Target;
                    if (target.IsItem) marks[(int)target.Item] = true;
                }
            return marks;
        }

        // E = max(0, Π(1 + v)) — 적용 중(대기 제외)인 같은 종류·같은 대상의 효과를 모두 곱한다. 없으면 1.0.
        double Combined(EffectKind kind, bool byItem, ItemId item)
        {
            double e = 1.0;
            foreach (var active in activeEvents)
                foreach (var effect in active.Effects)
                {
                    if (effect.Pending) continue;   // 아직 켜지지 않은 효과
                    var spec = effect.Spec;
                    if (spec.Kind != kind) continue;
                    if (byItem && !(spec.Target.IsItem && spec.Target.Item == item)) continue;
                    e *= effect.Multiplier;
                }
            return Math.Max(0.0, e);
        }
    }
}
