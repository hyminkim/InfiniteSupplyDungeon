using System;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 하루를 이루는 5개 페이즈(①아침 ②오전 공시 ③영업 ④결산 ⑤밤)의 공통 계약.
    /// `GameManager`가 배열로 들고 순서대로 돌린다.
    ///
    /// App 계층 — 순수 C# 인터페이스. Domain/Data/Presentation을 조립하는 건 구현체의 몫이다.
    /// </summary>
    public interface IDayPhase
    {
        /// <summary>dayText에 표시할 페이즈 이름 (한국어: "아침", "오전 공시", "영업", "결산", "밤").</summary>
        string DisplayName { get; }

        void Enter(GameContext ctx);
        void Tick(float deltaTime);
        void Exit();

        /// <summary>"다음 페이즈로 넘어가도 좋다."</summary>
        event Action Completed;
    }

    /// <summary>
    /// 입력이 없는 연출 전용 페이즈의 공통 뼈대. durationProvider는 클릭을 받기 전 최소 노출 시간이고,
    /// advanceRequested가 주어지면 그 시간이 지난 뒤 이 델리게이트가 true를 돌려줄 때까지 기다렸다가
    /// <see cref="Completed"/>를 올린다. advanceRequested가 null이면 예전처럼 시간만으로 넘어간다(테스트가 이 경로를 쓴다).
    /// </summary>
    public abstract class StagingPhase : IDayPhase
    {
        protected GameContext Ctx { get; private set; }

        readonly Func<float> durationProvider; // GameManager의 인스펙터 값을 매번 읽는다(런타임 조절 가능)
        readonly Func<bool> advanceRequested; // 클릭 등 "다음" 입력 여부. null이면 시간만으로 넘어간다
        float elapsed;
        bool done;

        protected StagingPhase(Func<float> durationProvider, Func<bool> advanceRequested = null)
        {
            this.durationProvider = durationProvider ?? throw new ArgumentNullException(nameof(durationProvider));
            this.advanceRequested = advanceRequested;
        }

        public abstract string DisplayName { get; }

        public event Action Completed;

        public void Enter(GameContext ctx)
        {
            Ctx = ctx;
            elapsed = 0f;
            done = false;
            OnEnter();
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            if (elapsed < durationProvider()) return;          // 최소 노출 시간
            if (advanceRequested != null && !advanceRequested()) return; // 클릭 대기
            Complete();
        }

        public void Exit()
        {
            OnExit();
        }

        protected virtual void OnEnter() { }
        protected virtual void OnExit() { }

        /// <summary>
        /// `done` 가드가 필요한 이유: `Tick`은 지속 시간을 넘긴 뒤에도 매 프레임 계속 불릴 수
        /// 있다. 가드 없이 매번 `Completed`를 발행하면 `GameManager`가 그 프레임 동안 페이즈를
        /// 한 칸이 아니라 여러 칸 건너뛴다.
        /// </summary>
        protected void Complete()
        {
            if (done) return;
            done = true;
            Completed?.Invoke();
        }
    }
}
