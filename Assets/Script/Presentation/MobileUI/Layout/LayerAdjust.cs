using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 일러스트 레이어 한 장의 미세 조정값. 플레이 모드에서 인스펙터로 만져 보고 마음에 드는 값을 코드에 옮기려고 둔다.
    /// 캔버스 픽셀 대신 비율만 쓴다 — 9:16에서 맞춘 값이 4:5에서도 같은 모양으로 따라오게 하려는 것이다.
    /// </summary>
    [System.Serializable]
    public sealed class LayerAdjust
    {
        [Tooltip("맞춰진 레이어 크기에 곱하는 균등 배율(1 = 그대로). 기준 배율 S에 상대적이라 화면 비율과 무관하다.")]
        public float scale = 1f;

        [Tooltip("가로에만 추가로 곱하는 배율(1 = 그대로). scale과 곱해진다.")]
        public float scaleX = 1f;

        [Tooltip("부모(Layers 영역) 크기에 대한 비율 오프셋. x는 폭, y는 높이에 곱한다(+x = 오른쪽, +y = 위). 0.1 = 영역의 10%.")]
        public Vector2 offset;

        [Tooltip("true면 비율을 무시하고 레이어를 영역 전체(가로·세로)로 늘려 맞춘다(fitInside 전용). 모든 레이어에 켜면 서로 정확히 겹친다.")]
        public bool stretchToFill;

        [Tooltip("true면 비율을 유지한 채 영역(위쪽 topInset 제외) 가로·세로를 모두 덮도록 키우고(cover), 모든 레이어를 같은 크기·같은 위치에 둔다(fitInside 전용). 모든 레이어에 켜면 서로 정확히 겹치고 화면 비율이 바뀌어도 찌그러지지 않는다. 넘치는 세로 부분은 부모의 RectMask2D가 자른다.")]
        public bool coverStage;

        [Tooltip("coverStage용. 세로로 넘칠 때 아트의 어느 부분을 보일지. 0 = 아트 바닥이 영역 바닥에 맞는다, 1 = 윗부분을 맞춘다.")]
        [Range(0f, 1f)] public float stageFocusY = 0.5f;

        [Tooltip("true면 레이어를 영역 오른쪽 아래에 붙인다(앞 2장, fitInside 전용). 레이어 스프라이트 자체의 오른쪽·아래 변이 기준이다.")]
        public bool pinRight;

        [Tooltip("true면 레이어를 좌하단에 붙이고 불투명 내용의 왼쪽·아래 가장자리가 영역의 왼쪽·아래 가장자리에 닿게 한다(앞 2장, fitInside 전용).")]
        public bool pinBottomLeft;

        [Tooltip("pinBottomLeft용. 레이어 스프라이트 자체를 좌하단 기준 0..1로 본, 불투명 내용의 왼쪽(x)·아래(y) 가장자리 위치(알파 바운딩 박스에서 구한 값).")]
        public Vector2 contentMin;
    }
}
