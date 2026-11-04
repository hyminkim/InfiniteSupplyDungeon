using System;
using System.IO;
using System.Text;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner
{
    /// <summary>플레이 기록을 파일에 줄 단위로 쓴다(UTF-8 BOM 없음, 개행 \n). --record-log가 쓴다.</summary>
    public sealed class FilePlayLogSink : IPlayLogSink, IDisposable
    {
        readonly StreamWriter writer;

        public FilePlayLogSink(string path)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            writer = new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" };
        }

        public void Append(string jsonLine) => writer.WriteLine(jsonLine);
        public void Flush() => writer.Flush();
        public void Dispose() => writer.Dispose();
    }
}
