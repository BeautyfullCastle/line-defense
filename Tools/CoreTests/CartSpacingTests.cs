using System.Linq;
using LineDefense.Core;
using Xunit;

namespace CoreTests
{
    public class CartSpacingTests
    {
        private static (Game Game, Line Line, Node Farm, Node Forge) Build()
        {
            var game = new Game(new Balance(), 1) { EmitEvents = false };
            game.Nodes.Clear();
            game.CheatAddTokens();
            var stable = game.Place(BuildKind.Stable, new Vec2(-200f, 300f));
            var farm = new Node { Id = 1000, Type = NodeType.Farm, Position = new Vec2(0f, 300f) };
            var forge = new Node { Id = 1001, Type = NodeType.Forge, Position = new Vec2(200f, 200f) };
            game.Nodes.Add(farm);
            game.Nodes.Add(forge);
            return (game, game.LineById(stable.LineId), farm, forge);
        }

        private static void Connect(Game game, Line line, params Node[] stops)
        {
            foreach (var stop in stops)
            {
                game.DragTo(line, LineEnd.Tail, stop);
            }
        }

        private static void Run(Game game, float seconds)
        {
            for (int step = 0; step < seconds / .05f; step++)
            {
                game.Step(.05f);
            }
        }

        // 같은 방향으로 가는 두 마차가 한 대처럼 겹쳐 있던 시간의 비율
        private static float StackedShare(Game game, Line line, float seconds)
        {
            int stacked = 0, steps = (int)(seconds / .05f);
            for (int step = 0; step < steps; step++)
            {
                game.Step(.05f);
                var first = line.Carts[0];
                var second = line.Carts[1];
                if (first.Direction == second.Direction && Vec2.Distance(first.Position, second.Position) < 10f)
                {
                    stacked++;
                }
            }

            return stacked / (float)steps;
        }

        [Fact]
        public void CartAddedBeforeTheLineIsConnectedDoesNotStayStacked()
        {
            var (game, line, farm, forge) = Build();
            Assert.True(game.AddCart(line));
            Run(game, 2f);

            Connect(game, line, farm, forge);

            Assert.InRange(StackedShare(game, line, 20f), 0f, .1f);
        }

        [Fact]
        public void CartsSeparateAgainAfterTheLineIsReset()
        {
            var (game, line, farm, forge) = Build();
            Connect(game, line, farm, forge);
            Run(game, 2f);
            Assert.True(game.AddCart(line));
            Run(game, 3f);

            game.ResetLine(line);
            Run(game, 1f);
            Connect(game, line, farm, forge);

            Assert.InRange(StackedShare(game, line, 20f), 0f, .1f);
        }

        [Fact]
        public void EveryCartKeepsMovingOnALoopWithManyCarts()
        {
            var (game, line, farm, forge) = Build();
            for (int i = 0; i < 2; i++)
            {
                game.CheatAddTokens();
            }

            while (line.Carts.Count < 3 && game.AddCart(line))
            {
            }

            Connect(game, line, farm, forge);
            game.DragTo(line, LineEnd.Tail, game.NodeById(line.Id));
            Assert.True(line.Loop);
            var travelled = new float[line.Carts.Count];
            var previous = line.Carts.Select(cart => cart.Position).ToArray();
            for (int step = 0; step < 600; step++)
            {
                game.Step(.05f);
                for (int i = 0; i < travelled.Length; i++)
                {
                    travelled[i] += Vec2.Distance(previous[i], line.Carts[i].Position);
                    previous[i] = line.Carts[i].Position;
                }
            }

            // 간격을 두느라 영영 서 있는 마차가 없어야 함(30초 동안 한 바퀴 이상)
            Assert.All(travelled, distance => Assert.True(distance > 700f, "travelled " + distance));
        }
    }
}
