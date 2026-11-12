using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 저장된 명령을 갓 만든 세션에 순서대로 다시 적용해 그 판을 복원한다. 뷰·기록기를 붙이기 전에 돌릴 것.
    /// 시뮬레이터 <c>ReplayBot.Apply</c>와 같은 대응이다(Buy/Craft/Display는 줄마다 Set* 뒤 Confirm*).
    /// 처음 거절된 명령에서 멈추고 그 결과를 돌려준다. 예외는 던지지 않는다.
    /// </summary>
    public static class SaveReplayer
    {
        public static CommandResult Replay(GameSession session, SaveGame save)
        {
            if (session == null || save == null) return CommandResult.Fail(DomainError.WrongStage);
            if (session.Phase != GamePhase.ShopOps || session.Day != 1) return CommandResult.Fail(DomainError.WrongStage);

            foreach (var action in save.Actions)
            {
                var r = Apply(session, action);
                if (!r.Ok) return r;
            }

            // 마지막 확정이 정산→밤이므로 밤을 넘겨 다음 날 아침에 도착한다.
            if (session.Phase == GamePhase.Night) return session.Continue();
            return CommandResult.Success;
        }

        static CommandResult Apply(GameSession s, PlayAction a)
        {
            if (a == null) return CommandResult.Fail(DomainError.InvalidQuantity);
            switch (a.Kind)
            {
                case PlayActionKind.Buy:
                    foreach (var it in a.Items) { var r = s.SetBuy(it.Item, it.Quantity); if (!r.Ok) return r; }
                    return s.ConfirmBuy();
                case PlayActionKind.Craft:
                    foreach (var it in a.Items) { var r = s.SetCraft(it.Item, it.Quantity); if (!r.Ok) return r; }
                    return s.ConfirmCraft();
                case PlayActionKind.Display:
                    foreach (var it in a.Items) { var r = s.SetDisplay(it.Item, it.Quantity); if (!r.Ok) return r; }
                    return s.ConfirmDisplay();
                case PlayActionKind.CounterNow:
                    foreach (var it in a.Items) return s.SetCounterNow(it.Item, it.Quantity); // 호출 하나가 곧 확정이다.
                    return CommandResult.Success;
                case PlayActionKind.Discard:
                    foreach (var it in a.Items) return s.Discard(it.Item, it.Quantity);
                    return CommandResult.Success;
                case PlayActionKind.Repair:
                    return s.RepairWarehouse();
                case PlayActionKind.Research:
                    if (a.Research.HasValue && System.Array.IndexOf(ResearchIds.All, a.Research.Value) >= 0)
                        return s.Research(a.Research.Value);
                    return CommandResult.Fail(DomainError.InvalidQuantity);
                case PlayActionKind.FuturesOpen:
                    foreach (var it in a.Items)
                    {
                        // 초안은 배율 → 만기 → 수량 순으로 정한다(배율·만기가 바뀌면 수량 상한이 바뀐다).
                        var r = s.SetFuturesLeverage(it.Item, a.Leverage10); if (!r.Ok) return r;
                        r = s.SetFuturesTerm(it.Item, a.Term); if (!r.Ok) return r;
                        r = s.SetFuturesQuantity(it.Item, it.Quantity); if (!r.Ok) return r;
                        return s.ConfirmFutures(it.Item);
                    }
                    return CommandResult.Fail(DomainError.InvalidQuantity);
                case PlayActionKind.FuturesChoice:
                    if (a.Choice.HasValue && System.Enum.IsDefined(typeof(FuturesShortfallChoice), a.Choice.Value))
                        return s.ChooseFuturesShortfall(a.ContractId, a.Choice.Value);
                    return CommandResult.Fail(DomainError.InvalidQuantity);
                case PlayActionKind.OpenBusiness:
                    return s.OpenBusiness();
                case PlayActionKind.Continue:
                    return s.Continue();
                default:
                    return CommandResult.Fail(DomainError.InvalidQuantity);
            }
        }
    }
}
