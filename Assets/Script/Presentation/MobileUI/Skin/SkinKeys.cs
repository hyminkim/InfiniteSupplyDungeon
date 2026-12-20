using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>코드가 쓰는 스킨 키 모음(= 스프라이트 파일명, 확장자 제외).</summary>
    public static class SkinKeys
    {
        // 프레임·배경
        public const string PanelFrame = "ui_panel_frame";
        public const string PopupFrame = "ui_popup_frame";
        public const string PopupTitle = "ui_popup_title";
        public const string TopbarFrame = "ui_topbar_frame";
        public const string TopbarDivider = "ui_topbar_divider";
        public const string NavFrame = "ui_nav_frame";
        public const string NavCell = "ui_nav_cell";
        public const string NavCellSelected = "ui_nav_cell_selected";
        public const string CardBg = "ui_card_bg";
        public const string CtaGreen = "ui_cta_green";
        public const string BtnGreen = "ui_btn_green";
        public const string BtnGray = "ui_btn_gray";
        public const string BtnOrange = "ui_btn_orange";
        public const string BtnRed = "ui_btn_red";
        public const string BannerPlate = "ui_banner_plate";
        public const string BannerDiamond = "ui_banner_diamond";
        public const string SliderCard = "ui_slider_card";
        public const string SliderCardSlot = "ui_slider_card_slot";
        public const string BtnBlank = "ui_btn_blank";
        /// <summary>도움말 [?] 전용 스프라이트 키. 아직 스킨에 없어 빌더는 BtnBlank를 쓴다(스프라이트가 생기면 교체).</summary>
        public const string BtnHelp = "ui_btn_help";
        public const string DayBanner = "ui_day_banner";
        public const string IconSlot = "ui_icon_slot";
        public const string BtnMinus = "ui_btn_minus";
        public const string BtnPlus = "ui_btn_plus";
        public const string BtnMax = "ui_btn_max";
        public const string ValueBox = "ui_valuebox";
        public const string SliderTrack = "ui_slider_track";
        public const string SliderFill = "ui_slider_fill";
        public const string SliderKnob = "ui_slider_knob";
        public const string SummaryBar = "ui_summary_bar";
        public const string InfoboxFrame = "ui_infobox_frame";
        public const string ProfitBox = "ui_profit_box";
        public const string TableFrame = "ui_table_frame";
        public const string TitlePlate = "ui_title_plate";
        public const string SectionHeaderGreen = "ui_section_header_green";
        public const string SectionHeaderBlue = "ui_section_header_blue";
        public const string Subtab = "ui_subtab";
        public const string SubtabSelected = "ui_subtab_selected";
        public const string RumourCard = "ui_rumour_card";
        public const string ScrollbarTrack = "ui_scrollbar_track";
        public const string ScrollbarThumb = "ui_scrollbar_thumb";
        public const string ArrowUp = "ui_arrow_up";
        public const string ArrowDown = "ui_arrow_down";
        public const string SalesBoard = "ui_sales_board";
        public const string SalesBoardTitle = "ui_sales_board_title";

        // 게이지
        public const string GaugeTrack = "ui_gauge_track";
        public const string GaugeFillYellow = "ui_gauge_fill_yellow";
        public const string GaugeFillRed = "ui_gauge_fill_red";

        // 아이콘
        public const string IconGold = "icon_gold";
        public const string IconSun = "icon_sun";
        public const string IconWarning = "icon_warning";
        public const string IconTopbarWarehouse = "icon_topbar_warehouse";

        // 튜토리얼 화자 초상(스프라이트가 없으면 초상은 숨긴다)
        public const string TutorAdventurerGuild = "tutor_adventurer_guild";
        public const string TutorMerchantGuild = "tutor_merchant_guild";
        public const string TutorLabChief = "tutor_lab_chief";
        public const string IconTopbarCounter = "icon_topbar_counter";
        public const string IconTopbarWorkshop = "icon_topbar_workshop";
        public const string IconRumourGuild = "icon_rumour_guild";
        public const string IconRumourTavern = "icon_rumour_tavern";
        public const string IconNavInfo = "icon_nav_info";
        public const string IconNavTrade = "icon_nav_trade";
        public const string IconNavWarehouse = "icon_nav_warehouse";
        public const string IconNavWorkshop = "icon_nav_workshop";
        public const string IconNavCounter = "icon_nav_counter";
        public const string IconNavLab = "icon_nav_lab";
        public const string IconRndWarehouse = "icon_rnd_warehouse";
        public const string IconRndCounter = "icon_rnd_counter";
        public const string IconRndWorkshop = "icon_rnd_workshop";
        public const string IconRndWeapon = "icon_rnd_weapon";
        public const string IconRndArmor = "icon_rnd_armor";
        public const string IconRndPotion = "icon_rnd_potion";
        public const string IconRndFutures = "icon_rnd_futures";
        public const string IconRndLeverage = "icon_rnd_leverage";

        // 일러스트
        public const string IllustInfo = "illust_info";
        public const string IllustTrade = "illust_trade";
        public const string IllustWarehouse = "illust_warehouse";
        public const string IllustWorkshop = "illust_workshop";
        public const string IllustCounter = "illust_counter";
        public const string IllustCounterBack = "illust_counter_back";
        public const string IllustTradeBack = "illust_trade_back";
        public const string IllustWorkshopBack = "illust_workshop_back";
        public const string IllustWorkshopMid = "illust_workshop_mid";
        public const string IllustWorkshopFore = "illust_workshop_fore";
        /// <summary>공방 배경(램프 깜빡임 12프레임 루프, 원본 Forge_Workshop_Lamp_Flicker_v001.gif).</summary>
        public static readonly string[] IllustWorkshopLamp =
        {
            "illust_workshop_lamp_1", "illust_workshop_lamp_2", "illust_workshop_lamp_3", "illust_workshop_lamp_4",
            "illust_workshop_lamp_5", "illust_workshop_lamp_6", "illust_workshop_lamp_7", "illust_workshop_lamp_8",
            "illust_workshop_lamp_9", "illust_workshop_lamp_10", "illust_workshop_lamp_11", "illust_workshop_lamp_12",
        };
        public const string IllustRumourBack = "illust_rumour_back";
        public const string IllustRumourMid = "illust_rumour_mid";
        public const string IllustRumourFore = "illust_rumour_fore";
        public const string IllustLab = "illust_lab";
        public const string IllustQuote = "illust_quote";
        public const string IllustRumour = "illust_rumour";
        public const string IllustBoardScene = "illust_board_scene";
        /// <summary>정보 > 던전 하위 탭: 길드 게시판 앞 모험가들(1340x748).</summary>
        public const string IllustDungeonNotice = "illust_dungeon_notice";
        /// <summary>오늘의 시세 배경(상점)과 그 위에 겹치는 점원 레이어. 두 장은 같은 크기(1080x605)라 그대로 포개진다.</summary>
        public const string IllustMarketBack = "illust_market_back";
        public const string IllustMarketClerk = "illust_market_clerk";
        /// <summary>영업 화면: 배경(가게 안) + 점원(소녀) + 카운터 + 팔, 네 장 모두 배경과 같은 1272x1908 캔버스. 점원·팔은 같이 줄여 올리고 카운터는 배경과 그대로 포갠다. 줄 서는 손님 뒷모습 6종(무작위).</summary>
        public const string IllustSaleBack = "illust_sale_back";
        public const string IllustSaleClerk = "illust_sale_clerk";
        public const string IllustSaleDesk = "illust_sale_desk";
        public const string IllustSaleArm = "illust_sale_arm";
        public static readonly string[] IllustSaleCustomers =
        {
            "illust_sale_customer_1", "illust_sale_customer_2", "illust_sale_customer_3",
            "illust_sale_customer_4", "illust_sale_customer_5", "illust_sale_customer_6",
        };

        // 공식 아트 v2 (정보 / 거래 / 매대 / 창고). 포즈는 _a_1, 프레임은 _1.._n (Assets/Art/Final/README.md).
        public const string IllustInfoBack = "illust_info_back";
        public const string IllustInfoFore = "illust_info_fore";
        public static readonly string[] IllustInfoClerkA = { "illust_info_clerk_a_1", "illust_info_clerk_a_2" };
        public static readonly string[] IllustInfoClerkB = { "illust_info_clerk_b_1", "illust_info_clerk_b_2", "illust_info_clerk_b_3" };
        public static readonly string[] IllustInfoCustomer = { "illust_info_customer_1", "illust_info_customer_2", "illust_info_customer_3" };
        public const string IllustTradeLight = "illust_trade_light";
        public static readonly string[] IllustTradeNpc = { "illust_trade_npc_1", "illust_trade_npc_2", "illust_trade_npc_3" };
        public const string IllustWarehouseBack = "illust_warehouse_back";
        public static readonly string[] IllustWarehouseCat =
        {
            "illust_warehouse_cat_1", "illust_warehouse_cat_2", "illust_warehouse_cat_3", "illust_warehouse_cat_4",
            "illust_warehouse_cat_5", "illust_warehouse_cat_6", "illust_warehouse_cat_7", "illust_warehouse_cat_8",
        };

        // 밤 전투
        /// <summary>전투 화면 기본 그림. 시작부터 결과(대성공·성공·실패)까지 바뀌지 않는다.</summary>
        public const string CombatMain = "Battle_Dungeon_Back";
        // 전투 무대 배우·구름
        public const string BattleAllyBow = "AllySprite_Bow";
        public const string BattleAllyCrossbowman = "AllySprite_Crossbowman";
        public const string BattleAllyElfMage = "AllySprite_ElfMage";
        public const string BattleAllyGreatsword = "AllySprite_Greatsword";
        public const string BattleAllyMage = "AllySprite_Mage";
        public const string BattleAllyWarrior = "AllySprite_Warrior";
        public const string BattleMonsterDragon = "MonsterSprite_Dragon";
        public const string BattleMonsterGhost = "MonsterSprite_Ghost";
        public const string BattleMonsterOrc = "MonsterSprite_Orc";
        public const string BattleMonsterPig = "MonsterSprite_Pig";
        public const string BattleMonsterSkeleton = "MonsterSprite_Skeleton";
        public const string BattleMonsterWalkingMushroom = "MonsterSprite_WalkingMushroom";
        public const string BattleCloudL01 = "CloudSprite_L_01";
        public const string BattleCloudL02 = "CloudSprite_L_02";
        public const string BattleCloudR01 = "CloudSprite_R_01";
        public const string BattleCloudR02 = "CloudSprite_R_02";
        public const string CutinAdventurer = "Cutin_01";
        public const string CutinMonster = "Cutin_02";
        public const string CutinBorder = "ui_cutin_border";
        public const string CombatStandoff = "combat_standoff";
        public const string CombatFight = "combat_fight";
        public const string CombatWin = "combat_win";
        public const string CombatLose = "combat_lose";
        public const string CombatHeader = "ui_combat_header";
        public const string NightHeader = "ui_night_header";
        public const string IconMoon = "icon_moon";
        public const string GaugePanel = "ui_gauge_panel";
        public const string IconAdventurers = "icon_adventurers";
        public const string IconMonsters = "icon_monsters";
        public const string CombatBarTrack = "ui_combat_bar_track";
        public const string CombatBarBlue = "ui_combat_bar_blue";
        public const string CombatBarRed = "ui_combat_bar_red";
        public const string TitlePrompt = "ui_title_prompt";
        public const string CombatResultWin = "ui_combat_result_win";
        public const string CombatResultLose = "ui_combat_result_lose";

        // 타이틀 · 로딩
        public const string TitleBgBack = "title_bg_back";
        public const string TitleBgFore = "title_bg_fore";
        public const string TitleLogo = "title_logo";
        public const string LoadingBgBack = "loading_bg_back";
        public const string LoadingBgMid = "loading_bg_mid";
        public const string LoadingBgFore = "loading_bg_fore";
        public const string LoadingLabel = "loading_label";
        public const string LoadingSmith = "loading_smith";
        public const string LoadingSmithShadow = "loading_smith_shadow_soft";
        public const string LoadingDot = "loading_dot";

        public static string Tile(ItemId id) => "tile_" + id;
        public static string Icon(ItemId id) => "icon_" + id;
    }
}
