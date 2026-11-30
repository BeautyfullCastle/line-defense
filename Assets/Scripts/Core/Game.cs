using System;
using System.Collections.Generic;
using System.Globalization;

namespace LineDefense.Core
{
    /// <summary>
    /// 시뮬레이션 상태와 명령을 가진 게임 본체입니다. 생성자가 NewGame을 한 번 호출합니다.
    /// y축은 성벽 꼭대기(0)에서 안쪽이 +입니다.
    /// </summary>
    public sealed partial class Game
    {
        public const float WallRadius = 1200f;
        public const float StartHalfWidth = 420f, StartDepth = 430f;
        public const float MaxHalfWidth = 1100f, MaxDepth = 1000f, ExpandHalfWidth = 140f, ExpandDepth = 100f;
        public const float DenDistance = 200f;

        /// <summary>몬스터 몸 반지름(크기 배율 1일 때). 성벽 바깥 면에서 이만큼 앞에서 멈춥니다. 몬스터 그림 지름 24와 맞춤.</summary>
        public const float MonsterStopGap = 12f;
        public const int SlotsPerRow = 4;
        public const float WallSnap = 70f;
        public static readonly int LineColorCount = 6;

        public Balance Balance;
        public IReadOnlyDictionary<string, SupplyDef> Supplies;
        /// <summary>군자금 지원의 웨이브당 증가량입니다.</summary>
        public float GoldSupplyGrowth;

        // 상태
        public float ElapsedTime, HalfWidth, Depth;
        public List<Node> Nodes = new List<Node>();
        public List<Line> Lines = new List<Line>();
        public List<Monster> Monsters = new List<Monster>();
        public List<Route> Routes = new List<Route>();
        public float Wall, WallMax, Flash;
        public int Wave;
        public Phase Phase;
        public float Countdown;
        public int QueueCount => _spawnQueue.Count;
        /// <summary>다음 보급까지 남은 시간(초)입니다. 침공 중에도 줄어듭니다.</summary>
        public float SupplyCountdown;
        /// <summary>지금까지 온 보급 횟수입니다.</summary>
        public int SupplyCount;
        /// <summary>보급을 고른 뒤 돌아갈 단계입니다. 보급을 고르는 동안에만 의미가 있습니다.</summary>
        public Phase PhaseAfterReward { get; private set; }
        // 시트 값이 너무 작아도 보급 창이 연달아 뜨지 않게 하는 최소 간격(초)
        private const float MinSupplyInterval = 5f;
        public int StableTokens, FortTokens, WarehouseTokens, CartTokens;
        public int WarehouseLimitBreaks, StableLimitBreaks, FortLimitBreaks;
        public float Gold;
        public int Kills, Delivered;
        public bool Over => Phase == Phase.Over;
        /// <summary>새 생산처가 나오기까지 남은 시간입니다.</summary>
        public float ProducerTimer;

        public List<GameEvent> Events = new List<GameEvent>();
        /// <summary>false면 이벤트를 쌓지 않습니다. 시뮬레이션 전용입니다.</summary>
        public bool EmitEvents = true;

        public bool CheatInvincible;

        private readonly Random _random;
        private readonly Queue<(float Angle, float Threat, int Type)> _spawnQueue = new Queue<(float Angle, float Threat, int Type)>();
        private readonly Dictionary<string, float> _barkTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _pickCounts = new Dictionary<string, int>();
        private float _spawnTimer;
        private int _nextNodeId;
        private int _gamesStarted;

        public Game(Balance balance = null, int seed = 0)
        {
            Balance = balance ?? new Balance();
            _random = seed == 0 ? new Random() : new Random(seed);
            Supplies = Supply.Build(Balance.SupplyRows, out GoldSupplyGrowth);
            BuildRewards();
            NewGame();
        }

        // ---------- 유틸 ----------

        private float RandomRange(float minimum, float maximum) => minimum + (float)_random.NextDouble() * (maximum - minimum);

