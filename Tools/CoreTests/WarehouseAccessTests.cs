using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class WarehouseAccessTests
    {
        [Fact]
        public void TheGameStartsWithTheSheetsWarehousePermitsAndLineLimit()
        {
            var game = new Game(DefaultSheet.Balance(), 1) { EmitEvents = false };
            var sheet = game.Balance;

            Assert.Equal(Game.RoundToInt(sheet.START_WAREHOUSE), game.WarehouseTokens);
            game.Nodes.Clear();
            game.CheatAddTokens();
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            Assert.NotNull(warehouse);
            Assert.Equal(Game.RoundToInt(sheet.WH_BASE_LINES), game.WarehouseLineLimit(warehouse));
        }

        [Fact]
        public void CartsStopShorterAtAWarehouse()
        {
            var game = new Game(new Balance { DWELL = .45f, WH_DWELL_RATE = .5f }, 1) { EmitEvents = false };
            game.Nodes.Clear();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            var line = game.LineById(stable.LineId);
            game.CheatAddTokens();
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 300f));
            game.DragTo(line, LineEnd.Tail, warehouse);
            var cart = line.Carts[0];

            Assert.Equal(game.CartDwell(line) * .5f, game.DwellAt(line, warehouse), 4);
            Assert.Equal(game.CartDwell(line), game.DwellAt(line, stable), 4);

            // 실제로 창고에 짐을 내린 마차의 정차 시간도 절반
            warehouse.Food = 1;
            cart.Food = 2;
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
