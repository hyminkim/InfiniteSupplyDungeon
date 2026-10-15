namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 소문 원문의 자리표시자를 플레이어가 정한 이름으로 바꾼다(콘텐츠 기획서 §2).
    /// <c>{마을 이름}</c>과 <c>{가게 이름}</c>만 치환하고, 그 밖의 중괄호 표기는 건드리지 않는다. 같은 자리표시자가 여러 번 나와도 전부 바꾼다.
    /// 순수 함수 — 상태가 없다.
    /// </summary>
    public static class RumourTextFormatter
    {
        public const string VillagePlaceholder = "{마을 이름}";
        public const string ShopPlaceholder = "{가게 이름}";

        public static string Format(string template, string villageName, string shopName)
        {
            if (string.IsNullOrEmpty(template)) return template ?? "";

            // 한 번만 훑는다 — 치환된 이름 안에 자리표시자 모양이 있어도 다시 바뀌지 않는다.
            var sb = new System.Text.StringBuilder(template.Length);
            int i = 0;
            while (i < template.Length)
            {
                if (string.CompareOrdinal(template, i, VillagePlaceholder, 0, VillagePlaceholder.Length) == 0)
                {
                    sb.Append(villageName ?? "");
                    i += VillagePlaceholder.Length;
                }
                else if (string.CompareOrdinal(template, i, ShopPlaceholder, 0, ShopPlaceholder.Length) == 0)
                {
                    sb.Append(shopName ?? "");
                    i += ShopPlaceholder.Length;
                }
                else
                {
                    sb.Append(template[i]);
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}
