using System.Collections.Generic;

/// <summary>
/// 五层随机地图生成器。与显示完全分离，只依赖 System.Random，
/// 相同 seed 一定生成相同地图。
/// </summary>
public static class MapGenerator
{
    public const int ContentLayerCount = 4;   // 4 个内容层
    public const int NodesPerLayer = 3;       // 内容层每层 3 个节点
    public const int TotalLayerCount = 5;     // 4 内容层 + 1 BOSS 层
    public const int BossLayer = 4;
    public const int BossNodeId = ContentLayerCount * NodesPerLayer; // 12

    // 横向布局：从下往上改为从左往右，第 5 个是 BOSS 层
    private static readonly float[] LayerX = { 0.17f, 0.335f, 0.50f, 0.665f, 0.83f };
    private static readonly float[] ColumnY = { 0.28f, 0.50f, 0.72f };

    /// <summary>生成地图。seed 相同结果相同。</summary>
    public static MapGraph Generate(int seed)
    {
        var rng = new System.Random(seed);
        var graph = new MapGraph { Seed = seed };

        for (int layer = 0; layer < ContentLayerCount; layer++)
        {
            for (int col = 0; col < NodesPerLayer; col++)
            {
                graph.Nodes.Add(new MapNodeData
                {
                    Id = layer * NodesPerLayer + col,
                    Layer = layer,
                    Column = col,
                    X = Clamp01(LayerX[layer] + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.012f),
                    Y = Clamp01(ColumnY[col] + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.018f)
                });
            }
        }

        graph.Nodes.Add(new MapNodeData
        {
            Id = BossNodeId,
            Layer = BossLayer,
            Column = 0,
            Type = MapNodeType.Boss,
            X = LayerX[BossLayer],
            Y = 0.5f
        });

        AssignTypes(graph, rng);
        BuildEdges(graph, rng);
        return graph;
    }

    /// <summary>校验所有地图规则，返回是否全部通过，并输出逐项结果。</summary>
    public static bool Validate(MapGraph graph, List<string> messages)
    {
        bool ok = true;
        if (graph == null)
        {
            messages.Add("生成失败：graph 为空");
            return false;
        }

        int[] layerCounts = new int[TotalLayerCount];
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            layerCounts[graph.Nodes[i].Layer]++;
        }

        bool countsOk = graph.Nodes.Count == 13
            && layerCounts[0] == 3 && layerCounts[1] == 3 && layerCounts[2] == 3
            && layerCounts[3] == 3 && layerCounts[4] == 1;
        AddResult(messages, ref ok, countsOk,
            "层级节点数 3/3/3/3/1（实际 " + string.Join("/", layerCounts) + "，" + graph.Nodes.Count + " 个节点）");

        bool pathTypesOk =
            GetType(graph, 1) == MapNodeType.Normal &&
            GetType(graph, 4) == MapNodeType.Shop &&
            GetType(graph, 7) == MapNodeType.Elite &&
            GetType(graph, 10) == MapNodeType.Campfire &&
            GetType(graph, BossNodeId) == MapNodeType.Boss;
        bool pathEdgesOk =
            HasEdge(graph, 1, 4) && HasEdge(graph, 4, 7) &&
            HasEdge(graph, 7, 10) && HasEdge(graph, 10, BossNodeId);
        AddResult(messages, ref ok, pathTypesOk && pathEdgesOk,
            "保底路线 普通→商店→精英→篝火→BOSS " + (pathTypesOk && pathEdgesOk ? "已连通" : "未连通"));

