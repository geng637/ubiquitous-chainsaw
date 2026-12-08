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
    public int version = 1;
    public long timestamp;

    public int character;
    public int maxHp;
    public int hp;
    public int coins;

    public bool inBattle;
    public int pendingNode;

    public int mapSeed;
    public int currentNodeId = -1;
    public int currentLayer = -1;
    public List<int> visitedNodeIds = new List<int>();

    public List<SaveCardEntry> deck = new List<SaveCardEntry>();

    public bool forgeUsedThisVisit;
    public bool restUsedThisVisit;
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
        data.forgeUsedThisVisit = BattleRunState.ForgeUsedThisVisit;
        data.restUsedThisVisit = BattleRunState.RestUsedThisVisit;
        data.visitedNodeIds.AddRange(BattleRunState.VisitedNodeIds);

        // 战斗中保存时，BattleRunState.Hp 还是进场前的值，需要取当前战斗血量
        BattleScreen battle = UnityEngine.Object.FindObjectOfType<BattleScreen>();
        data.inBattle = battle != null;
        if (battle != null)
        {
            data.hp = battle.CurrentPlayerHp;
            BattleRunState.Hp = data.hp;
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
        BattleRunState.ForgeUsedThisVisit = data.forgeUsedThisVisit;
        BattleRunState.RestUsedThisVisit = data.restUsedThisVisit;
        BattleRunState.VisitedNodeIds.Clear();
        BattleRunState.VisitedNodeIds.AddRange(data.visitedNodeIds);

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
                  + "，待还原卡牌 " + PendingDeck.Count + " 张");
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
