using System;
using System.Collections.Generic;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // D: 오른쪽 마구간·요새·창고 관리 목록. 한 번에 하나만 펼침
    public sealed partial class ProtoUi
    {
        private const float SideWidth = 246f, HeaderHeight = 38f, HeaderGap = 7f;
        // 목록이 상세 패널을 덮지 않는 최대 높이. 넘으면 스크롤함
        private const float TrayMaxHeight = 495f;

        private static readonly BuildKind[] s_sideKinds = { BuildKind.Stable, BuildKind.Fort, BuildKind.Warehouse };
        private static readonly string[] s_sideTitles = { "마구간 관리", "요새 관리", "창고 관리" };

        private readonly RectTransform[] _sideHeaders = new RectTransform[3];
        private readonly Text[] _sideArrows = new Text[3];
        private RectTransform _sideTray;
        private int _openSide;
        private int _sideSignature;
        private Node _lastSideSelection;
        private float _trayScroll;

        private RectTransform SideHeader(BuildKind kind) => _sideHeaders[Array.IndexOf(s_sideKinds, kind)];

        private void BuildSide()
        {
            var area = Area("Side", new Vector2(1f, 1f), 1349f, 62f, SideWidth, HeaderHeight);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var header = _kit.Box(area, 0f, 0f, SideWidth, HeaderHeight, ProtoKit.Dark, 6, "SideHeader" + i);
                _kit.Label(header.transform, 24f, 0f, 180f, HeaderHeight, s_sideTitles[i], 16, ProtoKit.Paper, TextAnchor.MiddleLeft, true);
                _sideArrows[i] = _kit.Label(header.transform, 208f, 0f, 30f, HeaderHeight, "▶", 12, ProtoKit.Paper);
                ProtoKit.Clickable(header, () =>
                {
                    _openSide = _openSide == index ? -1 : index;
                    _trayScroll = 0f;
                });
                _sideHeaders[i] = header.rectTransform;
            }

            _sideTray = _kit.Node(area, "Tray", 0f, 0f, SideWidth, 0f);
        }

        private readonly List<Node> _sideNodes = new List<Node>();

        // 매 프레임 불리므로 목록을 새로 만들지 않고 재사용함
        private List<Node> NodesOf(BuildKind kind)
        {
            var type = kind == BuildKind.Stable ? NodeType.Stable : kind == BuildKind.Fort ? NodeType.Fort : NodeType.Warehouse;
            _sideNodes.Clear();
            foreach (var node in _game.Nodes)
            {
                if (node.Type == type)
                {
                    _sideNodes.Add(node);
                }
            }

            return _sideNodes;
        }

        private int TokensOf(BuildKind kind) => kind == BuildKind.Stable ? _game.StableTokens : kind == BuildKind.Fort ? _game.FortTokens : _game.WarehouseTokens;

        private void RefreshSide()
        {
            // 건물을 골랐으면 그 종류의 목록을 펼침
            var selected = _view.ConfigNode;
            if (selected != _lastSideSelection)
            {
                _lastSideSelection = selected;
                if (selected != null && selected.Type >= NodeType.Stable)
                {
                    _openSide = selected.Type == NodeType.Stable ? 0 : selected.Type == NodeType.Fort ? 1 : 2;
                }
            }

            var hash = new HashCode();
            hash.Add(_tuner?.Revision ?? 0);
            hash.Add(_openSide);
            hash.Add(selected?.Id ?? -1);
            if (_openSide >= 0)
            {
                var kind = s_sideKinds[_openSide];
                hash.Add(TokensOf(kind) > 0);
                hash.Add(_view.HasMode && _view.Mode == kind);
                foreach (var node in NodesOf(kind))
                {
                    hash.Add(node.Id);
                    hash.Add(node.LinesLevel);
                    var line = kind == BuildKind.Stable ? _game.LineById(node.LineId) : null;
                    hash.Add(line?.Carts.Count ?? 0);
                    if (kind == BuildKind.Warehouse)
                    {
                        foreach (var candidate in _game.Lines)
                        {
                            hash.Add(candidate.Nodes.Contains(node.Id));
                        }
                    }
                }
            }

            int signature = hash.ToHashCode();
            if (signature != _sideSignature)
            {
                _sideSignature = signature;
                RebuildSide();
            }

            Run(_sideBindings);
        }

        private void RebuildSide()
        {
            _sideBindings.Clear();
            ProtoKit.Clear(_sideTray);
            float y = 0f;
            for (int i = 0; i < 3; i++)
            {
                _sideHeaders[i].anchoredPosition = new Vector2(0f, -y);
                SetText(_sideArrows[i], _openSide == i ? "▼" : "▶");
                y += HeaderHeight;
                if (_openSide == i)
                {
                    y += 3f;
                    y += BuildTray(s_sideKinds[i], y);
                }

                y += HeaderGap;
            }
        }

        private float BuildTray(BuildKind kind, float top)
        {
            var nodes = NodesOf(kind);
            bool unused = TokensOf(kind) > 0;
            int count = nodes.Count + (unused ? 1 : 0);
            // 창고 목록은 윗줄(권한 칸)이 없음
            float headHeight = kind == BuildKind.Warehouse ? 10f : 52f;
            float cardHeight = 67f, step = 75f;
            int rows = Mathf.Max(1, (count + 1) / 2);
            float content = rows * step + 6f;
            float visible = Mathf.Min(content, TrayMaxHeight - headHeight - 90f);
            float height = headHeight + Mathf.Max(visible, 225f);

            var frame = _kit.Framed(_sideTray, 0f, top, SideWidth, height, ProtoKit.Paper, ProtoKit.Dark, 0, 2f);
            frame.transform.parent.GetComponent<Image>().raycastTarget = true;
            if (kind != BuildKind.Warehouse)
            {
                BuildTrayHead(kind, frame.transform);
            }

            var viewport = _kit.Box(frame.transform, 0f, headHeight, SideWidth - 4f, height - headHeight - 6f, Color.clear, 0, "Viewport");
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = _kit.Node(viewport.transform, "List", 0f, 0f, SideWidth - 4f, content);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            list.anchoredPosition = new Vector2(0f, _trayScroll);
            scroll.onValueChanged.AddListener(_ => _trayScroll = list.anchoredPosition.y);

            int slot = 0;
            if (unused)
            {
                BuildUnusedCard(kind, list, slot++);
            }

            foreach (var node in nodes)
            {
                var card = Card(list, slot++, cardHeight, node == _view.ConfigNode ? ProtoKit.Amber : ProtoKit.Edge, ProtoKit.Paper);
                var target = node;
                ProtoKit.Clickable(card.transform.parent.GetComponent<Image>(), () => OnSelect?.Invoke(target));
                Tag(card.transform, NodeName(node));
                if (kind == BuildKind.Stable)
                {
                    BuildStableCard(card.transform, node);
                }
                else if (kind == BuildKind.Fort)
                {
                    BuildFortCard(card.transform, node);
                }
                else
                {
                    BuildWarehouseCard(card.transform, node);
                }
            }

            if (count == 0)
            {
                _kit.Label(list, 0f, 40f, SideWidth - 4f, 30f, "아직 세운 건물이 없습니다", 12, ProtoKit.Muted);
            }

            return height;
        }

        private void BuildTrayHead(BuildKind kind, Transform frame)
        {
            if (kind == BuildKind.Stable)
            {
                var box = _kit.Framed(frame, 139f, 8f, 97f, 24f, ProtoKit.Paper, ProtoKit.Edge, 4, 1f);
                var label = _kit.Label(box.transform, 0f, 0f, 95f, 22f, string.Empty, 11, ProtoKit.Dark);
                Bind(_sideBindings, () => SetText(label, $"잔여 마차 {_game.CartTokens}대"));
            }
            else
            {
                _kit.TextButton(frame, 135f, 7f, 101f, 24f, "요새 권한 요청", 11, ProtoKit.Gray, ProtoKit.Muted, NotReady, "FortRequest", 3);
            }

            _kit.Box(frame, 8f, 39f, 228f, 2f, ProtoKit.Dark);
        }

        // 카드 두 장이 한 줄. 테두리 이미지가 부모이고 돌려주는 것은 안쪽 채움
        private Image Card(Transform list, int slot, float height, Color border, Color fill) =>
            _kit.Framed(list, 8f + slot % 2 * 120f, 2f + slot / 2 * (height + 8f), 112f, height, fill, border, 11, 1.5f, "Card");

        private void Tag(Transform card, string text)
        {
            var tag = _kit.Box(card, 3f, 3f, 57f, 16f, ProtoKit.Dark, 4);
            _kit.Label(tag.transform, 0f, 0f, 57f, 16f, text, 10, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
        }

        private void BuildUnusedCard(BuildKind kind, Transform list, int slot)
        {
            var card = Card(list, slot, 67f, ProtoKit.Amber, ProtoKit.AmberPale);
            Tag(card.transform, "미사용");
            bool placing = _view.HasMode && _view.Mode == kind;
            _kit.TextButton(card.transform, 22f, 29f, 65f, 26f, placing ? "배치 중" : "배치", 12,
                placing ? ProtoKit.Dark : ProtoKit.Amber, placing ? ProtoKit.Paper : ProtoKit.Dark, () => OnBuild?.Invoke(kind), "Place" + kind, 5);
            var count = _kit.Label(card.transform, 62f, 3f, 43f, 16f, string.Empty, 10, ProtoKit.Muted, TextAnchor.MiddleRight);
            Bind(_sideBindings, () => SetText(count, "×" + TokensOf(kind)));
        }

        // 아래 여섯 칸은 그 마구간의 마차 수
        private void BuildStableCard(Transform card, Node node)
        {
            _kit.Picture(card, 5f, 24f, 38f, 38f, "protoBarn", Color.white);
            var line = _game.LineById(node.LineId);
            int carts = line?.Carts.Count ?? 0;
            for (int i = 0; i < 6; i++)
            {
                var square = _kit.Framed(card, 53f + i % 3 * 17f, 23f + i / 3 * 17f, 14f, 14f,
                    i < carts ? ProtoKit.Dark : ProtoKit.Paper, ProtoKit.Dark, 3, 1.2f);
                square.raycastTarget = false;
            }

            if (line != null)
            {
                _kit.Box(card, 6f, 61f, 97f, 3f, Palette.LineColor(line.ColorIndex));
            }
        }

        private void BuildFortCard(Transform card, Node node)
        {
            _kit.Picture(card, 5f, 22f, 36f, 40f, "protoTower", Color.white);
            var stats = _kit.Label(card, 38f, 24f, 68f, 36f, string.Empty, 10, ProtoKit.Muted, TextAnchor.MiddleRight);
            Bind(_sideBindings, () => SetText(stats,
                $"공격력 <color=#23261F><b>{HudView.FormatNumber(Mathf.Round(_game.FortAttack(node)))}</b></color>\n공격속도 <color=#23261F><b>{_game.FortCooldown(node):0.##}</b></color>"));
        }

        private void BuildWarehouseCard(Transform card, Node node)
        {
            var colors = new List<Color>();
            foreach (var line in _game.Lines)
            {
                if (line.Nodes.Contains(node.Id))
                {
                    colors.Add(Palette.LineColor(line.ColorIndex));
                }
            }

            _kit.Label(card, 58f, 3f, 47f, 16f, $"노선 {colors.Count}/{_game.WarehouseLineLimit(node)}", 10, ProtoKit.Muted, TextAnchor.MiddleRight);
            _kit.Picture(card, 6f, 22f, 28f, 30f, "protoBarn", Color.white);
            for (int i = 0; i < 2; i++)
            {
                var resource = i == 0 ? Res.Food : Res.Weapon;
                var color = Palette.ColorOf(resource);
                float y = 22f + i * 17f;
                if (resource == Res.Food)
                {
                    _kit.Circle(card, 40f, y + 3f, 10f, color, true);
                }
                else
                {
                    _kit.Triangle(card, 39f, y + 2f, 12f, color, true);
                }

                var amount = _kit.Label(card, 53f, y, 28f, 15f, string.Empty, 10, ProtoKit.Dark, TextAnchor.MiddleLeft);
                _kit.Box(card, 83f, y + 6f, 20f, 4f, ProtoKit.Soft);
                var gauge = _kit.Box(card, 83f, y + 6f, 20f, 4f, color).rectTransform;
                Bind(_sideBindings, () =>
                {
                    int held = node.Get(resource), capacity = _game.WarehouseCapacity(node);
                    SetText(amount, $"<b>{held}</b>");
                    gauge.sizeDelta = new Vector2(capacity > 0 ? 20f * Mathf.Clamp01((float)held / capacity) : 0f, 4f);
                });
            }

            for (int i = 0; i < colors.Count; i++)
            {
                float width = 97f / colors.Count;
                _kit.Box(card, 6f + i * width, 58f, width - 1f, 4f, colors[i]);
            }
        }
    }
}
