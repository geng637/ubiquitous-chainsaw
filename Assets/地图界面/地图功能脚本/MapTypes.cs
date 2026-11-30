using System.Collections.Generic;

/// <summary>地图节点类型。仅包含普通/商店/精英/篝火/BOSS，没有宝箱与问号。</summary>
public enum MapNodeType
{
    Normal = 0,
    Shop = 1,
    Elite = 2,
    Campfire = 3,
    Boss = 4
}

/// <summary>地图节点的纯数据描述（不含任何 UnityEngine 依赖）。</summary>
public class MapNodeData
{
    public int Id;
    public int Layer;          // 0-3 为内容层，4 为 BOSS 层
    public int Column;         // 内容层 0-2，BOSS 层固定为 0
    public MapNodeType Type;
    public float X;            // 节点容器内的归一化坐标（0-1）
    public float Y;

    public readonly List<int> Outgoing = new List<int>();
}

/// <summary>一条有向连线。</summary>
public struct MapEdgeData
{
    public readonly int FromId;
    public readonly int ToId;

    public MapEdgeData(int fromId, int toId)
    {
        FromId = fromId;
        ToId = toId;
    }
}

/// <summary>地图生成结果。</summary>
public class MapGraph
{
    public int Seed;
    public readonly List<MapNodeData> Nodes = new List<MapNodeData>();
    public readonly List<MapEdgeData> Edges = new List<MapEdgeData>();

    public MapNodeData GetNode(int id)
    {
        for (int i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Id == id) return Nodes[i];
        }
        return null;
    }
}
