using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>창고 그림입니다. 오른쪽 격자에 보관한 자원, 목표까지 모자란 자원(점선), 빈 자리를 보입니다. 칸에 자원 종류는 없습니다.</summary>
    public sealed class WarehouseView : NodeView
    {
        [SerializeField] private SpriteRenderer _pulse, _fill, _frame, _configRing;
        [SerializeField] private PipGroup _pips;

        public override void Sync(Game game, ViewState view, float t)
        {
            var node = Node;
            Pulse(_pulse, node.Pulse);
            _fill.color = Palette.Ground;
            _frame.color = Palette.Ink;

            _pips.Begin();
            int total = game.WarehouseCapacity(node);
            int foodWanted = Mathf.Max(0, game.WarehouseTarget(node, Res.Food) - node.Food);
            int weaponWanted = Mathf.Max(0, game.WarehouseTarget(node, Res.Weapon) - node.Weapon);
            for (int i = 0; i < total; i++)
            {
                // 한 열에 두 칸씩, 위에서 아래 순서로 채움
                float slotX = 23f + (i / 2) * 8f, slotY = -4f + (i % 2) * 8f;
                // 보관한 것 먼저, 그다음 모자란 것, 나머지는 빈 자리
                int empty = i - node.Food - node.Weapon;
                if (i < node.Food + node.Weapon)
                {
                    _pips.Slot(i < node.Food ? Res.Food : Res.Weapon, slotX, slotY, true, 3.1f);
                }
                else if (empty < foodWanted + weaponWanted)
                {
                    _pips.Request(empty < foodWanted ? Res.Food : Res.Weapon, slotX, slotY, 3.1f);
                }
                else
                {
                    _pips.Dot(Res.Food, slotX, slotY, 1.3f, Palette.WithAlpha(Palette.Muted, 0.45f));
                }
            }
            _pips.End();
            ShowConfigRing(_configRing, view);
        }
    }
}
