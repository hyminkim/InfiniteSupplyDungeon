namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 사건 효과 배율 E를 읽는 창구(명세 v1.1 §5.12). 계산 모델은 효과가 어디서 오는지 모르고 이 인터페이스로만 읽는다 —
    /// 사건 레이어(단계 3)가 ActiveEvents를 곱 적용(E = max(0, Π(1+v)))해서 구현체를 꽂는다. 효과가 없으면 전부 1.0이다.
    ///
    /// 이번 빌드의 기간형 5종(채굴량, 길드 생산량, 장비 파손율, 원정 피로도, 완제품 유입량)만 여기에 있다.
    /// 위험도 회복량 E_regen / 마석 환전가 E_peg / 인구 성장률 E_growth / 구매 우선순위 E_weight는 다음 빌드 몫이라
    /// 해당 모델이 매개변수(기본 1.0)로 받는다(§5.12 '이번 빌드 구현 범위').
    ///
    /// Domain 계층 — 상태 클래스에 의존하지 않는 순수 인터페이스.
    /// </summary>
    public interface IEffectModifiers
    {
        /// <summary>E^mine_i — 원재료 i의 채굴량 배율. ① 채굴 입고(§5.1)가 Qty_total에 곱한다.</summary>
        double Mining(ItemId raw);

        /// <summary>E^output_j — 원재료 i로 만드는 완제품의 길드 생산량(목표 재고) 배율. ⑧ 길드 가공이 목표 재고에 곱한다.</summary>
        double GuildOutput(ItemId raw);

        /// <summary>E^break_j — 장비(철검/가죽 갑옷)의 파손율 배율. ⑪ 장비 파손(§5.9)이 곱하고 상한 1.0이다.</summary>
        double Break(ItemId equipment);

        /// <summary>E^fatigue — 원정 피로도 배율. ⑩ 원정 진격(§5.8)이 환경 기초 피로도 C에 곱한다.</summary>
        double Fatigue();

        /// <summary>E^inflow_j — 완제품 유입량 배율. ⑧ 길드 가공(§5.7)이 산출량에 곱하고 내림한다.</summary>
        double Inflow(ItemId product);
    }

    /// <summary>적용 중인 효과가 없는 상태: 모든 배율이 1.0이다(§5.12 "효과가 없으면 1.0").</summary>
    public sealed class NoEffects : IEffectModifiers
    {
        public static readonly NoEffects Instance = new NoEffects();

        NoEffects() { }

        public double Mining(ItemId raw) => 1.0;
        public double GuildOutput(ItemId raw) => 1.0;
        public double Break(ItemId equipment) => 1.0;
        public double Fatigue() => 1.0;
        public double Inflow(ItemId product) => 1.0;
    }
}
