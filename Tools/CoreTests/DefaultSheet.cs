using System.IO;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    /// <summary>
    /// 게임이 쓰는 기본 밸런스 시트를 읽습니다. 시트 값은 레벨툴로 자주 바뀌므로,
    /// 시트를 쓰는 시험은 기대값을 숫자로 적지 말고 읽은 값에서 계산합니다.
    /// </summary>
    internal static class DefaultSheet
    {
        public static byte[] Bytes()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            Assert.NotNull(directory);
            return File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes"));
        }

        public static BalanceSheetData Data()
        {
            Assert.True(BalanceSheet.TryRead(Bytes(), out var data, out string error), error);
            return data;
        }

        public static Balance Balance()
        {
            var balance = new Balance();
            BalanceSheet.ApplyTo(balance, Data());
            return balance;
        }
    }
}
