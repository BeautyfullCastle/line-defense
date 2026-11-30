using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>건설 모드에서 커서 위치에 놓일 건물을 반투명하게 보입니다.</summary>
    public sealed class GhostView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Sprite _fort, _warehouse, _stable;

        /// <summary>건물 종류, 위치(y 아래 방향 월드), 색을 반영합니다.</summary>
        public void Show(BuildKind kind, float x, float y, Color color)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            transform.localPosition = new Vector3(x, -y, 0f);
            // 건물 프리팹과 같은 그림을 같은 크기로 보임
            _sprite.sprite = kind == BuildKind.Fort ? _fort : kind == BuildKind.Warehouse ? _warehouse : _stable;
            _sprite.color = Palette.WithAlpha(color, 0.55f);
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
