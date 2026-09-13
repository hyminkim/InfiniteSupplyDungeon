using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 품목 표시 이름을 뽑아 주는 헬퍼. ItemTable이 비었거나 정의가 빠졌어도 화면이 빈칸이
    /// 되지 않게 enum 이름으로 폴백한다 — <see cref="ItemRowView.Bind"/>가 이미 하던 일을
    /// 여러 화면(공시 시세표·결산·소문 게시판)이 각자 복제하지 않도록 한 곳에 모았다.
    ///
    /// Presentation 계층 — Domain(ItemId)·Data(ItemTable)만 받는다.
    /// </summary>
    internal static class ItemLabels
    {
        /// <summary>
        /// table이 null이거나 정의가 없거나 displayName이 비면 id.ToString()으로 폴백한다.
        /// ItemTable.Get은 KeyNotFoundException을 던지므로 잡아서 처리한다 — 매일 도는
        /// 경로이므로 경고는 내지 않는다.
        /// </summary>
        public static string Of(ItemTable table, ItemId id)
        {
            if (table == null) return id.ToString();

            try
            {
                var definition = table.Get(id);
                return definition != null && !string.IsNullOrWhiteSpace(definition.displayName)
                    ? definition.displayName
                    : id.ToString();
            }
            catch (KeyNotFoundException)
            {
                return id.ToString();
            }
        }
    }
}
