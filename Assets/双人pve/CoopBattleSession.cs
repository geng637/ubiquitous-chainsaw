using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 双人合作 PVE 战斗逻辑：两名玩家（缇亚 + 钥鸦）vs 一只怪物。
/// - 两个玩家各自拥有独立的手牌、能量、血量与格挡，在同一个玩家回合里都能出牌打击同一个怪物（同时输出）。
/// - 怪物回合只会随机挑选一名仍存活的玩家进行攻击，不会同时打两人。
/// - 怪物阵亡即胜利；两名玩家都倒下才失败，仅倒下一名时另一名可继续作战。
/// </summary>
public class CoopBattleSession
{
    public const int HandLimit = 10;
    public const int DrawPerTurn = 5;
    public const int BaseEnergy = 3;

    /// <summary>单个玩家的战斗数据。</summary>
    public class CoopPlayer
    {
        public BattleCharacter Character;
        public Combatant Combatant;
        public List<CardInstance> DrawPile = new List<CardInstance>();
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> DiscardPile = new List<CardInstance>();
        public int Energy;
        public int MaxEnergy = BaseEnergy;
        public int NextTurnEnergyBank;
        public int Keys;

        public bool IsDown { get { return Combatant == null || Combatant.IsDead; } }
    }

    public CoopPlayer Player1 { get; private set; }
    public CoopPlayer Player2 { get; private set; }
    public Combatant Enemy { get; private set; }

    public int Turn { get; private set; }
    public bool BattleEnded { get; private set; }
    public bool Victory { get; private set; }

    /// <summary>怪物本回合的攻击意图：只会攻击随机选中的一名玩家。</summary>
    public int IntentDamage { get; private set; }
    public int IntentTargetIndex { get; private set; } // 0 = Player1, 1 = Player2

    public event Action OnChanged;
    public event Action<bool> OnEnded;
    public event Action<string> OnLog;
    /// <summary>玩家打出攻击牌：(playerIndex, 怪物是否掉血)。</summary>
    public event Action<int, bool> OnPlayerAttack;
    /// <summary>怪物攻击玩家：(targetPlayerIndex, 该玩家是否掉血)。</summary>
    public event Action<int, bool> OnEnemyAttack;

    private readonly EnemyConfig _enemyConfig;
    private readonly System.Random _rng;
    private int _uidSeed = 1;
    private int _enemyTurnIndex;

    /// <param name="seed">可选随机种子；联机同步时两端必须传入同一个种子，洗牌与怪物随机意图才会一致。</param>
    public CoopBattleSession(List<CardDefinition> deck1, List<CardDefinition> deck2,
        EnemyConfig enemyConfig, int p1Hp, int p2Hp, int? seed = null)
    {
        _enemyConfig = enemyConfig;
        _rng = new System.Random(seed.HasValue ? seed.Value : Environment.TickCount);

        Player1 = CreatePlayer(BattleCharacter.Tia, deck1, p1Hp);
        Player2 = CreatePlayer(BattleCharacter.YaYa, deck2, p2Hp);

        Enemy = new Combatant
        {
            Name = enemyConfig.Name,
            MaxHp = enemyConfig.MaxHp,
            Hp = enemyConfig.MaxHp,
            Block = 0
        };

        Turn = 1;
        RollIntent();
        DrawForBoth();
        Log("双人合作：缇亚与钥鸦共同迎战 " + enemyConfig.Name + "！");
    }

    private CoopPlayer CreatePlayer(BattleCharacter character, List<CardDefinition> deck, int startHp)
    {
        var p = new CoopPlayer();
        p.Character = character;
        int maxHp = CardDatabase.GetCharacterMaxHp(character);
        p.Combatant = new Combatant
        {
            Name = CardDatabase.GetCharacterName(character),
            MaxHp = maxHp,
            Hp = Mathf.Clamp(startHp, 1, maxHp),
            Block = 0
        };
        p.MaxEnergy = BaseEnergy;
        p.Energy = BaseEnergy;
        if (deck != null)
        {
            for (int i = 0; i < deck.Count; i++)
                p.DrawPile.Add(new CardInstance(_uidSeed++, deck[i]));
        }
        Shuffle(p.DrawPile);
        return p;
    }

