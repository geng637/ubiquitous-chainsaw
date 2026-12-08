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

    /// <summary>钥鸦的钥匙数量。</summary>
    public int Keys { get; private set; }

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

        DiscardPile.Add(card);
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
            int damage = CalculatePlayerDamage(e.damage);
            int dealt = Enemy.TakeDamage(damage);
            AudioManager.PlayPlayerAttack();
            if (dealt > 0) AudioManager.PlayHit();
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
        Enemy.Block = 0;

        int damage = IntentDamage + GetEnemyStrength();
        if (IntentIsAttack)
        {
            int final = CalculateEnemyDamage(damage);
            int dealt = Player.TakeDamage(final);
            AudioManager.PlayEnemyAttack();
            if (dealt > 0) AudioManager.PlayHit();
            Log(Enemy.Name + " 攻击，造成 " + final + " 伤害（实际 " + dealt + "）。");
        }

        if (IntentIsBuff && _enemyConfig.StrengthGain > 0)
        {
            _enemyStrength += _enemyConfig.StrengthGain;
            Log(Enemy.Name + " 获得 " + _enemyConfig.StrengthGain + " 点力量。");
        }

        if (!IntentIsAttack && _enemyConfig.BlockPerTurn > 0)
        {
            int gain = _enemyConfig.BlockPerTurn + 4;
            Enemy.Block += gain;
            Log(Enemy.Name + " 获得 " + gain + " 格挡。");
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

    private int GetEnemyStrength()
    {
        return _enemyStrength;
    }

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
