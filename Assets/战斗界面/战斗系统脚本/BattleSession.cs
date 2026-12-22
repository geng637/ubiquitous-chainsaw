using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一场战斗的纯逻辑：抽牌、出牌、能量、格挡、状态、敌人意图与胜负。
/// 不依赖任何 UI，BattleScreen 负责把状态画出来。
/// </summary>
public class BattleSession
{
    public const int HandLimit = 10;
    public const int DrawPerTurn = 5;
    public const int BaseEnergy = 3;
    public const int KeyLimit = 5;

    public BattleCharacter Character { get; private set; }
    public BattleNodeType NodeType { get; private set; }

    public Combatant Player { get; private set; }
    public Combatant Enemy { get; private set; }

    public List<CardInstance> DrawPile { get; private set; }
    public List<CardInstance> Hand { get; private set; }
    public List<CardInstance> DiscardPile { get; private set; }

    public int Turn { get; private set; }
    public int Energy { get; private set; }
    public int MaxEnergy { get; private set; }

    /// <summary>这场战斗开始前的生命值，用于失败后「再来一次」。</summary>
    public int BattleStartHp { get; private set; }

    /// <summary>钥鸦的钥匙数量。</summary>
    public int Keys { get; private set; }

    /// <summary>
    /// 玩家打出带伤害卡牌的次数。战斗动画据此识别“玩家发起攻击”，
    /// 不再依赖敌人 HP 是否下降，因此攻击被完全格挡（敌人不掉血）时攻击动画依然会触发。
    /// </summary>
    public int PlayerAttackCount { get; private set; }

    /// <summary>铜锈：剩余伤害提升回合数。</summary>
    public int DamageBuffTurns { get; private set; }

    /// <summary>铜锈：下一次攻击伤害翻倍。</summary>
    public bool DoubleNextAttack { get; private set; }

    /// <summary>开锁专家：本回合受伤减免。</summary>
    public int DamageReduceThisTurn { get; private set; }

    /// <summary>换手：是否正在等待玩家选择两张手牌。</summary>
    public bool SelectionMode { get; private set; }
    public int SelectionRemaining { get; private set; }

    public bool BattleEnded { get; private set; }
    public bool Victory { get; private set; }

    // 敌人意图（UI 用）
    public int IntentDamage { get; private set; }
    public bool IntentIsAttack { get; private set; }
    public bool IntentIsBuff { get; private set; }

    /// <summary>本回合是防御意图：不攻击、不加力量，而是提前架好格挡。</summary>
    public bool IntentIsDefend
    {
        get { return !IntentIsAttack && !IntentIsBuff; }
    }

    /// <summary>怪物当前累积的力量（“强力”），会加进后续攻击伤害。</summary>
    public int EnemyStrength
    {
        get { return _enemyStrength; }
    }

    /// <summary>
    /// 敌人本次攻击真正会造成的伤害（已计入力量成长、虚弱、易伤与本回合减伤），
    /// 意图图标上的数字直接用它，保证和实际扣血一致。
    /// </summary>
    public int IncomingDamage
    {
        get
        {
            if (!IntentIsAttack) return 0;
            return CalculateEnemyDamage(IntentDamage + _enemyStrength);
        }
    }

    public event Action OnChanged;
    public event Action<bool> OnEnded;
    public event Action<string> OnLog;

    private int _enemyTurnIndex;
    private int _nextTurnEnergyBank;
    private int _damageBuffAmount;
    private int _swapDrawCount;
    private int _uidSeed = 1;
    private System.Random _rng;

    public BattleSession(BattleCharacter character, BattleNodeType nodeType, List<CardDefinition> deck, EnemyConfig enemyConfig, int startHp)
    {
        Character = character;
        NodeType = nodeType;
        BattleStartHp = startHp;
        _rng = new System.Random(Environment.TickCount);

        Player = new Combatant
        {
            Name = CardDatabase.GetCharacterName(character),
            MaxHp = CardDatabase.GetCharacterMaxHp(character),
            Hp = Mathf.Clamp(startHp, 1, CardDatabase.GetCharacterMaxHp(character)),
            Block = 0
        };

        Enemy = new Combatant
        {
            Name = enemyConfig.Name,
            MaxHp = enemyConfig.MaxHp,
            Hp = enemyConfig.MaxHp,
            Block = 0
        };
        _enemyConfig = enemyConfig;

        DrawPile = new List<CardInstance>();
        Hand = new List<CardInstance>();
        DiscardPile = new List<CardInstance>();

        for (int i = 0; i < deck.Count; i++)
        {
            DrawPile.Add(new CardInstance(_uidSeed++, deck[i]));
        }
        Shuffle(DrawPile);

        MaxEnergy = BaseEnergy;
        Turn = 1;
        Energy = MaxEnergy;
        Keys = 0;
        RollIntent();
        DrawCards(DrawPerTurn);
    }

