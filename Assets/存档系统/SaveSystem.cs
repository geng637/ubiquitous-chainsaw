using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>存档中的一张卡：只记录卡牌 Id 与是否强化，读档时再按素材还原。</summary>
[Serializable]
public class SaveCardEntry
{
    public string id;
    public bool upgraded;
}

/// <summary>一个存档槽位的完整数据。所有字段都可由 JsonUtility 序列化。</summary>
[Serializable]
public class SaveSlotData
{
    public int version = 2;
    public long timestamp;

    public int character;
    public int maxHp;
    public int hp;
    public int coins;

    public bool inBattle;
    public int pendingNode;

    /// <summary>存档时所在的场景：在商店/营地存档时读档要回到该场景，而不是只回到地图。</summary>
    public string sceneName;

    public int mapSeed;
    public int currentNodeId = -1;
    public int currentLayer = -1;
    public List<int> visitedNodeIds = new List<int>();

    /// <summary>当前节点是否已通过。未通过时读档回到地图需要先重进该节点一次。</summary>
    public bool nodeCleared = true;

    /// <summary>最近一次进入的节点 Id，用于还原营地/商店的使用记录归属。</summary>
    public int nodeVisitId = -1;

    public List<SaveCardEntry> deck = new List<SaveCardEntry>();

    public bool forgeUsedThisVisit;
    public bool restUsedThisVisit;

    /// <summary>本局商店已使用的销毁次数，读档回到商店时要保持一致。</summary>
    public int destroyUsedCount;

    /// <summary>战斗中的快照；没有战斗进度时为 null。</summary>
    public BattleSnapshot battle;
}

/// <summary>快照中的一张牌：记录卡牌 Id、是否强化与实例 Uid，用于还原三个牌堆。</summary>
[Serializable]
public class SavedCardInstance
{
    public string id;
    public bool upgraded;
    public int uid;
}

/// <summary>
/// 一场战斗的完整进度快照：玩家/敌人的血量、格挡、状态、回合数、能量、意图与三个牌堆。
/// 存档或「放弃并返回地图」时保存，重进该节点时接着打。
/// </summary>
[Serializable]
public class BattleSnapshot
{
    public int nodeId = -1;
    public int nodeType;

    public int playerHp;
    public int playerMaxHp;
    public int playerBlock;
    public int playerVulnerable;
    public int playerWeak;
    public int playerBurn;

    public int enemyHp;
    public int enemyMaxHp;
    public int enemyBlock;
    public int enemyVulnerable;
    public int enemyWeak;
    public int enemyBurn;
    public int enemyStrength;

    public int turn;
    public int energy;
    public int maxEnergy;
    public int keys;
    public int damageBuffTurns;
    public bool doubleNextAttack;
    public int damageReduceThisTurn;
    public int nextTurnEnergyBank;
    public int damageBuffAmount;
    public int swapDrawCount;
    public int uidSeed;
    public int enemyTurnIndex;

    public int intentDamage;
    public bool intentIsAttack;
    public bool intentIsBuff;

    public bool selectionMode;
    public int selectionRemaining;

    /// <summary>这场战斗开始前的生命值，用于失败后「再来一次」。</summary>
    public int battleStartHp;

    public List<SavedCardInstance> hand = new List<SavedCardInstance>();
    public List<SavedCardInstance> drawPile = new List<SavedCardInstance>();
    public List<SavedCardInstance> discardPile = new List<SavedCardInstance>();
}

/// <summary>
/// 局内进度存读档。存档写在 Application.persistentDataPath/Saves 下，共 3 个槽位。
/// 读档时先把状态写回 BattleRunState，卡组则在下次拿到卡面素材时还原。
/// </summary>
public static class SaveSystem
{
    public const int SlotCount = 3;

    private static readonly List<SaveCardEntry> PendingDeck = new List<SaveCardEntry>();
    private static bool _hasPendingDeck;

    /// <summary>
    /// 待恢复的战斗快照：放弃战斗回到地图、或读档后回到地图时暂存，
    /// 再次进入该节点时由 BattleScreen 取走并接着打。
    /// </summary>
    public static BattleSnapshot PendingBattleSnapshot;

    public static void ClearPendingBattleSnapshot()
    {
        PendingBattleSnapshot = null;
    }

    /// <summary>
    /// 取走与当前节点匹配的战斗快照。节点不匹配时丢弃旧快照并返回 null。
    /// </summary>
    public static BattleSnapshot TakePendingBattleSnapshot(BattleNodeType nodeType, int nodeId)
    {
        BattleSnapshot snapshot = PendingBattleSnapshot;
        if (snapshot == null) return null;

        if (snapshot.nodeType != (int)nodeType || (nodeId >= 0 && snapshot.nodeId != nodeId))
        {
            PendingBattleSnapshot = null;
            return null;
        }

        PendingBattleSnapshot = null;
        return snapshot;
    }

