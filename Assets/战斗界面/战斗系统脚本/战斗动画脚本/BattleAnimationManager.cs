using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

/// <summary>
/// 战斗动画协调器（自动版）
/// 自动检测BattleSession的状态变化来触发角色/怪物动画，不需要修改现有战斗代码
/// - 敌方攻击：靠「回合推进 + 敌人意图为攻击」判定，即使伤害被格挡为0也会播放
/// - 玩家攻击：靠「玩家出牌攻击次数」判定，只要打出攻击牌就播放角色攻击动画，
///   即使伤害被敌人格挡为0；敌人是否掉血只决定受击动画与打击反馈是否播放
/// </summary>
public class BattleAnimationManager : MonoBehaviour
{
    public static BattleAnimationManager Instance { get; private set; }

    [Header("角色引用")]
    public BattleCharacterAnimator characterAnimator;
    public BattleCharacterAnimator monsterAnimator;

    [Header("打击反馈")]
    public BattleHitFeedback hitFeedback;

    [Header("时间线配置（秒）")]
    public float hitFrameDelay = 0.3f;
    public float hurtDelay = 0.05f;
    public float eventGap = 0.1f;

    private struct QueuedAnim
    {
        public bool enemyAttack;
        public bool targetHurt;
    }

    private readonly Queue<QueuedAnim> _queue = new Queue<QueuedAnim>();
    private bool _isAnimating;

    // 上一帧采样
    private int _lastPlayerHp = int.MinValue;
    private int _lastEnemyHp = int.MinValue;
    private int _lastTurn = -1;
    private bool _lastIntentWasAttack;
    private int _lastPlayerAttackCount = -1;

    private BattleScreen _battleScreen;
    private FieldInfo _sessionField;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        var characterGO = GameObject.Find("角色立绘");
        if (characterGO != null)
            characterAnimator = characterGO.GetComponent<BattleCharacterAnimator>();

        var monsterGO = GameObject.Find("敌人立绘");
        if (monsterGO != null)
            monsterAnimator = monsterGO.GetComponent<BattleCharacterAnimator>();

        hitFeedback = GetComponent<BattleHitFeedback>();
        if (hitFeedback == null)
            hitFeedback = FindObjectOfType<BattleHitFeedback>();

        Debug.Log("[BattleAnim] 初始化完成. 角色=" + (characterAnimator != null)
            + " 敌人=" + (monsterAnimator != null)
            + " Session=" + (GetSession() != null));
    }

    private void Update()
    {
        BattleSession session = GetSession();
        if (session == null) return;

        int playerHp = session.Player.Hp;
        int enemyHp = session.Enemy.Hp;
        int playerAttackCount = session.PlayerAttackCount;

        // 首次采样
        if (_lastPlayerHp == int.MinValue)
        {
            _lastPlayerHp = playerHp;
            _lastEnemyHp = enemyHp;
            _lastTurn = session.Turn;
            _lastIntentWasAttack = session.IntentIsAttack;
            _lastPlayerAttackCount = playerAttackCount;
            return;
        }

        bool playerDamaged = playerHp < _lastPlayerHp;
        bool enemyDamaged = enemyHp < _lastEnemyHp;
        bool turnChanged = session.Turn != _lastTurn;

        // 敌人是否使出了攻击：回合结束时出手（或玩家被打死）
        bool enemyActedAsAttack = _lastIntentWasAttack &&
            (turnChanged || (session.BattleEnded && !session.Victory && playerDamaged));

        // 玩家攻击：以「出牌攻击次数」为准，只要打出攻击牌就算一次攻击动作，
        // 不再依赖敌人是否掉血。完全被格挡时 targetHurt 为 false，
        // 攻击动画照常播放，但敌人不受伤、不做打击反馈。
        bool playerAttackEvent = playerAttackCount > _lastPlayerAttackCount && !enemyActedAsAttack;
        bool enemyAttackEvent = enemyActedAsAttack;

        // 更新采样（无论是否正在播放动画都要更新，避免漏帧）
        _lastPlayerHp = playerHp;
        _lastEnemyHp = enemyHp;
        _lastTurn = session.Turn;
        _lastIntentWasAttack = session.IntentIsAttack;
        _lastPlayerAttackCount = playerAttackCount;

        if (playerAttackEvent)
            _queue.Enqueue(new QueuedAnim { enemyAttack = false, targetHurt = enemyDamaged });

        if (enemyAttackEvent)
            _queue.Enqueue(new QueuedAnim { enemyAttack = true, targetHurt = playerDamaged });

        if (!_isAnimating && _queue.Count > 0)
            StartCoroutine(ProcessQueue());
    }

    private BattleSession GetSession()
    {
        if (_battleScreen == null)
        {
            _battleScreen = FindObjectOfType<BattleScreen>();
            if (_battleScreen == null) return null;
        }

        if (_sessionField == null)
        {
            _sessionField = typeof(BattleScreen).GetField(
                "_session", BindingFlags.NonPublic | BindingFlags.Instance);
            if (_sessionField == null) return null;
        }

        return _sessionField.GetValue(_battleScreen) as BattleSession;
    }

    /// <summary>
    /// 顺序播放动画事件队列
    /// </summary>
    private IEnumerator ProcessQueue()
    {
        _isAnimating = true;

        while (_queue.Count > 0)
        {
            QueuedAnim ev = _queue.Dequeue();

            if (!ev.enemyAttack)
                yield return StartCoroutine(PlayPlayerAttackSequence(ev.targetHurt));
            else
                yield return StartCoroutine(PlayEnemyAttackSequence(ev.targetHurt));

            if (_queue.Count > 0)
                yield return new WaitForSeconds(eventGap);
        }

        _isAnimating = false;
    }

    /// <summary>
    /// 玩家攻击 → （命中时）敌人受伤。
    /// 攻击动画总会播放；被完全格挡时 targetHurt 为 false，跳过打击反馈与敌人受伤。
    /// </summary>
    private IEnumerator PlayPlayerAttackSequence(bool targetHurt)
    {
        if (characterAnimator != null)
            characterAnimator.PlayAttack();

        // 等打击帧
        yield return new WaitForSeconds(hitFrameDelay);

        // 只有真正打掉血才播放打击反馈与敌人受伤动画
        if (targetHurt)
        {
            if (hitFeedback != null)
                hitFeedback.PlayHitFeedback();

            if (monsterAnimator != null)
            {
                yield return new WaitForSeconds(hurtDelay);
                monsterAnimator.PlayHurt();
            }
        }

        // 等攻击动画结束
        if (characterAnimator != null)
            yield return new WaitUntil(() => !characterAnimator.isAttacking);
        else
            yield return new WaitForSeconds(0.1f);
    }

    /// <summary>
    /// 敌人攻击 → 玩家受伤
    /// </summary>
    private IEnumerator PlayEnemyAttackSequence(bool targetHurt)
    {
        if (monsterAnimator != null)
            monsterAnimator.PlayAttack();

        // 等打击帧
        yield return new WaitForSeconds(hitFrameDelay);

        if (hitFeedback != null)
            hitFeedback.PlayHitFeedback();

        // 玩家受伤（完全格挡、没掉血时不播放受伤闪白）
        if (characterAnimator != null && targetHurt)
        {
            yield return new WaitForSeconds(hurtDelay);
            characterAnimator.PlayHurt();
        }

        // 等怪物攻击动画结束
        if (monsterAnimator != null)
            yield return new WaitUntil(() => !monsterAnimator.isAttacking);
        else
            yield return new WaitForSeconds(0.1f);
    }
}
