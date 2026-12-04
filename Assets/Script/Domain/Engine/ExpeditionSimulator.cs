using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>원정 한 턴의 기록(연출용 읽기 전용 부산물). 결과 판정에는 쓰이지 않는다.</summary>
    public readonly struct ExpeditionTurn
    {
        /// <summary>턴 번호(1부터).</summary>
        public readonly int Turn;
        /// <summary>턴 종료 기력. 0으로 자른다. 대성공 턴은 몬스터 턴 없이 이동 직후 기력이다.</summary>
        public readonly double Stamina;
        /// <summary>턴 종료 심도. 목표 초과분은 D_target으로 자른다.</summary>
        public readonly double Depth;
        /// <summary>이번 턴에 포션을 1병 이상 복용했는가.</summary>
        public readonly bool PotionUsed;

        public ExpeditionTurn(int turn, double stamina, double depth, bool potionUsed)
        {
            Turn = turn;
            Stamina = stamina;
            Depth = depth;
            PotionUsed = potionUsed;
        }
    }

    /// <summary>원정 시뮬레이션 결과(§5.8 출력).</summary>
    public readonly struct ExpeditionResult
    {
        public readonly OutcomeGrade Grade;
        /// <summary>x — 원정 종료 시 도달 심도(m).</summary>
        public readonly double Depth;
        /// <summary>D_target = 남은 던전 체력 × (1 + ε).</summary>
        public readonly double TargetDepth;
        /// <summary>p = min(1, x / D_target). 연출·게이지용.</summary>
        public readonly double Progress;
        /// <summary>던전 체력에 입힌 피해. 대성공이면 남은 체력 전부, 아니면 min(남은 체력, x / (1 + ε)).</summary>
        public readonly double HpDamage;
        /// <summary>종료 턴(1부터). 대성공은 돌파한 턴, 실패는 탈진한 턴, 성공은 T_max.</summary>
        public readonly int Turns;
        /// <summary>원정 중 복용한 포션 수. HeldPotion에서 이만큼 줄어든다(§5.8-2).</summary>
        public readonly int PotionsUsed;
        /// <summary>종료 시 기력 S(0 이상). 실패면 0.</summary>
        public readonly double FinalStamina;
        /// <summary>S_max = 100 × ⌊N⌋.</summary>
        public readonly double MaxStamina;
        /// <summary>S_0 — 포션 복용 전 시작 기력.</summary>
        public readonly double StartStamina;
        /// <summary>턴별 기록(연출용 읽기 전용). 어떤 결과 값에도 영향을 주지 않는다.</summary>
        public readonly IReadOnlyList<ExpeditionTurn> TurnLog;
        /// <summary>전투 노이즈 ε — 피로도 C와 목표 심도에 (1 + ε)가 곱해졌다. 0이면 노이즈 없음.</summary>
        public readonly double Noise;

        public ExpeditionResult(OutcomeGrade grade, double depth, double targetDepth, double progress, int turns,
            int potionsUsed, double finalStamina, double maxStamina, double startStamina, IReadOnlyList<ExpeditionTurn> turnLog, double noise = 0, double hpDamage = 0)
        {
            HpDamage = hpDamage;
            Noise = noise;
            Grade = grade;
            Depth = depth;
            TargetDepth = targetDepth;
            Progress = progress;
            Turns = turns;
            PotionsUsed = potionsUsed;
            FinalStamina = finalStamina;
            MaxStamina = maxStamina;
            StartStamina = startStamina;
            TurnLog = turnLog;
        }
    }

    /// <summary>
    /// ⑩ 야간 원정 진격(명세 v1.1 §5.8): 턴제 동역학 시뮬레이션. 이 모델 자체는 난수가 없다 — 전투 노이즈 ε는
    /// 호출자(EndDay)가 뽑아 인자로 넘기므로 같은 입력이면 항상 같은 결과다.
    ///
    /// 정의: S_max = 100 × ⌊N⌋, S_0 = S_max × (식량 충족률), v_max = ATK_total, D_target = 남은 던전 체력,
    /// C = S_max × 0.0475 × E^fatigue (= 4.75 × N × E^fatigue), ΔS_t = v_t × 3.75N/(3.75N + DEF_total) + C.
    /// 경제 개편: 전투 노이즈 ε가 있으면 C와 D_target이 둘 다 (1 + ε)배가 된다(같은 ε라 한 원정 안에서 일관된 "운").
    ///
    /// 턴 순서(판단: 명세는 한 턴 안의 순서를 글로 정하지 않아 아래로 해석했다):
    ///  1) 포션: S ≤ S_max − Heal이고 포션이 남았으면 S += Heal을 반복 복용한다(§5.8-2 "오버힐 없이 즉시 자동 순차 복용",
    ///     v_t가 복용 후의 S_t를 쓰도록 이동 전에 복용한다).
    ///  2) 이동: v_t = v_max × S_t / S_max, x += v_t.
    ///  3) x ≥ D_target이면 그 턴에 **대성공**으로 즉시 종료(보스방 도달, §5.8-3).
    ///  4) 기력 소모: S −= ΔS_t. S ≤ 0이면 **실패**(탈진, S를 0으로 두고 종료).
    ///  5) T_max 턴이 끝날 때까지 S &gt; 0이면 **성공**.
    /// 대성공 판정이 기력 소모보다 앞서므로, 돌파하는 턴의 기력이 바닥나도 대성공이다(심도에 이미 닿았다).
    /// 반올림·클램프(§5.8): S ≥ 0, p ≤ 1, N은 ⌊N⌋, 분모 S_max·D_target은 0 나누기 방지, 그 외 수치를 반올림하지 않는다.
    /// 정적 순수 계산이다 — 상태 클래스를 모른다.
    /// </summary>
    public static class ExpeditionSimulator
    {
        /// <summary>
        /// 원정을 시뮬레이션한다. remainingHp: 던전의 남은 체력(목표 심도의 기준 — 노르마 §1-6).
        /// population: N(내부에서 ⌊N⌋), atkTotal/defTotal: 총 공격력·방어력, foodRatio: 식량 충족률 = 구매한 식량 / N (0..1로 자름),
        /// heldPotion: 출발 시 보유 포션, eFatigue: 원정 피로도 효과 배율(<see cref="IEffectModifiers.Fatigue"/>),
        /// potionHeal: 포션 1병당 회복량(R&amp;D 포션 품질 연구 반영값; 생략하면 <c>p.PotionHeal</c>),
        /// noise: 전투 노이즈 ε(피로도와 목표 심도에 (1 + ε)를 곱한다, 생략하면 0). 체력 피해는 x / (1 + ε)로 되돌려 환산한다,
        /// lastTurnGrace: true면 마지막 턴 소모는 탈진 판정에서 제외(1일 차 기준선용), false면 명세 원문대로 마지막 턴도 S ≤ 0이면 실패.
        /// </summary>
        public static ExpeditionResult Simulate(SimulationParameters p, double remainingHp, double population, double atkTotal, double defTotal,
            double foodRatio, int heldPotion, double eFatigue = 1.0, int? potionHeal = null, double noise = 0, bool lastTurnGrace = true)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            int heal = potionHeal ?? p.PotionHeal;

            int n = EngineMath.PopulationFloor(population);
            double sMax = Math.Max(1e-9, p.StaminaPerAdventurer * n);
            double s = sMax * EngineMath.Clamp01(foodRatio);                 // S_0: 식량 결핍 시 지급 비율만큼 축소
            double vMax = Math.Max(0, atkTotal);
            double def = Math.Max(0, defTotal);
            double noiseFactor = 1.0 + noise;
            double hp = EngineMath.NonNegative(remainingHp);
            double target = Math.Max(1e-9, hp * noiseFactor);
            double c = sMax * p.EnvFatigueRate * EngineMath.NonNegative(eFatigue) * noiseFactor;
            double defBase = p.DefenseCoefPerPop * n;                          // n ≥ 1(PopulationFloor), 계수 > 0(Validate)이라 분모 > 0
            double drainRatio = defBase / (defBase + def);                      // 3.75N / (3.75N + DEF)
            int potions = Math.Max(0, heldPotion);
            int potionsUsed = 0;
            double x = 0;
            double s0 = s;
            // 판단: 체력 피해는 노이즈를 걷어낸 깊이 x / (1 + ε)다(목표가 (1 + ε)배로 부풀었으므로 같은 비율로 환산). 1 + ε ≤ 0이면 나눗셈을 피해 0으로 둔다.
            double Damage(double depth) => noiseFactor <= 0 ? 0 : Math.Min(hp, depth / noiseFactor);
            var log = new List<ExpeditionTurn>(p.MaxTurns);

            for (int turn = 1; turn <= p.MaxTurns; turn++)
            {
                bool potionThisTurn = false;
                // 1) 포션: 오버힐이 생기지 않는 동안 남은 포션을 즉시 순차 복용.
                while (potions > 0 && s <= sMax - heal)
                {
                    s += heal;
                    potions--;
                    potionsUsed++;
                    potionThisTurn = true;
                    if (heal <= 0) break; // 회복량 0이면 무한 루프 방지
                }

                // 2) 이동.
                double v = vMax * s / sMax;
                x += v;

                // 3) 대성공: 심도 돌파.
                if (x >= target)
                {
                    log.Add(new ExpeditionTurn(turn, s, Math.Min(x, target), potionThisTurn));
                    return new ExpeditionResult(OutcomeGrade.GreatSuccess, x, target, 1.0, turn, potionsUsed, s, sMax, s0, log.AsReadOnly(), noise, hp);
                }

                // 4) 기력 소모 → 탈진이면 실패.
                s -= v * drainRatio + c;
                log.Add(new ExpeditionTurn(turn, Math.Max(0, s), Math.Min(x, target), potionThisTurn));
                // 판단: 마지막 턴(T_max)의 소모를 탈진 판정에서 빼는 유예는 lastTurnGrace일 때만 적용한다. 호출자가 1일 차에만 켠다 —
                // 원래 명세 §5.8의 "1일 차 기준선(장비·포션 완비) = 목표 직전 성공"을 맞추려고 둔 유예다(구 수치에서는 엄격히 보면 S = -11.8로 실패).
                // 경제 개편 수치에서는 포션 20개 기준선이 유예 없이도 S ≈ 331로 성공한다; 유예는 포션이 적은 1일 차를 봐주는 역할만 남았다.
                // 2일 차부터는 명세 원문대로 마지막 턴도 S ≤ 0이면 실패다.
                if (s <= 0 && (!lastTurnGrace || turn < p.MaxTurns))
                    return new ExpeditionResult(OutcomeGrade.Fail, x, target, Math.Min(1.0, x / target), turn, potionsUsed, 0, sMax, s0, log.AsReadOnly(), noise, Damage(x));
            }

            // 5) T_max 턴을 S > 0으로 버텼다.
            return new ExpeditionResult(OutcomeGrade.Success, x, target, Math.Min(1.0, x / target), p.MaxTurns, potionsUsed, Math.Max(0, s), sMax, s0, log.AsReadOnly(), noise, Damage(x));
        }

        /// <summary>
        /// 장비 수와 구매 결과로 호출하는 편의 오버로드. ATK_total = 철검 수 × AtkPerSword, DEF_total = 갑옷 수 × DefPerArmor,
        /// 식량 충족률 = min(1, 보유 식량 / ⌊N⌋). 장비 수는 ⌊N⌋을 넘지 않는다고 호출자가 보장한다(수요가 N − 보유이므로 자연스럽다).
        /// atkPerSword / defPerArmor / potionHeal은 R&amp;D 품질 연구가 반영된 값이다(생략하면 <c>p</c>의 기본값).
        /// </summary>
        public static ExpeditionResult SimulateFromEquipment(SimulationParameters p, double remainingHp, double population, int equippedWeapon,
            int equippedArmor, int foodBought, int heldPotion, double eFatigue = 1.0,
            double? atkPerSword = null, double? defPerArmor = null, int? potionHeal = null, double noise = 0, bool lastTurnGrace = true)
        {
            int n = EngineMath.PopulationFloor(population);
            return Simulate(p, remainingHp, population, equippedWeapon * (atkPerSword ?? p.AtkPerSword), equippedArmor * (defPerArmor ?? p.DefPerArmor),
                Math.Min(1.0, (double)Math.Max(0, foodBought) / n), heldPotion, eFatigue, potionHeal, noise, lastTurnGrace);
        }
    }
}
