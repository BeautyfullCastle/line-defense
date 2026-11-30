using System.Collections.Generic;

namespace LineDefense.Core
{
    /// <summary>레벨툴에서 고친 값이 게임에 반영되는 시점입니다.</summary>
    public enum ApplyTiming
    {
        /// <summary>진행 중인 게임에 바로 반영됩니다.</summary>
        Now,
        /// <summary>다음에 만들거나 쓰거나 일어날 때부터 반영됩니다.</summary>
        Next,
        /// <summary>새 게임부터 반영됩니다.</summary>
        NewGame,
    }

    public enum TuningTab
    {
        Skill, Fort, Haul, Monster, Economy
    }

    /// <summary>레벨툴에서 고칠 수 있는 밸런스 상수 하나입니다.</summary>
    public sealed class TuningField
    {
        public string Key;
        public string Name;
        public string Unit;
        public string Section;
        public TuningTab Tab;
        /// <summary>탭 안의 묶음입니다. 몬스터 탭에서 0은 공통, 1부터 <see cref="PortalTypes.Count"/>까지는 종류별, 그다음은 침투로 순번입니다.</summary>
        public int Group;
        public ApplyTiming Timing;
        /// <summary>+, - 버튼 한 번에 바뀌는 양입니다.</summary>
        public float Step;
        /// <summary>게임이 멈추거나 깨지지 않는 범위입니다.</summary>
        public float Min, Max;
    }

    /// <summary>레벨툴의 항목 목록입니다. Balance의 모든 상수가 여기에 한 번씩 있어야 합니다.</summary>
    public static class TuningCatalog
    {
        /// <summary>침투로 순번별 종류가 들어 있는 묶음 번호입니다.</summary>
        public const int PortalOrderGroup = PortalTypes.Count + 1;

        public static readonly IReadOnlyList<TuningField> All = Build();

        private static readonly Dictionary<string, TuningField> s_byKey = Index(All);

        public static TuningField Find(string key) => key != null && s_byKey.TryGetValue(key, out var field) ? field : null;

        private static Dictionary<string, TuningField> Index(IReadOnlyList<TuningField> fields)
        {
            var byKey = new Dictionary<string, TuningField>();
            foreach (var field in fields)
            {
                byKey.Add(field.Key, field);
            }

            return byKey;
        }

