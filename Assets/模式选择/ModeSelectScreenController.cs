using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 独立「选择模式」场景的流程控制：
/// 闯关 / 无限 → 选人界面；排行榜 → 榜单场景；返回 → 开始界面。
/// 由 Tools &gt; 轮回牌局 &gt; 生成独立选择模式场景 生成并绑定引用。
/// </summary>
public class ModeSelectScreenController : MonoBehaviour
{
    public const string SceneName = "ModeSelectScreen";
    public const string StartSceneName = "SampleScene";
    public const string CharacterSelectSceneName = "CharacterSelect";
    public const string LeaderboardSceneName = "LeaderboardScreen";
    public const string PvesceneName = "双人PVE";

    private void Start()
    {
        BindSettingsButton();
    }

    /// <summary>设置齿轮在运行时绑定音量设置面板，避免场景中静态方法监听丢失目标。</summary>
    private void BindSettingsButton()
    {
        Button[] buttons = FindObjectsOfType<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name != "设置") continue;
            buttons[i].onClick.AddListener(AudioSettingsPanel.Show);
        }
    }

    private void Update()
    {
        // 设置面板打开时 Esc 先由面板自己处理，不退出当前界面
        if (Input.GetKeyDown(KeyCode.Escape) && !AudioSettingsPanel.IsOpen) CloseModeSelect();
    }

    public void SelectCasual() { SelectMode("闯关"); }

    public void SelectRanked() { SelectMode("无限"); }

    /// <summary>联机按钮：弹出邀请好友面板（创建/加入房间）。</summary>
    public void SelectPVE()
    {
        if (!ApiClient.Instance.IsLoggedIn)
        {
            LoginScreen.Show();
            return;
        }
        Debug.Log("[ModeSelect] 弹出邀请好友面板");
        RoomPanel.Show();
    }

    /// <summary>右上角排行榜入口：进入独立的排行榜场景。</summary>
    public void OpenLeaderboard()
    {
        if (!ApiClient.Instance.IsLoggedIn)
        {
            LoginScreen.Show();
            return;
        }
        SceneJumpController.JumpToScene(LeaderboardSceneName);
    }

    /// <summary>左上角返回：回到开始界面（主菜单）。</summary>
    public void CloseModeSelect()
    {
        SceneJumpController.JumpToScene(StartSceneName);
    }

    /// <summary>双人 PVE 场景里的返回按钮：回到模式选择界面。</summary>
    public void BackToModeSelect()
    {
        SceneJumpController.JumpToScene(SceneName);
    }

    /// <summary>双人 PVE 选人完成后点「开始」：进入双人 2v1 战斗场景。</summary>
    public void StartPveBattle()
    {
        Debug.Log("[双人PVE] 进入 2v1 战斗");
        BattleRunState.CoopMode = true;
        // 复用 NormalStage 战斗场景，由 CoopBattleScreen 接管渲染 2 玩家 vs 1 怪物
        SceneJumpController.JumpToScene("NormalStage");
    }

    private void SelectMode(string mode)
    {
        BattleRunState.CoopMode = false;
        Debug.Log("[ModeSelect] 选择模式：" + mode);
        // 记录本局玩法：选「无限」时击败 BOSS 后不结束，而是重置地图继续下一轮。
        BattleRunState.IsEndless = mode == "无限";

        // 选「无限」时先检测当前账号有没有未完成的自动存档：
        // 有则弹续玩面板（继续→读档进地图 / 重开→删档后进选人），并中止本次选人流程，
        // 否则直接走进 CharacterSelect → StartRun 会把存档删掉，无法续玩。
        if (mode == "无限")
        {
            bool prompted = EndlessResumePrompt.TryShow(
                () =>
                {
                    SaveSystem.LoadAutoSave();
                    SceneJumpController.JumpToScene("MapScreen");
                },
                () =>
                {
                    SceneJumpController.JumpToScene(CharacterSelectSceneName);
                });
            if (prompted) return;
        }

        SceneJumpController.JumpToScene(CharacterSelectSceneName);
    }
}
