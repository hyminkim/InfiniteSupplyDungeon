using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 시장·모험가 상태(명세 v1.1 §4.3.3): 모험가 인구 N, 모험가 총 보유 자금 MarketCash, 보유 장비·포션·식량.
    /// 상태만 들고 작은 보호 메서드로만 바꾼다 — 구매 수요·정산·원정 공식은 <see cref="MarketClearing"/>,
    /// <see cref="ExpeditionSimulator"/>, <see cref="PostExpedition"/>이 계산하고 이 클래스는 결과를 받아 적는다.
    ///
    /// 인구 N은 0.5 단위로 늘 수 있는 실수라 세는 곳에서는 <see cref="Count"/>(= max(1, ⌊N⌋), §4.3.3·§6)를 쓴다.
    /// 자금·장비·포션은 어떤 연산으로도 0 미만이 될 수 없다(§6).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class AdventurerMarket
    {
        /// <summary>AdventurerPopulation N — 0.5 단위 실수. 세는 용도는 <see cref="Count"/>.</summary>
        public double Population { get; private set; }

        /// <summary>MarketCash — 모험가 총 보유 자금(초기 10,000 G).</summary>
        public long Cash { get; private set; }

        /// <summary>EquippedWeapon — 착용 중인 철검 수.</summary>
        public int EquippedWeapons { get; private set; }

        /// <summary>EquippedArmor — 착용 중인 가죽 갑옷 수.</summary>
        public int EquippedArmors { get; private set; }

        /// <summary>HeldPotion — 보유 포션 수.</summary>
        public int HeldPotion { get; private set; }

        /// <summary>HeldRations — 보유 식량 수. 구매분이 쌓이고 밤에 인구 수만큼 소모된다.</summary>
        public int HeldRations { get; private set; }

        /// <summary>사용 형태의 모험가 수 max(1, ⌊N⌋).</summary>
        public int Count => EngineMath.PopulationFloor(Population);

        public AdventurerMarket(SimulationParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Population = Math.Max(1, parameters.InitialPopulation);
            Cash = parameters.InitialMarketCash;
        }

        /// <summary>수입(길드·플레이어의 원재료 매입 대금). 음수는 넣을 수 없다.</summary>
        public void Earn(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 넣을 수 없다.");
            Cash += amount;
        }

        /// <summary>지출(완제품 구매 대금). 가진 자금보다 많이 쓸 수 없다.</summary>
        public void Spend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 쓸 수 없다.");
            if (amount > Cash) throw new InvalidOperationException($"모험가 자금 {Cash}G보다 많이 쓸 수 없다({amount}G).");
            Cash -= amount;
        }

        /// <summary>⑦ 구매한 철검·갑옷이 착용 장비로 늘어난다.</summary>
        public void AddEquipment(int weapons, int armors)
        {
            if (weapons < 0) throw new ArgumentOutOfRangeException(nameof(weapons));
            if (armors < 0) throw new ArgumentOutOfRangeException(nameof(armors));
            EquippedWeapons += weapons;
            EquippedArmors += armors;
        }

        /// <summary>⑦ 구매한 포션이 보유 포션으로 늘어난다.</summary>
        public void AddPotions(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            HeldPotion += count;
        }

        /// <summary>⑦ 구매한 식량이 보유 식량으로 늘어난다.</summary>
        public void AddRations(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            HeldRations += count;
        }

        /// <summary>⑩ 원정으로 소모한 식량이 보유 식량에서 빠진다.</summary>
        public void UseRations(int count)
        {
            if (count < 0 || count > HeldRations) throw new ArgumentOutOfRangeException(nameof(count), count, $"보유 식량 {HeldRations}개.");
            HeldRations -= count;
        }

        /// <summary>⑪ 파손된 장비가 착용 장비에서 빠진다. 가진 것보다 많이 깨질 수 없다.</summary>
        public void Break(int weapons, int armors)
        {
            if (weapons < 0 || weapons > EquippedWeapons) throw new ArgumentOutOfRangeException(nameof(weapons), weapons, $"착용 철검 {EquippedWeapons}개.");
            if (armors < 0 || armors > EquippedArmors) throw new ArgumentOutOfRangeException(nameof(armors), armors, $"착용 갑옷 {EquippedArmors}벌.");
            EquippedWeapons -= weapons;
            EquippedArmors -= armors;
        }

        /// <summary>⑩ 원정 중 복용한 포션이 보유 포션에서 빠진다.</summary>
        public void UsePotions(int count)
        {
            if (count < 0 || count > HeldPotion) throw new ArgumentOutOfRangeException(nameof(count), count, $"보유 포션 {HeldPotion}병.");
            HeldPotion -= count;
        }

        /// <summary>⑪ 인구 갱신. N은 1 미만이 될 수 없고(§6) 이탈은 없으므로(§5.9-4) 줄지도 않는다.</summary>
        public void SetPopulation(double next)
        {
            if (double.IsNaN(next) || double.IsInfinity(next) || next < 1.0)
                throw new ArgumentOutOfRangeException(nameof(next), next, "인구는 1 이상이어야 한다.");
            if (next < Population)
                throw new ArgumentOutOfRangeException(nameof(next), next, $"인구는 줄지 않는다(현재 {Population}).");
            Population = next;
        }
    }
}
