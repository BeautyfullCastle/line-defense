using System;
using System.Collections.Generic;
using System.Globalization;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 레벨툴: 오른쪽 패널에서 플레이하며 밸런스를 고치고 시험 상황을 만듦
    public sealed partial class ProtoUi
    {
        private const float ToolWidth = 420f, ToolRowHeight = 46f, ToolSectionHeight = 26f;
        private const float DetailWidth = 1483f;
        private const int TestTab = 5;

        private static readonly string[] s_toolTabs = { "스킬", "요새", "운반", "몬스터", "경제", "테스트" };
        private const int PortalOrderGroup = TuningCatalog.PortalOrderGroup;

        /// <summary>레벨툴의 "새 게임"입니다.</summary>
        public Action OnNewGame;
        /// <summary>시험용 명령을 게임에 실행합니다.</summary>
        public Action<Action<Game>> OnTestCommand;
        public Action OnToggleAuto;
        public Func<bool> IsAuto;

        private BalanceTuner _tuner;
        private RectTransform _gameRoot, _tool, _toolList, _toolBody, _toolMetrics;
        private ScrollRect _toolScroll;
        private Text _toolStatus, _toolPending, _toolMetricTitle, _toolReviewText;
        private Image _toolPendingBox;
        private readonly Text[] _metricLabels = new Text[3], _metricValues = new Text[3], _metricBases = new Text[3];
        private readonly Image[] _toolTabImages = new Image[6];
        private readonly Text[] _toolTabTexts = new Text[6];
        private readonly List<Action> _toolBindings = new List<Action>();
        private readonly List<TuningMetric> _metrics = new List<TuningMetric>(3);
        private readonly List<(RectTransform Rect, Vector2 Position)> _fitted = new List<(RectTransform, Vector2)>();
        private RectTransform _detailRect;
        private Vector2 _detailPosition;
        private int _toolTab, _toolBuiltTab = -1, _testWave = 5;
        // 몬스터 탭에서 보는 묶음. 0 공통, 1부터는 종류, PortalOrderGroup은 침투로 순번
        private int _monsterGroup;

        public bool LevelToolOpen { get; private set; }

        /// <summary>게임 화면이 오른쪽에서 비켜야 하는 화면 픽셀 수입니다.</summary>
        public float RightPixels => LevelToolOpen ? ToolWidth * PixelScale : 0f;

        public void ToggleLevelTool()
        {
            LevelToolOpen = !LevelToolOpen;
            _tool.gameObject.SetActive(LevelToolOpen);
            // 좁아진 게임 화면을 건물 목록이 가리지 않게 접어 둠. 머리글을 누르거나 건물을 고르면 다시 펼쳐짐
            if (LevelToolOpen)
            {
                _openSide = -1;
            }

            ApplyToolLayout();
        }

        /// <summary>게임을 새로 만들면 편집 대상도 바꿉니다.</summary>
        public void SetTuner(BalanceTuner tuner)
        {
            _tuner = tuner;
            _toolBuiltTab = -1;
        }

        // 툴이 열리면 게임 화면 UI를 왼쪽 영역으로 밀고, 폭이 넓은 창은 남는 폭에 맞게 줄임
        private void ApplyToolLayout()
        {
            _gameRoot.offsetMax = new Vector2(LevelToolOpen ? -ToolWidth : 0f, 0f);
            float available = DesignWidth - ToolWidth;
            float popupScale = LevelToolOpen ? available / DesignWidth : 1f;
            foreach (var (rect, position) in _fitted)
            {
                rect.localScale = new Vector3(popupScale, popupScale, 1f);
                rect.anchoredPosition = position * popupScale;
            }

            float detailScale = DetailScale;
            _detailRect.localScale = new Vector3(detailScale, detailScale, 1f);
            _detailRect.anchoredPosition = _detailPosition * detailScale;
        }

        private float DetailScale => LevelToolOpen ? (DesignWidth - ToolWidth - 12f) / DetailWidth : 1f;

        // 툴보다 먼저 만든 구역 가운데 줄여야 하는 것을 기억함
        private void RememberFittedAreas()
        {
            foreach (var rect in new[] { _dialogue, _reward, _over })
            {
                _fitted.Add((rect, rect.anchoredPosition));
            }

            _detailRect = _bottom;
            _detailPosition = _bottom.anchoredPosition;
        }

        private void BuildLevelTool()
        {
            var openArea = Area("LevelToolSlot", new Vector2(0f, 1f), 6f, 184f, 84f, 30f);
            _kit.TextButton(openArea, 0f, 0f, 84f, 30f, "레벨툴 F2", 11, ProtoKit.Paper, ProtoKit.Dark, ToggleLevelTool, "LevelToolButton", 8);

            var panel = _kit.Box(transform, 0f, 0f, ToolWidth, 0f, ProtoKit.Paper, 0, "LevelTool");
            panel.raycastTarget = true;
            _tool = panel.rectTransform;
            _tool.anchorMin = new Vector2(1f, 0f);
            _tool.anchorMax = new Vector2(1f, 1f);
            _tool.pivot = new Vector2(1f, 1f);
            _tool.anchoredPosition = Vector2.zero;
            _tool.sizeDelta = new Vector2(ToolWidth, 0f);
            _kit.Box(_tool, 0f, 0f, ToolWidth, 42f, ProtoKit.Dark);
            _kit.Label(_tool, 12f, 0f, 80f, 42f, "레벨툴", 16, ProtoKit.Paper, TextAnchor.MiddleLeft, true);
            _toolStatus = _kit.Label(_tool, 92f, 0f, 220f, 42f, string.Empty, 11, ProtoKit.AmberSoft, TextAnchor.MiddleLeft, true);
            _kit.TextButton(_tool, ToolWidth - 78f, 7f, 68f, 28f, "닫기 F2", 11, ProtoKit.Locked, ProtoKit.Paper, ToggleLevelTool, "LevelToolClose", 6);

            for (int i = 0; i < s_toolTabs.Length; i++)
            {
                int tab = i;
                var button = _kit.TextButton(_tool, 10f + i * 67f, 49f, 64f, 30f, s_toolTabs[i], 11, Color.white, ProtoKit.Dark, () => _toolTab = tab, "ToolTab" + i, 6);
                _toolTabImages[i] = (Image)button.targetGraphic;
                _toolTabTexts[i] = button.GetComponentInChildren<Text>();
            }

            BuildToolScroll();
            BuildToolBottom();
            _tool.gameObject.SetActive(false);
        }

        private void BuildToolScroll()
        {
            var viewport = _kit.Box(_tool, 0f, 0f, ToolWidth, 0f, ProtoKit.Tray, 0, "Viewport");
            viewport.raycastTarget = true;
            _toolBody = viewport.rectTransform;
            _toolBody.anchorMin = Vector2.zero;
            _toolBody.anchorMax = Vector2.one;
            _toolBody.offsetMin = new Vector2(0f, 178f);
            _toolBody.offsetMax = new Vector2(0f, -86f);
            viewport.gameObject.AddComponent<RectMask2D>();
            _toolList = _kit.Node(_toolBody, "List", 0f, 0f, ToolWidth, 0f);
            _toolScroll = viewport.gameObject.AddComponent<ScrollRect>();
            _toolScroll.content = _toolList;
            _toolScroll.viewport = _toolBody;
            _toolScroll.horizontal = false;
            _toolScroll.movementType = ScrollRect.MovementType.Clamped;
            _toolScroll.scrollSensitivity = 30f;
        }

        // 패널 아래에 붙는 계산값, 대기 안내, 버튼
        private void BuildToolBottom()
        {
            var bottom = _kit.Node(_tool, "Bottom", 0f, 0f, ToolWidth, 174f);
            bottom.anchorMin = bottom.anchorMax = new Vector2(0f, 0f);
            bottom.pivot = new Vector2(0f, 0f);
            bottom.anchoredPosition = Vector2.zero;

            _toolMetrics = _kit.Node(bottom, "Metrics", 10f, 0f, ToolWidth - 20f, 76f);
            _toolMetricTitle = _kit.Label(_toolMetrics, 0f, 0f, 400f, 18f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++)
            {
                float x = i * 134f;
                _metricLabels[i] = _kit.Label(_toolMetrics, x, 21f, 132f, 16f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);
                _metricValues[i] = _kit.Label(_toolMetrics, x, 38f, 132f, 20f, string.Empty, 15, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                _metricBases[i] = _kit.Label(_toolMetrics, x, 58f, 132f, 16f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);
            }

            _toolPendingBox = _kit.Box(bottom, 10f, 80f, ToolWidth - 20f, 26f, ProtoKit.AmberPale, 6);
            _toolPending = _kit.Label(_toolPendingBox.transform, 10f, 0f, 380f, 26f, string.Empty, 11, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _kit.TextButton(bottom, 10f, 112f, 112f, 34f, "전부 되돌리기", 12, ProtoKit.Soft, ProtoKit.Dark, () => _tuner?.ResetAll(), "ToolRevert");
            _kit.TextButton(bottom, 128f, 112f, 96f, 34f, "새 게임", 12, ProtoKit.Soft, ProtoKit.Dark, () => OnNewGame?.Invoke(), "ToolNewGame");
            var review = _kit.TextButton(bottom, 230f, 112f, 180f, 34f, "검토·저장", 13, ProtoKit.Dark, ProtoKit.Paper, OpenReview, "ToolReview");
            _toolReviewText = review.GetComponentInChildren<Text>();
            _kit.Label(bottom, 10f, 149f, ToolWidth - 20f, 20f, "저장하거나 내보내지 않은 값은 게임을 끄면 사라집니다.", 11, ProtoKit.Muted, TextAnchor.MiddleCenter);
        }

        private void RefreshLevelTool()
        {
            if (!LevelToolOpen || _tuner == null)
            {
                return;
            }

            if (_toolBuiltTab != _toolTab)
            {
                RebuildToolList();
            }

            int changed = _tuner.ChangedCount;
            SetText(_toolStatus, changed > 0 ? $"시험값 {changed}개" : "기준값 그대로");
            SetText(_toolReviewText, changed > 0 ? $"변경 {changed}개 검토·저장" : "검토·저장");
            int pending = _tuner.PendingCount;
            SetActive(_toolPendingBox, pending > 0);
            SetText(_toolPending, $"새 게임부터 적용되는 값 {pending}개가 대기 중입니다.");
            RefreshToolMetrics();
            Run(_toolBindings);
        }

        private void RefreshToolMetrics()
        {
            SetActive(_toolMetrics, _toolTab != TestTab);
            if (_toolTab == TestTab)
            {
                return;
            }

            // 진행 중인 웨이브, 아니면 다음 웨이브를 미리 봄
            int wave = _game.Phase == Phase.Wave ? _game.Wave : _game.Wave + 1;
            int mobType = _toolTab == (int)TuningTab.Monster && _monsterGroup >= 1 && _monsterGroup <= PortalTypes.Count ? _monsterGroup - 1 : 0;
            SetText(_toolMetricTitle, TuningMetrics.Build((TuningTab)_toolTab, _tuner, wave, _metrics, mobType));
            for (int i = 0; i < 3; i++)
            {
                var metric = _metrics[i];
                bool same = Mathf.Approximately(metric.Current, metric.Baseline);
                SetText(_metricLabels[i], metric.Label);
                SetText(_metricValues[i], Short(metric.Current));
                SetText(_metricBases[i], same ? "기준과 같음" : "기준 " + Short(metric.Baseline));
            }
        }

        private static string Short(float value) => value.ToString("#,0.#", CultureInfo.InvariantCulture);
        private static string Exact(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

        // 침투로 순번의 값은 숫자 대신 종류 글자로 보여줌
        private static string ToolValue(TuningField field, float value) =>
            field.Group == PortalOrderGroup && field.Tab == TuningTab.Monster
                ? PortalTypes.Letter(Mathf.Clamp(Mathf.RoundToInt(value) - 1, 0, PortalTypes.Count - 1))
                : Exact(value);

        private void RebuildToolList()
        {
            _toolBuiltTab = _toolTab;
            _toolBindings.Clear();
            ProtoKit.Clear(_toolList);
            float height = _toolTab == TestTab ? BuildTestTab() : BuildValueRows((TuningTab)_toolTab);
            _toolList.sizeDelta = new Vector2(ToolWidth, height);
            _toolList.anchoredPosition = Vector2.zero;
            _toolScroll.velocity = Vector2.zero;

            for (int i = 0; i < _toolTabImages.Length; i++)
            {
                bool on = i == _toolTab;
                _toolTabImages[i].color = on ? ProtoKit.Dark : Color.white;
                _toolTabTexts[i].color = on ? ProtoKit.Paper : ProtoKit.Dark;
            }
        }

        private float BuildValueRows(TuningTab tab)
        {
            float y = 4f;
            int group = 0;
            if (tab == TuningTab.Monster)
            {
                group = _monsterGroup;
                y = BuildMonsterGroups(y);
            }

            string section = null;
            foreach (var field in TuningCatalog.All)
            {
                if (field.Tab != tab || field.Group != group)
                {
                    continue;
                }

                if (field.Section != section)
                {
                    section = field.Section;
                    _kit.Label(_toolList, 14f, y, 390f, ToolSectionHeight, section, 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                    y += ToolSectionHeight;
                }

                if (group == PortalOrderGroup)
                {
                    BuildPortalRow(field, y);
                }
                else
                {
                    BuildValueRow(field, y);
                }

                y += ToolRowHeight;
            }

            return y + 6f;
        }

        // 몬스터 탭 위쪽의 묶음 선택. 공통, 종류별, 침투로 순번
        private float BuildMonsterGroups(float y)
        {
            int count = PortalOrderGroup + 1;
            float width = (ToolWidth - 20f - (count - 1) * 4f) / count;
            for (int i = 0; i < count; i++)
            {
                int group = i;
                string text = i == 0 ? "공통" : i == PortalOrderGroup ? "순번" : _game.Balance.PortalTypeName(i - 1);
                bool on = i == _monsterGroup;
                _kit.TextButton(_toolList, 10f + i * (width + 4f), y, width, 28f, text, 11, on ? ProtoKit.Dark : Color.white, on ? ProtoKit.Paper : ProtoKit.Dark, () =>
                {
                    _monsterGroup = group;
                    _toolBuiltTab = -1;
                }, "MonsterGroup" + i, 6);
            }

            return y + 34f;
        }

        // 침투로 순번 한 줄. 숫자 대신 종류 이름을 눌러 고름
        private void BuildPortalRow(TuningField field, float y)
        {
            int slot = 0;
            while (slot < PortalTypes.SlotCount - 1 && PortalTypes.SlotKey(slot) != field.Key)
            {
                slot++;
            }

            var fill = _kit.Framed(_toolList, 10f, y, ToolWidth - 20f, ToolRowHeight - 4f, Color.white, ProtoKit.Edge, 7, 1f, "Row_" + field.Key);
            var border = fill.transform.parent.GetComponent<Image>();
            var row = fill.transform;
            _kit.Label(row, 8f, 3f, 90f, 18f, (slot + 1) + "번 침투로", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            var detail = _kit.Label(row, 8f, 21f, 92f, 16f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);

            var buttons = new Image[PortalTypes.Count];
            var texts = new Text[PortalTypes.Count];
            for (int type = 0; type < PortalTypes.Count; type++)
            {
                int value = type + 1;
                var button = _kit.TextButton(row, 102f + type * 85f, 6f, 82f, 28f, _game.Balance.PortalTypeName(type), 11, ProtoKit.Soft, ProtoKit.Dark, () => _tuner.Set(field.Key, value), field.Key + "_" + value, 5);
                buttons[type] = (Image)button.targetGraphic;
                texts[type] = button.GetComponentInChildren<Text>();
            }

            var reset = _kit.TextButton(row, 359f, 6f, 32f, 28f, "복원", 11, ProtoKit.AmberSoft, ProtoKit.Dark, () => _tuner.Reset(field.Key), "Reset_" + field.Key, 5);

            Bind(_toolBindings, () =>
            {
                bool changed = _tuner.IsChanged(field.Key);
                fill.color = changed ? ProtoKit.AmberPale : Color.white;
                border.color = changed ? ProtoKit.Amber : ProtoKit.Edge;
                SetActive(reset, changed);
                int selected = Mathf.RoundToInt(_tuner.Value(field.Key)) - 1;
                for (int type = 0; type < buttons.Length; type++)
                {
                    buttons[type].color = type == selected ? Palette.PortalColor(type) : ProtoKit.Soft;
                    texts[type].color = type == selected ? Color.white : ProtoKit.Dark;
                }

                // 최대 침투로 수를 넘는 순번은 게임에 나오지 않음
                bool unused = slot >= Mathf.RoundToInt(_tuner.Value("ROUTE_MAX"));
                SetText(detail, unused ? "최대 수 밖" : "기준 " + ToolValue(field, _tuner.Baseline(field.Key)));
            });
        }

        private void BuildValueRow(TuningField field, float y)
        {
            var fill = _kit.Framed(_toolList, 10f, y, ToolWidth - 20f, ToolRowHeight - 4f, Color.white, ProtoKit.Edge, 7, 1f, "Row_" + field.Key);
            var border = fill.transform.parent.GetComponent<Image>();
            var row = fill.transform;
            var name = _kit.Label(row, 8f, 3f, 200f, 18f, field.Name, 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            // 이름 바로 뒤에 적용 시점을 표시함
            BuildTimingBadge(row, 8f + Mathf.Min(168f, name.preferredWidth) + 5f, field.Timing);
            var detail = _kit.Label(row, 8f, 21f, 224f, 16f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);

            var reset = _kit.TextButton(row, 224f, 6f, 32f, 28f, "복원", 11, ProtoKit.AmberSoft, ProtoKit.Dark, () => _tuner.Reset(field.Key), "Reset_" + field.Key, 5);
            _kit.TextButton(row, 260f, 6f, 30f, 28f, "−", 15, ProtoKit.Soft, ProtoKit.Dark, () => _tuner.Set(field.Key, _tuner.Value(field.Key) - field.Step), "Down_" + field.Key, 5);
            var input = BuildNumberInput(row, 292f, 6f, 66f, 28f, field);
            _kit.TextButton(row, 360f, 6f, 30f, 28f, "+", 15, ProtoKit.Soft, ProtoKit.Dark, () => _tuner.Set(field.Key, _tuner.Value(field.Key) + field.Step), "Up_" + field.Key, 5);

            Bind(_toolBindings, () =>
            {
                bool changed = _tuner.IsChanged(field.Key);
                fill.color = changed ? ProtoKit.AmberPale : Color.white;
                border.color = changed ? ProtoKit.Amber : ProtoKit.Edge;
                SetActive(reset, changed);
                string unit = field.Unit.Length > 0 ? field.Unit + " · " : string.Empty;
                SetText(detail, $"{unit}기준 {Exact(_tuner.Baseline(field.Key))} · {field.Key}");
                if (!input.isFocused)
                {
                    string value = Exact(_tuner.Value(field.Key));
                    if (input.text != value)
                    {
                        input.SetTextWithoutNotify(value);
                    }
                }
            });
        }

        private void BuildTimingBadge(Transform parent, float x, ApplyTiming timing)
        {
            string text = timing == ApplyTiming.Now ? "즉시" : timing == ApplyTiming.Next ? "다음부터" : "새 게임";
            var back = Palette.FromHex(timing == ApplyTiming.Now ? 0xDCEBDD : timing == ApplyTiming.Next ? 0xDEE6F4 : 0xF6DEDB);
            var ink = Palette.FromHex(timing == ApplyTiming.Now ? 0x1F5230 : timing == ApplyTiming.Next ? 0x223D6B : 0x8C241B);
            float width = timing == ApplyTiming.Now ? 34f : 52f;
            var badge = _kit.Box(parent, x, 4f, width, 16f, back, 4);
            _kit.Label(badge.transform, 0f, 0f, width, 16f, text, 11, ink, TextAnchor.MiddleCenter, true);
        }

        private InputField BuildNumberInput(Transform parent, float x, float y, float width, float height, TuningField field)
        {
            var back = _kit.Framed(parent, x, y, width, height, Color.white, ProtoKit.Dark, 5, 1f, "Input_" + field.Key);
            back.raycastTarget = true;
            var text = _kit.Label(back.transform, 3f, 0f, width - 8f, height - 2f, string.Empty, 12, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            text.supportRichText = false;
            var input = back.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.targetGraphic = back;
            input.contentType = InputField.ContentType.DecimalNumber;
            input.characterLimit = 9;
            input.onEndEdit.AddListener(raw =>
            {
                // 숫자가 아니면 바꾸지 않고, 다음 프레임에 지금 값으로 되돌아감
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                {
                    _tuner.Set(field.Key, value);
                }
            });
            return input;
        }

        private float BuildTestTab()
        {
            const float Width = ToolWidth - 20f, Half = (Width - 6f) * 0.5f;
            float y = 4f;
            _kit.Label(_toolList, 14f, y, 390f, ToolSectionHeight, "원하는 웨이브에서 시작", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            y += ToolSectionHeight;
            _kit.TextButton(_toolList, 10f, y, 44f, 32f, "−5", 12, ProtoKit.Soft, ProtoKit.Dark, () => _testWave = Mathf.Max(1, _testWave - 5), "WaveDown5");
            _kit.TextButton(_toolList, 58f, y, 36f, 32f, "−", 15, ProtoKit.Soft, ProtoKit.Dark, () => _testWave = Mathf.Max(1, _testWave - 1), "WaveDown");
            var waveText = _kit.Label(_toolList, 98f, y, 64f, 32f, string.Empty, 15, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            _kit.TextButton(_toolList, 166f, y, 36f, 32f, "+", 15, ProtoKit.Soft, ProtoKit.Dark, () => _testWave = Mathf.Min(999, _testWave + 1), "WaveUp");
            _kit.TextButton(_toolList, 206f, y, 44f, 32f, "+5", 12, ProtoKit.Soft, ProtoKit.Dark, () => _testWave = Mathf.Min(999, _testWave + 5), "WaveUp5");
            _kit.TextButton(_toolList, 258f, y, 152f, 32f, "이 웨이브 시작", 12, ProtoKit.Dark, ProtoKit.Paper, () => Command(game =>
            {
                if (!game.CheatJumpToWave(_testWave))
                {
                    ShowNotice("보급을 고르거나 게임이 끝난 동안에는 이동할 수 없습니다");
                }
            }), "WaveJump");
            Bind(_toolBindings, () => SetText(waveText, _testWave + " 웨이브"));
            y += 38f;
            var current = _kit.Label(_toolList, 14f, y, 390f, 20f, string.Empty, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);
            Bind(_toolBindings, () => SetText(current, $"지금 {_game.Wave}웨이브 · 나온 적 {_game.Monsters.Count} · 대기 {_game.QueueCount}. 앞으로 건너뛰면 개척과 침투로도 늘어납니다."));
            y += 30f;

            _kit.Label(_toolList, 14f, y, 390f, ToolSectionHeight, "상황 만들기", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            y += ToolSectionHeight;
            var commands = new (string Text, string Name, Action<Game> Run)[]
            {
                ("적 10마리 소환", "SpawnMonsters", game => game.CheatSpawnMonsters(10)),
                ("나온 적 제거", "ClearMonsters", game => game.CheatClearMonsters()),
                ("스킬 대기 초기화", "ResetSkill", game => game.Skill.ResetCooldown()),
                ("보급 지금 받기", "SupplyNow", game => game.CheatSupplyNow()),
                ("골드 +100", "AddGold", game => game.CheatAddGold(100f)),
                ("건설 권한 +1", "AddTokens", game => game.CheatAddTokens()),
                ("성벽 회복", "HealWall", game => game.CheatHealWall()),
            };
            for (int i = 0; i < commands.Length; i++)
            {
                var command = commands[i];
                _kit.TextButton(_toolList, 10f + (i % 2) * (Half + 6f), y + (i / 2) * 38f, Half, 32f, command.Text, 12, Color.white, ProtoKit.Dark, () => Command(command.Run), command.Name);
            }

            y += ((commands.Length + 1) / 2) * 38f + 8f;
            _kit.Label(_toolList, 14f, y, 390f, ToolSectionHeight, "켜고 끄기", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            y += ToolSectionHeight;
            y = BuildSwitch(y, "성벽 무적", "SwitchInvincible", () => _game.CheatInvincible, () => Command(game => game.CheatInvincible = !game.CheatInvincible));
            y = BuildSwitch(y, "보급 시간 정지", "SwitchNoSupply", () => _game.CheatNoSupply, () => Command(game => game.CheatNoSupply = !game.CheatNoSupply));
            y = BuildSwitch(y, "자동 플레이(봇)", "SwitchAuto", () => IsAuto != null && IsAuto(), () => OnToggleAuto?.Invoke());
            return y + 6f;
        }

        private float BuildSwitch(float y, string text, string name, Func<bool> isOn, Action toggle)
        {
            var button = _kit.TextButton(_toolList, 10f, y, ToolWidth - 20f, 32f, text, 12, Color.white, ProtoKit.Dark, toggle, name);
            var back = (Image)button.targetGraphic;
            var label = button.GetComponentInChildren<Text>();
            Bind(_toolBindings, () =>
            {
                bool on = isOn();
                back.color = on ? ProtoKit.AmberSoft : Color.white;
                SetText(label, text + (on ? " · 켜짐" : " · 꺼짐"));
            });
            return y + 38f;
        }

        private void Command(Action<Game> command) => OnTestCommand?.Invoke(command);
    }
}
