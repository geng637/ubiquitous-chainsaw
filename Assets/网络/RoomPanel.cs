using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 邀请好友面板：创建房间 / 输入房间号加入。
/// 风格与游戏棕金主题一致。
/// </summary>
public class RoomPanel : MonoBehaviour
{
    public static void Show()
    {
        var existing = FindObjectOfType<RoomPanel>();
        if (existing != null) return;

        var canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            var canvasObj = new GameObject("[RoomCanvas]");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        var panelObj = new GameObject("RoomPanel");
        panelObj.transform.SetParent(canvas.transform, false);
        var panel = panelObj.AddComponent<RoomPanel>();
        panel.BuildUI();
    }

    private TextMeshProUGUI _statusText;
    private TMP_InputField _joinInput;
    private Button _startBtn;

    private void BuildUI()
    {
        var rect = gameObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        // 背景遮罩
        var bg = gameObject.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.75f);

        // 面板 600x560
        var box = new GameObject("Box");
        box.transform.SetParent(transform, false);
        var boxRect = box.AddComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(600, 560);
        boxRect.anchoredPosition = Vector2.zero;
        var boxImg = box.AddComponent<Image>();
        boxImg.color = new Color(0.16f, 0.11f, 0.07f, 0.98f);
        var outline = box.AddComponent<Outline>();
        outline.effectColor = new Color(0.80f, 0.64f, 0.34f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);

        // 标题
        var titleObj = new GameObject("Title");
        titleObj.transform.SetParent(box.transform, false);
        var titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(500, 70);
        titleRect.anchoredPosition = new Vector2(0, -35);
        var title = titleObj.AddComponent<TextMeshProUGUI>();
        title.text = "邀请好友";
        title.fontSize = 40;
        title.alignment = TextAlignmentOptions.Center;
        title.color = new Color(0.92f, 0.78f, 0.46f);
        title.fontStyle = FontStyles.Bold;

        // 状态文字
        _statusText = CreateLabel(box.transform, "Status", "", new Vector2(0, 80), new Vector2(520, 50), 24, new Color(0.95f, 0.90f, 0.80f));

        // 输入框
        _joinInput = CreateInput(box.transform, "JoinInput", "输入房间号加入", new Vector2(0, 20));

        // 创建房间按钮
        var createBtn = CreateButton(box.transform, "CreateBtn", "创建房间", new Vector2(0, -70), new Color(0.45f, 0.30f, 0.16f, 1f));
        createBtn.onClick.AddListener(OnCreateRoom);

        // 加入房间按钮
        var joinBtn = CreateButton(box.transform, "JoinBtn", "加入房间", new Vector2(0, -160), new Color(0.45f, 0.30f, 0.16f, 1f));
        joinBtn.onClick.AddListener(OnJoinRoom);

