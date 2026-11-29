using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>
    /// 요새 그림입니다. 육각형 몸체와 왼쪽 공격력·오른쪽 공격 속도 강화 표시를 보입니다.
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
            _body.color = Palette.Ink;
            _dot.color = starving || outOfWeapons ? Palette.Danger : Palette.Ground;
            ShowConfigRing(_configRing, view);
            Marks(node);
        }

        private void Marks(Node node)
        {
            _marks.Begin();
            for (int i = 0; i < node.AttackLevel; i++)
            {
                _marks.Shape(_diamond, -21f, -8f + i * 7f, 1f, Palette.Danger);
            }

            for (int i = 0; i < node.SpeedLevel; i++)
            {
                _marks.Shape(_chevrons, 0f, -8f + i * 7f, 1f, Palette.Weapon);
            }

            _marks.End();
        }
    }
}
