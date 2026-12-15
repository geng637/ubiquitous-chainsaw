using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>排行榜一条记录（一个账号的排位成绩）。</summary>
    [Serializable]
    public class LeaderboardEntry
    {
        public string playerName;
        public int score;

        public LeaderboardEntry() { }

        public LeaderboardEntry(string playerName, int score)
        {
            this.playerName = playerName;
            this.score = score;
        }
    }

    /// <summary>
    /// 排行榜面板控制器：双标签切换、动态榜单刷新、滚动列表、我的排名展示与开关。
    /// 由 Tools/轮回牌局/添加排行榜面板 自动生成并绑定引用。
    /// 榜单初始为空，后续通过 SubmitScore 写入各账号成绩即可自动排序。
    /// </summary>
    public class LeaderboardPanel : MonoBehaviour
    {
        [Header("数据（初始为空，由各账号成绩写入）")]
        public List<LeaderboardEntry> rankedEntries = new List<LeaderboardEntry>();
        public List<LeaderboardEntry> casualEntries = new List<LeaderboardEntry>();

        [Header("UI 引用（由编辑器脚本自动绑定）")]
        public GameObject panelRoot;
        public ScrollRect scrollRect;
        public Transform rowsRoot;
        public GameObject rowTemplate;
        public GameObject emptyHint;
        public TMP_Text myRankText;
        public TMP_Text myScoreText;
        public Image rankedTabBg;
        public Image casualTabBg;
        public TMP_Text rankedTabLabel;
        public TMP_Text casualTabLabel;

        [Header("我的排名")]
        public int myRank = 0;
        public int myScore = 0;

        private int currentTab;

        private static readonly Color Gold = new Color32(244, 199, 108, 255);
        private static readonly Color Grey = new Color32(143, 166, 181, 255);
        private static readonly Color White = new Color32(231, 238, 242, 255);
        private static readonly Color ActiveTabBg = new Color32(38, 52, 63, 255);
        private static readonly Color InactiveTabBg = new Color32(18, 32, 43, 255);
        private static readonly Color PodiumGold = new Color32(244, 199, 108, 255);
        private static readonly Color PodiumSilver = new Color32(211, 219, 226, 255);
        private static readonly Color PodiumBronze = new Color32(205, 127, 78, 255);
        private static readonly Color RowGrey = new Color32(143, 166, 181, 255);

        private void Start()
        {
            ApplySingleTab();
            SelectRankedTab();
        }

        private void Update()
        {
            // L 键与界面控制器保持状态同步，避免小入口显示状态错乱
            if (Input.GetKeyDown(KeyCode.L))
            {
                ModeSelectController ctrl = FindFirstObjectByType<ModeSelectController>();
                if (ctrl != null)
                {
                    if (panelRoot != null && panelRoot.activeSelf) ctrl.CloseLeaderboard();
                    else ctrl.OpenLeaderboard();
                }
            }
        }

        /// <summary>只保留排位榜，隐藏娱乐榜标签。</summary>
        private void ApplySingleTab()
        {
            if (panelRoot == null) return;

            Transform casual = panelRoot.transform.Find("娱乐榜标签");
            if (casual != null) casual.gameObject.SetActive(false);

            Transform ranked = panelRoot.transform.Find("排位榜标签");
            if (ranked != null)
            {
                var rt = ranked as RectTransform;
                if (rt != null) rt.sizeDelta = new Vector2(284f, 42f);
            }
        }

        public void SelectRankedTab()
        {
            currentTab = 0;
            UpdateTabVisual();
            Refresh();
        }

        public void SelectCasualTab()
        {
            currentTab = 1;
            UpdateTabVisual();
            Refresh();
        }

        public void Open()
        {
            if (panelRoot != null) panelRoot.SetActive(true);
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        /// <summary>
        /// 记入一个账号的排位成绩：同名账号只保留最高分，自动排序并刷新榜单。
        /// 后续多个账号打完排位后调用本方法即可自动排榜。
        /// </summary>
        public void SubmitScore(string playerName, int score)
        {
            SubmitScore(playerName, score, 0);
        }

        /// <summary>tab: 0=排位榜, 1=娱乐榜。</summary>
        public void SubmitScore(string playerName, int score, int tab)
        {
            if (string.IsNullOrEmpty(playerName)) return;

            List<LeaderboardEntry> list = tab == 0 ? rankedEntries : casualEntries;
            LeaderboardEntry existing = list.Find(e => e != null && e.playerName == playerName);
            if (existing != null)
            {
                if (score > existing.score) existing.score = score;
            }
            else
            {
                list.Add(new LeaderboardEntry(playerName, score));
            }

            if (tab != currentTab) return;
            Refresh();
        }

        /// <summary>清空当前榜单数据（排位榜与娱乐榜一起清空）。</summary>
        public void ClearAll()
        {
            rankedEntries.Clear();
            casualEntries.Clear();
            myRank = 0;
            myScore = 0;
            Refresh();
        }

        public void SetMyInfo(int rank, int score)
        {
            myRank = rank;
            myScore = score;
            UpdateMyInfo();
        }

        private List<LeaderboardEntry> CurrentEntries =>
            currentTab == 0 ? rankedEntries : casualEntries;

        private void UpdateTabVisual()
        {
            if (rankedTabBg != null)
                rankedTabBg.color = currentTab == 0 ? ActiveTabBg : InactiveTabBg;
            if (casualTabBg != null)
                casualTabBg.color = currentTab == 1 ? ActiveTabBg : InactiveTabBg;
            if (rankedTabLabel != null)
                rankedTabLabel.color = currentTab == 0 ? Gold : Grey;
            if (casualTabLabel != null)
                casualTabLabel.color = currentTab == 1 ? Gold : Grey;
        }

        private void UpdateMyInfo()
        {
            if (myRankText != null) myRankText.text = myRank > 0 ? "第 " + myRank + " 名" : "未上榜";
            if (myScoreText != null) myScoreText.text = myScore > 0 ? myScore.ToString("N0") + " 分" : "-- 分";
        }

        /// <summary>按分数降序重建榜单；行数随账号数量增长，可滚动查看。</summary>
        public void Refresh()
        {
            List<LeaderboardEntry> list = CurrentEntries;
            list.RemoveAll(e => e == null);
            list.Sort((a, b) => b.score.CompareTo(a.score));

            if (rowsRoot != null && rowTemplate != null)
            {
                // 清掉旧行，保留模板。先脱离父节点，保证同一帧内多次刷新不会累积行数
                for (int i = rowsRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject child = rowsRoot.GetChild(i).gameObject;
                    if (child == rowTemplate) continue;
                    child.transform.SetParent(null, false);
                    if (Application.isPlaying) Destroy(child);
                    else DestroyImmediate(child);
                }

                // 按当前数据动态生成行
                for (int i = 0; i < list.Count; i++)
                {
                    GameObject row;
                    if (Application.isPlaying)
                        row = Instantiate(rowTemplate, rowsRoot);
                    else
                        row = (GameObject)UnityEngine.Object.Instantiate(rowTemplate, rowsRoot);

                    row.name = "行_" + (i + 1);
                    row.SetActive(true);
                    FillRow(row.transform, i, list[i]);
                }

                if (emptyHint != null) emptyHint.SetActive(list.Count == 0);

                // 强制重建布局，让 Content 高度随行数增长，滚动条范围正确
                RectTransform contentRt = rowsRoot as RectTransform;
                if (contentRt != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);

                // 回到榜单顶部
                if (scrollRect != null)
                {
                    Canvas.ForceUpdateCanvases();
                    scrollRect.verticalNormalizedPosition = 1f;
                }
            }

            UpdateMyInfo();
        }

        private static void FillRow(Transform row, int index, LeaderboardEntry entry)
        {
            TMP_Text rankText = FindText(row, "名次");
            TMP_Text nameText = FindText(row, "玩家");
            TMP_Text scoreText = FindText(row, "积分");

            if (rankText != null)
            {
                rankText.text = (index + 1).ToString();
                rankText.color = index == 0 ? PodiumGold : index == 1 ? PodiumSilver : index == 2 ? PodiumBronze : Grey;
            }
            if (nameText != null)
            {
                nameText.text = entry.playerName;
                nameText.color = index < 3 ? White : RowGrey;
            }
            if (scoreText != null)
            {
                scoreText.text = entry.score.ToString("N0");
                scoreText.color = index < 3 ? Gold : RowGrey;
            }

            Transform accent = row.Find("Accent");
            if (accent != null)
            {
                accent.gameObject.SetActive(index < 3);
                Image img = accent.GetComponent<Image>();
                if (img != null)
                    img.color = index == 0 ? PodiumGold : index == 1 ? PodiumSilver : PodiumBronze;
            }

            Image bg = row.GetComponent<Image>();
            if (bg != null)
                bg.color = index % 2 == 0 ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.015f);
        }

        private static TMP_Text FindText(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }
    }
}
