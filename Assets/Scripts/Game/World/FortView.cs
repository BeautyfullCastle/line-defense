using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>
    /// 요새 그림입니다. 요새 그림과 왼쪽 공격력·오른쪽 공격 속도 강화 표시를 보입니다.
    /// 식량·무기 칸은 정보 UI의 요새 카드가 보여줍니다.
    /// </summary>
    public sealed class FortView : NodeView
    {
        [SerializeField] private SpriteRenderer _pulse, _body, _dot, _configRing;
        [SerializeField] private PipGroup _marks;
        [SerializeField] private Sprite _diamond, _chevrons;

        public override void Sync(Game game, ViewState view, float t)
        {
            var node = Node;
            bool starving = node.Food <= 0, outOfWeapons = node.Weapon <= 0 && node.Ammo < 1f;
            Pulse(_pulse, node.Pulse);
            // _dot은 요새 위의 무기 그림. 식량이나 무기가 떨어지면 붉게 물듦
            _dot.color = starving || outOfWeapons ? Palette.Danger : Color.white;
            ShowConfigRing(_configRing, view);
            Marks(node);
        }

        private void Marks(Node node)
        {
            _marks.Begin();
            for (int i = 0; i < node.AttackLevel; i++)
            {
                _marks.Shape(_diamond, -32f, -8f + i * 7f, 1f, Palette.Danger);
            }

            for (int i = 0; i < node.SpeedLevel; i++)
            {
                _marks.Shape(_chevrons, 32f, -8f + i * 7f, 1f, Palette.Weapon);
            }

            _marks.End();
        }
    }
}
