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
        private const string LockedUpgradeText = "업그레이드 권한이 없습니다. 정부에서 권한이 부여되길 기다리세요.";

        private enum CellState
        {
            Empty, Food, Weapon, Price, Locked
        }

        // 하단 띠 = 왼쪽 미니맵 + 오른쪽 상세 패널. 폭은 PPT 픽셀
        private const float BottomWidth = 1483f, MiniMapWidth = 290f, BottomGap = 8f;
        private const float DetailPanelWidth = BottomWidth - MiniMapWidth - BottomGap;

        // 상세 패널 오른쪽의 강화 버튼 영역
        private const float UpgradeGap = 8f;

        private RectTransform _bottom, _detail;
        private int _detailSignature;
        private int _shownCart, _shownCartStable;

        // 마구간 패널에 보여 주는 마차 번호. 다른 마구간을 고르면 첫 마차부터 봄
        private int ShownCartIndex(Node stable, Line line)
        {
            if (_shownCartStable != stable.Id)
            {
                _shownCartStable = stable.Id;
                _shownCart = 0;
            }

            return Mathf.Clamp(_shownCart, 0, Mathf.Max(0, line.Carts.Count - 1));
        }

        private void BuildDetail()
        {
            // 하단 띠 안 좌표는 PPT의 왼쪽 위(32, 697) 기준. 상세 패널 안 좌표는 패널 왼쪽 위 기준
            _bottom = Area("BottomBar", new Vector2(0.5f, 0f), 32f, 697f, BottomWidth, 203f);
            BuildMiniMap(_bottom, MiniMapWidth, 203f);
            _detail = _kit.Node(_bottom, "Detail", MiniMapWidth + BottomGap, 0f, DetailPanelWidth, 203f);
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
            hash.Add(_tuner?.Revision ?? 0);
            hash.Add(node.Id);
            hash.Add(node.Type == NodeType.Warehouse ? node.Food : 0);
            hash.Add(node.Type == NodeType.Warehouse ? node.Weapon : 0);
            foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            {
                if (!Game.IsPerCart(type) && Game.UpgradeOwner(type) == node.Type)
                {
                    int level = Game.UpgradeLevel(node, type);
                    hash.Add(level);
                    hash.Add(_game.MaxUpgradeLevel(type));
                    hash.Add(_game.Gold >= _game.UpgradeCost(type, level));
                }
            }

            if (node.Type == NodeType.Stable)
            {
                var line = _game.LineById(node.LineId);
                hash.Add(line?.Carts.Count ?? 0);
                if (line != null && line.Carts.Count > 0)
                {
                    int shownIndex = ShownCartIndex(node, line);
                    var shown = line.Carts[shownIndex];
                    hash.Add(shownIndex);
                    hash.Add(shown.Food);
                    hash.Add(shown.Weapon);
                    hash.Add(_game.MaxUpgradeLevel(UpgradeType.CartCapacity));
                    hash.Add(_game.Gold >= _game.CartCapacityCost(shown));
                    foreach (var cart in line.Carts)
                    {
                        hash.Add(cart.CapacityLevel);
                    }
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
            var panel = _kit.Box(_detail, 0f, 0f, DetailPanelWidth, 203f, ProtoKit.Dark);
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
            if (line.Carts.Count > 0)
            {
                int shownIndex = ShownCartIndex(node, line);
                BuildCartTabs(root, line, shownIndex);
                BuildCartLoads(loads, line.Carts[shownIndex]);
            }

            // 마차 칸수는 위의 적재 칸에서 마차마다 직접 사므로 여기에는 마굿간 전체에 드는 강화만 둠
            var upgrades = Section(root, 891f, 270f, "마구간 강화");
            float width = UpgradeButtonWidth(270f, 2);
            UpgradeButton(upgrades, 0, width, node, UpgradeType.CartSpeed, "이동 속도", value => value.ToString("0"));
            UpgradeButton(upgrades, 1, width, node, UpgradeType.CartDwell, "상하차", value => value.ToString("0.##") + "초");

            _kit.TextButton(root, 1057f, 19f, 104f, 26f, line.Loop ? "순환 해제" : "노선 초기화", 12, ProtoKit.Tray, ProtoKit.Dark, () =>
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
            var storage = Section(root, 159f, 700f, "창고 보관 현황");
            BuildStorage(storage, 700f, node);
            var held = _kit.Label(root, 360f, 17f, 499f, 30f, string.Empty, 13, ProtoKit.Edge, TextAnchor.MiddleRight);
            Bind(_detailBindings, () => SetText(held,
                $"식량 {node.Food} · 무기 {node.Weapon}  |  자동 몫 식량 {_game.WarehouseQuota(node, Res.Food)} · 무기 {_game.WarehouseQuota(node, Res.Weapon)}"));

            var upgrades = Section(root, 891f, 270f, "창고 강화");
            float width = UpgradeButtonWidth(270f, 2);
            UpgradeButton(upgrades, 0, width, node, UpgradeType.WarehouseCapacity, "보관 칸", value => Mathf.RoundToInt(value) + "칸");
            UpgradeButton(upgrades, 1, width, node, UpgradeType.WarehouseLines, "연결 노선", value => Mathf.RoundToInt(value) + "개");
        }

        // 마차마다의 탭. 고른 마차의 적재 칸과 칸수 업그레이드만 아래에 보임
        private void BuildCartTabs(Transform root, Line line, int shownIndex)
        {
            const float Left = 592f, Width = 275f, Gap = 4f;
            int count = line.Carts.Count;
            float tabWidth = Mathf.Min(88f, (Width - Gap * (count - 1)) / count);
            float x = Left + Width - (tabWidth + Gap) * count + Gap;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                // 탭이 좁으면 번호만 보임
                string title = tabWidth >= 62f ? $"{i + 1}호차 {_game.CartCapacity(line.Carts[i])}칸" : (i + 1).ToString();
                bool selected = i == shownIndex;
                _kit.TextButton(root, x + i * (tabWidth + Gap), 19f, tabWidth, 28f, title, 12,
                    selected ? ProtoKit.Amber : ProtoKit.Tray, ProtoKit.Dark, () => _shownCart = index, "CartTab" + i, 5);
            }
        }

        // 마차 한 대의 적재 칸. 칸에 자원 종류는 없고 지금 실은 짐만 보임. 가격 칸을 사면 이 마차의 칸수만 늘어남
        private void BuildCartLoads(Transform tray, Cart cart)
        {
            int cost = _game.CartCapacityCost(cart);
            int levelsLeft = _game.MaxUpgradeLevel(UpgradeType.CartCapacity) - cart.CapacityLevel;
            BuildCapacityGrid(tray, 450f, 7, _game.CartCapacity(cart), levelsLeft, _game.Balance.STB_CAP_STEP,
                index => LoadState(index, cart.Food, cart.Weapon), cost, () => Buy(cost, () => _game.UpgradeCart(cart)), "BuyCartCapacity");
        }

        // 창고의 보관 칸. 칸 수는 강화 버튼으로 늘림
        private void BuildStorage(Transform tray, float trayWidth, Node warehouse) =>
            BuildCapacityGrid(tray, trayWidth, 11, _game.WarehouseCapacity(warehouse),
                _game.MaxUpgradeLevel(UpgradeType.WarehouseCapacity) - Game.UpgradeLevel(warehouse, UpgradeType.WarehouseCapacity),
                _game.Balance.WH_CAP_STEP, index => LoadState(index, warehouse.Food, warehouse.Weapon));

        private static CellState LoadState(int index, int food, int weapon) =>
            index < food ? CellState.Food : index < food + weapon ? CellState.Weapon : CellState.Empty;

        // 한 열에 두 칸씩, 위에서 아래, 왼쪽에서 오른쪽 순서로 놓음.
        // buy가 있으면 가진 칸 다음에 가격 칸과 잠긴 칸을 두어 칸을 직접 사게 하고, 없으면 가진 칸만 놓음
        private void BuildCapacityGrid(Transform tray, float trayWidth, int minColumns, int capacity, int levelsLeft, float stepValue,
            Func<int, CellState> ownedState, int cost = 0, Action buy = null, string buyName = null)
        {
            int step = Mathf.Max(1, Mathf.RoundToInt(stepValue));
            levelsLeft = Mathf.Max(0, levelsLeft);
            // 지금 살 수 있는 최대까지의 칸수. 열 수를 여기에 맞춰 두면 살 때마다 칸 크기가 바뀌지 않음
            int reachable = capacity + levelsLeft * step;
            int columns = Mathf.Max(minColumns, Mathf.CeilToInt(reachable / 2f));
            float cellWidth = Mathf.Min(CellWidth, (trayWidth - 30f) / columns);
            float left = (trayWidth - cellWidth * columns) * 0.5f;
            int count = buy != null ? columns * 2 : capacity;
            for (int i = 0; i < count; i++)
            {
                float x = left + i / 2 * cellWidth, y = 15f + i % 2 * CellHeight;
                if (i < capacity)
                {
                    Cell(tray, x, y, cellWidth, ownedState(i), null, false, null, "OwnedCell");
                }
                else if (levelsLeft > 0 && i < capacity + step)
                {
                    Cell(tray, x, y, cellWidth, CellState.Price, cost + "G", _game.Gold < cost, buy, buyName);
                }
                else
                {
                    string message = i < reachable ? "앞 칸부터 구매할 수 있습니다" : LockedUpgradeText;
                    Cell(tray, x, y, cellWidth, CellState.Locked, null, false, () => ShowNotice(message), "LockedCell");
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

            var upgrades = Section(root, 891f, 270f, "요새 강화");
            float width = UpgradeButtonWidth(270f, 2);
            UpgradeButton(upgrades, 0, width, node, UpgradeType.FortAttack, "공격력", value => HudView.FormatNumber(Mathf.Round(value)));
            UpgradeButton(upgrades, 1, width, node, UpgradeType.FortSpeed, "공격 간격", value => value.ToString("0.##") + "초");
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

        private static float UpgradeButtonWidth(float trayWidth, int count) => (trayWidth - UpgradeGap * (count + 1)) / count;

        private void UpgradeButton(Transform tray, int slot, float width, Node node, UpgradeType type, string title, Func<float, string> format)
        {
            int level = Game.UpgradeLevel(node, type);
            UpgradeButton(tray, slot, width, type, title, level, _game.UpgradeCost(type, level), format, () => Upgrade(node, type), "Upgrade" + type);
        }

        // 강화 한 종류의 버튼 하나. 누르면 한 단계 오르고 같은 자리가 다음 단계 버튼이 됨
        private void UpgradeButton(Transform tray, int slot, float width, UpgradeType type, string title, int level, int cost,
            Func<float, string> format, Action buy, string name)
        {
            const float Top = 8f, Height = 114f, PriceHeight = 32f;
            int max = _game.MaxUpgradeLevel(type);
            bool maxed = level >= max;
            bool tooExpensive = _game.Gold < cost;
            float x = UpgradeGap + slot * (width + UpgradeGap);
            var button = _kit.Box(tray, x, Top, width, Height, ProtoKit.Dark, 9, name);
            var face = _kit.Box(button.transform, 1.5f, 1.5f, width - 3f, Height - 3f, maxed ? ProtoKit.Soft : Color.white, 8, "Fill");
            _kit.Label(face.transform, 0f, 3f, width - 3f, 22f, title, 14, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            _kit.Label(face.transform, 0f, 25f, width - 3f, 18f, $"Lv {level} / {max}", 11, ProtoKit.Muted);
            string now = format(_game.UpgradeValue(type, level));
            _kit.Label(face.transform, 0f, 46f, width - 3f, 26f, maxed ? now : now + " → " + format(_game.UpgradeValue(type, level + 1)), 14,
                ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            var price = _kit.Box(face.transform, 5f, Height - 3f - PriceHeight - 5f, width - 13f, PriceHeight,
                maxed ? ProtoKit.Locked : tooExpensive ? ProtoKit.Edge : ProtoKit.AmberSoft, 6);
            _kit.Label(price.transform, 0f, 0f, width - 13f, PriceHeight, maxed ? "MAX" : cost + "G", 15,
                maxed ? ProtoKit.Paper : tooExpensive ? ProtoKit.PriceRed : ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            // 최대 레벨이면 눌렀을 때 이유를 알림. 한계 돌파 보급으로 최대가 늘면 다시 살 수 있음
            ProtoKit.Clickable(button, maxed ? () => ShowNotice(LockedUpgradeText) : buy);
        }

        private void Upgrade(Node node, UpgradeType type)
        {
            Buy(_game.UpgradeCost(type, Game.UpgradeLevel(node, type)), () => _game.Upgrade(node, type));
        }

        // 업그레이드를 사 보고, 샀으면 연출을, 골드가 모자라면 알림을 보임
        private void Buy(int cost, Func<bool> purchase)
        {
            if (purchase())
            {
                ShowGoldSpent(cost);
                PlayUpgradeEffect(cost);
            }
            else if (_game.Gold < cost)
            {
                ShowNotice($"코인이 부족합니다 (보유 {Gold(_game.Gold)} / 필요 {cost}G)");
            }
        }

        // 적재 칸 하나. 가격 칸과 잠긴 칸은 눌러서 사거나 이유를 봄
        private void Cell(Transform parent, float x, float y, float width, CellState state, string price, bool tooExpensive, Action onClick, string name)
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
