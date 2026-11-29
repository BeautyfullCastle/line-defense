using System.Collections.Generic;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class BalanceTunerTests
    {
        private static (Game Game, BalanceTuner Tuner) Create()
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false, CheatInvincible = true };
            return (game, new BalanceTuner(game));
        }

        [Fact]
        public void CatalogListsEveryBalanceKeyOnce()
        {
            var listed = TuningCatalog.All.Select(field => field.Key).ToList();
            Assert.Equal(Balance.Keys.OrderBy(key => key), listed.OrderBy(key => key));
            Assert.All(TuningCatalog.All, field => Assert.True(field.Step > 0f && field.Min <= field.Max, field.Key));
        }

        [Fact]
        public void DefaultValuesAreInsideEveryRange()
        {
            var balance = new Balance();
            Assert.All(TuningCatalog.All, field =>
            {
                balance.TryGet(field.Key, out float value);
                Assert.True(value >= field.Min && value <= field.Max, field.Key + " " + value);
            });
        }

        // 시트 값이 범위를 벗어나면 레벨툴의 +, - 버튼을 누르는 순간 값이 범위 끝으로 튐
        [Fact]
        public void DefaultSheetValuesAreInsideEveryRange()
        {
            var data = DefaultSheet.Data();
            Assert.All(TuningCatalog.All, field =>
            {
                float value = data.Values[field.Key];
                Assert.True(value >= field.Min && value <= field.Max, field.Key + " " + value);
            });
        }

        [Fact]
        public void ImmediateValuesReachTheRunningGameAndCanBeReverted()
        {
            var (game, tuner) = Create();
            Assert.True(tuner.Set("FORT_ATK", 200f));
            Assert.Equal(200f, game.Balance.FORT_ATK);
            Assert.Equal(150f, tuner.Baseline("FORT_ATK"));
            Assert.Equal(1, tuner.ChangedCount);

            tuner.Reset("FORT_ATK");

            Assert.Equal(150f, game.Balance.FORT_ATK);
            Assert.Equal(0, tuner.ChangedCount);
        }

        [Fact]
        public void NewGameValuesWaitForANewGame()
        {
            var (game, tuner) = Create();
            tuner.Set("START_GOLD", 50f);
            tuner.Set("WALL_HP", 200f);

            Assert.Equal(0f, game.Balance.START_GOLD);
            Assert.Equal(100f, game.WallMax);
            Assert.Equal(2, tuner.PendingCount);

            tuner.StartNewGame();

            Assert.Equal(50f, game.Gold);
            Assert.Equal(200f, game.WallMax);
            Assert.Equal(0, tuner.PendingCount);
            Assert.Equal(2, tuner.ChangedCount);

            // 되돌린 값도 이미 적용한 새 게임 값이면 다시 새 게임이 필요함
            tuner.ResetAll();
            Assert.Equal(2, tuner.PendingCount);
            tuner.StartNewGame();
            Assert.Equal(100f, game.WallMax);
        }

        [Fact]
        public void ValuesAreClampedRoundedAndSteppingBackClearsTheChange()
        {
            var (_, tuner) = Create();
            tuner.Set("FORT_CD", -5f);
            Assert.Equal(.05f, tuner.Value("FORT_CD"));
            tuner.Set("KNIGHT_COUNT", 6.4f);
            Assert.Equal(6f, tuner.Value("KNIGHT_COUNT"));
            Assert.False(tuner.Set("NOT_A_KEY", 1f));
            Assert.False(tuner.Set("FORT_ATK", float.NaN));

            tuner.Set("DWELL", .45f + .05f);
            tuner.Set("DWELL", tuner.Value("DWELL") - .05f);
            Assert.False(tuner.IsChanged("DWELL"));
        }

        [Fact]
        public void LoweringCapacityDropsTheOverflow()
        {
            var (game, tuner) = Create();
            game.Nodes.Clear();
            game.CheatAddTokens();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            var fort = new Node { Id = 900, Type = NodeType.Fort, Food = 4, Weapon = 3 };
            game.Nodes.Add(fort);
            var cart = game.LineById(stable.LineId).Carts[0];
            cart.Food = 3;
            cart.Weapon = 1;
            warehouse.Food = 5;
            warehouse.Weapon = 1;

            tuner.Set("CART_BASE_CAP", 2f);
            tuner.Set("WH_BASE_CAP", 3f);
            tuner.Set("FORT_CAP", 2f);

            Assert.Equal(2, cart.Food + cart.Weapon);
            Assert.Equal(3, warehouse.Food + warehouse.Weapon);
            Assert.True(warehouse.Weapon >= 1);
            Assert.Equal(2, fort.Food);
            Assert.Equal(2, fort.Weapon);
            for (int step = 0; step < 200; step++)
            {
                game.Step(.05f);
            }
        }

        [Fact]
        public void ExtremeValuesDoNotBreakTheSimulation()
        {
            foreach (bool low in new[] { true, false })
            {
                var (game, tuner) = Create();
                var bot = new Bot(game);
                foreach (var field in TuningCatalog.All)
                {
                    // 최댓값을 그대로 넣으면 몬스터 수가 지나치게 늘어 시험이 끝나지 않으므로 몇 걸음만 올림
                    tuner.Set(field.Key, low ? field.Min : tuner.Value(field.Key) + field.Step * 3f);
                }

                tuner.StartNewGame();
                for (int step = 0; step < 2000; step++)
                {
                    if (step % 5 == 0)
                    {
                        bot.Tick();
                    }

                    game.Step(.05f);
                }

                Assert.False(float.IsNaN(game.Wall));
            }
        }

        [Fact]
        public void MetricsShowTheChangeAgainstTheBaseline()
        {
            var (_, tuner) = Create();
            tuner.Set("KNIGHT_DAMAGE", 80f);
            var metrics = new List<TuningMetric>();

            TuningMetrics.Build(TuningTab.Skill, tuner, 1, metrics);

            Assert.Equal(800f, metrics[0].Current, 2);
            Assert.Equal(600f, metrics[0].Baseline, 2);
        }

        [Fact]
        public void JumpingForwardAppliesTheSkippedMapGrowth()
        {
            var (game, _) = Create();
            int routes = game.Routes.Count;
            float width = game.HalfWidth;

            Assert.True(game.CheatJumpToWave(10));
            game.Step(.05f);

            Assert.Equal(10, game.Wave);
            Assert.Equal(Phase.Wave, game.Phase);
            Assert.Equal(routes + 3, game.Routes.Count);
            Assert.True(game.HalfWidth > width);

            // 같은 웨이브를 다시 시작하면 지도는 더 늘지 않음
            Assert.True(game.CheatJumpToWave(10));
            game.Step(.05f);
            Assert.Equal(10, game.Wave);
            Assert.Equal(routes + 3, game.Routes.Count);
        }

        [Fact]
        public void TestCommandsSpawnClearSupplyAndPauseSupply()
        {
            var (game, _) = Create();
            game.CheatSpawnMonsters(10);
            Assert.Equal(10, game.Monsters.Count);
            game.CheatClearMonsters();
            Assert.Empty(game.Monsters);
            Assert.Equal(0, game.Kills);

            game.CheatNoSupply = true;
            float before = game.SupplyCountdown;
            game.Step(1f);
            Assert.Equal(before, game.SupplyCountdown);

            game.CheatSupplyNow();
            Assert.Equal(Phase.Reward, game.Phase);
        }
    }
}
