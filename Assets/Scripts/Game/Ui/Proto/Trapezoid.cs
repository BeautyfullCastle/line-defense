using UnityEngine;
using UnityEngine.UI;

namespace LineDefense.View.Ui.Proto
{
    /// <summary>아래 변이 양쪽으로 Inset만큼 좁은 사다리꼴입니다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Trapezoid : MaskableGraphic
    {
        public float Inset = 12f;

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            var rect = rectTransform.rect;
            vertexHelper.AddVert(new Vector3(rect.xMin, rect.yMax), color, Vector2.zero);
            vertexHelper.AddVert(new Vector3(rect.xMax, rect.yMax), color, Vector2.zero);
            vertexHelper.AddVert(new Vector3(rect.xMax - Inset, rect.yMin), color, Vector2.zero);
            vertexHelper.AddVert(new Vector3(rect.xMin + Inset, rect.yMin), color, Vector2.zero);
            vertexHelper.AddTriangle(0, 1, 2);
            vertexHelper.AddTriangle(0, 2, 3);
        }
    }
}
