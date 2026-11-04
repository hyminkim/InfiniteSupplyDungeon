using System;
using System.Diagnostics;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 플레이 기록 수집의 App 쪽 진입점. GameBootstrap이 세션을 만든 직후 <see cref="Attach"/>를 부르면
    /// 동의한 경우에만 기록기·파일 출력·업로더를 붙인다(동의 없음/거부 = 파일도 전송도 없음).
    /// 업로드 시점: 새 날 시작(Night→ShopOps), 앱 시작(지난 판 재전송), 앱 일시정지. 종료 때는 기록만 마무리한다.
    /// </summary>
    public sealed class PlayLogService : MonoBehaviour
    {
        [SerializeField] PlayLogConfig config;

        GameSession session;
        PlayLogRecorder recorder;
        FilePlayLogSink sink;
        PlayLogUploader uploader;
        GamePhase lastPhase;
        bool ended;

        public void Attach(GameSession session, int seed, SimulationParameters parameters)
        {
            if (session == null || parameters == null || recorder != null) return;
            if (PlayerPrefs.GetInt(PlayLogKeys.Consent, PlayLogKeys.ConsentUnknown) != PlayLogKeys.ConsentGranted) return;

            try
            {
                string installId = PlayerPrefs.GetString(PlayLogKeys.InstallId, "");
                if (string.IsNullOrEmpty(installId))
                {
                    installId = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(PlayLogKeys.InstallId, installId);
                    PlayerPrefs.Save();
                }

                var random = new System.Random();
                string sessionId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + random.Next(0, 0x1000000).ToString("x6");

                var header = new PlayLogHeader
                {
                    InstallId = installId,
                    SessionId = sessionId,
                    Build = Application.version,
                    Platform = Application.platform.ToString(),
                    Seed = seed,
                    ParamsHash = PlayLogHeader.ComputeParamsHash(parameters),
                    StartedUtc = DateTime.UtcNow.ToString("o"),
                };

                var watch = Stopwatch.StartNew();
                sink = new FilePlayLogSink(sessionId);
                recorder = new PlayLogRecorder(session, header, sink, () => watch.ElapsedMilliseconds);
                uploader = new PlayLogUploader(config, installId);

                this.session = session;
                lastPhase = session.Phase;
                session.Changed += OnChanged;

                uploader.UploadPending(this); // 지난 판 재전송
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[PlayLog] 기록을 시작하지 못했다: {e.Message}");
            }
        }

        void OnChanged()
        {
            var phase = session.Phase;
            if (lastPhase == GamePhase.Night && phase == GamePhase.ShopOps)
            {
                sink?.Flush();
                uploader?.UploadPending(this);
            }
            lastPhase = phase;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || recorder == null) return;
            sink?.Flush();
            uploader?.UploadPending(this);
        }

        void OnApplicationQuit() => Finish();
        void OnDestroy() => Finish();

        void Finish()
        {
            if (ended) return;
            ended = true;
            if (session != null) session.Changed -= OnChanged;
            if (recorder == null) return;
            try
            {
                recorder.WriteEnd("quit");
                recorder.Dispose();
                sink?.Dispose();
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning($"[PlayLog] 마무리 실패: {e.Message}"); }
            recorder = null;
        }
    }
}
