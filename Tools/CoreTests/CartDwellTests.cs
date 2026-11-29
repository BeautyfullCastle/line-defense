using System;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class CartDwellTests
    {
        private const float Dwell = .9f;

        private sealed class World
        {
            public readonly Game Game;
            public readonly Line Line;
            public readonly Cart Cart;
            public readonly Node Stable, Stop;

            // 마굿간에서 정거장 하나까지 곧게 이은 노선. extra가 있으면 그 뒤에 이어 붙임
            public World(NodeType stopType, NodeType? extra = null)
            {
                Game = new Game(new Balance { DWELL = Dwell, WH_DWELL_RATE = .5f, SUPPLY_FIRST = 10000f, FIRST_WAVE = 10000f, PROD_RATE = 10000f, FORT_FOOD_EVERY = 10000f }, 1) { EmitEvents = false };
                Game.Nodes.Clear();
                Stable = Game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
                Line = Game.LineById(Stable.LineId);
                Stop = Add(1000, stopType, new Vec2(0f, 300f));
                Game.DragTo(Line, LineEnd.Tail, Stop);
                if (extra != null)
                {
                    Game.DragTo(Line, LineEnd.Tail, Add(1001, extra.Value, new Vec2(200f, 300f)));
                }

                Assert.Equal(extra == null ? 2 : 3, Line.Nodes.Count);
                Cart = Line.Carts[0];
            }

            private Node Add(int id, NodeType type, Vec2 position)
            {
                var node = new Node { Id = id, Type = type, Position = position };
                Game.Nodes.Add(node);
                return node;
            }

            // 마차가 정거장에 닿은 틱까지 진행하고 그때 정해진 정차 시간을 돌려줌
            public float DwellOnArrival(Node stop)
            {
                for (int step = 0; step < 600; step++)
                {
                    int target = Cart.PointIndex;
                    bool headingThere = Line.Points[target].NodeId == stop.Id;
                    Game.Step(.05f);
                    // 마차는 점에 닿은 틱에 다음 점을 목표로 바꿈
                    if (headingThere && Cart.PointIndex != target)
                    {
                        return Cart.Dwell;
                    }
                }

                throw new InvalidOperationException("cart never arrived");
            }
        }

        [Fact]
        public void AFullCartDoesNotStopAtAProducer()
        {
            var world = new World(NodeType.Farm, NodeType.Fort);
            world.Stop.Stock = 4;
            world.Cart.Weapon = world.Game.CartCapacity(world.Cart);

            Assert.Equal(0f, world.DwellOnArrival(world.Stop));
            Assert.Equal(4, world.Stop.Stock);
        }

        [Fact]
        public void ACartDoesNotStopAtAnEmptyProducer()
        {
            var world = new World(NodeType.Farm, NodeType.Fort);

            Assert.Equal(0f, world.DwellOnArrival(world.Stop));
        }

        [Fact]
        public void ACartStopsWhenItLoads()
        {
            var world = new World(NodeType.Farm, NodeType.Fort);
            world.Stop.Stock = 4;

            Assert.Equal(Dwell, world.DwellOnArrival(world.Stop), 4);
            Assert.True(world.Cart.Food > 0);
        }

        [Fact]
        public void ACartStopsAtAFortOnlyWhenItDelivers()
        {
            var delivering = new World(NodeType.Fort);
            delivering.Cart.Food = 2;
            Assert.Equal(Dwell, delivering.DwellOnArrival(delivering.Stop), 4);
            Assert.Equal(2, delivering.Stop.Food);

            var empty = new World(NodeType.Fort);
            Assert.Equal(0f, empty.DwellOnArrival(empty.Stop));

            // 요새가 가득 차 내리지 못하면 멈추지 않음
            var refused = new World(NodeType.Fort);
            refused.Stop.Food = 4;
            refused.Cart.Food = 2;
            Assert.Equal(0f, refused.DwellOnArrival(refused.Stop));
            Assert.Equal(2, refused.Cart.Food);
        }

        [Fact]
        public void ACartDoesNotStopAtAnEmptyWarehouseOrAtItsStable()
        {
            var world = new World(NodeType.Warehouse);

            Assert.Equal(0f, world.DwellOnArrival(world.Stop));
            Assert.Equal(0f, world.DwellOnArrival(world.Stable));
        }

        [Fact]
        public void PassingWithoutWorkSavesTime()
        {
            // 일이 없는 마차는 정거장에서 쉬지 않으므로 달린 거리가 속도 × 시간과 같음
            var world = new World(NodeType.Farm, NodeType.Warehouse);
            for (int step = 0; step < 20; step++)
            {
                world.Game.Step(.05f);
            }

            var previous = world.Cart.Position;
            float travelled = 0f;
            for (int step = 0; step < 400; step++)
            {
                world.Game.Step(.05f);
                travelled += Vec2.Distance(previous, world.Cart.Position);
                previous = world.Cart.Position;
            }

            // 방향을 바꾸는 틱에는 직선거리가 조금 짧게 재짐
            Assert.InRange(travelled, world.Game.CartSpeed(world.Line) * 20f * .97f, world.Game.CartSpeed(world.Line) * 20f + 1f);
        }
    }
}
