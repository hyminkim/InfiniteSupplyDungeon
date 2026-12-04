using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.App
{
    /// <summary>
    /// 출하된 ContentTable.asset → ContentTableConverter → EventDirector를 실제 BalanceTable 파라미터의 EconomySimulation에 꽂고
    /// 아무것도 사지 않는 플레이어로 2,000일을 돌려 사건 레이어의 불변식과 분포를 확인한다. 통계는 콘솔에 한 번 남긴다.
    /// </summary>
    public class EventDirectorRealDataTests
    {
        const string Folder = "Assets/Script/Data/";
        const int Days = 2000;
        static readonly int[] Seeds = { 1, 7, 42, 20260911, 99991 };

        ContentSpecs specs;
        SimulationParameters parameters;
        HashSet<string> highPriorityIds;
        Dictionary<string, HashSet<string>> rumourIdsOfEvent;

        [SetUp]
        public void SetUp()
        {
            var content = AssetDatabase.LoadAssetAtPath<ContentTable>(Folder + "ContentTable.asset");
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTable>(Folder + "BalanceTable.asset");
            Assert.IsNotNull(content);
            Assert.IsNotNull(balance);
            specs = ContentTableConverter.Convert(content);
            parameters = EndlessParameters(balance);

            highPriorityIds = new HashSet<string>(specs.Events.Select(e => e.Id));
            rumourIdsOfEvent = specs.Events.ToDictionary(e => e.Id, e => new HashSet<string>());
            foreach (var r in specs.Rumours)
                foreach (var id in r.LinkedEventIds) rumourIdsOfEvent[id].Add(r.Id);
        }

        EventDirector NewDirector() => new EventDirector(specs.Events, specs.Effects, specs.Rumours, parameters);

        EconomySimulation NewSim(int seed)
        {
            var sim = new EconomySimulation(parameters, new Random(seed), null, null, NewDirector());
            sim.Initialize();
            return sim;
        }

        bool Overlap(string a, string b) => rumourIdsOfEvent[a].Overlaps(rumourIdsOfEvent[b]);

        [Test]
        public void ShippedData_BuildsADirector()
        {
            var director = NewDirector();

            Assert.AreEqual(0, director.ActiveEvents.Count);
            Assert.IsNotNull(director.RumourSpecOf("RUM-000"));
            Assert.AreEqual(171, specs.Events.Length);
        }

        [Test]
        public void Day1_IsEvt000AndRum000()
        {
            foreach (int seed in Seeds)
            {
                var sim = NewSim(seed);
                CollectionAssert.AreEqual(new[] { "EVT-000" }, sim.TodayEventIds, $"seed {seed}");
                CollectionAssert.AreEqual(new[] { "RUM-000" }, sim.TodayRumourSpecs.Select(r => r.Id).ToArray(), $"seed {seed}");
                Assert.AreEqual(0, sim.Events.ActiveEvents.Count);
            }
        }

        [Test]
        public void IdlePlayer_2000Days_HoldsEveryInvariant()
        {
            var everPicked = new HashSet<string>();
            var histogram = new int[4];
            long totalDays = 0;

            var picksByKind = new Dictionary<EffectKind, int>();
            var eventsById = specs.Events.ToDictionary(e => e.Id);
            long daysWithActive = 0, daysWithSameTargetStack = 0, daysWithZeroE = 0, daysWithAnyActiveEffectsMoreThanOne = 0;
            double minE = 1.0, maxE = 1.0;
            int maxActive = 0;
            int zeroEvents = 0;
            var zeroDetails = new HashSet<string>();

            foreach (int seed in Seeds)
            {
                var sim = NewSim(seed);
                var director = sim.Events;

                for (int day = 1; day <= Days; day++)
                {
                    // ── 아침(⑤ 직후) 점검 ──
                    Assert.AreEqual(day, sim.Day);
                    var today = sim.TodayEventIds;
                    if (day == 1)
                    {
                        CollectionAssert.AreEqual(new[] { "EVT-000" }, today);
                    }
                    else
                    {
                        histogram[today.Count]++;
                        totalDays++;
                        foreach (var id in today)
                        {
                            Assert.AreNotEqual("EVT-000", id, $"seed {seed} day {day}");
                            Assert.IsTrue(highPriorityIds.Contains(id), $"seed {seed} day {day}: {id}는 높음 우선순위 목록에 없다");
                            everPicked.Add(id);
                        }
                        Assert.AreEqual(today.Count, sim.TodayRumourSpecs.Count);
                        for (int i = 0; i < today.Count; i++)
                        {
                            Assert.IsTrue(rumourIdsOfEvent[today[i]].Contains(sim.TodayRumourSpecs[i].Id), $"seed {seed} day {day}: 공시 소문이 사건과 연결돼 있지 않다");
                            for (int j = i + 1; j < today.Count; j++)
                                Assert.IsFalse(Overlap(today[i], today[j]), $"seed {seed} day {day}: 같은 날 {today[i]}/{today[j]} 소문 겹침");
                        }
                        foreach (var id in today)
                        {
                            var eff = specs.Effects.First(f => f.EventId == id);
                            picksByKind[eff.Kind] = picksByKind.TryGetValue(eff.Kind, out int c) ? c + 1 : 1;
                        }
                    }

                    var active = director.ActiveEvents.Select(a => a.EventId).ToList();
                    Assert.AreEqual(active.Count, active.Distinct().Count());
                    for (int i = 0; i < active.Count; i++)
                        for (int j = i + 1; j < active.Count; j++)
                            Assert.IsFalse(Overlap(active[i], active[j]), $"seed {seed} day {day}: 적용 중 {active[i]}/{active[j]} 소문 겹침");
                    foreach (var a in director.ActiveEvents) Assert.That(a.RemainingDays, Is.InRange(1, 2));

                    if (active.Count > 0) daysWithActive++;
                    if (active.Count > 1) daysWithAnyActiveEffectsMoreThanOne++;
                    maxActive = Math.Max(maxActive, active.Count);

                    // 같은 종류·같은 대상에 효과가 둘 이상 쌓인 날, 그리고 배율 범위.
                    var multipliers = new List<double>();
                    foreach (var raw in ItemIds.Materials) { multipliers.Add(director.Mining(raw)); multipliers.Add(director.GuildOutput(raw)); }
                    foreach (var prod in ItemIds.Products) multipliers.Add(director.Inflow(prod));
                    multipliers.Add(director.Break(ItemId.IronSword));
                    multipliers.Add(director.Break(ItemId.LeatherArmor));
                    multipliers.Add(director.Fatigue());
                    foreach (var m in multipliers)
                    {
                        minE = Math.Min(minE, m);
                        maxE = Math.Max(maxE, m);
                        Assert.GreaterOrEqual(m, 0.0);
                    }
                    if (multipliers.Any(m => m <= 0.0)) { daysWithZeroE++; }
                    var activeEffects = active.SelectMany(id => specs.Effects.Where(f => f.EventId == id)).ToList();
                    if (activeEffects.GroupBy(f => (f.Kind, f.Target.Scope, f.Target.Item)).Any(g => g.Count() > 1)) daysWithSameTargetStack++;
                    foreach (var f in activeEffects) if (f.Value <= -1f) { zeroEvents++; zeroDetails.Add(f.EventId); }

                    // ── 하루: 아무것도 사지 않고 영업 → 하루 종료 ──
                    Assert.AreEqual(0, sim.Shop.Overflow, $"seed {seed} day {day}: 아무것도 사지 않는데 과적");
                    sim.OpenBusiness();
                    Assert.AreEqual(0, sim.Shop.Overflow, $"seed {seed} day {day}: 영업 후 과적");
                    sim.EndDay();

                    Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold, $"seed {seed} day {day}: 통화 원장");
                }
            }

            // 분포: 30/40/20/10에서 풀·소문 겹침 탈락으로 약간 낮아질 수는 있어도 크게 어긋나선 안 된다.
            var expected = new[] { 0.3, 0.4, 0.2, 0.1 };
            var observed = histogram.Select(h => h / (double)totalDays).ToArray();
            for (int n = 0; n < 4; n++) Assert.AreEqual(expected[n], observed[n], 0.03, $"N_evt = {n}");

            Assert.AreEqual(170, everPicked.Count, $"170건 중 한 번도 안 뽑힌 사건: {string.Join(",", highPriorityIds.Where(id => id != "EVT-000" && !everPicked.Contains(id)))}");

            var sb = new StringBuilder();
            sb.AppendLine($"[EventDirector 2,000일 x {Seeds.Length}시드 / 아무것도 안 사는 플레이어]");
            sb.AppendLine($"발생 수 분포(2일 차~): 0={observed[0]:P1} 1={observed[1]:P1} 2={observed[2]:P1} 3={observed[3]:P1}");
            long pickTotal = picksByKind.Values.Sum();
            sb.AppendLine("종류별 발생 비율: " + string.Join(", ", picksByKind.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value / (double)pickTotal:P1} ({kv.Value})")));
            sb.AppendLine($"서로 다른 사건 수: {everPicked.Count}, 하루 평균 발생 {pickTotal / (double)totalDays:F2}건");
            sb.AppendLine($"적용 중 사건이 있는 날 {daysWithActive / (double)(Days * Seeds.Length):P1}, 2건 이상 동시 적용 {daysWithAnyActiveEffectsMoreThanOne / (double)(Days * Seeds.Length):P1}, 최대 동시 적용 {maxActive}건");
            sb.AppendLine($"같은 종류·대상 효과가 겹쳐 곱해진 날 {daysWithSameTargetStack / (double)(Days * Seeds.Length):P2}");
            sb.AppendLine($"배율 E 범위 [{minE:F3}, {maxE:F3}], E가 0인 날 {daysWithZeroE}, -100% 이하 효과 적용일(사건-일) {zeroEvents} ({string.Join(",", zeroDetails)})");
            UnityEngine.Debug.Log(sb.ToString());
        }

        [Test]
        public void SameSeed_SameCalendar()
        {
            string Run()
            {
                var sim = NewSim(123);
                var log = new List<string>();
                for (int day = 1; day <= 300; day++)
                {
                    log.Add(string.Join(",", sim.TodayEventIds) + "/" + string.Join(",", sim.TodayRumourSpecs.Select(r => r.Id)));
                    sim.OpenBusiness();
                    sim.EndDay();
                }
                return string.Join(";", log);
            }

            Assert.AreEqual(Run(), Run());
        }

        // 판단: 출하 수치로 수십~수천 일을 도는 테스트라 던전 기한·수리비 패배로 게임이 끝나지 않게 복제본에서만 끈다(출하 자산은 건드리지 않는다).
        static SimulationParameters EndlessParameters(BalanceTable balance)
        {
            var copy = UnityEngine.Object.Instantiate(balance);
            var so = new SerializedObject(copy);
            so.FindProperty("dungeonDeadlineDays").intValue = 100000;
            so.FindProperty("repairDefeatEndsGame").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            var parameters = BalanceTableConverter.ToParameters(copy);
            UnityEngine.Object.DestroyImmediate(copy);
            return parameters;
        }
    }
}
