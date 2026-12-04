using System;
using System.Collections.Generic;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    /// <summary>
    /// 미니맵 그림입니다. 개척지, 성벽, 노선, 건물, 몬스터, 침투로 굴과 지금 화면에 보이는 영역을 메시로 그립니다.
    /// 누르거나 끌면 그 자리의 월드 좌표(y 아래 방향)를 <see cref="OnLookAt"/>으로 알립니다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MiniMapGraphic : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        // 지도에 담는 월드 범위. 개척지가 넓어지면 함께 넓어지고, 시작할 때도 너무 확대되지 않게 최소값을 둠
        private const float SideMargin = 260f, MinHalfWidth = 700f, BottomMargin = 60f, MinBottom = 640f, TopLimit = -(Game.DenDistance + 60f);
        private const int ArcSteps = 48;

        private static readonly Color Outside = Palette.FromHex(0x5E7A58);
        private static readonly Color Land = Palette.FromHex(0xD9C985);
        private static readonly Color Frontier = Palette.FromHex(0xF2E9BE);
        private static readonly Color WallColor = Palette.FromHex(0x6E6454);

        public Action<Vector2> OnLookAt;

        private readonly List<Vector2> _points = new List<Vector2>(64);
        private Game _game;
        private ViewState _view;
        private CameraFit _cameraFit;
        private VertexHelper _mesh;
        private Rect _rect;
        private float _scale = 1f, _centerY;

        /// <summary>이번 프레임의 상태로 다시 그리도록 표시합니다.</summary>
        public void Show(Game game, ViewState view, CameraFit cameraFit)
        {
            _game = game;
            _view = view;
            _cameraFit = cameraFit;
            SetVerticesDirty();
        }

        public void OnPointerDown(PointerEventData eventData) => LookAt(eventData);

        public void OnDrag(PointerEventData eventData) => LookAt(eventData);

        private void LookAt(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _game == null)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, eventData.pressEventCamera, out var local))
            {
                OnLookAt?.Invoke(new Vector2((local.x - _rect.center.x) / _scale, _centerY - (local.y - _rect.center.y) / _scale));
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            _mesh = mesh;
            _rect = GetPixelAdjustedRect();
            Quad(_rect.min, new Vector2(_rect.xMin, _rect.yMax), _rect.max, new Vector2(_rect.xMax, _rect.yMin), Outside);
            if (_game == null)
            {
                return;
            }

            float halfWidth = Mathf.Max(MinHalfWidth, _view.DisplayHalfWidth + SideMargin);
            float bottom = Mathf.Max(MinBottom, _view.DisplayDepth + BottomMargin);
            _scale = Mathf.Min(_rect.width / (halfWidth * 2f), _rect.height / (bottom - TopLimit));
            _centerY = (TopLimit + bottom) * 0.5f;

            DrawLand();
            DrawFrontier();
            DrawWall();
            DrawLines();
            DrawNodes();
            DrawMonsters();
            DrawPortals();
            DrawCamera();
        }

        // 지도 좌표. 범위를 벗어난 점은 가장자리에 붙여 지도 밖으로 그리지 않음
        private Vector2 Map(float x, float y) => new Vector2(
            Mathf.Clamp(_rect.center.x + x * _scale, _rect.xMin, _rect.xMax),
            Mathf.Clamp(_rect.center.y - (y - _centerY) * _scale, _rect.yMin, _rect.yMax));

        private Vector2 Map(Vec2 point) => Map(point.X, point.Y);

        private static Vec2 Wall(float x, bool inner)
        {
            // x 위치의 성벽 점. 성벽 원 중심에서 본 각도를 x에 맞춰 몇 번 고쳐 찾음
            float y = Game.WallRadius - Mathf.Sqrt(Mathf.Max(0f, Game.WallRadius * Game.WallRadius - x * x));
            for (int i = 0; i < 3; i++)
            {
                float angle = Mathf.Atan2(y - Game.WallRadius, x);
                float radius = inner ? WallShape.Inner(angle) : WallShape.Middle(angle);
                y = Game.WallRadius - Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
            }

            return new Vec2(x, y);
        }

        // 성벽 안쪽 땅: 성벽 선에서 지도 아래까지
        private void DrawLand()
        {
            float half = Mathf.Min(_rect.width * 0.5f / _scale, Game.WallRadius * 0.97f);
            float bottom = _centerY + _rect.height * 0.5f / _scale;
            FillBelowWall(-half, half, bottom, Land);
        }

        private void DrawFrontier() => FillBelowWall(-_view.DisplayHalfWidth, _view.DisplayHalfWidth, _view.DisplayDepth, Frontier);

        private void FillBelowWall(float left, float right, float bottom, Color fill)
        {
            var previous = Wall(left, true);
            for (int i = 1; i <= ArcSteps; i++)
            {
                var next = Wall(Mathf.Lerp(left, right, i / (float)ArcSteps), true);
                Quad(Map(previous.X, bottom), Map(previous), Map(next), Map(next.X, bottom), fill);
                previous = next;
            }
        }

        private void DrawWall()
        {
            float half = Mathf.Min(_rect.width * 0.5f / _scale, Game.WallRadius * 0.97f);
            _points.Clear();
            for (int i = 0; i <= ArcSteps; i++)
            {
                _points.Add(Map(Wall(Mathf.Lerp(-half, half, i / (float)ArcSteps), false)));
            }

            var color = Color.Lerp(WallColor, Palette.Danger, _game.Flash > 0f ? 1f : 0f);
            for (int i = 1; i < _points.Count; i++)
            {
                Segment(_points[i - 1], _points[i], 3.5f, color);
            }
        }

        private void DrawLines()
        {
            foreach (var line in _game.Lines)
            {
                var color = Palette.LineColor(line.ColorIndex);
                int count = line.Loop ? line.Points.Count : line.Points.Count - 1;
                for (int i = 0; i < count; i++)
                {
                    Segment(Map(line.Points[i].Position), Map(line.Points[(i + 1) % line.Points.Count].Position), 2f, color);
                }
            }
        }

        private void DrawNodes()
        {
            foreach (var node in _game.Nodes)
            {
                var center = Map(node.Position);
                float size = node.Type == NodeType.Fort ? 8f : 7f;
                if (_view.ConfigNode == node)
                {
                    Square(center, size + 6f, Color.white);
                }

                Square(center, size + 2f, Palette.Ink);
                Square(center, size, NodeColor(node));
            }
        }

        private Color NodeColor(Node node)
        {
            switch (node.Type)
            {
                case NodeType.Farm:
                    return Palette.Food;
                case NodeType.Forge:
                    return Palette.Weapon;
                case NodeType.Warehouse:
                    return Palette.FromHex(0x9A6B3F);
                case NodeType.Stable:
                    var line = _game.LineById(node.LineId);
                    return Palette.LineColor(line != null ? line.ColorIndex : 0);
                default:
                    return Color.white;
            }
        }

        private void DrawMonsters()
        {
            foreach (var monster in _game.Monsters)
            {
                Square(Map(monster.Position), 4f, Palette.Danger);
            }
        }

        private void DrawPortals()
        {
            for (int i = 0; i < _game.Routes.Count; i++)
            {
                var center = Map(WallShape.Point(_game.Routes[i].Angle, Game.WallRadius + Game.DenDistance));
                Diamond(center, 8f, Palette.Ink);
                Diamond(center, 6f, Palette.PortalColor(_game.RouteType(i)));
            }
        }

        // 머리말과 꼬리말 사이에 보이는 영역의 테두리
        private void DrawCamera()
        {
            float left = _cameraFit.FocusX - _cameraFit.HalfWidth, right = _cameraFit.FocusX + _cameraFit.HalfWidth;
            Vector2 a = Map(left, _cameraFit.WorldTop), b = Map(right, _cameraFit.WorldTop);
            Vector2 c = Map(right, _cameraFit.WorldBottom), d = Map(left, _cameraFit.WorldBottom);
            Segment(a, b, 1.5f, Color.white);
            Segment(b, c, 1.5f, Color.white);
            Segment(c, d, 1.5f, Color.white);
            Segment(d, a, 1.5f, Color.white);
        }

        private void Square(Vector2 center, float size, Color fill)
        {
            float h = size * 0.5f;
            Quad(center + new Vector2(-h, -h), center + new Vector2(-h, h), center + new Vector2(h, h), center + new Vector2(h, -h), fill);
        }

        private void Diamond(Vector2 center, float radius, Color fill) =>
            Quad(center + new Vector2(-radius, 0f), center + new Vector2(0f, radius), center + new Vector2(radius, 0f), center + new Vector2(0f, -radius), fill);

        private void Segment(Vector2 from, Vector2 to, float width, Color fill)
        {
            var direction = to - from;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            var side = new Vector2(-direction.y, direction.x).normalized * (width * 0.5f);
            Quad(from - side, from + side, to + side, to - side, fill);
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color fill)
        {
            int start = _mesh.currentVertCount;
            _mesh.AddVert(a, fill, Vector2.zero);
            _mesh.AddVert(b, fill, Vector2.zero);
            _mesh.AddVert(c, fill, Vector2.zero);
            _mesh.AddVert(d, fill, Vector2.zero);
            _mesh.AddTriangle(start, start + 1, start + 2);
            _mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
