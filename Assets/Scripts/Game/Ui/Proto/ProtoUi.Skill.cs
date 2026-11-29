using System;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // 장군 카드 아래의 캐릭터 스킬 버튼. 누르면 월드에서 대상 위치를 고름
    public sealed partial class ProtoUi
    {
        private const float SkillSize = 84f;

        public Action OnSkill;

        private Image _skillBorder, _skillShade;
        private Text _skillName, _skillState;

        private void BuildSkill()
        {
            var area = Area("SkillSlot", new Vector2(0f, 1f), 6f, 94f, SkillSize, SkillSize);
            _skillBorder = _kit.Box(area, 0f, 0f, SkillSize, SkillSize, ProtoKit.Dark, 12, "SkillButton");
            var fill = _kit.Box(_skillBorder.transform, 3f, 3f, SkillSize - 6f, SkillSize - 6f, ProtoKit.Paper, 10, "Fill").transform;
            BuildKnightIcon(fill, 39f, 29f);
            _skillName = _kit.Label(fill, 0f, 56f, SkillSize - 6f, 18f, string.Empty, 11, ProtoKit.Dark, TextAnchor.MiddleCenter, true);
            // 재사용 대기가 남은 만큼 위에서부터 가리고, 대기가 줄면 아래부터 드러남
            _skillShade = _kit.Box(fill, 0f, 0f, SkillSize - 6f, 0f, new Color(0.18f, 0.17f, 0.16f, 0.78f), 0, "Shade");
            _skillState = _kit.Label(fill, 0f, 14f, SkillSize - 6f, 30f, string.Empty, 20, ProtoKit.Paper, TextAnchor.MiddleCenter, true);
            _skillState.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            ProtoKit.Clickable(_skillBorder, () => OnSkill?.Invoke());
        }

        // 방패 위에 칼을 세운 모양. 아트가 정해지면 그림 한 장으로 바꿈
        private void BuildKnightIcon(Transform parent, float centerX, float centerY)
        {
            _kit.Box(parent, centerX - 17f, centerY - 21f, 34f, 24f, Palette.SpeakerGeneral, 4);
            var tip = _kit.Triangle(parent, 0f, 0f, 38f, Palette.SpeakerGeneral).rectTransform;
            tip.pivot = new Vector2(0.5f, 0.5f);
            tip.anchoredPosition = new Vector2(centerX, -(centerY + 9f));
            tip.localRotation = Quaternion.Euler(0f, 0f, 180f);
            _kit.Box(parent, centerX - 2.5f, centerY - 18f, 5f, 28f, ProtoKit.Paper, 2);
            _kit.Box(parent, centerX - 9f, centerY + 3f, 18f, 4f, ProtoKit.Amber, 2);
            _kit.Box(parent, centerX - 2f, centerY + 7f, 4f, 9f, ProtoKit.Amber, 2);
        }

        private void RefreshSkill()
        {
            var skill = _game.Skill;
            SetText(_skillName, _game.Character.SkillName);
            float cooldown = skill.CooldownTime(_game.Balance);
            float waiting = cooldown > 0f ? Mathf.Clamp01(skill.CooldownLeft / cooldown) : 0f;
            _skillShade.rectTransform.sizeDelta = new Vector2(SkillSize - 6f, (SkillSize - 6f) * waiting);

            string state = string.Empty;
            if (skill.Active)
            {
                state = "전투 " + Mathf.CeilToInt(skill.ActiveLeft);
            }
            else if (!skill.Ready)
            {
                state = Mathf.CeilToInt(skill.CooldownLeft).ToString();
            }

            SetText(_skillState, state);
            _skillBorder.color = _view.AimingSkill || skill.Active ? ProtoKit.Amber : skill.Ready ? ProtoKit.Dark : ProtoKit.Edge;
        }
    }
}
