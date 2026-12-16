using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 开始界面的流程控制：点「模式」进入独立的「选择模式」场景（ModeSelectScreen）。
/// 若一次性标记被设置（从选人界面 / 排行榜 / 设置面板返回），加载后也直接进入该场景。
/// </summary>
public class ModeSelectController : MonoBehaviour
{
    private void Awake()
    {
        bool goMode = SceneJumpController.OpenModeSelectOnNextSceneLoad;
        SceneJumpController.OpenModeSelectOnNextSceneLoad = false;

        if (goMode) SceneManager.LoadScene(ModeSelectScreenController.SceneName);
    }

    /// <summary>开始界面点「模式」：进入独立的选择模式场景。</summary>
    public void OpenModeSelect()
    {
        SceneManager.LoadScene(ModeSelectScreenController.SceneName);
    }
}
