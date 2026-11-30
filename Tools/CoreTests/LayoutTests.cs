using System;
using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class LayoutTests
    {
        private static bool InsideWall(Vec2 point) =>
            Vec2.Distance(point, new Vec2(0f, Game.WallRadius)) <= Game.WallRadius + 5f;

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
        public void FirstRouteFacesTheFirstProducers()
        {
            for (int seed = 1; seed <= 100; seed++)
            {
                var game = new Game(new Balance { SUPPLY_FIRST = 10000f }, seed) { EmitEvents = false };
                var middle = new Vec2(game.Nodes.Average(node => node.Position.X), game.Nodes.Average(node => node.Position.Y));
                float expected = MathF.Atan2(middle.Y - Game.WallRadius, middle.X);
                float span = MathF.Asin(MathF.Min(1f, (game.HalfWidth - 80f) / Game.WallRadius));
                expected = Math.Clamp(expected, -MathF.PI / 2f - span, -MathF.PI / 2f + span);

                Assert.Single(game.Routes);
                Assert.Equal(expected, game.Routes[0].Angle, 4);
            }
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
