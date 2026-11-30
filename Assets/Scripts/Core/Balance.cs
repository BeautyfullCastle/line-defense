using System;
using System.Collections.Generic;
using System.Reflection;

namespace LineDefense.Core
{
    /// <summary>밸런스 시트 값을 적용한 결과입니다.</summary>
    public sealed class BalanceApplyResult
    {
        /// <summary>값이 바뀐 상수와 이전·새 값입니다.</summary>
        public readonly List<(string Key, float From, float To)> Changed = new List<(string, float, float)>();

        /// <summary>시트에 있지만 코드에 없는 상수 이름입니다.</summary>
        public readonly List<string> Unknown = new List<string>();

        /// <summary>코드에 있지만 시트에 없어 이전 값을 유지한 상수 이름입니다.</summary>
        public readonly List<string> Missing = new List<string>();

        /// <summary>적용은 했지만 확인이 필요한 내용입니다.</summary>
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// 밸런스 시트의 코드 상수 모음입니다. 필드 이름은 시트의 "코드 상수" 열과 같습니다.
    /// 실제 값은 기본 시트(Assets/Game/Contents/Balance/BalanceSheet.bytes)에서 읽고, 여기 값은 시트를 못 읽거나 시트에 없는 상수에 씁니다.
    /// </summary>
    public sealed partial class Balance
    {
        // 시작 상태
        public float START_STABLE = 2f, START_FORT = 2f, START_WAREHOUSE = 1f, START_GOLD = 0f;
        // 마차
        public float CART_BASE_SPEED = 64f, CART_BASE_CAP = 4f, DWELL = .45f, LINE_START_CARTS = 1f;
        // 요새
        public float RANGE = 165f, FORT_ATK = 150f, FORT_CD = .75f, SHOTS_PER_WEAPON = 4f, FORT_FOOD_EVERY = 8f;
        public float FORT_CAP = 4f, FORT_START_FOOD = 2f, FORT_START_WEAPON = 2f;
        // 생산 건물
        public float PROD_RATE = 9.5f, PROD_CAP = 4f, PRODUCER_EVERY = 48f;
        // 처음 농장과 처음 대장간 사이 최대 거리(월드 단위)
        public float START_PRODUCER_GAP = 200f;
        // 처음 생산 건물이 생기는 개척지 가운데 영역의 한 변(바닥 격자 칸, 한 칸 40)
        public float START_AREA_CELLS = 10f;
        // 창고
        public float WH_BASE_CAP = 6f, WH_BASE_LINES = 3f, WH_RESERVE = .5f, WH_MIN_TRANSFER = 1f;
        // 창고에서 멈추는 시간의 배율. 한 번 거치는 손해를 줄여 줌
        public float WH_DWELL_RATE = .5f;
        // 성벽
        public float WALL_HP = 100f, WALL_UP = 20f, WALL_REPAIR = 40f;
        // 몬스터
        // 등장 간격은 몬스터 종류별(MOB_x_GAP)로 정하고, 침투로 1개마다 SPAWN_GAP_STEP만큼 줄되 SPAWN_GAP_MIN보다 짧아지지 않음
        public float SPAWN_GAP_STEP = .08f, SPAWN_GAP_MIN = .35f;
        // 위협 수준
        public float THREAT_START = .4f, THREAT_GROW = .2f;
        public float THREAT_HP_A = .5f, THREAT_HP_B = .5f, THREAT_SPD_A = .8f, THREAT_SPD_B = .2f;
        // 캐릭터 스킬: 기사단장 "기사단 출격". CD 재사용 대기(초), DURATION 전투 시간(초), RADIUS 출격 범위, REACH 닿는 거리
        public float KNIGHT_CD = 30f, KNIGHT_DURATION = 5f, KNIGHT_RADIUS = 90f, KNIGHT_COUNT = 5f;
        public float KNIGHT_DAMAGE = 60f, KNIGHT_ATK_EVERY = .5f, KNIGHT_SPEED = 120f, KNIGHT_REACH = 16f;
        // 건물별 업그레이드. STEP 레벨당 변화, MAX 기본 최대 레벨, COST 1레벨 비용, COSTUP 레벨당 비용 증가, SIDE 부가 레벨당 변화
        public float STB_CAP_STEP = 1f, STB_CAP_MAX = 8f, STB_CAP_COST = 18f, STB_CAP_COSTUP = 2f;
        public float STB_SPEED_STEP = .25f, STB_SPEED_MAX = 4f, STB_SPEED_COST = 20f, STB_SPEED_COSTUP = 20f;
        public float STB_DWELL_STEP = .25f, STB_DWELL_MAX = 4f, STB_DWELL_COST = 15f, STB_DWELL_COSTUP = 15f;
        public float WH_CAP_STEP = 1f, WH_CAP_MAX = 12f, WH_CAP_COST = 11f, WH_CAP_COSTUP = 1f;
        public float WH_LINES_STEP = 1f, WH_LINES_MAX = 3f, WH_LINES_COST = 25f, WH_LINES_COSTUP = 25f;
        public float FORT_ATK_UP_STEP = .5f, FORT_ATK_UP_SIDE = .3f, FORT_ATK_UP_MAX = 5f, FORT_ATK_UP_COST = 20f, FORT_ATK_UP_COSTUP = 20f;
        public float FORT_SPD_UP_STEP = .4f, FORT_SPD_UP_SIDE = 0f, FORT_SPD_UP_MAX = 5f, FORT_SPD_UP_COST = 20f, FORT_SPD_UP_COSTUP = 20f;
        // 웨이브 진행
        public float FIRST_WAVE = 32f, BETWEEN = 24f, ROUTE_EVERY = 3f, ROUTE_MAX = 7f, EXPAND_EVERY = 4f;
        // 보급: 첫 보급까지와 그 뒤 보급 주기(초). 침공과 상관없이 흐름
        public float SUPPLY_FIRST = 60f, SUPPLY_EVERY = 65f;

