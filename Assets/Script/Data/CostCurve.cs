using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 확장 비용 곡선(기획서 §6 성장 시스템). 값은 전부 `TODO(기획)` 임시값이다 — 프로젝트_개요
    /// §11의 "돈이 어디서 유입되는가"가 미결이라 확장 비용을 의미 있게 튜닝할 수 없다.
    /// 지금 확정된 것은 **가정 4(매대 확장이 창고보다 비싸다)** 뿐이고, 나머지 숫자는 크기
    /// 감각만 맞춘 자리표다.
    /// </summary>
    [CreateAssetMenu(fileName = "CostCurve", menuName = "InfiniteSupplyDungeon/Cost Curve")]
    public class CostCurve : ScriptableObject
    {
        [Header("창고 (TODO(기획) 임시값)")]
        [SerializeField] int storageStepAmount = 10;
        [SerializeField] int storageBaseUnitCost = 200;
        [SerializeField] int storageGrowthPerHundredCapacity = 500;

        [Header("매대 (TODO(기획) 임시값 — 가정 4: 창고보다 비싸야 한다)")]
        [SerializeField] int stallStepAmount = 5;
        [SerializeField] int stallBaseUnitCost = 600;
        [SerializeField] int stallGrowthPerHundredCapacity = 2000;

        [Header("공방 (TODO(기획) 임시값)")]
        [SerializeField] int workshopStepAmount = 1;
        [SerializeField] int workshopBaseUnitCost = 1500;
        [SerializeField] int workshopGrowthPerHundredCapacity = 2500;

        public int StorageStepAmount => storageStepAmount;
        public int StorageBaseUnitCost => storageBaseUnitCost;
        public int StorageGrowthPerHundredCapacity => storageGrowthPerHundredCapacity;

        public int StallStepAmount => stallStepAmount;
        public int StallBaseUnitCost => stallBaseUnitCost;
        public int StallGrowthPerHundredCapacity => stallGrowthPerHundredCapacity;

        public int WorkshopStepAmount => workshopStepAmount;
        public int WorkshopBaseUnitCost => workshopBaseUnitCost;
        public int WorkshopGrowthPerHundredCapacity => workshopGrowthPerHundredCapacity;

#if UNITY_EDITOR
        void OnValidate()
        {
            CheckCurve(storageStepAmount, storageBaseUnitCost, storageGrowthPerHundredCapacity, "storage");
            CheckCurve(stallStepAmount, stallBaseUnitCost, stallGrowthPerHundredCapacity, "stall");
            CheckCurve(workshopStepAmount, workshopBaseUnitCost, workshopGrowthPerHundredCapacity, "workshop");

            // 매대 확장이 창고보다 싸지면 가정 4가 조용히 뒤집힌다 — 여기서 미리 잡는다.
            if (stallBaseUnitCost <= storageBaseUnitCost)
                Debug.LogWarning("[CostCurve] stallBaseUnitCost가 storageBaseUnitCost보다 커야 한다(가정 4).", this);
        }

        void CheckCurve(int stepAmount, int baseUnitCost, int growthPerHundredCapacity, string zoneName)
        {
            if (stepAmount <= 0) Debug.LogWarning($"[CostCurve] {zoneName}StepAmount는 1 이상이어야 한다.", this);
            if (baseUnitCost < 0) Debug.LogWarning($"[CostCurve] {zoneName}BaseUnitCost는 음수일 수 없다.", this);
            if (growthPerHundredCapacity < 0) Debug.LogWarning($"[CostCurve] {zoneName}GrowthPerHundredCapacity는 음수일 수 없다.", this);
        }
#endif
    }
}
