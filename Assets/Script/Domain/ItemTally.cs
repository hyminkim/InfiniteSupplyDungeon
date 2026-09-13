using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 품목별 개수 묶음. 습격 손실 · 판매 수량 · 판매 금액처럼 "품목마다 숫자 하나"가 필요한
    /// 모든 결과 리포팅에 공용으로 쓴다(<see cref="DayResult"/>, <see cref="RaidLoss"/>).
    ///
    /// ⚠️ 배열을 품은 struct는 복사해도 내용이 공유되어 값 타입 의미가 거짓말이 된다
    /// (`PlayerOrder`를 class로 만든 이유와 같은 문제다). 여기서는 <see cref="Builder.Build"/> 이후
    /// 내용이 **절대 바뀌지 않으므로** 공유가 무해하다. 이 불변성이 깨지면 이 타입도 class가 되어야 한다.
    /// </summary>
    public readonly struct ItemTally
    {
        readonly int[] counts; // Build 이후 불변. ItemId를 인덱스로 쓴다

        /// <summary>Build 시점에 계산해 둔 합. 조회마다 다시 더하지 않는다.</summary>
        public int Total { get; }

        public bool IsEmpty => Total == 0;

        ItemTally(int[] counts, int total)
        {
            this.counts = counts;
            Total = total;
        }

        // ★ default(ItemTally)는 counts가 null이다(구조체 기본값). 예외를 던지지 않고 0을 돌려준다 —
        // DayResult 필드처럼 "아직 채워지지 않은 ItemTally"가 자연스럽게 나타날 수 있는 자리이므로,
        // 매번 IsEmpty로 방어하게 만들기보다 인덱서 자체를 안전하게 만든다.
        public int this[ItemId id] => counts == null ? 0 : counts[(int)id];

        public static ItemTally Empty { get; } = new ItemTally(null, 0);

        /// <summary>
        /// 매일 재사용하는 누산기. 배속 밸런싱 루프(하루를 몇천 번 반복)에서 매번 새 배열을
        /// 만들지 않으려고 <see cref="Clear"/>로 재활용한다 — <c>QuoteBuilder</c>(테스트)와 같은 패턴.
        /// </summary>
        public sealed class Builder
        {
            readonly int[] counts = new int[ItemIds.Count];

            public void Clear()
            {
                Array.Clear(counts, 0, counts.Length);
            }

            public void Add(ItemId id, int amount)
            {
                counts[(int)id] += amount;
            }

            /// <summary>
            /// 지금까지 누적된 값을 복사해 불변 <see cref="ItemTally"/>로 굳힌다.
            /// 이 Builder를 계속 재사용해도 이미 나눠 준 ItemTally는 영향받지 않는다(배열을 새로 복사하므로).
            /// </summary>
            public ItemTally Build()
            {
                var snapshot = new int[ItemIds.Count];
                int total = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    snapshot[i] = counts[i];
                    total += counts[i];
                }
                return new ItemTally(snapshot, total);
            }
        }
    }
}