    private static string SaveDirectory
    {
        get { return Path.Combine(Application.persistentDataPath, "Saves"); }
    }

    private static string FilePath(int slot)
    {
        return Path.Combine(SaveDirectory, "slot_" + slot + ".json");
    }

    public static bool IsValidSlot(int slot)
    {
        return slot >= 1 && slot <= SlotCount;
    }

    public static bool HasSave(int slot)
    {
        if (!IsValidSlot(slot)) return false;
        try { return File.Exists(FilePath(slot)); }
        catch { return false; }
    }

    /// <summary>读取槽位数据，不存在或损坏时返回 null。</summary>
    public static SaveSlotData Read(int slot)
    {
        if (!IsValidSlot(slot)) return null;

        try
        {
            string path = FilePath(slot);
            if (!File.Exists(path)) return null;

            string json = File.ReadAllText(path);
            if (string.IsNullOrEmpty(json)) return null;

            SaveSlotData data = JsonUtility.FromJson<SaveSlotData>(json);
            if (data == null) return null;

            if (data.visitedNodeIds == null) data.visitedNodeIds = new List<int>();
            if (data.deck == null) data.deck = new List<SaveCardEntry>();

            // 旧版存档没有节点通过与战斗快照信息，按「已通过、无快照」处理
            if (data.version < 2)
            {
                data.nodeCleared = true;
                data.nodeVisitId = -1;
                data.battle = null;
            }
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 读取存档位 " + slot + " 失败：" + e.Message);
            return null;
        }
    }