    private readonly EnemyConfig _enemyConfig;

    /// <summary>供快照还原使用的构造，牌堆与数值由还原流程填入。</summary>
    private BattleSession(EnemyConfig enemyConfig)
    {
        _enemyConfig = enemyConfig;
        DrawPile = new List<CardInstance>();
        Hand = new List<CardInstance>();
        DiscardPile = new List<CardInstance>();
        _rng = new System.Random(Environment.TickCount);
    }

    /// <summary>把当前战斗的完整进度打包成可序列化快照。</summary>
    public BattleSnapshot CaptureSnapshot()
    {
        var snapshot = new BattleSnapshot
        {
            nodeId = BattleRunState.CurrentNodeId,
            nodeType = (int)NodeType,

            playerHp = Player.Hp,
            playerMaxHp = Player.MaxHp,
            playerBlock = Player.Block,
            playerVulnerable = Player.GetStatus(BattleStatus.Vulnerable),
            playerWeak = Player.GetStatus(BattleStatus.Weak),
            playerBurn = Player.GetStatus(BattleStatus.Burn),

            enemyHp = Enemy.Hp,
            enemyMaxHp = Enemy.MaxHp,
            enemyBlock = Enemy.Block,
            enemyVulnerable = Enemy.GetStatus(BattleStatus.Vulnerable),
            enemyWeak = Enemy.GetStatus(BattleStatus.Weak),
            enemyBurn = Enemy.GetStatus(BattleStatus.Burn),
            enemyStrength = _enemyStrength,

            turn = Turn,
            energy = Energy,
            maxEnergy = MaxEnergy,
            keys = Keys,
            damageBuffTurns = DamageBuffTurns,
            doubleNextAttack = DoubleNextAttack,
            damageReduceThisTurn = DamageReduceThisTurn,
            nextTurnEnergyBank = _nextTurnEnergyBank,
            damageBuffAmount = _damageBuffAmount,
            swapDrawCount = _swapDrawCount,
            uidSeed = _uidSeed,
            enemyTurnIndex = _enemyTurnIndex,

            intentDamage = IntentDamage,
            intentIsAttack = IntentIsAttack,
            intentIsBuff = IntentIsBuff,

            selectionMode = SelectionMode,
            selectionRemaining = SelectionRemaining,

            battleStartHp = BattleStartHp
        };

        SavePile(snapshot.hand, Hand);
        SavePile(snapshot.drawPile, DrawPile);
        SavePile(snapshot.discardPile, DiscardPile);
        return snapshot;
    }

    private static void SavePile(List<SavedCardInstance> target, List<CardInstance> source)
    {
        for (int i = 0; i < source.Count; i++)
        {
            CardInstance card = source[i];
            if (card == null || card.Def == null) continue;
            target.Add(new SavedCardInstance
            {
                id = card.Def.Id,
                upgraded = card.Def.IsUpgraded,
                uid = card.Uid
            });
        }
    }

