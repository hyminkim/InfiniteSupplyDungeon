using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// <see cref="GameSession"/>의 확정 명령을 전부 모아 두었다가, 정산에서 밤으로 넘어가는 순간(그날을 확정하는 순간)마다
    /// <see cref="Committed"/>로 그때까지의 <see cref="SaveGame"/>을 낸다. 밤 결과와 다음 날 아침은 그 전이에서 이미 정해지므로
    /// 이 시점에 저장하면 앱을 꺼도 결과를 물릴 수 없다(철인 모드).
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

        void OnAction(PlayAction action)
        {
            actions.Add(action);
            if (action.Kind == PlayActionKind.Continue && action.Phase == GamePhase.Settlement)
            {
                committedDay = action.Day;
                Committed?.Invoke(Current);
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
