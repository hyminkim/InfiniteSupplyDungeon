namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 플레이어가 지금 보고 있는 화면 단계. Domain의 <c>DayStage</c>(Trading/Settlement 둘뿐)보다 잘게 나눈 것은
    /// 화면이 단계마다 다르기 때문이다(기획서 §6). 1일차는 밤이 아직 없으므로 <see cref="Quote"/>에서 시작한다.
    ///
    /// <code>
    /// Morning → Quote → ShopOps → Business → Settlement → Night → Morning(다음 날)
    /// </code>
    /// </summary>
    public enum GamePhase
    {
        /// <summary>아침 결과 팝업 + 소문 게시판(§6.1). 2일차부터.</summary>
        Morning,
        /// <summary>오늘의 시세표(§6.2).</summary>
        Quote,
        /// <summary>매입·진열·업그레이드(§6.3). 하루 중 플레이어가 결정을 내리는 유일한 단계.</summary>
        ShopOps,
        /// <summary>영업 개시 연출(§6.4.1). 결과는 이미 정해져 있고 화면은 연출만 한다.</summary>
        Business,
        /// <summary>일일 결산(§6.4.2). 창고 과적은 여기서 풀어야 한다.</summary>
        Settlement,
        /// <summary>던전 전투 연출(§6.5). 습격 결과는 아직 알려 주지 않는다.</summary>
        Night,
    }
}
