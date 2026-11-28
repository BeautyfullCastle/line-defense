using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class CartPlannerTests
    {
        // 마굿간 → 첫 번째 → 두 번째 … 순서의 노선 하나만 있는 게임을 만듦
        private static (Game Game, Cart Cart, Node[] Stops) Build(params NodeType[] types)
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false };
            game.Nodes.Clear();
            game.CheatAddTokens();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            var line = game.LineById(stable.LineId);
            var stops = types.Select((type, i) => new Node { Id = 1000 + i, Type = type, Position = new Vec2(-120f + 90f * i, 300f) }).ToArray();
            foreach (var stop in stops)
            {
                game.Nodes.Add(stop);
                game.DragTo(line, LineEnd.Tail, stop);
            }

            Assert.Equal(types.Length + 1, line.Nodes.Count);
            return (game, line.Carts[0], stops);
        }

        // 마차가 조건을 만족할 때까지 진행함. 시험하는 값이 바뀌지 않게 생산은 막음
        private static void RunUntil(Game game, System.Func<bool> done)
        {
            for (int step = 0; step < 600 && !done(); step++)
            {
                foreach (var node in game.Nodes)
                {
                    node.ProdTimer = 0f;
                }

                game.Step(.05f);
            }

            Assert.True(done(), "cart did not arrive in time");
        }

        [Fact]
        public void LeavesRoomForTheForgeAheadInsteadOfFillingWithFood()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Forge, NodeType.Fort);
            Node farm = stops[0], forge = stops[1];
            farm.Stock = forge.Stock = 4;

            RunUntil(game, () => forge.Stock < 4);

            Assert.True(cart.Food > 0, "food " + cart.Food);
            Assert.True(cart.Weapon > 0, "weapon " + cart.Weapon);
            Assert.True(cart.Food + cart.Weapon <= game.CartCapacity(game.Lines[0]));
        }

        [Fact]
        public void GivesMostRoomToTheResourceTheFortLacks()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Forge, NodeType.Fort);
            Node farm = stops[0], forge = stops[1], fort = stops[2];
            farm.Stock = forge.Stock = 4;
            fort.Food = 4;

            RunUntil(game, () => forge.Stock < 4);

            Assert.True(cart.Weapon > cart.Food, $"food {cart.Food} weapon {cart.Weapon}");
        }

        [Fact]
        public void FillsUpWhenTheLineHasOnlyOneProducer()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Fort);
            Node farm = stops[0];
            farm.Stock = 4;

            RunUntil(game, () => farm.Stock < 4);

            Assert.Equal(game.CartCapacity(game.Lines[0]), cart.Food);
        }

        [Fact]
        public void FillsTheCartForTheWarehouseWhenNoFortIsOnTheRoute()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Warehouse, NodeType.Forge);
            Node farm = stops[0], warehouse = stops[1];
            warehouse.SlotFood = warehouse.SlotWeapon = 6;
            farm.Stock = 4;

            RunUntil(game, () => farm.Stock < 4);

            // 노선에 대장간도 있지만 창고 너머라서 식량 자리를 절반으로 줄이지 않음
            Assert.Equal(game.CartCapacity(game.Lines[0]), cart.Food);
        }

        [Fact]
        public void StockpilesInTheWarehouseUntilItsSlotsAreFull()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Warehouse);
            Node farm = stops[0], warehouse = stops[1];
            warehouse.SlotFood = 6;

            for (int step = 0; step < 3000; step++)
            {
                farm.Stock = 4;
                game.Step(.05f);
                if (game.Phase != Phase.Countdown)
                {
                    break;
                }
            }

            Assert.Equal(6, warehouse.Food);
            // 창고가 가득 차면 내리지 못할 짐은 더 싣지 않음
            Assert.Equal(0, cart.Food);
        }

        [Fact]
        public void TakesNothingForAWarehouseWithNoRoom()
        {
            var (game, cart, stops) = Build(NodeType.Farm, NodeType.Warehouse);
            Node farm = stops[0], warehouse = stops[1];
            warehouse.SlotFood = warehouse.Food = 6;
            farm.Stock = 4;

            // 마차가 농장을 지나 창고에 닿을 만큼 진행
            for (int step = 0; step < 200; step++)
            {
                farm.ProdTimer = 0f;
                game.Step(.05f);
            }

            Assert.Equal(4, farm.Stock);
            Assert.Equal(0, cart.Food);
        }

        [Fact]
        public void LoadNeverExceedsCapacityWhileTheBotPlays()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var game = new Game(new Balance(), seed) { EmitEvents = false };
                var bot = new Bot(game);
                for (int step = 0; !game.Over && step < 12000; step++)
                {
                    game.Step(.05f);
                    if (game.Phase == Phase.Reward)
                    {
                        game.PickReward(bot.ChooseReward());
                    }

                    if (step % 5 == 0)
                    {
                        bot.Act(1);
                    }

                    foreach (var (line, cart) in game.Lines.SelectMany(owner => owner.Carts.Select(item => (owner, item))))
                    {
                        Assert.InRange(cart.Food, 0, game.CartCapacity(line));
                        Assert.InRange(cart.Weapon, 0, game.CartCapacity(line) - cart.Food);
                    }
                }
            }
        }
    }
}
