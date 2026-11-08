"""공식 아트(Docs/아트원본/official-art)를 Assets/Art/Final 로 옮긴다. 여러 번 돌려도 같은 결과(멱등).

실행: python -I Tools/ArtCrop/import_official.py
 - 레이어 일러스트/타이틀 배경은 리샘플링 없이 복사한다. 정보/거래/매대/창고 일러스트는 official-art-v2 에서 가져온다(손님은 CUSTOMER_SHADE 로 그라데이션을 굽는다).
 - 타이틀 로고는 흰 카드 배경과 테두리를 투명하게 따내 Title/title_logo.png 로 저장한다(numpy, scipy 필요).
 - 아이템 아이콘은 알파 경계로 자르고 6% 여백을 둔 정사각형으로 256px 축소해 icon_/tile_ 로 저장한다.
"""
import shutil
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent.parent
SRC = ROOT / "Docs" / "아트원본" / "official-art"
FINAL = ROOT / "Assets" / "Art" / "Final"

LAYERS = [
    ("shopphase/CraftTab_Back.png", "Illustrations/illust_workshop_back.png"),
    ("shopphase/CraftTab_Middle.png", "Illustrations/illust_workshop_mid.png"),
    ("shopphase/CraftTab_Foreground.png", "Illustrations/illust_workshop_fore.png"),
    ("shopphase/AdventurersGuild_Rumor_Back.png", "Illustrations/illust_rumour_back.png"),
    ("shopphase/AdventurersGuild_Rumor_Foreground.png", "Illustrations/illust_rumour_mid.png"),
    # 게시판 탭 전경(길드장 초상): 가공 없이 그대로 복사한다. 화면 오른쪽에 붙이는 건 LayeredIllustration(pinRight).
    ("shopphase/AdventurersGuild_Rumor_Character.png", "Illustrations/illust_rumour_fore.png"),
    # 로딩 화면 배경(산/마을/던전 문) 레이어.
    ("loadingscene/Loading_back.png", "Loading/loading_bg_back.png"),
    ("loadingscene/Loading_middle.png", "Loading/loading_bg_mid.png"),
    ("loadingscene/Loading_Foreground.png", "Loading/loading_bg_fore.png"),
    # 타이틀 화면 배경(산·던전 / 마을) 레이어. 앞 레이어는 위쪽이 투명하다.
    ("titlescene/Title_Back.png", "Title/title_bg_back.png"),
    ("titlescene/Title_Fore.png", "Title/title_bg_fore.png"),
]

TITLE_LOGO = ("titlescene/Title_Logo.png", "Title/title_logo.png")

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


def make_logo(path):
    """흰 카드(둥근 테두리 포함) 위에 그려진 로고에서 배경만 투명하게 따낸다.

    거의 흰색인 영역 중 가장자리에 닿은 것과 글자 속 구멍(12px 이상)을 배경으로 보고,
    남은 덩어리 중 이미지 거의 전체에 걸친 것(카드 테두리)도 버린 뒤 내용 경계로 자른다.
    """
    rgb = np.array(Image.open(path).convert("RGB"))
    white = rgb.min(axis=2) >= 235
    labels, count = ndimage.label(white)
    edge = set(labels[0, :]) | set(labels[-1, :]) | set(labels[:, 0]) | set(labels[:, -1])
    sizes = ndimage.sum(white, labels, range(count + 1))
    background = np.zeros(white.shape, bool)
    for i in range(1, count + 1):
        if i in edge or sizes[i] >= 12:
            background |= labels == i

    content = ~background
    parts, n = ndimage.label(content, structure=np.ones((3, 3)))
    height, width = content.shape
    for i, (rows, cols) in enumerate(ndimage.find_objects(parts), start=1):
        if cols.stop - cols.start > 0.9 * width or rows.stop - rows.start > 0.9 * height:
            content[parts == i] = False

    alpha = np.where(content, 255, 0).astype(np.uint8)
    img = Image.fromarray(np.dstack([rgb, alpha]), "RGBA")
    return img.crop(img.getchannel("A").getbbox())


SRC_V2 = ROOT / "Docs" / "아트원본" / "official-art-v2"
ILLUST = FINAL / "Illustrations"

