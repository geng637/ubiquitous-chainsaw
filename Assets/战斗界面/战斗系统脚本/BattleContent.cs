using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗素材库。挂在战斗场景的战斗控制器上，由场景构建脚本一次性填入所有 Sprite。
/// 数组顺序：
/// Tia 卡牌：燃薪/余温/剪芯/微光/暮色/火种/焚灯/破晓/长明
/// YaYa 卡牌：开锁专家/拖门/挡板/换手/真空/铜心/铜锈/静默/齿痕
/// 怪物：普通/精英/BOSS
/// 背景：普通/精英/BOSS
/// </summary>
public class BattleContent : MonoBehaviour
{
    [Header("角色战斗立绘")]
    public Sprite tiaBattleArt;
    public Sprite yayaBattleArt;

    [Header("缇亚卡牌（9）")]
    public Sprite[] tiaCards;

    [Header("缇亚强化卡牌（9）")]
    public Sprite[] tiaUpgradedCards;

    [Header("钥鸦卡牌（9）")]
    public Sprite[] yayaCards;

    [Header("钥鸦强化卡牌（9）")]
    public Sprite[] yayaUpgradedCards;

    [Header("怪物（普通/精英/BOSS）")]
    public Sprite[] monsterArts;

    [Header("背景（普通/精英/BOSS）")]
    public Sprite[] backgrounds;

    [Header("图标")]
    public Sprite energyIcon;
    public Sprite coinIcon;
    public Sprite attackIcon;
    public Sprite defendIcon;
    public Sprite vulnerableIcon;
    public Sprite weakIcon;
    public Sprite burnIcon;
    public Sprite drawPileIcon;
    public Sprite discardPileIcon;
    public Sprite deckIcon;
    public Sprite settingsIcon;
    public Sprite hpIcon;

    public Sprite GetCharacterArt(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? tiaBattleArt : yayaBattleArt;
    }

    public Sprite[] GetCards(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? tiaCards : yayaCards;
    }

    public Sprite[] GetUpgradedCards(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? tiaUpgradedCards : yayaUpgradedCards;
    }

    public Sprite GetBackground(BattleNodeType nodeType)
    {
        int index = (int)nodeType;
        if (backgrounds == null || index >= backgrounds.Length) return null;
        return backgrounds[index];
    }

    public Sprite GetMonster(BattleNodeType nodeType)
    {
        int index = (int)nodeType;
        if (monsterArts == null || index >= monsterArts.Length) return null;
        return monsterArts[index];
    }

    public Sprite GetStatusIcon(BattleStatus status)
    {
        switch (status)
        {
            case BattleStatus.Vulnerable: return vulnerableIcon;
            case BattleStatus.Weak: return weakIcon;
            case BattleStatus.Burn: return burnIcon;
            default: return null;
        }
    }
}

/// <summary>
/// 一局游戏（选人后到通关）的运行状态。静态保存在本次运行内，跨场景保留。
/// 进入战斗时读取所选角色与关卡类型；战斗结束后回写生命值。
/// </summary>
public static class BattleRunState
{
    public static bool HasRun;

    /// <summary>当前是否处于双人合作 PVE 战斗（缇亚 + 钥鸦 vs 1 怪物）。
    /// 由联机房间/双人 PVE 入口置位，单人闯关/无限模式开始时清零。</summary>
    public static bool CoopMode;
    /// <summary>联机双人房间的房间号，用于选人互斥与状态轮询。</summary>
    public static string CoopRoomId = string.Empty;

    /// <summary>本局是否为无限模式：击败 BOSS 后不结束，而是重置地图继续下一轮，直到玩家主动返回。</summary>
    public static bool IsEndless;

    /// <summary>当前是第几轮地图（首轮为 1），仅无限模式下每击败一次 BOSS 进入下一轮时 +1。</summary>
    public static int LoopCount = 1;

    /// <summary>本局累计排位积分（仅无限模式）：普通怪 +10、精英 +20、BOSS +30，跨循环保留。</summary>
    public static int Score;

    public static BattleCharacter Character = BattleCharacter.YaYa;
    public static int MaxHp = 72;
    public static int Hp = 72;
    public static int Coins = 99;
    public static readonly List<CardDefinition> Deck = new List<CardDefinition>();

    /// <summary>本次进入营地是否已经使用过强化机会（每次营地重置）。</summary>
    public static bool ForgeUsedThisVisit;

    /// <summary>本次进入营地是否已经使用过休息机会（休息与锻造二选一，每次营地重置）。</summary>
    public static bool RestUsedThisVisit;

    /// <summary>本局在商店销毁卡牌的次数，最多 3 次，价格逐次递增。</summary>
    public static int DestroyUsedCount;

