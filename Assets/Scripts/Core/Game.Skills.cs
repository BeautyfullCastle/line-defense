namespace LineDefense.Core
{
    // 캐릭터 스킬
    public sealed partial class Game
    {
        /// <summary>이번 판의 캐릭터입니다. 바꾸면 다음 NewGame부터 적용됩니다.</summary>
        public CharacterDef Character = Characters.KnightCommander;

        /// <summary>이번 판의 캐릭터 스킬 상태입니다.</summary>
        public CharacterSkill Skill { get; private set; }

        public bool CanUseSkill => Phase != Phase.Reward && Phase != Phase.Over && Skill.Ready;

        /// <summary>지정한 위치에 스킬을 씁니다. 재사용 대기 중이거나 쓸 수 없는 단계면 false입니다.</summary>
        public bool UseSkill(Vec2 target)
        {
            if (!CanUseSkill)
            {
                return false;
            }

            Skill.Use(this, target);
            Emit(new GameEvent { Type = GameEventType.SkillUsed, From = target });
            return true;
        }

        internal void DamageBySkill(Monster monster, float damage)
        {
            monster.Hp -= damage;
            monster.HitFlash = .12f;
            Emit(new GameEvent { Type = GameEventType.SkillHit, From = monster.Position });
        }
    }
}