    /// <summary>把当前局内进度写入指定槽位。</summary>
    public static bool Write(int slot)
    {
        if (!IsValidSlot(slot)) return false;
        if (!BattleRunState.HasRun)
        {
            Debug.LogWarning("[SaveSystem] 当前没有进行中的冒险，无法存档。");
            return false;
        }

        var data = new SaveSlotData();
        data.timestamp = DateTime.UtcNow.Ticks;
        data.character = (int)BattleRunState.Character;
        data.maxHp = BattleRunState.MaxHp;
        data.hp = BattleRunState.Hp;
        data.coins = BattleRunState.Coins;
        data.mapSeed = BattleRunState.MapSeed;
        data.currentNodeId = BattleRunState.CurrentNodeId;
        data.currentLayer = BattleRunState.CurrentLayer;
        data.pendingNode = (int)BattleRunState.PendingNode;
        data.sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        data.nodeCleared = BattleRunState.NodeCleared;
        data.nodeVisitId = BattleRunState.NodeVisitId;
        data.forgeUsedThisVisit = BattleRunState.ForgeUsedThisVisit;
        data.restUsedThisVisit = BattleRunState.RestUsedThisVisit;
        data.destroyUsedCount = BattleRunState.DestroyUsedCount;
        data.visitedNodeIds.AddRange(BattleRunState.VisitedNodeIds);

        // 战斗中保存时，BattleRunState.Hp 还是进场前的值，需要取当前战斗血量
        BattleScreen battle = UnityEngine.Object.FindObjectOfType<BattleScreen>();
        data.inBattle = battle != null;
        if (battle != null)
        {
            data.hp = battle.CurrentPlayerHp;
            BattleRunState.Hp = data.hp;

            // 记下整场战斗的进度（血量、回合、牌堆），读档后重进该节点可以接着打
            if (battle.Session != null) data.battle = battle.Session.CaptureSnapshot();
        }
        else
        {
            // 放弃战斗回到地图后暂存的战斗进度也要一起写入
            data.battle = PendingBattleSnapshot;
        }

        if (BattleRunState.Deck.Count > 0)
        {
            for (int i = 0; i < BattleRunState.Deck.Count; i++)
            {
                CardDefinition card = BattleRunState.Deck[i];
                if (card == null) continue;
                data.deck.Add(new SaveCardEntry { id = card.Id, upgraded = card.IsUpgraded });
            }
        }
        else if (_hasPendingDeck)
        {
            // 读档后还没进过战斗/营地/商店，卡组仍是待还原状态
            for (int i = 0; i < PendingDeck.Count; i++)
            {
                data.deck.Add(new SaveCardEntry
                {
                    id = PendingDeck[i].id,
                    upgraded = PendingDeck[i].upgraded
                });
            }
        }

        try
        {
            if (!Directory.Exists(SaveDirectory)) Directory.CreateDirectory(SaveDirectory);
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(FilePath(slot), json);
            Debug.Log("[SaveSystem] 已保存到 " + FilePath(slot));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveSystem] 写入存档位 " + slot + " 失败：" + e.Message);
            return false;
        }
    }

    /// <summary>读取槽位并把状态写回 BattleRunState，返回存档数据（失败为 null）。</summary>
    public static SaveSlotData Load(int slot)
    {
        SaveSlotData data = Read(slot);
        if (data == null) return null;

        BattleRunState.HasRun = true;
        BattleRunState.Character = (BattleCharacter)data.character;
        BattleRunState.MaxHp = data.maxHp > 0
            ? data.maxHp
            : CardDatabase.GetCharacterMaxHp(BattleRunState.Character);
        BattleRunState.Hp = Mathf.Clamp(data.hp, 0, BattleRunState.MaxHp);
        BattleRunState.Coins = data.coins;
        BattleRunState.MapSeed = data.mapSeed;
        BattleRunState.CurrentNodeId = data.currentNodeId;
        BattleRunState.CurrentLayer = data.currentLayer;
        BattleRunState.PendingNode = (BattleNodeType)data.pendingNode;
        BattleRunState.NodeCleared = data.nodeCleared;
        BattleRunState.NodeVisitId = data.nodeVisitId;
        BattleRunState.ForgeUsedThisVisit = data.forgeUsedThisVisit;
        BattleRunState.RestUsedThisVisit = data.restUsedThisVisit;
        BattleRunState.DestroyUsedCount = data.destroyUsedCount;
        BattleRunState.VisitedNodeIds.Clear();
        BattleRunState.VisitedNodeIds.AddRange(data.visitedNodeIds);

        // 读档后回到地图；若存档时正在战斗中，重进当前节点时用这份快照接着打
        PendingBattleSnapshot = data.battle;

        BattleRunState.Deck.Clear();
        PendingDeck.Clear();
        for (int i = 0; i < data.deck.Count; i++)
        {
            SaveCardEntry entry = data.deck[i];
            if (entry == null || string.IsNullOrEmpty(entry.id)) continue;
            PendingDeck.Add(new SaveCardEntry { id = entry.id, upgraded = entry.upgraded });
        }
        _hasPendingDeck = PendingDeck.Count > 0;

        Debug.Log("[SaveSystem] 已读取存档位 " + slot + "，角色 " + BattleRunState.Character
                  + "，待还原卡牌 " + PendingDeck.Count + " 张"
                  + "，本局商店已销毁 " + BattleRunState.DestroyUsedCount + " 次"
                  + "（存档版本 " + data.version + "）");
        return data;
    }

    /// <summary>放弃读档留下的待还原卡组（开始新的一局时调用）。</summary>
    public static void ClearPendingDeck()
    {
        PendingDeck.Clear();
        _hasPendingDeck = false;
    }

    public static void Delete(int slot)
    {
        if (!IsValidSlot(slot)) return;
        try
        {
            string path = FilePath(slot);
            if (File.Exists(path)) File.Delete(path);
            Debug.Log("[SaveSystem] 已删除存档位 " + slot);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 删除存档位 " + slot + " 失败：" + e.Message);
        }
    }

    /// <summary>
    /// 读档后的卡组还原：首次拿到卡面素材时调用。
    /// 返回 true 表示存在待还原卡组，输出已经按存档重建完成。
    /// </summary>
    public static bool TryConsumePendingDeck(BattleCharacter character, Sprite[] baseArts,
        Sprite[] upgradedArts, List<CardDefinition> output)
    {
        if (!_hasPendingDeck) return false;
        _hasPendingDeck = false;

        // 用全部 9 张卡建立映射，否则存档里的奖励卡（非起始卡）会被丢掉
        List<CardDefinition> bases = CardDatabase.BuildAllCards(character, baseArts);
        var byId = new Dictionary<string, CardDefinition>();
        for (int i = 0; i < bases.Count; i++)
        {
            CardDefinition card = bases[i];
            if (card != null && !byId.ContainsKey(card.Id)) byId[card.Id] = card;
        }

        for (int i = 0; i < PendingDeck.Count; i++)
        {
            SaveCardEntry entry = PendingDeck[i];
            CardDefinition baseCard;
            if (entry == null || !byId.TryGetValue(entry.id, out baseCard) || baseCard == null) continue;

            if (!entry.upgraded)
            {
                output.Add(baseCard);
                continue;
            }

            int index = CardDatabase.GetCardIndex(entry.id);
            Sprite upgradedArt = (upgradedArts != null && index >= 0 && index < upgradedArts.Length)
                ? upgradedArts[index]
                : null;
            if (upgradedArt == null) upgradedArt = baseCard.Art;
            output.Add(CardDatabase.CreateUpgraded(baseCard, upgradedArt));
        }

        PendingDeck.Clear();
        Debug.Log("[SaveSystem] 存档卡组已还原，共 " + output.Count + " 张。");
        return true;
    }

    public static string FormatTime(long ticks)
    {
        try
        {
            return new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return "未知时间";
        }
    }

    public static string DescribeLayer(SaveSlotData data)
    {
        if (data == null) return "—";
        return data.currentLayer < 0 ? "尚未出发" : ("第 " + (data.currentLayer + 1) + " 层");
    }
}
