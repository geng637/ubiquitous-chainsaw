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

    [Header("钥鸦卡牌（9）")]
    public Sprite[] yayaCards;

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
    public static BattleCharacter Character = BattleCharacter.YaYa;
    public static int MaxHp = 72;
    public static int Hp = 72;
    public static int Coins = 99;

    public static BattleNodeType PendingNode = BattleNodeType.Normal;
    public static int MapSeed;
    public static int CurrentNodeId = -1;
    public static int CurrentLayer = -1;
    public static readonly List<int> VisitedNodeIds = new List<int>();

    public static void StartRun(BattleCharacter character)
    {
        HasRun = true;
        Character = character;
        MaxHp = CardDatabase.GetCharacterMaxHp(character);
        Hp = MaxHp;
        Coins = 99;
        MapSeed = 0;
        CurrentNodeId = -1;
        CurrentLayer = -1;
        VisitedNodeIds.Clear();
        PendingNode = BattleNodeType.Normal;
    }

    public static void EnsureRun()
    {
        if (!HasRun) StartRun(Character);
    }

    /// <summary>战斗结束后回写生命值。</summary>
    public static void ApplyBattleResult(int remainingHp)
    {
        if (!HasRun) return;
        Hp = Mathf.Clamp(remainingHp, 0, MaxHp);
    }
}
