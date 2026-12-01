using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 地图界面的显示与交互入口：调用生成器、运行时创建节点、绘制虚线、
/// 做规则自检，并对外提供 NodeEntered / BossReached 事件。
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

    /// <summary>进入某个普通/商店/精英/篝火节点时触发。</summary>
    public event Action<MapNodeData> NodeEntered;

    /// <summary>到达 BOSS 时触发。</summary>
    public event Action BossReached;

    private MapGraph _graph;
    private readonly Dictionary<int, MapNodeView> _views = new Dictionary<int, MapNodeView>();
    private DashedLineGraphic _lineGraphic;
    private MapNodeData _currentNode;

    private void Start()
    {
        BuildMap();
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
        InitializeProgression();
        RestoreProgression();
    }

    /// <summary>从一局游戏的状态里恢复已走过的进度（战斗返回地图时使用）。</summary>
    private void RestoreProgression()
    {
        if (BattleRunState.CurrentNodeId < 0) return;

        foreach (var pair in _views)
        {
            bool visited = BattleRunState.VisitedNodeIds.Contains(pair.Key);
            pair.Value.SetVisited(visited);
            pair.Value.SetUnlocked(false);
        }

        MapNodeData current = _graph.GetNode(BattleRunState.CurrentNodeId);
        if (current == null) return;

        if (current.Type == MapNodeType.Boss)
        {
            _currentNode = null;
            return;
        }

        _currentNode = current;
        _views[current.Id].SetVisited(true);

        for (int i = 0; i < _graph.Edges.Count; i++)
        {
            if (_graph.Edges[i].FromId != current.Id) continue;
            MapNodeView nextView;
            if (_views.TryGetValue(_graph.Edges[i].ToId, out nextView))
            {
                nextView.SetUnlocked(true);
            }
        }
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

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            var view = go.AddComponent<MapNodeView>();
            view.Initialize(data, HandleNodeClicked);

            _views[data.Id] = view;
        }

        Canvas.ForceUpdateCanvases();
    }

    private void CreateLines()
    {
        var lineGo = new GameObject("连线", typeof(RectTransform));
        lineGo.layer = lineContainer.gameObject.layer;

        var rect = (RectTransform)lineGo.transform;
        rect.SetParent(lineContainer, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _lineGraphic = lineGo.AddComponent<DashedLineGraphic>();
        _lineGraphic.raycastTarget = false;
        _lineGraphic.color = lineColor;
        _lineGraphic.DotRadius = dotRadius;
        _lineGraphic.DotSpacing = dotSpacing;

        var starts = new List<Vector2>();
        var ends = new List<Vector2>();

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
    }

    private void InitializeProgression()
    {
        foreach (var pair in _views)
        {
            pair.Value.SetVisited(false);
            pair.Value.SetUnlocked(pair.Value.Node.Layer == 0);
        }
    }

    private void HandleNodeClicked(MapNodeData node)
    {
        int expectedLayer = _currentNode == null ? 0 : _currentNode.Layer + 1;
        if (node.Layer != expectedLayer) return;
        if (_currentNode != null && !IsConnected(_currentNode.Id, node.Id)) return;

        if (node.Type == MapNodeType.Boss)
        {
            _views[node.Id].SetVisited(true);
            BattleRunState.CurrentLayer = node.Layer;
            if (!BattleRunState.VisitedNodeIds.Contains(node.Id))
            {
                BattleRunState.VisitedNodeIds.Add(node.Id);
            }
            Debug.Log("[MapScreen] BossReached");
            if (BossReached != null) BossReached();
            return;
        }

        _currentNode = node;
        _views[node.Id].SetVisited(true);
        BattleRunState.CurrentNodeId = node.Id;
        BattleRunState.CurrentLayer = node.Layer;
        if (!BattleRunState.VisitedNodeIds.Contains(node.Id))
        {
            BattleRunState.VisitedNodeIds.Add(node.Id);
        }
        Debug.Log("[MapScreen] NodeEntered: 第 " + (node.Layer + 1) + " 层，类型 " + node.Type);
        if (NodeEntered != null) NodeEntered(node);

        // 同层未选中的节点保持锁定；只解锁与当前节点相连的下一层节点
        foreach (var pair in _views)
        {
            if (pair.Value.Node.Layer == node.Layer && pair.Key != node.Id)
            {
                pair.Value.SetUnlocked(false);
            }
        }
        for (int i = 0; i < _graph.Edges.Count; i++)
        {
            if (_graph.Edges[i].FromId != node.Id) continue;
            MapNodeView nextView;
            if (_views.TryGetValue(_graph.Edges[i].ToId, out nextView))
            {
                nextView.SetUnlocked(true);
            }
        }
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
