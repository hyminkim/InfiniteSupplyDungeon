# Final 아트 폴더

정식(공식) 아트를 넣는 곳입니다.

- 파일명은 `Assets/Art/Sample/...` 의 파일명과 **완전히 동일하게** 맞춥니다.
  예) `Assets/Art/Sample/UI/ui_card_bg.png` 를 교체하려면 `Assets/Art/Final/UI/ui_card_bg.png` 로 넣습니다.
- 하위 폴더 구성(`UI`, `Icons`, `Illustrations`, `Business`, `Combat`, `Title`, `Loading`)도 Sample 과 같습니다.
- UiSkin 은 슬롯마다 Final 스프라이트를 먼저 찾고, 없으면 Sample 스프라이트로 폴백합니다.
  그래서 일부만 교체해도 화면이 깨지지 않고, 교체한 만큼만 정식 아트로 바뀝니다.
- 9-slice 가 필요한 스프라이트(프레임/카드/버튼 등)는 임포트 후 Sprite Editor 에서 보더를 직접 지정하세요.
  Sample 쪽 권장 보더는 `Tools/ArtCrop/slices.json` 에, Final 보더는 `Tools/ArtCrop/slices_final.json` 에 있습니다 (Unity 순서: left, bottom, right, top).
- 각 하위 폴더의 `.gitkeep` 은 빈 폴더를 git 에 유지하기 위한 파일이며, Unity 는 점(.)으로 시작하는 파일을 무시합니다.
  파일을 넣은 뒤에는 지워도 됩니다.
- 레이어 일러스트는 `<이름>_back` / `_mid` / `_fore` 로 짓습니다(예: `illust_trade_back.png`). 가로 폭이 같은 캔버스로 만들고, `_mid` 는 없어도 되며, 뒤에서 앞 순서로 쌓입니다.
  아트를 추가한 뒤에는 `ISD/Art/Apply Import Settings` → `Rebuild Skins` 를 차례로 실행해야 게임에 반영됩니다.
- 프레임 애니메이션: 포즈는 `_a_1`, `_b_1`처럼 포즈 글자 + 프레임 번호, 한 포즈 안의 프레임은 `_1.._n`으로 짓습니다(예: `illust_info_clerk_b_1..3`, `illust_warehouse_cat_1..8`). 키 목록과 재생 방식(깜빡임/루프)은 코드(`SkinKeys`, 각 탭의 `IllustrationActors`)가 정합니다.
- 무대 위 레이어(`LayerAdjust.onStage`): 0번 레이어가 `coverStage` 배경일 때, 캐릭터·소품은 배경 위 한 점에 원래 픽셀 비율로 올라갑니다(크기 = 스프라이트 px × 배경 표시 배율). 그래서 캐릭터는 배경과 같은 해상도 규칙으로 따로 올려 주세요. 스크린 혼합이 필요한 레이어는 `screenBlend`로 지정합니다.
