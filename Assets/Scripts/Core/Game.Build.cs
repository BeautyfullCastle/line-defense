using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    // 영역 계산과 건설 명령
    public sealed partial class Game
    {
        // ---------- 영역 ----------

        /// <summary>요새는 성벽 위에만 지을 수 있어 위치를 성벽 그림의 두께 가운데로 끌어당깁니다.</summary>
        public Vec2 SnapWall(Vec2 point, out float off)
        {
            float angle = WallShape.AngleOf(point), radius = WallShape.Middle(angle);
            off = MathF.Abs(WallShape.DistanceOf(point) - radius);
            return WallShape.Point(angle, radius);
        }

        /// <summary>노선이 성벽 그림과 겹치지 않게 성벽 안쪽 면에서 띄우는 거리입니다. 노선 굵기(7)의 절반보다 큽니다.</summary>
        public const float LineWallGap = 6f;

        /// <summary>
        /// 노선이 이 정거장에 닿는 점입니다. 성벽 위의 요새는 성벽 안쪽 면 바로 안쪽에서 노선이 끝나 노선이 성벽 그림을 덮지 않습니다.
        /// </summary>
        public static Vec2 LinePosition(Node node)
        {
            if (node.Type != NodeType.Fort)
            {
                return node.Position;
            }

            float angle = WallShape.AngleOf(node.Position);
            return WallShape.Point(angle, MathF.Min(WallShape.DistanceOf(node.Position), WallShape.Inner(angle) - LineWallGap));
        }

        /// <summary>개척지 안인지 확인합니다. 개척지는 성벽 안쪽 면의 안과 |x|&lt;HW, y&lt;D의 교집합입니다.</summary>
        public bool Inside(Vec2 point, float padding = 0f) =>
            WallShape.InsideInner(point, padding) && MathF.Abs(point.X) < HalfWidth - padding && point.Y < Depth - padding;

        /// <summary>첫 침투로가 처음 생산 건물 쪽 성벽 지점에서 성벽을 따라 좌우로 벗어날 수 있는 거리(월드 단위)입니다.</summary>
        public const float FirstRouteSpread = 200f;

        /// <summary>침투로 각도를 정합니다. 첫 침투로는 처음 생산 건물 쪽 성벽 근처(좌우 FirstRouteSpread 안)에, 그다음부터는 위쪽 반원 안 무작위 위치에 둡니다.</summary>
        private float AddRoute(bool first)
        {
            float span = MathF.Asin(MathF.Min(1f, (HalfWidth - 80f) / WallRadius)), upwardAngle = -MathF.PI / 2f;
            float best = upwardAngle;
            if (!first)
            {
                // 기존 침투로에서 가장 먼 곳을 고르면 침투로가 양 끝으로 갈라져 요새가 흩어지므로 무작위로 둠
                best = upwardAngle + RandomRange(-span, span);
            }
            else
            {
                // 첫 침투로는 처음 생산 건물들의 가운데에서 성벽까지 가장 짧은 직선 방향(성벽 원 중심에서 그 점을 지나는 방향)에 둠
                float x = 0f, y = 0f;
                int count = 0;
                foreach (var node in Nodes)
                {
                    x += node.Position.X;
                    y += node.Position.Y;
                    count++;
                }

                if (count > 0)
                {
                    best = MathF.Atan2(y / count - WallRadius, x / count);
                    // 그 지점에서 성벽을 따라 좌우 FirstRouteSpread 안의 무작위 위치로 옮김
                    best += RandomRange(-FirstRouteSpread, FirstRouteSpread) / WallShape.Middle(best);
                    best = MathF.Max(upwardAngle - span, MathF.Min(upwardAngle + span, best));
                }
                else
                {
                    best += RandomRange(-span, span) * .5f;
                }
            }

            Routes.Add(new Route { Angle = best, Born = ElapsedTime, OpenedWave = first ? -10 : Wave });
            return best;
        }

        /// <summary>바닥 격자 한 칸의 크기(월드 단위)입니다. 화면의 격자선과 같습니다.</summary>
        public const float GridCell = 40f;

        /// <summary>
        /// 생산 건물 하나를 개척지 안 빈 곳에 세웁니다. near가 있으면 그 위치에서 maxDistance 안에만,
        /// areaHalf가 있으면 개척지 가운데에서 가로·세로 areaHalf 안에만 세웁니다.
        /// </summary>
        private void SpawnProducer(NodeType type, Node near = null, float maxDistance = 0f, float areaHalf = 0f)
        {
            float centerY = Depth * .5f;
            for (int i = 0; i < 120; i++)
            {
                var position = areaHalf > 0f
                    ? new Vec2(RandomRange(-areaHalf, areaHalf), centerY + RandomRange(-areaHalf, areaHalf))
                    : new Vec2(RandomRange(-HalfWidth + 40f, HalfWidth - 40f), RandomRange(20f, Depth - 30f));
                if (near != null)
                {
                    // 기준 건물 둘레의 원 안에서 고름. 개척지 판정은 아래에서 같이 함
                    float angle = RandomRange(0f, MathF.PI * 2f), radius = RandomRange(0f, maxDistance);
                    position = near.Position + new Vec2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
                }

                bool outsideArea = areaHalf > 0f && (MathF.Abs(position.X) > areaHalf || MathF.Abs(position.Y - centerY) > areaHalf);
                if (outsideArea || !Inside(position, 40f) || !FarFromAll(position, 62f))
                {
                    continue;
                }

                Nodes.Add(new Node { Id = _nextNodeId++, Type = type, Position = position, Stock = 0, ProdTimer = RandomRange(0f, 3f), Born = ElapsedTime });
                if (ElapsedTime > 1f)
                {
                    Bark("new-producer", LineTexts.One("aide", "새 농장이나 대장간이 생기면 노선에 이어 주십시오."));
                }

                return;
            }

            // 자리가 없으면 조건을 하나씩 풀어 다시 찾음: 기준 건물 거리 → 가운데 범위 → 개척지 아무 곳
            if (near != null)
            {
                SpawnProducer(type, null, 0f, areaHalf);
            }
            else if (areaHalf > 0f)
            {
                SpawnProducer(type);
            }
        }

        private bool FarFromAll(Vec2 point, float minimumDistance)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Vec2.Distance(Nodes[i].Position, point) <= minimumDistance)
                {
                    return false;
                }
            }

            return true;
        }

        // ---------- 건설 ----------

        public bool CanPlace(BuildKind kind, Vec2 point)
        {
            if (kind == BuildKind.Fort)
            {
                var snapped = SnapWall(point, out float off);
                return off < WallSnap && snapped.Y < WallRadius && MathF.Abs(snapped.X) < HalfWidth - 20f && FarFromAll(snapped, 48f);
            }
            return Inside(point, 20f) && FarFromAll(point, 48f);
        }

        private int Tokens(BuildKind kind) => kind == BuildKind.Stable ? StableTokens : kind == BuildKind.Fort ? FortTokens : WarehouseTokens;

        /// <summary>건물을 세우고 만든 노드를 반환합니다. 권한이 없거나 자리가 안 되면 null입니다.</summary>
        public Node Place(BuildKind kind, Vec2 position)
        {
            if (Tokens(kind) <= 0 || !CanPlace(kind, position))
            {
                return null;
            }

            if (kind == BuildKind.Fort)
            {
                position = SnapWall(position, out _);
            }

            Node node;
            if (kind == BuildKind.Stable)
            {
                int color = -1;
                for (int candidateColor = 0; candidateColor < LineColorCount && color < 0; candidateColor++)
                {
                    bool used = false;
                    foreach (var existing in Lines)
                    {
                        if (existing.ColorIndex == candidateColor)
                        {
                            used = true;
                            break;
                        }
                    }

                    if (!used)
                    {
                        color = candidateColor;
                    }
                }
                if (color < 0)
                {
                    return null;
                }

                node = new Node { Id = _nextNodeId++, Type = NodeType.Stable, Position = position, Born = ElapsedTime };
                node.LineId = node.Id;
                Nodes.Add(node);
                var line = new Line { Id = node.Id, ColorIndex = color };
                line.Nodes.Add(node.Id);
                Lines.Add(line);
                Rebuild(line);
                for (int i = 0; i < Math.Max(1, RoundToInt(Balance.LINE_START_CARTS)); i++)
                {
                    line.Carts.Add(NewCart(line));
                }
            }
            else if (kind == BuildKind.Warehouse)
            {
                node = new Node { Id = _nextNodeId++, Type = NodeType.Warehouse, Position = position, Born = ElapsedTime };
                Nodes.Add(node);
                Bark("warehouse", LineTexts.One("aide", "창고가 섰습니다. 여러 노선을 이 창고에서 만나게 하면, 한 노선이 내려 둔 짐을 다른 노선들이 실어 갑니다."));
            }
            else
            {
                node = new Node
                {
                    Id = _nextNodeId++,
                    Type = NodeType.Fort,
                    Position = position,
                    Food = Math.Min(RoundToInt(Balance.FORT_CAP), RoundToInt(Balance.FORT_START_FOOD)),
                    Weapon = Math.Min(RoundToInt(Balance.FORT_CAP), RoundToInt(Balance.FORT_START_WEAPON)),
                    Born = ElapsedTime,
                };
                Nodes.Add(node);
                Bark("fort", LineTexts.One("aide", "요새는 식량이 있어야 버티고, 무기가 있어야 싸웁니다. 꼭 노선에 이어 주십시오."));
            }
            if (kind == BuildKind.Stable)
            {
                StableTokens--;
            }
            else if (kind == BuildKind.Fort)
            {
                FortTokens--;
            }
            else
            {
                WarehouseTokens--;
            }

            Emit(new GameEvent { Type = GameEventType.NodePlaced, From = node.Position, NodeId = node.Id });
            return node;
        }

        private Cart NewCart(Line line)
        {
            var stable = NodeById(line.Id);
            int pointIndex = 0;
            for (int i = 0; i < line.Points.Count; i++)
            {
                if (line.Points[i].NodeId == line.Id)
                {
                    pointIndex = i;
                    break;
                }
            }

            return new Cart { Position = stable.Position, PointIndex = pointIndex, Direction = 1, Dwell = .3f };
        }

        /// <summary>
        /// 두 정거장 사이의 꺾임점(수평·수직 구간 + 45도 구간)을 구합니다. 꺾지 않으면 false입니다.
        /// 꺾임점 후보 두 개 중 center에서 먼 쪽을 골라, 노선이 둥글게 바깥으로 부풀게 합니다.
        /// </summary>
        public static bool Bend(Vec2 start, Vec2 end, Vec2 center, out Vec2 bendPoint)
        {
            float dx = end.X - start.X, dy = end.Y - start.Y, absoluteDx = MathF.Abs(dx), absoluteDy = MathF.Abs(dy);
            float signX = MathF.Sign(dx), signY = MathF.Sign(dy);
            bendPoint = default;
            if (absoluteDx < 1f || absoluteDy < 1f || MathF.Abs(absoluteDx - absoluteDy) < 1f)
            {
                return false;
            }
            // straight: 곧은 구간 먼저, diag: 45도 구간 먼저
            Vec2 straight, diag;
            if (absoluteDx > absoluteDy)
            {
                straight = new Vec2(start.X + signX * (absoluteDx - absoluteDy), start.Y);
                diag = new Vec2(start.X + signX * absoluteDy, end.Y);
            }
            else
            {
                straight = new Vec2(start.X, start.Y + signY * (absoluteDy - absoluteDx));
                diag = new Vec2(end.X, start.Y + signY * absoluteDx);
            }
            // 두 후보는 구간 중점에 대해 대칭이라 중심이 구간 위에 있으면 비김. 이때는 기존 모양 유지
            float straightDistance = Vec2.Distance(straight, center), diagonalDistance = Vec2.Distance(diag, center);
            bool pickDiagonal = diagonalDistance > straightDistance + 1f;
            bendPoint = pickDiagonal ? diag : straight;
            // 노선이 성벽 그림에 닿지 않게 함. 성벽 안쪽은 거의 볼록해서 꺾임점이 안이면 곡선 전체가 안에 있음.
            // 고른 쪽이 밖이면 다른 쪽을, 둘 다 밖이면 곧게 이음
            if (!InsideWall(bendPoint))
            {
                var other = pickDiagonal ? straight : diag;
                if (!InsideWall(other))
                {
                    return false;
                }

                bendPoint = other;
            }
            return true;
        }

        // 노선 끝(요새)은 성벽 안쪽 면에서 LineWallGap 안쪽에 있으므로 꺾임점도 그 안이면 노선이 성벽 그림에 닿지 않음
        private static bool InsideWall(Vec2 point) => WallShape.InsideInner(point, LineWallGap - 1f);

        /// <summary>노선 정거장들의 무게중심입니다. 꺾임점을 바깥으로 고를 때 기준으로 씁니다.</summary>
        public static Vec2 Centroid(IReadOnlyList<Vec2> points)
        {
            if (points.Count == 0)
            {
                return default;
            }

            float x = 0f, y = 0f;
            foreach (var point in points)
            {
                x += point.X;
                y += point.Y;
            }
            return new Vec2(x / points.Count, y / points.Count);
        }

        private const float CornerR = 90f;
        private const int CornerSteps = 10;

        // 꺾임점을 2차 베지어 호로 바꿈. 마차도 같은 점을 따라가서 그림과 경로가 일치함
        // 짧은 다리를 거의 다 곡선으로 써서 노선이 둥글게 보이게 함
        private static void AddCorner(List<LinePoint> points, Vec2 from, Vec2 bend, Vec2 endPoint)
        {
            float startDistance = Vec2.Distance(bend, from), endDistance = Vec2.Distance(bend, endPoint);
            float radius = MathF.Min(CornerR, MathF.Min(startDistance, endDistance) * .9f);
            var curveStart = bend + (from - bend) * (radius / startDistance);
            var curveEnd = bend + (endPoint - bend) * (radius / endDistance);
            for (int step = 0; step <= CornerSteps; step++)
            {
                float progress = step / (float)CornerSteps, complement = 1f - progress;
                points.Add(new LinePoint { Position = curveStart * (complement * complement) + bend * (2f * progress * complement) + curveEnd * (progress * progress), NodeId = -1 });
            }
        }

        /// <summary>노선의 꺾임점을 다시 만들고 마차를 가장 가까운 점에 붙입니다.</summary>
        private void Rebuild(Line line)
        {
            foreach (var cart in line.Carts)
            {
                ReleasePlan(cart, -1);
            }

            var olds = new List<LinePoint>();
            foreach (var cart in line.Carts)
            {
                olds.Add(cart.PointIndex >= 0 && cart.PointIndex < line.Points.Count ? line.Points[cart.PointIndex] : null);
            }

            var stopNodes = new List<Node>();
            var positions = new List<Vec2>();
            foreach (int id in line.Nodes)
            {
                var node = NodeById(id);
                stopNodes.Add(node);
                positions.Add(LinePosition(node));
            }
            var center = Centroid(positions);
            var points = new List<LinePoint>();
            for (int i = 0; i < stopNodes.Count; i++)
            {
                points.Add(new LinePoint { Position = LinePosition(stopNodes[i]), NodeId = stopNodes[i].Id });
                if (i < stopNodes.Count - 1 && Bend(LinePosition(stopNodes[i]), LinePosition(stopNodes[i + 1]), center, out var bendPoint))
                {
                    AddCorner(points, LinePosition(stopNodes[i]), bendPoint, LinePosition(stopNodes[i + 1]));
                }
            }
            if (line.Loop && stopNodes.Count >= 3)
            {
                if (Bend(LinePosition(stopNodes[stopNodes.Count - 1]), LinePosition(stopNodes[0]), center, out var bendPoint))
                {
                    AddCorner(points, LinePosition(stopNodes[stopNodes.Count - 1]), bendPoint, LinePosition(stopNodes[0]));
                }
            }
            else
            {
                line.Loop = false;
            }

            line.Points = points;
            for (int k = 0; k < line.Carts.Count; k++)
            {
                var old = olds[k];
                int best = 0;
                if (old != null)
                {
                    float bestDistance = 1e9f;
                    for (int i = 0; i < points.Count; i++)
                    {
                        float distance = Vec2.Distance(points[i].Position, old.Position);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            best = i;
                        }
                    }
                }
                line.Carts[k].PointIndex = best;
            }
        }
    }
}