        int maxOut = 0;
        bool hasDeadEnd = false;
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            var node = graph.Nodes[i];
            if (node.Type == MapNodeType.Boss) continue;
            if (node.Outgoing.Count > maxOut) maxOut = node.Outgoing.Count;
            if (node.Outgoing.Count == 0) hasDeadEnd = true;
        }
        AddResult(messages, ref ok, maxOut <= 3, "每节点出边 <= 3（实际最大 " + maxOut + "）");
        AddResult(messages, ref ok, !hasDeadEnd, "无死路（非 BOSS 节点都有出边）");

        bool allReachBoss = true;
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            if (!CanReachBoss(graph, graph.Nodes[i].Id))
            {
                allReachBoss = false;
                break;
            }
        }
        AddResult(messages, ref ok, allReachBoss, "所有节点都能到达 BOSS");

        int normalCount = CountType(graph, MapNodeType.Normal);
        AddResult(messages, ref ok, normalCount >= 4, "普通节点数 >= 4（实际 " + normalCount + "）");

        bool layerOneClean = true;
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            var node = graph.Nodes[i];
            if (node.Layer == 0 &&
                (node.Type == MapNodeType.Elite || node.Type == MapNodeType.Campfire))
            {
                layerOneClean = false;
                break;
            }
        }
        AddResult(messages, ref ok, layerOneClean, "第 1 层没有精英/篝火");

        bool specialUnique = true;
        for (int layer = 0; layer < ContentLayerCount && specialUnique; layer++)
        {
            var used = new HashSet<MapNodeType>();
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                var node = graph.Nodes[i];
                if (node.Layer != layer || !IsSpecial(node.Type)) continue;
                if (!used.Add(node.Type)) specialUnique = false;
            }
        }
        AddResult(messages, ref ok, specialUnique, "同层特殊节点不重复");

        int bossInDegree = 0;
        for (int i = 0; i < graph.Edges.Count; i++)
        {
            if (graph.Edges[i].ToId == BossNodeId) bossInDegree++;
        }
        AddResult(messages, ref ok, bossInDegree == 3, "最后一层 3 个节点全部连向 BOSS（入度 " + bossInDegree + "）");

        messages.Add("类型统计：普通 " + CountType(graph, MapNodeType.Normal)
            + "，商店 " + CountType(graph, MapNodeType.Shop)
            + "，精英 " + CountType(graph, MapNodeType.Elite)
            + "，篝火 " + CountType(graph, MapNodeType.Campfire)
            + "，BOSS " + CountType(graph, MapNodeType.Boss)
            + "；连线 " + graph.Edges.Count + " 条");

        return ok;
    }

    private static void AssignTypes(MapGraph graph, System.Random rng)
    {
        // 保底中间列：普通→商店→精英→篝火
        var forced = new Dictionary<int, MapNodeType>
        {
            { 1, MapNodeType.Normal },
            { 4, MapNodeType.Shop },
            { 7, MapNodeType.Elite },
            { 10, MapNodeType.Campfire }
        };

        var usedSpecials = new Dictionary<int, HashSet<MapNodeType>>();
        for (int layer = 0; layer < ContentLayerCount; layer++)
        {
            usedSpecials[layer] = new HashSet<MapNodeType>();
        }

        foreach (var pair in forced)
        {
            var node = graph.GetNode(pair.Key);
            node.Type = pair.Value;
            AddSpecial(usedSpecials, node.Layer, node.Type);
        }

        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            var node = graph.Nodes[i];
            if (node.Type == MapNodeType.Boss || forced.ContainsKey(node.Id)) continue;

            var options = new List<MapNodeType>();
            options.Add(MapNodeType.Normal);
            if (node.Layer == 0)
            {
                // 第 1 层不出现精英/篝火
                if (!usedSpecials[node.Layer].Contains(MapNodeType.Shop)) options.Add(MapNodeType.Shop);
            }
            else
            {
                AddIfUnused(options, usedSpecials[node.Layer], MapNodeType.Shop);
                AddIfUnused(options, usedSpecials[node.Layer], MapNodeType.Elite);
                AddIfUnused(options, usedSpecials[node.Layer], MapNodeType.Campfire);
            }

            node.Type = options[rng.Next(options.Count)];
            AddSpecial(usedSpecials, node.Layer, node.Type);
        }

        // 保证全图至少 4 个普通节点
        int normalCount = CountType(graph, MapNodeType.Normal);
        for (int i = 0; i < graph.Nodes.Count && normalCount < 4; i++)
        {
            var node = graph.Nodes[i];
            if (node.Type == MapNodeType.Normal || node.Type == MapNodeType.Boss) continue;
            if (forced.ContainsKey(node.Id)) continue;
            node.Type = MapNodeType.Normal;
            normalCount++;
        }
    }

    private static void BuildEdges(MapGraph graph, System.Random rng)
    {
        // 保底中间列真实连线
        AddEdge(graph, 1, 4);
        AddEdge(graph, 4, 7);
        AddEdge(graph, 7, 10);
        AddEdge(graph, 10, BossNodeId);

        // 内容层节点向前连 1-2 条；同列优先、再相邻列，减少交叉
        for (int layer = 0; layer < ContentLayerCount - 1; layer++)
        {
            for (int col = 0; col < NodesPerLayer; col++)
            {
                var node = graph.GetNode(layer * NodesPerLayer + col);
                int want = 1 + (rng.Next(100) < 45 ? 1 : 0);
                var targetCols = GetTargetColumns(col, rng);
                for (int i = 0; i < targetCols.Count && node.Outgoing.Count < want; i++)
                {
                    int targetId = (layer + 1) * NodesPerLayer + targetCols[i];
                    AddEdge(graph, node.Id, targetId);
                }
            }
        }

        // 最后一层 3 个节点全部连向唯一 BOSS
        for (int col = 0; col < NodesPerLayer; col++)
        {
            AddEdge(graph, (ContentLayerCount - 1) * NodesPerLayer + col, BossNodeId);
        }
    }

    private static List<int> GetTargetColumns(int col, System.Random rng)
    {
        var result = new List<int> { col };
        bool leftFirst = rng.Next(2) == 0;
        if (leftFirst)
        {
            if (col > 0) result.Add(col - 1);
            if (col < NodesPerLayer - 1) result.Add(col + 1);
        }
        else
        {
            if (col < NodesPerLayer - 1) result.Add(col + 1);
            if (col > 0) result.Add(col - 1);
        }
        return result;
    }

    private static void AddEdge(MapGraph graph, int fromId, int toId)
    {
        if (fromId == toId) return;
        var from = graph.GetNode(fromId);
        if (from == null || from.Outgoing.Count >= 3) return;
        if (from.Outgoing.Contains(toId)) return;

        from.Outgoing.Add(toId);
        graph.Edges.Add(new MapEdgeData(fromId, toId));
    }

    private static bool CanReachBoss(MapGraph graph, int startId)
    {
        if (startId == BossNodeId) return true;

        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(startId);

        while (stack.Count > 0)
        {
            int id = stack.Pop();
            if (!visited.Add(id)) continue;
            var node = graph.GetNode(id);
            if (node == null) continue;
            for (int i = 0; i < node.Outgoing.Count; i++)
            {
                int next = node.Outgoing[i];
                if (next == BossNodeId) return true;
                stack.Push(next);
            }
        }
        return false;
    }

    private static bool HasEdge(MapGraph graph, int fromId, int toId)
    {
        for (int i = 0; i < graph.Edges.Count; i++)
        {
            if (graph.Edges[i].FromId == fromId && graph.Edges[i].ToId == toId) return true;
        }
        return false;
    }

    private static MapNodeType GetType(MapGraph graph, int id)
    {
        var node = graph.GetNode(id);
        return node == null ? MapNodeType.Normal : node.Type;
    }

    private static int CountType(MapGraph graph, MapNodeType type)
    {
        int count = 0;
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            if (graph.Nodes[i].Type == type) count++;
        }
        return count;
    }

    private static bool IsSpecial(MapNodeType type)
    {
        return type == MapNodeType.Shop || type == MapNodeType.Elite || type == MapNodeType.Campfire;
    }

    private static void AddSpecial(Dictionary<int, HashSet<MapNodeType>> used, int layer, MapNodeType type)
    {
        if (IsSpecial(type)) used[layer].Add(type);
    }

    private static void AddIfUnused(List<MapNodeType> options, HashSet<MapNodeType> used, MapNodeType type)
    {
        if (!used.Contains(type)) options.Add(type);
    }

    private static void AddResult(List<string> messages, ref bool ok, bool condition, string label)
    {
        ok = ok && condition;
        messages.Add((condition ? "[通过] " : "[失败] ") + label);
    }

    private static float Clamp01(float value)
    {
        if (value < 0f) return 0f;
        if (value > 1f) return 1f;
        return value;
    }
}
