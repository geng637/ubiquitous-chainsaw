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
    private string _opponentCharacter; // 队友已确认的角色："Tia" / "YaYa"

    private void Start()
    {
        if (!BattleRunState.CoopMode) return;

        // 联机合作模式：把「下一步」按钮标成「确定」，并开始轮询队友已选角色
        var label = GetComponentInChildren<TMP_Text>(true);
        if (label != null && label.text.Contains("下一步"))
        {
            label.text = "确定";
        }
        else
        {
            // 原按钮是图片按钮（文字烘焙在贴图里），叠加一个清晰的「确定」标签
            var go = new GameObject("确定标签", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_Text source = FindObjectOfType<TMP_Text>(true);
            if (source != null && source.font != null) tmp.font = source.font;
            tmp.text = "确定";
            tmp.fontSize = 30f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.98f, 0.88f, 0.55f);
            tmp.raycastTarget = false;
        }

        if (!string.IsNullOrEmpty(BattleRunState.CoopRoomId))
            StartCoroutine(PollCoopRoomRoutine());
    }

    /// <summary>轮询房间状态，若队友已确认角色则禁用对应卡片，实现两人不能选同一角色。</summary>
    private IEnumerator PollCoopRoomRoutine()
    {
        yield return new WaitForSeconds(0.2f);
        while (true)
        {
            bool got = false;
            string opp = null;
            ApiClient.Instance.GetRoomState(BattleRunState.CoopRoomId, state =>
            {
                got = true;
                opp = ExtractOpponentCharacter(state);
            }, err => { got = true; });
            yield return new WaitUntil(() => got);
            ApplyOpponentCharacter(opp);
            yield return new WaitForSeconds(1.5f);
        }
    }

    /// <summary>从房间状态中找出队友（非本机用户）已确认的角色。</summary>
    private string ExtractOpponentCharacter(ApiClient.RoomState state)
    {
        if (state == null) return null;
        long myId = ApiClient.Instance.CurrentUser != null ? ApiClient.Instance.CurrentUser.id : -1;
        if (state.players != null)
        {
            foreach (var p in state.players)
            {
                if (p == null) continue;
                if (myId > 0 && p.userId == myId) continue;
                if (!string.IsNullOrEmpty(p.character)) return p.character;
            }
        }
        // 兜底：按 hostId 判断本机是 p1 还是 p2，取对方角色字段
        if (!string.IsNullOrEmpty(state.p1Character) || !string.IsNullOrEmpty(state.p2Character))
        {
            bool iAmHost = myId > 0 && state.hostId == myId;
            string oppChar = iAmHost ? state.p2Character : state.p1Character;
            if (!string.IsNullOrEmpty(oppChar)) return oppChar;
        }
        return null;
    }

    /// <summary>根据队友已选角色禁用对应卡片；若本机当前撞车则自动切到另一角色。</summary>
    private void ApplyOpponentCharacter(string opp)
    {
        _opponentCharacter = opp;
        if (switcher == null) switcher = FindObjectOfType<CharacterSelectSwitcher>();
        if (switcher == null || switcher.categories == null) return;

        // 下标：0=女生(钥鸦 YaYa)，1=男生(缇亚 Tia)，2=未知(不可选)
        int takenIndex = -1;
        if (opp == "YaYa") takenIndex = 0;
        else if (opp == "Tia") takenIndex = 1;

        for (int i = 0; i < switcher.categories.Length; i++)
        {
            var c = switcher.categories[i];
            if (c == null || c.selectButton == null) continue;
            c.selectButton.interactable = (i != 2) && (i != takenIndex);
        }

        string takenName = opp == "Tia" ? "缇亚" : (opp == "YaYa" ? "钥鸦" : null);
        if (takenIndex >= 0 && switcher.CurrentIndex == takenIndex)
        {
            int alt = takenIndex == 0 ? 1 : 0;
            switcher.Select(alt);
            ShowStatus("队友已选 " + takenName + "，你只能选 " + (alt == 0 ? "钥鸦" : "缇亚"));
        }
        else if (takenName != null)
        {
            ShowStatus("队友已选 " + takenName);
        }
    }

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

        // 联机房间模式：点「确定」先校验角色未被队友占用，再提交到服务端并进入 2v1 战斗
        if (BattleRunState.CoopMode)
        {
            StartCoroutine(ConfirmCoopCharacterRoutine(selectedCharacter, charName));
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

    /// <summary>联机合作：确认角色未被队友占用 → 提交服务端 → 进入 2v1 战斗。</summary>
    private IEnumerator ConfirmCoopCharacterRoutine(BattleCharacter character, string charName)
    {
        if (_starting) yield break;
        _starting = true;
        Button nextButton = GetComponent<Button>();
        if (nextButton != null) nextButton.interactable = false;

        string charKey = character.ToString(); // "Tia" / "YaYa"

        // 提交前再拉一次房间状态，确认队友尚未占用该角色
        if (!string.IsNullOrEmpty(BattleRunState.CoopRoomId))
        {
            bool got = false;
            string opp = null;
            ApiClient.Instance.GetRoomState(BattleRunState.CoopRoomId, state =>
            {
                got = true;
                opp = ExtractOpponentCharacter(state);
            }, err => { got = true; });
            yield return new WaitUntil(() => got);
            if (opp == charKey)
            {
                ShowStatus("该角色已被队友选择，请选另一个");
                _starting = false;
                if (nextButton != null) nextButton.interactable = true;
                yield break;
            }
        }

        bool submitted = string.IsNullOrEmpty(BattleRunState.CoopRoomId);
        string submitError = null;
        if (!submitted)
        {
            ShowStatus("正在确认 " + charName + "...");
            ApiClient.Instance.SelectCharacter(BattleRunState.CoopRoomId, charKey,
                () => submitted = true,
                msg => { submitError = msg; submitted = true; });
            yield return new WaitUntil(() => submitted);
        }

        if (!string.IsNullOrEmpty(submitError))
        {
            // 服务端已做互斥校验（返回 success:false）：立刻同步队友已选角色、
            // 禁用对应卡片并自动切到另一个可用角色，避免撞车后还要等下一轮轮询。
            bool refreshed = false;
            if (!string.IsNullOrEmpty(BattleRunState.CoopRoomId))
            {
                ApiClient.Instance.GetRoomState(BattleRunState.CoopRoomId, state =>
                {
                    refreshed = true;
                    ApplyOpponentCharacter(ExtractOpponentCharacter(state));
                }, err => { refreshed = true; });
                yield return new WaitUntil(() => refreshed);
            }
            ShowStatus("确认角色失败：" + submitError + "，已为你切换可用角色");
            _starting = false;
            if (nextButton != null) nextButton.interactable = true;
            yield break;
        }

        BattleRunState.Character = character;
        if (string.IsNullOrEmpty(BattleRunState.CoopRoomId))
        {
            // 本地双人 PVE 入口：直接进入
            Debug.Log("[CharacterSelectNextButton] 双人合作模式(本地)：确认角色 " + charName + "，进入 2v1 战斗");
            SceneManager.LoadScene("NormalStage");
            yield break;
        }

        // 联机房间：等双方都确认角色后一起进入战斗，避免一先一后导致动作流起点不一致
        Debug.Log("[CharacterSelectNextButton] 双人合作模式(联机)：已确认 " + charName + "，等待队友确认后一起进入");
        ShowStatus("已确认 " + charName + "，等待队友确认后一起进入战斗...");
        StartCoroutine(WaitBothReadyAndEnterRoutine());
    }

    /// <summary>轮询房间状态，直到 p1Character 与 p2Character 都已确认，两端一起进入战斗。</summary>
    private IEnumerator WaitBothReadyAndEnterRoutine()
    {
        const float timeout = 120f;
        float elapsed = 0f;
        while (elapsed < timeout)
        {
            bool got = false;
            bool bothReady = false;
            ApiClient.Instance.GetRoomState(BattleRunState.CoopRoomId, state =>
            {
                got = true;
                bothReady = state != null
                    && !string.IsNullOrEmpty(state.p1Character)
                    && !string.IsNullOrEmpty(state.p2Character);
            }, err => { got = true; });
            yield return new WaitUntil(() => got);
            if (bothReady)
            {
                Debug.Log("[CharacterSelectNextButton] 双方角色已确认，一起进入 2v1 战斗");
                SceneManager.LoadScene("NormalStage");
                yield break;
            }
            yield return new WaitForSeconds(0.5f);
            elapsed += 0.5f;
        }
        ShowStatus("等待队友超时，请确认队友已加入房间");
        _starting = false;
        Button nextButton = GetComponent<Button>();
        if (nextButton != null) nextButton.interactable = true;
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
