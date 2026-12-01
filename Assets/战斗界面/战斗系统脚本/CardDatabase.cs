using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 卡牌与敌人的静态内容。卡面文字已经烘焙在图片里，这里只维护数值与结算参数。
/// 美术按固定顺序传入：缇亚 9 张、钥鸦 9 张，顺序见 Build 方法。
/// </summary>
public static class CardDatabase
{
    /// <summary>构建某个角色的初始卡组（9 张各 1 张 + 3 张重复 = 12 张）。</summary>
    public static List<CardDefinition> BuildDeck(BattleCharacter character, Sprite[] arts)
    {
        var list = new List<CardDefinition>();

        if (character == BattleCharacter.Tia)
        {
            list.Add(Make("tia_ranxin", "燃薪", "获得6防御。", 1, CardType.Skill, Art(arts, 0),
                new CardEffect { block = 6 }));
            list.Add(Make("tia_yuwen", "余温", "使用后获得1费。", 0, CardType.Skill, Art(arts, 1),
                new CardEffect { energy = 1 }));
            list.Add(Make("tia_jianxin", "剪芯", "失去5点生命。造成12伤害。", 1, CardType.Attack, Art(arts, 2),
                new CardEffect { loseHp = 5, damage = 12 }));
            list.Add(Make("tia_weiguang", "微光", "造成6伤害。施加2层虚弱。", 2, CardType.Attack, Art(arts, 3),
                new CardEffect { damage = 6, weak = 2 }));
            list.Add(Make("tia_muse", "暮色", "造成15伤害。获得7格挡。", 2, CardType.Attack, Art(arts, 4),
                new CardEffect { damage = 15, block = 7 }));
            list.Add(Make("tia_huozhong", "火种", "造成5伤害。施加1层灼烧。", 1, CardType.Attack, Art(arts, 5),
                new CardEffect { damage = 5, burn = 1 }));
            list.Add(Make("tia_fendeng", "焚灯", "造成10伤害；灼烧层数翻倍；奇数回合额外6伤害。", 2, CardType.Attack, Art(arts, 6),
                new CardEffect { damage = 10, doubleBurn = true, oddBonusDamage = true }));
            list.Add(Make("tia_poxiao", "破晓", "造成8伤害。奇数回合施加1层易伤。", 1, CardType.Attack, Art(arts, 7),
                new CardEffect { damage = 8, oddVulnerable = true }));
            list.Add(Make("tia_changming", "长明", "下回合获得3费。", 1, CardType.Skill, Art(arts, 8),
                new CardEffect { nextTurnEnergy = 3 }));

            // 3 张重复：燃薪、火种、破晓
            list.Add(list[0]);
            list.Add(list[5]);
            list.Add(list[7]);
        }
        else
        {
            list.Add(Make("yaya_kaisuo", "开锁专家", "获得格挡，本回合受伤-2；回复5点生命。", 1, CardType.Skill, Art(arts, 0),
                new CardEffect { block = 5, heal = 5, blockAndReduce = true }));
            list.Add(Make("yaya_tuomen", "拖门", "获得5格挡；下回合+1费。", 0, CardType.Skill, Art(arts, 1),
                new CardEffect { block = 5, nextTurnEnergy = 1 }));
            list.Add(Make("yaya_dangban", "挡板", "造成5伤害。获得5格挡。", 1, CardType.Attack, Art(arts, 2),
                new CardEffect { damage = 5, block = 5 }));
            list.Add(Make("yaya_huanshou", "换手", "将手牌两张牌替换为任选的两张牌。", 0, CardType.Skill, Art(arts, 3),
                new CardEffect { swapTwo = true }));
            list.Add(Make("yaya_zhenkong", "真空", "移除自身两种减益；所有敌人附加2层易伤。", 2, CardType.Skill, Art(arts, 4),
                new CardEffect { removeDebuffs = true, vulnerable = 2 }));
            list.Add(Make("yaya_tongxin", "铜心", "钥匙≥2：抽1张；钥匙≥4：抽2张。", 0, CardType.Skill, Art(arts, 5),
                new CardEffect { drawByKeys = true }));
            list.Add(Make("yaya_tongxiu", "铜锈", "接下来两回合伤害提升；下次攻击伤害翻倍。", 2, CardType.Skill, Art(arts, 6),
                new CardEffect { damageBuff = true }));
            list.Add(Make("yaya_jingmo", "静默", "获得8防御；钥匙数量大于4，+3防御。", 1, CardType.Skill, Art(arts, 7),
                new CardEffect { block = 8, blockByKeys = true }));
            list.Add(Make("yaya_chihen", "齿痕", "造成7伤害。施加1层易伤。", 1, CardType.Attack, Art(arts, 8),
                new CardEffect { damage = 7, vulnerable = 1 }));

            // 3 张重复：挡板、齿痕、静默
            list.Add(list[2]);
            list.Add(list[8]);
            list.Add(list[7]);
        }

        return list;
    }

    /// <summary>角色名与最大生命（与选人界面一致）。</summary>
    public static string GetCharacterName(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? "提灯人.缇亚" : "开锁人.钥鸦";
    }

    public static int GetCharacterMaxHp(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? 68 : 72;
    }

    /// <summary>创建敌人配置。</summary>
    public static EnemyConfig CreateEnemy(BattleNodeType nodeType, Sprite[] monsterArts)
    {
        switch (nodeType)
        {
            case BattleNodeType.Elite:
                return new EnemyConfig
                {
                    Name = "精英怪物",
                    MaxHp = 78,
                    MinDamage = 12,
                    MaxDamage = 18,
                    BlockPerTurn = 4,
                    StrengthGain = 2,
                    Art = Art(monsterArts, 1)
                };
            case BattleNodeType.Boss:
                return new EnemyConfig
                {
                    Name = "BOSS",
                    MaxHp = 120,
                    MinDamage = 16,
                    MaxDamage = 24,
                    BlockPerTurn = 6,
                    StrengthGain = 3,
                    Art = Art(monsterArts, 2)
                };
            default:
                return new EnemyConfig
                {
                    Name = "普通怪物",
                    MaxHp = 46,
                    MinDamage = 8,
                    MaxDamage = 12,
                    BlockPerTurn = 2,
                    StrengthGain = 1,
                    Art = Art(monsterArts, 0)
                };
        }
    }

    private static CardDefinition Make(string id, string name, string desc, int cost,
        CardType type, Sprite art, CardEffect effect)
    {
        return new CardDefinition
        {
            Id = id,
            DisplayName = name,
            Description = desc,
            Cost = cost,
            Type = type,
            Art = art,
            Effect = effect
        };
    }

    private static Sprite Art(Sprite[] arts, int index)
    {
        if (arts == null || index < 0 || index >= arts.Length) return null;
        return arts[index];
    }
}
