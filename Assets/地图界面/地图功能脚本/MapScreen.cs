using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 地图界面的显示与交互入口：调用生成器、运行时创建节点、绘制虚线、
/// 高亮当前节点前方的连线，并对外提供 NodeEntered / BossReached 事件。
/// </summary>
public class MapScreen : MonoBehaviour
{
    [Header("节点图标（普通/商店/精英/篝火/BOSS）")]
    public Sprite normalSprite;
    public Sprite shopSprite;
    public Sprite eliteSprite;
    public Sprite campfireSprite;
    public Sprite bossSprite;

    [Header("场景容器")]
    public RectTransform lineContainer;
    public RectTransform nodeContainer;

    [Header("生成")]
    [Tooltip("0 表示运行时随机；填固定值可复现同一张地图")]
    public int seed = 0;

    [Header("显示")]
    public float nodeSize = 64f;
    public float bossNodeSize = 76f;
    public float dotRadius = 2.4f;
    public float dotSpacing = 12f;
    public Color lineColor = new Color(0.93f, 0.84f, 0.66f, 0.95f);
    public Color glowLineColor = new Color(1f, 0.85f, 0.3f, 1f);
    public Sprite currentMarkerSprite;

    /// <summary>进入某个普通/商店/精英/篝火节点时触发。</summary>
    public event Action<MapNodeData> NodeEntered;

    /// <summary>到达 BOSS 时触发。</summary>
    public event Action BossReached;

    private MapGraph _graph;
    private readonly Dictionary<int, MapNodeView> _views = new Dictionary<int, MapNodeView>();
    private DashedLineGraphic _lineGraphic;
    private DashedLineGraphic _glowLineGraphic;
    private MapNodeData _currentNode;

    private void Start()
    {
        BuildMap();
    }

