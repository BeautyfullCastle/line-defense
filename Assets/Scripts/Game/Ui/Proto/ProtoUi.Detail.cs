using System;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // E: 고른 건물의 하단 상세 패널
    public sealed partial class ProtoUi
    {
        private const float CellWidth = 59.5f, CellHeight = 49f;
        // 마구간 패널에 보여 주는 마차 수
        private const int ShownCarts = 2;
        private const string LockedUpgradeText = "업그레이드 권한이 없습니다. 정부에서 권한이 부여되길 기다리세요.";

        private enum CellState
        {
            Empty, Food, Weapon, Price, Locked
        }

        private RectTransform _detail;
        private int _detailSignature;

        private void BuildDetail()
        {
            // 패널 안 좌표는 PPT의 왼쪽 위(32, 697) 기준
            _detail = Area("Detail", new Vector2(0.5f, 0f), 32f, 697f, 1483f, 203f);
        }

        private Node DetailNode()
        {
            var node = _view.ConfigNode;
            if (node == null || !_game.Nodes.Contains(node))
            {
                return null;
            }

            return node.Type == NodeType.Fort || node.Type == NodeType.Warehouse || node.Type == NodeType.Stable ? node : null;
        }

        private void RefreshDetail()
        {
            var node = DetailNode();
            SetActive(_detail, node != null);
            if (node == null)
            {
                _detailSignature = 0;
                return;
            }

            var hash = new HashCode();
            hash.Add(node.Id);
            hash.Add(node.SlotFood);
            hash.Add(node.AttackLevel);
            hash.Add(node.SpeedLevel);
            hash.Add(_game.CartCapacity());
            hash.Add(_game.WarehouseCapacity());
            hash.Add(_game.MaxUpgradeLevel());
            if (node.Type == NodeType.Fort)
            {
                hash.Add(_game.Gold >= _game.UpgradeCost(node.AttackLevel));
                hash.Add(_game.Gold >= _game.UpgradeCost(node.SpeedLevel));
                hash.Add(_game.UpgradeCost(node.AttackLevel));
                hash.Add(_game.UpgradeCost(node.SpeedLevel));
            }

            if (node.Type == NodeType.Stable)
            {
                var line = _game.LineById(node.LineId);
                hash.Add(line?.Carts.Count ?? 0);
                for (int i = 0; line != null && i < Mathf.Min(ShownCarts, line.Carts.Count); i++)
                {
                    hash.Add(line.Carts[i].Food);
                    hash.Add(line.Carts[i].Weapon);
                }

                hash.Add(line?.Loop ?? false);
                hash.Add(_game.CartTokens > 0);
            }

            int signature = hash.ToHashCode();
            if (signature != _detailSignature)
            {
                _detailSignature = signature;
                RebuildDetail(node);
            }

            Run(_detailBindings);
        }

        private void RebuildDetail(Node node)
        {
            _detailBindings.Clear();
            ProtoKit.Clear(_detail);
            var panel = _kit.Box(_detail, 0f, 0f, 1483f, 203f, ProtoKit.Dark);
            panel.raycastTarget = true;
            var root = panel.transform;

            var iconBox = _kit.Box(root, 24f, 21f, 110f, 110f, ProtoKit.Paper, 16);
            string icon = node.Type == NodeType.Fort ? "protoTower" : node.Type == NodeType.Stable ? "protoHorseshoe" : "protoBarn";
            _kit.Picture(iconBox.transform, 16f, 16f, 78f, 78f, icon, Color.white);
            _kit.Label(root, 9f, 148f, 140f, 32f, NodeName(node), 22, ProtoKit.Paper, TextAnchor.MiddleCenter, true);

            if (node.Type == NodeType.Fort)
            {
                BuildFortDetail(root, node);
            }
            else if (node.Type == NodeType.Stable)
            {
                BuildStableDetail(root, node);
            }
            else
            {
                BuildWarehouseDetail(root, node);
            }
        }

        private Transform Section(Transform root, float x, float width, string title)
        {
            _kit.Label(root, x, 15f, width, 30f, title, 22, ProtoKit.Paper, TextAnchor.MiddleLeft, true);
            return _kit.Framed(root, x, 56f, width, 130f, ProtoKit.Tray, Palette.Muted, 0, 1f).transform;
        }

        private void BuildStableDetail(Transform root, Node node)
        {
            var line = _game.LineById(node.LineId);
            if (line == null)
            {
                return;
            }

            var status = Section(root, 159f, 233f, "마차 운영 현황");
            _kit.Label(status, 24f, 8f, 190f, 24f, "해당 마구간 마차 수", 13, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _kit.Box(status, 15f, 38f, 202f, 40f, Color.white, 6);
            _kit.TextButton(status, 15f, 38f, 40f, 40f, "−", 18, ProtoKit.Dark, ProtoKit.Paper,
                () => ShowNotice("배치한 마차는 회수할 수 없습니다"), "CartMinus");
            _kit.Label(status, 55f, 38f, 122f, 40f, line.Carts.Count + "대", 19, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            _kit.TextButton(status, 177f, 38f, 40f, 40f, "+", 18, _game.CartTokens > 0 ? ProtoKit.Amber : ProtoKit.Edge, ProtoKit.Dark, () =>
            {
                if (!_game.AddCart(line))
                {
                    ShowNotice("미사용 마차가 없습니다");
                }
            }, "CartPlus");
            var note = _kit.Box(status, 15f, 89f, 202f, 28f, ProtoKit.Soft, 5);
            var remaining = _kit.Label(note.transform, 10f, 0f, 186f, 28f, string.Empty, 12, ProtoKit.Muted, TextAnchor.MiddleLeft);
            Bind(_detailBindings, () => SetText(remaining, $"미사용 마차 {_game.CartTokens}대 남음"));

            var loads = Section(root, 417f, 450f, "마차 적재 현황");
            BuildCartLoads(loads, line);
            string shown = line.Carts.Count > ShownCarts ? $"{line.Carts.Count}대 중 {ShownCarts}대 표시" : "알아서 골라 싣습니다";
            _kit.Label(root, 617f, 17f, 249f, 30f, shown, 13, ProtoKit.Edge, TextAnchor.MiddleRight);

            var upgrades = Section(root, 891f, 568f, "마구간 강화");
            BuildLockedUpgradeGrid(upgrades, 38f);
            BuildLockedUpgradeGrid(upgrades, 303f);

            _kit.TextButton(root, 1355f, 19f, 104f, 26f, line.Loop ? "순환 해제" : "노선 초기화", 12, ProtoKit.Tray, ProtoKit.Dark, () =>
            {
                if (line.Loop)
                {
                    _game.BreakLoop(line);
                }
                else
                {
                    _game.ResetLine(line);
                }
            }, "ResetLine");
        }

        private void BuildWarehouseDetail(Transform root, Node node)
        {
            var slots = Section(root, 159f, 700f, "창고 칸 관리");
            BuildSlotGrid(slots, 700f, 11, node.SlotFood, node.SlotWeapon, food => _game.SetWarehouseFoodSlots(node, food));
            var held = _kit.Label(root, 360f, 17f, 499f, 30f, string.Empty, 13, ProtoKit.Edge, TextAnchor.MiddleRight);
            Bind(_detailBindings, () => SetText(held, $"보관 식량 {node.Food} · 무기 {node.Weapon}"));

            var upgrades = Section(root, 885f, 574f, "창고 강화");
            BuildLockedUpgradeGrid(upgrades, 42f);
            BuildLockedUpgradeGrid(upgrades, 307f);
        }

        // 마차 한 대가 한 줄. 칸에 자원 종류는 없고 지금 실은 짐만 보임. 적재량 뒤의 칸은 아직 없는 구매 기능
        private void BuildCartLoads(Transform tray, Line line)
        {
            int capacity = _game.CartCapacity();
            int columns = Mathf.Max(7, capacity);
            float cellWidth = Mathf.Min(CellWidth, 420f / columns);
            float left = (450f - cellWidth * columns) * 0.5f;
            for (int row = 0; row < ShownCarts; row++)
            {
                var cart = row < line.Carts.Count ? line.Carts[row] : null;
                for (int column = 0; column < columns; column++)
                {
                    float x = left + column * cellWidth, y = 15f + row * CellHeight;
                    if (column < capacity)
                    {
                        var state = cart == null ? CellState.Empty
                            : column < cart.Food ? CellState.Food
                            : column < cart.Food + cart.Weapon ? CellState.Weapon : CellState.Empty;
                        Cell(tray, x, y, cellWidth, state, null, false, null, "CartLoadCell");
                    }
                    else if (column < capacity + 2)
                    {
                        Cell(tray, x, y, cellWidth, CellState.Price, column == capacity ? "100G" : "200G", false, NotReady, "BuySlot");
                    }
                    else
                    {
                        Cell(tray, x, y, cellWidth, CellState.Locked, null, false, () => ShowNotice(LockedUpgradeText), "LockedCell");
                    }
                }
            }
        }

        // 창고 칸. 윗줄은 식량 칸, 아랫줄은 무기 칸. 채운 칸을 누르면 다른 자원 칸으로 바뀜
        private void BuildSlotGrid(Transform tray, float trayWidth, int minColumns, int foodSlots, int weaponSlots, Action<int> setFood)
        {
            int columns = Mathf.Max(minColumns, Mathf.Max(foodSlots, weaponSlots));
            float cellWidth = Mathf.Min(CellWidth * (minColumns > 7 ? 1.02f : 1f), (trayWidth - 30f) / columns);
            float left = (trayWidth - cellWidth * columns) * 0.5f;
            for (int row = 0; row < 2; row++)
            {
                bool food = row == 0;
                int owned = food ? foodSlots : weaponSlots;
                for (int column = 0; column < columns; column++)
                {
                    float x = left + column * cellWidth, y = 15f + row * CellHeight;
                    int beyond = column - owned;
                    if (beyond < 0)
                    {
                        int next = food ? foodSlots - 1 : foodSlots + 1;
                        Cell(tray, x, y, cellWidth, food ? CellState.Food : CellState.Weapon, null, false, () => setFood(next), "SlotCell");
                    }
                    else if (beyond < 2)
                    {
                        // 칸 구매는 아직 없는 기능이라 모양만 둠
                        Cell(tray, x, y, cellWidth, CellState.Price, beyond == 0 ? "100G" : "200G", false, NotReady, "BuySlot");
                    }
                    else
                    {
                        Cell(tray, x, y, cellWidth, CellState.Locked, null, false, () => ShowNotice(LockedUpgradeText), "LockedCell");
                    }
                }
            }
        }

        private void BuildLockedUpgradeGrid(Transform tray, float left)
        {
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    var state = column < 2 ? CellState.Empty : column == 2 ? CellState.Price : CellState.Locked;
                    Action click = column == 3 ? () => ShowNotice(LockedUpgradeText) : (Action)NotReady;
                    Cell(tray, left + column * 56.5f, 15f + row * CellHeight, 56.5f, state, column == 2 ? "200G" : null, false, column < 2 ? null : click, "LockedUpgrade");
                }
            }
        }

        private void BuildFortDetail(Transform root, Node node)
        {
            var spec = Section(root, 156f, 225f, "요새 스팩");
            SpecRow(spec, 0, "공격력", () => HudView.FormatNumber(Mathf.Round(_game.FortAttack(node))));
            SpecRow(spec, 1, "공격 속도", () => _game.FortCooldown(node).ToString("0.##"));
            SpecRow(spec, 2, "공격 범위", () => HudView.FormatNumber(_game.Balance.RANGE));

            // 특수 무기는 아직 없는 기능이라 모두 미보유로 둠
            var weapons = Section(root, 408f, 457f, "특수 무기 현황");
            string[] names = { "화포", "마법", "발리스타", "발리스타", "발리스타" };
            string[] icons = { "protoCannon", "protoMagic", "protoBallista", "protoBallista", "protoBallista" };
            for (int i = 0; i < names.Length; i++)
            {
                var card = _kit.Box(weapons, 17f + i * 86.7f, 9f, 77f, 112f, ProtoKit.Soft, 10, "SpecialWeapon");
                ProtoKit.Clickable(card, NotReady);
                _kit.Label(card.transform, 0f, 4f, 77f, 18f, names[i], 11, ProtoKit.Muted);
                _kit.Picture(card.transform, 20f, 24f, 37f, 37f, icons[i], new Color(1f, 1f, 1f, 0.45f));
                _kit.Label(card.transform, 0f, 62f, 77f, 18f, "—", 11, ProtoKit.Muted);
                var badge = _kit.Box(card.transform, 5f, 85f, 67f, 21f, ProtoKit.Edge, 5);
                _kit.Label(badge.transform, 0f, 0f, 67f, 21f, "미보유", 10, ProtoKit.Muted, TextAnchor.MiddleCenter, true);
            }

            var upgrades = Section(root, 891f, 568f, "요새 강화");
            BuildFortUpgradeGrid(upgrades, 38f, node, true);
            BuildFortUpgradeGrid(upgrades, 303f, node, false);
            _kit.Label(root, 1150f, 17f, 309f, 30f, "왼쪽 공격력 · 오른쪽 공격 속도", 13, ProtoKit.Edge, TextAnchor.MiddleRight);
        }

        private void SpecRow(Transform tray, int row, string title, Func<string> value)
        {
            float y = 12f + row * 37f;
            _kit.Label(tray, 24f, y, 100f, 32f, title, 15, ProtoKit.Muted, TextAnchor.MiddleLeft);
            var label = _kit.Label(tray, 90f, y, 112f, 32f, string.Empty, 18, ProtoKit.Dark, TextAnchor.MiddleRight, true);
            Bind(_detailBindings, () => SetText(label, value()));
            if (row < 2)
            {
                _kit.Box(tray, 16f, y + 34f, 194f, 1f, ProtoKit.Edge);
            }
        }

        // 칸 하나가 강화 한 단계. 위에서 아래, 왼쪽에서 오른쪽 순서로 채움
        private void BuildFortUpgradeGrid(Transform tray, float left, Node node, bool attack)
        {
            int level = attack ? node.AttackLevel : node.SpeedLevel;
            int max = _game.MaxUpgradeLevel();
            int columns = Mathf.Max(4, (max + 1) / 2);
            float width = 226f / columns;
            for (int column = 0; column < columns; column++)
            {
                for (int row = 0; row < 2; row++)
                {
                    int index = column * 2 + row;
                    float x = left + column * width, y = 15f + row * CellHeight;
                    if (index < level)
                    {
                        var filled = Cell(tray, x, y, width, CellState.Empty, null, false, null, "FortLevel");
                        _kit.Circle(filled.transform, width * 0.5f - 9f, 15f, 18f, attack ? ProtoKit.Red : ProtoKit.Amber);
                    }
                    else if (index == level && index < max)
                    {
                        int cost = _game.UpgradeCost(level);
                        Cell(tray, x, y, width, CellState.Price, cost + "G", _game.Gold < cost, () => Upgrade(node, attack),
                            attack ? "UpgradeAttack" : "UpgradeSpeed");
                    }
                    else if (index < max)
                    {
                        Cell(tray, x, y, width, CellState.Empty, null, false, null, "NextLevel");
                    }
                    else
                    {
                        Cell(tray, x, y, width, CellState.Locked, null, false, () => ShowNotice(LockedUpgradeText), "LockedCell");
                    }
                }
            }
        }

        private void Upgrade(Node node, bool attack)
        {
            int cost = _game.UpgradeCost(attack ? node.AttackLevel : node.SpeedLevel);
            if (_game.UpgradeFort(node, attack))
            {
                ShowGoldSpent(cost);
                PlayUpgradeEffect(cost);
            }
            else if (_game.Gold < cost)
            {
                ShowNotice($"코인이 부족합니다 (보유 {Gold(_game.Gold)} / 필요 {cost}G)");
            }
        }

        private Image Cell(Transform parent, float x, float y, float width, CellState state, string price, bool tooExpensive, Action onClick, string name)
        {
            var fill = state == CellState.Price ? ProtoKit.AmberSoft : state == CellState.Locked ? ProtoKit.Locked : Color.white;
            var border = _kit.Box(parent, x, y, width + 1f, CellHeight + 1f, ProtoKit.Dark, 0, name);
            var cell = _kit.Box(border.transform, 1f, 1f, width - 1f, CellHeight - 1f, fill, 0, "Fill");
            float center = (width - 1f) * 0.5f;
            if (state == CellState.Food)
            {
                _kit.Circle(cell.transform, center - 13f, 11f, 26f, ProtoKit.Amber, true);
            }
            else if (state == CellState.Weapon)
            {
                _kit.Triangle(cell.transform, center - 14f, 9f, 28f, Palette.Weapon, true);
            }
            else if (state == CellState.Price)
            {
                _kit.Label(cell.transform, 0f, 0f, width - 1f, CellHeight - 1f, price, 15,
                    tooExpensive ? ProtoKit.PriceRed : ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            }
            else if (state == CellState.Locked)
            {
                Cross(cell.transform, center, (CellHeight - 1f) * 0.5f, 20f, ProtoKit.Edge);
            }

            if (onClick != null)
            {
                ProtoKit.Clickable(border, onClick);
            }

            return cell;
        }

        private void Cross(Transform parent, float centerX, float centerY, float length, Color color)
        {
            for (int i = 0; i < 2; i++)
            {
                var bar = _kit.Box(parent, 0f, 0f, 1.5f, length, color).rectTransform;
                bar.pivot = new Vector2(0.5f, 0.5f);
                bar.anchoredPosition = new Vector2(centerX, -centerY);
                bar.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
            }
        }
    }
}