        /// <summary>JS Math.round와 같은 반올림(0.5는 올림)입니다.</summary>
        public static int RoundToInt(float value) => (int)MathF.Floor(value + .5f);

        public static string FormatNumber(float value)
        {
            if (value == MathF.Floor(value))
            {
                return ((long)value).ToString(CultureInfo.InvariantCulture);
            }

            return Math.Round((double)value, 4).ToString("0.####", CultureInfo.InvariantCulture);
        }

        private void Emit(GameEvent gameEvent)
        {
            if (EmitEvents)
            {
                Events.Add(gameEvent);
            }
        }

        private List<GameEvent> _drained = new List<GameEvent>();

        /// <summary>쌓인 이벤트를 꺼내고 비웁니다.</summary>
        /// <remarks>반환한 목록은 다음 호출에서 재사용되므로 그 전에 다 읽어야 합니다.</remarks>
        public List<GameEvent> DrainEvents()
        {
            (Events, _drained) = (_drained, Events);
            Events.Clear();
            return _drained;
        }

        private void Say(string[][] lines, bool block = false, string key = null)
        {
            Emit(new GameEvent { Type = GameEventType.Say, Lines = lines, Block = block, Key = key });
        }

        /// <summary>cd가 0이면 한 번만, 아니면 cd초 간격으로 대사를 낸다.</summary>
        private void Bark(string key, string[][] lines, float cooldown = 0f)
        {
            if (_barkTimes.TryGetValue(key, out float t) && (cooldown <= 0f || ElapsedTime - t < cooldown))
            {
                return;
            }

            _barkTimes[key] = ElapsedTime;
            Emit(new GameEvent { Type = GameEventType.Bark, Key = key, Lines = lines });
        }

        private void Toast(string text)
        {
            Emit(new GameEvent { Type = GameEventType.Toast, Text = text });
        }

