using UnityEngine;

/// <summary>
/// 主界面流程控制：开始界面 → 模式选择界面 → 排行榜面板。
/// 由 Tools/轮回牌局/重构模式选择界面 自动生成并绑定引用。
/// </summary>
public class ModeSelectController : MonoBehaviour
{
    [Header("界面")]
    public GameObject startScreen;
    public GameObject modeSelectScreen;

    [Header("排行榜入口与面板")]
    public GameObject leaderboardEntry;
    public GameObject leaderboardPanel;
    public GameObject leaderboardMask;

    [Header("音效")]
    public AudioSource audioSource;
    public AudioClip clickClip;

    private void Awake()
    {
        // 若从选人界面点「返回」跳回来，直接进入「选择模式」界面（一次性标记，用完即清）。
        bool goMode = SceneJumpController.OpenModeSelectOnNextSceneLoad;
        SceneJumpController.OpenModeSelectOnNextSceneLoad = false;

        if (goMode && modeSelectScreen != null)
        {
            if (startScreen != null) startScreen.SetActive(false);
            modeSelectScreen.SetActive(true);
            if (leaderboardPanel != null) leaderboardPanel.SetActive(false);
            if (leaderboardMask != null) leaderboardMask.SetActive(false);
            if (leaderboardEntry != null) leaderboardEntry.SetActive(true);
            Debug.Log("[ModeSelect] 从选人界面返回，直接进入选择模式界面。");
            return;
        }

        if (modeSelectScreen != null) modeSelectScreen.SetActive(false);
        if (leaderboardPanel != null) leaderboardPanel.SetActive(false);
        if (leaderboardEntry != null) leaderboardEntry.SetActive(true);
        if (leaderboardMask != null) leaderboardMask.SetActive(false);
    }

    /// <summary>开始界面点「模式」：进入模式选择。</summary>
    public void OpenModeSelect()
    {
        PlayClick();
        if (startScreen != null) startScreen.SetActive(false);
        if (modeSelectScreen != null) modeSelectScreen.SetActive(true);
        CloseLeaderboard();
    }

    /// <summary>模式界面点「返回」：回到开始界面。</summary>
    public void CloseModeSelect()
    {
        PlayClick();
        if (modeSelectScreen != null) modeSelectScreen.SetActive(false);
        if (startScreen != null) startScreen.SetActive(true);
    }

    /// <summary>点小排行榜入口：展开大面板。</summary>
    public void OpenLeaderboard()
    {
        PlayClick();
        if (leaderboardEntry != null) leaderboardEntry.SetActive(false);
        if (leaderboardMask != null)
        {
            leaderboardMask.SetActive(true);
            leaderboardMask.transform.SetAsLastSibling();
        }
        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(true);
            leaderboardPanel.transform.SetAsLastSibling();
        }
    }

    /// <summary>关闭大面板：恢复小入口。</summary>
    public void CloseLeaderboard()
    {
        if (leaderboardPanel != null) leaderboardPanel.SetActive(false);
        if (leaderboardMask != null) leaderboardMask.SetActive(false);
        if (leaderboardEntry != null) leaderboardEntry.SetActive(true);
    }

    public void SelectCasual() { SelectMode("娱乐"); }

    public void SelectRanked() { SelectMode("排位"); }

    private void SelectMode(string mode)
    {
        PlayClick();
        Debug.Log("[ModeSelect] 选择模式：" + mode);
        // 沿用原「开始」按钮的行为：进入选人界面。后续可在这里区分两种模式。
        SceneJumpController.JumpToScene("CharacterSelect");
    }

    private void PlayClick()
    {
        if (audioSource != null && clickClip != null)
            audioSource.PlayOneShot(clickClip);
    }
}
