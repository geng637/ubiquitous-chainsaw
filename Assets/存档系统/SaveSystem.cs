using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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
    public int version = 3;
    public long timestamp;
    public string account;

    public int character;
    public int maxHp;
    public int hp;
    public int coins;

    public bool inBattle;
    public int pendingNode;

    /// <summary>存档时所在的场景：在商店/营地存档时读档要回到该场景，而不是只回到地图。</summary>
    public string sceneName;

    public int mapSeed;
    public bool hasServerSeed;
    public string timeRunId;
    public long timeRunStartedAtMs;
    public string timeRunSeasonId;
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

    /// <summary>本局是否为无限模式：自动存档续玩的判定依据。</summary>
    public bool isEndless;

    /// <summary>无限模式当前是第几轮地图（首轮为 1）。</summary>
    public int loopCount = 1;

    /// <summary>无限模式累计排位积分（普通 +10 / 精英 +20 / BOSS +30，跨循环保留）。</summary>
    public int score;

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

    private static string AccountSaveDirectory
    {
        get { return Path.Combine(SaveDirectory, "accounts", AccountKey(CurrentAccount)); }
    }

    private static string FilePath(int slot)
    {
        return Path.Combine(AccountSaveDirectory, "slot_" + slot + ".json");
    }

    private static string LegacySlotPath(int slot)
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
        try { return Read(slot) != null; }
        catch { return false; }
    }

    /// <summary>读取槽位数据，不存在或损坏时返回 null。</summary>
    public static SaveSlotData Read(int slot)
    {
        if (!IsValidSlot(slot)) return null;

        try
        {
            string path = FilePath(slot);
            bool isLegacy = false;
            if (!File.Exists(path))
            {
                path = LegacySlotPath(slot);
                isLegacy = true;
            }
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
            if (!IsUsableBattleSnapshot(data.battle))
            {
                Debug.LogWarning("[SaveSystem] 存档位 " + slot + " 含有已结束或无效的战斗快照，已拒绝读取。");
                return null;
            }

            // 手动槽位也按账号隔离。旧版全局槽没有 account 字段或带旧账号时：
            // 只有当前账号可以读取/迁移旧全局槽，迁移后旧文件删除，其他账号不可见。
            if (!string.IsNullOrEmpty(data.account)
                && !string.Equals(data.account, CurrentAccount, StringComparison.Ordinal)) return null;
            data.account = CurrentAccount;
            if (isLegacy)
            {
                try
                {
                    if (!Directory.Exists(AccountSaveDirectory)) Directory.CreateDirectory(AccountSaveDirectory);
                    File.WriteAllText(FilePath(slot), JsonUtility.ToJson(data, true));
                    File.Delete(path);
                }
                catch (Exception migrateError)
                {
                    // 迁移失败也不能让其他账号继续读旧全局槽：旧文件已带有当前账号标记。
                    Debug.LogWarning("[SaveSystem] 迁移旧手动存档失败：" + migrateError.Message);
                    try { File.WriteAllText(path, JsonUtility.ToJson(data, true)); } catch { }
                }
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

        BattleScreen activeBattle = UnityEngine.Object.FindObjectOfType<BattleScreen>();
        if (activeBattle != null && activeBattle.Session != null && activeBattle.Session.BattleEnded)
        {
            Debug.LogWarning("[SaveSystem] 战斗已经结束，不能把结算后的战斗写入存档。");
            return false;
        }

        SaveSlotData data = BuildSaveData();
        if (data == null)
        {
            Debug.LogWarning("[SaveSystem] 组装存档数据失败，无法存档。");
            return false;
        }

        try
        {
            if (!Directory.Exists(AccountSaveDirectory)) Directory.CreateDirectory(AccountSaveDirectory);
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

    /// <summary>把当前运行时状态组装成一份存档数据（不写盘），供手动槽位与自动存档共用。</summary>
    private static SaveSlotData BuildSaveData()
    {
        if (!BattleRunState.HasRun) return null;

        var data = new SaveSlotData();
        data.timestamp = DateTime.UtcNow.Ticks;
        data.account = CurrentAccount;
        data.character = (int)BattleRunState.Character;
        data.maxHp = BattleRunState.MaxHp;
        data.hp = BattleRunState.Hp;
        data.coins = BattleRunState.Coins;
        data.mapSeed = BattleRunState.MapSeed;
        data.hasServerSeed = BattleRunState.HasServerSeed;
        data.timeRunId = BattleRunState.TimeRunId;
        data.timeRunStartedAtMs = BattleRunState.TimeRunStartedAtMs;
        data.timeRunSeasonId = BattleRunState.TimeRunSeasonId;
        data.currentNodeId = BattleRunState.CurrentNodeId;
        data.currentLayer = BattleRunState.CurrentLayer;
        data.pendingNode = (int)BattleRunState.PendingNode;
        data.sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        data.nodeCleared = BattleRunState.NodeCleared;
        data.nodeVisitId = BattleRunState.NodeVisitId;
        data.forgeUsedThisVisit = BattleRunState.ForgeUsedThisVisit;
        data.restUsedThisVisit = BattleRunState.RestUsedThisVisit;
        data.destroyUsedCount = BattleRunState.DestroyUsedCount;
        data.isEndless = BattleRunState.IsEndless;
        data.loopCount = BattleRunState.LoopCount;
        data.score = BattleRunState.Score;
        data.visitedNodeIds.AddRange(BattleRunState.VisitedNodeIds);

        // 战斗中保存时，BattleRunState.Hp 还是进场前的值，需要取当前战斗血量
        BattleScreen battle = UnityEngine.Object.FindObjectOfType<BattleScreen>();
        bool hasLiveBattle = battle != null && battle.Session != null && !battle.Session.BattleEnded;
        data.inBattle = hasLiveBattle;
        if (hasLiveBattle)
        {
            data.hp = battle.CurrentPlayerHp;
            BattleRunState.Hp = data.hp;

            // 记下整场战斗的进度（血量、回合、牌堆），读档后重进该节点可以接着打
            data.battle = battle.Session.CaptureSnapshot();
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

        return data;
    }

    /// <summary>读取槽位并把状态写回 BattleRunState，返回存档数据（失败为 null）。</summary>
    public static SaveSlotData Load(int slot)
    {
        SaveSlotData data = Read(slot);
        if (data == null) return null;

        RestoreFromData(data);

        Debug.Log("[SaveSystem] 已读取存档位 " + slot + "，角色 " + BattleRunState.Character
                  + "，待还原卡牌 " + PendingDeck.Count + " 张"
                  + "，本局商店已销毁 " + BattleRunState.DestroyUsedCount + " 次"
                  + "（存档版本 " + data.version + "）");
        return data;
    }

    /// <summary>把一份存档数据写回 BattleRunState，供槽位读档与自动存档续玩共用。</summary>
    private static void RestoreFromData(SaveSlotData data)
    {
        BattleRunState.HasRun = true;
        BattleRunState.Character = (BattleCharacter)data.character;
        BattleRunState.MaxHp = data.maxHp > 0
            ? data.maxHp
            : CardDatabase.GetCharacterMaxHp(BattleRunState.Character);
        BattleRunState.Hp = Mathf.Clamp(data.hp, 0, BattleRunState.MaxHp);
        BattleRunState.Coins = data.coins;
        BattleRunState.MapSeed = data.mapSeed;
        BattleRunState.HasServerSeed = data.hasServerSeed;
        BattleRunState.TimeRunId = data.timeRunId ?? string.Empty;
        BattleRunState.TimeRunStartedAtMs = data.timeRunStartedAtMs;
        BattleRunState.TimeRunSeasonId = data.timeRunSeasonId ?? string.Empty;
        BattleRunState.CurrentNodeId = data.currentNodeId;
        BattleRunState.CurrentLayer = data.currentLayer;
        BattleRunState.PendingNode = (BattleNodeType)data.pendingNode;
        BattleRunState.NodeCleared = data.nodeCleared;
        BattleRunState.NodeVisitId = data.nodeVisitId;
        BattleRunState.ForgeUsedThisVisit = data.forgeUsedThisVisit;
        BattleRunState.RestUsedThisVisit = data.restUsedThisVisit;
        BattleRunState.DestroyUsedCount = data.destroyUsedCount;
        BattleRunState.IsEndless = data.isEndless;
        BattleRunState.LoopCount = data.loopCount > 0 ? data.loopCount : 1;
        BattleRunState.Score = data.score;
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

        // 无限模式 BOSS 胜利时已立即写入“BOSS 已通过”的自动存档。
        // 这类存档读回后直接进入下一轮，避免停留在一张没有后续节点的已清 BOSS 地图。
        if (BattleRunState.IsEndless && BattleRunState.NodeCleared
            && BattleRunState.CurrentLayer == MapGenerator.BossLayer)
        {
            BattleRunState.ResetForEndlessLoop();
        }
    }

    /// <summary>可恢复的战斗快照必须双方都还存活；结束后的快照不能再次触发结算。</summary>
    private static bool IsUsableBattleSnapshot(BattleSnapshot snapshot)
    {
        // null = 不在战斗中，安全
        // 全0 = 战斗已结束，也安全（不能误判为无效存档）
        if (snapshot == null) return true;
        if (snapshot.playerHp == 0 && snapshot.enemyHp == 0) return true;
        // 非0 = 战斗中中断，需要双方都有血才算有效
        return snapshot.playerHp > 0 && snapshot.enemyHp > 0;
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
            string legacy = LegacySlotPath(slot);
            if (File.Exists(legacy))
            {
                bool ownedByCurrent = true;
                try
                {
                    SaveSlotData old = JsonUtility.FromJson<SaveSlotData>(File.ReadAllText(legacy));
                    if (old != null && !string.IsNullOrEmpty(old.account)
                        && !string.Equals(old.account, CurrentAccount, StringComparison.Ordinal)) ownedByCurrent = false;
                }
                catch { }
                if (ownedByCurrent) File.Delete(legacy);
            }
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

    // ===== 无限模式自动存档（按账号隔离，不占用手动槽位）=====

    // 与 UbiquitousChainsaw.LeaderboardScreen.LastAccountKey 保持一致；
    // 这里直接写字面量，避免存档层反向依赖排行榜所在的命名空间。
    private const string AccountPrefKey = "LastAccount";

    private static string CurrentAccount
    {
        get
        {
            string account = PlayerPrefs.GetString(AccountPrefKey, string.Empty);
            return string.IsNullOrEmpty(account) ? "default" : account;
        }
    }

    private static string AutoSavePath
    {
        get
        {
            return Path.Combine(SaveDirectory, "autosave_" + AccountKey(CurrentAccount) + ".json");
        }
    }

    /// <summary>旧版本直接用清洗后的用户名作文件名；保留它仅用于单向迁移已有玩家的自动存档。</summary>
    private static string LegacyAutoSavePath
    {
        get
        {
            string safe = SanitizeFileName(CurrentAccount);
            return Path.Combine(SaveDirectory, "autosave_" + safe + ".json");
        }
    }

    /// <summary>账号名可能只差大小写或非法字符；用完整 SHA-256 作键，避免 Windows 上落到同一文件。</summary>
    private static string AccountKey(string account)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(account));
            var builder = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++) builder.Append(hash[i].ToString("x2"));
            return builder.ToString();
        }
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }
        return sb.ToString();
    }

    /// <summary>当前登录账号是否存在未完成的无限模式自动存档。</summary>
    public static bool HasAutoSave()
    {
        try { return PeekAutoSave() != null; }
        catch { return false; }
    }

    /// <summary>
    /// 只读自动存档的元信息（不恢复运行时状态），用于主菜单显示「继续上次」提示。
    /// </summary>
    public static SaveSlotData PeekAutoSave()
    {
        try
        {
            string path = AutoSavePath;
            bool isLegacy = false;
            if (!File.Exists(path))
            {
                path = LegacyAutoSavePath;
                isLegacy = true;
            }
            if (!File.Exists(path)) return null;

            string json = File.ReadAllText(path);
            if (string.IsNullOrEmpty(json)) return null;

            SaveSlotData data = JsonUtility.FromJson<SaveSlotData>(json);
            if (data == null) return null;
            if (data.visitedNodeIds == null) data.visitedNodeIds = new List<int>();
            if (data.deck == null) data.deck = new List<SaveCardEntry>();
            if (!IsUsableBattleSnapshot(data.battle)) return null;
            if (!string.IsNullOrEmpty(data.account)
                && !string.Equals(data.account, CurrentAccount, StringComparison.Ordinal)) return null;

            // 旧版没有 account 字段且文件名可能碰撞；第一次被当前账号读取时迁移到哈希文件，
            // 之后即使出现仅大小写不同的另一账号也不会共用同一份进度。
            if (isLegacy)
            {
                data.account = CurrentAccount;
                try
                {
                    if (!Directory.Exists(SaveDirectory)) Directory.CreateDirectory(SaveDirectory);
                    File.WriteAllText(AutoSavePath, JsonUtility.ToJson(data, true));
                    File.Delete(path);
                }
                catch (Exception copyError)
                {
                    Debug.LogWarning("[SaveSystem] 迁移旧自动存档失败：" + copyError.Message);
                    // 写入失败也在旧文件里留下所有者，避免下一次被其它账号认领。
                    try { File.WriteAllText(path, JsonUtility.ToJson(data, true)); } catch { }
                }
            }
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 读取自动存档失败：" + e.Message);
            return null;
        }
    }

    /// <summary>
    /// 把当前进度写入当前账号的自动存档。仅无限模式有效；闯关模式调用直接返回 false。
    /// 手动槽位（slot_1..3）不受影响。
    /// </summary>
    public static bool AutoSave()
    {
        if (!BattleRunState.HasRun)
        {
            Debug.LogWarning("[SaveSystem] 当前没有进行中的冒险，跳过自动存档。");
            return false;
        }
        if (!BattleRunState.IsEndless) return false;

        SaveSlotData data = BuildSaveData();
        if (data == null) return false;

        try
        {
            if (!Directory.Exists(SaveDirectory)) Directory.CreateDirectory(SaveDirectory);
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(AutoSavePath, json);
            TryDeleteLegacyAutoSave();
            Debug.Log("[SaveSystem] 已写入自动存档：" + AutoSavePath
                      + "（第 " + (data.loopCount > 0 ? data.loopCount : 1) + " 轮，积分 " + data.score + "）");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveSystem] 写入自动存档失败：" + e.Message);
            return false;
        }
    }

    /// <summary>读取自动存档并恢复运行时状态，返回数据（失败为 null）。</summary>
    public static SaveSlotData LoadAutoSave()
    {
        SaveSlotData data = PeekAutoSave();
        if (data == null) return null;

        RestoreFromData(data);
        Debug.Log("[SaveSystem] 已读取自动存档：角色 " + BattleRunState.Character
                  + "，第 " + BattleRunState.LoopCount + " 轮，积分 " + BattleRunState.Score);
        return data;
    }

    /// <summary>删除当前账号的自动存档（本局结束 / 死亡放弃 / 开始新局时调用）。</summary>
    public static void DeleteAutoSave()
    {
        try
        {
            if (File.Exists(AutoSavePath)) File.Delete(AutoSavePath);
            TryDeleteLegacyAutoSave();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 删除自动存档失败：" + e.Message);
        }
    }

    /// <summary>只清理属于当前账号（或旧版无所有者）的旧文件名自动存档，不能误删另一个账号的。</summary>
    private static void TryDeleteLegacyAutoSave()
    {
        try
        {
            string legacy = LegacyAutoSavePath;
            if (!File.Exists(legacy)) return;
            SaveSlotData old = JsonUtility.FromJson<SaveSlotData>(File.ReadAllText(legacy));
            if (old != null && !string.IsNullOrEmpty(old.account)
                && !string.Equals(old.account, CurrentAccount, StringComparison.Ordinal)) return;
            File.Delete(legacy);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 清理旧自动存档失败：" + e.Message);
        }
    }
}