        public Node NodeById(int id)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].Id == id)
                {
                    return Nodes[i];
                }
            }

            return null;
        }

        public Line LineById(int id)
        {
            for (int i = 0; i < Lines.Count; i++)
            {
                if (Lines[i].Id == id)
                {
                    return Lines[i];
                }
            }

            return null;
        }

        public IEnumerable<Line> LinesWith(int nodeId)
        {
            for (int i = 0; i < Lines.Count; i++)
            {
                if (Lines[i].Nodes.Contains(nodeId))
                {
                    yield return Lines[i];
                }
            }
        }

        /// <summary>노드를 지나는 노선 수입니다.</summary>
        public int LineCountWith(int nodeId)
        {
            int count = 0;
            for (int i = 0; i < Lines.Count; i++)
            {
                if (Lines[i].Nodes.Contains(nodeId))
                {
                    count++;
                }
            }

            return count;
        }

        // ---------- 파생 수치 ----------

        public float FortAttack(Node fort) => Balance.FORT_ATK * (1f + Balance.FORT_ATK_UP_STEP * fort.AttackLevel);
        public float FortFoodEvery(Node fort) => Balance.FORT_FOOD_EVERY / (1f + Balance.FORT_ATK_UP_SIDE * fort.AttackLevel);
        public float FortCooldown(Node fort) => Balance.FORT_CD / (1f + Balance.FORT_SPD_UP_STEP * fort.SpeedLevel);
        public float FortShotsPerWeapon(Node fort) => RoundToInt(Balance.SHOTS_PER_WEAPON) / (1f + Balance.FORT_SPD_UP_SIDE * fort.SpeedLevel);
        /// <summary>요새가 지금 낼 수 있는 공격력의 비율(0~1)입니다. 식량 보관 칸이 찬 비율이고, 식량이 없으면 0입니다.</summary>
        public float FortPower(Node fort) => Math.Clamp(fort.Food / (float)Math.Max(1, FortCap), 0f, 1f);
        public int FortDamage(Node fort) => (int)Math.Floor((double)FortAttack(fort) * FortPower(fort) + .5);

        private float SupplyValue(string key) => Supplies[key].Value ?? 0f;
        private int GoldSupplyAmount() => RoundToInt(SupplyValue("gold") + GoldSupplyGrowth * Math.Max(0, Wave - 1));

        /// <summary>침투로 위협도입니다. 처음 열린 웨이브 40%에서 시작해 웨이브마다 늘고 최대 100%입니다.</summary>
        public float RouteThreat(Route route, int wave) =>
            MathF.Max(Balance.THREAT_START, MathF.Min(1f, Balance.THREAT_START + Balance.THREAT_GROW * (wave - route.OpenedWave - 1)));

        public float RouteThreatForDisplay(Route route) => RouteThreat(route, Phase == Phase.Wave ? Wave : Wave + 1);

        /// <summary>침투로 순번(0부터)의 종류(0부터)입니다. 순번별 종류 설정에서 읽습니다.</summary>
        public int RouteType(int routeIndex) => Balance.PortalType(routeIndex);

        /// <summary>
        /// wave에 이 침투로에서 나올 몬스터 수입니다. 침투로가 처음 몬스터를 낸 웨이브부터 늘어나고 위협도를 곱합니다.
        /// 곱하기 전 수량이 0보다 크면 적어도 1마리가 나옵니다.
        /// </summary>
        public int RouteMonsterCount(int routeIndex, int wave)
        {
            var route = Routes[routeIndex];
            var stats = Balance.Monster(RouteType(routeIndex));
            int age = Math.Max(0, wave - Math.Max(1, route.OpenedWave + 1));
            float count = stats.Count + stats.CountGrow * age;
            return count <= 0f ? 0 : Math.Max(1, RoundToInt(count * RouteThreat(route, wave)));
        }

        // ---------- 새 게임 ----------

        /// <summary>상태를 처음으로 되돌립니다.</summary>
        public void NewGame()
        {
            ElapsedTime = 0f;
            HalfWidth = StartHalfWidth;
            Depth = StartDepth;
            Nodes.Clear();
            Lines.Clear();
            Monsters.Clear();
            Routes.Clear();
            Wall = WallMax = Balance.WALL_HP;
            Flash = 0f;
            StableTokens = RoundToInt(Balance.START_STABLE);
            FortTokens = RoundToInt(Balance.START_FORT);
            WarehouseTokens = RoundToInt(Balance.START_WAREHOUSE);
            CartTokens = 0;
            WarehouseLimitBreaks = StableLimitBreaks = FortLimitBreaks = 0;
            _pickCounts.Clear();
            Skill = Character.CreateSkill();
            Wave = 0;
            Phase = Phase.Countdown;
            Countdown = Balance.FIRST_WAVE;
            SupplyCountdown = MathF.Max(MinSupplyInterval, Balance.SUPPLY_FIRST);
            SupplyCount = 0;
            PhaseAfterReward = Phase.Countdown;
            _spawnQueue.Clear();
            _spawnTimer = 0f;
            ProducerTimer = Balance.PRODUCER_EVERY;
            _nextNodeId = 1;
            Kills = 0;
            Delivered = 0;
            Gold = Balance.START_GOLD;
            _barkTimes.Clear();
            RewardChoices.Clear();
            Events.Clear();
            // 처음 생산 건물은 개척지 가운데 START_AREA_CELLS×START_AREA_CELLS 칸 안에 세움
            float startAreaHalf = MathF.Max(1f, Balance.START_AREA_CELLS) * GridCell * .5f;
            SpawnProducer(NodeType.Farm, null, 0f, startAreaHalf);
            // 처음 대장간은 처음 농장에서 START_PRODUCER_GAP 안에 세워 시작 노선이 너무 길어지지 않게 함
            SpawnProducer(NodeType.Forge, Nodes.Count > 0 ? Nodes[Nodes.Count - 1] : null, Balance.START_PRODUCER_GAP, startAreaHalf);
            // 첫 침투로는 처음 생산 건물 위치를 보고 정하므로 건물 다음에 만듦
            AddRoute(true);
            Say(_gamesStarted++ > 0 ? LineTexts.Restart : LineTexts.Story, true);
        }
    }
}
