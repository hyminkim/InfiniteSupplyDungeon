namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>도움말 팝업의 제목·본문(기획서 §3.2 원문). 순수 C#이라 에디트 모드 테스트로 확인한다.</summary>
    public static class HelpText
    {
        public static string Title(HelpTopic topic)
        {
            switch (topic)
            {
                case HelpTopic.Rumour: return "소문";
                case HelpTopic.Quote: return "시세";
                case HelpTopic.Info: return "정보";
                case HelpTopic.Dungeon: return "던전";
                case HelpTopic.Trade: return "원재료 매입";
                case HelpTopic.Workshop: return "공방";
                case HelpTopic.Counter: return "매대";
                case HelpTopic.Warehouse: return "창고";
                case HelpTopic.Lab: return "연구소";
                case HelpTopic.Settlement: return "영업 결산";
                case HelpTopic.Night: return "전투";
                default: return "";
            }
        }

        public static string Body(HelpTopic topic)
        {
            switch (topic)
            {
                case HelpTopic.Rumour: return "앞으로 일어날 일의 단서예요. 어떤 물건 값이 오르내릴지 미리 짐작해 보세요. 그날 생긴 소문을 보여 줍니다.";
                case HelpTopic.Quote: return "오늘 사고팔 가격이에요. 1일 전·2일 전과 비교해 쌀 때 사고 비쌀 때 파세요. 상인 길드가 정한 오늘 물건 가격입니다.";
                case HelpTopic.Info: return "소문과 시세를 언제든 다시 확인할 수 있습니다.";
                case HelpTopic.Dungeon: return "보급률과 원정 기록을 보고 오늘 밤 원정이 버틸지 판단하세요.\n매일 밤 줄어든 던전 체력은 다음 날로 이어져요.\n던전을 공략하면 다음 날 원재료가 대량으로 공급돼요.\n기한 안에 공략하지 못하면 던전이 폭주해요.";
                case HelpTopic.Trade: return "카드 둘째 줄의 완제품 가격과 비교해 남는 장사인지 판단하세요. 살 품목의 수량을 슬라이더, 버튼, 숫자 입력으로 정합니다. 소지금과 총 비용을 확인하고 매입을 확정합니다.";
                case HelpTopic.Workshop: return "어떤 재료를 무엇으로 가공할지 정해요. 가공한 물건은 다음 날부터 팔 수 있어요. 원재료를 모험가용 물건으로 가공합니다. 공방에는 수용량 제한이 있습니다.";
                case HelpTopic.Counter: return "평단가와 시세를 비교해 무엇을 얼마나 진열할지 정하세요. 진열한 물건만 팔립니다. 진열하지 않은 물건은 창고로 들어갑니다.";
                case HelpTopic.Warehouse: return "평단가로 가진 물건의 원가를 확인하세요.";
                case HelpTopic.Lab: return "마석으로 시설 확장, 물건 품질 향상, 선물 거래를 연구합니다. 마석은 거래 탭에서 살 수 있어요.";
                case HelpTopic.Settlement: return "오늘 장사가 얼마나 남았는지 확인하세요.\n평가 손익은 판매가와 평단가의 차이예요.\n순이익은 오늘 소지금이 얼마나 변했는지예요.";
                case HelpTopic.Night: return "결과는 다음 날로 이어져요. 대성공하면 다음 날 원재료가 많이 풀리고, 실패하면 습격이 와서 수리비를 내야 해요. 모험가가 산 물건으로 던전을 공략합니다. 원정에서 나아간 만큼 던전 체력이 줄고, 남은 체력은 다음 날로 이어집니다. 던전 체력을 0으로 만들면 대성공, 모험가 체력이 먼저 떨어지면 실패, 그 외는 성공입니다. 7일 기한 안에 공략하지 못하면 던전이 폭주합니다.";
                default: return "";
            }
        }

        public static (string title, string body) For(HelpTopic topic) => (Title(topic), Body(topic));

        /// <summary>정보 탭 [?]: 정보 문구 + 지금 하위 탭 문구(시세 → 시세, 게시판 → 소문, 던전 → 던전, 계약 → 정보 문구만).</summary>
        public static (string title, string body) ForInfo(InfoSubTab sub)
        {
            string body = Body(HelpTopic.Info);
            switch (sub)
            {
                case InfoSubTab.Quote: body += "\n\n" + Body(HelpTopic.Quote); break;
                case InfoSubTab.Board: body += "\n\n" + Body(HelpTopic.Rumour); break;
                case InfoSubTab.Dungeon: body += "\n\n" + Body(HelpTopic.Dungeon); break;
            }
            return (Title(HelpTopic.Info), body);
        }
    }
}