    /// <summary>按快照还原一场战斗，直接回到存档时的回合、血量与牌堆。</summary>
    public static BattleSession RestoreSnapshot(BattleCharacter character, BattleNodeType nodeType,
        EnemyConfig enemyConfig, BattleSnapshot snapshot, List<CardDefinition> deck)
    {
        if (snapshot == null || snapshot.playerHp <= 0 || snapshot.enemyHp <= 0) return null;

        var session = new BattleSession(enemyConfig);
        session.Character = character;
        session.NodeType = nodeType;

        session.Player = new Combatant
        {
            Name = CardDatabase.GetCharacterName(character),
            MaxHp = snapshot.playerMaxHp > 0 ? snapshot.playerMaxHp : CardDatabase.GetCharacterMaxHp(character),
            Hp = snapshot.playerHp,
            Block = snapshot.playerBlock
        };
        session.Player.SetStatus(BattleStatus.Vulnerable, snapshot.playerVulnerable);
        session.Player.SetStatus(BattleStatus.Weak, snapshot.playerWeak);
        session.Player.SetStatus(BattleStatus.Burn, snapshot.playerBurn);

        session.Enemy = new Combatant
        {
            Name = enemyConfig.Name,
            MaxHp = snapshot.enemyMaxHp > 0 ? snapshot.enemyMaxHp : enemyConfig.MaxHp,
            Hp = snapshot.enemyHp,
            Block = snapshot.enemyBlock
        };
        session.Enemy.SetStatus(BattleStatus.Vulnerable, snapshot.enemyVulnerable);
        session.Enemy.SetStatus(BattleStatus.Weak, snapshot.enemyWeak);
        session.Enemy.SetStatus(BattleStatus.Burn, snapshot.enemyBurn);

        session.Turn = snapshot.turn;
        session.BattleStartHp = snapshot.battleStartHp > 0 ? snapshot.battleStartHp : snapshot.playerHp;
        session.Energy = snapshot.energy;
        session.MaxEnergy = snapshot.maxEnergy;
        session.Keys = snapshot.keys;
        session.DamageBuffTurns = snapshot.damageBuffTurns;
        session.DoubleNextAttack = snapshot.doubleNextAttack;
        session.DamageReduceThisTurn = snapshot.damageReduceThisTurn;
        session.SelectionMode = snapshot.selectionMode;
        session.SelectionRemaining = snapshot.selectionRemaining;
        session._enemyStrength = snapshot.enemyStrength;
        session._nextTurnEnergyBank = snapshot.nextTurnEnergyBank;
        session._damageBuffAmount = snapshot.damageBuffAmount;
        session._swapDrawCount = snapshot.swapDrawCount;
        session._enemyTurnIndex = snapshot.enemyTurnIndex;
        session.IntentDamage = snapshot.intentDamage;
        session.IntentIsAttack = snapshot.intentIsAttack;
        session.IntentIsBuff = snapshot.intentIsBuff;

        RestorePile(session.Hand, snapshot.hand, deck);
        RestorePile(session.DrawPile, snapshot.drawPile, deck);
        RestorePile(session.DiscardPile, snapshot.discardPile, deck);

        // 保证新生成的卡牌 Uid 不会与快照里的重复
        int maxUid = snapshot.uidSeed;
        maxUid = Mathf.Max(maxUid, MaxUid(session.Hand));
        maxUid = Mathf.Max(maxUid, MaxUid(session.DrawPile));
        maxUid = Mathf.Max(maxUid, MaxUid(session.DiscardPile));
        session._uidSeed = maxUid + 1;

        return session;
    }

    private static int MaxUid(List<CardInstance> pile)
    {
        int max = 0;
        for (int i = 0; i < pile.Count; i++)
        {
            if (pile[i] != null && pile[i].Uid > max) max = pile[i].Uid;
        }
        return max;
    }

    private static void RestorePile(List<CardInstance> target, List<SavedCardInstance> source,
        List<CardDefinition> deck)
    {
        if (source == null) return;
        for (int i = 0; i < source.Count; i++)
        {
            SavedCardInstance saved = source[i];
            if (saved == null || string.IsNullOrEmpty(saved.id)) continue;

            CardDefinition def = FindCard(deck, saved.id, saved.upgraded);
            if (def == null) continue;
            target.Add(new CardInstance(saved.uid, def));
        }
    }

    /// <summary>在整局卡组里找对应的卡牌定义，优先匹配强化状态。</summary>
    private static CardDefinition FindCard(List<CardDefinition> deck, string id, bool upgraded)
    {
        if (deck == null) return null;

        for (int i = 0; i < deck.Count; i++)
        {
            CardDefinition card = deck[i];
            if (card != null && card.Id == id && card.IsUpgraded == upgraded) return card;
        }
        for (int i = 0; i < deck.Count; i++)
        {
            CardDefinition card = deck[i];
            if (card != null && card.Id == id) return card;
        }
        return null;
    }

    public bool CanPlay(CardInstance card)
    {
        if (card == null || BattleEnded || SelectionMode) return false;
        return Energy >= card.Def.Cost;
    }

