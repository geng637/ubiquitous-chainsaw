using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 独立排行榜界面：读取 demo1 服务端的两个榜单。
    /// 默认显示无限模式历史最高分积分榜，可切到原来的赛季通关用时榜。
    /// </summary>
    public class LeaderboardScreen : MonoBehaviour
    {
        [Header("界面引用（由编辑器脚本自动绑定）")]
        public ScrollRect scrollRect;
        public Transform rowsRoot;
        public GameObject rowTemplate;
        public GameObject emptyHint;
        public TMP_Text myRankText;
        public TMP_Text myBestText;
        public Button backButton;

        /// <summary>登录成功后写入的本地账号键，用于存档隔离和离线榜。</summary>
        public const string LastAccountKey = "LastAccount";

        private const int BoardEndlessScore = 0;
        private const int BoardTime = 1;
        private const int PageSize = 50;

        private static readonly Color Gold = new Color32(244, 199, 108, 255);
        private static readonly Color Grey = new Color32(143, 166, 181, 255);
        private static readonly Color White = new Color32(231, 238, 242, 255);
        private static readonly Color PodiumSilver = new Color32(211, 219, 226, 255);
        private static readonly Color PodiumBronze = new Color32(205, 127, 78, 255);

        private bool _returning;
        private bool _started;
        private int _board = BoardEndlessScore;
        private int _timeFilter; // 0=全部角色, 1=钥鸦, 2=缇亚
        private int _requestSerial;
        private string _emptyHintDefault = "暂无上榜记录";

        private TMP_FontAsset _font;
        private TMP_Text _columnHeader;
        private TMP_Text _footerText;
        private Button _scoreTabButton;
        private Button _timeTabButton;
        private Button _timeFilterButton;
        private TMP_Text _scoreTabText;
        private TMP_Text _timeTabText;
        private TMP_Text _timeFilterText;

        private class RowViewData
        {
            public int rank;
            public string name;
            public string value;
            public bool isMe;
        }

        private void Start()
        {
            // 场景里已用持久监听绑定过「返回」时不再重复添加，否则一次点击会触发两次跳转。
            if (backButton != null && backButton.onClick.GetPersistentEventCount() == 0)
                backButton.onClick.AddListener(ReturnToMenu);

            SetupBoardUi();
            _started = true;
            SwitchBoard(BoardEndlessScore);
        }

        private void Update()
        {
            // Esc 快速返回模式选择界面
            if (Input.GetKeyDown(KeyCode.Escape)) ReturnToMenu();
        }

        /// <summary>返回「选择模式」界面场景（排行榜只从该界面进入）。</summary>
        public void ReturnToMenu()
        {
            if (_returning) return;
            _returning = true;
            SceneManager.LoadScene(ModeSelectScreenController.SceneName);
        }

        private void SetupBoardUi()
        {
            TMP_Text sourceText = myRankText != null ? myRankText : myBestText;
            _font = sourceText != null ? sourceText.font : null;

            GameObject columnHeaderObject = GameObject.Find("表头-积分");
            if (columnHeaderObject != null) _columnHeader = columnHeaderObject.GetComponent<TMP_Text>();
            GameObject footerObject = GameObject.Find("页脚说明");
            if (footerObject != null) _footerText = footerObject.GetComponent<TMP_Text>();
            TMP_Text hintText = emptyHint != null ? emptyHint.GetComponentInChildren<TMP_Text>(true) : null;
            if (hintText != null && !string.IsNullOrEmpty(hintText.text)) _emptyHintDefault = hintText.text;

            _scoreTabButton = CreateTopButton("无限积分榜标签", "无限积分榜", new Vector2(-170f, -183f),
                new Vector2(310f, 44f), out _scoreTabText);
            _scoreTabButton.onClick.AddListener(() => SwitchBoard(BoardEndlessScore));

            _timeTabButton = CreateTopButton("通关用时榜标签", "通关用时榜", new Vector2(160f, -183f),
                new Vector2(310f, 44f), out _timeTabText);
            _timeTabButton.onClick.AddListener(() => SwitchBoard(BoardTime));

            _timeFilterButton = CreateTopButton("用时榜角色筛选", "角色：全部", new Vector2(432f, -183f),
                new Vector2(210f, 44f), out _timeFilterText);
            _timeFilterButton.onClick.AddListener(CycleTimeFilter);

            if (myRankText != null) myRankText.text = "加载中...";
            if (myBestText != null) myBestText.text = "--";
        }

        private Button CreateTopButton(string objectName, string label, Vector2 position, Vector2 size,
            out TMP_Text labelText)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;

            Image image = go.GetComponent<Image>();
            image.color = new Color(0.10f, 0.17f, 0.22f, 0.95f);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            labelText = textGo.AddComponent<TextMeshProUGUI>();
            if (_font != null) labelText.font = _font;
            labelText.fontSize = 24f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.color = White;
            labelText.raycastTarget = false;
            RectTransform textRt = labelText.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            return button;
        }

        private void SwitchBoard(int board)
        {
            _board = board;
            UpdateBoardChrome();
            Refresh();
        }

        private void CycleTimeFilter()
        {
            _timeFilter = (_timeFilter + 1) % 3;
            UpdateBoardChrome();
            Refresh();
        }

        private void UpdateBoardChrome()
        {
            if (_columnHeader != null) _columnHeader.text = _board == BoardEndlessScore ? "积分" : "用时";
            if (_footerText != null)
                _footerText.text = _board == BoardEndlessScore
                    ? "服务端榜单 · 无限模式历史最高分（全角色、全时期）"
                    : "服务端榜单 · 通关用时（按账号历史最快）";

            SetTabVisual(_scoreTabButton, _scoreTabText, _board == BoardEndlessScore);
            SetTabVisual(_timeTabButton, _timeTabText, _board == BoardTime);
            if (_timeFilterButton != null) _timeFilterButton.gameObject.SetActive(_board == BoardTime);
            if (_timeFilterText != null)
            {
                _timeFilterText.text = _timeFilter == 0 ? "角色：全部"
                    : (_timeFilter == 1 ? "角色：钥鸦" : "角色：缇亚");
            }
        }

        private static void SetTabVisual(Button button, TMP_Text text, bool active)
        {
            if (button == null) return;
            Image image = button.targetGraphic as Image;
            if (image != null) image.color = active
                ? new Color(0.52f, 0.37f, 0.18f, 1f)
                : new Color(0.10f, 0.17f, 0.22f, 0.95f);
            if (text != null) text.color = active ? Gold : Grey;
        }

        /// <summary>重新读取当前榜单并刷新界面。</summary>
        public void Refresh()
        {
            if (!_started) return;
            int serial = ++_requestSerial;
            StartCoroutine(LoadBoardRoutine(serial, _board, _timeFilter));
        }

        private IEnumerator LoadBoardRoutine(int serial, int board, int timeFilter)
        {
            if (!ApiClient.Instance.IsLoggedIn)
            {
                ShowLoadError("请先登录服务器账号");
                yield break;
            }

            if (myRankText != null) myRankText.text = "加载中...";
            if (myBestText != null) myBestText.text = "--";

            if (board == BoardEndlessScore)
            {
                EndlessLeaderboardResponse response = null;
                string error = null;
                yield return ApiClient.Instance.GetEndlessLeaderboard(0, PageSize,
                    r => response = r, e => error = e);
                if (serial != _requestSerial) yield break;
                if (response == null)
                {
                    ShowLoadError(error);
                    yield break;
                }

                EndlessLeaderboardRow me = null;
                yield return ApiClient.Instance.GetEndlessMyRank(r => me = r, e => { });
                if (serial != _requestSerial) yield break;
                if (!ApiClient.Instance.IsLoggedIn)
                {
                    ShowLoadError("登录已过期，请返回主界面重新登录");
                    yield break;
                }

                var rows = new List<RowViewData>();
                List<EndlessLeaderboardRow> source = response.rows ?? new List<EndlessLeaderboardRow>();
                for (int i = 0; i < source.Count; i++)
                {
                    EndlessLeaderboardRow item = source[i];
                    if (item == null) continue;
                    rows.Add(new RowViewData
                    {
                        rank = item.rank,
                        name = item.nickname,
                        value = item.score.ToString("N0"),
                        isMe = me != null && item.rank == me.rank
                    });
                }
                ApplyRows(rows, me != null && me.rank > 0 ? "第 " + me.rank + " 名" : "未上榜",
                    me != null ? me.score.ToString("N0") + " 分" : "-- 分");
                yield break;
            }

            string characterId = timeFilter == 1 ? "yaoya" : (timeFilter == 2 ? "tia" : null);
            TimeLeaderboardResponse timeResponse = null;
            string timeError = null;
            yield return ApiClient.Instance.GetTimeLeaderboard(0, PageSize, characterId, 0,
                r => timeResponse = r, e => timeError = e);
            if (serial != _requestSerial) yield break;
            if (timeResponse == null)
            {
                ShowLoadError(timeError);
                yield break;
            }

            TimeLeaderboardRow myTime = null;
            yield return ApiClient.Instance.GetTimeMyRank(characterId, 0, r => myTime = r, e => { });
            if (serial != _requestSerial) yield break;
            if (!ApiClient.Instance.IsLoggedIn)
            {
                ShowLoadError("登录已过期，请返回主界面重新登录");
                yield break;
            }

            var timeRows = new List<RowViewData>();
            List<TimeLeaderboardRow> timeSource = timeResponse.rows ?? new List<TimeLeaderboardRow>();
            for (int i = 0; i < timeSource.Count; i++)
            {
                TimeLeaderboardRow item = timeSource[i];
                if (item == null) continue;
                string name = item.nickname ?? string.Empty;
                if (string.IsNullOrEmpty(characterId))
                {
                    string characterName = GameInfo.CharacterName(item.characterId);
                    if (!string.IsNullOrEmpty(characterName)) name += " · " + characterName;
                }
                timeRows.Add(new RowViewData
                {
                    rank = item.rank,
                    name = name,
                    value = FormatDuration(item.durationMs),
                    isMe = myTime != null && item.rank == myTime.rank
                });
            }
            ApplyRows(timeRows,
                myTime != null && myTime.rank > 0 ? "第 " + myTime.rank + " 名" : "未上榜",
                myTime != null ? FormatDuration(myTime.durationMs) : "--");
        }

        private void ShowLoadError(string error)
        {
            if (myRankText != null) myRankText.text = "未上榜";
            if (myBestText != null) myBestText.text = "--";
            ClearRows();
            if (emptyHint != null)
            {
                emptyHint.SetActive(true);
                TMP_Text hintText = emptyHint.GetComponentInChildren<TMP_Text>(true);
                if (hintText != null)
                {
                    hintText.text = ApiClient.Instance.IsLoggedIn
                        ? "加载失败：" + (string.IsNullOrEmpty(error) ? "请稍后重试" : error)
                        : "登录已过期，请返回主界面重新登录";
                }
            }
        }

        private void ApplyRows(List<RowViewData> rows, string myRank, string myBest)
        {
            ClearRows();
            if (rowsRoot != null && rowTemplate != null)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    GameObject row = Instantiate(rowTemplate, rowsRoot);
                    row.name = "行_" + (i + 1);
                    row.SetActive(true);
                    FillRow(row.transform, i, rows[i]);
                }
            }

            if (myRankText != null) myRankText.text = myRank;
            if (myBestText != null) myBestText.text = myBest;

            if (emptyHint != null)
            {
                bool empty = rows.Count == 0;
                emptyHint.SetActive(empty);
                if (empty)
                {
                    TMP_Text hintText = emptyHint.GetComponentInChildren<TMP_Text>(true);
                    if (hintText != null) hintText.text = _emptyHintDefault;
                }
            }

            RectTransform contentRt = rowsRoot as RectTransform;
            if (contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void ClearRows()
        {
            if (rowsRoot == null) return;
            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = rowsRoot.GetChild(i).gameObject;
                if (child == rowTemplate) continue;
                child.transform.SetParent(null, false);
                Destroy(child);
            }
        }

        private static void FillRow(Transform row, int index, RowViewData entry)
        {
            TMP_Text rankText = FindText(row, "名次");
            TMP_Text nameText = FindText(row, "玩家");
            TMP_Text scoreText = FindText(row, "积分");

            if (rankText != null)
            {
                rankText.text = entry.rank.ToString();
                rankText.color = index == 0 ? Gold : index == 1 ? PodiumSilver : index == 2 ? PodiumBronze : Grey;
            }

            if (nameText != null)
            {
                nameText.text = entry.name ?? string.Empty;
                nameText.color = index < 3 ? White : Grey;
            }

            if (scoreText != null)
            {
                scoreText.text = entry.value ?? string.Empty;
                scoreText.color = index < 3 ? Gold : Grey;
            }

            Transform accent = row.Find("Accent");
            if (accent != null)
            {
                accent.gameObject.SetActive(index < 3);
                Image accentImage = accent.GetComponent<Image>();
                if (accentImage != null)
                    accentImage.color = index == 0 ? Gold : index == 1 ? PodiumSilver : PodiumBronze;
            }

            Image bg = row.GetComponent<Image>();
            if (bg != null)
            {
                if (entry.isMe) bg.color = new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.14f);
                else bg.color = index % 2 == 0 ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.015f);
            }
        }

        private static string FormatDuration(long durationMs)
        {
            if (durationMs < 0) durationMs = 0;
            long totalSeconds = durationMs / 1000;
            long hours = totalSeconds / 3600;
            long minutes = (totalSeconds % 3600) / 60;
            long seconds = totalSeconds % 60;
            long millis = durationMs % 1000;
            if (hours > 0) return hours + ":" + minutes.ToString("00") + ":" + seconds.ToString("00") + "." + millis.ToString("000");
            return minutes.ToString("00") + ":" + seconds.ToString("00") + "." + millis.ToString("000");
        }

        private static TMP_Text FindText(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }
    }
}