        // 开始选人按钮（好友加入后手动点，默认禁用）
        var startBtn = CreateButton(box.transform, "StartBtn", "好友已加入，开始选人", new Vector2(0, -250), new Color(0.2f, 0.5f, 0.3f, 1f));
        startBtn.interactable = false; // 默认禁用
        startBtn.onClick.AddListener(() =>
        {
            Destroy(gameObject);
            UnityEngine.SceneManagement.SceneManager.LoadScene("CharacterSelect");
        });
        _startBtn = startBtn;
    }

    private void OnCreateRoom()
    {
        _statusText.text = "正在创建房间...";
        ApiClient.Instance.CreateRoom(roomId =>
        {
            _statusText.text = "房间号: " + roomId + "\n等待好友加入...";
            // 开始轮询房间状态
            StartCoroutine(PollRoomState(roomId));
        }, err =>
        {
            _statusText.text = "创建失败: " + err;
        });
    }

    private System.Collections.IEnumerator PollRoomState(string roomId)
    {
        Debug.Log("[RoomPanel] 开始轮询房间状态, roomId=" + roomId);
        int pollCount = 0;
        while (true)
        {
            yield return new WaitForSeconds(2f);
            pollCount++;
            bool joined = false;
            bool gotResponse = false;
            ApiClient.Instance.GetRoomState(roomId, state =>
            {
                gotResponse = true;
                int playerCount = state == null ? 0 : state.playerCount;
                if (state != null && state.players != null && state.players.Count > playerCount)
                    playerCount = state.players.Count;
                Debug.Log("[RoomPanel] 轮询 #" + pollCount + " 成功: playerCount=" + playerCount
                    + " status=" + (state == null ? "null" : state.status)
                    + " p2Hp=" + (state == null ? "null" : state.p2Hp.ToString()));
                // 服务端用 playerCount / players 表示房间人数；p2Hp 仅作旧版兼容
                if (state != null && (playerCount >= 2 || state.p2Hp > 0))
                {
                    joined = true;
                }
            }, err =>
            {
                gotResponse = true;
                Debug.LogWarning("[RoomPanel] 轮询 #" + pollCount + " 失败: " + err);
            });
            yield return new WaitUntil(() => gotResponse);
            if (joined)
            {
                _statusText.text = "好友已加入！请选择角色...";
                if (_startBtn != null) _startBtn.interactable = true;
                Debug.Log("[RoomPanel] 检测到好友加入，跳到选人界面");
                yield return new WaitForSeconds(1.5f);
                Destroy(gameObject);
                UnityEngine.SceneManagement.SceneManager.LoadScene("CharacterSelect");
                yield break;
            }
        }
    }

    private void OnJoinRoom()
    {
        string roomId = _joinInput.text.Trim();
        if (string.IsNullOrEmpty(roomId))
        {
            _statusText.text = "请输入房间号";
            return;
        }
        _statusText.text = "正在加入...";
        ApiClient.Instance.JoinRoom(roomId, resp =>
        {
            if (resp.success)
            {
                _statusText.text = "已加入 " + resp.player2Name + " 的房间\n请选择角色...";
                // 1.5 秒后跳到选人界面
                StartCoroutine(JoinAndGoToSelect());
            }
            else
            {
                _statusText.text = resp.message ?? "加入失败";
            }
        }, err =>
        {
            _statusText.text = "加入失败: " + err;
        });
    }

    private System.Collections.IEnumerator JoinAndGoToSelect()
    {
        yield return new WaitForSeconds(1.5f);
        Destroy(gameObject);
        UnityEngine.SceneManagement.SceneManager.LoadScene("CharacterSelect");
    }

    private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, Vector2 anchoredPos, Vector2 size, float fontSize, Color color)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;
        var tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        return tmp;
    }

    private static TMP_InputField CreateInput(Transform parent, string name, string placeholder, Vector2 anchoredPos)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(400, 50);
        rt.anchoredPosition = anchoredPos;
        var img = obj.AddComponent<Image>();
        img.color = new Color(0.9f, 0.85f, 0.75f, 0.3f);

        // 文本组件
        var textObj = new GameObject("Text");
        textObj.transform.SetParent(obj.transform, false);
        var textRt = textObj.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.sizeDelta = new Vector2(-10, -10);
        var textTmp = textObj.AddComponent<TextMeshProUGUI>();
        textTmp.fontSize = 22;
        textTmp.alignment = TextAlignmentOptions.Left;
        textTmp.color = Color.white;

        // 占位符
        var phObj = new GameObject("Placeholder");
        phObj.transform.SetParent(obj.transform, false);
        var phRt = phObj.AddComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero;
        phRt.anchorMax = Vector2.one;
        phRt.sizeDelta = new Vector2(-10, -10);
        var phTmp = phObj.AddComponent<TextMeshProUGUI>();
        phTmp.text = placeholder;
        phTmp.fontSize = 22;
        phTmp.alignment = TextAlignmentOptions.Left;
        phTmp.color = new Color(0.7f, 0.7f, 0.7f, 0.5f);

        var input = obj.AddComponent<TMP_InputField>();
        input.targetGraphic = img;
        input.textComponent = textTmp;
        input.placeholder = phTmp;
        return input;
    }

    private static Button CreateButton(Transform parent, string name, string text, Vector2 anchoredPos, Color color)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(320, 70);
        rt.anchoredPosition = anchoredPos;
        var img = obj.AddComponent<Image>();
        img.color = color;
        var btn = obj.AddComponent<Button>();

        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(obj.transform, false);
        var labelRt = labelObj.AddComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.sizeDelta = Vector2.zero;
        var label = labelObj.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 26;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.95f, 0.90f, 0.80f);
        return btn;
    }
}
