using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 卡牌与敌人的静态内容。卡面文字已经烘焙在图片里，这里只维护数值与结算参数。
/// 美术按固定顺序传入：缇亚 9 张、钥鸦 9 张，顺序见 Build 方法。
/// </summary>
public static class CardDatabase
{
    /// <summary>某个角色的全部 9 张卡定义。</summary>
    public static List<CardDefinition> BuildAllCards(BattleCharacter character, Sprite[] arts)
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
                new CardEffect { damage = 10, doubleBurn = true, oddBonusDamage = 6 }));
            list.Add(Make("tia_poxiao", "破晓", "造成8伤害。奇数回合施加1层易伤。", 1, CardType.Attack, Art(arts, 7),
                new CardEffect { damage = 8, oddVulnerable = true }));
            list.Add(Make("tia_changming", "长明", "下回合获得3费。", 1, CardType.Skill, Art(arts, 8),
                new CardEffect { nextTurnEnergy = 3 }));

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
                new CardEffect { swapTwo = true, swapDrawCount = 2 }));
            list.Add(Make("yaya_zhenkong", "真空", "移除自身两种减益；所有敌人附加2层易伤。", 2, CardType.Skill, Art(arts, 4),
                new CardEffect { removeDebuffs = true, vulnerable = 2 }));
            list.Add(Make("yaya_tongxin", "铜心", "钥匙≥2：抽1张；钥匙≥4：抽2张。", 0, CardType.Skill, Art(arts, 5),
                new CardEffect { drawByKeys = true, highKeyDraw = 2 }));
            list.Add(Make("yaya_tongxiu", "铜锈", "接下来两回合伤害提升；下次攻击伤害翻倍。", 2, CardType.Skill, Art(arts, 6),
                new CardEffect { damageBuff = true, damageBuffAmount = 2 }));
            list.Add(Make("yaya_jingmo", "静默", "获得8防御；钥匙数量大于4，+3防御。", 1, CardType.Skill, Art(arts, 7),
                new CardEffect { block = 8, blockByKeys = 3 }));
            list.Add(Make("yaya_chihen", "齿痕", "造成7伤害。施加1层易伤。", 1, CardType.Attack, Art(arts, 8),
                new CardEffect { damage = 7, vulnerable = 1 }));

        }

        return list;
    }

    /// <summary>起始卡组：缇亚 长明1/破晓3/微光2/燃薪4；钥鸦 齿痕3/铜锈1/挡板4/铜心2。</summary>
    public static List<CardDefinition> BuildDeck(BattleCharacter character, Sprite[] arts)
    {
        List<CardDefinition> all = BuildAllCards(character, arts);
        var list = new List<CardDefinition>();

        if (character == BattleCharacter.Tia)
        {
            AddCopies(list, all, "tia_changming", 1);
            AddCopies(list, all, "tia_poxiao", 3);
            AddCopies(list, all, "tia_weiguang", 2);
            AddCopies(list, all, "tia_ranxin", 4);
        }
        else
        {
            AddCopies(list, all, "yaya_chihen", 3);
            AddCopies(list, all, "yaya_tongxiu", 1);
            AddCopies(list, all, "yaya_dangban", 4);
            AddCopies(list, all, "yaya_tongxin", 2);
        }

        return list;
    }

    /// <summary>该角色剩下的 5 张卡，作为普通/精英/BOSS 关卡的战斗奖励池。</summary>
    public static List<CardDefinition> BuildRewardPool(BattleCharacter character, Sprite[] arts)
    {
        List<CardDefinition> all = BuildAllCards(character, arts);
        var pool = new List<CardDefinition>();

        for (int i = 0; i < all.Count; i++)
        {
            string id = all[i].Id;
            bool starter = character == BattleCharacter.Tia
                ? (id == "tia_changming" || id == "tia_poxiao" || id == "tia_weiguang" || id == "tia_ranxin")
                : (id == "yaya_chihen" || id == "yaya_tongxiu" || id == "yaya_dangban" || id == "yaya_tongxin");
            if (!starter) pool.Add(all[i]);
        }

        return pool;
    }

    private static void AddCopies(List<CardDefinition> target, List<CardDefinition> all, string id, int count)
    {
        CardDefinition card = all.Find(c => c != null && c.Id == id);
        if (card == null) return;
        for (int i = 0; i < count; i++) target.Add(card);
    }

    /// <summary>按强化卡图生成一张独立的强化卡牌，不影响卡组中的其他重复牌。</summary>
    public static CardDefinition CreateUpgraded(CardDefinition card, Sprite upgradedArt)
    {
        if (card == null || card.IsUpgraded) return card;

        CardEffect effect = card.Effect;
        string description = card.Description;

        switch (card.Id)
        {
            case "tia_ranxin":
                effect.block = 8;
                description = "获得8格挡。";
                break;
            case "tia_yuwen":
                effect.draw = 1;
                description = "使用后获得1费。抽1张牌。";
                break;
            case "tia_jianxin":
                effect.damage = 16;
                description = "失去5点生命。造成16伤害。";
                break;
            case "tia_weiguang":
                effect.damage = 8;
                effect.weak = 3;
                description = "造成8伤害。施加3层虚弱。";
                break;
            case "tia_muse":
                effect.damage = 20;
                effect.block = 9;
                description = "造成20伤害。获得9格挡。";
                break;
            case "tia_huozhong":
                effect.damage = 7;
                description = "造成7伤害。施加1层灼烧。";
                break;
            case "tia_fendeng":
                effect.damage = 13;
                effect.oddBonusDamage = 8;
                description = "造成13伤害；灼烧层数翻倍；奇数回合额外8伤害。";
                break;
            case "tia_poxiao":
                effect.damage = 11;
                description = "造成11伤害。奇数回合施加1层易伤。";
                break;
            case "tia_changming":
                effect.nextTurnEnergy = 4;
                description = "下回合获得4费。";
                break;
            case "yaya_kaisuo":
                effect.block = 11;
                effect.heal = 7;
                description = "获得11格挡；回复7点生命。";
                break;
            case "yaya_tuomen":
                effect.block = 7;
                description = "获得7格挡；下回合+1费。";
                break;
            case "yaya_dangban":
                effect.damage = 7;
                effect.block = 7;
                description = "造成7伤害。获得7格挡。";
                break;
            case "yaya_huanshou":
                effect.swapDrawCount = 3;
                description = "弃2张牌，抽3张牌。";
                break;
            case "yaya_zhenkong":
                effect.vulnerable = 3;
                description = "所有敌人易伤×3。";
                break;
            case "yaya_tongxin":
                effect.highKeyDraw = 3;
                description = "钥匙≥2：抽1张；钥匙≥4：抽3张。";
                break;
            case "yaya_tongxiu":
                effect.damageBuffAmount = 3;
                description = "接下来两回合伤害+3；下次攻击伤害翻倍。";
                break;
            case "yaya_jingmo":
                effect.block = 11;
                effect.blockByKeys = 4;
                description = "获得11格挡；钥匙大于4，加4格挡。";
                break;
            case "yaya_chihen":
                effect.damage = 9;
                description = "造成9伤害。施加1层易伤。";
                break;
        }

        return new CardDefinition
        {
            Id = card.Id,
            DisplayName = card.DisplayName,
            Description = description,
            Cost = card.Cost,
            Type = card.Type,
            Art = upgradedArt,
            BaseArt = card.BaseArt != null ? card.BaseArt : card.Art,
            IsUpgraded = true,
            Effect = effect
        };
    }

    public static int GetCardIndex(string id)
    {
        switch (id)
        {
            case "tia_ranxin": return 0;
            case "tia_yuwen": return 1;
            case "tia_jianxin": return 2;
            case "tia_weiguang": return 3;
            case "tia_muse": return 4;
            case "tia_huozhong": return 5;
            case "tia_fendeng": return 6;
            case "tia_poxiao": return 7;
            case "tia_changming": return 8;
            case "yaya_kaisuo": return 0;
            case "yaya_tuomen": return 1;
            case "yaya_dangban": return 2;
            case "yaya_huanshou": return 3;
            case "yaya_zhenkong": return 4;
            case "yaya_tongxin": return 5;
            case "yaya_tongxiu": return 6;
            case "yaya_jingmo": return 7;
            case "yaya_chihen": return 8;
            default: return -1;
        }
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
            BaseArt = art,
            Effect = effect
        };
    }

    private static Sprite Art(Sprite[] arts, int index)
    {
        if (arts == null || index < 0 || index >= arts.Length) return null;
        return arts[index];
    }
}
