using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>마굿간 그림입니다. 천막 천은 노선 색, 오른쪽에 대기 중인 식량·무기를 보입니다.</summary>
    public sealed class StableView : NodeView
    {
        [SerializeField] private SpriteRenderer _body, _door, _configRing;
        [SerializeField] private PipGroup _pips;

        public override void Sync(Game game, ViewState view, float t)
        {
            var node = Node;
            var line = game.LineById(node.LineId);
            // _door는 천막 천만 따낸 회색 그림(Metro_Prop_Stall_Cloth). 노선 색을 입혀 어느 노선의 마굿간인지 보임
            _door.color = Palette.LineColor(line != null ? line.ColorIndex : 0);
            _pips.Begin();
            int i = 0;
            for (int k = 0; k < node.Food; k++, i++)
            {
                _pips.Dot(Res.Food, 46f + (i % 4) * 8f, -5f + (i / 4) * 9f, 3.1f, Palette.Food);
            }

            for (int k = 0; k < node.Weapon; k++, i++)
            {
                _pips.Dot(Res.Weapon, 46f + (i % 4) * 8f, -5f + (i / 4) * 9f, 3.1f, Palette.Weapon);
            }

            _pips.End();
            ShowConfigRing(_configRing, view);
        }
    }
}
