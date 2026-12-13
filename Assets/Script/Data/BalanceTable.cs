using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>원재료 한 줄: 기초 매입가와 가치 배분율. <see cref="SimulationParameters.BaseBuyPrice"/> · <see cref="SimulationParameters.MaterialRatio"/>의 한 칸이 된다.</summary>
    [Serializable]
    public class MaterialBalance
    {
        public ItemId id;
        [Tooltip("원재료 기초가 BasePrice_i(1 이상, 명세 §4.2).")]
        public int baseBuyPrice;
        [Tooltip("Ratio_i — 원재료 가치 배분율(§5.1-2). 원재료 5종의 합계는 1.0이어야 한다.")]
        public double ratio;
    }

    /// <summary>완제품 한 줄: 기초가·길드/플레이어 시작 재고·구매 가중치. <see cref="SimulationParameters.BaseValue"/> · <c>InitialGuildProductStock</c> · <c>InitialPlayerStock</c> · <c>BuyWeight</c>의 한 칸이 된다.</summary>
    [Serializable]
    public class ProductBalance
    {
        public ItemId id;
        [Tooltip("완제품 기초가 BasePrice_j(1 이상, 명세 §4.2).")]
        public int baseValue;
        [Tooltip("길드 매장의 시작 재고(경제 개편: 식량 8 / 나머지 각 12).")]
        public int initialGuildStock;
        [Tooltip("플레이어 창고의 시작 재고(경제 개편: 식량 8 / 나머지 각 4).")]
        public int initialPlayerStock;
        [Tooltip("buyWeight — 예산 부족 시 완제품 구매 가중치(§5.6, 0보다 커야 한다).")]
        public double buyWeight;
    }

    /// <summary>
    /// 경제 시뮬레이션 밸런스 상수 테이블 — <see cref="SimulationParameters"/>(Domain, 명세 v1.1 §7.1)의 ScriptableObject 거울.
    /// 스칼라 한 개당 필드 하나(이름 = 프로퍼티 이름의 camelCase, 자료형 동일)이고, 기본값은 <c>SimulationParameters</c>의
    /// 기본값과 같다(<c>ScriptableObject.CreateInstance</c>만 해도 전체 기본 내용이 나온다). 품목별 배열은 이름 붙은 행
    /// (<see cref="MaterialBalance"/> · <see cref="ProductBalance"/>)으로 푼다.
    ///
    /// Data 계층 — Domain에는 이 SO 자체를 넘기지 않는다. App의 <c>BalanceTableConverter</c>가 <c>SimulationParameters</c>로
    /// 바꿔 주입하고, 값의 정합성 검증은 <c>SimulationParameters.Validate</c>(EconomySimulation 생성자)가 맡는다.
    /// 필드 ↔ 프로퍼티 짝은 App 테스트(BalanceTableConverterTests)가 리플렉션으로 지킨다.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceTable", menuName = "InfiniteSupplyDungeon/Balance Table")]
    public class BalanceTable : ScriptableObject
    {
        // ── 품목별 행 ────────────────────────────────────────────
        [Header("품목별 행")]
        [Tooltip("원재료 5종(마석 포함)의 기초 매입가와 가치 배분율. 원재료마다 정확히 한 줄.")]
        [SerializeField] List<MaterialBalance> materials = new()
        {
            new MaterialBalance { id = ItemId.IronOre, baseBuyPrice = 150, ratio = 0.20 },
            new MaterialBalance { id = ItemId.Leather, baseBuyPrice = 100, ratio = 0.15 },
            new MaterialBalance { id = ItemId.Herb, baseBuyPrice = 100, ratio = 0.20 },
            new MaterialBalance { id = ItemId.Foodstuff, baseBuyPrice = 100, ratio = 0.15 },
            new MaterialBalance { id = ItemId.ManaStone, baseBuyPrice = 200, ratio = 0.60 },
        };

        [Tooltip("완제품 4종의 기초가·길드/플레이어 시작 재고·구매 가중치. 완제품마다 정확히 한 줄.")]
        [SerializeField] List<ProductBalance> products = new()
        {
            new ProductBalance { id = ItemId.IronSword, baseValue = 450, initialGuildStock = 12, initialPlayerStock = 4, buyWeight = 3 },
            new ProductBalance { id = ItemId.LeatherArmor, baseValue = 450, initialGuildStock = 12, initialPlayerStock = 4, buyWeight = 3 },
            new ProductBalance { id = ItemId.Potion, baseValue = 75, initialGuildStock = 12, initialPlayerStock = 4, buyWeight = 1 },
            new ProductBalance { id = ItemId.Rations, baseValue = 50, initialGuildStock = 8, initialPlayerStock = 8, buyWeight = 4 },
        };

        [Header("사건")]
        [Tooltip("하루 사건 발생 수 0/1/2/3의 확률(§7.1, 합계 1). 단계 3에서 쓴다.")]
        [SerializeField] double[] eventCountWeights = { 0.3, 0.4, 0.2, 0.1 };

        // ── 스칼라 상수 ──────────────────────────────────────────

        [Header("월드·던전")]
        [Tooltip("N0 — 1일 차 모험가 인구(§7.1).")]
        [SerializeField] int initialPopulation = 20;

        [Tooltip("c — 성공·대성공 1회당 인구 유입량(§5.9-4).")]
        [SerializeField] double popGrowthPerSuccess = 2;

        [Tooltip("D0 — 1일 차 던전 위험도(§4.3.4).")]
        [SerializeField] double initialDanger = 250.0;


        [Header("채굴")]
        [Tooltip("α — Supply_value = α × D (§5.1). 원정 결과 배율은 없다.")]
        [SerializeField] double supplyValueAlpha = 20.0;


        [Header("던전 노르마")]
        [Tooltip("던전 기한(일). 이 안에 체력을 0으로 못 만들면 던전 폭주(마을 멸망).")]
        [SerializeField] int dungeonDeadlineDays = 7;

        [Tooltip("던전 체력 = 이 값 × 위험도.")]
        [SerializeField] double dungeonHpPerDanger = 36;

        [Tooltip("첫 던전의 체력 = 이 값 × 위험도.")]
        [SerializeField] double firstDungeonHpPerDanger = 32;

        [Tooltip("실패한 밤의 장비 파손률 배수.")]
        [SerializeField] double failBreakMultiplier = 3;

        [Tooltip("대성공 다음 날 추가 채굴량 비율(하루 채굴량 × 이 값).")]
        [SerializeField] double clearBonusSupplyRate = 0.5;

        [Tooltip("추가 채굴량 중 마석에 남기는 비율.")]
        [SerializeField] double clearBonusManaShare = 0.25;

        [Tooltip("던전 공략 시 다음 위험도에 더하는 기본 증가분.")]
        [SerializeField] double dangerStepOnClear = 110;

        [Tooltip("이번 던전의 실패 밤 1회당 다음 위험도 가산.")]
        [SerializeField] double dangerPerFail = 20;

        [Tooltip("공략 시 남은 일수 1일당 다음 위험도 감산.")]
        [SerializeField] double dangerPerDayLeft = 20;

        [Tooltip("습격 뒤 수리비를 못 내는 패배를 게임 오버로 칠지.")]
        [SerializeField] bool repairDefeatEndsGame = true;


        [Header("파손·습격·원정")]
        [Tooltip("무기 개별 파손 확률(§5.9-1).")]
        [SerializeField] double breakRateWeapon = 0.08;

        [Tooltip("방어구 개별 파손 확률(§5.9-1).")]
        [SerializeField] double breakRateArmor = 0.05;

        [Tooltip("P_raid — 원정 실패 시 습격 확률(§5.9-2).")]
        [SerializeField] double raidChanceOnFail = 1.0;

        [Tooltip("인구 1명당 방어력 기준 계수. 흡수 비율 = (계수 × N) / (계수 × N + DEF_total) (§5.8-1).")]
        [SerializeField] double defenseCoefPerPop = 3.75;

        [Tooltip("Heal — 포션 1개당 기력 회복량(§5.8-2).")]
        [SerializeField] int potionHeal = 40;

        [Tooltip("T_max — 원정 제한 턴 수(§5.8).")]
        [SerializeField] int maxTurns = 20;

        [Tooltip("철검 1자루의 공격력.")]
        [SerializeField] double atkPerSword = 10;

        [Tooltip("가죽 갑옷 1벌의 방어력.")]
        [SerializeField] double defPerArmor = 15;

        [Tooltip("인구 1명당 최대 기력. S_max = 100 × N (§5.8-2).")]
        [SerializeField] double staminaPerAdventurer = 100;

        [Tooltip("환경 기초 피로도 비율. C = S_max × 0.04 × E_fatigue (§5.8-1).")]
        [SerializeField] double envFatigueRate = 0.0475;


        [Header("길드·시장")]
        [Tooltip("guildWeightFloor — 길드 원재료 매입 가중치 하한(§5.3).")]
        [SerializeField] double guildWeightFloor = 0.1;

        [Tooltip("MagicPeg — 마석 1개당 왕국 고정 환전가(§5.3).")]
        [SerializeField] int magicPegValue = 200;

        [Tooltip("M_life — 1인당 기본 생계·위험 감수 마진(§5.2-2).")]
        [SerializeField] double mLife = 25;


        [Header("초기 상태")]
        [Tooltip("플레이어 시작 골드.")]
        [SerializeField] long initialPlayerGold = 2000;

        [Tooltip("모험가 총 보유 자금 MarketCash 초기값.")]
        [SerializeField] long initialMarketCash = 30000;

        [Tooltip("길드 금고 초기값.")]
        [SerializeField] long initialGuildGold = 10000;

        [Tooltip("창고 시작 용량.")]
        [SerializeField] int initialCapWarehouse = 50;

        [Tooltip("작업장 시작 용량(가공 횟수 단위).")]
        [SerializeField] int initialCapCraft = 20;

        [Tooltip("매대 시작 용량.")]
        [SerializeField] int initialCapCounter = 20;


        [Header("창고·수리·습격")]
        [Tooltip("수리비 기준(창고 칸당). Cost_repair = repairFeeBase × 창고 기본 용량 (경제 개편).")]
        [SerializeField] int repairFeeBase = 10;

        [Tooltip("매일 창고 유지비 고정분(§5.7-3, 0 = 비활성).")]
        [SerializeField] int maintBase = 0;

        [Tooltip("매일 창고 유지비 칸당 비용(§5.7-3, 0 = 비활성).")]
        [SerializeField] int maintPerSlot = 0;

        [Tooltip("습격 소멸 비율(§5.9-2).")]
        [SerializeField] double raidLossRate = 0.30;

        [Tooltip("창고 파손 시 유효 용량 비율(§5.7-2).")]
        [SerializeField] double damagedWarehouseRate = 0.60;


        [Header("기타")]
        [Tooltip("PrevRawCR / PrevProductCR의 초기값(판단: 수급 균형 0.5).")]
        [SerializeField] double initialConsumptionRate = 0.5;


        [Header("경제 개편")]
        [Tooltip("길드 목표 재고 배율. 목표 = 오늘 수요 × 이 값(0 이상).")]
        [SerializeField] double guildStockRatio = 1.0;

        [Tooltip("식량 비축 일수. 모험가는 인구 × 이 값까지 식량을 쌓아 두려 한다(1 이상).")]
        [SerializeField] int rationStockDays = 2;

        [Tooltip("수요곡선 기울기 k. 시세 배율 = exp(−k × (공급/필요량 − 1))(0 이상).")]
        [SerializeField] double priceCurveK = 0.7;

        [Tooltip("모험가 몫 비율. 구매력 지수의 기준 몫(0 초과 1 미만).")]
        [SerializeField] double adventurerMoneyShare = 0.75;

        [Tooltip("마석 1인당 기준 수요량. 마석 시세의 필요량 = 이 값 × 인구(0 초과).")]
        [SerializeField] double manaStonePerCapita = 0.5;

        [Tooltip("전투 노이즈 폭. 원정마다 피로도·목표 심도에 (1 + ε), ε ∈ [-폭, +폭)(0 이상 1 미만).")]
        [SerializeField] double combatNoise = 0.25;

        [Tooltip("거짓 소문 비율. 소문은 공개되지만 이 확률로 효과가 등록되지 않는다(0~1).")]
        [SerializeField] double rumourFalseRate = 0.1;


        [Header("R&D")]
        [Tooltip("창고 확장 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndWarehouseBaseCost = 2;

        [Tooltip("창고 확장 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndWarehouseCostStep = 2;

        [Tooltip("창고 확장 레벨당 용량 증가량(칸)(R&D 기획서 v1.0 §4.2, 유효 5~100).")]
        [SerializeField] int rndWarehouseCapStep = 20;

        [Tooltip("매장(매대) 확장 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndCounterBaseCost = 2;

        [Tooltip("매장(매대) 확장 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndCounterCostStep = 2;

        [Tooltip("매장(매대) 확장 레벨당 용량 증가량(칸)(R&D 기획서 v1.0 §4.2, 유효 2~50).")]
        [SerializeField] int rndCounterCapStep = 10;

        [Tooltip("공방 확장 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndCraftBaseCost = 2;

        [Tooltip("공방 확장 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndCraftCostStep = 2;

        [Tooltip("공방 확장 레벨당 일일 가공 횟수 증가량(회)(R&D 기획서 v1.0 §4.2, 유효 2~50).")]
        [SerializeField] int rndCraftCapStep = 10;

        [Tooltip("무기 품질 개선 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndWeaponBaseCost = 3;

        [Tooltip("무기 품질 개선 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndWeaponCostStep = 3;

        [Tooltip("무기 품질 개선 레벨당 ATK 증가량(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndWeaponAtkStep = 10;

        [Tooltip("방어구 품질 개선 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndArmorBaseCost = 3;

        [Tooltip("방어구 품질 개선 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndArmorCostStep = 3;

        [Tooltip("방어구 품질 개선 레벨당 DEF 증가량(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndArmorDefStep = 15;

        [Tooltip("포션 품질 개선 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndPotionBaseCost = 2;

        [Tooltip("포션 품질 개선 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndPotionCostStep = 2;

        [Tooltip("포션 품질 개선 레벨당 회복량(Heal) 증가량(R&D 기획서 v1.0 §4.2, 유효 5~100).")]
        [SerializeField] int rndPotionHealStep = 15;

        [Tooltip("품질 1레벨당 해당 품목 기초가(BasePrice) 상승 비율(R&D 기획서 v1.0 §4.2, 유효 0.0~1.0).")]
        [SerializeField] double rndQualityPriceScale = 0.25;

        [Tooltip("선물 거래 해금(단발) 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~100).")]
        [SerializeField] int rndFuturesUnlockCost = 5;

        [Tooltip("선물 거래 해금 시 기본 제공 배율(R&D 기획서 v1.0 §4.2, 유효 1.5~5.0).")]
        [SerializeField] double rndFuturesBaseMultiplier = 2.0;

        [Tooltip("선물 거래 배율 확장 Lv.1 마석 비용(R&D 기획서 v1.0 §4.2, 유효 1~50).")]
        [SerializeField] int rndFuturesMultBaseCost = 4;

        [Tooltip("선물 거래 배율 확장 레벨당 추가 마석 비용(R&D 기획서 v1.0 §4.2, 유효 0~50).")]
        [SerializeField] int rndFuturesMultCostStep = 3;

        [Tooltip("선물 거래 배율 확장 레벨당 최대 배율 증가량(R&D 기획서 v1.0 §4.2, 유효 0.5~5.0).")]
        [SerializeField] double rndFuturesMultStep = 1.0;

        [Header("선물 거래 (선물 거래 시스템 v1.0 §7.3)")]
        [Tooltip("최소 만기 일수(유효 1~3).")]
        [SerializeField] int futuresMinTerm = 2;

        [Tooltip("최대 만기 일수(유효 2~10, 최소 만기 이상).")]
        [SerializeField] int futuresMaxTerm = 5;

        [Tooltip("계약 금액 대비 수수료율. 소멸하며 0이면 비활성(유효 0.0~0.1).")]
        [SerializeField] double futuresFeeRate = 0.0;

        [Tooltip("레버리지 수량 상한 산출용 평균 원정 결과 배율(유효 0.4~1.5).")]
        [SerializeField] double futuresExpectedM = 0.85;

        [Tooltip("기대 길드 매입 누적량 중 계약 가능 비율(유효 0.1~1.0).")]
        [SerializeField] double futuresLevCapRatio = 0.8;

        [Tooltip("리버스 1건이 묶을 수 있는 상단 가용 금고 비율(유효 0.05~1.0).")]
        [SerializeField] double futuresRevVaultRatio = 0.3;

        // ── 읽기 전용 접근자 ─────────────────────────────────────
        public IReadOnlyList<MaterialBalance> Materials => materials;
        public IReadOnlyList<ProductBalance> Products => products;
        public IReadOnlyList<double> EventCountWeights => eventCountWeights;

        // 월드·던전
        public int InitialPopulation => initialPopulation;
        public double PopGrowthPerSuccess => popGrowthPerSuccess;
        public double InitialDanger => initialDanger;

        // 채굴
        public double SupplyValueAlpha => supplyValueAlpha;

        // 던전 노르마
        public int DungeonDeadlineDays => dungeonDeadlineDays;
        public double DungeonHpPerDanger => dungeonHpPerDanger;
        public double FirstDungeonHpPerDanger => firstDungeonHpPerDanger;
        public double FailBreakMultiplier => failBreakMultiplier;
        public double ClearBonusSupplyRate => clearBonusSupplyRate;
        public double ClearBonusManaShare => clearBonusManaShare;
        public double DangerStepOnClear => dangerStepOnClear;
        public double DangerPerFail => dangerPerFail;
        public double DangerPerDayLeft => dangerPerDayLeft;
        public bool RepairDefeatEndsGame => repairDefeatEndsGame;

        // 파손·습격·원정
        public double BreakRateWeapon => breakRateWeapon;
        public double BreakRateArmor => breakRateArmor;
        public double RaidChanceOnFail => raidChanceOnFail;
        public double DefenseCoefPerPop => defenseCoefPerPop;
        public int PotionHeal => potionHeal;
        public int MaxTurns => maxTurns;
        public double AtkPerSword => atkPerSword;
        public double DefPerArmor => defPerArmor;
        public double StaminaPerAdventurer => staminaPerAdventurer;
        public double EnvFatigueRate => envFatigueRate;

        // 길드·시장
        public double GuildWeightFloor => guildWeightFloor;
        public int MagicPegValue => magicPegValue;
        public double MLife => mLife;

        // 초기 상태
        public long InitialPlayerGold => initialPlayerGold;
        public long InitialMarketCash => initialMarketCash;
        public long InitialGuildGold => initialGuildGold;
        public int InitialCapWarehouse => initialCapWarehouse;
        public int InitialCapCraft => initialCapCraft;
        public int InitialCapCounter => initialCapCounter;

        // 창고·수리·습격
        public int RepairFeeBase => repairFeeBase;
        public int MaintBase => maintBase;
        public int MaintPerSlot => maintPerSlot;
        public double RaidLossRate => raidLossRate;
        public double DamagedWarehouseRate => damagedWarehouseRate;

        // 기타
        public double InitialConsumptionRate => initialConsumptionRate;

        // 경제 개편
        public double GuildStockRatio => guildStockRatio;
        public int RationStockDays => rationStockDays;
        public double PriceCurveK => priceCurveK;
        public double AdventurerMoneyShare => adventurerMoneyShare;
        public double ManaStonePerCapita => manaStonePerCapita;
        public double CombatNoise => combatNoise;
        public double RumourFalseRate => rumourFalseRate;

        // R&D 연구소
        public int RndWarehouseBaseCost => rndWarehouseBaseCost;
        public int RndWarehouseCostStep => rndWarehouseCostStep;
        public int RndWarehouseCapStep => rndWarehouseCapStep;
        public int RndCounterBaseCost => rndCounterBaseCost;
        public int RndCounterCostStep => rndCounterCostStep;
        public int RndCounterCapStep => rndCounterCapStep;
        public int RndCraftBaseCost => rndCraftBaseCost;
        public int RndCraftCostStep => rndCraftCostStep;
        public int RndCraftCapStep => rndCraftCapStep;
        public int RndWeaponBaseCost => rndWeaponBaseCost;
        public int RndWeaponCostStep => rndWeaponCostStep;
        public int RndWeaponAtkStep => rndWeaponAtkStep;
        public int RndArmorBaseCost => rndArmorBaseCost;
        public int RndArmorCostStep => rndArmorCostStep;
        public int RndArmorDefStep => rndArmorDefStep;
        public int RndPotionBaseCost => rndPotionBaseCost;
        public int RndPotionCostStep => rndPotionCostStep;
        public int RndPotionHealStep => rndPotionHealStep;
        public double RndQualityPriceScale => rndQualityPriceScale;
        public int RndFuturesUnlockCost => rndFuturesUnlockCost;
        public double RndFuturesBaseMultiplier => rndFuturesBaseMultiplier;
        public int RndFuturesMultBaseCost => rndFuturesMultBaseCost;
        public int RndFuturesMultCostStep => rndFuturesMultCostStep;
        public double RndFuturesMultStep => rndFuturesMultStep;
        public int FuturesMinTerm => futuresMinTerm;
        public int FuturesMaxTerm => futuresMaxTerm;
        public double FuturesFeeRate => futuresFeeRate;
        public double FuturesExpectedM => futuresExpectedM;
        public double FuturesLevCapRatio => futuresLevCapRatio;
        public double FuturesRevVaultRatio => futuresRevVaultRatio;

#if UNITY_EDITOR
        void OnValidate()
        {
            WarnRows("materials", ItemIds.Materials, "원재료", materials, m => m == null ? (ItemId?)null : m.id);
            WarnRows("products", ItemIds.Products, "완제품", products, p => p == null ? (ItemId?)null : p.id);
        }

        // 필요한 품목마다 정확히 한 줄이 있는지, 엉뚱한 종류의 ItemId가 끼지 않았는지 본다.
        void WarnRows<T>(string listName, ItemId[] required, string kind, List<T> rows, Func<T, ItemId?> idOf)
        {
            var seen = new HashSet<ItemId>();
            foreach (var row in rows)
            {
                var id = idOf(row);
                if (!id.HasValue) continue;

                if (Array.IndexOf(required, id.Value) < 0)
                    Debug.LogWarning($"[BalanceTable] {listName}의 {id.Value}은(는) {kind}가 아니다.", this);
                else if (!seen.Add(id.Value))
                    Debug.LogWarning($"[BalanceTable] {listName}에 {id.Value} 행이 중복됐다.", this);
            }

            foreach (var id in required)
                if (!seen.Contains(id))
                    Debug.LogWarning($"[BalanceTable] {listName}에 {id} 행이 빠졌다. ({kind} 전종 필요)", this);
        }
#endif
    }
}