    private void Update()
    {
        if (_glowLineGraphic == null) return;

        float alpha = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f);
        Color tint = glowLineColor;
        tint.a = glowLineColor.a * Mathf.Clamp01(alpha);
        _glowLineGraphic.color = tint;
    }

    /// <summary>重新生成并重建整张地图（仅运行时有效）。</summary>
    [ContextMenu("重新生成地图")]
    public void BuildMap()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[MapScreen] 地图在运行时生成，请进入 Play 模式查看。");
            return;
        }

        if (!ResolveContainers()) return;

        ClearGenerated();
        _currentNode = null;

        int usedSeed = BattleRunState.MapSeed != 0
            ? BattleRunState.MapSeed
            : (seed != 0 ? seed : Environment.TickCount);
        BattleRunState.MapSeed = usedSeed;

        _graph = MapGenerator.Generate(usedSeed);
        Debug.Log("[MapScreen] 地图生成完成 seed=" + usedSeed + "（把 seed 填成该值可复现）");

        CreateNodes();
        CreateLines();
        RunSelfCheck();
        ApplyProgressionState();
    }

    /// <summary>
    /// 按进度刷新整张地图：角色所在节点显示标记，只有它前方的节点会亮起，
    /// 并且角色前方的那段锁链会亮黄光（走过之后自然熄灭）。
    /// </summary>
    private void ApplyProgressionState()
    {
        MapNodeData current = ResolveCurrentNode();
        _currentNode = current;

        foreach (var pair in _views)
        {
            MapNodeView view = pair.Value;
            bool isCurrent = current != null && view.Node.Id == current.Id;
            // 第 1 层的出发点即使没有点击记录也算已经走过
            bool isStart = view.Node.Layer == 0;
            bool visited = !isCurrent && (isStart || BattleRunState.VisitedNodeIds.Contains(view.Node.Id));

            view.SetCurrent(false);
            view.SetVisited(visited);
            view.SetUnlocked(false);
            view.SetCurrent(isCurrent);
        }

        if (current != null)
        {
            for (int i = 0; i < _graph.Edges.Count; i++)
            {
                if (_graph.Edges[i].FromId != current.Id) continue;

                MapNodeView nextView;
                if (!_views.TryGetValue(_graph.Edges[i].ToId, out nextView)) continue;
                if (nextView.IsVisited) continue;

                nextView.SetUnlocked(true);
            }
        }

        RefreshGlowEdges();
    }

    private MapNodeData ResolveCurrentNode()
    {
        if (BattleRunState.CurrentNodeId >= 0)
        {
            MapNodeData stored = _graph.GetNode(BattleRunState.CurrentNodeId);
            if (stored != null) return stored;
        }

        // 还没出发：角色站在第 1 层的唯一节点上
        for (int i = 0; i < _graph.Nodes.Count; i++)
        {
            if (_graph.Nodes[i].Layer == 0) return _graph.Nodes[i];
        }
        return null;
    }

    private bool ResolveContainers()
    {
        if (nodeContainer == null)
        {
            var found = GameObject.Find("Canvas/MapRoot/节点容器");
            if (found != null) nodeContainer = found.GetComponent<RectTransform>();
        }
        if (lineContainer == null)
        {
            var found = GameObject.Find("Canvas/MapRoot/连线容器");
            if (found != null) lineContainer = found.GetComponent<RectTransform>();
        }

        if (nodeContainer == null || lineContainer == null)
        {
            Debug.LogError("[MapScreen] 找不到 节点容器 或 连线容器，请检查 Canvas/MapRoot 下的对象名。");
            return false;
        }
        return true;
    }

    private void ClearGenerated()
    {
        _views.Clear();
        _lineGraphic = null;
        _glowLineGraphic = null;

        ClearContainer(nodeContainer);
        ClearContainer(lineContainer);
    }

    private static void ClearContainer(RectTransform container)
    {
        if (container == null) return;
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            Destroy(container.GetChild(i).gameObject);
        }
    }

    private void CreateNodes()
    {
        // 横向布局：按列间距与行间距的较小值自适应，保证小窗口也不拥挤
        float spacing = Mathf.Min(nodeContainer.rect.width * 0.18f, nodeContainer.rect.height * 0.22f);
        float adaptiveSize = Mathf.Min(nodeSize, spacing * 0.7f);
        float adaptiveBossSize = Mathf.Min(bossNodeSize, adaptiveSize * 1.15f);

        for (int i = 0; i < _graph.Nodes.Count; i++)
        {
            MapNodeData data = _graph.Nodes[i];

            var go = new GameObject("节点_L" + (data.Layer + 1) + "_C" + (data.Column + 1), typeof(RectTransform));
            go.layer = nodeContainer.gameObject.layer;

            var rect = (RectTransform)go.transform;
            rect.SetParent(nodeContainer, false);
            rect.anchorMin = new Vector2(data.X, data.Y);
            rect.anchorMax = new Vector2(data.X, data.Y);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;

            float size = data.Type == MapNodeType.Boss ? adaptiveBossSize : adaptiveSize;
            rect.sizeDelta = new Vector2(size, size);

            var image = go.AddComponent<Image>();
            image.sprite = GetSprite(data.Type);
            image.preserveAspect = true;
            image.raycastTarget = true;

            var view = go.AddComponent<MapNodeView>();
            view.Initialize(data, HandleNodeClicked, currentMarkerSprite);

            _views[data.Id] = view;
        }

        Canvas.ForceUpdateCanvases();
    }

    private void CreateLines()
    {
        _lineGraphic = CreateLineGraphic("连线", lineColor, dotRadius, dotSpacing);
        _glowLineGraphic = CreateLineGraphic("高亮连线", glowLineColor, dotRadius * 1.6f, dotSpacing * 0.9f);

        var starts = new List<Vector2>();
        var ends = new List<Vector2>();

        RectTransform rect = (RectTransform)_lineGraphic.transform;
        for (int i = 0; i < _graph.Edges.Count; i++)
        {
            MapEdgeData edge = _graph.Edges[i];
            MapNodeView fromView;
            MapNodeView toView;
            if (!_views.TryGetValue(edge.FromId, out fromView)) continue;
            if (!_views.TryGetValue(edge.ToId, out toView)) continue;

            starts.Add(rect.InverseTransformPoint(fromView.RectTransform.position));
            ends.Add(rect.InverseTransformPoint(toView.RectTransform.position));
        }

        _lineGraphic.SetSegments(starts, ends);
        _glowLineGraphic.SetSegments(new List<Vector2>(), new List<Vector2>());
    }

    private DashedLineGraphic CreateLineGraphic(string objectName, Color tint, float radius, float spacing)
    {
        var lineGo = new GameObject(objectName, typeof(RectTransform));
        lineGo.layer = lineContainer.gameObject.layer;

        var rect = (RectTransform)lineGo.transform;
        rect.SetParent(lineContainer, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var graphic = lineGo.AddComponent<DashedLineGraphic>();
        graphic.raycastTarget = false;
        graphic.color = tint;
        graphic.DotRadius = radius;
        graphic.DotSpacing = spacing;
        return graphic;
    }

    /// <summary>只高亮角色所在节点前方、尚未走过的连线。</summary>
    private void RefreshGlowEdges()
    {
        if (_glowLineGraphic == null) return;

        var starts = new List<Vector2>();
        var ends = new List<Vector2>();

        MapNodeView fromView;
        if (_currentNode != null && _views.TryGetValue(_currentNode.Id, out fromView))
        {
            RectTransform rect = (RectTransform)_glowLineGraphic.transform;
            for (int i = 0; i < _graph.Edges.Count; i++)
            {
                MapEdgeData edge = _graph.Edges[i];
                if (edge.FromId != _currentNode.Id) continue;

                MapNodeView toView;
                if (!_views.TryGetValue(edge.ToId, out toView)) continue;
                if (toView.IsVisited) continue;

                starts.Add(rect.InverseTransformPoint(fromView.RectTransform.position));
                ends.Add(rect.InverseTransformPoint(toView.RectTransform.position));
            }
        }

        _glowLineGraphic.SetSegments(starts, ends);
    }

    private void HandleNodeClicked(MapNodeData node)
    {
        MapNodeView view;
        if (!_views.TryGetValue(node.Id, out view)) return;
        if (!view.IsUnlocked || view.IsVisited || view.IsCurrent) return;

        int expectedLayer = _currentNode == null ? 0 : _currentNode.Layer + 1;
        if (node.Layer != expectedLayer) return;
        if (_currentNode != null && !IsConnected(_currentNode.Id, node.Id)) return;

        _currentNode = node;
        BattleRunState.CurrentNodeId = node.Id;
        BattleRunState.CurrentLayer = node.Layer;
        if (!BattleRunState.VisitedNodeIds.Contains(node.Id))
        {
            BattleRunState.VisitedNodeIds.Add(node.Id);
        }

        if (node.Type == MapNodeType.Boss)
        {
            Debug.Log("[MapScreen] BossReached");
            if (BossReached != null) BossReached();
            return;
        }

        Debug.Log("[MapScreen] NodeEntered: 第 " + (node.Layer + 1) + " 层，类型 " + node.Type);
        if (NodeEntered != null) NodeEntered(node);
    }

    private bool IsConnected(int fromId, int toId)
    {
        for (int i = 0; i < _graph.Edges.Count; i++)
        {
            if (_graph.Edges[i].FromId == fromId && _graph.Edges[i].ToId == toId) return true;
        }
        return false;
    }

    private void RunSelfCheck()
    {
        var messages = new List<string>();
        bool ok = MapGenerator.Validate(_graph, messages);

        Debug.Log("[MapScreen] 自检 seed=" + _graph.Seed + " 结果=" + (ok ? "全部通过" : "存在失败项")
            + "\n" + string.Join("\n", messages.ToArray()));

        if (!ok)
        {
            Debug.LogError("[MapScreen] 地图规则校验未通过，请查看上方自检日志。");
        }
    }

    private Sprite GetSprite(MapNodeType type)
    {
        switch (type)
        {
            case MapNodeType.Shop: return shopSprite;
            case MapNodeType.Elite: return eliteSprite;
            case MapNodeType.Campfire: return campfireSprite;
            case MapNodeType.Boss: return bossSprite;
            default: return normalSprite;
        }
    }
}
