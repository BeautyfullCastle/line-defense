using System.IO;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class CharacterSkillTests
    {
        private static Game NewGame(Balance balance = null) =>
            new Game(balance ?? new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f }, 1) { EmitEvents = false, CheatInvincible = true };

        private static Monster Add(Game game, float x, float y, float health = 100000f)
        {
            var monster = new Monster { Position = new Vec2(x, y), Hp = health, MaxHp = health, Alpha = 1f, Speed = 0f, Size = 1f };
            game.Monsters.Add(monster);
            return monster;
        }

        private static void Run(Game game, float seconds)
        {
            for (int step = 0; step < (int)(seconds / .05f + .5f); step++)
            {
                game.Step(.05f);
            }
        }

        private static KnightSortieSkill Knights(Game game) => (KnightSortieSkill)game.Skill;

        // 몬스터가 성벽 쪽으로 걷지 않도록 성벽 바로 밖(속도 0)에 둠
        private static readonly Vec2 Spot = new Vec2(0f, -40f);

        [Fact]
        public void KnightsFightForTheDurationThenLeave()
        {
            var game = NewGame();
            Assert.True(game.UseSkill(Spot));
            Assert.Equal(5, Knights(game).Knights.Count);

            Run(game, 4.8f);
            Assert.True(game.Skill.Active);

            Run(game, .4f);
            Assert.False(game.Skill.Active);
            Assert.Empty(Knights(game).Knights);
        }

        [Fact]
        public void CooldownBlocksTheSkillForThirtySecondsFromUse()
        {
            var game = NewGame();
            Assert.True(game.UseSkill(Spot));
            Assert.False(game.UseSkill(Spot));

            Run(game, 29.5f);
            Assert.False(game.CanUseSkill);

            Run(game, .6f);
            Assert.True(game.UseSkill(Spot));
        }

        [Fact]
        public void KnightsChargeEnemiesInsideTheAreaAndIgnoreThoseOutside()
        {
            var game = NewGame();
            var inside = Add(game, Spot.X + 80f, Spot.Y);
            var outside = Add(game, Spot.X + 200f, Spot.Y);

            game.UseSkill(Spot);
            Run(game, 2f);

            Assert.True(inside.Hp < inside.MaxHp, "inside enemy was not hit");
            Assert.Equal(outside.MaxHp, outside.Hp);
            Assert.All(Knights(game).Knights, knight =>
                Assert.True(Vec2.Distance(knight.Position, Spot) <= game.Balance.KNIGHT_RADIUS + .01f));
        }

        [Fact]
        public void OneStrikeHitsEveryTouchingEnemyAndWaitsForTheInterval()
        {
            var game = NewGame(new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f, KNIGHT_COUNT = 1f, KNIGHT_DAMAGE = 10f, KNIGHT_ATK_EVERY = 1f });
            var first = Add(game, Spot.X, Spot.Y);
            var second = Add(game, Spot.X + 5f, Spot.Y);

            game.UseSkill(Spot);
            Run(game, .5f);
            Assert.Equal(10f, first.MaxHp - first.Hp);
            Assert.Equal(10f, second.MaxHp - second.Hp);

            Run(game, 1f);
            Assert.Equal(20f, first.MaxHp - first.Hp);
        }

        [Fact]
        public void KnightKillsGiveGoldLikeFortKills()
        {
            var game = NewGame();
            Add(game, Spot.X, Spot.Y, 1f);

            game.UseSkill(Spot);
            Run(game, .5f);

            Assert.Empty(game.Monsters);
            Assert.Equal(1, game.Kills);
            Assert.Equal(game.Balance.GOLD_PER_KILL, game.Gold);
        }

        [Fact]
        public void SkillCannotBeUsedWhileChoosingASupplyAndResetsOnANewGame()
        {
            var game = NewGame(new Balance { SUPPLY_FIRST = 5f });
            Run(game, 5.1f);
            Assert.Equal(Phase.Reward, game.Phase);
            Assert.False(game.UseSkill(Spot));

            game.PickReward(game.RewardChoices[0]);
            Assert.True(game.UseSkill(Spot));

            game.NewGame();
            Assert.True(game.CanUseSkill);
            Assert.Empty(Knights(game).Knights);
        }

        [Fact]
        public void DefaultSheetHoldsTheKnightValues()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            Assert.True(BalanceSheet.TryRead(File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")), out var data, out string error), error);
            Assert.Equal(30f, data.Values["KNIGHT_CD"]);
            Assert.Equal(5f, data.Values["KNIGHT_DURATION"]);
            Assert.Equal(8, data.Values.Keys.Count(key => key.StartsWith("KNIGHT_")));
        }

        [Fact]
        public void BotSendsTheKnightsAtACrowd()
        {
            var game = NewGame();
            for (int i = 0; i < 4; i++)
            {
                Add(game, Spot.X + i * 10f, Spot.Y);
            }

            new Bot(game).Act();

            Assert.True(game.Skill.Active);
            Assert.True(Vec2.Distance(game.Skill.Center, Spot) <= 40f);
        }
    }
}
