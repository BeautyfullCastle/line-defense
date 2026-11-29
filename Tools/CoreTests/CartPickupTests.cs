using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class CartPickupTests
    {
        // 마굿간 - 창고 - 가까운 생산 건물 - 끝 생산 건물 순서의 곧은 노선
        private sealed class World
        {
            public readonly Game Game;
            public readonly Line Line;
            public readonly Cart Cart;
            public readonly Node Warehouse, Near, Far;

            public World(Balance balance, NodeType far = NodeType.Farm)
            {
                Game = new Game(balance, 1) { EmitEvents = false };
                Game.Nodes.Clear();
                var stable = Game.Place(BuildKind.Stable, new Vec2(-300f, 300f));
                Line = Game.LineById(stable.LineId);
                Warehouse = Add(1000, NodeType.Warehouse, -150f);
                Near = Add(1001, NodeType.Farm, 0f);
                Far = Add(1002, far, 150f);
                Assert.Equal(4, Line.Nodes.Count);
                Cart = Line.Carts[0];
            }

            private Node Add(int id, NodeType type, float x)
            {
                var node = new Node { Id = id, Type = type, Position = new Vec2(x, 300f) };
                Game.Nodes.Add(node);
                Game.DragTo(Line, LineEnd.Tail, node);
                return node;
            }

            // 마차가 정거장에 닿은 틱까지 진행함
            public void RunUntilArrival(Node stop)
            {
                for (int step = 0; step < 2000; step++)
                {
                    int target = Cart.PointIndex;
                    bool headingThere = Line.Points[target].NodeId == stop.Id;
                    Game.Step(.05f);
                    if (headingThere && Cart.PointIndex != target)
                    {
                        return;
                    }
                }

                Assert.Fail("cart never arrived");
            }
        }

        // 생산과 보급, 침공을 멈춰 재고를 시험이 정한 대로 둠
        private static Balance Still() => new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f, PROD_RATE = 10000f, PRODUCER_EVERY = 10000f, WH_BASE_CAP = 6f };

        // 창고에 빈 자리가 2개라 마차가 2개만 필요한 상태에서 바깥쪽으로 가까운 생산 건물에 닿음
        private static World ArrivingWithRoomForTwo(int nearStock, int farStock, NodeType far = NodeType.Farm)
        {
            var world = new World(Still(), far);
            // 두 자원을 받는 창고는 몫이 3개씩이라 하나씩 넣어야 식량과 무기를 모두 더 받음
            world.Warehouse.Food = far == NodeType.Forge ? 2 : 4;
            world.Warehouse.Weapon = far == NodeType.Forge ? 2 : 0;
            world.Near.Stock = nearStock;
            world.Far.Stock = farStock;
            world.RunUntilArrival(world.Near);
            return world;
        }

        [Fact]
        public void ACartLeavesTheLoadToAFullerProducerFartherOn()
        {
            var world = ArrivingWithRoomForTwo(2, 4);

            Assert.Equal(0, world.Cart.Food);
            Assert.Equal(2, world.Near.Stock);

            world.RunUntilArrival(world.Far);

            Assert.Equal(2, world.Cart.Food);
            Assert.Equal(2, world.Far.Stock);
        }

        [Theory]
        [InlineData(4, 2)]
        [InlineData(4, 0)]
        public void ACartLoadsHereWhenThisProducerHoldsMore(int nearStock, int farStock)
        {
            var world = ArrivingWithRoomForTwo(nearStock, farStock);

            Assert.Equal(2, world.Cart.Food);
        }

        [Fact]
        public void EqualStocksAreSharedBetweenBothProducers()
        {
            var world = ArrivingWithRoomForTwo(3, 3);

            // 한 개는 이곳(같을 때), 한 개는 그 뒤 재고가 더 많아진 끝에서
            Assert.Equal(1, world.Cart.Food);
        }

        [Fact]
        public void AProducerOfTheOtherResourceDoesNotHoldBackTheLoad()
        {
            var world = ArrivingWithRoomForTwo(2, 4, NodeType.Forge);

            Assert.True(world.Cart.Food > 0);
        }

        // 창고가 천천히 비어 거의 가득 찬 상태가 이어져도 두 농장을 모두 들러 실음
        [Fact]
        public void TheFarProducerIsNotStarvedWhileTheWarehouseStaysNearlyFull()
        {
            var world = new World(new Balance { SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f, PRODUCER_EVERY = 10000f });
            int nearTaken = 0, farTaken = 0;
            float drain = 0f;
            for (int step = 0; step < 12000; step++)
            {
                int near = world.Near.Stock, far = world.Far.Stock;
                world.Game.Step(.05f);
                nearTaken += System.Math.Max(0, near - world.Near.Stock);
                farTaken += System.Math.Max(0, far - world.Far.Stock);
                drain += .05f;
                if (drain >= 8f)
                {
                    drain = 0f;
                    world.Warehouse.Food = System.Math.Max(0, world.Warehouse.Food - 1);
                }
            }

            Assert.True(farTaken * 3 >= nearTaken + farTaken, $"near {nearTaken}, far {farTaken}");
        }
    }
}
