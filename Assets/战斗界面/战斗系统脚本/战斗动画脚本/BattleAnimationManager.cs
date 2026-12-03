using UnityEngine;
using System.Collections;
using System.Reflection;

/// <summary>
/// 战斗动画协调器（自动版）
/// 自动检测BattleSession的HP变化来触发动画，不需要修改现有战斗代码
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

    // 上一次检测到的HP（用来判断伤害发生）
    private int _lastPlayerHp = -1;
    private int _lastEnemyHp = -1;
    private bool _isAnimating;

    private BattleScreen _battleScreen;
    private System.Reflection.FieldInfo _sessionField;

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
        // 查找角色/怪物立绘上的Animator脚本
        var characterGO = GameObject.Find("角色立绘");
        if (characterGO != null)
            characterAnimator = characterGO.GetComponent<BattleCharacterAnimator>();

        var monsterGO = GameObject.Find("敌人立绘");
        if (monsterGO != null)
            monsterAnimator = monsterGO.GetComponent<BattleCharacterAnimator>();

        hitFeedback = GetComponent<BattleHitFeedback>();
        if (hitFeedback == null)
            hitFeedback = FindObjectOfType<BattleHitFeedback>();

        // 查找BattleScreen并缓存对_session的反射访问
        _battleScreen = FindObjectOfType<BattleScreen>();
        if (_battleScreen != null)
        {
            _sessionField = typeof(BattleScreen).GetField("_session",
                BindingFlags.NonPublic | BindingFlags.Instance);
        }

        Debug.Log("[BattleAnim] 初始化完成. 角色=" + (characterAnimator != null)
            + " 敌人=" + (monsterAnimator != null)
            + " Session=" + (_sessionField != null));
    }

    private void Update()
    {
        if (_isAnimating) return;
        if (_sessionField == null) return;

        var session = _sessionField.GetValue(_battleScreen) as BattleSession;
        if (session == null || session.BattleEnded) return;

        // 首次检测，初始化缓存
        if (_lastPlayerHp < 0)
        {
            _lastPlayerHp = session.Player.Hp;
            _lastEnemyHp = session.Enemy.Hp;
            return;
        }

        int curPlayerHp = session.Player.Hp;
        int curEnemyHp = session.Enemy.Hp;

        bool playerDamaged = curPlayerHp < _lastPlayerHp;
        bool enemyDamaged = curEnemyHp < _lastEnemyHp;

        // 更新缓存
        _lastPlayerHp = curPlayerHp;
        _lastEnemyHp = curEnemyHp;

        // 触发对应动画
        if (enemyDamaged && !playerDamaged)
        {
            // 玩家攻击命中了敌人
            StartCoroutine(PlayPlayerAttackSequence());
        }
        else if (playerDamaged && !enemyDamaged)
        {
            // 敌人攻击命中了玩家
            StartCoroutine(PlayEnemyAttackSequence());
        }
        else if (playerDamaged && enemyDamaged)
        {
            // 双方都受伤（罕见，比如灼烧+反击），同时播放
            StartCoroutine(PlayPlayerAttackSequence());
        }
    }

    /// <summary>
    /// 玩家攻击 → 敌人受伤
    /// </summary>
    private IEnumerator PlayPlayerAttackSequence()
    {
        _isAnimating = true;

        if (characterAnimator != null)
            characterAnimator.PlayAttack();

        // 等打击帧
        yield return new WaitForSeconds(hitFrameDelay);

        // 打击反馈
        if (hitFeedback != null)
            hitFeedback.PlayHitFeedback();

        // 敌人受伤
        if (monsterAnimator != null)
        {
            yield return new WaitForSeconds(hurtDelay);
            monsterAnimator.PlayHurt();
        }

        // 等攻击动画结束
        if (characterAnimator != null)
            yield return new WaitUntil(() => !characterAnimator.isAttacking);

        _isAnimating = false;
    }

    /// <summary>
    /// 敌人攻击 → 玩家受伤
    /// </summary>
    private IEnumerator PlayEnemyAttackSequence()
    {
        _isAnimating = true;

        if (monsterAnimator != null)
            monsterAnimator.PlayAttack();

        yield return new WaitForSeconds(hitFrameDelay);

        if (hitFeedback != null)
            hitFeedback.PlayHitFeedback();

        if (characterAnimator != null)
        {
            yield return new WaitForSeconds(hurtDelay);
            characterAnimator.PlayHurt();
        }

        if (monsterAnimator != null)
            yield return new WaitUntil(() => !monsterAnimator.isAttacking);

        _isAnimating = false;
    }
}
