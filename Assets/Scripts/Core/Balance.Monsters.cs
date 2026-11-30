namespace LineDefense.Core
{
    /// <summary>침투로 종류 하나에서 나오는 몬스터의 수치입니다.</summary>
    public readonly struct MonsterStats
    {
        /// <summary>그 침투로가 처음 몬스터를 내는 웨이브의 수량과, 그 뒤 웨이브마다 느는 수량입니다.</summary>
        public readonly float Count, CountGrow;
        public readonly float Health, HealthGrow, Speed, SpeedGrow, SpeedRandom, Attack, Gold, Size;

        /// <summary>이 종류가 나온 뒤 다음 몬스터가 나올 때까지 기다리는 시간(초)입니다. 침투로 수에 따른 단축 전 값입니다.</summary>
        public readonly float SpawnGap;

        public MonsterStats(float count, float countGrow, float health, float healthGrow, float speed, float speedGrow, float speedRandom, float attack, float gold, float size, float spawnGap)
        {
            Count = count;
            CountGrow = countGrow;
            Health = health;
            HealthGrow = healthGrow;
            Speed = speed;
            SpeedGrow = speedGrow;
            SpeedRandom = speedRandom;
            Attack = attack;
            Gold = gold;
            Size = size;
            SpawnGap = spawnGap;
        }
    }

    /// <summary>침투로 종류의 개수와 이름 규칙입니다. 종류 번호는 코드에서 0부터, 시트에서 1부터 셉니다.</summary>
    public static class PortalTypes
    {
        public const int Count = 3;

        /// <summary>종류를 따로 정할 수 있는 침투로 순번의 수입니다.</summary>
        public const int SlotCount = 10;

        /// <summary>상수 이름과 시트 이름에 쓰는 글자입니다.</summary>
        public static string Letter(int type) => ((char)('A' + type)).ToString();

        /// <summary>침투로 순번(0부터)의 종류를 담은 상수 이름입니다.</summary>
        public static string SlotKey(int slot) => "PORTAL_" + (slot + 1) + "_TYPE";
    }

    public sealed partial class Balance
    {
        // 침투로 순번별 종류. 1 = A, 2 = B, 3 = C
        public float PORTAL_1_TYPE = 1f, PORTAL_2_TYPE = 2f, PORTAL_3_TYPE = 3f, PORTAL_4_TYPE = 1f, PORTAL_5_TYPE = 2f;
        public float PORTAL_6_TYPE = 3f, PORTAL_7_TYPE = 1f, PORTAL_8_TYPE = 2f, PORTAL_9_TYPE = 3f, PORTAL_10_TYPE = 1f;

        // 종류별 몬스터. A 일반
        public float MOB_A_COUNT = 3f, MOB_A_COUNT_GROW = 2f, MOB_A_HP = 200f, MOB_A_HP_GROW = 50f, MOB_A_SPD = 16f;
        public float MOB_A_SPD_GROW = .9f, MOB_A_SPD_RND = 5f, MOB_A_ATK = .9f, MOB_A_GOLD = 2f, MOB_A_SIZE = 1f, MOB_A_GAP = .9f;
        // B 빠른
        public float MOB_B_COUNT = 3f, MOB_B_COUNT_GROW = 2f, MOB_B_HP = 100f, MOB_B_HP_GROW = 24f, MOB_B_SPD = 20f;
        public float MOB_B_SPD_GROW = 1.2f, MOB_B_SPD_RND = 6f, MOB_B_ATK = .6f, MOB_B_GOLD = 2f, MOB_B_SIZE = .8f, MOB_B_GAP = .9f;
        // C 튼튼
        public float MOB_C_COUNT = 2f, MOB_C_COUNT_GROW = 1f, MOB_C_HP = 400f, MOB_C_HP_GROW = 90f, MOB_C_SPD = 9f;
        public float MOB_C_SPD_GROW = .6f, MOB_C_SPD_RND = 3f, MOB_C_ATK = 1.8f, MOB_C_GOLD = 4f, MOB_C_SIZE = 1.35f, MOB_C_GAP = .9f;

        /// <summary>시트의 종류 이름입니다. 항목을 바꿀 때는 배열을 새로 만듭니다(Clone이 배열을 함께 씁니다).</summary>
        public string[] MonsterNames = { "일반", "빠른", "튼튼" };

        /// <summary>"A 일반"처럼 글자와 이름을 붙인 표시 이름입니다.</summary>
        public string PortalTypeName(int type) => PortalTypes.Letter(type) + " " + MonsterNames[type];

        /// <summary>침투로 순번(0부터)의 종류(0부터)입니다. 정한 순번을 넘으면 마지막 순번의 종류를 씁니다.</summary>
        public int PortalType(int slot)
        {
            TryGet(PortalTypes.SlotKey(System.Math.Clamp(slot, 0, PortalTypes.SlotCount - 1)), out float value);
            return System.Math.Clamp(Game.RoundToInt(value) - 1, 0, PortalTypes.Count - 1);
        }

        /// <summary>종류(0부터)의 몬스터 수치입니다.</summary>
        public MonsterStats Monster(int type)
        {
            switch (type)
            {
                case 1:
                    return new MonsterStats(MOB_B_COUNT, MOB_B_COUNT_GROW, MOB_B_HP, MOB_B_HP_GROW, MOB_B_SPD, MOB_B_SPD_GROW, MOB_B_SPD_RND, MOB_B_ATK, MOB_B_GOLD, MOB_B_SIZE, MOB_B_GAP);
                case 2:
                    return new MonsterStats(MOB_C_COUNT, MOB_C_COUNT_GROW, MOB_C_HP, MOB_C_HP_GROW, MOB_C_SPD, MOB_C_SPD_GROW, MOB_C_SPD_RND, MOB_C_ATK, MOB_C_GOLD, MOB_C_SIZE, MOB_C_GAP);
                default:
                    return new MonsterStats(MOB_A_COUNT, MOB_A_COUNT_GROW, MOB_A_HP, MOB_A_HP_GROW, MOB_A_SPD, MOB_A_SPD_GROW, MOB_A_SPD_RND, MOB_A_ATK, MOB_A_GOLD, MOB_A_SIZE, MOB_A_GAP);
            }
        }
    }
}
