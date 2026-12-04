using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>크리티컬이 난 턴의 종류. 모험가 크리티컬 = 몬스터 체력(빨강)이 크게 깎임, 몬스터 크리티컬 = 모험가 체력(파랑)이 크게 깎임.</summary>
    public enum CombatCrit
    {
        None,
        Adventurer,
        Monster,
    }

    /// <summary>
    /// 밤 전투 연출 전용 게이지 재배분(시뮬레이션 결과는 바꾸지 않는다).
    /// 턴 기록의 감소량 중 몇 턴을 골라 다른 턴의 <see cref="CritMultiplier"/>배로 크게 깎고, 같은 구간의 나머지 턴을 그만큼 줄여
    /// 전체 감소량과 마지막 턴 값(= 전투 결과)을 그대로 지킨다.
    /// 포션을 마신 턴은 값을 그대로 두는 기준점이다: 파랑은 포션 턴 사이 구간마다 따로 재배분해 회복량이 바뀌지 않고 1을 넘지 않는다.
    /// 구간 안에서는 계속 줄기만 하므로 원래 기록보다 먼저 바닥나 보이는 일이 없다(그래도 검사해 어긋나면 다른 턴을 고른다).
    /// </summary>
    public sealed class CombatCritPlan
    {
        /// <summary>크리티컬 턴의 감소량 = 다른 턴의 몇 배.</summary>
        public const float CritMultiplier = 2.5f;
        /// <summary>크리티컬 턴끼리(양쪽 합쳐) 최소 몇 턴 떨어뜨리는지(기본값). 화면은 컷인 길이에 맞춰 더 크게 넘긴다.</summary>
        public const int MinTurnGap = 3;
        /// <summary>한쪽 크리티컬 최대 횟수.</summary>
        public const int MaxPerSide = 2;

        const float Epsilon = 1e-4f;

        readonly float[] blue;
        readonly float[] red;
        readonly CombatCrit[] crits;

        /// <summary>턴 종료 시 보여 줄 파랑(모험가 체력) 채움.</summary>
        public IReadOnlyList<float> Blue => blue;
        /// <summary>턴 종료 시 보여 줄 빨강(몬스터 체력) 채움.</summary>
        public IReadOnlyList<float> Red => red;
        /// <summary>턴별 크리티컬 종류.</summary>
        public IReadOnlyList<CombatCrit> Crits => crits;
        public int Count => crits.Length;

        CombatCritPlan(float[] blue, float[] red, CombatCrit[] crits)
        {
            this.blue = blue;
            this.red = red;
            this.crits = crits;
        }

        /// <summary>크리티컬 없이 턴 기록을 그대로 보여 주는 계획.</summary>
        public static CombatCritPlan Plain(IReadOnlyList<CombatTurnView> turns)
        {
            int n = turns != null ? turns.Count : 0;
            var b = new float[n];
            var r = new float[n];
            for (int i = 0; i < n; i++)
            {
                b[i] = turns[i].Blue;
                r[i] = turns[i].Red;
            }
            return new CombatCritPlan(b, r, new CombatCrit[n]);
        }

        /// <summary>
        /// 크리티컬 턴을 고르고 게이지 값을 재배분한다. 같은 입력·시드면 같은 결과다.
        /// <paramref name="startRed"/>는 빨강의 시작값(밤이 오기 전 던전 체력 비율 — 지난밤에 깎였으면 1보다 낮다).
        /// 양쪽 각각 1~<see cref="MaxPerSide"/>번을 노리되, 조건을 만족하는 턴이 없으면 그만큼 덜 넣는다.
        /// </summary>
        public static CombatCritPlan Build(float startBlue, IReadOnlyList<CombatTurnView> turns, int seed, int minTurnGap = MinTurnGap, float startRed = 1f)
        {
            var plain = Plain(turns);
            int n = plain.Count;
            if (n < 3) return plain;

            var origBlue = plain.blue;
            var origRed = plain.red;
            var potion = new bool[n];
            for (int i = 0; i < n; i++) potion[i] = turns[i].PotionUsed;

            var rng = new Random(seed);
            // 양쪽이 번갈아 자리를 고른다(먼저 고르는 쪽은 무작위). 한쪽이 자리를 다 차지하지 않게 한다.
            var requests = new List<CombatCrit>();
            int adv = 1 + rng.Next(MaxPerSide);
            int mon = 1 + rng.Next(MaxPerSide);
            bool advFirst = rng.Next(2) == 0;
            for (int round = 0; round < MaxPerSide; round++)
            {
                if (advFirst && round < adv) requests.Add(CombatCrit.Adventurer);
                if (round < mon) requests.Add(CombatCrit.Monster);
                if (!advFirst && round < adv) requests.Add(CombatCrit.Adventurer);
            }

            var crits = new CombatCrit[n];
            var advSet = new HashSet<int>();
            var monSet = new HashSet<int>();
            float[] blue = origBlue;
            float[] red = origRed;

            foreach (var side in requests)
            {
                bool isAdv = side == CombatCrit.Adventurer;
                // 모험가 크리티컬은 빨강(몬스터 체력), 몬스터 크리티컬은 파랑(모험가 체력)을 깎는다.
                float start = isAdv ? startRed : startBlue;
                float[] orig = isAdv ? origRed : origBlue;
                var set = isAdv ? advSet : monSet;

                var candidates = new List<int>();
                for (int i = 1; i < n - 1; i++) // 첫 턴과 마지막 턴(결과가 나는 턴)은 빼 둔다.
                {
                    if (crits[i] != CombatCrit.None || TooClose(crits, i, Math.Max(1, minTurnGap))) continue;
                    if (!isAdv && potion[i]) continue;
                    if (orig[i - 1] - orig[i] <= Epsilon) continue;
                    if (SegmentLength(i, n, isAdv ? null : potion) < 2) continue; // 혼자인 구간은 나눌 다른 턴이 없다.
                    candidates.Add(i);
                }
                Shuffle(candidates, rng);

                foreach (int turn in candidates)
                {
                    set.Add(turn);
                    var reshaped = Reshape(start, orig, set, isAdv ? null : potion);
                    if (reshaped != null)
                    {
                        crits[turn] = side;
                        if (isAdv) red = reshaped;
                        else blue = reshaped;
                        break;
                    }
                    set.Remove(turn);
                }
            }

            return new CombatCritPlan((float[])blue.Clone(), (float[])red.Clone(), crits);
        }

        static bool TooClose(CombatCrit[] crits, int turn, int gap)
        {
            for (int i = Math.Max(0, turn - gap + 1); i < Math.Min(crits.Length, turn + gap); i++)
                if (crits[i] != CombatCrit.None) return true;
            return false;
        }

        // 기준점(포션 턴) 사이 구간의 길이. 기준점이 없으면 전체가 한 구간이다.
        static int SegmentLength(int turn, int n, bool[] anchors)
        {
            int a = turn, b = turn;
            while (a - 1 >= 0 && !IsAnchor(anchors, a - 1)) a--;
            while (b + 1 < n && !IsAnchor(anchors, b + 1)) b++;
            return b - a + 1;
        }

        static bool IsAnchor(bool[] anchors, int i) => anchors != null && anchors[i];

        // 기준점(포션 턴)이 아닌 턴이 이어진 구간마다, 구간 끝 값을 지킨 채 감소량을 다시 나눈다:
        // 크리티컬 턴은 원래 감소량 × 배수, 나머지는 원래대로 두고 구간 전체를 같은 비율로 줄여 합계를 맞춘다.
        // 기준점 턴과 크리티컬이 없는 구간은 원래 값 그대로다. 마지막 턴은 항상 원래 값이다.
        static float[] Reshape(float start, float[] orig, HashSet<int> critTurns, bool[] anchors)
        {
            int n = orig.Length;
            var result = (float[])orig.Clone();
            int i = 0;
            while (i < n)
            {
                if (IsAnchor(anchors, i)) { i++; continue; }
                int a = i, b = i;
                while (b + 1 < n && !IsAnchor(anchors, b + 1)) b++;
                i = b + 1;

                bool hasCrit = false;
                for (int t = a; t <= b; t++) hasCrit |= critTurns.Contains(t);
                if (!hasCrit) continue;

                double from = a == 0 ? start : orig[a - 1];
                double total = 0, weighted = 0;
                for (int t = a; t <= b; t++)
                {
                    double loss = Math.Max(0.0, (t == 0 ? start : orig[t - 1]) - orig[t]);
                    total += loss;
                    weighted += loss * (critTurns.Contains(t) ? CritMultiplier : 1.0);
                }
                if (total <= Epsilon || weighted <= 0) return null;
                double scale = total / weighted;

                double value = from;
                for (int t = a; t <= b; t++)
                {
                    double loss = Math.Max(0.0, (t == 0 ? start : orig[t - 1]) - orig[t]);
                    value -= loss * scale * (critTurns.Contains(t) ? CritMultiplier : 1.0);
                    result[t] = (float)value;
                }
                result[b] = orig[b]; // 구간 끝은 원래 값(부동소수 오차 제거).
            }

            for (int t = 0; t < n - 1; t++)
            {
                if (result[t] < -Epsilon || result[t] > 1f + Epsilon) return null;
                // 원래 기록이 아직 버티던 턴에 먼저 바닥나 보이면 결과가 바뀐 것처럼 보인다.
                if (orig[t] > Epsilon && result[t] <= Epsilon) return null;
                result[t] = Math.Max(0f, Math.Min(1f, result[t]));
            }
            result[n - 1] = orig[n - 1];
            return result;
        }

        static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