    /// <summary>打出一张手牌。</summary>
    public void PlayCard(CardInstance card)
    {
        if (!CanPlay(card)) return;

        Energy -= card.Def.Cost;
        Hand.Remove(card);
        ResolveCard(card);

        // 这张牌可能直接击杀怪物或让角色倒下，但打出的牌仍要正常进入弃牌堆
        DiscardPile.Add(card);

        if (BattleEnded)
        {
            RaiseChanged();
            return;
        }

        // 钥鸦被动：非攻击牌获得钥匙，攻击牌消耗全部钥匙换防御
        if (Character == BattleCharacter.YaYa)
        {
            if (card.Def.Type == CardType.Attack)
            {
                if (Keys > 0)
                {
                    int block = Keys * 5;
                    Player.Block += block;
                    Log("钥鸦消耗 " + Keys + " 把钥匙，获得 " + block + " 格挡。");
                    Keys = 0;
                }
            }
            else
            {
                if (Keys < KeyLimit)
                {
                    Keys++;
                    Log("钥鸦获得一把钥匙（" + Keys + "/" + KeyLimit + "）。");
                }
            }
        }

        CheckEnemyDead();
        RaiseChanged();
    }

    /// <summary>换手选择模式下，点击手牌进行替换。</summary>
    public void SwapSelect(CardInstance card)
    {
        if (!SelectionMode || card == null) return;
        if (!Hand.Remove(card)) return;

        DiscardPile.Add(card);
        SelectionRemaining--;
        Log("换手：弃置 " + card.Def.DisplayName + "。");

        if (SelectionRemaining <= 0)
        {
            SelectionMode = false;
            DrawCards(_swapDrawCount);
            Log("换手：抽 " + _swapDrawCount + " 张牌。");
        }
        RaiseChanged();
    }

    /// <summary>结束回合并结算敌人行动。</summary>
    public void EndTurn()
    {
        if (BattleEnded || SelectionMode) return;

        // 结束回合时弃掉整手牌
        for (int i = 0; i < Hand.Count; i++)
        {
            DiscardPile.Add(Hand[i]);
        }
        Hand.Clear();

        // 缇亚被动：偶数回合末 +3 防御
        if (Character == BattleCharacter.Tia && Turn % 2 == 0)
        {
            Player.Block += 3;
            Log("缇亚被动：偶数回合末获得 3 格挡。");
        }

        EnemyAct();
        if (BattleEnded)
        {
            RaiseChanged();
            return;
        }

        TickStatuses(Player);

        Turn++;
        Player.Block = 0;
        Energy = MaxEnergy + _nextTurnEnergyBank;
        _nextTurnEnergyBank = 0;
        DamageReduceThisTurn = 0;
        if (DamageBuffTurns > 0) DamageBuffTurns--;

        DrawCards(DrawPerTurn);
        RollIntent();
        Log("—— 第 " + Turn + " 回合 ——");
        RaiseChanged();
    }

