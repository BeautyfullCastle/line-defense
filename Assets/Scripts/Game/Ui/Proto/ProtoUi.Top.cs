using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 상단: A 장군 카드, B 디펜스 기간과 다음 보급, C 정보 UI 토글과 버튼
    public sealed partial class ProtoUi
    {
        private Text _hpText, _goldText, _goldDelta, _periodText, _supplyText, _speedText, _toggleText;
        private RectTransform _hpFill;
        private Image _toggleTrack, _toggleKnob;
        private GameObject _pauseIcon, _playIcon;
        private float _goldDeltaLeft;

        private void BuildTop()
        {
            BuildGeneralCard();
            BuildPeriod();
            BuildButtons();
        }

        private void BuildGeneralCard()
        {
            var area = Area("TopLeft", new Vector2(0f, 1f), 9f, 9f, 272f, 76f);
            var card = _kit.Framed(area, 0f, 0f, 272f, 76f, ProtoKit.Paper, ProtoKit.Dark, 12, 2f);
            card.transform.parent.GetComponent<Image>().raycastTarget = true;
            var portrait = _kit.Framed(card.transform, 6f, 6f, 62f, 62f, ProtoKit.Gray, Palette.Muted, 2, 1f);
            _kit.Label(portrait.transform, 0f, 0f, 60f, 60f, "초상화", 11, ProtoKit.Muted);
            _kit.Label(card.transform, 84f, 3f, 170f, 22f, "이영지 장군", 14, ProtoKit.Dark, TextAnchor.MiddleLeft, true);

            _kit.Label(card.transform, 84f, 27f, 18f, 16f, "HP", 11, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            var bar = _kit.Framed(card.transform, 99f, 28f, 158f, 13f, Color.white, ProtoKit.Dark, 0, 1f);
            _hpFill = _kit.Box(bar.transform, 0f, 0f, 156f, 11f, ProtoKit.Red).rectTransform;
            _hpText = _kit.Label(bar.transform, 0f, -2f, 156f, 15f, string.Empty, 10, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            _hpRect = _hpText.rectTransform;

            _kit.Circle(card.transform, 75f, 48f, 16f, ProtoKit.Dark);
            _kit.Circle(card.transform, 76.5f, 49.5f, 13f, ProtoKit.Amber);
            _goldDelta = _kit.Label(card.transform, 110f, 47f, 86f, 18f, string.Empty, 11, ProtoKit.PriceRed, TextAnchor.MiddleRight, true);
            _goldText = _kit.Label(card.transform, 150f, 47f, 106f, 18f, string.Empty, 13, ProtoKit.Dark, TextAnchor.MiddleRight, true);
            _goldRect = _goldText.rectTransform;
        }

        private void BuildPeriod()
        {
            var area = Area("TopCenter", new Vector2(0.5f, 1f), 637f, 0f, 326f, 84f);
            var banner = _kit.Banner(area, 0f, 0f, 326f, 48f, 12f, ProtoKit.Dark);
            _kit.Label(banner.transform, 30f, 9f, 130f, 28f, "디펜스 기간", 17, ProtoKit.Paper, TextAnchor.MiddleLeft, true);
            _periodText = _kit.Label(banner.transform, 150f, 7f, 144f, 32f, string.Empty, 23, ProtoKit.Paper, TextAnchor.MiddleRight, true);

            var pill = _kit.Framed(area, 51f, 51f, 224f, 33f, ProtoKit.Paper, ProtoKit.Dark, 16, 2f);
            _kit.Picture(pill.transform, 17f, 5f, 20f, 20f, "protoSupplyBox", Color.white);
            _kit.Label(pill.transform, 50f, 4f, 106f, 22f, "다음 보급까지", 13, ProtoKit.Muted, TextAnchor.MiddleLeft);
            _supplyText = _kit.Label(pill.transform, 130f, 3f, 74f, 24f, string.Empty, 17, ProtoKit.Dark, TextAnchor.MiddleRight, true);
        }

        private void BuildButtons()
        {
            var area = Area("TopRight", new Vector2(1f, 1f), 1249f, 9f, 332f, 40f);

            var box = _kit.Framed(area, 0f, 3f, 147f, 34f, ProtoKit.Paper, ProtoKit.Edge, 7, 1f);
            _kit.Label(box.transform, 18f, 5f, 70f, 22f, "정보  UI", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _toggleTrack = _kit.Box(box.transform, 82f, 6f, 52f, 20f, ProtoKit.Amber, 10, "InfoToggle");
            _toggleText = _kit.Label(_toggleTrack.transform, 0f, 0f, 52f, 20f, string.Empty, 9, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            _toggleKnob = _kit.Circle(_toggleTrack.transform, 34f, 2f, 16f, Color.white);
            ProtoKit.Clickable(_toggleTrack, () => _infoOn = !_infoOn);

            var help = SquareButton(area, 154f, 37f, "HelpButton", () => OnHelp?.Invoke());
            _kit.Circle(help.transform, 9f, 9f, 18f, ProtoKit.Dark, true);
            _kit.Label(help.transform, 0f, 0f, 36f, 36f, "?", 13, ProtoKit.Dark, TextAnchor.MiddleCenter, true);

            var pause = SquareButton(area, 198f, 37f, "PauseButton", () => OnPause?.Invoke());
            var bars = _kit.Node(pause.transform, "Bars", 0f, 0f, 36f, 36f);
            _kit.Box(bars, 12f, 11f, 4f, 14f, ProtoKit.Dark);
            _kit.Box(bars, 20f, 11f, 4f, 14f, ProtoKit.Dark);
            _pauseIcon = bars.gameObject;
            _playIcon = _kit.Label(pause.transform, 1f, 0f, 36f, 36f, "▶", 15, ProtoKit.Dark).gameObject;

            var speed = SquareButton(area, 241f, 43f, "SpeedButton", () => OnSpeed?.Invoke());
            _speedText = _kit.Label(speed.transform, 0f, 0f, 42f, 36f, string.Empty, 12, ProtoKit.Dark, TextAnchor.MiddleCenter, true);

            var settings = SquareButton(area, 292f, 37f, "SettingsButton", () => OnSettings?.Invoke());
            BuildGear(settings.transform, 18f, 18f);
        }

        private Image SquareButton(Transform parent, float x, float width, string name, System.Action onClick)
        {
            var outer = _kit.Box(parent, x, 1f, width, 38f, ProtoKit.Edge, 7, name);
            var fill = _kit.Box(outer.transform, 1f, 1f, width - 2f, 36f, ProtoKit.Paper, 6, "Fill");
            ProtoKit.Clickable(outer, onClick);
            return fill;
        }

        private void BuildGear(Transform parent, float centerX, float centerY)
        {
            for (int i = 0; i < 4; i++)
            {
                var tooth = _kit.Box(parent, 0f, 0f, 4f, 17f, ProtoKit.Dark).rectTransform;
                tooth.pivot = new Vector2(0.5f, 0.5f);
                tooth.anchoredPosition = new Vector2(centerX, -centerY);
                tooth.localRotation = Quaternion.Euler(0f, 0f, 45f * i);
            }

            _kit.Circle(parent, centerX - 6f, centerY - 6f, 12f, ProtoKit.Dark);
            _kit.Circle(parent, centerX - 2.5f, centerY - 2.5f, 5f, ProtoKit.Paper);
        }

        // 골드를 쓴 직후 잔액 옆에 빠진 금액을 잠깐 보여줌
        private void ShowGoldSpent(int amount)
        {
            SetText(_goldDelta, "-" + amount + "G");
            _goldDeltaLeft = 1.6f;
        }

        private void RefreshTop(bool paused, int speed)
        {
            float ratio = _game.WallMax > 0f ? Mathf.Clamp01(_game.Wall / _game.WallMax) : 0f;
            _hpFill.sizeDelta = new Vector2(156f * ratio, 11f);
            SetText(_hpText, $"{Mathf.CeilToInt(_game.Wall)}/{Mathf.RoundToInt(_game.WallMax)}");
            SetText(_goldText, Gold(Mathf.Max(0f, _game.Gold - _ui.Fly.Pending(FlyTarget.Gold))));
            _goldDeltaLeft -= Time.unscaledDeltaTime;
            if (_goldDeltaLeft <= 0f)
            {
                SetText(_goldDelta, string.Empty);
            }

            SetText(_periodText, Clock(_game.ElapsedTime));
            // 이 게임의 보급은 침공을 막아내면 도착하므로, 침공 전에는 침공까지 남은 시간을 보여줌
            if (_game.Phase == Phase.Countdown)
            {
                int seconds = Mathf.CeilToInt(_game.Countdown);
                SetText(_supplyText, $"{seconds / 60:00}:{seconds % 60:00}");
            }
            else
            {
                SetText(_supplyText, _game.Phase == Phase.Wave ? "침공 중" : "00:00");
            }

            _toggleTrack.color = _infoOn ? ProtoKit.Amber : ProtoKit.Soft;
            SetText(_toggleText, _infoOn ? "ON      " : "      OFF");
            _toggleKnob.rectTransform.anchoredPosition = new Vector2(_infoOn ? 34f : 2f, -2f);

            SetActive(_pauseIcon.transform, !paused);
            SetActive(_playIcon.transform, paused);
            SetText(_speedText, speed + " ×");
        }
    }
}