    public CoopPlayer GetPlayer(int index)
    {
        return index == 0 ? Player1 : Player2;
    }

    public bool CanPlay(int playerIndex, CardInstance card)
    {
        if (card == null || BattleEnded) return false;
        CoopPlayer p = GetPlayer(playerIndex);
        if (p == null || p.IsDown) return false;
        return p.Energy >= card.Def.Cost;
    }

    /// <summary>按卡牌唯一 UID 在手牌中查找（联机回放动作时定位卡牌用，两端 UID 一致）。</summary>
    public CardInstance FindHandCardByUid(int playerIndex, int uid)
    {
        CoopPlayer p = GetPlayer(playerIndex);
        if (p == null || p.Hand == null) return null;
        for (int i = 0; i < p.Hand.Count; i++)
            if (p.Hand[i] != null && p.Hand[i].Uid == uid) return p.Hand[i];
        return null;
    }

    /// <summary>指定玩家打出一张手牌，效果全部作用于怪物（攻击）或该玩家自身（防御/增益）。</summary>
    public void PlayCard(int playerIndex, CardInstance card)
    {
        if (!CanPlay(playerIndex, card)) return;

        CoopPlayer p = GetPlayer(playerIndex);
        p.Energy -= card.Def.Cost;
        p.Hand.Remove(card);
        ResolveCard(playerIndex, p, card.Def);
        p.DiscardPile.Add(card);

        RaiseChanged();
    }

    private void ResolveCard(int playerIndex, CoopPlayer p, CardDefinition def)
    {
        CardEffect e = def.Effect;
        Log(p.Combatant.Name + " 打出【" + def.DisplayName + "】");

        if (e.loseHp > 0)
        {
            p.Combatant.Hp = Mathf.Max(0, p.Combatant.Hp - e.loseHp);
            Log(p.Combatant.Name + " 失去 " + e.loseHp + " 点生命。");
            if (p.IsDown)
            {
                Log(p.Combatant.Name + " 倒下了！");
                CheckDefeat();
                if (BattleEnded) return;
            }
        }

        if (e.damage > 0)
        {
            int damage = CalculatePlayerDamage(p, e.damage);
            int hpBefore = Enemy.Hp;
            int dealt = Enemy.TakeDamage(damage);
            bool enemyHurt = Enemy.Hp < hpBefore;
            AudioManager.PlayPlayerAttack();
            if (enemyHurt) AudioManager.PlayHit();
            if (OnPlayerAttack != null) OnPlayerAttack(playerIndex, enemyHurt);
            Log(p.Combatant.Name + " 对 " + Enemy.Name + " 造成 " + damage + " 伤害（实际 " + dealt + "）。");
        }

        if (e.oddBonusDamage > 0 && Turn % 2 == 1)
        {
            int bonus = CalculatePlayerDamage(p, e.oddBonusDamage);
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
            p.Combatant.Block += e.block;
            Log(p.Combatant.Name + " 获得 " + e.block + " 格挡。");
        }
        if (e.blockByKeys > 0 && p.Keys > 4)
        {
            p.Combatant.Block += e.blockByKeys;
            Log("钥匙大于 4：额外获得 " + e.blockByKeys + " 格挡。");
        }
        if (e.blockAndReduce)
        {
            p.Combatant.Block += 2;
            Log("额外获得 2 格挡。");
        }
        if (e.heal > 0)
        {
            p.Combatant.Hp = Mathf.Min(p.Combatant.MaxHp, p.Combatant.Hp + e.heal);
            Log(p.Combatant.Name + " 回复 " + e.heal + " 点生命。");
        }
        if (e.energy > 0)
        {
            p.Energy += e.energy;
            Log("获得 " + e.energy + " 点能量。");
        }
        if (e.nextTurnEnergy > 0)
        {
            p.NextTurnEnergyBank += e.nextTurnEnergy;
            Log("下回合获得 " + e.nextTurnEnergy + " 点能量。");
        }
        if (e.draw > 0)
        {
            DrawCards(p, e.draw);
        }
        if (e.removeDebuffs)
        {
            p.Combatant.ClearStatus(BattleStatus.Weak);
            p.Combatant.ClearStatus(BattleStatus.Vulnerable);
            p.Combatant.ClearStatus(BattleStatus.Burn);
            Log("移除自身减益。");
        }
        if (e.drawByKeys)
        {
            if (p.Keys >= 4) DrawCards(p, e.highKeyDraw);
            else if (p.Keys >= 2) DrawCards(p, 1);
            else Log("钥匙不足，未抽牌。");
        }
        if (e.damageBuff)
        {
            Log("伤害提升生效。");
        }
        if (e.swapTwo)
        {
            // 双人战斗不做换手选牌 UI，改为抽 1 张作为补偿
            DrawCards(p, 1);
            Log("换手：改为抽 1 张牌。");
        }

        // 钥鸦被动：与非攻击牌获得钥匙，攻击牌消耗钥匙换格挡
        if (p.Character == BattleCharacter.YaYa)
        {
            if (def.Type == CardType.Attack)
            {
                if (p.Keys > 0)
                {
                    int block = p.Keys * 5;
                    p.Combatant.Block += block;
                    Log("钥鸦消耗 " + p.Keys + " 把钥匙，获得 " + block + " 格挡。");
                    p.Keys = 0;
                }
            }
            else if (p.Keys < 5)
            {
                p.Keys++;
            }
        }

        CheckEnemyDead();
    }