    private void ResolveCard(CardInstance card)
    {
        CardEffect e = card.Def.Effect;
        Log("打出【" + card.Def.DisplayName + "】");

        if (e.loseHp > 0)
        {
            Player.Hp = Mathf.Max(0, Player.Hp - e.loseHp);
            Log("失去 " + e.loseHp + " 点生命。");
            if (Player.IsDead)
            {
                EndBattle(false);
                return;
            }
        }

        if (e.damage > 0)
        {
            // 玩家确实发动了一次攻击，无论伤害是否被格挡，都记作一次攻击动作，
            // 供战斗动画触发角色攻击动画（与攻击音效保持一致）。
            PlayerAttackCount++;
            int damage = CalculatePlayerDamage(e.damage);
            int hpBefore = Enemy.Hp;
            int dealt = Enemy.TakeDamage(damage);
            AudioManager.PlayPlayerAttack();
            // 被格挡完全吸收、没有掉血时不播放受击音效
            if (Enemy.Hp < hpBefore) AudioManager.PlayHit();
            Log("对 " + Enemy.Name + " 造成 " + damage + " 伤害（实际 " + dealt + "）。");
        }

        if (e.oddBonusDamage > 0 && Turn % 2 == 1)
        {
            int bonus = CalculatePlayerDamage(e.oddBonusDamage);
            Enemy.TakeDamage(bonus);
            Log("奇数回合：额外造成 " + bonus + " 伤害。");
        }

        if (e.vulnerable > 0)
        {
            Enemy.AddStatus(BattleStatus.Vulnerable, e.vulnerable);
            Log("施加 " + e.vulnerable + " 层易伤。");
        }

        if (e.oddVulnerable && Turn % 2 == 1)
        {
            Enemy.AddStatus(BattleStatus.Vulnerable, 1);
            Log("奇数回合：施加 1 层易伤。");
        }

        if (e.weak > 0)
        {
            Enemy.AddStatus(BattleStatus.Weak, e.weak);
            Log("施加 " + e.weak + " 层虚弱。");
        }

        if (e.burn > 0)
        {
            Enemy.AddStatus(BattleStatus.Burn, e.burn);
            Log("施加 " + e.burn + " 层灼烧。");
        }

        if (e.doubleBurn)
        {
            int burn = Enemy.GetStatus(BattleStatus.Burn);
            Enemy.SetStatus(BattleStatus.Burn, burn * 2);
            Log("灼烧层数翻倍为 " + (burn * 2) + "。");
        }

        if (e.block > 0)
        {
            Player.Block += e.block;
            Log("获得 " + e.block + " 格挡。");
        }

        if (e.blockByKeys > 0 && Keys > 4)
        {
            Player.Block += e.blockByKeys;
            Log("钥匙大于 4：额外获得 " + e.blockByKeys + " 格挡。");
        }

        if (e.blockAndReduce)
        {
            DamageReduceThisTurn += 2;
            Log("本回合受到的伤害 -2。");
        }

        if (e.heal > 0)
        {
            Player.Hp = Mathf.Min(Player.MaxHp, Player.Hp + e.heal);
            Log("回复 " + e.heal + " 点生命。");
        }

        if (e.energy > 0)
        {
            Energy += e.energy;
            Log("获得 " + e.energy + " 点能量。");
        }

        if (e.nextTurnEnergy > 0)
        {
            _nextTurnEnergyBank += e.nextTurnEnergy;
            Log("下回合获得 " + e.nextTurnEnergy + " 点能量。");
        }

        if (e.draw > 0)
        {
            DrawCards(e.draw);
        }

        if (e.removeDebuffs)
        {
            Player.ClearStatus(BattleStatus.Weak);
            Player.ClearStatus(BattleStatus.Vulnerable);
            Player.ClearStatus(BattleStatus.Burn);
            Log("移除自身减益。");
        }

        if (e.drawByKeys)
        {
            if (Keys >= 4) DrawCards(e.highKeyDraw);
            else if (Keys >= 2) DrawCards(1);
            else Log("钥匙不足，未抽牌。");
        }

        if (e.damageBuff)
        {
            DamageBuffTurns = 2;
            DoubleNextAttack = true;
            _damageBuffAmount = e.damageBuffAmount;
            Log("接下来两回合伤害 +" + _damageBuffAmount + "，下次攻击伤害翻倍。");
        }

        if (e.swapTwo)
        {
            SelectionMode = true;
            SelectionRemaining = Mathf.Min(2, Hand.Count);
            _swapDrawCount = e.swapDrawCount;
            if (SelectionRemaining <= 0)
            {
                SelectionMode = false;
            }
            else
            {
                Log("换手：请选择 " + SelectionRemaining + " 张手牌替换。");
            }
        }

        CheckEnemyDead();
    }

    private void EnemyAct()
    {
        // 上一回合架起的格挡只保护玩家那一回合，玩家回合结束时清空
        Enemy.Block = 0;

        // 只有攻击意图才会造成伤害；“强力”/防御意图不碰玩家血量
        if (IntentIsAttack && !IntentIsBuff)
        {
            int final = IncomingDamage;
            int hpBefore = Player.Hp;
            int dealt = Player.TakeDamage(final);
            AudioManager.PlayEnemyAttack();
            // 被格挡完全吸收、没有掉血时不播放受击音效
            if (Player.Hp < hpBefore) AudioManager.PlayHit();
            Log(Enemy.Name + " 攻击，造成 " + final + " 伤害（实际 " + dealt + "）。");
        }

        if (IntentIsBuff && _enemyConfig.StrengthGain > 0)
        {
            _enemyStrength += _enemyConfig.StrengthGain;
            Log(Enemy.Name + " 获得 " + _enemyConfig.StrengthGain + " 点力量。");
        }

        if (Enemy.GetStatus(BattleStatus.Burn) > 0)
        {
            int burn = Enemy.GetStatus(BattleStatus.Burn);
            Enemy.Hp = Mathf.Max(0, Enemy.Hp - 2 * burn);
            Enemy.SetStatus(BattleStatus.Burn, burn - 1);
            Log("灼烧对 " + Enemy.Name + " 造成 " + (2 * burn) + " 伤害。");
        }

        TickStatuses(Enemy);
        _enemyTurnIndex++;

        if (Player.IsDead)
        {
            EndBattle(false);
            return;
        }
        CheckEnemyDead();
    }

