using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 用单个 MaskableGraphic 绘制全部圆点虚线。
/// 圆点由小多边形拼成，不依赖任何贴图。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class DashedLineGraphic : MaskableGraphic
{
    [SerializeField] private float dotRadius = 2.4f;
    [SerializeField] private float dotSpacing = 12f;
    [SerializeField, Range(6, 16)] private int dotSegments = 10;

    private readonly List<Vector2> _starts = new List<Vector2>();
    private readonly List<Vector2> _ends = new List<Vector2>();

    public float DotRadius
    {
        get { return dotRadius; }
        set { dotRadius = Mathf.Max(0.5f, value); SetVerticesDirty(); }
    }

    public float DotSpacing
    {
        get { return dotSpacing; }
        set { dotSpacing = Mathf.Max(2f, value); SetVerticesDirty(); }
    }

    /// <summary>设置所有线段（坐标为本 Graphic 的本地坐标）。</summary>
    public void SetSegments(List<Vector2> starts, List<Vector2> ends)
    {
        _starts.Clear();
        _ends.Clear();
        if (starts != null && ends != null)
        {
            int count = Mathf.Min(starts.Count, ends.Count);
            for (int i = 0; i < count; i++)
            {
                _starts.Add(starts[i]);
                _ends.Add(ends[i]);
            }
        }
        SetVerticesDirty();
    }

    public void ClearSegments()
    {
        _starts.Clear();
        _ends.Clear();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Color32 tint = color;

        for (int s = 0; s < _starts.Count; s++)
        {
            Vector2 a = _starts[s];
            Vector2 b = _ends[s];
            float length = Vector2.Distance(a, b);
            if (length <= dotSpacing)
            {
                AddDot(vh, (a + b) * 0.5f, tint);
                continue;
            }

            int dotCount = Mathf.Max(2, Mathf.FloorToInt(length / dotSpacing));
            for (int i = 1; i < dotCount; i++)
            {
                float t = (float)i / dotCount;
                AddDot(vh, Vector2.Lerp(a, b, t), tint);
            }
        }
    }

    private void AddDot(VertexHelper vh, Vector2 center, Color32 tint)
    {
        int centerIndex = vh.currentVertCount;
        vh.AddVert(center, tint, Vector2.zero);

        for (int i = 0; i < dotSegments; i++)
        {
            float angle = Mathf.PI * 2f * i / dotSegments;
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dotRadius;
            vh.AddVert(center + offset, tint, Vector2.zero);
        }

        for (int i = 0; i < dotSegments; i++)
        {
            int current = centerIndex + 1 + i;
            int next = centerIndex + 1 + ((i + 1) % dotSegments);
            vh.AddTriangle(centerIndex, current, next);
        }
    }
}
