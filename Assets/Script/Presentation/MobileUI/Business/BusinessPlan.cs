using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>손님 한 명이 산 것과 하는 말. 아무것도 안 샀으면 <see cref="Bought"/>가 비어 있다.</summary>
    public sealed class CustomerPlan
    {
        public readonly List<KeyValuePair<ItemId, int>> Bought = new List<KeyValuePair<ItemId, int>>();
        public string Line;

        public bool HasPurchase => Bought.Count > 0;

        public int UnitsOf(ItemId product)
        {
            foreach (var pair in Bought)
                if (pair.Key == product) return pair.Value;
            return 0;
        }
    }

    /// <summary>
    /// 영업 연출 계획(순수 C# — UnityEngine 없음). 오늘 팔린 개수를 손님들에게 최대한 고르게 나누고 대사를 정한다.
    /// 같은 입력이면 항상 같은 결과다(대사 난수는 <c>new Random(day)</c>).
    /// </summary>
    public static class BusinessPlan
    {
        public const float MinSeconds = 5f;
        public const float MaxSeconds = 10f;
        public const float SecondsPerCustomer = 2f;
        public const double RumourChance = 0.25;

        public static readonly string[] GenericLines =
        {
            "또 오겠네.", "고맙소.", "좋은 물건이군.", "값이 괜찮군.", "다음에도 들르지.", "역시 소문대로군.",
        };

        public const string BrowseLine = "오늘은 구경만 하겠소.";

        /// <summary>전체 연출 길이 = clamp(손님 수 × 2초, 5초, 10초).</summary>
        public static float TotalSeconds(int customers)
        {
            float seconds = customers * SecondsPerCustomer;
            if (seconds < MinSeconds) return MinSeconds;
            return seconds > MaxSeconds ? MaxSeconds : seconds;
        }

        /// <summary>
        /// <paramref name="soldByProduct"/>는 <see cref="ItemIds.Products"/> 순서의 판매 수량이다.
        /// 손님 i는 ⌊합계/손님수⌋ 또는 +1개를 받는다(앞사람부터 +1). 개수는 제품 순서대로 한 줄로 이어 붙여 나눠 준다.
        /// </summary>
        public static List<CustomerPlan> Build(int customerCount, int[] soldByProduct, IList<string> rumours, int day)
        {
            int customers = customerCount < 1 ? 1 : customerCount;
            var plans = new List<CustomerPlan>(customers);

            int total = 0;
            for (int i = 0; i < soldByProduct.Length; i++) total += soldByProduct[i];
            int baseUnits = total / customers;
            int extra = total % customers;

            // 제품 순서대로 한 줄로 이어 붙인 판매 단위들을 앞에서부터 잘라 준다.
            int productIndex = 0;
            int leftInProduct = soldByProduct.Length > 0 ? soldByProduct[0] : 0;

            var rng = new System.Random(day);
            for (int c = 0; c < customers; c++)
            {
                var plan = new CustomerPlan();
                int units = baseUnits + (c < extra ? 1 : 0);
                while (units > 0)
                {
                    while (leftInProduct == 0 && productIndex < soldByProduct.Length - 1)
                    {
                        productIndex++;
                        leftInProduct = soldByProduct[productIndex];
                    }
                    if (leftInProduct == 0) break;

                    int take = units < leftInProduct ? units : leftInProduct;
                    plan.Bought.Add(new KeyValuePair<ItemId, int>(ItemIds.Products[productIndex], take));
                    leftInProduct -= take;
                    units -= take;
                }

                // 난수는 손님마다 항상 두 번 뽑는다 — 사는 것·소문 유무와 상관없이 대사 순서가 흔들리지 않게.
                double chance = rng.NextDouble();
                int pick = rng.Next(1000);
                if (!plan.HasPurchase)
                    plan.Line = BrowseLine;
                else if (rumours != null && rumours.Count > 0 && chance < RumourChance)
                    plan.Line = rumours[pick % rumours.Count];
                else
                    plan.Line = GenericLines[pick % GenericLines.Length];
                plans.Add(plan);
            }
            return plans;
        }
    }
}
