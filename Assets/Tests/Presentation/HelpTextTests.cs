using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 기획서 §3.2 원문과 도움말 문구가 한 글자도 다르지 않은지 본다.
    public class HelpTextTests
    {
        const string Rumour = "그날 생긴 소문을 보여 줍니다.";
        const string Quote = "상인 길드가 정한 오늘 물건 가격입니다.";
        const string Dungeon = "매일 밤 줄어든 던전 체력은 다음 날로 이어져요.\n던전을 공략하면 다음 날 원재료가 대량으로 공급돼요.\n기한 안에 공략하지 못하면 던전이 폭주해요.";
        const string Info = "소문과 시세를 언제든 다시 확인할 수 있습니다.";

        [TestCase(HelpTopic.Rumour, "소문", Rumour)]
        [TestCase(HelpTopic.Quote, "시세", Quote)]
        [TestCase(HelpTopic.Info, "정보", Info)]
        [TestCase(HelpTopic.Dungeon, "던전", Dungeon)]
        [TestCase(HelpTopic.Trade, "원재료 매입", "살 품목의 수량을 슬라이더, 버튼, 숫자 입력으로 정합니다. 소지금과 총 비용을 확인하고 매입을 확정합니다.")]
        [TestCase(HelpTopic.Workshop, "공방", "원재료를 모험가용 물건으로 가공합니다. 가공한 물건은 다음 날 팔 수 있습니다. 공방에는 수용량 제한이 있습니다.")]
        [TestCase(HelpTopic.Counter, "매대", "진열한 물건만 팔립니다. 진열하지 않은 물건은 창고로 들어갑니다.")]
        [TestCase(HelpTopic.Warehouse, "창고", "가진 물건을 확인합니다.")]
        [TestCase(HelpTopic.Lab, "연구소", "마석으로 시설 확장, 물건 품질 향상, 선물 거래를 연구합니다.")]
        [TestCase(HelpTopic.Settlement, "영업 결산", "평가 손익은 판매가와 평단가의 차이예요.\n순이익은 오늘 소지금이 얼마나 변했는지예요.")]
        [TestCase(HelpTopic.Night, "전투", "모험가가 산 물건으로 던전을 공략합니다. 원정에서 나아간 만큼 던전 체력이 줄고, 남은 체력은 다음 날로 이어집니다. 던전 체력을 0으로 만들면 대성공, 모험가 체력이 먼저 떨어지면 실패, 그 외는 성공입니다. 7일 기한 안에 공략하지 못하면 던전이 폭주합니다.")]
        public void TitleAndBody_MatchSpec(HelpTopic topic, string title, string body)
        {
            Assert.AreEqual(title, HelpText.Title(topic));
            Assert.AreEqual(body, HelpText.Body(topic));
            Assert.AreEqual((title, body), HelpText.For(topic));
        }

        [Test]
        public void ForInfo_QuoteSubTab_AppendsQuote()
        {
            var (title, body) = HelpText.ForInfo(InfoSubTab.Quote);
            Assert.AreEqual("정보", title);
            Assert.AreEqual(Info + "\n\n" + Quote, body);
        }

        [Test]
        public void ForInfo_BoardSubTab_AppendsRumour()
        {
            var (title, body) = HelpText.ForInfo(InfoSubTab.Board);
            Assert.AreEqual("정보", title);
            Assert.AreEqual(Info + "\n\n" + Rumour, body);
        }

        [Test]
        public void ForInfo_DungeonSubTab_AppendsDungeon()
        {
            var (title, body) = HelpText.ForInfo(InfoSubTab.Dungeon);
            Assert.AreEqual("정보", title);
            Assert.AreEqual(Info + "\n\n" + Dungeon, body);
        }

        [Test]
        public void ForInfo_ContractSubTab_IsInfoOnly()
        {
            var (title, body) = HelpText.ForInfo(InfoSubTab.Contract);
            Assert.AreEqual("정보", title);
            Assert.AreEqual(Info, body);
        }
    }
}
