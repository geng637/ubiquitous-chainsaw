using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// demo1 服务端的 HTTP 客户端：负责 JWT、JSON 请求、错误解析，以及离线时待提交结果的持久化重试。
/// </summary>
public class ApiClient : MonoBehaviour
{
    public const string DefaultBaseUrl = "http://10.208.81.166:8080";
    private const string TokenPref = "network.auth.token";
    private const string BaseUrlPref = "network.baseUrl";
    private const string LastAccountKey = "LastAccount";
    private const string PendingEndlessAccountPref = "network.pendingEndless.account";
    private const string PendingEndlessScorePref = "network.pendingEndless.score";
    private const string PendingTimeFinishesPref = "network.pendingTimeFinishes";

    private static ApiClient _instance;
    private string _baseUrl;
    private bool _flushingEndless;
    private bool _flushingTimeFinishes;

    [Serializable]
    private class EmptyResponse
    {
    }

    [Serializable]
    private class PendingTimeFinishEntry
    {
        public string account;
        public string runId;
        public string result;
        public int floorReached;
        public bool bossDefeated;
    }

    [Serializable]
    private class PendingTimeFinishList
    {
        public List<PendingTimeFinishEntry> items = new List<PendingTimeFinishEntry>();
    }

    public static ApiClient Instance
    {
        get
        {
            EnsureInstance();
            return _instance;
        }
    }

