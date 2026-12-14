using System;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 상단 상태 바(UX-005). 가로 3등분 세 칸 + 왼쪽 아래의 날짜 판.
    /// ① 창고: 아이콘 · '창고' + 'used / cap' · 용량 게이지(누르면 창고 탭) ② 던전: '던전 폭주까지 N일' · 던전 체력 게이지(수치 없음, 누르면 정보 탭)
    /// ③ 소지금: 소지금 + '수리비 n G'(소지금 &lt; 수리비면 빨강 + 칸 왼쪽 경고 아이콘).
    /// N은 오늘을 포함한 남은 날(<c>DaysLeft + 1</c>, 기한 마지막 날은 1일). 2일 이하면 캡션·일수 빨강, 1일이면 천천히 깜빡인다.
    /// <c>session.Shop</c>·<c>session.Day</c>·<c>session.Dungeon</c>만 읽는다.
    /// </summary>
    public sealed class TopStatusBar : MonoBehaviour
    {
        static readonly Color NormalName = UiType.LabelColor.dark;
        static readonly Color NormalValue = UiType.NumberColor.dark;
        static readonly Color WarningColor = UiColors.Warning;

        const float BlinkPeriod = 1.0f; // 초. 알파가 1 → 0.35 → 1로 한 번 오간다.
        const float BlinkMinAlpha = 0.35f;

        [Header("① 창고 칸")]
        [SerializeField] Button warehouseButton;
        [SerializeField] TMP_Text warehouseValue;
        [SerializeField] Image warehouseFill;
        [SerializeField] SkinImage warehouseFillSkin;

        [Header("② 던전 칸")]
        [SerializeField] Button dungeonButton;
        [SerializeField] TMP_Text dungeonText;
        [SerializeField] Image dungeonFill;

        [Header("③ 소지금 칸")]
        [SerializeField] TMP_Text goldValue;
        [SerializeField] TMP_Text repairValue;
        [SerializeField] GameObject goldWarningIcon;

        [SerializeField] TMP_Text dayLabel;

        bool blinking;

        /// <summary>창고 칸을 눌렀다(창고 탭으로). ShopOpsScreen이 구독한다.</summary>
        public event Action WarehouseTapped;
        /// <summary>던전 칸을 눌렀다(정보 탭으로; 던전 하위 탭은 2단계에서 붙는다).</summary>
        public event Action DungeonTapped;

        /// <summary>상단 바 전체(튜토리얼 하이라이트용).</summary>
        public RectTransform Rect => transform as RectTransform;

        /// <summary>소지금 구역(튜토리얼 하이라이트용). 값 글자의 부모 구역이다.</summary>
        public RectTransform GoldRect => goldValue != null ? goldValue.transform.parent as RectTransform : null;

        void Awake()
        {
            if (warehouseButton != null) warehouseButton.onClick.AddListener(() => WarehouseTapped?.Invoke());
            if (dungeonButton != null) dungeonButton.onClick.AddListener(() => DungeonTapped?.Invoke());
        }

        /// <summary>오늘을 포함한 폭주까지 남은 일수(기한 마지막 날 = 1).</summary>
        public static int RampageDays(DungeonView dungeon) => dungeon == null ? 0 : Math.Max(1, dungeon.DaysLeft + 1);

        /// <summary>'던전 폭주까지 ' + 'N일'(일수만 크게·굵게). 색은 호출하는 쪽이 글자 색으로 준다.</summary>
        public static string RampageCaption(int days) => "던전 폭주까지 <b>" + days + "일</b>";

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            var shop = session.Shop;

            bool warehouseWarning = shop.Warehouse.Overflow > 0 ||
                                    (shop.Warehouse.EffectiveCapacity > 0 && shop.Warehouse.Used * 10L >= shop.Warehouse.EffectiveCapacity * 9L);
            ApplyWarehouse(shop.Warehouse.Used, shop.Warehouse.EffectiveCapacity, warehouseWarning);

            long repair = shop.Warehouse.RepairCost;
            bool notEnough = shop.Gold < repair;
            if (goldValue != null) goldValue.text = UiText.GoldSpaced(shop.Gold);
            if (repairValue != null)
            {
                repairValue.text = "수리비 " + UiText.GoldSpaced(repair);
                repairValue.color = notEnough ? WarningColor : NormalName;
            }
            if (goldWarningIcon != null) goldWarningIcon.SetActive(notEnough);

            if (dayLabel != null) dayLabel.text = "DAY " + session.Day;
            ApplyDungeon(session.Dungeon);
        }

        void ApplyWarehouse(int used, int capacity, bool warning)
        {
            if (warehouseValue != null)
            {
                warehouseValue.text = used + " / " + capacity;
                warehouseValue.color = warning ? WarningColor : NormalValue;
            }
            if (warehouseFill != null)
            {
                warehouseFill.fillAmount = capacity > 0 ? Mathf.Clamp01(used / (float)capacity) : 0f;
                if (warehouseFillSkin != null) warehouseFillSkin.SetKey(warning ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
            }
        }

        // 던전 칸: 캡션·일수(2일 이하 빨강, 1일 깜빡임)와 체력 게이지(빨강 채움, 수치 없음).
        void ApplyDungeon(DungeonView dungeon)
        {
            if (dungeon == null) return;
            int days = RampageDays(dungeon);
            bool urgent = days <= 2;
            blinking = days <= 1;
            if (dungeonText != null)
            {
                dungeonText.text = RampageCaption(days);
                dungeonText.color = urgent ? WarningColor : NormalName;
                if (!blinking) SetAlpha(dungeonText, 1f);
            }
            if (dungeonFill != null) dungeonFill.fillAmount = Mathf.Clamp01(dungeon.HpRatio);
        }

        void Update()
        {
            if (!blinking || dungeonText == null) return;
            float t = Mathf.PingPong(Time.unscaledTime * 2f / BlinkPeriod, 1f);
            SetAlpha(dungeonText, Mathf.Lerp(BlinkMinAlpha, 1f, t));
        }

        static void SetAlpha(TMP_Text text, float alpha)
        {
            var c = text.color;
            c.a = alpha;
            text.color = c;
        }
    }
}
