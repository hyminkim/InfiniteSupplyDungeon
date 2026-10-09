namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 플레이어가 지금 보고 있는 화면 단계. Domain의 <c>DayStage</c>(Trading/Settlement 둘뿐)보다 잘게 나눈 것은
    /// 화면이 단계마다 다르기 때문이다(기획서 §6). 아침 보고와 시세표는 별도 단계가 아니라 <see cref="ShopOps"/> 안에서
    /// 읽는다(UI는 탭으로 보여 준다). 1일차는 밤이 아직 없으므로 아침 보고 없이 ShopOps에서 시작한다.
    ///
    /// <code>
    /// ShopOps → Business → Settlement → Night → ShopOps(다음 날)
    /// </code>
    /// </summary>
    public enum GamePhase
    {
        /// <summary>아침 보고·소문·시세표를 읽고 매입·제작·진열·업그레이드를 정하는 단계(§6.1~6.3). 하루 중 플레이어가 결정을 내리는 핵심 단계.</summary>
        ShopOps,
        /// <summary>영업 개시 연출(§6.4.1). 결과는 이미 정해져 있고 화면은 연출만 한다.</summary>
        Business,
        /// <summary>일일 결산(§6.4.2). 창고 과적은 여기서 풀어야 한다. 진열 조정·폐기는 가능하고 확장은 불가.</summary>
        Settlement,
        /// <summary>던전 전투 연출(§6.5). 습격 결과는 아직 알려 주지 않는다.</summary>
        Night,
    }
}
