using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 选人界面「下一步」按钮：保存所选角色并进入地图。
/// 女生(下标 0)=钥鸦，男生(下标 1)=缇亚，未知(下标 2)不可进入。
/// </summary>
public class CharacterSelectNextButton : MonoBehaviour
{
    [Header("选人切换器（留空则自动查找）")]
    public CharacterSelectSwitcher switcher;

    [Header("目标场景")]
    public string nextSceneName = "MapScreen";

    private bool _starting;
    private TMP_Text _statusText;

    public void GoNext()
    {
        if (_starting) return;
        if (switcher == null)
        {
            switcher = FindObjectOfType<CharacterSelectSwitcher>();
        }

        if (switcher == null)
        {
            Debug.LogError("[CharacterSelectNextButton] 找不到 CharacterSelectSwitcher。");
            return;
        }

        BattleCharacter selectedCharacter;
        string charName;
        string spritePath;
        switch (switcher.CurrentIndex)
        {
            case 0:
                selectedCharacter = BattleCharacter.YaYa;
                charName = "开锁人·钥鸦";
                spritePath = "Assets/双人pve/角色卡_开锁人钥鸦_三角底.png";
                break;
            case 1:
                selectedCharacter = BattleCharacter.Tia;
                charName = "提灯人·缇亚";
                spritePath = "Assets/双人pve/角色卡_提灯人缇亚_三角底.png";
                break;
            default:
                Debug.LogWarning("[CharacterSelectNextButton] 该角色尚未开放。");
                ShowStatus("该角色尚未开放");
                return;
        }

        // 如果是从双人 PVE 跳转过来的 → 跳回双人 PVE 场景，不创建对局
        if (PveRunState.PendingSlot >= 0)
        {
            PveRunState.SelectedCharacterName = charName;
            PveRunState.SelectedCharacterSpritePath = spritePath;
            Debug.Log("[CharacterSelectNextButton] 双人PVE模式：返回双人PVE，角色=" + charName);
            SceneManager.LoadScene("双人PVE");
            return;
        }

        // 联机房间模式：两人选完角色后直接进入 2 玩家 vs 1 怪物战斗（跳过单人计时对局与地图）
        if (BattleRunState.CoopMode)
        {
            BattleRunState.Character = selectedCharacter;
            Debug.Log("[CharacterSelectNextButton] 双人合作模式：进入 2v1 战斗，房主角色=" + charName);
            SceneManager.LoadScene("NormalStage");
            return;
        }

        if (!ApiClient.Instance.IsLoggedIn)
        {
            ShowStatus("请先登录服务器账号");
            LoginScreen.Show();
            return;
        }

        AbandonPreviousTimeRun();
        _starting = true;
        Button nextButton = GetComponent<Button>();
        if (nextButton != null) nextButton.interactable = false;

        if (BattleRunState.IsEndless)
        {
            // 无限模式不走服务端计时；它的成绩只在战败放弃时结算到积分榜。
            BattleRunState.StartRun(selectedCharacter);
            Debug.Log("[CharacterSelectNextButton] 选择 " + BattleRunState.Character
                      + "，进入 " + nextSceneName);
            SceneManager.LoadScene(nextSceneName);
            return;
        }

        ShowStatus("正在连接服务器，创建计时对局...");
        StartCoroutine(StartTimeRunRoutine(selectedCharacter));
    }

    private IEnumerator StartTimeRunRoutine(BattleCharacter character)
    {
        bool succeeded = false;
        string error = null;
        StartRunResponse response = null;
        yield return ApiClient.Instance.StartTimeRun(GameInfo.CharacterId(character), 0,
            result => { response = result; succeeded = true; },
            message => error = message);

        if (succeeded && response != null && !string.IsNullOrEmpty(response.runId))
        {
            BattleRunState.StartRun(character);
            BattleRunState.TimeRunId = response.runId;
            BattleRunState.TimeRunStartedAtMs = response.startedAtMs;
            BattleRunState.TimeRunSeasonId = response.seasonId ?? string.Empty;
            BattleRunState.MapSeed = response.seed;
            BattleRunState.HasServerSeed = true;
            Debug.Log("[CharacterSelectNextButton] 服务端计时局已创建 " + response.runId
                      + "，seed=" + response.seed + "，进入 " + nextSceneName);
            SceneManager.LoadScene(nextSceneName);
            yield break;
        }

        _starting = false;
        Button nextButton = GetComponent<Button>();
        if (nextButton != null) nextButton.interactable = true;
        ShowStatus("无法创建计时对局：" + (string.IsNullOrEmpty(error) ? "服务器返回数据不完整" : error));
    }

    private void AbandonPreviousTimeRun()
    {
        if (string.IsNullOrEmpty(BattleRunState.TimeRunId)) return;
        ApiClient.Instance.AbandonTimeRun(BattleRunState.TimeRunId);
        BattleRunState.TimeRunId = string.Empty;
        BattleRunState.TimeRunStartedAtMs = 0;
        BattleRunState.TimeRunSeasonId = string.Empty;
    }

    private void ShowStatus(string message)
    {
        if (_statusText == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var go = new GameObject("CharacterSelectStatus", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 70f);
            rt.sizeDelta = new Vector2(1300f, 60f);

            _statusText = go.AddComponent<TextMeshProUGUI>();
            TMP_Text source = GetComponentInChildren<TMP_Text>(true);
            if (source != null) _statusText.font = source.font;
            _statusText.fontSize = 28f;
            _statusText.alignment = TextAlignmentOptions.Center;
            _statusText.color = new Color(1f, 0.86f, 0.55f);
            _statusText.raycastTarget = false;
            _statusText.enableWordWrapping = true;
            _statusText.transform.SetAsLastSibling();
        }
        _statusText.text = message ?? string.Empty;
        _statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    /// <summary>双人PVE 模式下的返回按钮 → 回到双人PVE（不保存选中角色）</summary>
    public void BackToPveLobby()
    {
        if (PveRunState.PendingSlot >= 0)
        {
            Debug.Log("[CharacterSelectNextButton] 双人PVE模式：返回双人PVE大厅（未选中角色）");
            PveRunState.PendingSlot = -1;
            SceneManager.LoadScene("双人PVE");
        }
    }
}
