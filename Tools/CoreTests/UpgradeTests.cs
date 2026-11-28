using System.IO;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class UpgradeTests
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
            // 코드 기본값이 아니라 시트에서 읽는지 보려고 업그레이드 값을 모두 지우고 시작함
            var balance = new Balance { STB_CAP_COST = 0f, STB_DWELL_STEP = 0f, WH_LINES_MAX = 0f, FORT_ATK_UP_SIDE = 0f, WH_BASE_LINES = 0f };
            BalanceSheet.ApplyTo(balance, data);
            return balance;
        }

        private static (Game Game, Node Stable, Line Line) Build()
        {
            var game = new Game(SheetBalance(), 1) { EmitEvents = false };
            game.Nodes.Clear();
            game.CheatAddTokens();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            game.Gold = 10000f;
            return (game, stable, game.LineById(stable.LineId));
        }

        // 시트 "마굿간·마차" 레벨표: 칸수 4→12, 속도 64→128, 상하차 0.45→0.225, 총비용 550
        [Fact]
        public void StableLevelsFollowTheSheetTable()
        {
            var (game, stable, line) = Build();
            foreach (var type in new[] { UpgradeType.CartCapacity, UpgradeType.CartSpeed, UpgradeType.CartDwell })
            {
                while (game.Upgrade(stable, type))
                {
                }

                Assert.Equal(4, Game.UpgradeLevel(stable, type));
            }

            Assert.Equal(12, game.CartCapacity(line));
            Assert.Equal(128f, game.CartSpeed(line), 3);
            Assert.Equal(.225f, game.CartDwell(line), 3);
            Assert.Equal(550f, 10000f - game.Gold);
        }

        [Fact]
        public void StableUpgradesApplyOnlyToTheirOwnLine()
        {
            var (game, stable, line) = Build();
            var other = game.Place(BuildKind.Stable, new Vec2(200f, 300f));

            Assert.True(game.Upgrade(stable, UpgradeType.CartCapacity));

            Assert.Equal(6, game.CartCapacity(line));
            Assert.Equal(4, game.CartCapacity(game.LineById(other.LineId)));
        }

        // 시트 "창고": 적재 6→18, 연결 노선 2→5, 총비용 350
        [Fact]
        public void WarehouseLevelsFollowTheSheetTable()
        {
            var (game, _, _) = Build();
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            Assert.Equal(2, game.WarehouseLineLimit(warehouse));
            Assert.Equal(6, game.WarehouseCapacity(warehouse));

            while (game.Upgrade(warehouse, UpgradeType.WarehouseCapacity) || game.Upgrade(warehouse, UpgradeType.WarehouseLines))
            {
            }

            Assert.Equal(18, game.WarehouseCapacity(warehouse));
            Assert.Equal(18, warehouse.SlotFood + warehouse.SlotWeapon);
            Assert.Equal(5, game.WarehouseLineLimit(warehouse));
            Assert.Equal(350f, 10000f - game.Gold);
        }

        [Fact]
        public void WarehouseRefusesAThirdLineUntilUpgraded()
        {
            var (game, _, first) = Build();
            var warehouse = game.Place(BuildKind.Warehouse, new Vec2(0f, 200f));
            var second = game.LineById(game.Place(BuildKind.Stable, new Vec2(-100f, 100f)).LineId);
            var third = game.LineById(game.Place(BuildKind.Stable, new Vec2(100f, 100f)).LineId);
            Assert.Null(game.DragTo(first, LineEnd.Tail, warehouse));
            Assert.Null(game.DragTo(second, LineEnd.Tail, warehouse));

            Assert.False(game.CanJoin(third, warehouse));
            Assert.True(game.Upgrade(warehouse, UpgradeType.WarehouseLines));
            Assert.True(game.CanJoin(third, warehouse));
        }

        // 시트 "요새": 두 업그레이드 총비용 600, 공격력 Lv5 525, 식량 간격 3.2초, 공격 간격 0.25초
        [Fact]
        public void FortLevelsFollowTheSheetTable()
        {
            var (game, _, _) = Build();
            var fort = new Node { Id = 900, Type = NodeType.Fort };
            game.Nodes.Add(fort);

            while (game.UpgradeFort(fort, true) || game.UpgradeFort(fort, false))
            {
            }

            Assert.Equal(525f, game.FortAttack(fort), 3);
            Assert.Equal(3.2f, game.FortFoodEvery(fort), 3);
            Assert.Equal(.25f, game.FortCooldown(fort), 3);
            Assert.Equal(600f, 10000f - game.Gold);
        }

        [Fact]
        public void UpgradeNeedsTheRightBuildingAndEnoughGold()
        {
            var (game, stable, _) = Build();
            Assert.False(game.Upgrade(stable, UpgradeType.WarehouseLines));
            game.Gold = 19f;
            Assert.False(game.Upgrade(stable, UpgradeType.CartCapacity));
            Assert.True(game.Upgrade(stable, UpgradeType.CartDwell));
            Assert.Equal(4f, game.Gold);
        }
    }
}
