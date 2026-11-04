using System;
using System.IO;
using System.Text;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 플레이 기록 줄을 <c>persistentDataPath/playlogs/&lt;sessionId&gt;.jsonl</c>에 덧붙인다(UTF-8 BOM 없음, 줄바꿈 "\n").
    /// 파일 입출력 예외는 한 번만 경고로 남기고 삼킨다 — 기록이 게임을 깨뜨리면 안 된다.
    /// </summary>
    public sealed class FilePlayLogSink : IPlayLogSink, IDisposable
    {
        public static string Directory => Path.Combine(Application.persistentDataPath, "playlogs");

        readonly string path;
        StreamWriter writer;
        bool failed;

        public FilePlayLogSink(string sessionId)
        {
            path = Path.Combine(Directory, sessionId + ".jsonl");
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                    new UTF8Encoding(false)) { NewLine = "\n" };
            }
            catch (Exception e) { Fail(e); }
        }

        public void Append(string jsonLine)
        {
            if (writer == null) return;
            try { writer.Write(jsonLine); writer.Write('\n'); }
            catch (Exception e) { Fail(e); }
        }

        public void Flush()
        {
            if (writer == null) return;
            try { writer.Flush(); }
            catch (Exception e) { Fail(e); }
        }

        public void Dispose()
        {
            if (writer == null) return;
            try { writer.Flush(); writer.Dispose(); }
            catch (Exception e) { Fail(e); }
            writer = null;
        }

        void Fail(Exception e)
        {
            writer = null;
            if (failed) return;
            failed = true;
            Debug.LogWarning($"[PlayLog] 기록 파일 쓰기 실패, 이 판은 기록하지 않는다: {e.Message}");
        }
    }
}
