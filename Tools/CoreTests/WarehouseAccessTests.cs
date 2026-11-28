using System.IO;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class WarehouseAccessTests
    {
        private static Balance SheetBalance()
        {
            var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes")))
            {
                directory = directory.Parent;
            }

            var bytes = File.ReadAllBytes(Path.Combine(directory.FullName, "Assets/Game/Contents/Balance/BalanceSheet.bytes"));
            Assert.True(BalanceSheet.TryRead(bytes, out var data, out string error), error);
            // 코드 기본값이 아니라 시트에서 읽는지 보려고 다른 값으로 바꾸고 시작함
            var balance = new Balance { START_WAREHOUSE = 9f, WH_BASE_LINES = 9f, WH_DWELL_RATE = 9f };
            BalanceSheet.ApplyTo(balance, data);
            return balance;
        }

        [Fact]
        public void TheGameStartsWithOneWarehousePermitThatTakesThreeLines()
        {
            var game = new Game(SheetBalance(), 1) { EmitEvents = false };

            Assert.Equal(1, game.WarehouseTokens);
            game.Nodes.Clear();
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            Assert.NotNull(warehouse);
            Assert.Equal(3, game.WarehouseLineLimit(warehouse));
        }

        [Fact]
        public void CartsStopHalfAsLongAtAWarehouse()
        {
            var game = new Game(SheetBalance(), 1) { EmitEvents = false };
            game.Nodes.Clear();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            var line = game.LineById(stable.LineId);
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 300f));
            game.DragTo(line, LineEnd.Tail, warehouse);
            var cart = line.Carts[0];

            Assert.Equal(game.CartDwell(line) * .5f, game.DwellAt(line, warehouse), 4);
            Assert.Equal(game.CartDwell(line), game.DwellAt(line, stable), 4);

            // 실제로 창고에 닿은 마차의 정차 시간도 절반
            float dwell = 0f;
            for (int step = 0; step < 400 && dwell == 0f; step++)
            {
                game.Step(.05f);
                if (Vec2.Distance(cart.Position, warehouse.Position) < .01f)
                {
                    dwell = cart.Dwell;
                }
            }

            Assert.Equal(game.CartDwell(line) * .5f, dwell, 4);
        }
    }
}
