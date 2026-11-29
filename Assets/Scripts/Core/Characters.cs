using System;

namespace LineDefense.Core
{
    /// <summary>플레이어 캐릭터 하나입니다. 캐릭터마다 스킬이 하나씩 있습니다.</summary>
    public sealed class CharacterDef
    {
        /// <summary>코드에서 구분하는 이름입니다.</summary>
        public string Id;
        /// <summary>직함입니다.</summary>
        public string Title;
        /// <summary>화면에 보이는 이름입니다.</summary>
        public string Name;
        public string SkillName;
        /// <summary>새 판에 쓸 스킬 상태를 만듭니다.</summary>
        public Func<CharacterSkill> CreateSkill;
    }

    /// <summary>
    /// 캐릭터 목록입니다. 캐릭터를 늘릴 때는 CharacterSkill을 상속한 스킬, Balance의 수치,
    /// 밸런스 시트 "캐릭터"의 행, 여기의 항목을 추가합니다.
    /// </summary>
    public static class Characters
    {
        /// <summary>대표 캐릭터인 기사단장입니다.</summary>
        public static readonly CharacterDef KnightCommander = new CharacterDef
        {
            Id = "knightCommander",
            Title = "기사단장",
            Name = "이영지 장군",
            SkillName = "기사단 출격",
            CreateSkill = () => new KnightSortieSkill(),
        };

        public static readonly CharacterDef[] All = { KnightCommander };
    }
}
