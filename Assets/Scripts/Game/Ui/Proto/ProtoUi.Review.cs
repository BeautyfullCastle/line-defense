using System;
using System.Collections.Generic;
using System.Linq;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 레벨툴의 변경 검토와 저장 창: 남길 값 고르기, 안 저장, xlsx 내보내기, 시트 불러오기, 기본 시트 반영
    public sealed partial class ProtoUi
    {
        private const float ReviewWidth = 1000f, ReviewHeight = 810f, ReviewRowHeight = 34f, PresetRowHeight = 42f;

        public Action OnImportSheet;
        public Func<List<string>, string, FileResult> OnExportSheet;
        public Func<List<string>, FileResult> OnOverwriteDefaultSheet;

        private RectTransform _review, _diffList, _presetList;
        private Text _reviewSummary, _reviewStatus, _diffEmpty, _presetEmpty;
        private InputField _presetName, _presetMemo;
        private Button _openFolder;
        private string _exportFolder, _armed;
        private readonly HashSet<string> _excluded = new HashSet<string>();
        private int _reviewSignature;
        private int _presetRevision;

        public bool ReviewOpen => _review != null && _review.gameObject.activeSelf;

        public void OpenReview()
        {
            _review.gameObject.SetActive(true);
            _excluded.Clear();
            _reviewSignature = 0;
            _presetRevision++;
            _armed = null;
            _exportFolder = null;
            ShowStatus("남길 값에 표시한 뒤 저장하거나 내보내세요. 이 창이 열린 동안 게임은 멈춥니다.");
        }

        public void CloseReview() => _review.gameObject.SetActive(false);

        private void BuildReview()
        {
            var dim = _kit.Box(transform, 0f, 0f, 0f, 0f, new Color(0.1f, 0.1f, 0.09f, 0.6f), 0, "ReviewDim");
            dim.raycastTarget = true;
            _review = dim.rectTransform;
            _review.anchorMin = Vector2.zero;
            _review.anchorMax = Vector2.one;
            _review.offsetMin = _review.offsetMax = Vector2.zero;

            var card = _kit.Box(_review, 0f, 0f, ReviewWidth, ReviewHeight, ProtoKit.Paper, 14, "ReviewCard");
            card.raycastTarget = true;
            var panel = card.rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;

            _kit.Label(panel, 24f, 10f, 300f, 34f, "변경 검토와 저장", 19, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _kit.TextButton(panel, 856f, 13f, 120f, 30f, "닫기 (Esc)", 12, ProtoKit.Soft, ProtoKit.Dark, CloseReview, "ReviewClose");
            _reviewSummary = _kit.Label(panel, 24f, 50f, 950f, 20f, string.Empty, 12, ProtoKit.Muted, TextAnchor.MiddleLeft, true);

            BuildDiffHeader(panel);
            _diffList = BuildScroll(panel, 24f, 98f, 952f, 262f, "DiffList");
            _diffEmpty = _kit.Label(panel, 24f, 98f, 952f, 262f, "기준과 달라진 값이 없습니다.", 13, ProtoKit.Muted);

            _kit.Label(panel, 24f, 372f, 60f, 32f, "안 이름", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _presetName = BuildTextInput(panel, 84f, 372f, 260f, 32f, "예: 스킬 강화안", 30, "PresetName");
            _kit.Label(panel, 362f, 372f, 40f, 32f, "메모", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _presetMemo = BuildTextInput(panel, 402f, 372f, 574f, 32f, "왜 바꿨는지 적어 두세요", 80, "PresetMemo");

            _kit.Label(panel, 24f, 414f, 400f, 22f, "이 PC에 저장한 안", 13, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _presetList = BuildScroll(panel, 24f, 440f, 952f, 176f, "PresetList");
            _presetEmpty = _kit.Label(panel, 24f, 440f, 952f, 176f, "저장한 안이 없습니다.", 13, ProtoKit.Muted);

            BuildReviewActions(panel);

            var status = _kit.Box(panel, 24f, 712f, 952f, 76f, ProtoKit.Tray, 8);
            _reviewStatus = _kit.Label(status.transform, 12f, 6f, 800f, 64f, string.Empty, 12, ProtoKit.Dark, TextAnchor.MiddleLeft);
            _reviewStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            _reviewStatus.verticalOverflow = VerticalWrapMode.Truncate;
            _openFolder = _kit.TextButton(status.transform, 826f, 22f, 112f, 32f, "폴더 열기", 12, ProtoKit.Dark, ProtoKit.Paper,
                () => Application.OpenURL(new Uri(_exportFolder).AbsoluteUri), "OpenFolder");

            _review.gameObject.SetActive(false);
        }

        private void BuildDiffHeader(Transform panel)
        {
            var columns = new (float X, float Width, string Text)[]
            {
                (24f, 60f, "남기기"), (96f, 320f, "항목"), (430f, 100f, "기준"), (540f, 100f, "시험값"), (660f, 100f, "변화"), (780f, 120f, "적용 시점"),
            };
            foreach (var (x, width, text) in columns)
            {
                _kit.Label(panel, x, 74f, width, 20f, text, 11, ProtoKit.Muted, TextAnchor.MiddleLeft, true);
            }

            _kit.Box(panel, 24f, 95f, 952f, 2f, ProtoKit.Dark);
        }

        private void BuildReviewActions(Transform panel)
        {
            var actions = new List<(string Name, string Title, string Caption, Color Fill, Color Ink, Action Run)>
            {
                ("SavePreset", "안 저장", "이름을 붙여 이 PC에 남깁니다", ProtoKit.Soft, ProtoKit.Dark, SavePreset),
                ("ExportSheet", "xlsx 내보내기", "표시한 값만 바꾼 시트를 만듭니다", ProtoKit.Amber, ProtoKit.Dark, ExportSheet),
                ("ImportSheet", "시트 불러오기", "xlsx를 적용하고 새 게임을 시작합니다", ProtoKit.Soft, ProtoKit.Dark, ImportSheet),
            };
            if (BalanceFileSaver.CanOverwriteDefault)
            {
                actions.Add(("OverwriteDefault", "기본 시트에 반영", "편집기 전용. 프로젝트 파일을 고칩니다", ProtoKit.Dark, ProtoKit.Paper, OverwriteDefault));
            }

            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                float x = 24f + i * 240f;
                _kit.TextButton(panel, x, 632f, 232f, 40f, action.Title, 13, action.Fill, action.Ink, action.Run, action.Name, 8);
                _kit.Label(panel, x, 676f, 232f, 20f, action.Caption, 11, ProtoKit.Muted);
            }
        }

        private RectTransform BuildScroll(Transform parent, float x, float y, float width, float height, string name)
        {
            var viewport = _kit.Box(parent, x, y, width, height, Color.white, 0, name);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = _kit.Node(viewport.transform, "Content", 0f, 0f, width, 0f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = list;
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return list;
        }

        private InputField BuildTextInput(Transform parent, float x, float y, float width, float height, string placeholder, int limit, string name)
        {
            var back = _kit.Framed(parent, x, y, width, height, Color.white, ProtoKit.Muted, 6, 1f, name);
            back.raycastTarget = true;
            var hint = _kit.Label(back.transform, 8f, 0f, width - 18f, height - 2f, placeholder, 12, ProtoKit.Edge, TextAnchor.MiddleLeft);
            var text = _kit.Label(back.transform, 8f, 0f, width - 18f, height - 2f, string.Empty, 13, ProtoKit.Dark, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            var input = back.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.placeholder = hint;
            input.targetGraphic = back;
            input.characterLimit = limit;
            return input;
        }

        private void RefreshReview()
        {
            if (!ReviewOpen || _tuner == null)
            {
                return;
            }

            int signature = HashCode.Combine(_tuner.Revision, _excluded.Count, _presetRevision, BalanceStore.ImportedName);
            if (signature == _reviewSignature)
            {
                return;
            }

            _reviewSignature = signature;
            var fields = _tuner.ChangedFields();
            SetText(_reviewSummary, $"기준 시트: {BalanceStore.ImportedName ?? "기본 시트"} · 바꾼 값 {fields.Count}개 · 남길 값 {KeptKeys().Count}개");
            RebuildDiffList(fields);
            RebuildPresetList();
        }

        private List<string> KeptKeys() => _tuner.ChangedFields().Select(field => field.Key).Where(key => !_excluded.Contains(key)).ToList();

        private void RebuildDiffList(List<TuningField> fields)
        {
            ProtoKit.Clear(_diffList);
            SetActive(_diffEmpty, fields.Count == 0);
            _diffList.sizeDelta = new Vector2(952f, fields.Count * ReviewRowHeight);
            for (int i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                var row = _kit.Node(_diffList, "Diff_" + field.Key, 0f, i * ReviewRowHeight, 952f, ReviewRowHeight);
                bool kept = !_excluded.Contains(field.Key);
                _kit.TextButton(row, 10f, 5f, 44f, 24f, kept ? "✓" : string.Empty, 14, kept ? ProtoKit.AmberSoft : ProtoKit.Soft, ProtoKit.Dark, () =>
                {
                    if (!_excluded.Remove(field.Key))
                    {
                        _excluded.Add(field.Key);
                    }

                    _armed = null;
                }, "Keep_" + field.Key, 5);
                _kit.Label(row, 72f, 2f, 320f, 17f, $"{field.Section} · {field.Name}", 12, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                _kit.Label(row, 72f, 17f, 320f, 15f, field.Key, 11, ProtoKit.Muted, TextAnchor.MiddleLeft);

                float before = _tuner.Baseline(field.Key), after = _tuner.Value(field.Key);
                _kit.Label(row, 406f, 0f, 100f, ReviewRowHeight, ToolValue(field, before), 13, ProtoKit.Dark, TextAnchor.MiddleLeft);
                var value = _kit.Box(row, 510f, 4f, 100f, 26f, ProtoKit.AmberPale, 5);
                _kit.Label(value.transform, 6f, 0f, 90f, 26f, ToolValue(field, after), 13, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                // 기준이 0이거나 침투로 종류처럼 크기 비교가 아닌 값은 비율을 내지 않음
                string change = before == 0f || field.Group == PortalOrderGroup ? "—" :((after - before) / Mathf.Abs(before) * 100f).ToString("+0.#;-0.#;0") + "%";
                _kit.Label(row, 636f, 0f, 100f, ReviewRowHeight, change, 12, ProtoKit.Dark, TextAnchor.MiddleLeft);
                BuildTimingBadge(row, 756f, field.Timing);
                _kit.Box(row, 0f, ReviewRowHeight - 1f, 952f, 1f, ProtoKit.Soft);
            }
        }

        private void RebuildPresetList()
        {
            ProtoKit.Clear(_presetList);
            var presets = TuningPresetStore.All();
            SetActive(_presetEmpty, presets.Count == 0);
            _presetList.sizeDelta = new Vector2(952f, presets.Count * PresetRowHeight);
            for (int i = 0; i < presets.Count; i++)
            {
                var preset = presets[i];
                var row = _kit.Node(_presetList, "Preset_" + preset.Name, 0f, i * PresetRowHeight, 952f, PresetRowHeight);
                var title = _kit.Label(row, 12f, 3f, 740f, 19f, preset.Name, 13, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
                title.supportRichText = false;
                string memo = string.IsNullOrEmpty(preset.Memo) ? string.Empty : " · " + preset.Memo;
                var detail = _kit.Label(row, 12f, 22f, 740f, 16f, $"값 {preset.Values.Count}개 · {preset.SavedAt}{memo}", 11, ProtoKit.Muted, TextAnchor.MiddleLeft);
                detail.supportRichText = false;
                _kit.TextButton(row, 760f, 7f, 100f, 28f, "불러오기", 12, ProtoKit.Dark, ProtoKit.Paper, () => LoadPreset(preset), "Load_" + preset.Name, 6);
                _kit.TextButton(row, 868f, 7f, 72f, 28f, "삭제", 12, ProtoKit.Soft, ProtoKit.PriceRed, () => DeletePreset(preset.Name), "Delete_" + preset.Name, 6);
                _kit.Box(row, 0f, PresetRowHeight - 1f, 952f, 1f, ProtoKit.Soft);
            }
        }

        private void ShowStatus(string message, string folder = null)
        {
            SetText(_reviewStatus, message);
            _exportFolder = folder;
            _openFolder.gameObject.SetActive(folder != null);
        }

        // 되돌릴 수 없는 동작은 같은 버튼을 한 번 더 눌러야 실행함
        private bool Confirmed(string id, string warning)
        {
            if (_armed == id)
            {
                _armed = null;
                return true;
            }

            _armed = id;
            ShowStatus(warning + " 계속하려면 같은 버튼을 한 번 더 누르세요.");
            return false;
        }

        private bool HasKeptValues(out List<string> keys)
        {
            keys = KeptKeys();
            if (keys.Count > 0)
            {
                return true;
            }

            _armed = null;
            ShowStatus("남길 값이 없습니다. 값을 바꾸거나 남기기에 표시하세요.");
            return false;
        }

        private void SavePreset()
        {
            if (!HasKeptValues(out var keys))
            {
                return;
            }

            string name = _presetName.text.Trim();
            if (name.Length == 0)
            {
                _armed = null;
                ShowStatus("안 이름을 적어 주세요.");
                return;
            }

            if (TuningPresetStore.All().Any(preset => preset.Name == name) && !Confirmed("save:" + name, $"'{name}' 안이 이미 있어 덮어씁니다."))
            {
                return;
            }

            TuningPresetStore.Save(new TuningPreset
            {
                Name = name,
                Memo = _presetMemo.text.Trim(),
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Values = keys.Select(key => new TuningPresetValue { Key = key, Value = _tuner.Value(key) }).ToList(),
            });
            _armed = null;
            _presetRevision++;
            ShowStatus($"'{name}' 안에 값 {keys.Count}개를 저장했습니다.");
        }

        private void LoadPreset(TuningPreset preset)
        {
            if (_tuner.ChangedCount > 0 && !Confirmed("load:" + preset.Name, $"지금 바꾼 값 {_tuner.ChangedCount}개를 버리고 '{preset.Name}' 안을 불러옵니다."))
            {
                return;
            }

            int skipped = _tuner.ApplyPreset(preset.Values.Select(value => new KeyValuePair<string, float>(value.Key, value.Value)));
            _armed = null;
            _excluded.Clear();
            _presetName.text = preset.Name;
            _presetMemo.text = preset.Memo ?? string.Empty;
            string message = $"'{preset.Name}' 안을 불러왔습니다.";
            if (skipped > 0)
            {
                message += $" 지금 게임에 없는 값 {skipped}개는 건너뛰었습니다.";
            }

            if (_tuner.PendingCount > 0)
            {
                message += $" {_tuner.PendingCount}개는 새 게임부터 적용됩니다.";
            }

            ShowStatus(message);
        }

        private void DeletePreset(string name)
        {
            if (!Confirmed("delete:" + name, $"'{name}' 안을 지웁니다. 되돌릴 수 없습니다."))
            {
                return;
            }

            TuningPresetStore.Delete(name);
            _presetRevision++;
            ShowStatus($"'{name}' 안을 지웠습니다.");
        }

        private void ExportSheet()
        {
            if (!HasKeptValues(out var keys) || OnExportSheet == null)
            {
                return;
            }

            _armed = null;
            var result = OnExportSheet(keys, _presetName.text);
            ShowStatus(result.Message, result.Folder);
        }

        private void ImportSheet()
        {
            if (_tuner.ChangedCount > 0 && !Confirmed("import", $"불러오면 지금 바꾼 값 {_tuner.ChangedCount}개가 사라집니다."))
            {
                return;
            }

            _armed = null;
            CloseReview();
            OnImportSheet?.Invoke();
        }

        private void OverwriteDefault()
        {
            if (!HasKeptValues(out var keys) || OnOverwriteDefaultSheet == null)
            {
                return;
            }

            if (!Confirmed("overwrite", $"프로젝트의 기본 밸런스 시트에 값 {keys.Count}개를 덮어씁니다."))
            {
                return;
            }

            var result = OnOverwriteDefaultSheet(keys);
            ShowStatus(result.Message, result.Folder);
        }
    }
}
