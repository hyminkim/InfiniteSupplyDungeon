using NUnit.Framework;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 소문 자리표시자 치환: 작은 순수 함수.
    [TestFixture]
    public class RumourTextFormatterTests
    {
        [Test]
        public void Replaces_both_placeholders()
        {
            Assert.AreEqual("한빛 마을의 모닥불 상점", RumourTextFormatter.Format("{마을 이름}의 {가게 이름}", "한빛 마을", "모닥불 상점"));
        }

        [Test]
        public void Replaces_every_occurrence_of_each_placeholder()
        {
            Assert.AreEqual("A와 B와 A와 B", RumourTextFormatter.Format("{마을 이름}와 {가게 이름}와 {마을 이름}와 {가게 이름}", "A", "B"));
        }

        [Test]
        public void Unknown_braces_are_left_untouched()
        {
            Assert.AreEqual("{모름} A {} { B", RumourTextFormatter.Format("{모름} {마을 이름} {} { {가게 이름}", "A", "B"));
        }

        [Test]
        public void Text_without_placeholders_is_returned_as_is()
        {
            Assert.AreEqual("조용하다.", RumourTextFormatter.Format("조용하다.", "A", "B"));
        }

        [Test]
        public void Null_and_empty_templates_become_empty_text()
        {
            Assert.AreEqual("", RumourTextFormatter.Format(null, "A", "B"));
            Assert.AreEqual("", RumourTextFormatter.Format("", "A", "B"));
        }

        [Test]
        public void A_replacement_that_looks_like_a_placeholder_is_not_replaced_again()
        {
            Assert.AreEqual("{가게 이름} / B", RumourTextFormatter.Format("{마을 이름} / {가게 이름}", "{가게 이름}", "B"));
        }
    }
}
