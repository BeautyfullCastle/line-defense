using System;
using System.Collections.Generic;
using System.Globalization;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui
{
    /// <summary>마굿간, 창고, 요새를 눌렀을 때 왼쪽 위에 뜨는 설정창입니다. 프리팹 Prefabs/UI/Config에 붙고 열고 닫을 때 켜고 끕니다.</summary>
    public sealed class ConfigPanel : MonoBehaviour
    {
        private const string InkHex = "#23261F";
        private const string DangerHex = "#D23E2C";
        private const string MutedHex = "#6F7568";
        private const float Padding = 14f;
        private const float Cell = 18f;

        [SerializeField] private IconSet _icons;
        [SerializeField] private RectTransform _fort, _store;
        [SerializeField] private Text _fortTitle, _fortInfo, _fortGold;
        [SerializeField] private ConfigUpgradeRow _attackRow, _speedRow;
        [SerializeField] private RectTransform _head, _stepRow, _cellBox;
        [SerializeField] private Image _headColor;
        [SerializeField] private Text _headTitle, _stepLabel, _stepValue;
        [SerializeField] private UiButton _minus, _plus;
        [SerializeField] private ConfigCell _cellPrefab;
        [SerializeField] private Text _info0, _info1, _info2;
        [SerializeField] private Button _close;

        private readonly List<ConfigCell> _cells = new List<ConfigCell>();
        private Game _game;
        private ViewState _view;
        private bool _open;
        private float _canvasWidth = 1280f;
        private float _topInset = 60f;
        private float _timer;

        private RectTransform RectTransform => (RectTransform)transform;

        /// <summary>설정창이 열려 있는지 여부입니다.</summary>
        public bool IsOpen => _open;

        private void Awake()
        {
            _close.onClick.AddListener(Close);
            _attackRow.Button.Button.onClick.AddListener(() => Upgrade(true));
            _speedRow.Button.Button.onClick.AddListener(() => Upgrade(false));
        }

        /// <summary>노드의 설정창을 엽니다.</summary>
        public void Open(Game game, ViewState view, Node node, float canvasWidth, float topInset)
        {
            _game = game;
            _view = view;
            _canvasWidth = canvasWidth;
            _topInset = topInset;
            view.ConfigNode = node;
            Refresh();
        }

        /// <summary>설정창을 닫습니다.</summary>
        public void Close()
        {
            if (_view != null)
            {
                _view.ConfigNode = null;
            }

            Hide();
        }

        /// <summary>창 크기와 머리말 높이가 바뀌었을 때 위치를 다시 잡습니다.</summary>
        public void Relayout(float canvasWidth, float topInset)
        {
            bool changed = !Mathf.Approximately(canvasWidth, _canvasWidth);
            _canvasWidth = canvasWidth;
            _topInset = topInset;
            if (!_open)
            {
                return;
            }

            if (changed)
            {
                Refresh();
            }
            else
            {
                PlaceCard();
            }
        }

        /// <summary>0.5초마다 내용을 갱신하고, 노드가 사라지면 닫습니다.</summary>
        public void Tick(float dt)
        {
            if (!_open || _view == null)
            {
                return;
            }

            _timer += dt;
            if (_timer < 0.5f)
            {
                return;
            }

            _timer = 0f;
            if (_view.ConfigNode == null || !_game.Nodes.Contains(_view.ConfigNode))
            {
                Close();
            }
            else
            {
                Refresh();
            }
        }

        private void Hide()
        {
            _open = false;
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void PlaceCard()
        {
            var position = new Vector2(Padding, -(_topInset + Padding));
            if (RectTransform.anchoredPosition != position)
            {
                RectTransform.anchoredPosition = position;
            }
        }

        private void Refresh()
        {
            var node = _view.ConfigNode;
            if (node == null)
            {
                Hide();
                return;
            }
            _timer = 0f;
            float cardWidth = Mathf.Min(300f, _canvasWidth - 28f);
            float inner = cardWidth - Padding * 2f;
            // 숨겨진 상태에서는 글자 크기를 잴 수 없으므로 먼저 켬
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            _open = true;

            bool fort = node.Type == NodeType.Fort;
            bool stable = node.Type == NodeType.Stable;
            Line line = stable ? _game.LineById(node.LineId) : null;
            Show(_fort.gameObject, fort);
            Show(_store.gameObject, false);

            // 마굿간과 창고는 설정할 것이 없어 빈 카드만 남음
            float cardHeight = Padding * 2f - 2f;
            if (fort)
            {
                cardHeight = LayoutFort(node, inner);
            }

            var size = new Vector2(cardWidth, cardHeight);
            if (RectTransform.sizeDelta != size)
            {
                RectTransform.sizeDelta = size;
            }

            PlaceCard();
        }

        private static string RoundTo2(float value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

        private float LayoutFort(Node node, float inner)
        {
            float y = Padding - 2f;
            y = PlaceText(_fortTitle, "요새 강화", y, inner - 24f, 8f);
            y = PlaceText(_fortInfo, $"보유 골드 <color={InkHex}><b>{HudView.FormatNumber(_game.Gold)}</b></color> · 사기 {Mathf.RoundToInt(node.Morale * 100f)}% · 지금 한 발 피해 {_game.FortDamage(node)}", y, inner, 8f);
            var balance = _game.Balance;
            for (int upgradeIndex = 0; upgradeIndex < 2; upgradeIndex++)
            {
                bool attack = upgradeIndex == 0;
                int level = attack ? node.AttackLevel : node.SpeedLevel;
                int max = _game.MaxUpgradeLevel(attack ? UpgradeType.FortAttack : UpgradeType.FortSpeed);
                bool atMax = level >= max;
                int price = _game.UpgradeCost(attack ? UpgradeType.FortAttack : UpgradeType.FortSpeed, level);
                string description;
                if (atMax)
                {
                    description = attack ? $"공격력 {RoundTo2(balance.FORT_ATK * (1f + balance.FORT_ATK_UP_STEP * level))} (최대)" : $"공격 간격 {RoundTo2(balance.FORT_CD / (1f + balance.FORT_SPD_UP_STEP * level))}초 (최대)";
                }
                else if (attack)
                {
                    description = $"<color={InkHex}>▲ 공격력 {RoundTo2(AttackAt(balance, level))} → {RoundTo2(AttackAt(balance, level + 1))}</color>\n<color={DangerHex}>▼ 식량 1개 소모 {RoundTo2(FoodIntervalAt(balance, level))}초 → {RoundTo2(FoodIntervalAt(balance, level + 1))}초마다</color>";
                }
                else
                {
                    description = $"<color={InkHex}>▲ 공격 간격 {RoundTo2(IntervalAt(balance, level))}초 → {RoundTo2(IntervalAt(balance, level + 1))}초</color>\n<color={DangerHex}>▼ 계속 쏠 때 무기 소모 분당 {RoundTo2(60f / IntervalAt(balance, level) / ShotsPerWeaponAt(balance, level))} → {RoundTo2(60f / IntervalAt(balance, level + 1) / ShotsPerWeaponAt(balance, level + 1))}개</color>";
                }
                var row = attack ? _attackRow : _speedRow;
                float rowHeight = row.Show(attack ? "공격력" : "공격 속도", $"Lv {level} / {max}", atMax ? "최대" : $"강화 · {price}골드", !atMax && _game.Gold >= price, description, inner);
                SetPosition(row.RectTransform, Padding, y);
                y += rowHeight;
            }
            bool hint = _game.Gold < _game.UpgradeCost(UpgradeType.FortAttack, 0);
            Show(_fortGold.gameObject, hint);
            if (hint)
            {
                y = PlaceText(_fortGold, $"몬스터 1마리 처치 = {HudView.FormatNumber(balance.GOLD_PER_KILL)}골드", y, inner, 8f);
            }

            return y + Padding;
        }

        private static float AttackAt(Balance balance, int level) => balance.FORT_ATK * (1f + balance.FORT_ATK_UP_STEP * level);
        private static float FoodIntervalAt(Balance balance, int level) => balance.FORT_FOOD_EVERY / (1f + balance.FORT_ATK_UP_SIDE * level);
        private static float IntervalAt(Balance balance, int level) => balance.FORT_CD / (1f + balance.FORT_SPD_UP_STEP * level);
        private static float ShotsPerWeaponAt(Balance balance, int level) => balance.SHOTS_PER_WEAPON / (1f + balance.FORT_SPD_UP_SIDE * level);

        private void Upgrade(bool attack)
        {
            var node = _view?.ConfigNode;
            if (node == null || _game == null)
            {
                return;
            }

            _game.UpgradeFort(node, attack);
            Refresh();
        }

        // 글자를 넣고 폭에 맞는 높이로 놓은 뒤 다음 y를 돌려줌. 높이를 재려면 폭을 먼저 맞춰야 함
        private float PlaceText(Text label, string text, float y, float width, float gap)
        {
            var rectTransform = label.rectTransform;
            SetText(label, text);
            if (!Mathf.Approximately(rectTransform.sizeDelta.x, width))
            {
                rectTransform.sizeDelta = new Vector2(width, rectTransform.sizeDelta.y);
            }

            float height = Mathf.Ceil(label.preferredHeight);
            SetBox(rectTransform, Padding, y, width, height);
            return y + height + gap;
        }

        private static void SetPosition(RectTransform rectTransform, float x, float y)
        {
            var position = new Vector2(x, -y);
            if (rectTransform.anchoredPosition != position)
            {
                rectTransform.anchoredPosition = position;
            }
        }

        private static void SetBox(RectTransform rectTransform, float x, float y, float width, float height)
        {
            SetPosition(rectTransform, x, y);
            var size = new Vector2(width, height);
            if (rectTransform.sizeDelta != size)
            {
                rectTransform.sizeDelta = size;
            }
        }

        // 세로 가운데 기준 요소의 가로 위치와 폭만 바꿈
        private static void SetX(RectTransform rectTransform, float x, float width)
        {
            var position = new Vector2(x, 0f);
            if (rectTransform.anchoredPosition != position)
            {
                rectTransform.anchoredPosition = position;
            }

            var size = new Vector2(width, rectTransform.sizeDelta.y);
            if (rectTransform.sizeDelta != size)
            {
                rectTransform.sizeDelta = size;
            }
        }

        private static void SetText(Text label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }
        }

        private static void Show(GameObject targetObject, bool on)
        {
            if (targetObject.activeSelf != on)
            {
                targetObject.SetActive(on);
            }
        }
    }
}
