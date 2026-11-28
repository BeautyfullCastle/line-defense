using System.IO;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class SupplyTimerTests
    {
        private static Game NewGame(float first = 10f, float every = 20f)
        {
            return new Game(new Balance { SUPPLY_FIRST = first, SUPPLY_EVERY = every }, 1) { EmitEvents = false, CheatInvincible = true };
        }

        // 보급이 올 때까지 진행하고 걸린 시간을 돌려줌
        private static float RunToSupply(Game game)
        {
            float start = game.ElapsedTime;
            for (int step = 0; step < 4000 && game.Phase != Phase.Reward; step++)
            {
                game.Step(.05f);
            }

            Assert.Equal(Phase.Reward, game.Phase);
            return game.ElapsedTime - start;
        }

        [Fact]
        public void SupplyArrivesOnTheTimerEvenDuringAnInvasion()
        {
            var game = NewGame(40f, 20f);

            Assert.InRange(RunToSupply(game), 39.8f, 40.2f);

            // 첫 침공(32초)이 막히지 않은 채로 보급이 옴
            Assert.Equal(1, game.Wave);
            Assert.Equal(Phase.Wave, game.PhaseAfterReward);
            int monsters = game.Monsters.Count + game.QueueCount;
            Assert.True(monsters > 0);

            game.PickReward(game.RewardChoices[0]);

            Assert.Equal(Phase.Wave, game.Phase);
            Assert.Equal(monsters, game.Monsters.Count + game.QueueCount);
            Assert.InRange(RunToSupply(game), 19.8f, 20.2f);
            Assert.Equal(2, game.SupplyCount);
        }

        [Fact]
        public void SupplyBeforeTheFirstInvasionKeepsTheInvasionCountdown()
        {
            var game = NewGame(10f);
            RunToSupply(game);
            Assert.Equal(0, game.Wave);
            Assert.NotEmpty(game.RewardChoices);
            Assert.False(string.IsNullOrEmpty(game.RewardQuote()));
            float countdown = game.Countdown;

            game.PickReward(game.RewardChoices[0]);

            Assert.Equal(Phase.Countdown, game.Phase);
            Assert.Equal(countdown, game.Countdown);
        }

        [Fact]
        public void TheTimerStopsWhileChoosing()
        {
            var game = NewGame();
            RunToSupply(game);
            float remaining = game.SupplyCountdown, elapsed = game.ElapsedTime;

            game.Step(5f);

            Assert.Equal(remaining, game.SupplyCountdown);
            Assert.Equal(elapsed, game.ElapsedTime);
        }

        [Fact]
        public void NoSupplyArrivesOnTheTickTheWallFalls()
        {
            var game = NewGame(10f);
            while (game.SupplyCountdown > .05f)
            {
                game.Step(.05f);
            }

            game.Wall = 0f;
            game.Step(.05f);

            Assert.Equal(Phase.Over, game.Phase);
            Assert.Equal(0, game.SupplyCount);
            Assert.Empty(game.RewardChoices);
        }

        [Fact]
        public void ClearingAWaveGivesNoSupplyButStillExpandsAndAddsRoutes()
        {
            var game = NewGame(10000f);
            int routes = game.Routes.Count, forts = game.FortTokens;
            float width = game.HalfWidth;

            for (int wave = 1; wave <= 4; wave++)
            {
                game.CheatSkipCountdown();
                game.Step(.05f);
                game.CheatWinWave();
                game.Step(.05f);
                Assert.Equal(Phase.Countdown, game.Phase);
                Assert.Equal(wave, game.Wave);
            }

            Assert.Equal(0, game.SupplyCount);
            Assert.Equal(routes + 1, game.Routes.Count);
            Assert.Equal(forts + 1, game.FortTokens);
            Assert.True(game.HalfWidth > width);
        }

        [Fact]
        public void DefaultSheetHasTheSupplyTimes()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            Assert.True(BalanceSheet.TryRead(File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")), out var data, out string error), error);
            Assert.Equal(60f, data.Values["SUPPLY_FIRST"]);
            Assert.Equal(65f, data.Values["SUPPLY_EVERY"]);
        }
    }
}
