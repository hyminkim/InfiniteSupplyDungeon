using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 손님 한 명이 산 것과 하는 말. 팔린 개수마다 말풍선이 하나씩이다: <see cref="Units"/>[i]를 살 때 <see cref="Lines"/>[i]를 말한다.
    /// 아무것도 안 샀으면 <see cref="Units"/>는 비어 있고 <see cref="Lines"/>는 <see cref="BusinessPlan.BrowseLine"/> 하나뿐이다.
    /// </summary>
    public sealed class CustomerPlan
    {
        /// <summary>산 개수 하나하나(제품 순서대로, 한 개 = 한 항목).</summary>
        public readonly List<ItemId> Units = new List<ItemId>();
        /// <summary>말풍선 대사. 샀으면 <see cref="Units"/>와 같은 길이, 안 샀으면 구경 대사 하나.</summary>
        public readonly List<string> Lines = new List<string>();

        public bool HasPurchase => Units.Count > 0;
    }

    /// <summary>
    /// 영업 연출 계획(순수 C# — UnityEngine 없음). 오늘 팔린 개수를 손님들에게 최대한 고르게 나누고, 팔린 개수마다 말풍선 대사를 정한다.
    /// 손님 수는 세션이 정한 <c>CustomerCount</c> 그대로다. 같은 입력이면 항상 같은 결과다(대사 난수는 <c>new Random(day)</c>).
    /// 전체 길이는 손님 수 × 0.6초(걸어오기) + 말풍선 수 × 0.7초를 5~10초로 맞춘 것이다.
    /// </summary>
    public static class BusinessPlan
    {
        public const float MinSeconds = 5f;
        public const float MaxSeconds = 10f;
        /// <summary>손님 한 명이 카운터에 서기까지의 몫.</summary>
        public const float SecondsPerCustomer = 0.6f;
        /// <summary>말풍선 하나가 떠 있는 몫.</summary>
        public const float SecondsPerBubble = 0.7f;
        public const double RumourChance = 0.25;

        public static readonly string[] GenericLines =
        {
            "또 오겠네.", "고맙소.", "좋은 물건이군.", "값이 괜찮군.", "다음에도 들르지.", "역시 소문대로군.",
        };

        public const string BrowseLine = "오늘은 구경만 하겠소.";

        /// <summary>5~10초로 줄이거나 늘이기 전의 길이 = 손님 수 × 0.6 + 말풍선 수 × 0.7.</summary>
        public static float RawSeconds(int customers, int bubbles) =>
            customers * SecondsPerCustomer + bubbles * SecondsPerBubble;

        /// <summary>전체 연출 길이 = clamp(손님 수 × 0.6초 + 말풍선 수 × 0.7초, 5초, 10초).</summary>
        public static float TotalSeconds(int customers, int bubbles)
        {
            float seconds = RawSeconds(customers, bubbles);
            if (seconds < MinSeconds) return MinSeconds;
            return seconds > MaxSeconds ? MaxSeconds : seconds;
        }

        /// <summary>계획 전체의 말풍선 수(= 대사 줄 수의 합).</summary>
        public static int BubbleCount(IList<CustomerPlan> plans)
        {
            int bubbles = 0;
            for (int i = 0; i < plans.Count; i++) bubbles += plans[i].Lines.Count;
            return bubbles;
        }

        /// <summary>
        /// <paramref name="soldByProduct"/>는 <see cref="ItemIds.Products"/> 순서의 판매 수량이다.
        /// 손님 i는 ⌊합계/손님수⌋ 또는 +1개를 받는다(앞사람부터 +1). 팔린 개수는 무작위로 섞은 순서대로 나눠 준다(같은 날이면 같은 순서).
        /// 산 개수마다 대사 한 줄: 보통은 일반 대사, <see cref="RumourChance"/>의 확률로 소문이 있으면 소문 대사.
        /// </summary>
        public static List<CustomerPlan> Build(int customerCount, int[] soldByProduct, IList<string> rumours, int day)
        {
            int customers = customerCount < 1 ? 1 : customerCount;
            var plans = new List<CustomerPlan>(customers);

            int total = 0;
            for (int i = 0; i < soldByProduct.Length; i++) total += soldByProduct[i];
            int baseUnits = total / customers;
            int extra = total % customers;

            // 팔린 개수를 제품별로 늘어놓고 섞은 뒤 앞에서부터 잘라 준다 — 팔리는 순서는 무작위다(같은 날이면 같은 순서).
            // 섞는 난수는 대사 난수와 따로 둔다: 순서를 바꿔도 대사 순서가 흔들리지 않게.
            var sequence = new List<ItemId>(total);
            for (int p = 0; p < soldByProduct.Length && p < ItemIds.Products.Length; p++)
                for (int k = 0; k < soldByProduct[p]; k++) sequence.Add(ItemIds.Products[p]);
            var shuffle = new System.Random(day * 7919 + 13);
            for (int i = sequence.Count - 1; i > 0; i--)
            {
                int j = shuffle.Next(i + 1);
                (sequence[i], sequence[j]) = (sequence[j], sequence[i]);
            }

            int next = 0;
            var rng = new System.Random(day);
            for (int c = 0; c < customers; c++)
            {
                var plan = new CustomerPlan();
                int units = baseUnits + (c < extra ? 1 : 0);
                for (; units > 0 && next < sequence.Count; units--) plan.Units.Add(sequence[next++]);

                // 난수는 대사 한 줄마다 항상 두 번 뽑는다 — 소문 유무와 상관없이 대사 순서가 흔들리지 않게.
                if (!plan.HasPurchase)
                {
                    rng.NextDouble();
                    rng.Next(1000);
                    plan.Lines.Add(BrowseLine);
                }
                else
                {
                    for (int u = 0; u < plan.Units.Count; u++)
                    {
                        double chance = rng.NextDouble();
                        int pick = rng.Next(1000);
                        if (rumours != null && rumours.Count > 0 && chance < RumourChance)
                            plan.Lines.Add(rumours[pick % rumours.Count]);
                        else
                            plan.Lines.Add(GenericLines[pick % GenericLines.Length]);
                    }
                }
                plans.Add(plan);
            }
            return plans;
        }
    }
}
