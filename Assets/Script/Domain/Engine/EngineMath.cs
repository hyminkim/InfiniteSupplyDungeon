using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 엔진 계산 모델들이 공유하는 수치 보조. 명세 §6(예외·안전 가드)의 클램프와 반올림 규칙을 한곳에 모았다.
    /// Domain 계층 — 상태에 의존하지 않는다.
    /// </summary>
    internal static class EngineMath
    {
        /// <summary>
        /// 판단(명세 공백): 부동소수 오차 가드. 명세의 ⌊·⌋는 수학적 내림인데, 0.3 × 5000 같은 계산이 14.999999999999998로 나와
        /// 15가 14로 깎이는 일을 막으려고 1e-9를 더해 내림한다. 정수 경계에서만 영향이 있고 그 크기가 1e-9라 의미상 같다.
        /// </summary>
        public static double FloorEps(double x) => Math.Floor(x + 1e-9);

        /// <summary>FloorEps 후 0 미만을 0으로(§6 "모든 수량 연산 후 최소값 0"), int 범위로 자른다.</summary>
        public static int FloorQty(double x)
        {
            double f = FloorEps(x);
            if (f < 0 || double.IsNaN(f)) return 0;
            if (f > int.MaxValue) return int.MaxValue;
            return (int)f;
        }

        /// <summary>
        /// 시세의 정수 반올림. 판단(명세 공백): 명세 §5.2·§5.4는 "정수 반올림 규칙은 v1.0에 별도 규정이 없다"고 했으므로
        /// 0.5 올림(구현계획 §3 기본값)으로 한다. 그 뒤 §6대로 max(1, ·).
        /// </summary>
        public static int RoundPrice(double x)
        {
            double r = Math.Floor(x + 0.5);
            if (double.IsNaN(r) || r < 1) return 1;
            if (r > 1_000_000_000) return 1_000_000_000;
            return (int)r;
        }

        /// <summary>모험가 수 N의 사용 형태 max(1, ⌊N⌋) (§4.3.3, §6).</summary>
        public static int PopulationFloor(double n) => Math.Max(1, (int)Math.Floor(n + 1e-9));

        public static double Clamp01(double x) => x < 0 ? 0 : (x > 1 ? 1 : x);

        public static double NonNegative(double x) => x < 0 || double.IsNaN(x) ? 0 : x;
    }
}
