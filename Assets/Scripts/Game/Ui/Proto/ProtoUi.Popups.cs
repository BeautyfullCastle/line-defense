using System;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 대사창, 보급품 선택, 게임 오버. 진행 상태는 기존 DialogueView·RewardView·OverView가 갖고 여기서는 그리기만 함
    public sealed partial class ProtoUi
    {
        private static readonly Color s_dim = new Color(0.84f, 0.85f, 0.79f, 0.62f);

        private Image _rewardDim, _overDim;
        private RectTransform _reward, _rewardContent, _dialogue, _over, _overContent;
        private Text _speaker, _line;
        private RectTransform _speakerTag, _portraitLeft, _portraitRight, _more, _skip;
        private int _rewardSignature;
        private bool _overBuilt;

        private void BuildPopups()
        {
            _rewardDim = Dim("RewardDim");
            _reward = Area("Reward", new Vector2(0.5f, 0.5f), 0f, 0f, 1600f, 900f);
            _rewardContent = _kit.Node(_reward, "Content", 0f, 0f, 1600f, 900f);
            BuildDialogue();
            _overDim = Dim("OverDim");
            _over = Area("Over", new Vector2(0.5f, 0.5f), 0f, 0f, 1600f, 900f);
            _overContent = _kit.Node(_over, "Content", 0f, 0f, 1600f, 900f);
        }

        // 화면 전체를 옅게 덮고 아래 입력을 막음
        private Image Dim(string name)
        {
            var layer = FullScreen(name);
            var image = layer.gameObject.AddComponent<Image>();
            image.color = s_dim;
            return image;
        }

        private void BuildDialogue()
        {
            _dialogue = Area("Dialogue", new Vector2(0.5f, 0f), 0f, 0f, 1600f, 900f);
            var border = _kit.Box(_dialogue, 291f, 566f, 880f, 108f, ProtoKit.Dark, 0, "DialogueBox");
            var box = _kit.Box(border.transform, 2f, 2f, 876f, 104f, ProtoKit.Paper);
            ProtoKit.Clickable(border, () => _ui.Dialogue.Advance());

            _line = _kit.Label(box.transform, 38f, 28f, 790f, 62f, string.Empty, 18, ProtoKit.Dark, TextAnchor.UpperLeft);
            _line.horizontalOverflow = HorizontalWrapMode.Wrap;
            _more = _kit.Label(box.transform, 846f, 74f, 20f, 20f, "▼", 15, ProtoKit.Dark).rectTransform;

            var tag = _kit.Box(_dialogue, 309f, 553f, 116f, 27f, ProtoKit.Dark, 6);
            _speaker = _kit.Label(tag.transform, 0f, 0f, 116f, 27f, string.Empty, 13, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
            _speakerTag = tag.rectTransform;

            _portraitLeft = Portrait(_dialogue, 129f, 479f, 139f, 200f);
            _portraitRight = Portrait(_dialogue, 1199f, 479f, 140f, 200f);

            _skip = (RectTransform)_kit.TextButton(_dialogue, 1087f, 534f, 84f, 28f, "건너뛰기", 12, ProtoKit.Dark, ProtoKit.Paper,
                () => _ui.Dialogue.Skip(), "DialogueSkip", 6).transform;
        }

        private RectTransform Portrait(Transform parent, float x, float y, float width, float height)
        {
            var border = _kit.Box(parent, x, y, width, height, ProtoKit.Dark, 22, "Portrait");
            var fill = _kit.Box(border.transform, 2f, 2f, width - 4f, height - 4f, ProtoKit.Gray, 21);
            _kit.Label(fill.transform, 0f, 0f, width - 4f, height - 4f, "캐릭터 일러스트", 11, ProtoKit.Muted);
            return border.rectTransform;
        }

        private void RefreshPopups()
        {
            RefreshDialogue();
            RefreshReward();
            RefreshOver();
        }

        private void RefreshDialogue()
        {
            var dialogue = _ui.Dialogue;
            bool active = dialogue.Active && !_ui.Over.IsOpen;
            SetActive(_dialogue, active);
            if (!active)
            {
                return;
            }

            string key = dialogue.SpeakerKey;
            string name = key == "gen" ? "이영지 장군" : key == "aide" ? "부관 서하" : key == "msg" ? "전령" : null;
            SetActive(_speakerTag, name != null);
            SetText(_speaker, name ?? string.Empty);
            SetText(_line, dialogue.VisibleText);
            // 장군은 오른쪽, 전령과 부관은 왼쪽에 섬
            SetActive(_portraitRight, key == "gen");
            SetActive(_portraitLeft, key == "msg" || key == "aide");
            SetActive(_more, dialogue.Blocking);
            SetActive(_skip, dialogue.Blocking);
        }

        private void RefreshReward()
        {
            bool open = _ui.Reward.IsOpen;
            SetActive(_rewardDim, open);
            SetActive(_reward, open);
            if (!open)
            {
                _rewardSignature = 0;
                return;
            }

            int signature = HashCode.Combine(_game.SupplyCount, _ui.Dialogue.Active);
            if (signature == _rewardSignature)
            {
                return;
            }

            _rewardSignature = signature;
            ProtoKit.Clear(_rewardContent);
            var card = _kit.Framed(_rewardContent, 322f, 47f, 947f, 456f, ProtoKit.Tray, ProtoKit.Dark, 16, 2f);
            card.transform.parent.GetComponent<Image>().raycastTarget = true;
            var title = _kit.Banner(_rewardContent, 631f, 21f, 329f, 51f, 12f, ProtoKit.Dark);
            _kit.Label(title.transform, 0f, 0f, 329f, 51f, "보급품 선택", 30, ProtoKit.Paper, TextAnchor.MiddleCenter, true);

            int count = _game.RewardChoices.Count;
            float left = 795.5f - (count * 300f - 20f) * 0.5f;
            int index = 0;
            foreach (string choice in _game.RewardChoices)
            {
                BuildRewardCard(choice, left + index++ * 300f);
            }

            // 전령 대사는 대사가 없을 때만 보급 창 아래에 둠
            if (!_ui.Dialogue.Active)
            {
                var border = _kit.Box(_rewardContent, 291f, 566f, 880f, 108f, ProtoKit.Dark);
                var box = _kit.Box(border.transform, 2f, 2f, 876f, 104f, ProtoKit.Paper);
                var quote = _kit.Label(box.transform, 38f, 28f, 800f, 62f, _game.RewardQuote(), 18, ProtoKit.Dark, TextAnchor.UpperLeft);
                quote.horizontalOverflow = HorizontalWrapMode.Wrap;
                var tag = _kit.Box(_rewardContent, 309f, 553f, 116f, 27f, ProtoKit.Dark, 6);
                _kit.Label(tag.transform, 0f, 0f, 116f, 27f, "전령", 13, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
                Portrait(_rewardContent, 129f, 479f, 139f, 200f);
            }
        }

        private void BuildRewardCard(string key, float x)
        {
            var card = _kit.Framed(_rewardContent, x, 100f, 281f, 379f, ProtoKit.Paper, ProtoKit.Edge, 14, 1.5f).transform;
            bool build = key == "stable" || key == "warehouse" || key == "fort";
            bool supply = key == "gold" || key == "cartExtra" || key == "wall";
            var tag = _kit.Box(card, 13f, 15f, 71f, 22f, ProtoKit.Dark, 5);
            _kit.Label(tag.transform, 0f, 0f, 71f, 22f, build ? "건설" : supply ? "보급" : "강화", 11, ProtoKit.Paper, TextAnchor.MiddleCenter, true);

            _kit.Circle(card, 87f, 48f, 106f, ProtoKit.Soft);
            string icon = _game.RewardIcon(key);
            if (key == "fort")
            {
                _kit.Picture(card, 111f, 72f, 58f, 58f, "protoKeep", Color.white);
            }
            else if (key == "stable" || key == "warehouse")
            {
                _kit.Picture(card, 111f, 72f, 58f, 58f, "protoBarn", Color.white);
            }
            else
            {
                _kit.Picture(card, 111f, 72f, 58f, 58f, icon, ProtoKit.Dark);
            }

            Wrapped(_kit.Label(card, 10f, 172f, 259f, 34f, _game.RewardTitle(key), 19, ProtoKit.Dark, TextAnchor.MiddleCenter, true));
            _kit.Box(card, 43f, 210f, 192f, 1f, ProtoKit.Edge);
            var description = _kit.Label(card, 22f, 226f, 235f, 76f, _game.RewardDesc(key), 14, ProtoKit.Muted, TextAnchor.UpperCenter);
            Wrapped(description);
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 11;
            description.resizeTextMaxSize = 14;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            _kit.TextButton(card, 20f, 312f, 236f, 47f, "선택", 18, ProtoKit.Amber, ProtoKit.Dark, () => _ui.Reward.OnPick?.Invoke(key), "RewardPick", 10);
        }

        private static void Wrapped(Text label) => label.horizontalOverflow = HorizontalWrapMode.Wrap;

        private void RefreshOver()
        {
            bool open = _ui.Over.IsOpen;
            SetActive(_overDim, open);
            SetActive(_over, open);
            if (!open)
            {
                _overBuilt = false;
                return;
            }

            if (_overBuilt)
            {
                return;
            }

            _overBuilt = true;
            ProtoKit.Clear(_overContent);
            var panel = _kit.Framed(_overContent, 522f, 122f, 557f, 468f, ProtoKit.Tray, ProtoKit.Dark, 16, 2f);
            panel.transform.parent.GetComponent<Image>().raycastTarget = true;
            var title = _kit.Banner(_overContent, 630f, 97f, 327f, 51f, 12f, ProtoKit.Dark);
            _kit.Label(title.transform, 0f, 0f, 327f, 51f, "Game Over", 30, ProtoKit.Paper, TextAnchor.MiddleCenter, true);

            Portrait(_overContent, 557f, 177f, 140f, 191f);
            var speech = _kit.Framed(_overContent, 716f, 178f, 327f, 123f, ProtoKit.Paper, ProtoKit.Edge, 9, 1f).transform;
            _kit.Label(speech, 30f, 50f, 280f, 30f, "여기까지인가…", 20, ProtoKit.Dark, TextAnchor.MiddleLeft);
            var tag = _kit.Box(_overContent, 722f, 167f, 105f, 22f, ProtoKit.Dark, 5);
            _kit.Label(tag.transform, 0f, 0f, 105f, 22f, "이영지 장군", 11, ProtoKit.Paper, TextAnchor.MiddleCenter, true);

            var record = _kit.Framed(_overContent, 557f, 383f, 486f, 96f, ProtoKit.Paper, ProtoKit.Amber, 10, 2f).transform;
            _kit.Label(record, 29f, 12f, 120f, 22f, "디펜스 시간", 14, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            _kit.Label(record, 29f, 40f, 230f, 42f, Clock(_game.ElapsedTime), 32, ProtoKit.Dark, TextAnchor.MiddleLeft, true);
            // 최고 기록 저장은 아직 없는 기능이라 비워 둠
            _kit.Label(record, 260f, 52f, 195f, 22f, "이전 최고  --:--:--", 12, ProtoKit.Muted, TextAnchor.MiddleRight);

            var lobby = _kit.Box(_overContent, 557f, 501f, 237f, 56f, ProtoKit.Dark, 10, "Lobby");
            var lobbyFill = _kit.Box(lobby.transform, 2f, 2f, 233f, 52f, ProtoKit.Paper, 9);
            _kit.Label(lobbyFill.transform, 0f, 0f, 233f, 52f, "로비로 가기", 18, ProtoKit.Muted, TextAnchor.MiddleCenter, true);
            ProtoKit.Clickable(lobby, NotReady);
            _kit.TextButton(_overContent, 807f, 501f, 236f, 55f, "다시 시작", 18, ProtoKit.Amber, ProtoKit.Dark, () => _ui.Over.OnRestart?.Invoke(), "Restart", 10);
        }
    }
}