        private static List<TuningField> Build()
        {
            const ApplyTiming Now = ApplyTiming.Now, Next = ApplyTiming.Next, Restart = ApplyTiming.NewGame;
            var list = new List<TuningField>();
            var tab = TuningTab.Skill;
            string section = string.Empty;
            int group = 0;
            void Begin(TuningTab target, string title)
            {
                tab = target;
                section = title;
            }

            void Add(string key, string name, string unit, float step, float min, float max, ApplyTiming timing) =>
                list.Add(new TuningField { Key = key, Name = name, Unit = unit, Section = section, Tab = tab, Group = group, Timing = timing, Step = step, Min = min, Max = max });

            // 업그레이드 표 한 줄은 상수 4개(부가 변화가 있으면 5개)
            void Upgrade(string id, string name, float step, string sideName = null)
            {
                Add(id + "_STEP", name + " 레벨당 변화", "", step, 0f, 1000f, Now);
                if (sideName != null)
                {
                    Add(id + "_SIDE", name + " " + sideName, "비율", .05f, 0f, 10f, Now);
                }

                Add(id + "_MAX", name + " 최대 레벨", "레벨", 1f, 0f, 30f, Now);
                Add(id + "_COST", name + " 1레벨 비용", "G", 1f, 0f, 100000f, Now);
                Add(id + "_COSTUP", name + " 비용 증가", "G", 1f, 0f, 100000f, Now);
            }

            Begin(TuningTab.Skill, "기사단 출격");
            Add("KNIGHT_CD", "재사용 대기", "초", 1f, 0f, 600f, Next);
            Add("KNIGHT_DURATION", "전투 시간", "초", .5f, 0f, 120f, Next);
            Add("KNIGHT_RADIUS", "출격 범위", "반지름", 5f, 10f, 1000f, Now);
            Add("KNIGHT_COUNT", "기사 수", "명", 1f, 0f, 30f, Next);
            Add("KNIGHT_DAMAGE", "1회 공격력", "체력", 5f, 0f, 100000f, Now);
            Add("KNIGHT_ATK_EVERY", "공격 간격", "초", .05f, .05f, 30f, Now);
            Add("KNIGHT_SPEED", "이동 속도", "/초", 10f, 0f, 2000f, Now);
            Add("KNIGHT_REACH", "닿는 거리", "거리", 1f, 1f, 200f, Now);

            Begin(TuningTab.Fort, "요새 전투");
            Add("RANGE", "공격 범위", "반지름", 5f, 10f, 2000f, Now);
            Add("FORT_ATK", "공격력", "체력", 10f, 0f, 100000f, Now);
            Add("FORT_CD", "공격 간격", "초", .05f, .05f, 30f, Now);
            Add("SHOTS_PER_WEAPON", "무기당 화살", "발", 1f, 1f, 100f, Now);
            Begin(TuningTab.Fort, "식량");
            Add("FORT_FOOD_EVERY", "식량 소비 간격", "초", .5f, .5f, 600f, Now);
            Begin(TuningTab.Fort, "보관과 시작 상태");
            Add("FORT_CAP", "자원별 보관 칸", "칸", 1f, 1f, 20f, Now);
            Add("FORT_START_FOOD", "새 요새 식량", "개", 1f, 0f, 20f, Next);
            Add("FORT_START_WEAPON", "새 요새 무기", "개", 1f, 0f, 20f, Next);
            Begin(TuningTab.Fort, "업그레이드");
            Upgrade("FORT_ATK_UP", "공격력", .05f, "식량 소비 증가");
            Upgrade("FORT_SPD_UP", "공격 속도", .05f, "화살 소비 증가");

            Begin(TuningTab.Haul, "마차");
            Add("CART_BASE_SPEED", "이동 속도", "/초", 4f, 1f, 2000f, Now);
            Add("CART_BASE_CAP", "기본 칸수", "칸", 1f, 1f, 40f, Now);
            Add("DWELL", "상하차 시간", "초", .05f, 0f, 30f, Next);
            Add("LINE_START_CARTS", "새 노선 마차 수", "대", 1f, 1f, 10f, Next);
            Begin(TuningTab.Haul, "생산");
            Add("PROD_RATE", "생산 간격", "초", .5f, .1f, 600f, Now);
            Add("PROD_CAP", "생산처 재고 한도", "칸", 1f, 1f, 40f, Now);
            Add("PRODUCER_EVERY", "새 생산처 주기", "초", 2f, 5f, 3600f, Next);
            Add("START_PRODUCER_GAP", "처음 생산처 사이 최대 거리", "", 10f, 70f, 1200f, Next);
            Add("START_AREA_CELLS", "처음 생산처 생성 범위(가운데)", "칸", 1f, 2f, 30f, Next);
            Begin(TuningTab.Haul, "창고");
            Add("WH_BASE_CAP", "기본 보관 칸", "칸", 1f, 1f, 60f, Now);
            Add("WH_BASE_LINES", "기본 연결 노선", "개", 1f, 1f, 6f, Now);
            Add("WH_RESERVE", "여유 보관 비율", "비율", .05f, 0f, 1f, Now);
            Add("WH_MIN_TRANSFER", "최소 환적량", "개", 1f, 1f, 20f, Now);
            Add("WH_DWELL_RATE", "창고 정차 시간 배율", "배", .05f, 0f, 5f, Next);
            Begin(TuningTab.Haul, "마굿간 업그레이드");
            Upgrade("STB_CAP", "마차 칸수", 1f);
            Upgrade("STB_SPEED", "이동 속도", .05f);
            Upgrade("STB_DWELL", "상하차 속도", .05f);
            Begin(TuningTab.Haul, "창고 업그레이드");
            Upgrade("WH_CAP", "적재 수량", 1f);
            Upgrade("WH_LINES", "연결 노선", 1f);

            // 몬스터 탭은 항목이 많아 묶음(Group)으로 나눠 보여 줌
            for (int type = 0; type < PortalTypes.Count; type++)
            {
                string letter = PortalTypes.Letter(type), prefix = "MOB_" + letter + "_";
                group = type + 1;
                Begin(TuningTab.Monster, letter + " 수량과 체력");
                Add(prefix + "COUNT", letter + " 시작 수량", "마리", 1f, 0f, 500f, Next);
                Add(prefix + "COUNT_GROW", letter + " 웨이브당 수량", "마리", .5f, 0f, 100f, Next);
                Add(prefix + "HP", letter + " 기본 체력", "체력", 10f, 1f, 100000f, Next);
                Add(prefix + "HP_GROW", letter + " 웨이브당 체력", "체력", 5f, 0f, 100000f, Next);
                Begin(TuningTab.Monster, letter + " 속도와 공격");
                Add(prefix + "SPD", letter + " 기본 속도", "/초", 1f, 1f, 500f, Next);
                Add(prefix + "SPD_GROW", letter + " 웨이브당 속도", "/초", .1f, 0f, 50f, Next);
                Add(prefix + "SPD_RND", letter + " 속도 무작위 폭", "/초", 1f, 0f, 200f, Next);
                Add(prefix + "ATK", letter + " 성벽 공격력", "/초", .1f, 0f, 1000f, Now);
                Add(prefix + "GOLD", letter + " 처치 골드", "G", 1f, 0f, 10000f, Now);
                Add(prefix + "SIZE", letter + " 몸 크기", "배", .05f, .3f, 3f, Next);
                Add(prefix + "GAP", letter + " 등장 간격", "초", .05f, .05f, 30f, Next);
            }

            group = PortalOrderGroup;
            Begin(TuningTab.Monster, "침투로 순번별 종류");
            for (int slot = 0; slot < PortalTypes.SlotCount; slot++)
            {
                Add(PortalTypes.SlotKey(slot), (slot + 1) + "번 침투로 종류", "", 1f, 1f, PortalTypes.Count, Next);
            }

            group = 0;
            Begin(TuningTab.Monster, "등장 간격");
            Add("SPAWN_GAP_STEP", "침투로당 단축", "초", .01f, 0f, 5f, Next);
            Add("SPAWN_GAP_MIN", "최소 간격", "초", .05f, .05f, 30f, Next);
            Begin(TuningTab.Monster, "침공 진행");
            Add("FIRST_WAVE", "첫 침공까지", "초", 2f, 0f, 3600f, Restart);
            Add("BETWEEN", "침공 사이 간격", "초", 2f, 0f, 3600f, Next);
            Add("ROUTE_EVERY", "침투로 추가 주기", "웨이브", 1f, 1f, 100f, Next);
            Add("ROUTE_MAX", "최대 침투로", "개", 1f, 1f, PortalTypes.SlotCount, Next);
            Add("EXPAND_EVERY", "개척 주기", "웨이브", 1f, 1f, 100f, Next);
            Begin(TuningTab.Monster, "위협 수준");
            Add("THREAT_START", "새 침투로 위협", "비율", .05f, .05f, 1f, Next);
            Add("THREAT_GROW", "웨이브당 위협 증가", "비율", .05f, 0f, 1f, Next);
            Add("THREAT_HP_A", "체력 배율 고정분", "배", .05f, 0f, 5f, Next);
            Add("THREAT_HP_B", "체력 배율 위협분", "배", .05f, 0f, 5f, Next);
            Add("THREAT_SPD_A", "속도 배율 고정분", "배", .05f, .05f, 5f, Next);
            Add("THREAT_SPD_B", "속도 배율 위협분", "배", .05f, 0f, 5f, Next);

            Begin(TuningTab.Economy, "골드와 보급");
            Add("SUPPLY_FIRST", "첫 보급까지", "초", 5f, 5f, 3600f, Restart);
            Add("SUPPLY_EVERY", "보급 주기", "초", 5f, 5f, 3600f, Next);
            Begin(TuningTab.Economy, "성벽");
            Add("WALL_HP", "성벽 체력", "HP", 10f, 1f, 100000f, Restart);
            Add("WALL_UP", "개척 시 성벽 증가", "HP", 5f, 0f, 10000f, Next);
            Add("WALL_REPAIR", "성벽 보수량", "HP", 5f, 0f, 10000f, Now);
            Begin(TuningTab.Economy, "시작 상태");
            Add("START_GOLD", "시작 골드", "G", 10f, 0f, 100000f, Restart);
            Add("START_STABLE", "시작 마굿간 권한", "개", 1f, 0f, 6f, Restart);
            Add("START_FORT", "시작 요새 권한", "개", 1f, 0f, 30f, Restart);
            Add("START_WAREHOUSE", "시작 창고 권한", "개", 1f, 0f, 30f, Restart);
            return list;
        }
    }
}
