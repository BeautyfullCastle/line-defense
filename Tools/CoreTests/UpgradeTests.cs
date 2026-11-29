using System;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class UpgradeTests
    {
        private static (Game Game, Node Stable, Line Line) Build(Balance balance = null)
        {
            var game = new Game(balance ?? DefaultSheet.Balance(), 1) { EmitEvents = false };
            game.Nodes.Clear();
            game.CheatAddTokens();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            game.Gold = 100000f;
            return (game, stable, game.LineById(stable.LineId));
        }

        private static int Levels(float max) => Game.RoundToInt(max);

        // 0레벨부터 levels번 올리는 총비용. 레벨 level의 비용은 1레벨 비용 + 레벨당 증가 × level
        private static int TotalCost(float cost, float costUp, float levels)
        {
            int total = 0;
            for (int level = 0; level < Levels(levels); level++)
            {
                total += Game.RoundToInt(cost + costUp * level);
            }

            return total;
        }

        [Fact]
        public void StableLevelsFollowTheSheetTable()
        {
            var (game, stable, line) = Build();
            var sheet = game.Balance;
            foreach (var type in new[] { UpgradeType.CartSpeed, UpgradeType.CartDwell })
            {
                while (game.Upgrade(stable, type))
                {
                }

                Assert.Equal(game.MaxUpgradeLevel(type), Game.UpgradeLevel(stable, type));
            }

            Assert.Equal(sheet.CART_BASE_SPEED * (1f + sheet.STB_SPEED_STEP * Levels(sheet.STB_SPEED_MAX)), game.CartSpeed(line), 3);
            Assert.Equal(sheet.DWELL / (1f + sheet.STB_DWELL_STEP * Levels(sheet.STB_DWELL_MAX)), game.CartDwell(line), 3);
            Assert.Equal(
                TotalCost(sheet.STB_SPEED_COST, sheet.STB_SPEED_COSTUP, sheet.STB_SPEED_MAX) + TotalCost(sheet.STB_DWELL_COST, sheet.STB_DWELL_COSTUP, sheet.STB_DWELL_MAX),
                (int)Math.Round(100000f - game.Gold));
        }

        [Fact]
        public void EachCapacityUpgradeAddsTheSheetStep()
        {
            var (game, _, line) = Build();
            var sheet = game.Balance;
            var cart = line.Carts[0];
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            for (int level = 1; level <= Levels(sheet.STB_CAP_MAX); level++)
            {
                Assert.True(game.UpgradeCart(cart));
                Assert.Equal(Game.RoundToInt(sheet.CART_BASE_CAP + sheet.STB_CAP_STEP * level), game.CartCapacity(cart));
            }

            Assert.Equal(TotalCost(sheet.STB_CAP_COST, sheet.STB_CAP_COSTUP, sheet.STB_CAP_MAX), (int)Math.Round(100000f - game.Gold));
            for (int level = 1; level <= Levels(sheet.WH_CAP_MAX); level++)
            {
                Assert.True(game.Upgrade(warehouse, UpgradeType.WarehouseCapacity));
                Assert.Equal(Game.RoundToInt(sheet.WH_BASE_CAP + sheet.WH_CAP_STEP * level), game.WarehouseCapacity(warehouse));
            }

            Assert.False(game.UpgradeCart(cart));
            Assert.False(game.Upgrade(warehouse, UpgradeType.WarehouseCapacity));
        }

        [Fact]
        public void CartUpgradeAppliesOnlyToThatCartAndEachCartPaysItsOwnPrice()
        {
            var (game, stable, line) = Build(new Balance { CART_BASE_CAP = 4f, STB_CAP_STEP = 1f, STB_CAP_MAX = 8f, STB_CAP_COST = 18f, STB_CAP_COSTUP = 2f });
            Assert.True(game.AddCart(line));
            var first = line.Carts[0];
            var second = line.Carts[1];

            Assert.True(game.UpgradeCart(first));
            Assert.True(game.UpgradeCart(first));

            Assert.Equal(6, game.CartCapacity(first));
            Assert.Equal(4, game.CartCapacity(second));
            Assert.Equal(22, game.CartCapacityCost(first));
            Assert.Equal(18, game.CartCapacityCost(second));
            // 마차 칸수는 건물 업그레이드가 아니라서 마굿간으로는 올릴 수 없음
            Assert.False(game.Upgrade(stable, UpgradeType.CartCapacity));

            // 노선을 초기화해도 마차의 칸수는 남고, 새로 추가한 마차는 처음 칸수로 시작함
            game.ResetLine(line);
            game.CheatAddTokens();
            Assert.True(game.AddCart(line));
            Assert.Equal(6, game.CartCapacity(first));
            Assert.Equal(4, game.CartCapacity(line.Carts[2]));
        }

        [Fact]
        public void WarehouseLevelsFollowTheSheetTable()
        {
            var (game, _, _) = Build();
            var sheet = game.Balance;
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            Assert.Equal(Game.RoundToInt(sheet.WH_BASE_LINES), game.WarehouseLineLimit(warehouse));
            Assert.Equal(Game.RoundToInt(sheet.WH_BASE_CAP), game.WarehouseCapacity(warehouse));

            while (game.Upgrade(warehouse, UpgradeType.WarehouseCapacity) || game.Upgrade(warehouse, UpgradeType.WarehouseLines))
            {
            }

            Assert.Equal(Game.RoundToInt(sheet.WH_BASE_CAP + sheet.WH_CAP_STEP * Levels(sheet.WH_CAP_MAX)), game.WarehouseCapacity(warehouse));
            Assert.Equal(Game.RoundToInt(sheet.WH_BASE_LINES + sheet.WH_LINES_STEP * Levels(sheet.WH_LINES_MAX)), game.WarehouseLineLimit(warehouse));
            Assert.Equal(
                TotalCost(sheet.WH_CAP_COST, sheet.WH_CAP_COSTUP, sheet.WH_CAP_MAX) + TotalCost(sheet.WH_LINES_COST, sheet.WH_LINES_COSTUP, sheet.WH_LINES_MAX),
                (int)Math.Round(100000f - game.Gold));
        }

        [Fact]
        public void WarehouseRefusesAFourthLineUntilUpgraded()
        {
            var (game, _, first) = Build(new Balance { WH_BASE_LINES = 3f, WH_LINES_STEP = 1f, WH_LINES_MAX = 3f });
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            var second = game.LineById(game.Place(BuildKind.Stable, new Vec2(-100f, 100f)).LineId);
            var third = game.LineById(game.Place(BuildKind.Stable, new Vec2(100f, 100f)).LineId);
            game.CheatAddTokens();
            var fourth = game.LineById(game.Place(BuildKind.Stable, new Vec2(200f, 200f)).LineId);
            Assert.Null(game.DragTo(first, LineEnd.Tail, warehouse));
            Assert.Null(game.DragTo(second, LineEnd.Tail, warehouse));

            Assert.Null(game.DragTo(third, LineEnd.Tail, warehouse));

            Assert.False(game.CanJoin(fourth, warehouse));
            Assert.True(game.Upgrade(warehouse, UpgradeType.WarehouseLines));
            Assert.True(game.CanJoin(fourth, warehouse));
        }

        [Fact]
        public void FortLevelsFollowTheSheetTable()
        {
            var (game, _, _) = Build();
            var sheet = game.Balance;
            var fort = new Node { Id = 900, Type = NodeType.Fort };
            game.Nodes.Add(fort);

            while (game.UpgradeFort(fort, true) || game.UpgradeFort(fort, false))
            {
            }

            int attack = Levels(sheet.FORT_ATK_UP_MAX), speed = Levels(sheet.FORT_SPD_UP_MAX);
            Assert.Equal(sheet.FORT_ATK * (1f + sheet.FORT_ATK_UP_STEP * attack), game.FortAttack(fort), 3);
            Assert.Equal(sheet.FORT_FOOD_EVERY / (1f + sheet.FORT_ATK_UP_SIDE * attack), game.FortFoodEvery(fort), 3);
            Assert.Equal(sheet.FORT_CD / (1f + sheet.FORT_SPD_UP_STEP * speed), game.FortCooldown(fort), 3);
            Assert.Equal(
                TotalCost(sheet.FORT_ATK_UP_COST, sheet.FORT_ATK_UP_COSTUP, sheet.FORT_ATK_UP_MAX) + TotalCost(sheet.FORT_SPD_UP_COST, sheet.FORT_SPD_UP_COSTUP, sheet.FORT_SPD_UP_MAX),
                (int)Math.Round(100000f - game.Gold));
        }

        [Fact]
        public void UpgradeNeedsTheRightBuildingAndEnoughGold()
        {
            var (game, stable, _) = Build(new Balance { STB_CAP_COST = 18f, STB_CAP_COSTUP = 2f, STB_DWELL_COST = 15f, STB_DWELL_COSTUP = 15f });
            Assert.False(game.Upgrade(stable, UpgradeType.WarehouseLines));
            game.Gold = 17f;
            Assert.False(game.UpgradeCart(game.Lines[0].Carts[0]));
            Assert.True(game.Upgrade(stable, UpgradeType.CartDwell));
            Assert.Equal(2f, game.Gold);
        }
    }
}
