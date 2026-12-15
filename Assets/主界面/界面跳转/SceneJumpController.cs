using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 通用场景跳转控制器（界面跳转）。
/// 用法：挂在按钮所在的 GameObject 上，把 Button 的 OnClick 绑定到 JumpToTargetScene()，
/// 目标场景名在 Inspector 的「目标场景」中填写。
/// 以后新增其他界面跳转时，直接复用本组件、改一下场景名即可，无需再写新脚本；
/// 也可以在任意脚本中调用静态方法 SceneJumpController.JumpToScene("场景名")。
/// </summary>
[DisallowMultipleComponent]
public class SceneJumpController : MonoBehaviour
{
    [Header("目标场景")]
    [Tooltip("要跳转到的场景名称，必须与 Build Settings 场景列表中的名称一致")]
    [SerializeField] private string targetSceneName = "CharacterSelect";

    [Tooltip("点击后延迟多少秒再跳转，0 表示立即跳转（可用于播放点击音效 / 动画）")]
    [Min(0f)]
    [SerializeField] private float jumpDelay = 0f;

    [Header("跳转后打开模式选择")]
    [Tooltip("勾选后：跳转到目标场景后，把「选择模式」界面直接打开（用于选人界面返回键）。只在本次跳转生效。")]
    [SerializeField] private bool openModeSelectAfterJump = false;

    /// <summary>一次性标记：目标场景加载后由 ModeSelectController 消费，直接进入模式选择界面。</summary>
    public static bool OpenModeSelectOnNextSceneLoad;

    private bool _isJumping;
    private long _enabledAtTicks;

    void Awake()
    {
        Debug.Log("[SceneJumpController] Awake on " + gameObject.name
                  + " → targetScene=\"" + targetSceneName
                  + "\" jumpDelay=" + jumpDelay, this);
    }

    void OnEnable()
    {
        _enabledAtTicks = System.DateTime.UtcNow.Ticks;
    }

    /// <summary>目标场景名，运行时修改后下次点击生效。</summary>
    public string TargetSceneName
    {
        get { return targetSceneName; }
        set { targetSceneName = value; }
    }

    /// <summary>是否已触发跳转，用于防止重复点击。</summary>
    public bool IsJumping
    {
        get { return _isJumping; }
    }

    /// <summary>
    /// 跳转到 Inspector 中配置的目标场景。
    /// 在 Button 的 OnClick 列表中绑定本方法即可。
    /// </summary>
    public void JumpToTargetScene()
    {
        // 场景刚加载完的一瞬间屏蔽点击：避免上一次点击在切换后被新场景的同位置按钮重复接收，
        // 出现「点开始进选人界面又立刻弹回来」的假象。
        long sinceTicks = System.DateTime.UtcNow.Ticks - _enabledAtTicks;
        if (sinceTicks < System.TimeSpan.TicksPerMillisecond * 250L) return;

        Debug.Log("[SceneJumpController] JumpToTargetScene() 被调用 → \""
                  + targetSceneName + "\"", this);
        JumpTo(targetSceneName, jumpDelay);
    }

    /// <summary>
    /// 跳转到指定场景（供 UnityEvent 传参或代码调用）。
    /// </summary>
    public void JumpTo(string sceneName)
    {
        JumpTo(sceneName, jumpDelay);
    }

    /// <summary>
    /// 跳转到指定场景，可自定义延迟时间。
    /// </summary>
    public void JumpTo(string sceneName, float delay)
    {
        if (_isJumping) return;

        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("[SceneJumpController] 目标场景名为空，已取消跳转。", this);
            return;
        }

        _isJumping = true;

        // 选人界面「返回」等按钮：跳转后直接进入「选择模式」界面，而不是主界面。
        if (openModeSelectAfterJump)
            OpenModeSelectOnNextSceneLoad = true;

        if (delay > 0f)
            StartCoroutine(JumpAfterDelay(sceneName, delay));
        else
            LoadScene(sceneName);
    }

    private IEnumerator JumpAfterDelay(string sceneName, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        LoadScene(sceneName);
    }

    private void LoadScene(string sceneName)
    {
        // 场景未加入 Build Settings 时给出明确提示，而不是静默失败
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneJumpController] 场景 \"" + sceneName + "\" 未加入 Build Settings，无法跳转。", this);
            _isJumping = false;
            return;
        }

        // 从营地等节点界面点「前进」回到地图，视为已经通过当前节点
        if (sceneName == "MapScreen" && BattleRunState.HasRun && BattleRunState.CurrentNodeId >= 0)
        {
            BattleRunState.NodeCleared = true;
        }

        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    /// 退出游戏：打包后关闭程序；在编辑器里停止播放，方便测试退出按钮。
    /// 在 Button 的 OnClick 列表中绑定本方法即可。
    /// </summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// 静态便捷方法，任意脚本中都可以直接调用，例如：
    /// SceneJumpController.JumpToScene("CharacterSelect");
    /// </summary>
    public static void JumpToScene(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
    }
}
