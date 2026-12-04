using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    // F: 하단 왼쪽의 미니맵. 고른 건물이 없어도 항상 보임
    public sealed partial class ProtoUi
    {
        private RectTransform _miniMapPanel;
        private MiniMapGraphic _miniMap;

        /// <summary>마우스가 미니맵 위에 있는지입니다. 화면 가장자리 스크롤을 막을 때 씁니다.</summary>
        public bool PointerOverMiniMap => _miniMapPanel != null && _miniMapPanel.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(_miniMapPanel, Input.mousePosition, null);

        private void BuildMiniMap(Transform parent, float width, float height)
        {
            const float Border = 6f;
            var panel = _kit.Box(parent, 0f, 0f, width, height, ProtoKit.Dark, 0, "MiniMap");
            panel.raycastTarget = true;
            _miniMapPanel = panel.rectTransform;
            var area = _kit.Node(_miniMapPanel, "MiniMapView", Border, Border, width - Border * 2f, height - Border * 2f);
            _miniMap = area.gameObject.AddComponent<MiniMapGraphic>();
            _miniMap.raycastTarget = true;
            _miniMap.OnLookAt = world => _cameraFit?.LookAt(world.x, world.y);
        }

        private void RefreshMiniMap() => _miniMap.Show(_game, _view, _cameraFit);
    }
}
