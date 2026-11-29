using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    /// <summary>
    /// 플레이 중인 게임의 밸런스를 고칩니다. 처음 받은 값을 기준값으로 두고 바꾼 값만 따로 가집니다.
    /// 새 게임부터 적용되는 값은 <see cref="StartNewGame"/>까지 게임에 넣지 않습니다.
    /// 바꾼 값은 저장하지 않으므로 이 객체를 버리면 사라집니다.
    /// </summary>
    public sealed class BalanceTuner
    {
        private readonly Game _game;
        private readonly Balance _baseline;
        private readonly Dictionary<string, float> _edits = new Dictionary<string, float>();

        public BalanceTuner(Game game)
        {
            _game = game;
            _baseline = game.Balance.Clone();
        }

        /// <summary>값이 바뀔 때마다 늘어납니다. 화면을 다시 만들지 정할 때 씁니다.</summary>
        public int Revision { get; private set; }

        public int ChangedCount => _edits.Count;
        public bool IsChanged(string key) => _edits.ContainsKey(key);

        public float Baseline(string key) => Read(_baseline, key);

        /// <summary>지금 고른 값입니다. 새 게임 전용 값은 아직 게임에 반영되지 않았을 수 있습니다.</summary>
        public float Value(string key) => _edits.TryGetValue(key, out float edited) ? edited : Baseline(key);

        /// <summary>새 게임을 해야 반영되는 값의 수입니다.</summary>
        public int PendingCount
        {
            get
            {
                int count = 0;
                foreach (var field in TuningCatalog.All)
                {
                    if (field.Timing == ApplyTiming.NewGame && Read(_game.Balance, field.Key) != Value(field.Key))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>값을 항목의 범위 안으로 맞춰 바꿉니다. 모르는 이름이거나 숫자가 아니면 false입니다.</summary>
        public bool Set(string key, float value)
        {
            var field = TuningCatalog.Find(key);
            if (field == null || float.IsNaN(value) || float.IsInfinity(value))
            {
                return false;
            }

            // 0.05씩 더할 때 생기는 소수점 오차를 없앰. 정수 상수는 Balance가 반올림함
            var rounded = new Balance();
            rounded.TrySet(key, (float)Math.Round(Math.Clamp(value, field.Min, field.Max), 4));
            Write(field, Read(rounded, key));
            return true;
        }

        public void Reset(string key)
        {
            var field = TuningCatalog.Find(key);
            if (field != null)
            {
                Write(field, Baseline(key));
            }
        }

        public void ResetAll()
        {
            foreach (string key in new List<string>(_edits.Keys))
            {
                Reset(key);
            }
        }

        /// <summary>바꾼 항목입니다. 레벨툴 목록과 같은 순서입니다.</summary>
        public List<TuningField> ChangedFields()
        {
            var fields = new List<TuningField>();
            foreach (var field in TuningCatalog.All)
            {
                if (IsChanged(field.Key))
                {
                    fields.Add(field);
                }
            }

            return fields;
        }

        /// <summary>
        /// 저장해 둔 안을 불러옵니다. 지금 바꾼 값은 버리고 안의 값만 적용합니다.
        /// 반환값은 지금은 없는 상수라 건너뛴 수입니다.
        /// </summary>
        public int ApplyPreset(IEnumerable<KeyValuePair<string, float>> values)
        {
            ResetAll();
            int skipped = 0;
            foreach (var pair in values)
            {
                if (!Set(pair.Key, pair.Value))
                {
                    skipped++;
                }
            }

            return skipped;
        }

        /// <summary>기본 시트에 반영한 값을 기준값으로 삼습니다. 게임에 들어간 값은 바뀌지 않습니다.</summary>
        public void AcceptAsBaseline(IEnumerable<string> keys)
        {
            foreach (string key in keys)
            {
                if (_edits.TryGetValue(key, out float value))
                {
                    _baseline.TrySet(key, value);
                    _edits.Remove(key);
                    Revision++;
                }
            }
        }

        /// <summary>대기 중인 값까지 모두 넣고 새 게임을 시작합니다.</summary>
        public void StartNewGame()
        {
            foreach (var field in TuningCatalog.All)
            {
                _game.Balance.TrySet(field.Key, Value(field.Key));
            }

            Revision++;
            _game.NewGame();
        }

        private void Write(TuningField field, float value)
        {
            if (value == Value(field.Key))
            {
                return;
            }

            if (value == Baseline(field.Key))
            {
                _edits.Remove(field.Key);
            }
            else
            {
                _edits[field.Key] = value;
            }

            if (field.Timing != ApplyTiming.NewGame)
            {
                _game.Balance.TrySet(field.Key, value);
                _game.TrimToCapacity();
            }

            Revision++;
        }

        private static float Read(Balance balance, string key)
        {
            balance.TryGet(key, out float value);
            return value;
        }
    }

    /// <summary>레벨툴이 보여 주는 계산값 하나입니다.</summary>
    public readonly struct TuningMetric
    {
        public readonly string Label;
        public readonly float Current, Baseline;

        public TuningMetric(string label, float current, float baseline)
        {
            Label = label;
            Current = current;
            Baseline = baseline;
        }
    }

    /// <summary>바꾼 값의 영향을 가늠하는 이론값입니다. 이동, 대상 부족, 보급 지연은 넣지 않습니다.</summary>
    public static class TuningMetrics
    {
        /// <summary>분류별 계산값 3개와 제목입니다. wave는 몬스터와 경제 미리보기에 쓸 웨이브, mobType은 미리 볼 몬스터 종류입니다.</summary>
        public static string Build(TuningTab tab, BalanceTuner tuner, int wave, List<TuningMetric> into, int mobType = 0)
        {
            into.Clear();
            wave = Math.Max(1, wave);
            void Add(string label, Func<Func<string, float>, float> formula) =>
                into.Add(new TuningMetric(label, formula(tuner.Value), formula(tuner.Baseline)));

            // 1웨이브부터 열려 있던 침투로 한 곳을 기준으로 함
            string mob = "MOB_" + PortalTypes.Letter(mobType) + "_";
            float Count(Func<string, float> v) => v(mob + "COUNT") + v(mob + "COUNT_GROW") * (wave - 1);
            float Health(Func<string, float> v) => v(mob + "HP") + MathF.Floor(v(mob + "HP_GROW") * (wave - 1));

            switch (tab)
            {
                case TuningTab.Skill:
                    Add("초당 피해", v => Ratio(v("KNIGHT_COUNT") * v("KNIGHT_DAMAGE"), v("KNIGHT_ATK_EVERY")));
                    Add("한 번 출격 총 피해", v => Ratio(v("KNIGHT_COUNT") * v("KNIGHT_DAMAGE"), v("KNIGHT_ATK_EVERY")) * v("KNIGHT_DURATION"));
                    Add("가동 비율 %", v => MathF.Min(100f, v("KNIGHT_CD") > 0f ? v("KNIGHT_DURATION") / v("KNIGHT_CD") * 100f : 100f));
                    return "계산값 (적 한 마리를 모든 기사가 계속 때릴 때)";
                case TuningTab.Fort:
                    Add("초당 피해", v => Ratio(v("FORT_ATK"), v("FORT_CD")));
                    Add("무기 1개 사용(초)", v => v("SHOTS_PER_WEAPON") * v("FORT_CD"));
                    Add("분당 식량 소비", v => Ratio(60f, v("FORT_FOOD_EVERY")));
                    return "계산값 (요새 1곳, 식량 가득, 업그레이드 전)";
                case TuningTab.Haul:
                    Add("생산처 분당 생산", v => Ratio(60f, v("PROD_RATE")));
                    Add("요새 분당 식량 소비", v => Ratio(60f, v("FORT_FOOD_EVERY")));
                    Add("거리 400 이동(초)", v => Ratio(400f, v("CART_BASE_SPEED")));
                    return "계산값 (업그레이드 전)";
                case TuningTab.Monster:
                    Add("몬스터 수", Count);
                    Add("몬스터 체력", Health);
                    Add("총 체력", v => Count(v) * Health(v));
                    return $"{wave}웨이브 미리보기 ({PortalTypes.Letter(mobType)} 침투로 1곳, 1웨이브부터 열림, 위협 100%)";
                default:
                    Add("처치 골드 합", v => Count(v) * v(mob + "GOLD"));
                    Add("10분간 보급 횟수", v => v("SUPPLY_FIRST") > 600f ? 0f : 1f + MathF.Floor(Ratio(600f - v("SUPPLY_FIRST"), v("SUPPLY_EVERY"))));
                    Add("시작 성벽 체력", v => v("WALL_HP"));
                    return $"{wave}웨이브 미리보기 (골드는 {PortalTypes.Letter(mobType)} 침투로 1곳 기준)";
            }
        }

        private static float Ratio(float top, float bottom) => bottom > 0f ? top / bottom : 0f;
    }
}
