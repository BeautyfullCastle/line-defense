using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    /// <summary>
    /// ProtoTest_01 UI를 코드로 만드는 도우미입니다. 좌표는 기획 PPT를 1600x900으로 내보낸 픽셀 값이며,
    /// 부모의 왼쪽 위가 원점이고 y는 아래 방향입니다.
    /// </summary>
    internal sealed class ProtoKit
    {
        public static readonly Color Dark = Palette.FromHex(0x2D2C28);
        public static readonly Color Paper = Palette.FromHex(0xFAFBF5);
        public static readonly Color Tray = Palette.FromHex(0xEEEFE9);
        public static readonly Color Soft = Palette.FromHex(0xE8E9E1);
        public static readonly Color Edge = Palette.FromHex(0xC9CABF);
        public static readonly Color Gray = Palette.FromHex(0xD9D9D9);
        public static readonly Color Amber = Palette.FromHex(0xE4A21A);
        public static readonly Color AmberSoft = Palette.FromHex(0xF3D073);
        public static readonly Color AmberPale = Palette.FromHex(0xFBEEC8);
        public static readonly Color Red = Palette.FromHex(0xD9463C);
        public static readonly Color PriceRed = Palette.FromHex(0xC4362C);
        public static readonly Color Locked = Palette.FromHex(0x45423E);
        public static readonly Color Muted = Palette.FromHex(0x6F7068);

        // 기준 해상도 1920x1080에서 약 13픽셀. 이보다 작으면 한글이 뭉개져 보임
        private const int MinFontSize = 11;

        private readonly Font _regular, _bold;
        private readonly IconSet _icons;
        private readonly Dictionary<int, Sprite> _rounded = new Dictionary<int, Sprite>();
        private Sprite _circle, _ring, _triangle, _triangleRing;

        public ProtoKit(Font regular, Font bold, IconSet icons)
        {
            _regular = regular;
            _bold = bold;
            _icons = icons;
        }

        /// <summary>왼쪽 위 기준의 빈 영역을 만듭니다.</summary>
        public RectTransform Node(Transform parent, string name, float x, float y, float width, float height)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            var rectTransform = (RectTransform)gameObject.transform;
            rectTransform.SetParent(parent, false);
            rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(0f, 1f);
            rectTransform.anchoredPosition = new Vector2(x, -y);
            rectTransform.sizeDelta = new Vector2(width, height);
            return rectTransform;
        }

        /// <summary>색을 채운 사각형입니다. radius가 있으면 모서리를 둥글립니다.</summary>
        public Image Box(Transform parent, float x, float y, float width, float height, Color color, int radius = 0, string name = "Box")
        {
            var image = Node(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            if (radius > 0)
            {
                image.sprite = Rounded(radius);
                image.type = Image.Type.Sliced;
            }

            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>테두리가 있는 둥근 사각형입니다. 돌려주는 것은 안쪽 채움이고, 부모가 테두리입니다.</summary>
        public Image Framed(Transform parent, float x, float y, float width, float height, Color fill, Color border, int radius = 8, float thickness = 1.5f, string name = "Framed")
        {
            var outer = Box(parent, x, y, width, height, border, radius, name);
            return Box(outer.transform, thickness, thickness, width - thickness * 2f, height - thickness * 2f, fill, Mathf.Max(0, radius - 1), "Fill");
        }

        public Image Circle(Transform parent, float x, float y, float diameter, Color color, bool ring = false)
        {
            var image = Box(parent, x, y, diameter, diameter, color);
            image.sprite = ring ? RingSprite() : CircleSprite();
            return image;
        }

        public Image Triangle(Transform parent, float x, float y, float size, Color color, bool ring = false)
        {
            var image = Box(parent, x, y, size, size, color);
            image.sprite = ring ? TriangleRingSprite() : TriangleSprite();
            return image;
        }

        public Image Picture(Transform parent, float x, float y, float width, float height, string icon, Color color)
        {
            var image = Box(parent, x, y, width, height, color);
            image.sprite = _icons.Get(icon);
            image.preserveAspect = true;
            return image;
        }

        public Text Label(Transform parent, float x, float y, float width, float height, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
        {
            var label = Node(parent, "Label", x, y, width, height).gameObject.AddComponent<Text>();
            label.font = bold ? _bold : _regular;
            label.fontSize = Mathf.Max(MinFontSize, size);
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        /// <summary>그래픽을 눌리게 만듭니다.</summary>
        public static Button Clickable(Graphic graphic, Action onClick)
        {
            graphic.raycastTarget = true;
            var button = graphic.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.onClick.AddListener(() => onClick?.Invoke());
            return button;
        }

        /// <summary>가운데 글자가 있는 둥근 버튼입니다.</summary>
        public Button TextButton(Transform parent, float x, float y, float width, float height, string text, int size, Color fill, Color textColor, Action onClick, string name = "Button", int radius = 7)
        {
            var image = Box(parent, x, y, width, height, fill, radius, name);
            Label(image.transform, 0f, 0f, width, height, text, size, textColor, TextAnchor.MiddleCenter, true);
            return Clickable(image, onClick);
        }

        /// <summary>아래쪽이 좁아지는 사다리꼴 제목판입니다.</summary>
        public Trapezoid Banner(Transform parent, float x, float y, float width, float height, float inset, Color color)
        {
            var shape = Node(parent, "Banner", x, y, width, height).gameObject.AddComponent<Trapezoid>();
            shape.Inset = inset;
            shape.color = color;
            shape.raycastTarget = true;
            return shape;
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                // 파괴는 프레임 끝에 되므로 먼저 꺼서 레이캐스트에서 뺌
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        private Sprite Rounded(int radius)
        {
            if (!_rounded.TryGetValue(radius, out var sprite))
            {
                int size = radius * 2 + 2;
                sprite = Make(size, (x, y) =>
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (size - radius)));
                    return Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                }, new Vector4(radius, radius, radius, radius));
                _rounded[radius] = sprite;
            }

            return sprite;
        }

        private Sprite CircleSprite() => _circle != null ? _circle : _circle = Make(64, (x, y) => Mathf.Clamp01(32f - Distance(x, y)), Vector4.zero);

        private Sprite RingSprite() => _ring != null ? _ring : _ring = Make(64, (x, y) =>
        {
            float distance = Distance(x, y);
            return Mathf.Clamp01(32f - distance) * Mathf.Clamp01(distance - 27f);
        }, Vector4.zero);

        private Sprite TriangleSprite() => _triangle != null ? _triangle : _triangle = Make(64, (x, y) => Mathf.Clamp01(TriangleDepth(x, y) + 0.5f), Vector4.zero);

        private Sprite TriangleRingSprite() => _triangleRing != null ? _triangleRing : _triangleRing = Make(64, (x, y) =>
        {
            float depth = TriangleDepth(x, y);
            return Mathf.Clamp01(depth + 0.5f) * Mathf.Clamp01(5f - depth + 0.5f);
        }, Vector4.zero);

        // 위가 뾰족한 삼각형 안쪽으로 들어간 깊이(픽셀). 텍스처 y는 위 방향임
        private static float TriangleDepth(float x, float y)
        {
            const float Bottom = 6f, Top = 60f, Half = 30f;
            float height = Top - Bottom, length = Mathf.Sqrt(height * height + Half * Half);
            float side = (Half * (Top - y) - Mathf.Abs(x - 32f) * height) / length;
            return Mathf.Min(side, y - Bottom);
        }

        private static float Distance(float x, float y) => Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 32f) * (y - 32f));

        private static Sprite Make(int size, Func<float, float, float> alpha, Vector4 border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha(x + 0.5f, y + 0.5f)));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