    private void TickStatuses(Combatant combatant)
    {
        var keys = new List<BattleStatus>(combatant.Statuses.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            BattleStatus status = keys[i];
            if (status == BattleStatus.Burn) continue; // 灼烧在敌人行动里单独结算
            int value = combatant.GetStatus(status) - 1;
            combatant.SetStatus(status, value);
        }
    }

    private int CalculatePlayerDamage(int baseDamage)
    {
        float value = baseDamage;

        if (Character == BattleCharacter.Tia && Turn % 2 == 1)
        {
            value += 3; // 缇亚被动：奇数回合攻击 +3
        }

        if (DamageBuffTurns > 0) value += _damageBuffAmount;
        if (DoubleNextAttack) value *= 2f;
        if (Player.GetStatus(BattleStatus.Weak) > 0) value *= 0.75f;
        if (Enemy.GetStatus(BattleStatus.Vulnerable) > 0) value *= 1.5f;

        if (DoubleNextAttack) DoubleNextAttack = false;

        return Mathf.Max(1, Mathf.RoundToInt(value));
    }

    private int CalculateEnemyDamage(int baseDamage)
    {
        float value = baseDamage;
        if (Player.GetStatus(BattleStatus.Vulnerable) > 0) value *= 1.5f;
        if (Enemy.GetStatus(BattleStatus.Weak) > 0) value *= 0.75f;
        value -= DamageReduceThisTurn;
        return Mathf.Max(0, Mathf.RoundToInt(value));
    }

    private int _enemyStrength;

    private void RollIntent()
    {
        int index = _enemyTurnIndex % 3;

        switch (NodeType)
        {
            case BattleNodeType.Elite:
                IntentIsAttack = index != 1;
                IntentIsBuff = index == 1;
                IntentDamage = index == 0 ? 14 : 18;
                break;
            case BattleNodeType.Boss:
                IntentIsAttack = index != 1;
                IntentIsBuff = false;
                IntentDamage = index == 0 ? 16 : (index == 1 ? 9 : 22);
                break;
            default:
                IntentIsAttack = true;
                IntentIsBuff = false;
                IntentDamage = index == 0 ? 9 : (index == 1 ? 12 : 7);
                break;
        }

        // 防御意图在玩家回合开始前就自动架好格挡，这样玩家本回合攻击时立刻生效
        if (IntentIsDefend) ApplyDefenseBlock();
    }

    /// <summary>防御意图：提前获得格挡，供玩家本回合攻击时抵扣。</summary>
    private void ApplyDefenseBlock()
    {
        if (_enemyConfig.BlockPerTurn <= 0) return;

        int gain = _enemyConfig.BlockPerTurn + 4;
        Enemy.Block += gain;
        Log(Enemy.Name + " 架起防御，获得 " + gain + " 点格挡。");
    }

    private void DrawCards(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (Hand.Count >= HandLimit) break;

            if (DrawPile.Count == 0)
            {
                if (DiscardPile.Count == 0) break;
                DrawPile.AddRange(DiscardPile);
                DiscardPile.Clear();
                Shuffle(DrawPile);
                Log("弃牌堆洗回抽牌堆。");
            }

            CardInstance card = DrawPile[DrawPile.Count - 1];
            DrawPile.RemoveAt(DrawPile.Count - 1);
            Hand.Add(card);
        }
    }

    private void CheckEnemyDead()
    {
        if (Enemy.IsDead && !BattleEnded)
        {
            EndBattle(true);
        }
    }

    private void EndBattle(bool victory)
    {
        BattleEnded = true;
        Victory = victory;
        Log(victory ? "战斗胜利！" : "战斗失败……");

        if (victory)
        {
            int coins = NodeType == BattleNodeType.Boss ? 60 : (NodeType == BattleNodeType.Elite ? 35 : 18);
            BattleRunState.Coins += coins;
            BattleRunState.ApplyBattleResult(Player.Hp);
            Log("获得 " + coins + " 金币。");
        }

        if (OnEnded != null) OnEnded(victory);
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    private void RaiseChanged()
    {
        if (OnChanged != null) OnChanged();
    }

    private void Log(string message)
    {
        if (OnLog != null) OnLog(message);
    }
}
