using System;
using System.Collections.Generic;
using LineDefense.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    /// <summary>
    /// 기획 PPT "인게임 UI"의 화면입니다. 기존 머리말·꼬리말·설정창·보급·대사·결과 창을 대신해 그립니다.
    /// 게임에 아직 없는 기능은 모양만 두고, 누르면 안내 알림을 띄웁니다.
    /// 구성이 바뀐 구역만 다시 만들고, 자주 바뀌는 값은 바인딩으로 매 프레임 갱신합니다.
    /// </summary>
    public sealed partial class ProtoUi : MonoBehaviour
    {
        // 배치 좌표계는 PPT 픽셀(16:9)임. 기준 해상도 1920x1080에서는 모두 1.2배로 그려짐
        private const float DesignWidth = 1600f, DesignHeight = 900f;
        // 카메라가 비워 두는 위아래 높이(PPT 픽셀). 아래는 상세 패널 높이만큼 비워 건물이 가려지지 않게 함
        private const float TopInset = 56f, BottomInset = 203f;
        private const string NotReadyText = "아직 지원하지 않는 기능입니다";

        public Action OnHelp, OnPause, OnSpeed, OnSettings;
        public Action<BuildKind> OnBuild;
        public Action<Node> OnSelect;

        private ProtoKit _kit;
        private UiRoot _ui;
        private Canvas _canvas;
        private Game _game;
        private ViewState _view;
        private CameraFit _cameraFit;

        private RectTransform _goldRect, _hpRect;
        private bool _infoOn = true;

        /// <summary>화면 위 "정보 UI" 토글이 켜져 있는지 여부입니다.</summary>
        public bool InfoOn => _infoOn;

        /// <summary>PPT 픽셀 하나가 차지하는 화면 픽셀 수입니다.</summary>
        public float PixelScale => Mathf.Min(_canvas.pixelRect.width / DesignWidth, _canvas.pixelRect.height / DesignHeight);

        public float HeaderPixels => TopInset * PixelScale;
        public float FooterPixels => BottomInset * PixelScale * DetailScale;

        /// <summary>기존 UI 캔버스 바로 아래에 새 캔버스를 만듭니다. 치트·도움말·획득 연출은 그 위에 보입니다.</summary>
        public static ProtoUi Create(UiRoot ui, Canvas uiCanvas, Font regular, Font bold, IconSet icons)
        {
            var gameObject = new GameObject("ProtoUi", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = uiCanvas.sortingOrder + 5;
            uiCanvas.sortingOrder += 10;
            var scaler = gameObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var proto = gameObject.AddComponent<ProtoUi>();
            proto._ui = ui;
            proto._canvas = canvas;
            proto._kit = new ProtoKit(regular, bold, icons);
            proto.Build();
            return proto;
        }

        /// <summary>획득 연출이 날아가 닿는 칸입니다.</summary>
        public RectTransform FlyRect(FlyTarget target)
        {
            switch (target)
            {
                case FlyTarget.Gold:
                    return _goldRect;
                case FlyTarget.Wall:
                    return _hpRect;
                case FlyTarget.Fort:
                    return SideHeader(BuildKind.Fort);
                case FlyTarget.Warehouse:
                    return SideHeader(BuildKind.Warehouse);
                default:
                    return SideHeader(BuildKind.Stable);
            }
        }

        private void Build()
        {
            // 레벨툴을 뺀 화면은 모두 이 아래에 두어, 툴이 열리면 함께 왼쪽으로 좁힘
            _gameRoot = _kit.Node(transform, "GameRoot", 0f, 0f, 0f, 0f);
            _gameRoot.anchorMin = Vector2.zero;
            _gameRoot.anchorMax = Vector2.one;
            _gameRoot.offsetMin = _gameRoot.offsetMax = Vector2.zero;

            // 만든 순서가 그리는 순서임. 뒤에 만든 구역이 위에 보임
            BuildWorldOverlay();
            BuildTop();
            BuildSkill();
            BuildSide();
            BuildDetail();
            BuildNotice();
            BuildPopups();
            RememberFittedAreas();
            BuildLevelTool();
            BuildReview();
        }

        /// <summary>매 프레임 게임 상태를 화면에 반영합니다.</summary>
        public void Refresh(Game game, ViewState view, CameraFit cameraFit, bool paused, int speed)
        {
            _game = game;
            _view = view;
            _cameraFit = cameraFit;
            RefreshWorldOverlay();
            RefreshTop(paused, speed);
            RefreshSkill();
            RefreshSide();
            RefreshDetail();
            RefreshMiniMap();
            RefreshNotice(Time.unscaledDeltaTime);
            RefreshPopups();
            RefreshLevelTool();
            RefreshReview();
        }

        private void NotReady() => ShowNotice(NotReadyText);

        // 화면 모서리나 가운데에 붙는 구역. 좌표는 1600x900 기준 위치를 그대로 받음
        private RectTransform Area(string name, Vector2 anchor, float x, float y, float width, float height)
        {
            var rectTransform = _kit.Node(_gameRoot, name, 0f, 0f, width, height);
            rectTransform.anchorMin = rectTransform.anchorMax = anchor;
            rectTransform.anchoredPosition = new Vector2(x - anchor.x * DesignWidth, -(y - (1f - anchor.y) * DesignHeight));
            return rectTransform;
        }

        // 화면 픽셀(왼쪽 아래 원점)을 캔버스 단위(왼쪽 위 원점, y 아래)로 바꿈
        private Vector2 ScreenToCanvas(Vector2 screen)
        {
            float scale = Mathf.Max(0.01f, _canvas.scaleFactor);
            return new Vector2(screen.x / scale, (_canvas.pixelRect.height - screen.y) / scale);
        }

        private static void SetText(Text label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }
        }

        private static void SetActive(Component component, bool on)
        {
            if (component.gameObject.activeSelf != on)
            {
                component.gameObject.SetActive(on);
            }
        }

        private static string Clock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 3600:00}:{total / 60 % 60:00}:{total % 60:00}";
        }

        private static string Gold(float value) => Mathf.FloorToInt(value).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "G";

        // 같은 종류 건물 중 세운 순서대로 A, B, C…
        private string NodeName(Node node)
        {
            int index = 0;
            foreach (var other in _game.Nodes)
            {
                if (other == node)
                {
                    break;
                }

                if (other.Type == node.Type)
                {
                    index++;
                }
            }

            string kind = node.Type == NodeType.Stable ? "마구간" : node.Type == NodeType.Fort ? "요새" : "창고";
            return $"{kind} {(char)('A' + index % 26)}";
        }

        private readonly List<Action> _sideBindings = new List<Action>();
        private readonly List<Action> _detailBindings = new List<Action>();

        // 바로 한 번 적용하고 이후 매 프레임 다시 적용함
        private static void Bind(List<Action> bindings, Action binding)
        {
            binding();
            bindings.Add(binding);
        }

        private static void Run(List<Action> bindings)
        {
            foreach (var binding in bindings)
            {
                binding();
            }
        }
    }
}
