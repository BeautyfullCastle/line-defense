namespace LineDefense.Core
{
    /// <summary>
    /// 캐릭터가 쓰는 스킬 하나입니다. 재사용 대기와 지속 시간은 여기서 재고, 스킬마다 다른 동작은 파생 클래스가 만듭니다.
    /// 수치는 쓸 때마다 밸런스에서 읽습니다. 상태를 가지므로 판마다 새로 만듭니다.
    /// </summary>
    public abstract class CharacterSkill
    {
        /// <summary>다시 쓸 수 있을 때까지 남은 시간(초)입니다. 스킬을 쓴 순간부터 줄어듭니다.</summary>
        public float CooldownLeft { get; private set; }

        /// <summary>스킬 효과가 끝날 때까지 남은 시간(초)입니다.</summary>
        public float ActiveLeft { get; private set; }

        /// <summary>마지막으로 지정한 위치입니다.</summary>
        public Vec2 Center { get; private set; }

        public bool Active => ActiveLeft > 0f;
        public bool Ready => CooldownLeft <= 0f;

        public abstract float CooldownTime(Balance balance);
        public abstract float ActiveTime(Balance balance);
        public abstract float Radius(Balance balance);

        internal void Use(Game game, Vec2 target)
        {
            Center = target;
            CooldownLeft = CooldownTime(game.Balance);
            ActiveLeft = ActiveTime(game.Balance);
            OnDeploy(game);
        }

        internal void Step(Game game, float dt)
        {
            CooldownLeft = System.MathF.Max(0f, CooldownLeft - dt);
            if (ActiveLeft <= 0f)
            {
                return;
            }

            OnStep(game, dt);
            ActiveLeft -= dt;
            if (ActiveLeft <= 0f)
            {
                ActiveLeft = 0f;
                OnEnd();
            }
        }

        /// <summary>재사용 대기를 없앱니다. 치트와 테스트용입니다.</summary>
        public void ResetCooldown() => CooldownLeft = 0f;

        protected abstract void OnDeploy(Game game);
        protected abstract void OnStep(Game game, float dt);
        protected abstract void OnEnd();
    }
}
