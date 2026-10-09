using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 버려질 개발용 IMGUI 뷰. 세션의 모든 단계와 명령을 텍스트·버튼만으로 노출해 UI 없이도 게임을 끝까지 돌려 볼 수 있게 한다
    /// (모바일 UI가 정해지면 이 뷰는 통째로 갈아 끼운다 — <see cref="ISessionView"/>만 지키면 된다).
    ///
    /// 규칙:
    /// · <see cref="Refresh"/>가 모든 스냅샷을 캐시 필드로 읽고, <c>OnGUI</c>는 캐시만 그린다(OnGUI 안에서 스냅샷을 읽지 않는다).
    /// · 버튼 클릭은 바로 명령을 부르지 않고 큐에 넣어 <c>Update</c>에서 실행한다 — IMGUI는 Layout/Repaint 사이에 컨트롤 수가
    ///   바뀌면 예외를 던지는데, 명령이 상태를 바꾸는 순간이 항상 OnGUI 밖이 되도록 하려는 것이다.
    /// · 표시 이름·소문 문구는 Data(ItemTable · EventTable)에서 읽는다. 둘 다 선택 사항이며 없으면 enum 이름 / "#id"로 대신한다.
    ///
    /// Presentation 계층 — Session과 Data(표시 텍스트 전용)를 참조한다. Domain은 스냅샷이 싣고 오는 값 enum(ItemId 등)만 쓰고
    /// Domain 서비스는 만들거나 부르지 않는다. App을 참조하지 않는다.
    /// </summary>
    public sealed class DebugSessionView : MonoBehaviour, ISessionView
    {
        [SerializeField] ItemTable items;
        [SerializeField] EventTable events;

        [Tooltip("이 높이(px)를 기준으로 GUI를 비례 확대한다. 화면이 작은 기기에서도 읽히게 한다.")]
        [SerializeField] float referenceHeight = 900f;

        GameSession session;

        // ── Refresh가 채우는 캐시 ───────────────────────────────
        GamePhase phase;
        int day;
        CommandResult canContinue;
        CommandResult canOpenBusiness;
        MorningReport morning;
        QuoteBoard quote;
        ShopSnapshot shop;
        BuyPreview buyDraft;
        CraftPreview craftDraft;
        DisplayPreview displayDraft;
        BusinessReport business;
        SettlementReport settlement;
        NightReport night;
        UpgradeBoard upgrades;
        string debugText;

        // ── 뷰 자신의 상태 ──────────────────────────────────────
        bool showDebug;
        string lastError;
        Vector2 leftScroll;
        Vector2 rightScroll;
        readonly Queue<Action> pending = new Queue<Action>();

        GUIStyle labelStyle, headingStyle, buttonStyle, smallButtonStyle, toggleStyle;

        // ── ISessionView ────────────────────────────────────────

        public void Bind(GameSession s)
        {
            Unbind();
            session = s;
            if (session == null) return;
            session.Changed += Refresh;
            Refresh();
        }

        public void Unbind()
        {
            if (session != null) session.Changed -= Refresh;
            session = null;
            pending.Clear();
        }

        void OnDestroy() => Unbind();

        // 스냅샷을 전부 캐시로 읽는다. Debug는 토글이 켜져 있을 때만 읽는다(출시 UI 규칙의 예외는 이 개발 뷰뿐이다).
        void Refresh()
        {
            if (session == null) return;

            phase = session.Phase;
            day = session.Day;
            canContinue = session.CanContinue();
            canOpenBusiness = session.CanOpenBusiness();
            morning = session.Morning;
            quote = session.Quote;
            shop = session.Shop;
            buyDraft = session.BuyDraft;
            craftDraft = session.CraftDraft;
            displayDraft = session.DisplayDraft;
            business = session.Business;
            settlement = session.Settlement;
            night = session.Night;
            upgrades = session.Upgrades;
            debugText = showDebug ? DumpDebug(session.Debug) : null;
        }

        static string DumpDebug(DebugSnapshot debug)
        {
            var sb = new StringBuilder();
            foreach (var property in typeof(DebugSnapshot).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                sb.Append(property.Name).Append(": ").Append(Convert.ToString(property.GetValue(debug), CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }

        // 클릭은 큐에 쌓고 Update에서 실행한다(클래스 주석 참조).
        void Update()
        {
            while (pending.Count > 0) pending.Dequeue()();
        }

        // ── 표시 텍스트 ─────────────────────────────────────────

        string NameOf(ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        string PhraseOf(int phraseId) => events != null ? events.PhraseTextOf(phraseId) : $"#{phraseId}";

        static string SourceLabel(RumourSource source) => source == RumourSource.GuildInformant ? "길드 정보원" : "모험가 주점";

        static string Money(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        static string Signed(long value) => (value > 0 ? "+" : "") + Money(value);

        static string GradeLabel(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return "대성공";
                case OutcomeGrade.Success: return "성공";
                default: return "실패";
            }
        }

        static string ZoneLabel(ExpansionZone zone)
        {
            switch (zone)
            {
                case ExpansionZone.Warehouse: return "창고";
                case ExpansionZone.Counter: return "매대";
                default: return "작업장";
            }
        }

        // ── OnGUI ───────────────────────────────────────────────

        void OnGUI()
        {
            EnsureStyles();

            float scale = Mathf.Max(0.1f, Screen.height / Mathf.Max(1f, referenceHeight));
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            float width = Screen.width / scale;
            float height = Screen.height / scale;

            GUILayout.BeginArea(new Rect(8, 8, width - 16, height - 16));
            if (session == null)
            {
                GUILayout.Label("세션 없음", headingStyle);
            }
            else
            {
                DrawTopBar();

                GUILayout.BeginHorizontal();

                GUILayout.BeginVertical(GUILayout.Width((width - 16) * 0.6f));
                leftScroll = GUILayout.BeginScrollView(leftScroll, GUILayout.Height(height - 90));
                DrawPhasePanel();
                GUILayout.EndScrollView();
                GUILayout.EndVertical();

                GUILayout.BeginVertical();
                rightScroll = GUILayout.BeginScrollView(rightScroll, GUILayout.Height(height - 90));
                DrawShopStatus();
                if (showDebug) DrawDebug();
                GUILayout.EndScrollView();
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();

            GUI.matrix = previousMatrix;
        }

        void EnsureStyles()
        {
            if (labelStyle != null) return;

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true };
            headingStyle = new GUIStyle(labelStyle) { fontSize = 17, fontStyle = FontStyle.Bold };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fixedHeight = 30 };
            smallButtonStyle = new GUIStyle(buttonStyle) { fontSize = 13, padding = new RectOffset(4, 4, 2, 2) };
            toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 14 };
        }

        // ── 버튼 도우미 ─────────────────────────────────────────

        // 명령 버튼. 클릭하면 Update에서 명령을 부르고 결과를 상단 오류 표시에 반영한다(성공하면 오류가 지워진다).
        void Cmd(string text, Func<CommandResult> command, bool enabled = true, float width = 0f, bool small = false)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            var options = width > 0f ? new[] { GUILayout.Width(width) } : Array.Empty<GUILayoutOption>();
            bool clicked = GUILayout.Button(text, small ? smallButtonStyle : buttonStyle, options);
            GUI.enabled = previous;

            if (clicked) pending.Enqueue(() => Apply(command()));
        }

        void Apply(CommandResult result) => lastError = result.Ok ? null : result.Error.ToString();

        void Heading(string text) => GUILayout.Label(text, headingStyle);

        void Line(string text) => GUILayout.Label(text, labelStyle);

        void ErrorLine(string text)
        {
            var previous = GUI.color;
            GUI.color = new Color(1f, 0.35f, 0.35f);
            GUILayout.Label(text, labelStyle);
            GUI.color = previous;
        }

        // 다음 단계로. Settlement에서는 창고 과적이 남으면 거절되므로 사유를 보여 준다.
        void ContinueButton(string text = "계속")
        {
            Cmd(text, () => session.Continue(), canContinue.Ok);
            if (!canContinue.Ok) ErrorLine($"진행 불가: {canContinue.Error}");
        }

        // ── 상단 바 ─────────────────────────────────────────────

        void DrawTopBar()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Day {day} · {phase} · Gold {Money(shop?.Gold ?? 0)}</b>", headingStyle);

            bool debugOn = GUILayout.Toggle(showDebug, "Debug", toggleStyle, GUILayout.Width(80));
            if (debugOn != showDebug)
                pending.Enqueue(() =>
                {
                    showDebug = debugOn;
                    Refresh();
                });
            GUILayout.EndHorizontal();

            // 컨트롤 수가 늘 같도록 오류가 없어도 빈 줄을 그린다.
            ErrorLine(lastError == null ? " " : $"명령 거절: {lastError}");
        }

        // ── 단계 패널 ───────────────────────────────────────────

        void DrawPhasePanel()
        {
            switch (phase)
            {
                case GamePhase.ShopOps: DrawShopOps(); break;
                case GamePhase.Business: DrawBusiness(); break;
                case GamePhase.Settlement: DrawSettlement(); break;
                case GamePhase.Night: DrawNight(); break;
            }
        }

        // 아침 보고. 별도 단계가 아니라 ShopOps 맨 위에서 읽는다.
        void DrawMorning()
        {
            Heading("아침 보고");
            if (morning == null)
            {
                Line("(아침 보고 없음)");
                return;
            }

            Line($"전날 밤 결과: <b>{GradeLabel(morning.Grade)}</b> · 어제 매출 {Money(morning.YesterdayRevenue)}G");

            var raid = morning.Raid;
            if (raid != null && raid.Occurred)
            {
                ErrorLine($"습격 발생 — 총 {raid.TotalLost}개 약탈{(raid.WarehouseNewlyDamaged ? ", 창고 파손" : "")}");
                foreach (var loss in raid.Losses)
                    if (loss.Quantity > 0) Line($"  {NameOf(loss.Item)} -{loss.Quantity}");
            }
            else
            {
                Line("습격 없음");
            }

            GUILayout.Space(6);
            Heading("소문 게시판");
            if (morning.Rumours.Count == 0) Line("(새 소문 없음)");
            foreach (var rumour in morning.Rumours) DrawRumour(rumour);

            if (morning.PreviousRumours.Count > 0)
            {
                GUILayout.Space(4);
                Line("지난 소문");
                foreach (var rumour in morning.PreviousRumours) DrawRumour(rumour);
            }
        }

        void DrawRumour(RumourView rumour) =>
            Line($"[{SourceLabel(rumour.Source)}]{(rumour.IsNew ? " (NEW)" : "")} {PhraseOf(rumour.PhraseId)}");

        void DrawQuote()
        {
            Heading($"오늘의 시세 (Day {quote.Day})");
            foreach (var row in quote.Rows)
            {
                string delta = row.Delta > 0 ? $"▲{row.Delta}" : row.Delta < 0 ? $"▼{-row.Delta}" : "-";
                string available = row.IsMaterial ? $" · 매입 가능 {row.AvailableToBuy}" : "";
                Line($"{(row.IsMaterial ? "재료" : "완제품")} {NameOf(row.Item)}: {Money(row.Price)} ({delta}){available}");
            }
        }

        void DrawShopOps()
        {
            DrawMorning();
            GUILayout.Space(8);
            DrawQuote();
            GUILayout.Space(8);
            DrawBuyDraft();
            GUILayout.Space(8);
            DrawCraftDraft();
            GUILayout.Space(8);
            DrawDisplayDraft();
            GUILayout.Space(8);
            DrawOverflow();
            DrawUpgrades(true);
            GUILayout.Space(8);

            Cmd("영업 개시", () => session.OpenBusiness(), canOpenBusiness.Ok);
            if (!canOpenBusiness.Ok) ErrorLine($"영업 개시 불가: {canOpenBusiness.Error}");
        }

        void DrawBuyDraft()
        {
            Heading("매입");
            if (buyDraft == null) return;

            foreach (var line in buyDraft.Lines)
            {
                var material = line.Material;
                Line($"{NameOf(material)} — 단가 {Money(line.Price)} · 수량 {line.Quantity}/{line.MaxQuantity} (배정 {line.AvailableToBuy}) · 비용 {Money(line.Cost)}");
                GUILayout.BeginHorizontal();
                int quantity = line.Quantity;
                Cmd("0", () => session.SetBuy(material, 0), small: true);
                Cmd("-10", () => session.SetBuy(material, Math.Max(0, quantity - 10)), small: true);
                Cmd("-1", () => session.SetBuy(material, Math.Max(0, quantity - 1)), small: true);
                Cmd("+1", () => session.SetBuy(material, quantity + 1), small: true);
                Cmd("+10", () => session.SetBuy(material, quantity + 10), small: true);
                Cmd("Max", () => session.SetBuyMax(material), small: true);
                GUILayout.EndHorizontal();
            }

            Line($"합계 {buyDraft.TotalUnits}개 · {Money(buyDraft.TotalCost)}G → 남는 골드 {Money(buyDraft.GoldAfter)} " +
                 $"(창고 {buyDraft.WarehouseUsedAfter}/{buyDraft.WarehouseCapacity})");

            GUILayout.BeginHorizontal();
            Cmd("초기화", () => session.ClearBuy());
            Cmd("매입 확정", () => session.ConfirmBuy(), buyDraft.CanConfirm.Ok);
            GUILayout.EndHorizontal();
            if (!buyDraft.CanConfirm.Ok && buyDraft.TotalUnits > 0) ErrorLine($"확정 불가: {buyDraft.CanConfirm.Error}");
        }

        void DrawCraftDraft()
        {
            Heading("제작 (작업장 투입)");
            if (craftDraft == null) return;

            foreach (var line in craftDraft.Lines)
            {
                var material = line.Material;
                Line($"{NameOf(material)} → {NameOf(line.Product)} (재료 {line.InputCount}개당 1개) — 창고 {line.InWarehouse} · 작업장 {line.InWorkshop} · " +
                     $"투입 {line.Quantity}/{line.MaxQuantity} · 예상 {line.ExpectedProducts}개");
                GUILayout.BeginHorizontal();
                int quantity = line.Quantity;
                int step = line.InputCount;
                Cmd("0", () => session.SetCraft(material, 0), small: true);
                Cmd("-10", () => session.SetCraft(material, Math.Max(0, quantity - 10)), small: true);
                Cmd($"-{step}", () => session.SetCraft(material, Math.Max(0, quantity - step)), small: true);
                Cmd($"+{step}", () => session.SetCraft(material, quantity + step), small: true);
                Cmd("+10", () => session.SetCraft(material, quantity + 10), small: true);
                Cmd("Max", () => session.SetCraftMax(material), small: true);
                GUILayout.EndHorizontal();
            }

            Line($"작업장 {craftDraft.WorkshopUsedAfter}/{craftDraft.WorkshopCapacity} (투입은 되돌릴 수 없다 — 영업 개시 때 만들어진다)");

            GUILayout.BeginHorizontal();
            Cmd("초기화", () => session.ClearCraft());
            Cmd("제작 확정", () => session.ConfirmCraft(), craftDraft.CanConfirm.Ok);
            GUILayout.EndHorizontal();
            if (!craftDraft.CanConfirm.Ok && craftDraft.WorkshopUsedAfter > shop.Workshop.Used) ErrorLine($"확정 불가: {craftDraft.CanConfirm.Error}");
        }

        void DrawDisplayDraft()
        {
            Heading("진열");
            if (displayDraft == null) return;

            bool changed = false;
            foreach (var line in displayDraft.Lines)
            {
                var product = line.Product;
                if (line.Target != line.OnCounter) changed = true;
                Line($"{NameOf(product)} — 단가 {Money(line.Price)} · 창고 {line.InWarehouse} / 매대 {line.OnCounter} → 목표 {line.Target}/{line.MaxTarget} · 예상 매출 {Money(line.ExpectedRevenue)}");
                GUILayout.BeginHorizontal();
                int target = line.Target;
                Cmd("0", () => session.SetDisplay(product, 0), small: true);
                Cmd("-10", () => session.SetDisplay(product, Math.Max(0, target - 10)), small: true);
                Cmd("-1", () => session.SetDisplay(product, Math.Max(0, target - 1)), small: true);
                Cmd("+1", () => session.SetDisplay(product, target + 1), small: true);
                Cmd("+10", () => session.SetDisplay(product, target + 10), small: true);
                Cmd("Max", () => session.SetDisplayMax(product), small: true);
                GUILayout.EndHorizontal();
            }

            Line($"매대 {displayDraft.CounterUsedAfter}/{displayDraft.CounterCapacity} · 예상 매출 합계 {Money(displayDraft.TotalExpectedRevenue)}");

            GUILayout.BeginHorizontal();
            Cmd("초기화", () => session.ClearDisplay());
            Cmd("진열 확정", () => session.ConfirmDisplay(), displayDraft.CanConfirm.Ok);
            GUILayout.EndHorizontal();
            if (!displayDraft.CanConfirm.Ok && changed) ErrorLine($"확정 불가: {displayDraft.CanConfirm.Error}");
        }

        // 창고 과적. 있을 때만 그린다(ShopOps·Settlement에서 공용). 컨트롤 수는 캐시가 바뀔 때만 변한다.
        void DrawOverflow()
        {
            if (shop == null || shop.Warehouse.Overflow <= 0) return;

            int overflow = shop.Warehouse.Overflow;
            ErrorLine($"창고 과적 {overflow}칸 — 비우거나 창고를 늘려야 진행할 수 있다");
            foreach (var row in shop.Items)
            {
                if (row.InWarehouse <= 0) continue;
                var item = row.Item;
                int stock = row.InWarehouse;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{NameOf(item)} 창고 {stock}", labelStyle, GUILayout.Width(150));
                Cmd("버리기 1", () => session.Discard(item, 1), small: true);
                Cmd("버리기 10", () => session.Discard(item, Math.Min(10, stock)), small: true);
                Cmd($"초과분 {Math.Min(overflow, stock)}", () => session.Discard(item, Math.Min(overflow, stock)), small: true);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6);
        }

        // 확장·연구는 ShopOps에서만 한다(정산 중에는 수리만).
        void DrawUpgrades(bool shopOps)
        {
            if (upgrades == null) return;

            Heading("업그레이드");
            if (shopOps)
            {
                foreach (var zone in upgrades.Zones)
                {
                    var z = zone.Zone;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{ZoneLabel(z)} 용량 {zone.Capacity} (+{zone.Step}) — {Money(zone.NextCost)}G", labelStyle);
                    Cmd("확장", () => session.Expand(z), zone.CanAfford, 70, true);
                    GUILayout.EndHorizontal();
                }

                foreach (var research in upgrades.Research)
                {
                    var product = research.Product;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"연구 {NameOf(product)} Lv{research.Level} — 다음 {Money(research.NextCost)}G", labelStyle);
                    Cmd("연구", () => session.Research(product), research.CanAfford, 70, true);
                    GUILayout.EndHorizontal();
                }
            }

            var repair = upgrades.Repair;
            GUILayout.BeginHorizontal();
            string repairText = !repair.Damaged ? "창고 정상"
                : repair.Scheduled ? "창고 파손 — 수리 예약됨(다음 아침 복구)"
                : $"창고 파손 — 수리 {Money(repair.Cost)}G";
            GUILayout.Label(repairText, labelStyle);
            Cmd("수리", () => session.RepairWarehouse(), repair.Damaged && !repair.Scheduled && repair.CanAfford, 70, true);
            GUILayout.EndHorizontal();
        }

        void DrawBusiness()
        {
            Heading("영업 결과");
            if (business == null)
            {
                Line("(영업 결과 없음)");
            }
            else
            {
                foreach (var sold in business.PlayerSold)
                    Line($"{NameOf(sold.Product)}: {sold.Quantity}개 · {Money(sold.Revenue)}G");
                Line($"<b>총 매출 {Money(business.TotalRevenue)}G</b> · 손님 {business.CustomerCount}명");
            }
            GUILayout.Space(6);
            ContinueButton();
        }

        void DrawSettlement()
        {
            Heading("일일 결산");
            if (settlement == null)
            {
                Line("(결산 없음)");
                ContinueButton();
                return;
            }

            Line($"매출 {Money(settlement.Revenue)}G");
            foreach (var sold in settlement.Sales)
                if (sold.Quantity > 0) Line($"  {NameOf(sold.Product)} {sold.Quantity}개 · {Money(sold.Revenue)}G");
            Line($"매입비 -{Money(settlement.PurchaseCost)}G");
            foreach (var bought in settlement.Purchases)
                if (bought.Quantity > 0) Line($"  {NameOf(bought.Item)} {bought.Quantity}개 · {Money(bought.Cost)}G");
            Line($"유지비 -{Money(settlement.UpkeepPaid)}G{(settlement.UpkeepUnpaid > 0 ? $" (미납 {Money(settlement.UpkeepUnpaid)}G)" : "")}");
            Line($"연구·확장·수리 -{Money(settlement.OtherCost)}G");
            Line($"<b>순이익 {Signed(settlement.NetProfit)}G</b> → 보유 골드 {Money(settlement.GoldNow)}G");

            GUILayout.Space(4);
            Line("오늘 제작 (완제품은 창고로 들어온다)");
            if (settlement.Crafted.Count == 0) Line("  (없음)");
            foreach (var crafted in settlement.Crafted)
                Line($"  {NameOf(crafted.Product)} {crafted.Quantity}개");

            GUILayout.Space(4);
            DrawDisplayDraft();

            GUILayout.Space(4);
            if (settlement.Overflow > 0) ErrorLine($"창고 과적 {settlement.Overflow}칸");
            DrawOverflow();
            DrawUpgrades(false);

            GUILayout.Space(6);
            ContinueButton();
        }

        void DrawNight()
        {
            Heading("밤 — 던전 전투");
            if (night == null)
            {
                Line("(전투 없음)");
                ContinueButton();
                return;
            }

            Line($"결과: <b>{GradeLabel(night.Grade)}</b> ({night.Rounds.Count}라운드)");
            foreach (var round in night.Rounds)
                Line($"R{round.Round}: 모험가 {round.AdventurerDamage}뎀 · 몬스터 {round.MonsterDamage}뎀 | HP 모험가 {round.AdventurerHp} / 몬스터 {round.MonsterHp}{(round.PotionUsed ? " · 포션" : "")}");

            GUILayout.Space(6);
            ContinueButton();
        }

        // ── 오른쪽 열 ───────────────────────────────────────────

        void DrawShopStatus()
        {
            Heading("상점");
            if (shop == null) return;

            var warehouse = shop.Warehouse;
            Line($"창고 {warehouse.Used}/{warehouse.EffectiveCapacity}" + (warehouse.Overflow > 0 ? $" — 과적 {warehouse.Overflow}" : ""));
            if (warehouse.Damaged)
            {
                ErrorLine($"창고 파손 — 용량 잠김(기본 {warehouse.BaseCapacity} → {warehouse.EffectiveCapacity})");
                Line(warehouse.RepairScheduled ? "수리 예약됨(다음 아침 복구)" : $"수리 비용 {Money(warehouse.RepairCost)}G");
            }
            Line($"매대 {shop.Counter.Used}/{shop.Counter.Capacity}");
            Line($"작업장 {shop.Workshop.Used}/{shop.Workshop.Capacity}");

            GUILayout.Space(4);
            Line("재고");
            foreach (var row in shop.Items)
            {
                bool isProduct = !quote.RowOf(row.Item).IsMaterial; // 재료/완제품 구분은 시세표 행이 알려 준다(Domain 헬퍼를 부르지 않는다).
                Line(isProduct
                    ? $"  {NameOf(row.Item)}: 창고 {row.InWarehouse} · 매대 {row.OnCounter} · 평균 {Money(row.AverageCost)}"
                    : $"  {NameOf(row.Item)}: 창고 {row.InWarehouse} · 작업장 {row.InWorkshop} · 평균 {Money(row.AverageCost)}");
            }
        }

        void DrawDebug()
        {
            GUILayout.Space(8);
            Heading("Debug (개발 전용)");
            Line(debugText ?? "(없음)");
        }
    }
}
