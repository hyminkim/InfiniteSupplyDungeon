using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 씬 진입점. Data의 ScriptableObject를 Domain 값으로 바꿔 <see cref="GameSession"/>을 만들고, 씬에 있는 모든
    /// <see cref="ISessionView"/>에 <c>Bind</c>한다. Data와 Session을 둘 다 보는 유일한 자리다.
    ///
    /// <c>Start</c>에서 하는 이유: 모든 뷰의 <c>Awake</c>가 끝난 뒤에 바인딩해야 뷰가 초기화된 상태에서 첫 그리기를 한다.
    /// 필수 SO가 비어 있으면 에러를 남기고 스스로 꺼진다.
    ///
    /// App 계층 — Presentation은 이 클래스를 모른다(뷰는 ISessionView만 구현한다).
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] BalanceTable balance;
        [SerializeField] RecipeTable recipes;
        [Tooltip("사건·효과·소문 표(ContentTable). 비어 있으면 사건 없이 시작한다.")]
        [SerializeField] ContentTable content;

        [Tooltip("시뮬레이션 시드. 같은 시드면 같은 게임이 재현된다.")]
        [SerializeField] int seed = 20260911;
        [Tooltip("켜면 시작할 때마다 무작위 시드를 쓴다(시드는 로그에 남는다).")]
        [SerializeField] bool randomizeSeed = false;

        [Tooltip("플레이 기록 수집(선택). 비어 있으면 기록하지 않는다. 동의한 경우에만 동작한다.")]
        [SerializeField] PlayLogService playLog;

        SaveRecorder saveRecorder;
        bool gameOverHandled;
        readonly List<ISessionView> boundViews = new List<ISessionView>();

        /// <summary>지금 돌고 있는 세션. 개발 도구·검증용 읽기 전용 접근이다. Start 전이거나 꺼졌으면 null.</summary>
        public GameSession Session { get; private set; }

        void Start()
        {
            if (balance == null || recipes == null)
            {
                Debug.LogError("[GameBootstrap] balance / recipes 중 비어 있는 ScriptableObject가 있어 시작하지 않는다.", this);
                enabled = false;
                return;
            }

            var parameters = BalanceTableConverter.ToParameters(balance);
            var recipeBook = RecipeTableConverter.ToRecipeBook(recipes);
            string paramsHash = PlayLogHeader.ComputeParamsHash(parameters);

            // 이어하기: 타이틀이 요청했고 저장이 읽히면 그 시드로 세션을 만들어 명령을 다시 적용한다. 실패하면 깨진 파일을 치우고 새 게임으로 간다.
            bool cont = SaveSlot.ConsumeContinueRequest();
            SaveGame loaded = null;
            int useSeed = randomizeSeed ? System.Environment.TickCount : seed;
            if (cont && SaveStore.TryLoad(out var save))
            {
                if (save.ParamsHash != paramsHash)
                    Debug.LogWarning($"[GameBootstrap] 저장의 밸런스 지문({save.ParamsHash})이 지금({paramsHash})과 달라 복원이 어긋날 수 있다.", this);
                var restored = CreateSession(parameters, recipeBook, save.Seed);
                var result = SaveReplayer.Replay(restored, save);
                if (result.Ok)
                {
                    Session = restored;
                    useSeed = save.Seed;
                    loaded = save;
                }
                else
                {
                    Debug.LogError($"[GameBootstrap] 저장을 복원하지 못했다({result}). 파일을 따로 치우고 새 게임으로 시작한다.", this);
                    SaveStore.MoveAsideBroken();
                }
            }

            if (loaded == null)
            {
                SaveStore.Delete(); // 철인 모드: 새 게임은 이전 저장을 지운다.
                Session = CreateSession(parameters, recipeBook, useSeed);
            }

            // 저장 기록기는 재생이 끝난 뒤에 붙인다(재생 명령이 다시 쌓이지 않게). 플레이 기록기·뷰 바인딩보다 먼저.
            saveRecorder = new SaveRecorder(Session, useSeed, paramsHash, loaded?.Actions);
            saveRecorder.Committed += SaveStore.Write;
            SaveSlot.SaveNow = SaveNow;

            // 게임이 끝나면 저장을 지운다(끝난 판은 이어할 수 없다). 저장 기록기보다 나중에 구독해 같은 전이의 저장 쓰기 뒤에 돈다.
            Session.Changed += OnSessionChanged;

            if (playLog != null) playLog.Attach(Session, useSeed, parameters);

            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour is ISessionView view) boundViews.Add(view);

            foreach (var view in boundViews) view.Bind(Session);

            Debug.Log($"[GameBootstrap] seed {useSeed}, {boundViews.Count} view(s) bound");
        }

        // ContentTable → ContentTableConverter → EventDirector(⑤ 사건·소문 선정 + 효과 배율). 표가 비어 있으면 사건 없이 시작한다.
        GameSession CreateSession(SimulationParameters parameters, RecipeBook recipeBook, int useSeed)
        {
            EventDirector events = null;
            if (content != null)
            {
                var specs = ContentTableConverter.Convert(content);
                events = new EventDirector(specs.Events, specs.Effects, specs.Rumours, parameters);
            }
            else
            {
                Debug.LogWarning("[GameBootstrap] content(ContentTable)가 비어 있어 사건·소문 없이 시작한다.", this);
            }

            var simulation = new EconomySimulation(parameters, new System.Random(useSeed), recipeBook, null, events);
            return new GameSession(simulation, useSeed); // 같은 시드를 연출용 난수(손님 수)에도 쓴다. 시뮬레이션 난수와는 별개다.
        }

        // 게임 오버가 되는 전이에서 한 번만 저장을 지운다. (SaveRecorder도 그 밤에는 저장을 내지 않으므로 방어선이다.)
        void OnSessionChanged()
        {
            if (gameOverHandled || Session == null || !Session.IsGameOver) return;
            gameOverHandled = true;
            SaveStore.Delete();
        }

        // 옵션의 "저장하고 종료": 오늘 준비한 것까지 저장한다(영업을 열었으면 영업 직전까지).
        bool SaveNow()
        {
            if (saveRecorder == null || (Session != null && Session.IsGameOver)) return false; // 끝난 판은 저장하지 않는다.
            SaveStore.Write(saveRecorder.CurrentForQuit);
            return SaveStore.Exists();
        }

        void OnDestroy()
        {
            if (SaveSlot.SaveNow == (System.Func<bool>)SaveNow) SaveSlot.SaveNow = null;
            if (Session != null) Session.Changed -= OnSessionChanged;
            if (saveRecorder != null)
            {
                saveRecorder.Committed -= SaveStore.Write;
                saveRecorder.Dispose();
                saveRecorder = null;
            }
            foreach (var view in boundViews) view.Unbind();
            boundViews.Clear();
            Session = null;
        }
    }
}
