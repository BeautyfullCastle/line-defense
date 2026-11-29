using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    /// <summary>출격한 기사 한 명입니다.</summary>
    public sealed class Knight
    {
        public Vec2 Position;
        /// <summary>바라보는 방향(라디안)입니다.</summary>
        public float Angle;
        /// <summary>다음 공격까지 남은 시간(초)입니다.</summary>
        public float AttackLeft;
        /// <summary>달려드는 중인 몬스터입니다. 없으면 null입니다.</summary>
        public Monster Target;
    }

    /// <summary>
    /// 기사단장의 "기사단 출격"입니다. 지정한 원 안에 기사단이 나타나 정해진 시간 동안 싸웁니다.
    /// 기사는 원 안의 적에게 달려들고, 몸이 닿는 적 모두에게 공격 간격마다 피해를 줍니다. 원 밖으로는 나가지 않습니다.
    /// </summary>
    public sealed class KnightSortieSkill : CharacterSkill
    {
        // 시트 값이 잘못돼도 멈추거나 느려지지 않게 하는 한계
        private const int MaxKnights = 30;
        private const float MinAttackEvery = .05f;
        // 한 적에게 몰리지 않도록, 이미 다른 기사가 노리는 적은 이만큼 더 먼 것으로 봄
        private const float CrowdPenalty = 40f;

        private readonly List<Knight> _knights = new List<Knight>();

        public IReadOnlyList<Knight> Knights => _knights;

        public override float CooldownTime(Balance balance) => MathF.Max(0f, balance.KNIGHT_CD);
        public override float ActiveTime(Balance balance) => MathF.Max(0f, balance.KNIGHT_DURATION);
        public override float Radius(Balance balance) => MathF.Max(0f, balance.KNIGHT_RADIUS);

        protected override void OnDeploy(Game game)
        {
            _knights.Clear();
            int count = Math.Min(MaxKnights, Math.Max(0, Game.RoundToInt(game.Balance.KNIGHT_COUNT)));
            float spread = count > 1 ? Radius(game.Balance) * .4f : 0f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.PI * 2f / count - MathF.PI / 2f;
                _knights.Add(new Knight
                {
                    Position = Center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * spread,
                    Angle = angle,
                });
            }
        }

        protected override void OnStep(Game game, float dt)
        {
            foreach (var knight in _knights)
            {
                knight.Target = null;
            }

            foreach (var knight in _knights)
            {
                knight.Target = PickTarget(game, knight);
                if (knight.Target != null)
                {
                    Charge(game.Balance, knight, dt);
                }

                knight.AttackLeft = MathF.Max(0f, knight.AttackLeft - dt);
                if (knight.AttackLeft <= 0f && Strike(game, knight))
                {
                    knight.AttackLeft = MathF.Max(MinAttackEvery, game.Balance.KNIGHT_ATK_EVERY);
                }
            }
        }

        protected override void OnEnd() => _knights.Clear();

        // 아직 나타나는 중인 적은 요새처럼 노리지 않음
        private static bool Fightable(Monster monster) => monster.Hp > 0f && monster.Alpha > .5f;

        private Monster PickTarget(Game game, Knight knight)
        {
            float radius = Radius(game.Balance);
            Monster best = null;
            float bestScore = float.MaxValue;
            foreach (var monster in game.Monsters)
            {
                if (!Fightable(monster) || Vec2.Distance(Center, monster.Position) > radius)
                {
                    continue;
                }

                float score = Vec2.Distance(knight.Position, monster.Position);
                foreach (var other in _knights)
                {
                    if (other.Target == monster)
                    {
                        score += CrowdPenalty;
                    }
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = monster;
                }
            }

            return best;
        }

        private void Charge(Balance balance, Knight knight, float dt)
        {
            var toTarget = knight.Target.Position - knight.Position;
            float distance = toTarget.Length;
            if (distance <= 0f)
            {
                return;
            }

            var direction = toTarget / distance;
            knight.Angle = MathF.Atan2(direction.Y, direction.X);
            // 겹쳐 서지 않고 닿는 거리 안에서 멈춤
            float travel = MathF.Min(MathF.Max(0f, balance.KNIGHT_SPEED) * dt, distance - MathF.Max(0f, balance.KNIGHT_REACH) * .6f);
            if (travel <= 0f)
            {
                return;
            }

            var next = knight.Position + direction * travel;
            var fromCenter = next - Center;
            float radius = Radius(balance), offset = fromCenter.Length;
            knight.Position = offset > radius && offset > 0f ? Center + fromCenter * (radius / offset) : next;
        }

        // 닿는 적 모두를 침. 하나라도 맞았으면 true
        private static bool Strike(Game game, Knight knight)
        {
            bool hit = false;
            foreach (var monster in game.Monsters)
            {
                if (Fightable(monster) && Vec2.Distance(knight.Position, monster.Position) <= game.Balance.KNIGHT_REACH)
                {
                    game.DamageBySkill(monster, MathF.Max(0f, game.Balance.KNIGHT_DAMAGE));
                    hit = true;
                }
            }

            return hit;
        }
    }
}
