using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 独立排行榜界面：读取本地排行榜数据，渲染可滚动榜单与「我的排名 / 我的最佳」。
    /// 数据来自 LeaderboardStore（persistentDataPath/leaderboard.json），按分数从高到低排列。
    /// 支持：实时更新（数据变化自动刷新）、前三名突出、第一名金黄、并列名次。
    /// 界面由 Tools/轮回牌局/生成独立排行榜场景 生成并绑定引用。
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

        /// <summary>登录成功后写入的账号，用于显示「我的排名」。</summary>
        public const string LastAccountKey = "LastAccount";

        private static readonly Color Gold = new Color32(244, 199, 108, 255);
        private static readonly Color Grey = new Color32(143, 166, 181, 255);
        private static readonly Color White = new Color32(231, 238, 242, 255);
        private static readonly Color PodiumSilver = new Color32(211, 219, 226, 255);
        private static readonly Color PodiumBronze = new Color32(205, 127, 78, 255);

        private bool _returning;
        private string _lastDataSignature;   // 榜单数据签名，用于实时检测变化
        private float _checkTimer;
        private const float CheckInterval = 0.5f;

        private void Start()
        {
            // 场景里已用持久监听绑定过「返回」时不再重复添加，否则一次点击会触发两次跳转：
            // 第二次加载主场景时标记已被消费，会退回开始界面（表现为偶发跳错界面）。
            if (backButton != null && backButton.onClick.GetPersistentEventCount() == 0)
                backButton.onClick.AddListener(ReturnToMenu);
            PrepareFloorsColumn();
            FitBestText();
            Refresh();
        }

        private void OnEnable()
        {
            // 每次界面启用立即刷新，从其它界面切回来时看到最新数据
            if (_returning) return;
            Refresh();
        }

        private void Update()
        {
            // Esc 快速返回主界面
            if (Input.GetKeyDown(KeyCode.Escape)) { ReturnToMenu(); return; }

            // 实时更新：定期比对榜单数据签名，有变化就重新读取并刷新列表
            _checkTimer += Time.unscaledDeltaTime;
            if (_checkTimer >= CheckInterval)
            {
                _checkTimer = 0f;
                string sig = ComputeDataSignature();
                if (sig != _lastDataSignature) Refresh();
            }
        }

        /// <summary>根据榜单内容生成签名（含分数与通关层数），用于检测数据是否变化。</summary>
        private static string ComputeDataSignature()
        {
            List<LeaderboardEntry> list = LeaderboardStore.GetSorted();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                LeaderboardEntry e = list[i];
                if (e == null) continue;
                sb.Append(e.playerName).Append(':').Append(e.score)
                  .Append(':').Append(e.floorsCleared).Append('|');
            }
            return sb.ToString();
        }

        /// <summary>返回「选择模式」界面场景（排行榜只从该界面进入）。</summary>
        public void ReturnToMenu()
        {
            if (_returning) return;
            _returning = true;
            SceneManager.LoadScene(ModeSelectScreenController.SceneName);
        }

        /// <summary>重新读取排行榜并刷新界面。</summary>
        public void Refresh()
        {
            List<LeaderboardEntry> list = LeaderboardStore.GetSorted();
            list.RemoveAll(e => e == null);

            string user = PlayerPrefs.GetString(LastAccountKey, string.Empty);
            int myIndex = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (!string.IsNullOrEmpty(user) && list[i].playerName == user)
                {
                    myIndex = i;
                    break;
                }
            }

            // 并列名次：相同分数显示相同名次（竞技排名 1,2,2,4）
            int[] ranks = new int[list.Count];
            int rank = 0;
            int prevScore = int.MinValue;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].score != prevScore)
                {
                    rank = i + 1;
                    prevScore = list[i].score;
                }
                ranks[i] = rank;
            }

            int myBest = myIndex >= 0 ? list[myIndex].score : 0;
            int myFloors = myIndex >= 0 ? list[myIndex].floorsCleared : 0;
            if (myRankText != null)
                myRankText.text = myIndex >= 0 ? "第 " + ranks[myIndex] + " 名" : "未上榜";
            if (myBestText != null)
                myBestText.text = myBest > 0
                    ? myBest.ToString("N0") + " 分 · " + myFloors.ToString("N0") + " 轮"
                    : "-- 分";

            BuildRows(list, ranks, user, myIndex);

            // 记录本次数据签名，作为实时更新检测的基准
            _lastDataSignature = ComputeDataSignature();
        }

        private void BuildRows(List<LeaderboardEntry> list, int[] ranks, string user, int myIndex)
        {
            if (rowsRoot == null || rowTemplate == null) return;

            // 清掉旧行，保留模板
            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = rowsRoot.GetChild(i).gameObject;
                if (child == rowTemplate) continue;
                child.transform.SetParent(null, false);
                Destroy(child);
            }

            for (int i = 0; i < list.Count; i++)
            {
                GameObject row = Instantiate(rowTemplate, rowsRoot);
                row.name = "行_" + (i + 1);
                row.SetActive(true);
                FillRow(row.transform, i, ranks[i], list[i], i == myIndex);
            }

            if (emptyHint != null) emptyHint.SetActive(list.Count == 0);

            RectTransform contentRt = rowsRoot as RectTransform;
            if (contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);

            Canvas.ForceUpdateCanvases();
            if (scrollRect != null)
                scrollRect.verticalNormalizedPosition = 1f;

            AlignFloorsToHeader();
        }

        /// <summary>把每行的「轮数」右边缘对齐到表头「轮数」右边缘。
        /// 两者分属不同父容器（滚动区 / 面板），用世界坐标换算偏移，避免硬编码数值对不齐。</summary>
        private void AlignFloorsToHeader()
        {
            TMP_Text header = null;
            TMP_Text[] all = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "表头-轮数") { header = all[i]; break; }
            }
            if (header == null || rowsRoot == null) return;

            Vector3[] hc = new Vector3[4];
            header.rectTransform.GetWorldCorners(hc);
            float headerRight = hc[2].x; // 右上角 x = 右边缘

            for (int i = 0; i < rowsRoot.childCount; i++)
            {
                Transform row = rowsRoot.GetChild(i);
                if (row == rowTemplate.transform) continue;
                TMP_Text cell = FindText(row, "轮数");
                if (cell == null) continue;

                Vector3[] rc = new Vector3[4];
                cell.rectTransform.GetWorldCorners(rc);
                float dx = headerRight - rc[2].x;
                if (Mathf.Abs(dx) < 0.5f) continue;

                RectTransform rt = cell.rectTransform;
                Vector2 pos = rt.anchoredPosition;
                pos.x += dx / Mathf.Max(0.0001f, rt.lossyScale.x);
                rt.anchoredPosition = pos;
            }
        }

        private static void FillRow(Transform row, int index, int displayRank, LeaderboardEntry entry, bool isMe)
        {
            TMP_Text rankText = FindText(row, "名次");
            TMP_Text nameText = FindText(row, "玩家");
            TMP_Text scoreText = FindText(row, "积分");

            bool podium = displayRank <= 3;              // 前三名（按显示名次，含并列）
            bool champion = displayRank == 1;            // 第一名
            Color rankColor = RankColor(displayRank);

            if (rankText != null)
            {
                rankText.text = displayRank.ToString();
                rankText.color = rankColor;
                rankText.fontStyle = podium ? FontStyles.Bold : FontStyles.Normal;
                rankText.fontSize = champion ? 34f : (podium ? 30f : 26f);
            }

            // ID 与分数统一用白色，前三名加粗放大突出
            if (nameText != null)
            {
                nameText.text = entry.playerName;
                nameText.color = White;
                nameText.fontStyle = podium ? FontStyles.Bold : FontStyles.Normal;
                nameText.fontSize = podium ? 27f : 24f;
            }

            if (scoreText != null)
            {
                scoreText.text = entry.score.ToString("N0");
                scoreText.color = White;
                scoreText.fontStyle = podium ? FontStyles.Bold : FontStyles.Normal;
                scoreText.fontSize = champion ? 32f : (podium ? 28f : 24f);
            }

            // 通关轮数（右侧积分列左边）
            TMP_Text floorsText = FindText(row, "轮数");
            if (floorsText != null)
            {
                floorsText.text = entry.floorsCleared.ToString("N0") + " 轮";
                floorsText.color = White;
                floorsText.fontStyle = podium ? FontStyles.Bold : FontStyles.Normal;
                floorsText.fontSize = podium ? 26f : 23f;
            }

            // 第一名皇冠标记（运行时创建，不依赖场景重新生成）
            if (champion && rankText != null)
                EnsureChampionCrown(row, rankText.font, rankColor);

            // 左侧名次色条：前三名显示并加粗，第一名最醒目
            Transform accent = row.Find("Accent");
            if (accent != null)
            {
                accent.gameObject.SetActive(podium);
                Image accentImage = accent.GetComponent<Image>();
                if (accentImage != null) accentImage.color = rankColor;
                RectTransform accentRt = accent as RectTransform;
                if (accentRt != null)
                    accentRt.sizeDelta = new Vector2(champion ? 9f : 5f, champion ? 46f : 36f);
            }

            // 行背景：金银铜高亮 / 自己淡金底 / 其余斑马纹
            Image bg = row.GetComponent<Image>();
            if (bg != null)
            {
                if (champion)
                    bg.color = new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.26f);
                else if (displayRank == 2)
                    bg.color = new Color(211f / 255f, 219f / 255f, 226f / 255f, 0.16f);
                else if (displayRank == 3)
                    bg.color = new Color(205f / 255f, 127f / 255f, 78f / 255f, 0.16f);
                else if (isMe)
                    bg.color = new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.14f);
                else
                    bg.color = index % 2 == 0 ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.015f);
            }

            // 第一名金色外描边，重点突出；其余移除描边防止残留
            Outline outline = row.GetComponent<Outline>();
            if (champion)
            {
                if (outline == null) outline = row.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.9f);
                outline.effectDistance = new Vector2(2f, -2f);
            }
            else if (outline != null)
            {
                Object.Destroy(outline);
            }
        }

        /// <summary>前三名配色：金 / 银 / 铜，其余灰色。</summary>
        private static Color RankColor(int displayRank)
        {
            if (displayRank == 1) return Gold;
            if (displayRank == 2) return PodiumSilver;
            if (displayRank == 3) return PodiumBronze;
            return Grey;
        }

        /// <summary>在冠军行动态补一个「冠」字标记，放在名次与玩家名之间的空隙，不依赖场景重新生成。</summary>
        private static void EnsureChampionCrown(Transform row, TMP_FontAsset font, Color color)
        {
            Transform existing = row.Find("冠军标记");
            TMP_Text crown;
            if (existing == null)
            {
                GameObject go = new GameObject("冠军标记", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(row, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(104f, 0f);
                rt.sizeDelta = new Vector2(44f, 44f);
                crown = go.GetComponent<TextMeshProUGUI>();
                if (font != null) crown.font = font;
                crown.fontSize = 26f;
                crown.alignment = TextAlignmentOptions.Center;
                crown.raycastTarget = false;
            }
            else
            {
                crown = existing.GetComponent<TMP_Text>();
            }

            if (crown != null)
            {
                crown.text = "冠";
                crown.color = White;
                crown.fontStyle = FontStyles.Bold;
            }
        }

        /// <summary>底部「我的最佳」文本变长（分 · 轮）后开启自动缩放，防止溢出遮挡左侧标签。</summary>
        private void FitBestText()
        {
            if (myBestText == null) return;
            myBestText.enableAutoSizing = true;
            myBestText.fontSizeMin = 16f;
            myBestText.fontSizeMax = 28f;
        }

        /// <summary>
        /// 运行时给行模板和表头补「轮数」列（通关轮数），不依赖场景重新生成。
        /// 行内放在「积分」列左侧，右对齐，避免与玩家列文字重叠。
        /// </summary>
        private void PrepareFloorsColumn()
        {
            // 字体从已有 UI 取，取不到用 TMP 默认字体
            TMP_FontAsset font = myRankText != null ? myRankText.font : null;
            if (font == null && rowTemplate != null)
            {
                TMP_Text sample = rowTemplate.GetComponentInChildren<TMP_Text>(true);
                if (sample != null) font = sample.font;
            }
            if (font == null) font = TMP_Settings.defaultFontAsset;

            // 1) 行模板：在积分列左侧补「轮数」（右对齐，宽 150）
            if (rowTemplate != null && FindText(rowTemplate.transform, "轮数") == null)
            {
                GameObject go = new GameObject("轮数", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(rowTemplate.transform, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0.5f);
                rt.anchorMax = new Vector2(1f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.anchoredPosition = new Vector2(-286f, 0f);
                rt.sizeDelta = new Vector2(150f, 44f);

                TMP_Text t = go.GetComponent<TextMeshProUGUI>();
                if (font != null) t.font = font;
                t.fontSize = 24f;
                t.alignment = TextAlignmentOptions.Right;
                t.color = White;
                t.raycastTarget = false;
            }

            // 2) 表头：找到「表头-积分」，在其左侧补「表头-轮数」
            TMP_Text[] all = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name != "表头-积分") continue;
                Transform board = all[i].transform.parent;
                if (board != null && FindText(board, "表头-轮数") == null)
                {
                    GameObject head = new GameObject("表头-轮数", typeof(RectTransform), typeof(TextMeshProUGUI));
                    head.transform.SetParent(board, false);
                    RectTransform hrt = head.GetComponent<RectTransform>();
                    hrt.anchorMin = new Vector2(1f, 1f);
                    hrt.anchorMax = new Vector2(1f, 1f);
                    hrt.pivot = new Vector2(1f, 1f);
                    hrt.anchoredPosition = new Vector2(-310f, -30f);
                    hrt.sizeDelta = new Vector2(150f, 30f);

                    TMP_Text ht = head.GetComponent<TextMeshProUGUI>();
                    if (font != null) ht.font = font;
                    ht.text = "轮数";
                    ht.fontSize = 17f;
                    ht.alignment = TextAlignmentOptions.Right;
                    ht.color = Grey;
                    ht.raycastTarget = false;
                }
                break;
            }
        }

        private static TMP_Text FindText(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }
    }
}
