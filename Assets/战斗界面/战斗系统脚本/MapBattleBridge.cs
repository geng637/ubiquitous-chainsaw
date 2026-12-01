using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 地图界面与战斗场景的桥梁：监听 MapScreen 的节点事件，记录进度并进入战斗。
/// 普通/精英/BOSS 会进入 NormalStage；商店/篝火暂不进入战斗。
/// </summary>
[RequireComponent(typeof(MapScreen))]
public class MapBattleBridge : MonoBehaviour
{
    [Header("战斗场景名")]
    public string battleSceneName = "NormalStage";

    private MapScreen _mapScreen;

    private void Awake()
    {
        _mapScreen = GetComponent<MapScreen>();
    }

    private void OnEnable()
    {
        if (_mapScreen == null) _mapScreen = GetComponent<MapScreen>();
        if (_mapScreen == null) return;
        _mapScreen.NodeEntered += HandleNodeEntered;
        _mapScreen.BossReached += HandleBossReached;
    }

    private void OnDisable()
    {
        if (_mapScreen == null) return;
        _mapScreen.NodeEntered -= HandleNodeEntered;
        _mapScreen.BossReached -= HandleBossReached;
    }

    private void HandleNodeEntered(MapNodeData node)
    {
        BattleRunState.EnsureRun();
        BattleRunState.CurrentNodeId = node.Id;
        BattleRunState.CurrentLayer = node.Layer;
        if (!BattleRunState.VisitedNodeIds.Contains(node.Id))
        {
            BattleRunState.VisitedNodeIds.Add(node.Id);
        }

        if (node.Type == MapNodeType.Normal)
        {
            EnterBattle(BattleNodeType.Normal);
        }
        else if (node.Type == MapNodeType.Elite)
        {
            EnterBattle(BattleNodeType.Elite);
        }
        else
        {
            // 商店 / 篝火：本版本暂不进入战斗
            Debug.Log("[MapBattleBridge] " + node.Type + " 节点暂未实现，停留在地图。");
        }
    }

    private void HandleBossReached()
    {
        BattleRunState.EnsureRun();

        // BOSS 节点是独立的一层，记录为已到达
        if (!BattleRunState.VisitedNodeIds.Contains(MapGenerator.BossNodeId))
        {
            BattleRunState.VisitedNodeIds.Add(MapGenerator.BossNodeId);
        }
        BattleRunState.CurrentLayer = MapGenerator.BossLayer;

        EnterBattle(BattleNodeType.Boss);
    }

    private void EnterBattle(BattleNodeType nodeType)
    {
        BattleRunState.PendingNode = nodeType;
        Debug.Log("[MapBattleBridge] 进入战斗：" + nodeType + " → " + battleSceneName);
        SceneManager.LoadScene(battleSceneName);
    }
}
