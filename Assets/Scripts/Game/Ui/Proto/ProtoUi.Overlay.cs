using System.Collections.Generic;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 월드 위에 얹는 것(요새 상태 카드, 건설 안내)과 알림, 강화 성공 연출
    public sealed partial class ProtoUi
    {
        private const float NoticeDuration = 2.8f, EffectDuration = 0.9f;

        private sealed class FortCard
        {
            public RectTransform Root;
            public Image Border, Banner;
            public Text BannerText, Penalty;
            public Text[] Names = new Text[3];
            public Image[] Morale = new Image[4];
            public Image[] Food, Weapon;
        }

        private RectTransform _cardLayer, _banner, _tooltip, _notice, _effect;
        private Image _bannerBorder, _bannerFill;
        private Text _bannerText, _tooltipText, _noticeText, _effectText;
        private readonly Dictionary<int, FortCard> _fortCards = new Dictionary<int, FortCard>();
        private readonly List<int> _deadCards = new List<int>();
        private readonly List<RectTransform> _coins = new List<RectTransform>();
        private float _noticeLeft, _effectLeft;
        private int _fortSlots;

        private RectTransform FullScreen(string name)
        {
            var layer = _kit.Node(_gameRoot, name, 0f, 0f, 0f, 0f);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return layer;
        }

        private void BuildWorldOverlay()
        {
            _cardLayer = FullScreen("FortCards");

            var tooltip = _kit.Box(FullScreen("CursorLayer"), 0f, 0f, 190f, 50f, ProtoKit.Dark, 7, "Tooltip");
            _tooltipText = _kit.Label(tooltip.transform, 12f, 0f, 175f, 50f, string.Empty, 12, ProtoKit.Paper, TextAnchor.MiddleLeft);
            _tooltip = tooltip.rectTransform;
        }

        private void BuildNotice()
        {
            var bannerArea = Area("PlacementBanner", new Vector2(0.5f, 1f), 588f, 92f, 424f, 41f);
            _bannerBorder = _kit.Box(bannerArea, 0f, 0f, 424f, 41f, ProtoKit.Amber, 8);
            _bannerFill = _kit.Box(_bannerBorder.transform, 2f, 2f, 420f, 37f, ProtoKit.Paper, 7);
            _bannerText = _kit.Label(_bannerFill.transform, 10f, 0f, 400f, 37f, string.Empty, 14, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _banner = bannerArea;

            var noticeArea = Area("Notice", new Vector2(0.5f, 1f), 500f, 156f, 600f, 58f);
            var border = _kit.Box(noticeArea, 77f, 0f, 446f, 58f, ProtoKit.PriceRed, 9);
            var fill = _kit.Box(border.transform, 2f, 2f, 442f, 54f, ProtoKit.Dark, 8);
            _kit.Circle(fill.transform, 18f, 14f, 26f, ProtoKit.PriceRed);
            _kit.Label(fill.transform, 18f, 13f, 26f, 26f, "!", 16, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
            _noticeText = _kit.Label(fill.transform, 58f, 0f, 366f, 54f, string.Empty, 15, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
            _noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _notice = noticeArea;
            _notice.gameObject.SetActive(false);

            // 강화에 성공하면 마차 칸 관리 위쪽에서 동전이 흩어짐
            _effect = Area("UpgradeEffect", new Vector2(0.5f, 0f), 700f, 700f, 200f, 100f);
            for (int i = 0; i < 9; i++)
            {
                float size = 8f + i % 3 * 4f;
                _coins.Add(_kit.Circle(_effect, 100f, 50f, size, ProtoKit.Amber).rectTransform);
            }

            _effectText = _kit.Label(_effect, 120f, 6f, 110f, 26f, string.Empty, 17, ProtoKit.AmberSoft, TextAnchor.MiddleLeft, true);
            _effect.gameObject.SetActive(false);
        }

        /// <summary>화면 위쪽 가운데에 알림을 띄웁니다.</summary>
        public void ShowNotice(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            SetText(_noticeText, message);
            _noticeLeft = NoticeDuration;
            _notice.gameObject.SetActive(true);
        }

        private void PlayUpgradeEffect(int cost)
        {
            SetText(_effectText, "-" + cost + "G");
            _effectLeft = EffectDuration;
            _effect.gameObject.SetActive(true);
        }

        private void RefreshNotice(float dt)
        {
            if (_noticeLeft > 0f)
            {
                _noticeLeft -= dt;
                if (_noticeLeft <= 0f)
                {
                    _notice.gameObject.SetActive(false);
                }
            }

            if (_effectLeft > 0f)
            {
                _effectLeft -= dt;
                float progress = 1f - Mathf.Clamp01(_effectLeft / EffectDuration);
                for (int i = 0; i < _coins.Count; i++)
                {
                    float angle = i * Mathf.PI * 2f / _coins.Count;
                    float radius = 12f + progress * (40f + i % 3 * 14f);
                    _coins[i].anchoredPosition = new Vector2(100f + Mathf.Cos(angle) * radius, -50f + Mathf.Sin(angle) * radius * 0.6f);
                }

                if (_effectLeft <= 0f)
                {
                    _effect.gameObject.SetActive(false);
                }
            }

            RefreshPlacement();
        }

        private void RefreshPlacement()
        {
            bool placing = _view.HasMode, aiming = _view.AimingSkill;
            SetActive(_banner, placing || aiming);
            bool hovering = placing && _view.HoverInside;
            SetActive(_tooltip, hovering);
            if (aiming)
            {
                SetText(_bannerText, $"{_game.Character.SkillName} · 출격할 위치를 클릭 (우클릭 / Esc: 취소)");
                _bannerBorder.color = ProtoKit.Amber;
                _bannerFill.color = Palette.Panel;
            }

            if (!placing)
            {
                return;
            }

            bool fort = _view.Mode == BuildKind.Fort;
            string kind = _view.Mode == BuildKind.Stable ? "마구간" : fort ? "요새" : "창고";
            bool valid = !hovering || _game.CanPlace(_view.Mode, _view.Hover);
            string guide = fort ? "활성화 구역의 성벽 위를 클릭하세요" : "개척지 안 빈 곳을 클릭하세요";
            SetText(_bannerText, $"{kind} 배치 중 · {guide}");
            _bannerBorder.color = valid ? ProtoKit.Amber : ProtoKit.PriceRed;
            _bannerFill.color = Palette.Panel;
            if (!hovering)
            {
                return;
            }

            string reason = null;
            if (!valid)
            {
                if (fort)
                {
                    var snapped = _game.SnapWall(_view.Hover, out float off);
                    reason = off >= Game.WallSnap || Mathf.Abs(snapped.X) >= _game.HalfWidth - 20f ? "활성화 구역 밖" : "다른 건물과 너무 가까움";
                }
                else
                {
                    reason = _game.Inside(_view.Hover, 20f) ? "다른 건물과 너무 가까움" : "개척지 밖";
                }
            }

            SetText(_tooltipText, valid ? $"클릭: {kind} 배치\n우클릭 / Esc: 취소" : $"<color=#FF8A7A><b>건설 불가 · {reason}</b></color>\n우클릭 / Esc: 취소");
            var cursor = ScreenToCanvas(Input.mousePosition);
            _tooltip.anchoredPosition = new Vector2(cursor.x - 20f, -(cursor.y + 46f));
        }

        // 요새마다 사기·식량·무기 카드를 띄움. 정보 UI 토글로 끔
        private void RefreshWorldOverlay()
        {
            int slots = Mathf.Max(1, Mathf.RoundToInt(_game.Balance.FORT_CAP));
            if (slots != _fortSlots)
            {
                _fortSlots = slots;
                ProtoKit.Clear(_cardLayer);
                _fortCards.Clear();
            }

            SetActive(_cardLayer, _infoOn);
            if (!_infoOn)
            {
                return;
            }

            _deadCards.Clear();
            foreach (int id in _fortCards.Keys)
            {
                var node = _game.NodeById(id);
                if (node == null || node.Type != NodeType.Fort)
                {
                    _deadCards.Add(id);
                }
            }

            foreach (int id in _deadCards)
            {
                Destroy(_fortCards[id].Root.gameObject);
                _fortCards.Remove(id);
            }

            foreach (var node in _game.Nodes)
            {
                if (node.Type != NodeType.Fort)
                {
                    continue;
                }

                if (!_fortCards.TryGetValue(node.Id, out var card))
                {
                    card = BuildFortStatus(slots);
                    _fortCards[node.Id] = card;
                }

                UpdateFortStatus(card, node);
            }
        }

        private FortCard BuildFortStatus(int slots)
        {
            var card = new FortCard { Food = new Image[slots], Weapon = new Image[slots] };
            card.Border = _kit.Box(_cardLayer, 0f, 0f, 148f, 74f, ProtoKit.Edge, 10, "FortStatus");
            card.Root = card.Border.rectTransform;
            var fill = _kit.Box(card.Root, 1.5f, 1.5f, 145f, 71f, ProtoKit.Paper, 9).transform;
            string[] names = { "사기", "식량", "무기" };
            for (int row = 0; row < 3; row++)
            {
                float y = 5f + row * 14.5f;
                card.Names[row] = _kit.Label(fill, 12f, y, 26f, 14f, names[row], 10, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                var blocks = row == 0 ? card.Morale : row == 1 ? card.Food : card.Weapon;
                float step = Mathf.Min(12.5f, 88f / blocks.Length);
                for (int i = 0; i < blocks.Length; i++)
                {
                    blocks[i] = _kit.Box(fill, 36f + i * step, y + 3.5f, step - 2.5f, 7f, ProtoKit.Soft, 2);
                }
            }

            card.Penalty = _kit.Label(fill, 80f, 5f, 59f, 14f, string.Empty, 9, ProtoKit.Red, TextAnchor.MiddleRight, true);
            card.Banner = _kit.Box(fill, 6f, 51f, 133f, 16f, ProtoKit.Soft, 4);
            card.BannerText = _kit.Label(card.Banner.transform, 0f, 0f, 133f, 16f, string.Empty, 10, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            return card;
        }

        private void UpdateFortStatus(FortCard card, Node node)
        {
            var screen = ScreenToCanvas(_cameraFit.WorldToScreen(node.Position.X, node.Position.Y));
            card.Root.anchoredPosition = new Vector2(screen.x - 74f, -(screen.y + 26f));
            bool armed = node.Weapon > 0 || node.Ammo > 0f;
            int morale = Mathf.RoundToInt(node.Morale * 100f);
            card.Border.color = armed ? ProtoKit.Edge : ProtoKit.Red;
            for (int i = 0; i < card.Morale.Length; i++)
            {
                bool on = i < Mathf.CeilToInt(node.Morale * card.Morale.Length - 0.01f);
                card.Morale[i].color = on ? (morale < 100 && !armed ? ProtoKit.Red : ProtoKit.Dark) : ProtoKit.Soft;
            }

            for (int i = 0; i < card.Food.Length; i++)
            {
                card.Food[i].color = i < node.Food ? ProtoKit.Amber : ProtoKit.Soft;
                card.Weapon[i].color = i < node.Weapon ? Palette.Weapon : ProtoKit.Soft;
            }

            card.Names[1].color = node.Food > 0 ? ProtoKit.Dark : ProtoKit.Red;
            card.Names[2].color = armed ? ProtoKit.Dark : ProtoKit.Red;
            // 식량이 블록 줄을 가리지 않도록 사기가 낮을 때만 감소율을 표시
            SetText(card.Penalty, morale < 100 ? $"공격 -{100 - morale}%" : string.Empty);
            card.Banner.color = armed ? ProtoKit.Soft : ProtoKit.Red;
            card.BannerText.color = armed ? ProtoKit.Dark : ProtoKit.Paper;
            SetText(card.BannerText, armed ? $"공격 가능 · 공격력 {morale}%" : "공격 불가 · 무기 없음");
        }
    }
}