    public static BattleNodeType PendingNode = BattleNodeType.Normal;
    public static int MapSeed;
    /// <summary>MapSeed 是否来自服务器开局响应；服务器 seed 可以是 0，不能继续只用 0 作空值判断。</summary>
    public static bool HasServerSeed;
    /// <summary>闯关模式在 demo1 服务端登记的计时局标识；为空表示当前局不上传用时榜。</summary>
    public static string TimeRunId = string.Empty;
    public static long TimeRunStartedAtMs;
    public static string TimeRunSeasonId = string.Empty;
    public static int CurrentNodeId = -1;
    public static int CurrentLayer = -1;

    /// <summary>
    /// 当前节点是否已经通过。为 false 时角色仍停在该节点上：
    /// 地图上只有它可再次进入，下一个节点不会解锁，高亮的是「上一个节点→当前节点」的连线。
    /// </summary>
    public static bool NodeCleared = true;

    /// <summary>最近一次进入的节点 Id，用来判断营地/商店的使用记录是否属于当前节点。</summary>
    public static int NodeVisitId = -1;

    public static readonly List<int> VisitedNodeIds = new List<int>();

    public static void StartRun(BattleCharacter character)
    {
        // 开始新局：放弃上一局（含无限模式自动存档）的续玩记录，避免新旧进度混淆
        SaveSystem.DeleteAutoSave();

        CoopMode = false;
        CoopRoomId = string.Empty;
        HasRun = true;
        LoopCount = 1;
        Score = 0;
        Character = character;
        MaxHp = CardDatabase.GetCharacterMaxHp(character);
        Hp = MaxHp;
        Coins = 99;
        Deck.Clear();
        SaveSystem.ClearPendingDeck();
        ForgeUsedThisVisit = false;
        RestUsedThisVisit = false;
        DestroyUsedCount = 0;
        MapSeed = 0;
        HasServerSeed = false;
        TimeRunId = string.Empty;
        TimeRunStartedAtMs = 0;
        TimeRunSeasonId = string.Empty;
        CurrentNodeId = -1;
        CurrentLayer = -1;
        NodeCleared = true;
        NodeVisitId = -1;
        VisitedNodeIds.Clear();
        PendingNode = BattleNodeType.Normal;
        SaveSystem.ClearPendingBattleSnapshot();
    }

    public static void EnsureRun()
    {
        if (!HasRun) StartRun(Character);
    }

    /// <summary>首次获得卡牌素材时建立整局卡组，之后跨场景沿用同一组卡牌。</summary>
    /// <param name="upgradedArts">强化卡面；为空时强化卡回退使用基础卡面。</param>
    public static void EnsureDeck(Sprite[] cardArts, Sprite[] upgradedArts = null)
    {
        EnsureRun();

        if (Deck.Count == 0)
        {
            var restored = new List<CardDefinition>();
            if (SaveSystem.TryConsumePendingDeck(Character, cardArts, upgradedArts, restored))
            {
                Deck.AddRange(restored);
                return;
            }

            Deck.AddRange(CardDatabase.BuildDeck(Character, cardArts));
            return;
        }

        // 卡组可能是商店用临时图标提前建立的，进入战斗/营地后补成正式卡面
        FillMissingArts(cardArts);
    }

    /// <summary>把卡组里缺失的卡面补上，避免商店建立的牌组在战斗里没有图。</summary>
    private static void FillMissingArts(Sprite[] cardArts)
    {
        if (cardArts == null || cardArts.Length == 0) return;

        List<CardDefinition> all = CardDatabase.BuildAllCards(Character, cardArts);
        for (int i = 0; i < Deck.Count; i++)
        {
            CardDefinition card = Deck[i];
            if (card == null || card.Art != null) continue;

            CardDefinition source = all.Find(c => c != null && c.Id == card.Id);
            if (source != null) card.Art = source.Art;
        }
    }

    /// <summary>战斗结束后回写生命值。</summary>
    public static void ApplyBattleResult(int remainingHp)
    {
        if (!HasRun) return;
        Hp = Mathf.Clamp(remainingHp, 0, MaxHp);
    }

    /// <summary>
    /// 无限模式击败 BOSS 后调用：保留角色 / 金币 / 牌组，生命回满，仅重置地图进度，
    /// 让 MapScreen 用新随机种子生成下一张地图，实现关卡循环。同一轮内的战斗仍继承剩余血量。
    /// </summary>
    public static void ResetForEndlessLoop()
    {
        LoopCount++;
        Hp = MaxHp;                  // 进入下一轮：血量回满
        MapSeed = 0;                 // 置 0 后 MapScreen 会用随机种子生成新地图
        HasServerSeed = false;
        TimeRunId = string.Empty;
        TimeRunStartedAtMs = 0;
        TimeRunSeasonId = string.Empty;
        CurrentNodeId = -1;
        CurrentLayer = -1;
        NodeCleared = true;
        NodeVisitId = -1;
        VisitedNodeIds.Clear();
        PendingNode = BattleNodeType.Normal;
        ForgeUsedThisVisit = false;
        RestUsedThisVisit = false;
        SaveSystem.ClearPendingBattleSnapshot();
    }
}
