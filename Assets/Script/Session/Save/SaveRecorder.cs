using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// <see cref="GameSession"/>의 확정 명령을 전부 모아 두었다가, 정산에서 밤으로 넘어가는 순간(그날을 확정하는 순간)마다
    /// <see cref="Committed"/>로 그때까지의 <see cref="SaveGame"/>을 낸다. 밤 결과와 다음 날 아침은 그 전이에서 이미 정해지므로
    /// 이 시점에 저장하면 앱을 꺼도 결과를 물릴 수 없다(철인 모드). 그 밤으로 게임이 끝났다면 저장하지 않는다.
    /// 불러온 판이면 <c>prior</c>에 재생한 명령을 넘겨 이어서 쌓는다. 재생이 끝난 뒤에 만들 것(재생 명령을 다시 기록하지 않도록).
    /// </summary>
    public sealed class SaveRecorder : IDisposable
    {
        readonly GameSession session;
        readonly int seed;
        readonly string paramsHash;
        readonly List<PlayAction> actions = new List<PlayAction>();
        int committedDay;
        bool disposed;

        /// <summary>하루가 확정될 때마다 한 번.</summary>
        public event Action<SaveGame> Committed;

        public SaveRecorder(GameSession session, int seed, string paramsHash, IEnumerable<PlayAction> prior = null)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.seed = seed;
            this.paramsHash = paramsHash ?? "";
            if (prior != null)
            {
                actions.AddRange(prior);
                foreach (var a in actions)
                    if (a.Kind == PlayActionKind.Continue && a.Phase == GamePhase.Settlement) committedDay = a.Day;
            }
            session.ActionApplied += OnAction;
        }

        /// <summary>지금까지 모은 명령으로 만든 저장(확정되지 않은 오늘 명령까지 포함한다).</summary>
        public SaveGame Current => new SaveGame(SaveGame.CurrentVersion, seed, paramsHash, committedDay, actions);

        /// <summary>
        /// "저장하고 종료"용 저장: 오늘 준비(매입·가공·진열 등)까지 담는다. 오늘 영업을 이미 열었으면 영업 개시부터는 빼서
        /// 불러오면 영업 직전 준비 화면으로 돌아간다(결과는 시드로 정해져 있어 다시 열어도 같다). 이미 확정된 날이면 <see cref="Current"/>와 같다.
        /// </summary>
        public SaveGame CurrentForQuit
        {
            get
            {
                int lastCommit = -1;
                for (int i = actions.Count - 1; i >= 0; i--)
                    if (actions[i].Kind == PlayActionKind.Continue && actions[i].Phase == GamePhase.Settlement) { lastCommit = i; break; }
                int end = actions.Count;
                for (int i = lastCommit + 1; i < actions.Count; i++)
                    if (actions[i].Kind == PlayActionKind.OpenBusiness) { end = i; break; }
                return new SaveGame(SaveGame.CurrentVersion, seed, paramsHash, committedDay, actions.GetRange(0, end));
            }
        }

        void OnAction(PlayAction action)
        {
            actions.Add(action);
            if (action.Kind == PlayActionKind.Continue && action.Phase == GamePhase.Settlement)
            {
                committedDay = action.Day;
                // 끝난 판(게임 오버)은 이어할 수 없다 — 저장을 내지 않는다(이전 저장은 App이 지운다).
                if (!session.IsGameOver) Committed?.Invoke(Current);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            session.ActionApplied -= OnAction;
        }
    }
}
