using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class BalanceSheetWriteTests
    {
        private static byte[] DefaultSheet()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            return File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes"));
        }

        private static BalanceSheetData Read(byte[] bytes)
        {
            Assert.True(BalanceSheet.TryRead(bytes, out var data, out string error), error);
            return data;
        }

        private static Dictionary<string, string> Parts(byte[] bytes)
        {
            using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            return archive.Entries.ToDictionary(entry => entry.FullName, entry =>
            {
                using var reader = new StreamReader(entry.Open());
                return reader.ReadToEnd();
            });
        }

        [Fact]
        public void EveryCatalogKeyCanBeWrittenIntoTheDefaultSheet()
        {
            var source = DefaultSheet();
            var before = Read(source);
            var changes = TuningCatalog.All.ToDictionary(field => field.Key, field => before.Values[field.Key] + 1f);

            Assert.True(BalanceSheet.TryWrite(source, changes, out var result, out string error), error);

            Assert.Empty(result.Skipped);
            Assert.Equal(changes.Count, result.Written.Count);
            var after = Read(result.Bytes);
            Assert.All(changes, pair => Assert.Equal(pair.Value, after.Values[pair.Key], 3));
        }

        [Fact]
        public void OnlyTheChangedCellsMove()
        {
            var source = DefaultSheet();
            var before = Read(source);
            // 지금 시트 값과 반드시 다른 값을 씀
            float damage = before.Values["KNIGHT_DAMAGE"] + 20f, step = before.Values["STB_SPEED_STEP"] + .1f;
            var changes = new Dictionary<string, float> { { "KNIGHT_DAMAGE", damage }, { "STB_SPEED_STEP", step } };

            Assert.True(BalanceSheet.TryWrite(source, changes, out var result, out string error), error);

            var after = Read(result.Bytes);
            Assert.Equal(damage, after.Values["KNIGHT_DAMAGE"], 3);
            Assert.Equal(step, after.Values["STB_SPEED_STEP"], 3);
            Assert.All(before.Values.Where(pair => !changes.ContainsKey(pair.Key)), pair => Assert.Equal(pair.Value, after.Values[pair.Key]));
            Assert.Equal(before.Supply.Keys.OrderBy(key => key), after.Supply.Keys.OrderBy(key => key));

            // 고친 두 시트 말고는 내용이 그대로여야 함
            var original = Parts(source);
            var written = Parts(result.Bytes);
            Assert.Equal(original.Keys.OrderBy(key => key), written.Keys.OrderBy(key => key));
            Assert.Equal(2, original.Count(pair => pair.Value != written[pair.Key]));
        }

        [Fact]
        public void UnknownKeysAreReportedAndNothingElseChanges()
        {
            var source = DefaultSheet();

            Assert.True(BalanceSheet.TryWrite(source, new Dictionary<string, float> { { "NOT_IN_SHEET", 1f } }, out var result, out string error), error);

            Assert.Equal(new[] { "NOT_IN_SHEET" }, result.Skipped);
            Assert.Empty(result.Written);
            Assert.Equal(Parts(source), Parts(result.Bytes));
        }

        [Fact]
        public void ABrokenFileIsRejected()
        {
            Assert.False(BalanceSheet.TryWrite(new byte[] { 1, 2, 3 }, new Dictionary<string, float>(), out _, out string error));
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void LoadingAPresetReplacesCurrentEditsAndSkipsRemovedKeys()
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false };
            var tuner = new BalanceTuner(game);
            tuner.Set("FORT_ATK", 200f);

            int skipped = tuner.ApplyPreset(new Dictionary<string, float> { { "KNIGHT_DAMAGE", 80f }, { "START_GOLD", 40f }, { "MORALE_UP", .5f } });

            Assert.Equal(1, skipped);
            Assert.Equal(150f, game.Balance.FORT_ATK);
            Assert.Equal(80f, game.Balance.KNIGHT_DAMAGE);
            Assert.Equal(new[] { "KNIGHT_DAMAGE", "START_GOLD" }, tuner.ChangedFields().Select(field => field.Key));
            Assert.Equal(1, tuner.PendingCount);
        }

        [Fact]
        public void AcceptedValuesBecomeTheBaseline()
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false };
            var tuner = new BalanceTuner(game);
            tuner.Set("KNIGHT_DAMAGE", 80f);
            tuner.Set("START_GOLD", 40f);
            tuner.Set("FORT_ATK", 200f);

            tuner.AcceptAsBaseline(new[] { "KNIGHT_DAMAGE", "START_GOLD" });

            Assert.Equal(80f, tuner.Baseline("KNIGHT_DAMAGE"));
            Assert.Equal(1, tuner.ChangedCount);
            // 새 게임 값은 기준이 돼도 새 게임을 해야 들어감
            Assert.Equal(1, tuner.PendingCount);
            tuner.ResetAll();
            Assert.Equal(80f, game.Balance.KNIGHT_DAMAGE);
            tuner.StartNewGame();
            Assert.Equal(40f, game.Gold);
        }
    }
}
