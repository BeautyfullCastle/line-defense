using System.Collections.Generic;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class PortalTypeTests
    {
        private static Game NewGame(Balance balance = null) =>
            new Game(balance ?? new Balance { SUPPLY_FIRST = 10000f }, 1) { EmitEvents = false, CheatInvincible = true };

        // 웨이브를 시작하고 대기열의 몬스터가 모두 나올 때까지 진행함
        private static List<Monster> SpawnWave(Game game, int wave)
        {
            Assert.True(game.CheatJumpToWave(wave));
            for (int step = 0; step < 4000 && (game.Wave != wave || game.Phase != Phase.Wave || game.QueueCount > 0); step++)
            {
                game.Step(.05f);
            }

            Assert.Equal(wave, game.Wave);
            Assert.Equal(0, game.QueueCount);
            return game.Monsters;
        }

        // 첫 침투로 종류의 등장 간격만큼 몬스터 사이가 벌어짐
        [Theory]
        [InlineData(1f, 2.5f)]
        [InlineData(2f, 0.6f)]
        public void SpawnGapFollowsTheMonsterType(float portalType, float gap)
        {
            var balance = new Balance
            {
                SUPPLY_FIRST = 10000f, PORTAL_1_TYPE = portalType, SPAWN_GAP_STEP = 0f, SPAWN_GAP_MIN = .05f,
                MOB_A_GAP = portalType == 1f ? gap : 9f, MOB_B_GAP = portalType == 2f ? gap : 9f, MOB_A_COUNT = 4f, MOB_B_COUNT = 4f,
            };
            var game = NewGame(balance);
            Assert.True(game.CheatJumpToWave(1));
            const float dt = .05f;
            var spawnTimes = new List<float>();
            for (int step = 0; step < 4000 && spawnTimes.Count < 2; step++)
            {
                int before = game.Monsters.Count;
                game.Step(dt);
                if (game.Monsters.Count > before)
                {
                    spawnTimes.Add(step * dt);
                }
            }

            Assert.Equal(2, spawnTimes.Count);
            Assert.InRange(spawnTimes[1] - spawnTimes[0], gap - dt * 1.5f, gap + dt * 1.5f);
        }

        [Fact]
        public void EachPortalTakesTheTypeSetForItsOrder()
        {
            var balance = new Balance { SUPPLY_FIRST = 10000f, PORTAL_1_TYPE = 3f, PORTAL_2_TYPE = 1f, PORTAL_3_TYPE = 2f };
            var game = NewGame(balance);
            Assert.True(game.CheatJumpToWave(7));

            Assert.Equal(3, game.Routes.Count);
            Assert.Equal(new[] { 2, 0, 1 }, Enumerable.Range(0, 3).Select(game.RouteType));
        }

        [Fact]
        public void SlotsAndTypesOutOfRangeAreClamped()
        {
            var balance = new Balance { PORTAL_10_TYPE = 3f, PORTAL_9_TYPE = 7f, PORTAL_8_TYPE = -1f };

            // 정한 순번을 넘으면 마지막 순번의 종류
            Assert.Equal(2, balance.PortalType(25));
            Assert.Equal(2, balance.PortalType(8));
            Assert.Equal(0, balance.PortalType(7));
        }

        [Fact]
        public void MonstersUseTheStatsOfTheirPortalType()
        {
            var balance = new Balance { SUPPLY_FIRST = 10000f, PORTAL_1_TYPE = 3f, MOB_C_COUNT = 4f, MOB_C_HP = 700f, MOB_C_SPD = 7f, MOB_C_SPD_GROW = 0f, MOB_C_SPD_RND = 0f, MOB_C_SIZE = 2f };
            var monsters = SpawnWave(NewGame(balance), 1);

            Assert.Equal(4, monsters.Count);
            Assert.All(monsters, monster =>
            {
                Assert.Equal(2, monster.Type);
                Assert.Equal(700f, monster.MaxHp);
                Assert.Equal(7f, monster.Speed, 3);
                Assert.Equal(2f, monster.Size, 3);
            });
        }

        [Fact]
        public void EveryPortalAddsItsOwnCountGrowingFromItsFirstWave()
        {
            var balance = new Balance
            {
                SUPPLY_FIRST = 10000f, THREAT_START = 1f, ROUTE_EVERY = 3f,
                MOB_A_COUNT = 3f, MOB_A_COUNT_GROW = 2f, MOB_B_COUNT = 5f, MOB_B_COUNT_GROW = 1f,
            };
            var game = NewGame(balance);
            var monsters = SpawnWave(game, 5);

            // 1번은 1웨이브부터라 3 + 2 × 4, 2번은 4웨이브부터라 5 + 1 × 1
            Assert.Equal(11, game.RouteMonsterCount(0, 5));
            Assert.Equal(6, game.RouteMonsterCount(1, 5));
            Assert.Equal(11, monsters.Count(monster => monster.Type == 0));
            Assert.Equal(6, monsters.Count(monster => monster.Type == 1));
        }

        [Fact]
        public void ANewPortalSendsFewerByItsThreatButAtLeastOneUnlessSetToZero()
        {
            var balance = new Balance { SUPPLY_FIRST = 10000f, THREAT_START = .1f, THREAT_GROW = .1f, MOB_B_COUNT = 3f };
            var game = NewGame(balance);
            Assert.True(game.CheatJumpToWave(4));

            Assert.Equal(1, game.RouteMonsterCount(1, 4));

            balance.MOB_B_COUNT = 0f;
            balance.MOB_B_COUNT_GROW = 0f;
            Assert.Equal(0, game.RouteMonsterCount(1, 4));
        }

        [Fact]
        public void KillGoldAndWallDamageFollowTheType()
        {
            var balance = new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f, MOB_B_GOLD = 7f, MOB_C_ATK = 10f };
            var game = new Game(balance, 1) { EmitEvents = false };
            game.Monsters.Add(new Monster { Type = 1, Position = new Vec2(0f, -40f), Hp = 0f, MaxHp = 1f, Alpha = 1f });
            // 성벽에 붙어 있는 몬스터
            game.Monsters.Add(new Monster { Type = 2, Position = new Vec2(0f, 0f), Hp = 100f, MaxHp = 100f, Alpha = 1f });

            float wall = game.Wall;
            game.Step(.05f);

            Assert.Equal(7f, game.Gold);
            Assert.Equal(wall - .5f, game.Wall, 3);
        }

        [Fact]
        public void LevelToolChangesToThePortalOrderApplyFromTheNextWave()
        {
            var game = NewGame();
            var tuner = new BalanceTuner(game);

            Assert.True(tuner.Set("PORTAL_1_TYPE", 2f));
            Assert.Equal(1, game.RouteType(0));
            Assert.All(SpawnWave(game, 1), monster => Assert.Equal(1, monster.Type));
        }

        [Fact]
        public void DefaultSheetHoldsThePortalOrderAndTypeNames()
        {
            var data = DefaultSheet.Data();
            Assert.Empty(data.Warnings);
            Assert.All(Enumerable.Range(0, PortalTypes.Count), type => Assert.True(data.Names.ContainsKey("MOB_" + PortalTypes.Letter(type) + "_NAME")));
            Assert.All(Enumerable.Range(0, PortalTypes.SlotCount), slot => Assert.True(data.Values.ContainsKey(PortalTypes.SlotKey(slot))));
            Assert.Equal("A " + data.Names["MOB_A_NAME"], DefaultSheet.Balance().PortalTypeName(0));
        }

        [Fact]
        public void NamesFromASheetReplaceTheCurrentNamesWithoutChangingOtherCopies()
        {
            var original = new Balance();
            var copy = original.Clone();
            var data = new BalanceSheetData { Values = new Dictionary<string, float>() };
            data.Names["MOB_B_NAME"] = "비행";

            BalanceSheet.ApplyTo(copy, data);

            Assert.Equal("B 비행", copy.PortalTypeName(1));
            Assert.Equal("A 일반", copy.PortalTypeName(0));
            Assert.Equal("B 빠른", original.PortalTypeName(1));
        }
    }
}
