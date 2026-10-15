"""공식 아트(Docs/아트원본/official-art)를 Assets/Art/Final 로 옮긴다. 여러 번 돌려도 같은 결과(멱등).

실행: python -I Tools/ArtCrop/import_official.py
 - 레이어 일러스트/타이틀 배경은 리샘플링 없이 복사한다.
 - 아이템 아이콘은 알파 경계로 자르고 6% 여백을 둔 정사각형으로 256px 축소해 icon_/tile_ 로 저장한다.
"""
import shutil
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent.parent
SRC = ROOT / "Docs" / "아트원본" / "official-art"
FINAL = ROOT / "Assets" / "Art" / "Final"

LAYERS = [
    ("shopphase/TradeTab_Home_Back.png", "Illustrations/illust_trade_back.png"),
    ("shopphase/TradeTab_Middle.png", "Illustrations/illust_trade_mid.png"),
    ("shopphase/TradeTab_Foreground.png", "Illustrations/illust_trade_fore.png"),
    ("shopphase/CraftTab_Back.png", "Illustrations/illust_workshop_back.png"),
    ("shopphase/CraftTab_Middle.png", "Illustrations/illust_workshop_mid.png"),
    ("shopphase/CraftTab_Foreground.png", "Illustrations/illust_workshop_fore.png"),
    ("shopphase/AdventurersGuild_Rumor_Back.png", "Illustrations/illust_rumour_back.png"),
    ("shopphase/AdventurersGuild_Rumor_Foreground.png", "Illustrations/illust_rumour_fore.png"),
    # 폴더 이름은 loadingscene 이지만 내용은 타이틀 배경(산/마을/던전 문)이다.
    ("loadingscene/Loading_back.png", "Title/title_bg_back.png"),
    ("loadingscene/Loading_middle.png", "Title/title_bg_mid.png"),
    ("loadingscene/Loading_Foreground.png", "Title/title_bg_fore.png"),
]

ICONS = {
    "ItemIcon_Herbs": "Herb",
    "ItemIcon_IronOre": "IronOre",
    "ItemIcon_Leather": "Leather",
    "ItemIcon_LeatherArmor": "LeatherArmor",
    "ItemIcon_Meat": "Foodstuff",
    "ItemIcon_Potion": "Potion",
    "ItemIcon_PreservedFood": "Rations",
    "ItemIcon_Sword": "IronSword",
}
SKIPPED = ["ItemIcon_ManaStone"]
SIZE = 256
MARGIN = 0.06


def make_icon(path):
    img = Image.open(path).convert("RGBA")
    box = img.getchannel("A").getbbox()
    if box is None:
        raise SystemExit(f"완전히 투명한 이미지: {path}")
    img = img.crop(box)
    w, h = img.size
    side = max(w, h)
    side = round(side * (1 + 2 * MARGIN))
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.paste(img, ((side - w) // 2, (side - h) // 2))
    return canvas.resize((SIZE, SIZE), Image.LANCZOS)


def main():
    for rel_src, rel_dst in LAYERS:
        src, dst = SRC / rel_src, FINAL / rel_dst
        if not src.exists():
            raise SystemExit(f"원본 없음: {src}")
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
        with Image.open(dst) as im:
            print(f"copy  {rel_src} -> {rel_dst} {im.size}")

    icons = FINAL / "Icons"
    icons.mkdir(parents=True, exist_ok=True)
    for stem, item in ICONS.items():
        src = SRC / "shopphase" / (stem + ".png")
        if not src.exists():
            raise SystemExit(f"원본 없음: {src}")
        icon = make_icon(src)
        for prefix in ("icon_", "tile_"):
            out = icons / f"{prefix}{item}.png"
            icon.save(out, optimize=True)
            print(f"icon  {stem} -> Icons/{out.name}")
    for stem in SKIPPED:
        print(f"skip  {stem} (게임에 해당 아이템 없음)")


if __name__ == "__main__":
    main()