    /// <summary>结束玩家回合：两名玩家弃手牌，然后怪物随机攻击一名玩家。</summary>
    public void EndTurn()
    {
        if (BattleEnded) return;

        for (int i = 0; i < 2; i++)
        {
            CoopPlayer p = GetPlayer(i);
            for (int j = 0; j < p.Hand.Count; j++) p.DiscardPile.Add(p.Hand[j]);
            p.Hand.Clear();
        }

        EnemyAct();
        if (BattleEnded)
        {
            RaiseChanged();
            return;
        }

        TickStatuses(Player1.Combatant);
        TickStatuses(Player2.Combatant);
        TickStatuses(Enemy);

        Turn++;
        Player1.Combatant.Block = 0;
        Player2.Combatant.Block = 0;
        Player1.MaxEnergy = BaseEnergy;
        Player2.MaxEnergy = BaseEnergy;
        Player1.Energy = BaseEnergy + Player1.NextTurnEnergyBank;
        Player2.Energy = BaseEnergy + Player2.NextTurnEnergyBank;
        Player1.NextTurnEnergyBank = 0;
        Player2.NextTurnEnergyBank = 0;

        DrawForBoth();
        RollIntent();
        Log("—— 第 " + Turn + " 回合 ——");
        RaiseChanged();
    }

    private void EnemyAct()
    {
        Enemy.Block = 0;
        _enemyTurnIndex++;

        // 怪物只会随机攻击一名仍存活的玩家
        CoopPlayer target = GetAlivePlayerByIndex(IntentTargetIndex);
        if (target == null)
        {
            RollIntent();
            target = GetAlivePlayerByIndex(IntentTargetIndex);
        }
        if (target != null)
        {
            int targetIndex = target == Player1 ? 0 : 1;
            int final = CalculateEnemyDamage(IntentDamage);
            int hpBefore = target.Combatant.Hp;
            int dealt = target.Combatant.TakeDamage(final);
            bool playerHurt = target.Combatant.Hp < hpBefore;
            AudioManager.PlayEnemyAttack();
            if (playerHurt) AudioManager.PlayHit();
            if (OnEnemyAttack != null) OnEnemyAttack(targetIndex, playerHurt);
            Log(Enemy.Name + " 攻击 " + target.Combatant.Name + "，造成 " + final + " 伤害（实际 " + dealt + "）。");
            if (target.IsDown)
                Log(target.Combatant.Name + " 倒下了！");
        }

        // 灼烧在怪物行动末尾结算
        if (Enemy.GetStatus(BattleStatus.Burn) > 0)
        {
            int burn = Enemy.GetStatus(BattleStatus.Burn);
            Enemy.Hp = Mathf.Max(0, Enemy.Hp - 2 * burn);
            Enemy.SetStatus(BattleStatus.Burn, burn - 1);
            Log("灼烧对 " + Enemy.Name + " 造成 " + (2 * burn) + " 伤害。");
        }

        CheckEnemyDead();
        CheckDefeat();
    }

