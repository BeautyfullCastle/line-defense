using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class WarehouseStorageTests
    {
        private sealed class World
        {
            public Game Game;
            public Node Warehouse;
            private int _nextId = 1000;

            public World()
            {
                Game = new Game(new Balance(), 1) { EmitEvents = false };
                Game.Nodes.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Game.CheatAddTokens();
                }

                Warehouse = Game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            }

            public Node Add(NodeType type, float x, float y)
            {
                var node = new Node { Id = _nextId++, Type = type, Position = new Vec2(x, y) };
                Game.Nodes.Add(node);
                return node;
            }

            public Line Route(float x, float y, params Node[] stops)
            {
                var stable = Game.Place(BuildKind.Stable, new Vec2(x, y));
                var line = Game.LineById(stable.LineId);
                foreach (var stop in stops)
                {
                    Game.DragTo(line, LineEnd.Tail, stop);
                }

                Assert.Equal(stops.Length + 1, line.Nodes.Count);
                return line;
            }

            public int Quota(Res resource) => Game.WarehouseQuota(Warehouse, resource);
        }

        [Fact]
        public void TakesTheWholeCapacityWhenOnlyOneResourceCanArrive()
        {
            var world = new World();
            world.Route(-250f, 200f, world.Add(NodeType.Farm, -120f, 200f), world.Warehouse);

            Assert.Equal(6, world.Quota(Res.Food));
            Assert.Equal(0, world.Quota(Res.Weapon));
        }

        [Fact]
        public void SplitsByWhatTheFortsLackAndAlwaysKeepsAThirdForEach()
        {
            var world = new World();
            world.Route(-250f, 200f, world.Add(NodeType.Farm, -120f, 200f), world.Warehouse);
            var fort = world.Add(NodeType.Fort, 200f, 100f);
            fort.Food = fort.Weapon = 4;
            world.Route(250f, 300f, world.Add(NodeType.Forge, 150f, 300f), world.Warehouse, fort);
            Assert.Equal(3, world.Quota(Res.Food));
            Assert.Equal(3, world.Quota(Res.Weapon));

            fort.Weapon = 0;

            Assert.Equal(2, world.Quota(Res.Food));
            Assert.Equal(4, world.Quota(Res.Weapon));
        }

        [Fact]
        public void SwapsCargoWhenBothTheWarehouseAndTheCartAreFull()
        {
            var world = new World();
            world.Route(-250f, 200f, world.Add(NodeType.Farm, -120f, 200f), world.Warehouse);
            var fort = world.Add(NodeType.Fort, 200f, 100f);
            fort.Food = 4;
            var delivery = world.Route(-150f, 300f, world.Warehouse, fort);
            world.Warehouse.Weapon = 6;
            var cart = delivery.Carts[0];
            cart.Food = world.Game.CartCapacity(delivery);

            for (int step = 0; step < 400 && cart.Weapon == 0; step++)
            {
                world.Game.Step(.05f);
            }

            Assert.True(cart.Weapon > 0, "cart took no weapon");
            Assert.True(world.Warehouse.Food > 0, "cart left no food");
            Assert.True(world.Warehouse.Food + world.Warehouse.Weapon <= 6);
        }

        [Fact]
        public void NeverOverfillsAndBothResourcesReachTheFortThroughTheWarehouse()
        {
            var world = new World();
            var farm = world.Add(NodeType.Farm, -150f, 150f);
            var forge = world.Add(NodeType.Forge, -150f, 300f);
            var feeder = world.Route(-300f, 220f, farm, forge, world.Warehouse);
            var fort = world.Add(NodeType.Fort, 220f, 100f);
            var delivery = world.Route(220f, 300f, world.Warehouse, fort);
            world.Game.CheatInvincible = true;
            bool sawFood = false, sawWeapon = false;
            int lastFood = fort.Food;

            for (int step = 0; step < 6000; step++)
            {
                world.Game.Step(.05f);
                if (world.Game.Phase == Phase.Reward)
                {
                    world.Game.PickReward(world.Game.RewardChoices[0]);
                }

                Assert.InRange(world.Warehouse.Food + world.Warehouse.Weapon, 0, 6);
                Assert.True(world.Warehouse.Food >= 0 && world.Warehouse.Weapon >= 0);
                foreach (var line in new[] { feeder, delivery })
                {
                    foreach (var cart in line.Carts)
                    {
                        Assert.InRange(cart.Food + cart.Weapon, 0, world.Game.CartCapacity(line));
                    }
                }

                // 요새 보유분이 늘었으면 창고를 거쳐 도착한 것. 농장 하나는 소모보다 느려 많이 쌓이지는 않음
                sawFood |= fort.Food > lastFood;
                lastFood = fort.Food;
                sawWeapon |= fort.Weapon > 0;
            }

            Assert.True(sawFood, "food never arrived");
            Assert.True(sawWeapon, "weapon never arrived");
        }
    }
}