# v2(11/1 데모 납품): 리샘플링 없이 복사한다. 원본 상대 경로 -> Illustrations 아래 파일 이름.
V2_COPIES = [
    ("Information/Information_Middle_1500.png", "illust_info_back.png"),
    ("Information/Information_Foreground_800.png", "illust_info_fore.png"),
    ("Information/Information_Character_Ver01_1_600.png", "illust_info_clerk_a_1.png"),
    ("Information/Information_Character_Ver01_2_600.png", "illust_info_clerk_a_2.png"),
    ("Information/Information_Character_Ver02_1_600.png", "illust_info_clerk_b_1.png"),
    ("Information/Information_Character_Ver02_2_600.png", "illust_info_clerk_b_2.png"),
    ("Information/Information_Character_Ver02_3_600.png", "illust_info_clerk_b_3.png"),
    ("MerchantGuild/MerchantGuild_Background_1500.png", "illust_trade_back.png"),
    ("MerchantGuild/MerchantGuild_Middle_1500.png", "illust_trade_light.png"),
    ("MerchantGuild/MerchantGuild_Charater_Ver01_01_810.png", "illust_trade_npc_1.png"),
    ("MerchantGuild/MerchantGuild_Charater_Ver02_01_810.png", "illust_trade_npc_2.png"),
    ("MerchantGuild/MerchantGuild_Charater_Ver03_01_810.png", "illust_trade_npc_3.png"),
    ("Shelf/Shelf.png", "illust_counter_back.png"),
    ("Warehouse/Warehouse_main_1500.png", "illust_warehouse_back.png"),
] + [
    (f"Warehouse/Tuxedo_Cat_Grooming/Tuxedo_Cat_Grooming_{i:02d}_v001.png", f"illust_warehouse_cat_{i}.png")
    for i in range(1, 9)
]

# 손님(뒷모습) 3장. 디자이너 안내: #B5B5B5 곱하기 60%, 위 흰색 -> 아래 회색 그라데이션. 비교하려면 False 로 두면 그대로 복사한다.
CUSTOMER_SHADE = False
SHADE_COLOR = 0xB5 / 255
SHADE_STRENGTH = 0.6
V2_CUSTOMERS = [
    ("Information/Customer/S01_Customer_02_750.png", "illust_info_customer_1.png"),
    ("Information/Customer/S01_Customer_03_750.png", "illust_info_customer_2.png"),
    ("Information/Customer/S01_Customer_04_750.png", "illust_info_customer_3.png"),
]


def shade_customer(src, dst):
    """행마다 곱하기: factor(y) = 1 - 0.6 * (1 - 0xB5/255) * t (t=0 위, 1 아래). RGB에만 적용, 알파 유지."""
    img = Image.open(src).convert("RGBA")
    arr = np.array(img).astype(np.float32)
    h = arr.shape[0]
    t = np.arange(h, dtype=np.float32) / max(1, h - 1)
    factor = 1.0 - SHADE_STRENGTH * (1.0 - SHADE_COLOR) * t
    arr[:, :, :3] *= factor[:, None, None]
    out = Image.fromarray(np.clip(arr + 0.5, 0, 255).astype(np.uint8), "RGBA")
    out.save(dst, optimize=True)
    return out.size


def import_v2():
    ILLUST.mkdir(parents=True, exist_ok=True)
    for rel_src, name in V2_COPIES:
        src = SRC_V2 / rel_src
        if not src.exists():
            raise SystemExit(f"원본 없음: {src}")
        shutil.copyfile(src, ILLUST / name)
        with Image.open(ILLUST / name) as im:
            print(f"copy  v2/{rel_src} -> {name} {im.size}")
    for rel_src, name in V2_CUSTOMERS:
        src = SRC_V2 / rel_src
        if not src.exists():
            raise SystemExit(f"원본 없음: {src}")
        if CUSTOMER_SHADE:
            size = shade_customer(src, ILLUST / name)
            print(f"shade v2/{rel_src} -> {name} {size}")
        else:
            shutil.copyfile(src, ILLUST / name)
            print(f"copy  v2/{rel_src} -> {name}")


def main():
    for rel_src, rel_dst in LAYERS:
        src, dst = SRC / rel_src, FINAL / rel_dst
        if not src.exists():
            raise SystemExit(f"원본 없음: {src}")
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
        with Image.open(dst) as im:
            print(f"copy  {rel_src} -> {rel_dst} {im.size}")

    import_v2()

    rel_src, rel_dst = TITLE_LOGO
    src, dst = SRC / rel_src, FINAL / rel_dst
    if not src.exists():
        raise SystemExit(f"원본 없음: {src}")
    dst.parent.mkdir(parents=True, exist_ok=True)
    logo = make_logo(src)
    logo.save(dst, optimize=True)
    print(f"logo  {rel_src} -> {rel_dst} {logo.size}")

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
