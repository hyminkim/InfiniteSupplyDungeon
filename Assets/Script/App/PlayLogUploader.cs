using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using UnityEngine;
using UnityEngine.Networking;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 로컬 기록 파일을 Apps Script 웹 앱에 통째로 POST한다. 서버가 같은 sessionId 파일을 덮어쓰므로 다시 보내도 중복이 없다.
    /// <c>uploaded.txt</c>(줄: sessionId TAB 올린 바이트 수)에 성공 기록을 남겨, 파일이 더 커진 판만 다시 보낸다.
    /// 성공 = 전송 성공 + 응답 본문이 정확히 "ok"(Apps Script는 실패에도 HTTP 200을 준다). 실패는 조용히 넘기고 다음 기회에 다시 한다.
    /// </summary>
    public sealed class PlayLogUploader
    {
        readonly PlayLogConfig config;
        readonly string installId;
        bool busy;

        public PlayLogUploader(PlayLogConfig config, string installId)
        {
            this.config = config;
            this.installId = installId;
        }

        static string RecordPath => Path.Combine(FilePlayLogSink.Directory, "uploaded.txt");

        /// <summary>이 환경에서 업로드를 해도 되는지(설정·주소·플랫폼).</summary>
        public bool CanUpload
        {
            get
            {
                if (config == null || !config.uploadEnabled || string.IsNullOrEmpty(config.uploadUrl)) return false;
                if (Application.isEditor) return config.uploadInEditor;
                if (IsStandalone && !config.uploadOnStandalone) return false;
                return true;
            }
        }

        static bool IsStandalone =>
            Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.OSXPlayer ||
            Application.platform == RuntimePlatform.LinuxPlayer;

        public void UploadPending(MonoBehaviour host)
        {
            if (busy || host == null || !CanUpload) return;
            if (!host.isActiveAndEnabled) return; // 코루틴을 못 돌린다(종료 중 등).
            busy = true;
            host.StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            string[] files = null;
            var done = LoadRecord();
            try
            {
                if (Directory.Exists(FilePlayLogSink.Directory))
                    files = Directory.GetFiles(FilePlayLogSink.Directory, "*.jsonl");
            }
            catch (System.Exception e) { Debug.LogWarning($"[PlayLog] 기록 폴더 읽기 실패: {e.Message}"); }

            if (files != null)
            {
                foreach (var file in files)
                {
                    string sessionId = Path.GetFileNameWithoutExtension(file);
                    string text;
                    long length;
                    try
                    {
                        // 쓰는 중인 파일도 읽을 수 있게 공유 모드로 연다.
                        using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (var reader = new StreamReader(fs, new UTF8Encoding(false)))
                        {
                            length = fs.Length;
                            text = reader.ReadToEnd();
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning($"[PlayLog] {sessionId} 읽기 실패: {e.Message}");
                        continue;
                    }

                    if (length == 0) continue;
                    if (done.TryGetValue(sessionId, out long recorded) && length <= recorded) continue;

                    string json = new PlayLogJson()
                        .Str("token", config.token)
                        .Str("installId", installId)
                        .Str("sessionId", sessionId)
                        .Str("body", text)
                        .ToString();

                    using (var request = new UnityWebRequest(config.uploadUrl, UnityWebRequest.kHttpVerbPOST))
                    {
                        request.uploadHandler = new UploadHandlerRaw(new UTF8Encoding(false).GetBytes(json));
                        request.downloadHandler = new DownloadHandlerBuffer();
                        request.SetRequestHeader("Content-Type", "text/plain;charset=utf-8");
                        request.timeout = 20;
                        yield return request.SendWebRequest();

                        bool ok = request.result == UnityWebRequest.Result.Success
                                  && request.downloadHandler.text.Trim() == "ok";
                        if (ok)
                        {
                            done[sessionId] = length;
                            SaveRecord(done);
                        }
                        else
                        {
                            Debug.LogWarning($"[PlayLog] 업로드 실패({sessionId}): {request.result} {request.error} — 다음 기회에 다시 보낸다.");
                            break; // 네트워크가 막혔을 가능성이 크니 이번에는 그만둔다.
                        }
                    }
                }
            }
            busy = false;
        }

        static Dictionary<string, long> LoadRecord()
        {
            var map = new Dictionary<string, long>();
            try
            {
                if (!File.Exists(RecordPath)) return map;
                foreach (var line in File.ReadAllLines(RecordPath))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 2 && long.TryParse(parts[1], out long bytes)) map[parts[0]] = bytes;
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[PlayLog] uploaded.txt 읽기 실패: {e.Message}"); }
            return map;
        }

        static void SaveRecord(Dictionary<string, long> map)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var pair in map) sb.Append(pair.Key).Append('\t').Append(pair.Value).Append('\n');
                File.WriteAllText(RecordPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (System.Exception e) { Debug.LogWarning($"[PlayLog] uploaded.txt 쓰기 실패: {e.Message}"); }
        }
    }
}
