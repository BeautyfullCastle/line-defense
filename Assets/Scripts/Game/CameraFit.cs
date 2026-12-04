using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>배경 그림 배율에 고정한 직교 카메라를 스크롤하고 화면과 월드 좌표를 변환합니다.</summary>
    public sealed class CameraFit
    {
        private float _cameraX, _cameraY;

        /// <summary>제어 대상 카메라입니다.</summary>
        public Camera Camera
        {
            get;
        }

        /// <summary>월드 한 단위당 화면 픽셀 수입니다.</summary>
        public float PixelsPerUnit { get; private set; } = 1f;

        /// <summary>화면 가로 픽셀입니다.</summary>
        public float ScreenWidth { get; private set; } = 1f;

        /// <summary>화면 세로 픽셀입니다.</summary>
        public float ScreenHeight { get; private set; } = 1f;

        /// <summary>화면에 보이는 월드 가로 반폭입니다.</summary>
        public float HalfWidth => _stageWidth / (2f * PixelsPerUnit);

        private float _stageWidth = 1f;

        /// <summary>머리말 바로 아래에 보이는 월드 y(아래 방향 좌표)입니다.</summary>
        public float WorldTop
        {
            get; private set;
        }

        /// <summary>꼬리말 바로 위에 보이는 월드 y(아래 방향 좌표)입니다.</summary>
        public float WorldBottom
        {
            get; private set;
        }

        /// <summary>카메라를 설정하고 배경색을 지정합니다.</summary>
        public CameraFit(Camera camera)
        {
            Camera = camera;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.Outside;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
        }

        // 화면 세로가 배경 그림 몇 픽셀을 보일지로 배율을 고정함. 클수록 멀리서 봄. 화면이 넓으면 그만큼 옆이 더 보임
        private const float ViewHeightArtPx = 1800f;

        // 시작할 때 화면 맨 위에 오는 배경 픽셀. 성벽 꼭대기(885px)가 화면 높이의 약 4분의 1 지점에 옴
        private const float StartTopArtPx = 885f - ViewHeightArtPx * 0.236f;

        // 개척지 밖으로 더 스크롤할 수 있는 여유(월드 단위)
        private const float ScrollMargin = 100f;

        private float _focusX, _focusY;
        private bool _hasFocus;

        /// <summary>화면에 보이는 월드 가운데 x입니다. 스크롤하면 바뀝니다.</summary>
        public float FocusX => _focusX;

        /// <summary>새 판을 시작할 때 화면을 성벽 아래 가운데로 되돌립니다.</summary>
        public void ResetScroll() => _hasFocus = false;

        /// <summary>머리말과 꼬리말 사이에 보이는 영역의 가운데가 월드 (x, y)에 오도록 옮깁니다. 범위는 다음 Update가 막습니다.</summary>
        public void LookAt(float x, float y)
        {
            _focusX = x;
            _focusY += y - (WorldTop + WorldBottom) * 0.5f;
        }

        /// <summary>화면 픽셀만큼 끌어서 스크롤합니다. 끄는 방향으로 땅이 따라 움직입니다.</summary>
        public void Scroll(Vector2 screenDelta)
        {
            _focusX -= screenDelta.x / PixelsPerUnit;
            _focusY += screenDelta.y / PixelsPerUnit;
        }

        /// <summary>현재 개척 크기와 UI 여백(픽셀)으로 카메라를 갱신합니다.</summary>
        /// <remarks>
        /// 배율은 화면 높이로만 정하고, 개척지가 화면보다 크면 스크롤로 봅니다. 스크롤 범위는 개척지와 배경 그림 안으로 막습니다.
        /// rightPixels는 오른쪽 패널이 가리는 폭입니다. 가로 가운데는 남는 왼쪽 영역의 가운데에 옵니다.
        /// </remarks>
        public void Update(float halfWidth, float depth, float topPixels, float bottomPixels, float rightPixels = 0f)
        {
            ScreenWidth = Mathf.Max(1, Camera.pixelWidth);
            ScreenHeight = Mathf.Max(1, Camera.pixelHeight);
            _stageWidth = Mathf.Max(1f, ScreenWidth - rightPixels);
            PixelsPerUnit = ScreenHeight / (ViewHeightArtPx * WorldRenderer.ArtUnitsPerPixel);

            float halfStageWidth = _stageWidth * 0.5f / PixelsPerUnit, halfScreenHeight = ScreenHeight * 0.5f / PixelsPerUnit;
            if (!_hasFocus)
            {
                _hasFocus = true;
                _focusX = 0f;
                _focusY = WorldRenderer.ArtY(StartTopArtPx) + halfScreenHeight;
            }

            float artHalfWidth = WorldRenderer.BgWidthPx * 0.5f * WorldRenderer.ArtUnitsPerPixel;
            float maxX = Mathf.Min(artHalfWidth, halfWidth + ScrollMargin);
            _focusX = ClampView(_focusX, -maxX, maxX, halfStageWidth, halfStageWidth);
            // 위로는 침투로의 굴까지, 아래로는 꼬리말에 가리지 않게 개척지 끝까지
            float minY = Mathf.Max(WorldRenderer.ArtY(0f), -(Game.DenDistance + 80f));
            float maxY = Mathf.Min(WorldRenderer.ArtY(WorldRenderer.BgHeightPx), depth + ScrollMargin + bottomPixels / PixelsPerUnit);
            _focusY = ClampView(_focusY, minY, maxY, halfScreenHeight, halfScreenHeight);

            _cameraX = _focusX + (ScreenWidth - _stageWidth) * 0.5f / PixelsPerUnit;
            _cameraY = -_focusY;
            Camera.orthographicSize = ScreenHeight / (2f * PixelsPerUnit);
            Camera.transform.position = new Vector3(_cameraX, _cameraY, -10f);
            WorldTop = -(_cameraY + (ScreenHeight - topPixels - ScreenHeight * 0.5f) / PixelsPerUnit);
            WorldBottom = -(_cameraY + (bottomPixels - ScreenHeight * 0.5f) / PixelsPerUnit);
        }

        // 보이는 구간 [center - below, center + above]가 [min, max] 안에 들도록 가운데를 맞춤. 구간이 더 넓으면 가운데에 둠
        private static float ClampView(float center, float min, float max, float below, float above)
        {
            float low = min + below, high = max - above;
            return low > high ? (min + max) * 0.5f : Mathf.Clamp(center, low, high);
        }

        /// <summary>화면 픽셀(왼쪽 아래 원점)을 월드(y 아래 방향) 좌표로 바꿉니다.</summary>
        public Vec2 ScreenToWorld(Vector2 screenPosition)
        {
            float worldX = (screenPosition.x - ScreenWidth * 0.5f) / PixelsPerUnit + _cameraX;
            float upwardY = (screenPosition.y - ScreenHeight * 0.5f) / PixelsPerUnit + _cameraY;
            return new Vec2(worldX, -upwardY);
        }

        /// <summary>월드(y 아래 방향) 좌표를 화면 픽셀로 바꿉니다.</summary>
        public Vector2 WorldToScreen(float x, float y)
        {
            return new Vector2((x - _cameraX) * PixelsPerUnit + ScreenWidth * 0.5f,(-y - _cameraY) * PixelsPerUnit + ScreenHeight * 0.5f);
        }
    }
}
