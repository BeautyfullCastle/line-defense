using System.Collections.Generic;
using LineDefense.Core;
using LineDefense.View.Ui;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>
    /// 게임 상태를 매 프레임 다시 그립니다. 모양이 플레이에 따라 바뀌는 것(땅, 성벽, 침투로, 노선, 사거리, 효과)은
    /// 메시 세 장(바닥, 노선, 효과)으로 만들고, 모양이 정해진 것(건물, 마차, 몬스터, 굴)은 WorldSprites의 프리팹으로 그립니다.
    /// </summary>
    public sealed class WorldRenderer
    {
        private const float WallRadius = Game.WallRadius;
        private const float MaxHalfWidth = Game.MaxHalfWidth;

        // 그리는 순서. 스프라이트 프리팹의 정렬 순서(굴 5, 정거장 20대, 마차 30대, 몬스터 40대, 건설 미리보기 55)와 맞춤
        private const int BackgroundOrder = -20, GroundOrder = 0, RampartOrder = 1, LinesOrder = 10, FxOrder = 50;

        // 배경 그림(Metro_Bg 7680×4320)과 성벽 그림(Metro_Bg_Rampart 6354×3487)을 성벽 원에 맞추는 값.
        // 그림의 성벽 중심선 꼭대기는 배경 y 885px, 성벽 원 꼭대기 근처의 반지름은 약 3050px. 성벽 그림은 배경의 (663, 833)px에 놓임
        public const float ArtUnitsPerPixel = (WallRadius + 4f) / 3050f;
        public const float BgWidthPx = 7680f, BgHeightPx = 4320f, BgCenterYPx = 2160f, BgWallTopPx = 885f;

        /// <summary>배경 그림의 세로 픽셀 위치를 월드 y(아래 방향)로 바꿉니다.</summary>
        public static float ArtY(float pixelY) => -4f + (pixelY - BgWallTopPx) * ArtUnitsPerPixel;
        private const float RampartWidthPx = 6354f, RampartCenterYPx = 833f + 3487f * 0.5f;
        private const float FogAlpha = 0.55f;

        // 연결 안 된 건물에서 PassHit 안으로 지나는 노선은 PassRadius 구간을 통과 표시로 그림.
        // 점선이 건물 그림과 연결 고리에 가리지 않도록 PassRadius를 고리보다 크게 둠. 조각 길이와 고리 반지름도 월드 단위
        private const float PassHit = 40f, PassRadius = 60f, PassStep = 2f, LinkRingRadius = 36f;

        private readonly List<Vector2> _passedNodes = new List<Vector2>(4);
        private readonly ShapeBatch _ground = new ShapeBatch("Ground");
        private readonly ShapeBatch _lines = new ShapeBatch("Lines");
        private readonly ShapeBatch _effectsBatch = new ShapeBatch("Fx");
        private readonly WorldSprites _sprites;
        private readonly List<Vector2> _points = new List<Vector2>(64);
        private readonly List<Vector2> _secondPoints = new List<Vector2>(64);
        private readonly List<Vec2> _centroidPs = new List<Vec2>(16);
        private float _wallGlow;
        private readonly SpriteRenderer _rampart;
        private readonly List<(Vec2 Position, Vec2 EndPosition, Vec2 Direction, LineEnd End, Line Line)> _handles = new List<(Vec2 Position, Vec2 EndPosition, Vec2 Direction, LineEnd End, Line Line)>(2);

        /// <summary>메시 렌더러 세 개와 스프라이트 루트를 만듭니다.</summary>
        public WorldRenderer(Transform parent, WorldArt worldArt)
        {
            var root = new GameObject("World").transform;
            root.SetParent(parent, false);
            ArtLayer(root, "Background", worldArt.Background, BgWidthPx, BgCenterYPx, BackgroundOrder);
            _rampart = ArtLayer(root, "Rampart", worldArt.Rampart, RampartWidthPx, RampartCenterYPx, RampartOrder);
            MeshLayer(root, _ground, worldArt.MeshMaterial, GroundOrder);
            MeshLayer(root, _lines, worldArt.MeshMaterial, LinesOrder);
            MeshLayer(root, _effectsBatch, worldArt.MeshMaterial, FxOrder);
            _sprites = new WorldSprites(worldArt, root);
        }

        // 배경 그림 한 장을 성벽 원에 맞춰 놓음. 가로 픽셀 수로 배율을 정하므로 가져오기 최대 크기를 줄여도 크기가 같음
        private static SpriteRenderer ArtLayer(Transform parent, string name, Sprite sprite, float widthPx, float centerYPx, int order)
        {
            if (sprite == null)
            {
                return null;
            }

            var layerObject = new GameObject(name);
            layerObject.transform.SetParent(parent, false);
            var spriteRenderer = layerObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = order;
            float scale = widthPx * ArtUnitsPerPixel / sprite.bounds.size.x;
            float centerY = ArtY(centerYPx);
            layerObject.transform.localPosition = new Vector3(0f, -centerY, 0f);
            layerObject.transform.localScale = new Vector3(scale, scale, 1f);
            return spriteRenderer;
        }

        private static void MeshLayer(Transform parent, ShapeBatch batch, Material material, int order)
        {
            var layerObject = new GameObject(batch.Mesh.name);
            layerObject.transform.SetParent(parent, false);
            layerObject.AddComponent<MeshFilter>().sharedMesh = batch.Mesh;
            var meshRenderer = layerObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = order;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        /// <summary>새 판을 시작할 때 이전 판의 스프라이트를 지웁니다.</summary>
        public void Clear() => _sprites.Clear();

        /// <summary>현재 상태를 한 프레임 분량으로 그립니다.</summary>
        public void Render(Game game, ViewState view, CameraFit cameraFit, Effects effects, WorldLabels labels)
        {
            _ground.Begin();
            _lines.Begin();
            _effectsBatch.Begin();
            labels.Begin();
            DrawTerrain(game, view, cameraFit, labels);
            if (view.ShowInfo)
            {
                DrawRanges(game);
            }

            _wallGlow = effects.WallGlow;
            DrawWallAndRoutes(game, cameraFit, labels);
            DrawLines(game, view);
            DrawShots(effects);
            DrawSkill(game, view);
            DrawNodeLabels(game, view, cameraFit, labels);
            DrawFx(effects, labels, cameraFit);
            DrawGhost(game, view);
            _sprites.Sync(game, view);
            _ground.End();
            _lines.End();
            _effectsBatch.End();
            labels.End();
        }

        // x에서 성벽 그림 안쪽 면의 y(아래 방향). 성벽 원 중심에서 본 각도를 몇 번 고쳐 가며 찾음
        private static float TopY(float x)
        {
            float y = WallRadius - Mathf.Sqrt(Mathf.Max(0f, WallRadius * WallRadius - x * x));
            for (int i = 0; i < 4; i++)
            {
                float radius = WallShape.Inner(Mathf.Atan2(y - WallRadius, x));
                y = WallRadius - Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
            }

            return y;
        }

        private void DrawTerrain(Game game, ViewState view, CameraFit cameraFit, WorldLabels labels)
        {
            float halfWidth = view.DisplayHalfWidth, depth = view.DisplayDepth;
            // 땅은 배경 그림이 그림. 성벽 안 미개척지(개척지 좌우와 아래)만 반투명 안개로 덮음
            const int ArcSteps = 24;
            DrawFog(halfWidth, depth);

            for (float gridX = -Mathf.Ceil(halfWidth / 40f) * 40f; gridX <= halfWidth; gridX += 40f)
            {
                if (gridX < -halfWidth)
                {
                    continue;
                }

                _ground.Line(gridX, TopY(gridX), gridX, depth, 1f, Palette.Grid);
            }
            for (float gridY = 0f; gridY <= depth; gridY += 40f)
            {
                float half = halfWidth;
                while (half > 0f && gridY < TopY(half))
                {
                    half -= 4f;
                }
                _ground.Line(-half, gridY, half, gridY, 1f, Palette.Grid);
            }

            _secondPoints.Clear();
            _secondPoints.Add(new Vector2(-halfWidth, depth));
            for (int i = 0; i <= ArcSteps; i++)
            {
                float x = Mathf.Lerp(-halfWidth, halfWidth, i / (float)ArcSteps);
                _secondPoints.Add(new Vector2(x, TopY(x)));
            }
            _secondPoints.Add(new Vector2(halfWidth, depth));
            _ground.Dashed(_secondPoints, 1.5f, Palette.WithAlpha(Palette.Muted, 0.55f), 10f, 8f, true);

            if (depth + 34f < cameraFit.WorldBottom)
            {
                string unexploredLabel = game.HalfWidth < MaxHalfWidth ? $"미개척지 · {game.ExpandEvery}웨이브마다 개척" : "미개척지";
                labels.Add(cameraFit, unexploredLabel, 0f, depth + 30f, 12f, Palette.Muted);
            }
        }

        // 성벽 원에서 개척지(|x| ≤ halfWidth, 성벽 ~ depth)를 뺀 곳. 볼록한 세 조각으로 나눠 그림
        private void DrawFog(float halfWidth, float depth)
        {
            var fog = Palette.WithAlpha(Palette.Fog, FogAlpha);
            const int Steps = 48;
            float side = Mathf.Acos(Mathf.Clamp(halfWidth / WallRadius, -1f, 1f));
            float chord = Mathf.Sqrt(Mathf.Max(0f, WallRadius * WallRadius - halfWidth * halfWidth));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 왼쪽(sign -1)·오른쪽(+1) 조각: 원에서 x가 halfWidth 바깥인 부분
                _points.Clear();
                for (int i = 0; i <= Steps; i++)
                {
                    float angle = Mathf.Lerp(-side, side, i / (float)Steps);
                    _points.Add(new Vector2(sign * WallRadius * Mathf.Cos(angle), WallRadius + WallRadius * Mathf.Sin(angle)));
                }
                if (side > 0.001f)
                {
                    _ground.FillPoly(_points, fog);
                }
            }

            // 아래 조각: 개척지 아래에서 원 아래쪽 호까지
            _points.Clear();
            _points.Add(new Vector2(-halfWidth, depth));
            _points.Add(new Vector2(halfWidth, depth));
            _points.Add(new Vector2(halfWidth, WallRadius + chord));
            for (int i = 1; i < Steps; i++)
            {
                float angle = Mathf.Lerp(side, Mathf.PI - side, i / (float)Steps);
                _points.Add(new Vector2(WallRadius * Mathf.Cos(angle), WallRadius + WallRadius * Mathf.Sin(angle)));
            }
            _points.Add(new Vector2(-halfWidth, WallRadius + chord));
            _ground.FillPoly(_points, fog);
        }

        private void DrawRanges(Game game)
        {
            float range = game.Balance.RANGE;
            foreach (var fort in game.Nodes)
            {
                if (fort.Type != NodeType.Fort)
                {
                    continue;
                }

                _ground.FillCircle(fort.Position.X, fort.Position.Y, range, Palette.WithAlpha(Palette.Ink, 0.06f), 64);
                _ground.DashedCircle(fort.Position.X, fort.Position.Y, range, 1.2f, Palette.WithAlpha(Palette.Ink, 0.22f), 6f, 6f);
            }
        }

        private void DrawWallAndRoutes(Game game, CameraFit cameraFit, WorldLabels labels)
        {
            float t = game.ElapsedTime;
            float visibleHalfWidth = Mathf.Abs(cameraFit.FocusX) + cameraFit.HalfWidth + 40f;
            float span = Mathf.Asin(Mathf.Min(1f, visibleHalfWidth / WallRadius));
            float startAngle = -Mathf.PI * 0.5f - span, endAngle = -Mathf.PI * 0.5f + span;

            for (int index = 0; index < game.Routes.Count; index++)
            {
                var route = game.Routes[index];
                float directionX = Mathf.Cos(route.Angle), directionY = Mathf.Sin(route.Angle);
                float fresh = Mathf.Max(0f, 1f - (t - route.Born) / 6f);
                _points.Clear();
                float wallOuter = WallShape.Outer(route.Angle) + 4f;
                _points.Add(new Vector2(directionX * wallOuter, WallRadius + directionY * wallOuter));
                _points.Add(new Vector2(directionX * (WallRadius + Game.DenDistance), WallRadius + directionY * (WallRadius + Game.DenDistance)));
                _ground.Dashed(_points, 3f, Palette.WithAlpha(Palette.Danger, 0.3f + fresh * 0.5f), 8f, 8f);
                // 굴 그림은 DenView가 그림
                float dx = directionX * (WallRadius + Game.DenDistance + 14f), dy = WallRadius + directionY * (WallRadius + Game.DenDistance + 14f);
                float threat = game.RouteThreatForDisplay(route);
                int type = game.RouteType(index);
                string label = threat < 1f ? $"신규 · 위협 {Mathf.RoundToInt(threat * 100f)}%" : "위협 100%";
                labels.Add(cameraFit, game.Balance.PortalTypeName(type) + " · " + label, dx, dy - 20f, 12f, Palette.PortalColor(type), true);
            }

            // 피해를 받으면 성벽 전체가 잠깐 붉게 물듦
            float glow = Mathf.Clamp01(_wallGlow / 0.45f) * 0.85f;
            if (game.Flash > 0f)
            {
                glow = Mathf.Max(glow, Mathf.Min(1f, game.Flash * 2.4f));
            }

            if (_rampart != null)
            {
                _rampart.color = Color.Lerp(Color.white, Palette.Danger, glow);
                return;
            }

            // 성벽 그림이 없으면 도형으로 그림
            var wallColor = Color.Lerp(Palette.Wall, Palette.Danger, glow);
            _ground.StrokeArc(0f, WallRadius, WallRadius + 4f, startAngle, endAngle, 12f, wallColor);
            float angleStep = 22f / WallRadius;
            for (float angle = Mathf.Ceil(startAngle / angleStep) * angleStep; angle < endAngle; angle += angleStep)
            {
                _ground.Push(0f, WallRadius, angle);
                _ground.FillRect(WallRadius + 9f, -3.5f, 6f, 7f, wallColor);
                _ground.Pop();
            }
        }

        // 연결되지 않은 건물 위를 지나는 부분은 끊고 가늘고 흐린 점선으로 그려, 정차하지 않는다는 것을 보임
        private void DrawRoute(Game game, Line line, Color color)
        {
            var points = line.Points;
            int segmentCount = line.Loop ? points.Count : points.Count - 1;
            _passedNodes.Clear();
            foreach (var node in game.Nodes)
            {
                if (line.Nodes.Contains(node.Id))
                {
                    continue;
                }

                var center = node.Position.ToVector2();
                for (int i = 0; i < segmentCount; i++)
                {
                    if (DistanceToSegment(center, points[i].Position.ToVector2(), points[(i + 1) % points.Count].Position.ToVector2()) < PassHit)
                    {
                        _passedNodes.Add(center);
                        break;
                    }
                }
            }

            _points.Clear();
            if (_passedNodes.Count == 0)
            {
                foreach (var point in points)
                {
                    _points.Add(point.Position.ToVector2());
                }

                _lines.Polyline(_points, 7f, color, line.Loop, true);
                return;
            }

            // 짧은 조각으로 나눠 가려지는지 보고, 같은 상태가 이어지는 조각끼리 한 번에 그림
            bool hidden = false;
            for (int i = 0; i < segmentCount; i++)
            {
                Vector2 start = points[i].Position.ToVector2(), end = points[(i + 1) % points.Count].Position.ToVector2();
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end) / PassStep));
                for (int piece = 0; piece < pieces; piece++)
                {
                    Vector2 from = Vector2.Lerp(start, end, piece / (float)pieces), to = Vector2.Lerp(start, end, (piece + 1) / (float)pieces);
                    bool pieceHidden = IsNearPassedNode((from + to) * 0.5f);
                    if (_points.Count > 0 && pieceHidden != hidden)
                    {
                        FlushRoute(color, hidden);
                    }

                    if (_points.Count == 0)
                    {
                        _points.Add(from);
                        hidden = pieceHidden;
                    }

                    // 직선 조각의 중간 점은 필요 없으므로 마지막 점을 늘림
                    if (piece > 0 && _points.Count > 1)
                    {
                        _points[_points.Count - 1] = to;
                    }
                    else
                    {
                        _points.Add(to);
                    }
                }
            }

            FlushRoute(color, hidden);
        }

        private void FlushRoute(Color color, bool hidden)
        {
            if (hidden)
            {
                _lines.Dashed(_points, 3f, Palette.WithAlpha(color, 0.7f), 5f, 4f);
            }
            else
            {
                _lines.Polyline(_points, 7f, color, false, true);
            }

            _points.Clear();
        }

        private bool IsNearPassedNode(Vector2 point)
        {
            foreach (var center in _passedNodes)
            {
                if ((point - center).sqrMagnitude < PassRadius * PassRadius)
                {
                    return true;
                }
            }

            return false;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            var segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            float k = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
            return Vector2.Distance(point, start + segment * k);
        }

        // 창고 둘레에 연결된 노선 색의 고리를 두름. 노선이 여럿이면 고리를 색마다 나눔
        private void DrawWarehouseLinks(Game game)
        {
            foreach (var node in game.Nodes)
            {
                if (node.Type != NodeType.Warehouse)
                {
                    continue;
                }

                int count = game.LineCountWith(node.Id);
                if (count == 0)
                {
                    continue;
                }

                var center = node.Position.ToVector2();
                float span = Mathf.PI * 2f / count, gap = count > 1 ? 0.22f : 0f;
                int index = 0;
                foreach (var line in game.Lines)
                {
                    if (!line.Nodes.Contains(node.Id))
                    {
                        continue;
                    }

                    // 위(-90도)에서 시작함. 월드 좌표는 y가 아래 방향
                    float first = -Mathf.PI / 2f + span * index++ + gap * 0.5f, sweep = span - gap;
                    int steps = Mathf.Max(6, Mathf.CeilToInt(sweep * LinkRingRadius / 4f));
                    _points.Clear();
                    for (int step = 0; step <= steps; step++)
                    {
                        float angle = first + sweep * step / steps;
                        _points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * LinkRingRadius);
                    }

                    _lines.Polyline(_points, 4.5f, Palette.LineColor(line.ColorIndex), false, true);
                }
            }
        }

        private void DrawLines(Game game, ViewState view)
        {
            foreach (var line in game.Lines)
            {
                if (line.Points.Count < 2)
                {
                    continue;
                }

                var color = Palette.LineColor(line.ColorIndex);
                DrawRoute(game, line, color);
                game.Handles(line, _handles);
                foreach (var handle in _handles)
                {
                    _lines.Line(handle.EndPosition.X, handle.EndPosition.Y, handle.Position.X, handle.Position.Y, 7f, color, true);
                    _lines.Line(handle.Position.X - handle.Direction.Y * 10f, handle.Position.Y + handle.Direction.X * 10f, handle.Position.X + handle.Direction.Y * 10f, handle.Position.Y - handle.Direction.X * 10f, 6f, color, true);
                }
            }

            DrawWarehouseLinks(game);
            if (!view.Dragging || view.DragLine == null)
            {
                return;
            }

            var dragLine = view.DragLine;
            var nodeIds = dragLine.Nodes;
            if (view.DragSegment >= 0)
            {
                DrawInsertPreview(game, view, dragLine);
                return;
            }
            bool tail = view.DragEnd == LineEnd.Tail;
            var endN = game.NodeById(tail ? nodeIds[nodeIds.Count - 1] : nodeIds[0]);
            if (endN == null)
            {
                return;
            }

            int other = tail ? nodeIds[0] : nodeIds[nodeIds.Count - 1];
            var target = view.DragTarget;
            bool closing = target != null && nodeIds.Count >= 3 && target.Id == other;
            Vec2 targetPosition = target != null && (game.CanJoin(dragLine, target) || closing) ? Game.LinePosition(target) : view.DragPosition;
            // 놓았을 때 Rebuild가 고를 꺾임점과 같게 하려고 목표를 포함한 무게중심을 씀
            // 순환을 닫을 때는 목표가 이미 노선에 있어 두 번 세지 않음
            _centroidPs.Clear();
            foreach (int id in nodeIds)
            {
                _centroidPs.Add(Game.LinePosition(game.NodeById(id)));
            }

            if (!closing)
            {
                _centroidPs.Add(targetPosition);
            }

            var center = Game.Centroid(_centroidPs);
            // Rebuild와 같은 순서로 구간을 넘김. 머리 쪽은 새 정거장에서 기존 머리로 감
            var endPosition = Game.LinePosition(endN);
            Vec2 from = tail ? endPosition : targetPosition, dest = tail ? targetPosition : endPosition;
            _points.Clear();
            _points.Add(endPosition.ToVector2());
            if (Game.Bend(from, dest, center, out var bendPoint))
            {
                _points.Add(bendPoint.ToVector2());
            }

            _points.Add(targetPosition.ToVector2());
            _lines.Polyline(_points, 7f, Palette.WithAlpha(Palette.LineColor(dragLine.ColorIndex), 0.55f), false, false);
        }

        // 구간을 끌 때: 앞 정거장 -> 커서(또는 끼울 정거장) -> 뒤 정거장을 반투명으로 그림
        private void DrawInsertPreview(Game game, ViewState view, Line line)
        {
            var nodeIds = line.Nodes;
            if (view.DragSegment >= Game.SegmentCount(line))
            {
                return;
            }

            var node = game.NodeById(nodeIds[view.DragSegment]);
            var nextNode = game.NodeById(nodeIds[(view.DragSegment + 1) % nodeIds.Count]);
            if (node == null || nextNode == null)
            {
                return;
            }

            var target = view.DragTarget;
            bool canInsert = target != null && !nodeIds.Contains(target.Id) && game.CanJoin(line, target);
            Vec2 insertPosition = canInsert ? Game.LinePosition(target) : view.DragPosition;
            _centroidPs.Clear();
            foreach (int id in nodeIds)
            {
                _centroidPs.Add(Game.LinePosition(game.NodeById(id)));
            }

            _centroidPs.Add(insertPosition);
            var center = Game.Centroid(_centroidPs);
            var color = Palette.WithAlpha(Palette.LineColor(line.ColorIndex), 0.55f);
            Vec2 nodePosition = Game.LinePosition(node), nextPosition = Game.LinePosition(nextNode);
            _points.Clear();
            _points.Add(nodePosition.ToVector2());
            if (Game.Bend(nodePosition, insertPosition, center, out var firstBend))
            {
                _points.Add(firstBend.ToVector2());
            }

            _points.Add(insertPosition.ToVector2());
            if (Game.Bend(insertPosition, nextPosition, center, out var secondBend))
            {
                _points.Add(secondBend.ToVector2());
            }

            _points.Add(nextPosition.ToVector2());
            _lines.Polyline(_points, 7f, color, false, false);
        }

        private void DrawShots(Effects effects)
        {
            foreach (var shot in effects.Shots)
            {
                _lines.Line(shot.A.x, shot.A.y, shot.B.x, shot.B.y, 2f, Palette.WithAlpha(Palette.Ink, Mathf.Clamp01(shot.Life / 0.18f)));
            }
        }

        private void DrawFx(Effects effects, WorldLabels labels, CameraFit cameraFit)
        {
            foreach (var particle in effects.Parts)
            {
                _effectsBatch.FillRect(particle.P.x - 2f, particle.P.y - 2f, 4f, 4f, Palette.WithAlpha(particle.Col, Mathf.Min(1f, particle.Life * 2f)));
            }

            foreach (var floatText in effects.Floats)
            {
                labels.Add(cameraFit, floatText.Text, floatText.P.x, floatText.P.y, floatText.Size > 0f ? floatText.Size : 15f, Palette.WithAlpha(floatText.Col, Mathf.Min(1f, floatText.Life * 1.5f)), true);
            }
        }

        // 스킬 대상 범위, 출격한 범위, 기사단. 기사는 몬스터 위에 보이도록 효과 층에 그림
        private void DrawSkill(Game game, ViewState view)
        {
            var skill = game.Skill;
            float radius = skill.Radius(game.Balance);
            if (skill.Active)
            {
                DrawSkillArea(skill.Center, radius, Palette.SpeakerGeneral, 0.07f);
                if (skill is KnightSortieSkill sortie)
                {
                    foreach (var knight in sortie.Knights)
                    {
                        DrawKnight(game, knight);
                    }
                }
            }

            if (view.AimingSkill && view.HoverInside)
            {
                DrawSkillArea(view.Hover, radius, Palette.Food, 0.14f);
            }
        }

        private void DrawSkillArea(Vec2 center, float radius, Color color, float fillAlpha)
        {
            _effectsBatch.FillCircle(center.X, center.Y, radius, Palette.WithAlpha(color, fillAlpha), 64);
            _effectsBatch.DashedCircle(center.X, center.Y, radius, 2f, Palette.WithAlpha(color, 0.85f), 9f, 6f);
        }

        private void DrawKnight(Game game, Knight knight)
        {
            float x = knight.Position.X, y = knight.Position.Y;
            // 친 직후에는 칼을 옆으로 휘두름
            float sinceStrike = game.Balance.KNIGHT_ATK_EVERY - knight.AttackLeft;
            float swing = knight.AttackLeft > 0f && sinceStrike < 0.2f ? 1.1f - sinceStrike * 11f : 0f;
            float angle = knight.Angle + swing;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            _effectsBatch.Line(x + direction.x * 5f, y + direction.y * 5f, x + direction.x * 20f, y + direction.y * 20f, 3.2f, Palette.Ink, true);
            _effectsBatch.FillCircle(x, y, 9.5f, Palette.Panel, 20);
            _effectsBatch.FillCircle(x, y, 7.8f, Palette.SpeakerGeneral, 20);
            _effectsBatch.FillCircle(x, y, 2.8f, Palette.Food, 12);
        }

        // 요새 건설 미리보기의 사거리. 건물 모양은 GhostView가 그림
        private void DrawGhost(Game game, ViewState view)
        {
            if (!view.HasMode || !view.HoverInside || view.Mode != BuildKind.Fort)
            {
                return;
            }

            var color = game.CanPlace(view.Mode, view.Hover) ? Palette.Ink : Palette.Danger;
            var snappedPosition = game.SnapWall(view.Hover, out float off);
            var previewPosition = off < Game.WallSnap * 2.5f ? snappedPosition : view.Hover;
            _effectsBatch.FillCircle(previewPosition.X, previewPosition.Y, game.Balance.RANGE, Palette.WithAlpha(color, 0.07f), 64);
        }

        // 요새의 식량·무기 없음 경고와 창고의 노선 수 표시
        private void DrawNodeLabels(Game game, ViewState view, CameraFit cameraFit, WorldLabels labels)
        {
            float t = game.ElapsedTime;
            foreach (var node in game.Nodes)
            {
                float popProgress = Mathf.Min(1f, (t - node.Born) / 0.35f);
                float popScale = popProgress < 1f ? 0.4f + 0.6f * popProgress + Mathf.Sin(popProgress * Mathf.PI) * 0.25f : 1f;
                if (node.Type == NodeType.Fort)
                {
                    // 정보 UI가 켜져 있으면 같은 자리의 요새 카드가 이유까지 알려줌
                    if (!view.ShowInfo)
                    {
                        FortLabel(node, t, popScale, cameraFit, labels);
                    }
                }
                else if (node.Type == NodeType.Warehouse)
                {
                    WarehouseLabel(game, node, popScale, cameraFit, labels);
                }
            }
        }

        private static void FortLabel(Node node, float t, float popScale, CameraFit cameraFit, WorldLabels labels)
        {
            bool starving = node.Food <= 0, outOfWeapons = node.Weapon <= 0 && node.Ammo < 1f;
            if (!starving && !outOfWeapons)
            {
                return;
            }

            float alpha = 0.5f + 0.5f * Mathf.Sin(t * 7f);
            labels.Add(cameraFit, starving ? "식량 없음" : "무기 없음", node.Position.X, node.Position.Y - 56f * popScale, 13f * popScale, Palette.WithAlpha(Palette.Danger, alpha), true);
        }

        private static void WarehouseLabel(Game game, Node node, float popScale, CameraFit cameraFit, WorldLabels labels)
        {
            int lineCount = game.LineCountWith(node.Id);
            int lineLimit = game.WarehouseLineLimit(node);
            if (lineCount < lineLimit)
            {
                labels.Add(cameraFit, $"노선 {lineCount}/{lineLimit}", node.Position.X, node.Position.Y + 48f * popScale, 11f * popScale, Palette.Muted);
            }
        }

        /// <summary>아직 쓰지 않은 가장 앞 노선 색 인덱스입니다. 모두 쓰였으면 0입니다.</summary>
        public static int FreeColorIndex(Game game)
        {
            for (int i = 0; i < Game.LineColorCount; i++)
            {
                bool used = false;
                foreach (var line in game.Lines)
                {
                    if (line.ColorIndex == i)
                    {
                        used = true;
                        break;
                    }
                }

                if (!used)
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
