using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>可选角色。女生=钥鸦，男生=缇亚。</summary>
public enum BattleCharacter
{
    YaYa = 0,   // 女生
    Tia = 1     // 男生
}

/// <summary>战斗关卡类型，对应地图上的普通/精英/BOSS 节点。</summary>
public enum BattleNodeType
{
    Normal = 0,
    Elite = 1,
    Boss = 2
}

/// <summary>卡牌类型。钥鸦的被动依赖该字段区分攻击牌与非攻击牌。</summary>
public enum CardType
{
    Attack = 0,
    Skill = 1,
    Power = 2
}

/// <summary>战斗中的状态类型。</summary>
public enum BattleStatus
{
    Vulnerable = 0, // 易伤：受到伤害 +50%，回合末层数 -1
    Weak = 1,       // 虚弱：造成伤害 -25%，回合末层数 -1
    Burn = 2        // 灼烧：敌人回合末受到 2×层数 伤害，随后层数 -1
}

/// <summary>单张卡牌的效果参数。0 表示无该效果，由 BattleSession 统一结算。</summary>
[Serializable]
public struct CardEffect
{
    public int damage;
    public int block;
    public int heal;
    public int loseHp;
    public int energy;
    public int nextTurnEnergy;
    public int draw;
    public int vulnerable;
    public int weak;
    public int burn;
    public int oddBonusDamage;       // 焚灯：奇数回合额外伤害
    public int highKeyDraw;          // 铜心：钥匙不少于 4 时抽牌数
    public int damageBuffAmount;     // 铜锈：两回合内增加的伤害
    public int swapDrawCount;        // 换手：弃两张后抽牌数
    public int blockByKeys;          // 静默：钥匙大于 4 时额外格挡

    public bool doubleBurn;          // 焚灯：目标灼烧层数翻倍
    public bool oddVulnerable;       // 破晓：奇数回合施加 1 层易伤
    public bool removeDebuffs;       // 真空：移除自身两种减益
    public bool drawByKeys;          // 铜心：按钥匙数量抽牌
    public bool damageBuff;          // 铜锈：接下来两回合伤害提升，下次攻击翻倍
    public bool swapTwo;             // 换手：任选两张手牌替换
    public bool blockAndReduce;      // 开锁专家：获得格挡并本回合受伤 -2
}

/// <summary>一张卡牌的静态定义。</summary>
public class CardDefinition
{
    public string Id;
    public string DisplayName;
    public string Description;
    public int Cost;
    public CardType Type;
    public Sprite Art;
    public Sprite BaseArt;
    public bool IsUpgraded;
    public CardEffect Effect;
}

/// <summary>牌库中的一张具体卡牌实例。</summary>
public class CardInstance
{
    public int Uid;
    public CardDefinition Def;

    public CardInstance(int uid, CardDefinition def)
    {
        Uid = uid;
        Def = def;
    }
}

/// <summary>战斗角色的运行时数据。</summary>
public class Combatant
{
    public string Name;
    public int MaxHp;
    public int Hp;
    public int Block;

    public readonly Dictionary<BattleStatus, int> Statuses = new Dictionary<BattleStatus, int>();

    public int GetStatus(BattleStatus status)
    {
        int value;
        return Statuses.TryGetValue(status, out value) ? value : 0;
    }

    public void AddStatus(BattleStatus status, int amount)
    {
        if (amount <= 0) return;
        Statuses[status] = GetStatus(status) + amount;
    }

    public void SetStatus(BattleStatus status, int amount)
    {
        if (amount <= 0) Statuses.Remove(status);
        else Statuses[status] = amount;
    }

    public void ClearStatus(BattleStatus status)
    {
        Statuses.Remove(status);
    }

    public bool IsDead
    {
        get { return Hp <= 0; }
    }

    /// <summary>结算伤害并扣除格挡，返回实际扣掉的生命值。</summary>
    public int TakeDamage(int rawDamage)
    {
        if (rawDamage <= 0) return 0;

        int absorbed = Mathf.Min(Block, rawDamage);
        Block -= absorbed;
        int toHp = rawDamage - absorbed;
        if (toHp <= 0) return 0;

        Hp = Mathf.Max(0, Hp - toHp);
        return toHp;
    }
}

/// <summary>敌人配置。</summary>
public class EnemyConfig
{
    public string Name;
    public int MaxHp;
    public int MinDamage;
    public int MaxDamage;
    public int BlockPerTurn;
    public int StrengthGain;
    public Sprite Art;
}