        /// <summary>시트 "보급 선택지"에서 읽은 행입니다(ID → 행). null이면 Supply의 기본 표를 씁니다.</summary>
        public IReadOnlyDictionary<string, SupplyRow> SupplyRows;

        private static readonly Dictionary<string, FieldInfo> s_fields = BuildFields();
        private static readonly string[] s_keys = BuildKeys();

        // game.js BAL_META에서 정수 여부가 true인 키
        private static readonly HashSet<string> s_intKeys = new HashSet<string>
        {
            "CART_BASE_CAP", "LINE_START_CARTS", "SHOTS_PER_WEAPON", "FORT_CAP", "FORT_START_FOOD", "FORT_START_WEAPON",
            "PROD_CAP", "WH_BASE_CAP", "WH_BASE_LINES", "WH_MIN_TRANSFER", "MOB_A_COUNT", "MOB_B_COUNT", "MOB_C_COUNT",
            "PORTAL_1_TYPE", "PORTAL_2_TYPE", "PORTAL_3_TYPE", "PORTAL_4_TYPE", "PORTAL_5_TYPE",
            "PORTAL_6_TYPE", "PORTAL_7_TYPE", "PORTAL_8_TYPE", "PORTAL_9_TYPE", "PORTAL_10_TYPE",
            "ROUTE_EVERY", "ROUTE_MAX", "EXPAND_EVERY",
            "START_STABLE", "START_FORT", "START_WAREHOUSE", "START_GOLD",
            "STB_CAP_STEP", "STB_CAP_MAX", "STB_SPEED_MAX", "STB_DWELL_MAX", "WH_CAP_STEP", "WH_CAP_MAX", "WH_LINES_STEP", "WH_LINES_MAX",
            "FORT_ATK_UP_MAX", "FORT_SPD_UP_MAX", "KNIGHT_COUNT",
        };

        private static Dictionary<string, FieldInfo> BuildFields()
        {
            var fieldsByName = new Dictionary<string, FieldInfo>();
            foreach (var fieldInfo in typeof(Balance).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (fieldInfo.FieldType == typeof(float))
                {
                    fieldsByName[fieldInfo.Name] = fieldInfo;
                }
            }

            return fieldsByName;
        }

        private static string[] BuildKeys()
        {
            var list = new List<string>();
            foreach (var fieldInfo in typeof(Balance).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (fieldInfo.FieldType == typeof(float))
                {
                    list.Add(fieldInfo.Name);
                }
            }

            return list.ToArray();
        }

        /// <summary>모든 키 이름입니다.</summary>
        public static string[] Keys => s_keys;

        /// <summary>값을 복사한 새 인스턴스를 반환합니다.</summary>
        public Balance Clone() => (Balance)MemberwiseClone();

        /// <summary>이름으로 값을 설정합니다. 없는 키면 false입니다.</summary>
        public bool TrySet(string key, float value)
        {
            if (key == null || !s_fields.TryGetValue(key, out var fieldInfo))
            {
                return false;
            }

            if (s_intKeys.Contains(key))
            {
                value = MathF.Floor(value + .5f);
            }

            fieldInfo.SetValue(this, value);
            return true;
        }

        /// <summary>시트에서 읽은 값을 넣고 바뀐 값, 모르는 상수, 빠진 상수를 돌려줍니다.</summary>
        public BalanceApplyResult Apply(IReadOnlyDictionary<string, float> values)
        {
            var result = new BalanceApplyResult();
            foreach (var pair in values)
            {
                if (!TryGet(pair.Key, out float before))
                {
                    result.Unknown.Add(pair.Key);
                    continue;
                }
                TrySet(pair.Key, pair.Value);
                TryGet(pair.Key, out float after);
                if (after != before)
                {
                    result.Changed.Add((pair.Key, before, after));
                }
            }
            foreach (string k in s_keys)
            {
                if (!values.ContainsKey(k))
                {
                    result.Missing.Add(k);
                }
            }

            return result;
        }

        /// <summary>이름으로 값을 읽습니다. 없는 키면 false입니다.</summary>
        public bool TryGet(string key, out float value)
        {
            value = 0f;
            if (key == null || !s_fields.TryGetValue(key, out var fieldInfo))
            {
                return false;
            }

            value = (float)fieldInfo.GetValue(this);
            return true;
        }
    }
}
