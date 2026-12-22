using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 地图界面与战斗场景的桥梁：监听 MapScreen 的节点事件，记录进度并进入对应场景。
/// 普通/精英/BOSS 进入 NormalStage；篝火进入营地界面；商店进入 ShopScreen。
/// </summary>
[RequireComponent(typeof(MapScreen))]
public class MapBattleBridge : MonoBehaviour
{
    [Header("战斗场景名")]
    public string battleSceneName = "NormalStage";

    [Header("营地场景名")]
    public string campSceneName = "Camp";

    [Header("商店场景名")]
    public string shopSceneName = "ShopScreen";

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

        // 进入新节点时重置营地/商店的本次使用记录；重进同一节点则保留（不能再回血/强化）
        if (BattleRunState.NodeVisitId != node.Id)
        {
            BattleRunState.NodeVisitId = node.Id;
            BattleRunState.ForgeUsedThisVisit = false;
            BattleRunState.RestUsedThisVisit = false;
        }

        BattleRunState.CurrentNodeId = node.Id;
        BattleRunState.CurrentLayer = node.Layer;
        BattleRunState.NodeCleared = false;
        if (!BattleRunState.VisitedNodeIds.Contains(node.Id))
        {
            BattleRunState.VisitedNodeIds.Add(node.Id);
        }

        // 无限模式：进入节点即记录到自动存档；若在战斗/商店/营地中异常退出，
        // 可从这里重新进入该节点，而不是回滚到上一个地图节点。
        SaveSystem.AutoSave();

        if (node.Type == MapNodeType.Normal)
        {
            EnterBattle(BattleNodeType.Normal);
        }
        else if (node.Type == MapNodeType.Elite)
        {
            EnterBattle(BattleNodeType.Elite);
        }
        else if (node.Type == MapNodeType.Campfire)
        {
            EnterCamp();
        }
        else if (node.Type == MapNodeType.Shop)
        {
            EnterShop();
        }
        else
        {
            Debug.Log("[MapBattleBridge] " + node.Type + " 节点暂未实现，停留在地图。");
        }
    }

    private void HandleBossReached()
    {
        BattleRunState.EnsureRun();

        // BOSS 节点是独立的一层，记录为已到达并成为当前节点（未通过时仍可重进）
        if (!BattleRunState.VisitedNodeIds.Contains(MapGenerator.BossNodeId))
        {
            BattleRunState.VisitedNodeIds.Add(MapGenerator.BossNodeId);
        }
        BattleRunState.NodeVisitId = MapGenerator.BossNodeId;
        BattleRunState.CurrentNodeId = MapGenerator.BossNodeId;
        BattleRunState.CurrentLayer = MapGenerator.BossLayer;
        BattleRunState.NodeCleared = false;

        SaveSystem.AutoSave();
        EnterBattle(BattleNodeType.Boss);
    }

    private void EnterBattle(BattleNodeType nodeType)
    {
        BattleRunState.PendingNode = nodeType;
        Debug.Log("[MapBattleBridge] 进入战斗：" + nodeType + " → " + battleSceneName);
        SceneManager.LoadScene(battleSceneName);
    }

    private void EnterCamp()
    {
        if (!Application.CanStreamedLevelBeLoaded(campSceneName))
        {
            Debug.LogError("[MapBattleBridge] 营地场景 \"" + campSceneName + "\" 未加入 Build Settings，无法跳转。");
            return;
        }

        Debug.Log("[MapBattleBridge] 进入营地：" + campSceneName);
        SceneManager.LoadScene(campSceneName);
    }

    private void EnterShop()
    {
        if (!Application.CanStreamedLevelBeLoaded(shopSceneName))
        {
            Debug.LogError("[MapBattleBridge] 商店场景 \"" + shopSceneName + "\" 未加入 Build Settings，无法跳转。");
            return;
        }

        Debug.Log("[MapBattleBridge] 进入商店：" + shopSceneName);
        SceneManager.LoadScene(shopSceneName);
    }
}
