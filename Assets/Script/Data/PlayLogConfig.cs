using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 플레이 기록 업로드 설정. 주소가 비어 있으면 기록만 로컬에 남기고 올리지 않는다.
    /// token은 Apps Script와 맞추는 값이다(비밀이 아니라 남용 방지용 자물쇠 수준).
    /// </summary>
    [CreateAssetMenu(fileName = "PlayLogConfig", menuName = "ISD/Play Log Config")]
    public sealed class PlayLogConfig : ScriptableObject
    {
        [Tooltip("Apps Script 웹 앱 URL. 비어 있으면 업로드하지 않는다.")]
        public string uploadUrl = "";
        public string token = "";
        public bool uploadEnabled = true;
        [Tooltip("PC(Windows/macOS/Linux) 빌드에서도 업로드할지. 꺼 두면 기록만 로컬에 남긴다.")]
        public bool uploadOnStandalone = false;
        [Tooltip("에디터에서도 업로드할지(테스트용).")]
        public bool uploadInEditor = false;
    }
}
