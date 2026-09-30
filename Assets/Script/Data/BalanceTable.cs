using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>재료 한 줄: 기준 매입가와 공급 비중 가중치. <see cref="SimulationParameters.BaseBuyPrice"/> · <c>SupplyRatioBaseWeight</c>의 한 칸이 된다.</summary>
    [Serializable]
    public class MaterialBalance
    {
        public ItemId id;
        [Tooltip("재료 기준 매입가(1 이상).")]
        public int baseBuyPrice;
        [Tooltip("공급 비중 가중치. w_i = 가중치 · (SupplyRatioFloor + U(0,1)). 기본 1.0 = 기획서.")]
        public double supplyWeight = 1.0;
    }

    /// <summary>완제품 한 줄: 기준 가치와 경쟁 상점 시작 진열 재고. <see cref="SimulationParameters.BaseValue"/> · <c>CompetitorInitialShelf</c>의 한 칸이 된다.</summary>
    [Serializable]
    public class ProductBalance
    {
        public ItemId id;
        [Tooltip("완제품 기준 가치(판매가의 기준, 1 이상).")]
        public int baseValue;
        [Tooltip("경쟁 상점의 시작 진열 재고. 밸런싱 손잡이(기획서 값 0). 현금은 움직이지 않는다(공짜 재고).")]
        public int competitorInitialShelf;
    }

    /// <summary>확장 곡선 한 줄: <see cref="ExpansionCurve"/>의 세 값. UnitCostAt = baseUnitCost + 용량 · growthPerHundredCapacity / 100.</summary>
    [Serializable]
    public class ExpansionCurveRow
    {
        [Tooltip("버튼 한 번이 사는 칸 수(1 이상).")]
        public int stepAmount;
        [Tooltip("용량 0일 때의 칸당 가격.")]
        public int baseUnitCost;
        [Tooltip("기존 용량 100당 칸당 가격에 더해지는 증가분.")]
        public int growthPerHundredCapacity;

        public ExpansionCurveRow() { }

        public ExpansionCurveRow(int stepAmount, int baseUnitCost, int growthPerHundredCapacity)
        {
            this.stepAmount = stepAmount;
            this.baseUnitCost = baseUnitCost;
            this.growthPerHundredCapacity = growthPerHundredCapacity;
        }
    }

    /// <summary>
    /// 경제 시뮬레이션 밸런스 상수 테이블 — <see cref="SimulationParameters"/>(Domain)의 ScriptableObject 거울.
    /// 스칼라 한 개당 필드 하나(이름 = 프로퍼티 이름의 camelCase, 자료형 동일)이고, 기본값은 <c>SimulationParameters</c>의
    /// 기본값과 같다(<c>ScriptableObject.CreateInstance</c>만 해도 전체 기본 내용이 나온다). 품목별 배열은 이름 붙은 행
    /// (<see cref="MaterialBalance"/> · <see cref="ProductBalance"/>)으로, 확장 곡선은 <see cref="ExpansionCurveRow"/>로 푼다.
    ///
    /// Data 계층 — Domain에는 이 SO 자체를 넘기지 않는다. App의 <c>BalanceTableConverter</c>가 <c>SimulationParameters</c>로
    /// 바꿔 주입하고, 값의 정합성 검증은 <c>SimulationParameters.Validate</c>(EconomySimulation 생성자)가 맡는다.
    /// 필드 ↔ 프로퍼티 짝은 App 테스트(BalanceTableConverterTests)가 리플렉션으로 지킨다.
    ///
    /// ⚠️ 값 대부분이 기획 미확정이다(프로젝트_개요 §11). 미확정 값은 <c>TODO(design)</c> 주석을 SimulationParameters와 같이 달았다.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceTable", menuName = "InfiniteSupplyDungeon/Balance Table")]
    public class BalanceTable : ScriptableObject
    {
        // ── 품목별 행 (§1) ───────────────────────────────────────
        // TODO(design) 가격/가치: 기획서 예시끼리 서로 모순이라 자리표. 레시피(투입량)와 CP는 기획서 값이다.
        [Header("품목별 행")]
        [Tooltip("재료 4종의 기준 매입가와 공급 비중 가중치. 재료마다 정확히 한 줄.")]
        [SerializeField] List<MaterialBalance> materials = new()
        {
            new MaterialBalance { id = ItemId.IronOre, baseBuyPrice = 10, supplyWeight = 1.0 },
            new MaterialBalance { id = ItemId.Leather, baseBuyPrice = 12, supplyWeight = 1.0 },
            new MaterialBalance { id = ItemId.Herb, baseBuyPrice = 8, supplyWeight = 1.0 },
            new MaterialBalance { id = ItemId.Foodstuff, baseBuyPrice = 5, supplyWeight = 1.0 },
        };

        // Step 4 밸런싱 제안값(2026-09-29). 경쟁 상점 시작 진열 — 기획서 값: 전부 0 — 이유: 경쟁 상점 진열대가 비어 시작해 1일차를 굶은 채 싸웠다.
        [Tooltip("완제품 4종의 기준 가치와 경쟁 상점 시작 진열 재고. 완제품마다 정확히 한 줄.")]
        [SerializeField] List<ProductBalance> products = new()
        {
            new ProductBalance { id = ItemId.IronSword, baseValue = 60, competitorInitialShelf = 0 },
            new ProductBalance { id = ItemId.LeatherArmor, baseValue = 90, competitorInitialShelf = 0 },
            new ProductBalance { id = ItemId.Potion, baseValue = 15, competitorInitialShelf = 0 },
            new ProductBalance { id = ItemId.Rations, baseValue = 8, competitorInitialShelf = 100 },
        };

        // ── 확장 비용 곡선 (§3.9) ────────────────────────────────
        // TODO(design) — 곡선 형태·값 모두 자리표(기획서에 없다). 곡선 모양의 스왑 지점은 ExpansionCurve.UnitCostAt 하나다.
        [Header("확장 비용 곡선")]
        [SerializeField] ExpansionCurveRow warehouseExpansion = new ExpansionCurveRow(10, 20, 20);
        [SerializeField] ExpansionCurveRow counterExpansion = new ExpansionCurveRow(5, 60, 60);
        [SerializeField] ExpansionCurveRow workshopExpansion = new ExpansionCurveRow(1, 150, 100);

        // ── 스칼라 상수 ──────────────────────────────────────────

        [Header("품목")]
        [Tooltip("철검 1개의 전투력(ATK). 기획서 §5.2.")]
        [SerializeField] double cpSword = 10;

        [Tooltip("가죽 갑옷 1개의 전투력(DEF). 기획서 §5.2.")]
        [SerializeField] double cpArmor = 15;

        [Tooltip("맨몸 1인의 전투력. 기획서 §5.2.")]
        [SerializeField] double cpBare = 5;

        [Header("던전")]
        [Tooltip("던전 위험도 재생 기본량.")]
        [SerializeField] double regenBase = 100;

        [Tooltip("던전 위험도 재생 지수.")]
        [SerializeField] double regenGamma = 2;

        // TODO(design) Q7
        [Tooltip("대성공한 밤의 위험도 감소율.")]
        [SerializeField] double reductionGreat = 0.20;

        [Tooltip("성공한 밤의 위험도 감소율.")]
        [SerializeField] double reductionSuccess = 0.10;

        // Step 4 밸런싱 제안값(2026-09-29). 기획서 값: 0 — 이유: 0이면 연패가 되돌릴 수 없다(인구·위험도 감소가 승리에서만 움직인다).
        [Tooltip("실패한 밤의 위험도 감소율. 밸런싱 손잡이(기획서 값 0).")]
        [SerializeField] double dangerReductionOnFail = 0.05;

        // TODO(design) 초기 시장의 R_cp ≈ 1이 되도록 잡은 값.
        [Tooltip("시작 위험도.")]
        [SerializeField] long initialDanger = 1600;

        // TODO(design) 기획서 예시 0.10은 100명을 못 먹여서 1.0으로 뒀다. Step 4에서 튜닝.
        [Tooltip("위험도 대비 하루 공급 가치 비율.")]
        [SerializeField] double supplyValueRate = 1.0;

        [Tooltip("대성공한 밤의 공급 배율.")]
        [SerializeField] double supplyMultGreat = 1.5;

        [Tooltip("성공한 밤의 공급 배율.")]
        [SerializeField] double supplyMultSuccess = 1.0;

        [Tooltip("실패한 밤의 공급 배율.")]
        [SerializeField] double supplyMultFail = 0.5;

        // TODO(design) 문서에 값이 없다. 재료 비중 w_i = floor + U(0,1)이 [0.5, 1.5]에 놓이도록 0.5.
        [Tooltip("재료 비중 w_i = 가중치 · (floor + U(0,1))의 floor.")]
        [SerializeField] double supplyRatioFloor = 0.5;

        [Header("길드 할당")]
        [Tooltip("길드가 경쟁 상점에 배정하는 물량 비율.")]
        [SerializeField] double competitorQuota = 0.5;

        [Header("전투력")]
        // TODO(design) 연구 레벨당 장비 전투력 증가율.
        [Tooltip("연구 1레벨당 장비 전투력 증가율.")]
        [SerializeField] double researchCpBonus = 0.20;

        [Tooltip("포션 보유 시 전투력 보너스 비율.")]
        [SerializeField] double potionBonusRate = 0.10;

        [Tooltip("식량이 없을 때의 전투력 감소율.")]
        [SerializeField] double rationPenalty = 0.5;

        // TODO(design) 초기 시장.
        [Tooltip("시작 모험가 인구.")]
        [SerializeField] int initialPopulation = 100;

        [Tooltip("시작 무기 보유 수(인구 이하).")]
        [SerializeField] int initialWeapons = 60;

        [Tooltip("시작 방어구 보유 수(인구 이하).")]
        [SerializeField] int initialArmors = 40;

        [Tooltip("모험가 전체의 시작 현금.")]
        [SerializeField] long initialAdventurerCash = 20000;

        [Header("전투 판정")]
        [Tooltip("실패 확률 식의 절편.")]
        [SerializeField] double failBase = 1.85;

        [Tooltip("실패 확률 식의 기울기.")]
        [SerializeField] double failSlope = 1.80;

        [Tooltip("실패 확률 하한.")]
        [SerializeField] double failMin = 0.05;

        [Tooltip("실패 확률 상한.")]
        [SerializeField] double failMax = 0.95;

        [Tooltip("대성공 확률 상한.")]
        [SerializeField] double greatCap = 0.40;

        [Tooltip("대성공 확률 기울기.")]
        [SerializeField] double greatSlope = 0.40;

        [Tooltip("습격 확률 절편.")]
        [SerializeField] double raidBase = 0.15;

        [Tooltip("습격 확률 기울기.")]
        [SerializeField] double raidSlope = 0.10;

        [Tooltip("습격 확률 상한.")]
        [SerializeField] double raidCap = 0.80;

        [Header("전투 후")]
        [Tooltip("전투 후 무기 파손율.")]
        [SerializeField] double weaponBreakRate = 0.05;

        [Tooltip("전투 후 방어구 파손율.")]
        [SerializeField] double armorBreakRate = 0.08;

        // TODO(design) 마석 금화.
        [Tooltip("마석 금화 기본량.")]
        [SerializeField] double baseGold = 2000;

        [Tooltip("마석 금화의 위험도 지수.")]
        [SerializeField] double goldExponent = 1.2;

        [Tooltip("대성공 시 금화 배율.")]
        [SerializeField] double goldMultGreat = 1.5;

        [Tooltip("성공 시 금화 배율.")]
        [SerializeField] double goldMultSuccess = 1.0;

        // TODO(design) 생활비(입장료·세금).
        [Tooltip("모험가 1인당 하루 생활비(입장료·세금).")]
        [SerializeField] int livingCostPerCapita = 3;

        // TODO(design) Q7: HP_dungeon = Danger.
        [Tooltip("대성공한 밤의 인구 성장률.")]
        [SerializeField] double populationRateGreat = 0.08;

        [Tooltip("성공한 밤의 인구 성장률.")]
        [SerializeField] double populationRateSuccess = 0.04;

        [Tooltip("인구 성장의 포화 계수(0보다 커야 한다).")]
        [SerializeField] double populationAlpha = 0.05;

        [Tooltip("실패한 밤의 인구 성장률. 밸런싱 손잡이(기획서 값 0).")]
        [SerializeField] double populationRateOnFail = 0;

        [Header("공시가")]
        // TODO(design) 탄력·클램프·완충.
        [Tooltip("가격 탄력.")]
        [SerializeField] double priceElasticity = 0.5;

        [Tooltip("기준가 대비 하한 배율.")]
        [SerializeField] double priceFloor = 0.5;

        [Tooltip("기준가 대비 상한 배율.")]
        [SerializeField] double priceCeiling = 2.0;

        [Tooltip("어제 가격과의 완충 비율(0..1).")]
        [SerializeField] double priceSmoothing = 0.5;

        // TODO(design) 연구 레벨당 완제품 가치 증가율.
        [Tooltip("연구 1레벨당 완제품 가치 증가율.")]
        [SerializeField] double researchValueBonus = 0.25;

        [Tooltip("권장 전투력 CP_opt = 위험도 · 이 값. 기획서 §5.2.")]
        [SerializeField] double cpOptMultiplier = 1.2;

        [Header("모험가 구매")]
        [Tooltip("모험가가 현금 중 쓰는 비율(0..1).")]
        [SerializeField] double spendPropensity = 0.4;

        // Step 4 밸런싱 제안값(2026-09-29). 기획서 값: 10000 — 이유: 고정 상한은 시장이 커지면 장비·물약 구매를 굶긴다(N≈1,400에서 현금 8M이 놀았다).
        // 상한을 사실상 없애면 V_effective = min(V_demand, 현금·α)가 현금을 따라간다. (기획서 값은 러너 `--preset spec`으로 재현.)
        [Tooltip("시장 규모 상한. 밸런싱 손잡이(기획서 값 10000).")]
        [SerializeField] double marketScale = 1_000_000_000;

        [Tooltip("모험가의 구매 유보 계수.")]
        [SerializeField] double reservationTheta = 0.5;

        [Tooltip("전투력이 CP_opt에 못 미칠 때의 장비 선호 지수(성능 중시).")]
        [SerializeField] double preferenceBetaLow = 1.5;

        [Tooltip("전투력이 CP_opt 이상일 때의 장비 선호 지수(가격 중시).")]
        [SerializeField] double preferenceBetaHigh = 0.5;

        [Header("경쟁 상점")]
        // TODO(design) 문서에 값이 없다. 플레이어 시작 골드와 같게 뒀다.
        [Tooltip("경쟁 상점 시작 현금.")]
        [SerializeField] long competitorInitialCash = 5000;

        // Step 4 밸런싱 제안값(2026-09-29). 기획서 값: 0 — 이유: 무제한 진열대가 60만 개까지 쌓여 검·갑옷 가격을 ~99%의 날 하한에 못 박았다.
        [Tooltip("경쟁 상점 진열대의 하루 감소율. 밸런싱 손잡이(기획서 값 0).")]
        [SerializeField] double competitorShelfDecayRate = 0.1;

        [Tooltip("모험가가 두 상점에 나눠 사는 몫의 진열 재고 지수 k. 밸런싱 손잡이.")]
        [SerializeField] double salesSplitOfferExponent = 1.0;

        [Header("플레이어 상점")]
        [Tooltip("창고가 파손됐을 때 남는 용량 비율(0..1).")]
        [SerializeField] double damagedWarehouseRate = 0.6;

        [Tooltip("습격 시 재고 손실 비율(0..1).")]
        [SerializeField] double raidLossRate = 0.30;

        // TODO(design)
        [Tooltip("창고 과적 중 확장 비용 배율.")]
        [SerializeField] double emergencyExpansionMultiplier = 1.5;

        [Tooltip("창고 수리 기본 비용.")]
        [SerializeField] long baseRepairFee = 200;

        // TODO(design) §5.3의 유지비 식이 깨져 있다(Q4).
        [Tooltip("하루 고정 유지비.")]
        [SerializeField] double baseUpkeep = 20;

        [Tooltip("칸당 하루 유지비.")]
        [SerializeField] double upkeepPerSlot = 0.5;

        // TODO(design) 초기 상점.
        [Tooltip("플레이어 시작 골드.")]
        [SerializeField] long initialPlayerGold = 5000;

        [Tooltip("시작 작업장 용량.")]
        [SerializeField] int initialCraftCapacity = 20;

        [Tooltip("시작 매대 용량.")]
        [SerializeField] int initialCounterCapacity = 30;

        [Tooltip("시작 창고 용량.")]
        [SerializeField] int initialWarehouseCapacity = 100;

        [Header("연구")]
        // TODO(design)
        [Tooltip("연구 기본 비용.")]
        [SerializeField] long researchBaseCost = 1000;

        [Header("소문")]
        // TODO(design)
        [Tooltip("정보원이 모호한 문구를 쓸 확률(0..1).")]
        [SerializeField] double ambiguityHighChance = 0.5;

        [Tooltip("공급 추이 판정 대역(±).")]
        [SerializeField] double supplyTrendBand = 0.15;

        [Tooltip("1인당 현금이 평균 가치의 이 배수 이상이면 넉넉함.")]
        [SerializeField] double cashRichMultiple = 3;

        [Tooltip("1인당 현금이 평균 가치의 이 배수 미만이면 쪼들림.")]
        [SerializeField] double cashPoorMultiple = 1;

        [Tooltip("전투력 부족률이 이 값을 넘으면 위협 토픽.")]
        [SerializeField] double threatDeficit = 0.2;

        [Header("이벤트")]
        // TODO(design) 이벤트 수치 전부 미확정.
        [Tooltip("하루 이벤트 발동 확률(만분율).")]
        [SerializeField] int eventDailyChancePerMyriad = 2000;

        [Tooltip("동시에 유지되는 이벤트 최대 수.")]
        [SerializeField] int maxConcurrentEvents = 2;

        [Tooltip("이벤트 충격 뒤 공급 배율 하한(%).")]
        [SerializeField] int eventSupplyFloorPercent = 20;

        [Tooltip("이벤트 충격 뒤 공급 배율 상한(%).")]
        [SerializeField] int eventSupplyCeilingPercent = 200;

        [Tooltip("이벤트 충격 뒤 수요 배율 하한(%).")]
        [SerializeField] int eventDemandFloorPercent = 20;

        [Tooltip("이벤트 충격 뒤 수요 배율 상한(%).")]
        [SerializeField] int eventDemandCeilingPercent = 200;

        [Tooltip("이벤트가 더할 수 있는 위험도 보너스 상한.")]
        [SerializeField] int eventRiskBonusCap = 5000;

        // ── 읽기 전용 접근자 (App 컨버터용) ──────────────────────

        public IReadOnlyList<MaterialBalance> Materials => materials;
        public IReadOnlyList<ProductBalance> Products => products;
        public ExpansionCurveRow WarehouseExpansion => warehouseExpansion;
        public ExpansionCurveRow CounterExpansion => counterExpansion;
        public ExpansionCurveRow WorkshopExpansion => workshopExpansion;

        // 품목
        public double CpSword => cpSword;
        public double CpArmor => cpArmor;
        public double CpBare => cpBare;

        // 던전
        public double RegenBase => regenBase;
        public double RegenGamma => regenGamma;
        public double ReductionGreat => reductionGreat;
        public double ReductionSuccess => reductionSuccess;
        public double DangerReductionOnFail => dangerReductionOnFail;
        public long InitialDanger => initialDanger;
        public double SupplyValueRate => supplyValueRate;
        public double SupplyMultGreat => supplyMultGreat;
        public double SupplyMultSuccess => supplyMultSuccess;
        public double SupplyMultFail => supplyMultFail;
        public double SupplyRatioFloor => supplyRatioFloor;

        // 길드 할당
        public double CompetitorQuota => competitorQuota;

        // 전투력
        public double ResearchCpBonus => researchCpBonus;
        public double PotionBonusRate => potionBonusRate;
        public double RationPenalty => rationPenalty;
        public int InitialPopulation => initialPopulation;
        public int InitialWeapons => initialWeapons;
        public int InitialArmors => initialArmors;
        public long InitialAdventurerCash => initialAdventurerCash;

        // 전투 판정
        public double FailBase => failBase;
        public double FailSlope => failSlope;
        public double FailMin => failMin;
        public double FailMax => failMax;
        public double GreatCap => greatCap;
        public double GreatSlope => greatSlope;
        public double RaidBase => raidBase;
        public double RaidSlope => raidSlope;
        public double RaidCap => raidCap;

        // 전투 후
        public double WeaponBreakRate => weaponBreakRate;
        public double ArmorBreakRate => armorBreakRate;
        public double BaseGold => baseGold;
        public double GoldExponent => goldExponent;
        public double GoldMultGreat => goldMultGreat;
        public double GoldMultSuccess => goldMultSuccess;
        public int LivingCostPerCapita => livingCostPerCapita;
        public double PopulationRateGreat => populationRateGreat;
        public double PopulationRateSuccess => populationRateSuccess;
        public double PopulationAlpha => populationAlpha;
        public double PopulationRateOnFail => populationRateOnFail;

        // 공시가
        public double PriceElasticity => priceElasticity;
        public double PriceFloor => priceFloor;
        public double PriceCeiling => priceCeiling;
        public double PriceSmoothing => priceSmoothing;
        public double ResearchValueBonus => researchValueBonus;
        public double CpOptMultiplier => cpOptMultiplier;

        // 모험가 구매
        public double SpendPropensity => spendPropensity;
        public double MarketScale => marketScale;
        public double ReservationTheta => reservationTheta;
        public double PreferenceBetaLow => preferenceBetaLow;
        public double PreferenceBetaHigh => preferenceBetaHigh;

        // 경쟁 상점
        public long CompetitorInitialCash => competitorInitialCash;
        public double CompetitorShelfDecayRate => competitorShelfDecayRate;
        public double SalesSplitOfferExponent => salesSplitOfferExponent;

        // 플레이어 상점
        public double DamagedWarehouseRate => damagedWarehouseRate;
        public double RaidLossRate => raidLossRate;
        public double EmergencyExpansionMultiplier => emergencyExpansionMultiplier;
        public long BaseRepairFee => baseRepairFee;
        public double BaseUpkeep => baseUpkeep;
        public double UpkeepPerSlot => upkeepPerSlot;
        public long InitialPlayerGold => initialPlayerGold;
        public int InitialCraftCapacity => initialCraftCapacity;
        public int InitialCounterCapacity => initialCounterCapacity;
        public int InitialWarehouseCapacity => initialWarehouseCapacity;

        // 연구
        public long ResearchBaseCost => researchBaseCost;

        // 소문
        public double AmbiguityHighChance => ambiguityHighChance;
        public double SupplyTrendBand => supplyTrendBand;
        public double CashRichMultiple => cashRichMultiple;
        public double CashPoorMultiple => cashPoorMultiple;
        public double ThreatDeficit => threatDeficit;

        // 이벤트
        public int EventDailyChancePerMyriad => eventDailyChancePerMyriad;
        public int MaxConcurrentEvents => maxConcurrentEvents;
        public int EventSupplyFloorPercent => eventSupplyFloorPercent;
        public int EventSupplyCeilingPercent => eventSupplyCeilingPercent;
        public int EventDemandFloorPercent => eventDemandFloorPercent;
        public int EventDemandCeilingPercent => eventDemandCeilingPercent;
        public int EventRiskBonusCap => eventRiskBonusCap;
#if UNITY_EDITOR
        void OnValidate()
        {
            WarnRows("materials", ItemIds.Materials, "재료", materials, m => m == null ? (ItemId?)null : m.id);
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