    public static void EnsureInstance()
    {
        if (_instance != null) return;
        var go = new GameObject("[ApiClient]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ApiClient>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        Token = PlayerPrefs.GetString(TokenPref, string.Empty);
        string startupOverride = GetStartupBaseUrlOverride();
        if (!string.IsNullOrEmpty(startupOverride))
        {
            _baseUrl = startupOverride;
            PlayerPrefs.SetString(BaseUrlPref, startupOverride);
            PlayerPrefs.Save();
        }
        else
        {
            // 不读 PlayerPrefs 缓存的旧地址，直接用默认地址
            _baseUrl = DefaultBaseUrl;
        }
    }

    private GameObject _globalPausePanel;

    private void Update()
    {
        // 全局 Esc 键：任何界面按下都弹出暂停面板（继续 / 退出）
        if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
        {
            if (_globalPausePanel != null)
            {
                Destroy(_globalPausePanel);
                _globalPausePanel = null;
                return;
            }
            ShowGlobalPausePanel();
        }
    }

    private void ShowGlobalPausePanel()
    {
        // 找或建 Canvas
        var existingCanvas = FindObjectOfType<Canvas>();
        GameObject canvasObj;
        Canvas canvas;
        if (existingCanvas != null)
        {
            canvasObj = existingCanvas.gameObject;
            canvas = existingCanvas;
        }
        else
        {
            canvasObj = new GameObject("[GlobalCanvas]");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }

        var panel = new GameObject("GlobalPausePanel");
        _globalPausePanel = panel;
        panel.transform.SetParent(canvasObj.transform, false);

        var rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        // 半透明黑色背景
        var bg = panel.AddComponent<UnityEngine.UI.Image>();
        bg.color = new Color(0, 0, 0, 0.75f);

        // 面板本体
        var box = new GameObject("Box");
        box.transform.SetParent(panel.transform, false);
        var boxRect = box.AddComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(520, 420);
        boxRect.anchoredPosition = Vector2.zero;
        var boxImg = box.AddComponent<UnityEngine.UI.Image>();
        boxImg.color = new Color(0.16f, 0.11f, 0.07f, 0.98f);
        var boxOutline = box.AddComponent<UnityEngine.UI.Outline>();
        boxOutline.effectColor = new Color(0.80f, 0.64f, 0.34f, 0.9f);
        boxOutline.effectDistance = new Vector2(3f, -3f);

        // 标题
        var titleObj = new GameObject("Title");
        titleObj.transform.SetParent(box.transform, false);
        var titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(400, 100);
        titleRect.anchoredPosition = new Vector2(0, -50);
        var titleText = titleObj.AddComponent<TMPro.TextMeshProUGUI>();
        titleText.text = "游戏暂停";
        titleText.fontSize = 48;
        titleText.alignment = TMPro.TextAlignmentOptions.Center;
        titleText.color = new Color(0.92f, 0.78f, 0.46f);

        // 继续按钮（面板中心偏上）
        var contBtn = CreateButton(box.transform, "继续", new Vector2(0, 30), new Vector2(320, 80), new Color(0.45f, 0.30f, 0.16f, 1f));
        contBtn.onClick.AddListener(() =>
        {
            Destroy(_globalPausePanel);
            _globalPausePanel = null;
        });

        // 退出按钮（面板中心偏下）
        var quitBtn = CreateButton(box.transform, "退出", new Vector2(0, -90), new Vector2(320, 80), new Color(0.45f, 0.30f, 0.16f, 1f));
        quitBtn.onClick.AddListener(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }

    private static Button CreateButton(Transform parent, string text, Vector2 anchoredPos, Vector2 size, Color color)
    {
        var btnObj = new GameObject("Btn_" + text);
        btnObj.transform.SetParent(parent, false);
        var btnRect = btnObj.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.sizeDelta = size;
        btnRect.anchoredPosition = anchoredPos;
        var img = btnObj.AddComponent<UnityEngine.UI.Image>();
        img.color = color;
        var btn = btnObj.AddComponent<Button>();

        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(btnObj.transform, false);
        var labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = Vector2.zero;
        var label = labelObj.AddComponent<TMPro.TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 28;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.color = new Color(0.95f, 0.90f, 0.80f);
        return btn;
    }

    /// <summary>
    /// 界面上不再显示服务器地址输入框。跨设备时可通过环境变量 SLAY_SERVER_URL，
    /// 或启动参数 --server-url http://IP:8080（也支持 --server-url=...）覆盖默认地址。
    /// </summary>
    private static string GetStartupBaseUrlOverride()
    {
        string normalized;
        string env = Environment.GetEnvironmentVariable("SLAY_SERVER_URL");
        if (TryNormalizeBaseUrl(env, out normalized)) return normalized;

        string[] args = Environment.GetCommandLineArgs();
        const string key = "--server-url";
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
            {
                if (TryNormalizeBaseUrl(arg.Substring(key.Length + 1), out normalized)) return normalized;
            }
            else if (string.Equals(arg, key, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (TryNormalizeBaseUrl(args[i + 1], out normalized)) return normalized;
            }
        }
        return null;
    }

    public void SetAuth(AuthResponse response)
    {
        if (response == null || string.IsNullOrEmpty(response.token) || response.user == null) return;
        Token = response.token;
        PlayerPrefs.SetString(TokenPref, Token);
        ApplyCurrentUser(response.user);
        PlayerPrefs.Save();
    }

    public string Token { get; private set; } = string.Empty;
    public UserDto CurrentUser { get; private set; }
    public bool HasToken { get { return !string.IsNullOrEmpty(Token); } }
    public bool IsLoggedIn { get { return HasToken && CurrentUser != null; } }

    /// <summary>本地存档/离线榜使用的账号键，使用服务器 user.id 避免和旧的本地用户名冲突。</summary>
    public string AccountKey
    {
        get { return CurrentUser != null ? "server_" + CurrentUser.id : string.Empty; }
    }

    public string BaseUrl
    {
        get
        {
            if (string.IsNullOrEmpty(_baseUrl)) _baseUrl = PlayerPrefs.GetString(BaseUrlPref, DefaultBaseUrl);
            return NormalizeBaseUrl(_baseUrl) ?? DefaultBaseUrl;
        }
        set
        {
            string normalized;
            if (!TryNormalizeBaseUrl(value, out normalized)) return;
            _baseUrl = normalized;
            PlayerPrefs.SetString(BaseUrlPref, normalized);
            PlayerPrefs.Save();
        }
    }

    public static bool TryNormalizeBaseUrl(string value, out string normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value)) return false;
        value = value.Trim();
        Uri uri;
        if (!Uri.TryCreate(value, UriKind.Absolute, out uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        if (string.IsNullOrEmpty(uri.Host)) return false;
        normalized = value.TrimEnd('/');
        return true;
    }

    private static string NormalizeBaseUrl(string value)
    {
        string normalized;
        return TryNormalizeBaseUrl(value, out normalized) ? normalized : null;
    }

    private void ApplyCurrentUser(UserDto user)
    {
        CurrentUser = user;
        if (user != null)
        {
            PlayerPrefs.SetString(LastAccountKey, AccountKey);
            PlayerPrefs.Save();
        }
    }

    public void ClearAuth()
    {
        Token = string.Empty;
        CurrentUser = null;
        PlayerPrefs.DeleteKey(TokenPref);
        PlayerPrefs.DeleteKey(LastAccountKey);
        PlayerPrefs.Save();
    }

    // ===== 账号 =====

    public IEnumerator Register(string username, string password, string nickname,
        Action<AuthResponse> onOk, Action<string> onError)
    {
        string json = JsonUtility.ToJson(new RegisterRequest
        {
            username = username,
            password = password,
            nickname = nickname
        });
        yield return Send<AuthResponse>("POST", "/api/auth/register", json,
            r =>
            {
                SetAuth(r);
                if (onOk != null) onOk(r);
            }, onError, false);
    }

    [Serializable]
    private class RegisterRequest
    {
        public string username;
        public string password;
        public string nickname;
    }

    [Serializable]
    private class LoginRequest
    {
        public string username;
        public string password;
    }

    public IEnumerator Login(string username, string password,
        Action<AuthResponse> onOk, Action<string> onError)
    {
        yield return Send<AuthResponse>("POST", "/api/auth/login",
            JsonUtility.ToJson(new LoginRequest { username = username, password = password }),
            r =>
            {
                SetAuth(r);
                if (onOk != null) onOk(r);
            }, onError, false);
    }

    public IEnumerator FetchMe(Action<UserDto> onOk, Action<string> onError)
    {
        yield return Send<UserDto>("GET", "/api/auth/me", null,
            u =>
            {
                ApplyCurrentUser(u);
                if (onOk != null) onOk(u);
            }, onError);
    }

    // ===== 闯关模式：服务端计时 / 用时榜 =====

    public IEnumerator StartTimeRun(string characterId, int ascension,
        Action<StartRunResponse> onOk, Action<string> onError)
    {
        string json = JsonUtility.ToJson(new StartRunRequest
        {
            gameVersion = GameInfo.Version,
            characterId = characterId,
            ascension = ascension
        });
        yield return Send<StartRunResponse>("POST", "/api/runs/start", json, onOk, onError);
    }

    /// <summary>把一局结束结果放入待提交队列并立刻尝试上传；失败会在登录成功后重试。</summary>
    public void SubmitTimeRunResult(string runId, string result, int floorReached, bool bossDefeated)
    {
        if (!IsLoggedIn || string.IsNullOrEmpty(runId)) return;
        PendingTimeFinishList list = LoadPendingTimeFinishes();
        PendingTimeFinishEntry entry = list.items.Find(x => x.runId == runId);
        if (entry == null)
        {
            entry = new PendingTimeFinishEntry { runId = runId };
            list.items.Add(entry);
        }
        entry.account = AccountKey;
        entry.result = result;
        entry.floorReached = floorReached;
        entry.bossDefeated = bossDefeated;
        SavePendingTimeFinishes(list);
        StartCoroutine(FlushPendingTimeFinishesRoutine());
    }

    public void AbandonTimeRun(string runId)
    {
        if (!IsLoggedIn || string.IsNullOrEmpty(runId)) return;
        StartCoroutine(Send<EmptyResponse>("POST",
            "/api/runs/" + Uri.EscapeDataString(runId) + "/abandon", null,
            null, message => Debug.LogWarning("[Online] 放弃计时对局失败：" + message)));
    }

    public IEnumerator GetTimeLeaderboard(int page, int size, string characterId, int? ascension,
        Action<TimeLeaderboardResponse> onOk, Action<string> onError)
    {
        string query = "?page=" + page + "&size=" + size;
        if (!string.IsNullOrEmpty(characterId)) query += "&characterId=" + Uri.EscapeDataString(characterId);
        if (ascension.HasValue) query += "&ascension=" + ascension.Value;
        yield return Send<TimeLeaderboardResponse>("GET", "/api/leaderboard" + query, null, onOk, onError);
    }

    public IEnumerator GetTimeMyRank(string characterId, int? ascension,
        Action<TimeLeaderboardRow> onOk, Action<string> onError)
    {
        string query = string.Empty;
        if (!string.IsNullOrEmpty(characterId) || ascension.HasValue) query = "?";
        if (!string.IsNullOrEmpty(characterId)) query += "characterId=" + Uri.EscapeDataString(characterId);
        if (ascension.HasValue)
        {
            if (query.Length > 1) query += "&";
            query += "ascension=" + ascension.Value;
        }
        yield return Send<TimeLeaderboardRow>("GET", "/api/leaderboard/me" + query, null, onOk, onError);
    }

    // ===== 无限模式：历史最高分榜 =====

    public IEnumerator SubmitEndlessScore(int score, Action<EndlessScoreResponse> onOk, Action<string> onError)
    {
        yield return Send<EndlessScoreResponse>("POST", "/api/endless/scores",
            JsonUtility.ToJson(new EndlessScoreRequest { score = score }), onOk, onError);
    }

    public IEnumerator GetEndlessLeaderboard(int page, int size,
        Action<EndlessLeaderboardResponse> onOk, Action<string> onError)
    {
        yield return Send<EndlessLeaderboardResponse>("GET",
            "/api/leaderboard/endless?page=" + page + "&size=" + size, null, onOk, onError);
    }

    public IEnumerator GetEndlessMyRank(Action<EndlessLeaderboardRow> onOk, Action<string> onError)
    {
        yield return Send<EndlessLeaderboardRow>("GET", "/api/leaderboard/endless/me", null, onOk, onError);
    }

    // ===== 离线结算重试 =====

    public void SubmitEndlessFinalScore(int score)
    {
        if (!IsLoggedIn || score <= 0) return;
        string account = AccountKey;
        string pendingAccount = PlayerPrefs.GetString(PendingEndlessAccountPref, string.Empty);
        int pendingScore = pendingAccount == account ? PlayerPrefs.GetInt(PendingEndlessScorePref, 0) : 0;
        if (pendingAccount != account || score > pendingScore)
        {
            PlayerPrefs.SetString(PendingEndlessAccountPref, account);
            PlayerPrefs.SetInt(PendingEndlessScorePref, score);
            PlayerPrefs.Save();
        }
        StartCoroutine(FlushPendingEndlessScoreRoutine());
    }

    /// <summary>登录成功后调用：重试当前账号历史遗留的待上传结算。</summary>
    public void TryFlushPendingSubmissions()
    {
        if (!IsLoggedIn) return;
        StartCoroutine(FlushPendingEndlessScoreRoutine());
        StartCoroutine(FlushPendingTimeFinishesRoutine());
    }

    private IEnumerator FlushPendingEndlessScoreRoutine()
    {
        if (_flushingEndless || !IsLoggedIn) yield break;
        _flushingEndless = true;
        while (IsLoggedIn)
        {
            string pendingAccount = PlayerPrefs.GetString(PendingEndlessAccountPref, string.Empty);
            if (pendingAccount != AccountKey) break;
            int score = PlayerPrefs.GetInt(PendingEndlessScorePref, 0);
            if (score <= 0)
            {
                ClearPendingEndlessScore();
                break;
            }

            bool delivered = false;
            yield return Send<EndlessScoreResponse>("POST", "/api/endless/scores",
                JsonUtility.ToJson(new EndlessScoreRequest { score = score }),
                r => delivered = true,
                error => Debug.LogWarning("[Online] 上传无限模式最终分数失败，稍后重试：" + error));
            if (!delivered) break;

            string currentAccount = PlayerPrefs.GetString(PendingEndlessAccountPref, string.Empty);
            int currentScore = PlayerPrefs.GetInt(PendingEndlessScorePref, 0);
            if (currentAccount == AccountKey && currentScore <= score)
            {
                ClearPendingEndlessScore();
                break;
            }
        }
        _flushingEndless = false;
    }

    private static void ClearPendingEndlessScore()
    {
        PlayerPrefs.DeleteKey(PendingEndlessAccountPref);
        PlayerPrefs.DeleteKey(PendingEndlessScorePref);
        PlayerPrefs.Save();
    }

    private PendingTimeFinishList LoadPendingTimeFinishes()
    {
        try
        {
            string json = PlayerPrefs.GetString(PendingTimeFinishesPref, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                PendingTimeFinishList list = JsonUtility.FromJson<PendingTimeFinishList>(json);
                if (list != null)
                {
                    if (list.items == null) list.items = new List<PendingTimeFinishEntry>();
                    return list;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Online] 读取待提交的计时对局失败：" + e.Message);
        }
        return new PendingTimeFinishList();
    }

    private static void SavePendingTimeFinishes(PendingTimeFinishList list)
    {
        PlayerPrefs.SetString(PendingTimeFinishesPref, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    private IEnumerator FlushPendingTimeFinishesRoutine()
    {
        if (_flushingTimeFinishes || !IsLoggedIn) yield break;
        _flushingTimeFinishes = true;
        while (IsLoggedIn)
        {
            PendingTimeFinishList list = LoadPendingTimeFinishes();
            PendingTimeFinishEntry entry = list.items.Find(x =>
                x.account == AccountKey && !string.IsNullOrEmpty(x.runId));
            if (entry == null) break;

            bool delivered = false;
            yield return Send<FinishRunResponse>("POST",
                "/api/runs/" + Uri.EscapeDataString(entry.runId) + "/finish",
                JsonUtility.ToJson(new FinishRunRequest
                {
                    result = entry.result,
                    floorReached = entry.floorReached,
                    bossDefeated = entry.bossDefeated
                }),
                r => delivered = true,
                error => Debug.LogWarning("[Online] 上传计时对局结果失败，稍后重试：" + error));
            if (!delivered) break;

            PendingTimeFinishList latest = LoadPendingTimeFinishes();
            latest.items.RemoveAll(x => x.runId == entry.runId);
            SavePendingTimeFinishes(latest);
        }
        _flushingTimeFinishes = false;
    }

    // ===== 通用请求 =====

    private IEnumerator Send<T>(string method, string path, string json,
        Action<T> onOk, Action<string> onError, bool useAuth = true)
    {
        string url = BaseUrl + path;
        Debug.Log("[ApiClient] " + method + " " + url + (json != null ? " body=" + json : ""));
        using (UnityWebRequest request = new UnityWebRequest(url, method))
        {
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 20;
            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            // 登录/注册不携带旧 token：否则过期 JWT 可能在到达登录控制器前就被资源服务器过滤器拒绝。
            if (useAuth && !string.IsNullOrEmpty(Token))
                request.SetRequestHeader("Authorization", "Bearer " + Token);

            yield return request.SendWebRequest();

            int code = (int)request.responseCode;
            string text = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            Debug.Log("[ApiClient] " + method + " " + url + " -> " + code + " result=" + request.result + " error=" + request.error);
            if (request.result != UnityWebRequest.Result.Success || code < 200 || code >= 300)
            {
                if (code == 401 && !string.IsNullOrEmpty(Token)) ClearAuth();
                string message = ExtractErrorMessage(text, code, request.error);
                if (onError != null) onError(message);
                else Debug.LogWarning("[Online] " + method + " " + path + " 失败：" + message);
                yield break;
            }

            T parsed = default(T);
            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    parsed = JsonUtility.FromJson<T>(text);
                }
                catch (Exception e)
                {
                    string message = "服务器返回格式错误：" + e.Message;
                    if (onError != null) onError(message);
                    else Debug.LogWarning("[Online] " + message);
                    yield break;
                }
            }
            if (onOk != null) onOk(parsed);
        }
    }

    private static string ExtractErrorMessage(string responseText, int responseCode, string networkError)
    {
        if (responseCode == 0) return "无法连接服务器，请确认服务器已启动且地址正确";
        if (!string.IsNullOrEmpty(responseText))
        {
            try
            {
                ErrorResponse error = JsonUtility.FromJson<ErrorResponse>(responseText);
                if (error != null && !string.IsNullOrEmpty(error.message)) return error.message;
            }
            catch
            {
                // 非 JSON 错误响应走通用提示。
            }
        }
        if (responseCode == 401) return "登录已过期，请重新登录";
        if (responseCode == 404) return "请求的资源不存在";
        if (!string.IsNullOrEmpty(networkError)) return "请求失败（HTTP " + responseCode + "）：" + networkError;
        return "请求失败（HTTP " + responseCode + "）";
    }

    // ========== 双人房间接口（需要服务器支持） ==========

    [Serializable]
    public class CreateRoomResponse
    {
        public string roomId;
    }

    [Serializable]
    public class JoinRoomResponse
    {
        public bool success;
        public string player2Name;
        public string message;
    }

    [Serializable]
    public class RoomPlayerDto
    {
        public int id;
        public int userId;
        public string username;
        public string nickname;
        public string name;
        public int seat;
        public bool host;
        public string character;
    }

    [Serializable]
    public class RoomState
    {
        // 服务端 /api/room/state 实际返回的字段
        public bool success;
        public string roomId;
        public string status;
        public bool started;
        public int maxPlayers;
        public int playerCount;
        public int hostId;
        public List<RoomPlayerDto> players;
        public string p1Character;
        public string p2Character;
        public int version;
        public int actionSeq;
        public List<RoomActionEntry> actions;

        // 兼容旧版战斗房间状态字段（当前服务端不再返回，保留以免其他引用报错）
        public int turn;
        public int p1Hp;
        public int p1MaxHp;
        public int p2Hp;
        public int p2MaxHp;
        public int enemyHp;
        public int enemyMaxHp;
        public int p1Energy;
        public int p2Energy;
        public string lastAction;
        public string whoseTurn;
    }

    /// <summary>创建房间，返回房间号</summary>
    public void CreateRoom(Action<string> onOk, Action<string> onError)
    {
        StartCoroutine(Send<CreateRoomResponse>("POST", "/api/room/create", "{}",
            r => onOk(r.roomId), onError));
    }

    /// <summary>加入房间</summary>
    public void JoinRoom(string roomId, Action<JoinRoomResponse> onOk, Action<string> onError)
    {
        string json = "{\"roomId\":\"" + roomId + "\"}";
        StartCoroutine(Send<JoinRoomResponse>("POST", "/api/room/join", json, onOk, onError));
    }

    /// <summary>获取房间状态（轮询）</summary>
    public void GetRoomState(string roomId, Action<RoomState> onOk, Action<string> onError)
    {
        StartCoroutine(Send<RoomState>("GET", "/api/room/state?id=" + roomId, null, onOk, onError));
    }

    /// <summary>提交出牌动作</summary>
    public void SubmitAction(string roomId, string cardId, Action onOk, Action<string> onError)
    {
        string json = "{\"roomId\":\"" + roomId + "\",\"cardId\":\"" + cardId + "\"}";
        StartCoroutine(Send<EmptyResponse>("POST", "/api/room/action", json,
            _ => onOk(), onError));
    }

    /// <summary>房间动作流中的一条记录（服务端 /api/room/state 的 actions[] 元素）。</summary>
    [Serializable]
    public class RoomActionEntry
    {
        public int seq;
        public int playerId;
        public int userId;
        public string nickname;
        public string actionId;
        public RoomActionPayload action;
        public long receivedAtMs;
    }

    /// <summary>动作载荷：除 roomId 外提交的字段会被服务端原样存入 action 对象。</summary>
    [Serializable]
    public class RoomActionPayload
    {
        public string type;       // "play" / "endTurn" / "nextRound"
        public int playerIndex;   // 0=缇亚, 1=钥鸦
        public int cardUid;       // 出牌的 CardInstance.Uid
        public int round;         // 轮次，防止跨轮串扰
    }

    [Serializable]
    public class ActionSubmitResponse
    {
        public bool success;
        public bool accepted;
        public bool duplicate;
        public int seq;
        public string actionId;
    }

    /// <summary>提交双人战斗动作到房间动作流（服务端按 seq 全局排序广播给两端）。</summary>
    public void SubmitBattleAction(string roomId, string actionId, string type, int playerIndex,
        int cardUid, int round, Action<ActionSubmitResponse> onOk, Action<string> onError)
    {
        string json = "{\"roomId\":\"" + roomId + "\",\"actionId\":\"" + actionId + "\","
            + "\"type\":\"" + type + "\",\"playerIndex\":" + playerIndex + ","
            + "\"cardUid\":" + cardUid + ",\"round\":" + round + "}";
        StartCoroutine(Send<ActionSubmitResponse>("POST", "/api/room/action", json, onOk, onError));
    }

    [Serializable]
    public class SelectCharacterResponse
    {
        public bool success;
        public string message;
    }

    /// <summary>确认联机房间中本机选择的角色（character 用 "Tia" / "YaYa"）</summary>
    public void SelectCharacter(string roomId, string character, Action onOk, Action<string> onError)
    {
        string json = "{\"roomId\":\"" + roomId + "\",\"character\":\"" + character + "\"}";
        StartCoroutine(Send<SelectCharacterResponse>("POST", "/api/room/select-character", json,
            r =>
            {
                if (r != null && r.success) onOk();
                else if (onError != null) onError(r == null ? "选择角色失败" : (r.message ?? "选择角色失败"));
            }, onError));
    }
}
