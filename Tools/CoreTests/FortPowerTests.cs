using System.IO;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class FortPowerTests
    {
        private static (Game Game, Node Fort, Monster Monster) Create(int food, int weapon = 4)
        {
            var game = new Game(new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f }, 1) { EmitEvents = false, CheatInvincible = true };
            game.Nodes.Clear();
            var fort = new Node { Id = 900, Type = NodeType.Fort, Position = new Vec2(0f, 0f), Food = food, Weapon = weapon };
            game.Nodes.Add(fort);
            var monster = new Monster { Position = new Vec2(0f, -40f), Hp = 100000f, MaxHp = 100000f, Alpha = 1f, Size = 1f };
            game.Monsters.Add(monster);
            return (game, fort, monster);
        }

        [Theory]
        [InlineData(4, 150)]
        [InlineData(3, 113)]
        [InlineData(2, 75)]
        [InlineData(1, 38)]
        [InlineData(0, 0)]
        public void DamageFollowsTheShareOfStoredFood(int food, int damage)
        {
            var (game, fort, monster) = Create(food);

            game.Step(.05f);

            Assert.Equal(damage, game.FortDamage(fort));
            Assert.Equal(damage, monster.MaxHp - monster.Hp);
        }

        [Fact]
        public void AFortWithoutFoodHoldsFireAndKeepsItsWeapons()
        {
            var (game, fort, monster) = Create(0);
            for (int step = 0; step < 200; step++)
            {
                game.Step(.05f);
            }

            Assert.Equal(monster.MaxHp, monster.Hp);
            Assert.Equal(4, fort.Weapon);

            // 식량이 오면 바로 다시 쏨
            fort.Food = 1;
            fort.FoodTimer = 0f;
            game.Step(.05f);
            Assert.True(monster.Hp < monster.MaxHp);
        }

        [Fact]
        public void FoodIsEatenOneAtATimeAndNeverGoesBelowZero()
        {
            var (game, fort, _) = Create(2, 0);
            float every = game.FortFoodEvery(fort);
            for (int step = 0; step < (int)(every / .05f) + 2; step++)
            {
                game.Step(.05f);
            }

            Assert.Equal(1, fort.Food);
            Assert.Equal(.25f, game.FortPower(fort));

            for (int step = 0; step < (int)(every * 3f / .05f); step++)
            {
                game.Step(.05f);
            }

            Assert.Equal(0, fort.Food);
            Assert.Equal(0f, game.FortPower(fort));
        }

        [Fact]
        public void ANewFortStartsAtTheShareOfItsStartingFood()
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false };
            Node fort = null;
            for (float x = 0f; x < 200f && fort == null; x += 20f)
            {
                fort = game.Place(BuildKind.Fort, new Vec2(x, Game.WallRadius - System.MathF.Sqrt(Game.WallRadius * Game.WallRadius - x * x)));
            }

            Assert.NotNull(fort);
            Assert.Equal(.5f, game.FortPower(fort));
        }

        [Fact]
        public void DefaultSheetNoLongerHasMorale()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            Assert.True(BalanceSheet.TryRead(File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")), out var data, out string error), error);
            Assert.DoesNotContain(data.Values.Keys, key => key.Contains("MORALE"));
        }
    }
}
