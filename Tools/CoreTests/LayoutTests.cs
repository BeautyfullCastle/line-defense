using System;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class LayoutTests
    {
        // 노선은 성벽 그림의 안쪽 면에 닿지 않아야 함(노선 굵기 절반 3.5)
        private static bool InsideWall(Vec2 point) => WallShape.InsideInner(point, 3.5f);

        // 성벽 위 두 요새를 잇는 구간. 바깥으로 부푸는 꺾임점은 성벽 밖이라 쓰지 않아야 함
        [Fact]
        public void BendBetweenWallFortsStaysInsideWall()
        {
            var game = new Game(new Balance { SUPPLY_FIRST = 10000f }, 1) { EmitEvents = false };
            var left = game.SnapWall(new Vec2(-300f, 30f), out _);
            var right = game.SnapWall(new Vec2(150f, 5f), out _);
            var center = new Vec2(-75f, 300f);

            if (Game.Bend(left, right, center, out var bend))
            {
                Assert.True(InsideWall(bend), $"꺾임점 {bend.X},{bend.Y}가 성벽 밖");
            }
        }

        [Fact]
        public void LinePointsNeverLeaveTheWall()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var game = new Game(new Balance { SUPPLY_FIRST = 10000f, START_FORT = 4f }, seed) { EmitEvents = false };
                var forts = new[] { -380f, -120f, 140f, 360f }
                    .Select(x => game.Place(BuildKind.Fort, game.SnapWall(new Vec2(x, 0f), out _)))
                    .Where(node => node != null)
                    .ToList();
                var stable = new[] { new Vec2(0f, 250f), new Vec2(-150f, 300f), new Vec2(150f, 200f), new Vec2(0f, 120f) }
                    .Select(position => game.Place(BuildKind.Stable, position))
                    .FirstOrDefault(node => node != null);
                Assert.NotNull(stable);
                var line = game.Lines.Single(l => l.Nodes.Contains(stable.Id));
                foreach (var fort in forts)
                {
                    game.DragTo(line, LineEnd.Tail, fort);
                }

                Assert.All(line.Points, point => Assert.True(InsideWall(point.Position), $"시드 {seed}: 노선 점 {point.Position.X},{point.Position.Y}가 성벽 밖"));
            }
        }

        // 첫 침투로는 처음 생산 건물 가운데에서 성벽까지 가장 가까운 방향(성벽 원 중심에서 본 방향)에 생김
        [Fact]
        // 첫 침투로는 처음 생산 건물 쪽 성벽 지점에서 성벽을 따라 좌우 FirstRouteSpread 안에 무작위로 생김
        public void FirstRouteFacesTheFirstProducers()
        {
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int seed = 1; seed <= 200; seed++)
            {
                var game = new Game(new Balance { SUPPLY_FIRST = 10000f }, seed) { EmitEvents = false };
                var middle = new Vec2(game.Nodes.Average(node => node.Position.X), game.Nodes.Average(node => node.Position.Y));
                float facing = MathF.Atan2(middle.Y - Game.WallRadius, middle.X);
                float span = MathF.Asin(MathF.Min(1f, (game.HalfWidth - 80f) / Game.WallRadius));
                float reach = Game.FirstRouteSpread / WallShape.Middle(facing) + .001f;
                float low = Math.Clamp(facing - reach, -MathF.PI / 2f - span, -MathF.PI / 2f + span);
                float high = Math.Clamp(facing + reach, -MathF.PI / 2f - span, -MathF.PI / 2f + span);

                Assert.Single(game.Routes);
                float offset = (game.Routes[0].Angle - facing) * WallShape.Middle(facing);
                Assert.InRange(game.Routes[0].Angle, low, high);
                lowest = MathF.Min(lowest, offset);
                highest = MathF.Max(highest, offset);
            }

            // 무작위라 한쪽으로만 치우치지 않고 좌우로 고르게 퍼짐
            Assert.True(lowest < -120f && highest > 120f, $"좌우 퍼짐 {lowest:0} ~ {highest:0}");
        }

        [Fact]
        public void FortsStandInTheMiddleOfTheWallArt()
        {
            var game = new Game(new Balance { SUPPLY_FIRST = 10000f }, 1) { EmitEvents = false };
            foreach (float x in new[] { -380f, -200f, 0f, 150f, 390f })
            {
                var snapped = game.SnapWall(new Vec2(x, 0f), out _);
                float angle = WallShape.AngleOf(snapped);
                Assert.Equal(WallShape.Middle(angle), WallShape.DistanceOf(snapped), 2);
                Assert.True(WallShape.Inner(angle) < WallShape.DistanceOf(snapped) && WallShape.DistanceOf(snapped) < WallShape.Outer(angle));
            }
        }

        [Fact]
        public void MonstersStopOutsideTheWallArt()
        {
            var game = new Game(new Balance { SUPPLY_FIRST = 10000f }, 3) { EmitEvents = false, CheatInvincible = true };
            Assert.True(game.CheatJumpToWave(6));
            int reached = 0;
            for (int step = 0; step < 6000; step++)
            {
                game.Step(.05f);
                foreach (var monster in game.Monsters)
                {
                    float angle = WallShape.AngleOf(monster.Position);
                    float stop = WallShape.Outer(angle) + Game.MonsterStopGap * monster.Size;
                    float distance = WallShape.DistanceOf(monster.Position);
                    Assert.True(distance >= stop - 2f, $"몬스터가 성벽 그림 안으로 들어옴: {monster.Position.X},{monster.Position.Y}");
                    if (distance < stop + 2f)
                    {
                        reached++;
                    }
                }
            }

            Assert.True(reached > 0, "성벽까지 온 몬스터가 없어 시험이 확인한 것이 없음");
        }

        [Fact]
        public void FirstProducersSpawnInTheCenterCells()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var game = new Game(new Balance { SUPPLY_FIRST = 10000f, START_AREA_CELLS = 6f }, seed) { EmitEvents = false };
                float half = 6f * Game.GridCell * .5f;
                Assert.All(game.Nodes, node =>
                {
                    Assert.InRange(node.Position.X, -half, half);
                    Assert.InRange(node.Position.Y, game.Depth * .5f - half, game.Depth * .5f + half);
                });
            }
        }

        [Fact]
        public void FirstProducersSpawnWithinGap()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var game = new Game(new Balance { SUPPLY_FIRST = 10000f, START_PRODUCER_GAP = 150f }, seed) { EmitEvents = false };
                var farm = game.Nodes.Single(node => node.Type == NodeType.Farm);
                var forge = game.Nodes.Single(node => node.Type == NodeType.Forge);
                Assert.True(Vec2.Distance(farm.Position, forge.Position) <= 150f + 0.01f, $"시드 {seed}");
            }
        }
    }
}
