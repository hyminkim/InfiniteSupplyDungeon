namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// "오늘의 무작위" 고르기. (날짜, salt)에서 정수 해시로 [0, count) 값을 정한다 — 같은 날·같은 salt면 언제나 같은 값이라
    /// 탭을 오가거나 다시 그려도 바뀌지 않고, 다음 날이 되면 바뀐다. UnityEngine.Random이나 세션 RNG는 쓰지 않는다(세이브·재현에 영향 없음).
    /// 포즈·손님을 늘릴 때는 SkinKeys 배열 끝에 키만 덧붙이면 된다(개수는 호출하는 쪽이 배열 길이로 넘긴다).
    /// </summary>
    public static class DailyPick
    {
        public static int Index(int day, int salt, int count)
        {
            if (count <= 1) return 0;
            unchecked
            {
                // splitmix32 계열 믹스
                uint x = (uint)day * 0x9E3779B1u + (uint)salt * 0x85EBCA6Bu + 0x7F4A7C15u;
                x ^= x >> 16; x *= 0x7FEB352Du;
                x ^= x >> 15; x *= 0x846CA68Bu;
                x ^= x >> 16;
                return (int)(x % (uint)count);
            }
        }
    }
}