    private void RollIntent()
    {
        // 随机挑选一名存活玩家作为攻击目标
        int aliveCount = (Player1.IsDown ? 0 : 1) + (Player2.IsDown ? 0 : 1);
        if (aliveCount <= 0) return;

        int target = _rng.Next(0, aliveCount); // 0 或 1
        if (aliveCount == 1)
        {
            IntentTargetIndex = Player1.IsDown ? 1 : 0;
        }
        else
        {
            IntentTargetIndex = target;
        }

        int min = Mathf.Max(1, _enemyConfig.MinDamage);
        int max = Mathf.Max(min, _enemyConfig.MaxDamage);
        IntentDamage = _rng.Next(min, max + 1);
    }

    private CoopPlayer GetAlivePlayerByIndex(int index)
    {
        CoopPlayer p = GetPlayer(index);
        if (p != null && !p.IsDown) return p;
        CoopPlayer other = GetPlayer(index == 0 ? 1 : 0);
        if (other != null && !other.IsDown) return other;
        return null;
    }

    private int CalculatePlayerDamage(CoopPlayer p, int baseDamage)
    {
        float value = baseDamage;
        if (p.Character == BattleCharacter.Tia && Turn % 2 == 1) value += 3;
        if (p.Combatant.GetStatus(BattleStatus.Weak) > 0) value *= 0.75f;
        if (Enemy.GetStatus(BattleStatus.Vulnerable) > 0) value *= 1.5f;
        return Mathf.Max(1, Mathf.RoundToInt(value));
    }

    private int CalculateEnemyDamage(int baseDamage)
    {
        CoopPlayer target = GetAlivePlayerByIndex(IntentTargetIndex);
        float value = baseDamage;
        if (target != null && target.Combatant.GetStatus(BattleStatus.Vulnerable) > 0) value *= 1.5f;
        if (Enemy.GetStatus(BattleStatus.Weak) > 0) value *= 0.75f;
        return Mathf.Max(0, Mathf.RoundToInt(value));
    }

    private void TickStatuses(Combatant combatant)
    {
        if (combatant == null) return;
        var keys = new List<BattleStatus>(combatant.Statuses.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            BattleStatus status = keys[i];
            if (status == BattleStatus.Burn) continue;
            int value = combatant.GetStatus(status) - 1;
            combatant.SetStatus(status, value);
        }
    }

    private void DrawForBoth()
    {
        DrawCards(Player1, DrawPerTurn);
        DrawCards(Player2, DrawPerTurn);
    }

    private void DrawCards(CoopPlayer p, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (p.Hand.Count >= HandLimit) break;
            if (p.DrawPile.Count == 0)
            {
                if (p.DiscardPile.Count == 0) break;
                p.DrawPile.AddRange(p.DiscardPile);
                p.DiscardPile.Clear();
                Shuffle(p.DrawPile);
                Log(p.Combatant.Name + " 弃牌堆洗回抽牌堆。");
            }
            CardInstance card = p.DrawPile[p.DrawPile.Count - 1];
            p.DrawPile.RemoveAt(p.DrawPile.Count - 1);
            p.Hand.Add(card);
        }
    }

    private void CheckEnemyDead()
    {
        if (Enemy.IsDead && !BattleEnded)
            EndBattle(true);
    }

    private void CheckDefeat()
    {
        if (Player1.IsDown && Player2.IsDown && !BattleEnded)
            EndBattle(false);
    }

    private void EndBattle(bool victory)
    {
        BattleEnded = true;
        Victory = victory;
        Log(victory ? "战斗胜利！" : "双人全部倒下，战斗失败……");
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
