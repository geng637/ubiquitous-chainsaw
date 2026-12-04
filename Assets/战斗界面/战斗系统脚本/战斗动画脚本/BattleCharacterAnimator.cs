using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 战斗角色（玩家/怪物）动画控制器
/// 挂载在角色立绘/敌人立绘GameObject上
/// </summary>
[RequireComponent(typeof(Animator))]
public class BattleCharacterAnimator : MonoBehaviour
{
    [Header("组件引用")]
    [Tooltip("Animator组件，如果为空会自动获取")]
    public Animator animator;

    [Tooltip("Image组件（用于闪白效果），如果为空会自动获取")]
    public Image image;

    [Header("闪白效果设置")]
    [Tooltip("被击中时闪白持续时间（秒）")]
    public float flashWhiteDuration = 0.15f;

    [Tooltip("被击中时闪白颜色")]
    public Color flashWhiteColor = Color.white;

    [Header("状态")]
    [Tooltip("当前是否正在播放攻击动画")]
    public bool isAttacking;

    [Tooltip("当前是否正在播放受伤动画")]
    public bool isHurting;

    // 原始颜色缓存
    private Color originalColor;
    private bool hasCachedOriginalColor;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        if (image == null)
            image = GetComponent<Image>();

        CacheOriginalColor();
    }

    /// <summary>
    /// 缓存原始颜色
    /// </summary>
    private void CacheOriginalColor()
    {
        if (image != null && !hasCachedOriginalColor)
        {
            originalColor = image.color;
            hasCachedOriginalColor = true;
        }
    }

    /// <summary>
    /// 触发攻击动画
    /// </summary>
    public void PlayAttack()
    {
        if (animator == null)
        {
            Debug.LogWarning("Animator组件未找到，无法播放攻击动画");
            return;
        }

        if (isAttacking)
        {
            Debug.LogWarning("已经在播放攻击动画中，忽略重复触发");
            return;
        }

        // 重置触发器，确保可以再次触发
        animator.ResetTrigger("AttackTrigger");
        animator.SetTrigger("AttackTrigger");

        isAttacking = true;
        StartCoroutine(AttackCooldown());
    }

    /// <summary>
    /// 攻击动画冷却（等待动画播放完毕）
    /// </summary>
    private IEnumerator AttackCooldown()
    {
        // 先等待真正进入 Attack 状态（Trigger 到状态切换之间有过渡帧，不能当成已结束）
        float enterTimeout = 0.5f;
        while (enterTimeout > 0f &&
               !animator.GetCurrentAnimatorStateInfo(0).IsName("Attack"))
        {
            enterTimeout -= Time.deltaTime;
            yield return null;
        }

        // 再等待 Attack 播放完毕（切回 Idle 或播放到结尾都算结束）
        while (true)
        {
            var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            if (!stateInfo.IsName("Attack") || stateInfo.normalizedTime >= 1f)
            {
                break;
            }
            yield return null;
        }

        isAttacking = false;
    }

    /// <summary>
    /// 触发受伤动画
    /// </summary>
    public void PlayHurt()
    {
        if (animator == null)
        {
            Debug.LogWarning("Animator组件未找到，无法播放受伤动画");
            return;
        }

        // 如果正在攻击，等攻击结束再播放受伤
        if (isAttacking)
        {
            StartCoroutine(PlayHurtAfterAttack());
            return;
        }

        DoPlayHurt();
    }

    /// <summary>
    /// 等待攻击结束后播放受伤
    /// </summary>
    private IEnumerator PlayHurtAfterAttack()
    {
        yield return new WaitUntil(() => !isAttacking);
        DoPlayHurt();
    }

    /// <summary>
    /// 实际执行受伤动画
    /// </summary>
    private void DoPlayHurt()
    {
        animator.ResetTrigger("HurtTrigger");
        animator.SetTrigger("HurtTrigger");

        isHurting = true;

        // 闪白效果
        StartCoroutine(FlashWhite());

        // 等待Hurt状态播放完毕
        StartCoroutine(HurtCooldown());
    }

    /// <summary>
    /// 闪白效果协程
    /// </summary>
    private IEnumerator FlashWhite()
    {
        if (image == null) yield break;

        CacheOriginalColor();

        // 设置白色
        image.color = flashWhiteColor;

        // 短暂停留
        yield return new WaitForSeconds(flashWhiteDuration);

        // 恢复原始颜色
        image.color = originalColor;
    }

    /// <summary>
    /// 受伤动画冷却
    /// </summary>
    private IEnumerator HurtCooldown()
    {
        while (true)
        {
            var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            if (!stateInfo.IsName("Hurt"))
            {
                break;
            }
            yield return null;
        }

        isHurting = false;
    }

    /// <summary>
    /// 强制重置到Idle状态（可用于回合结束时）
    /// </summary>
    public void ResetToIdle()
    {
        if (animator == null) return;

        animator.ResetTrigger("AttackTrigger");
        animator.ResetTrigger("HurtTrigger");
        animator.Play("Idle", 0, 0f);

        isAttacking = false;
        isHurting = false;

        // 恢复颜色
        if (image != null && hasCachedOriginalColor)
        {
            image.color = originalColor;
        }
    }
}
