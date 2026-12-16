using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 独立排行榜界面：读取本地排行榜数据，渲染可滚动榜单与「我的排名 / 我的最佳」。
    /// 数据来自 LeaderboardStore（persistentDataPath/leaderboard.json），按分数从高到低排列。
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

        private void Start()
        {
            // 场景里已用持久监听绑定过「返回」时不再重复添加，否则一次点击会触发两次跳转：
            // 第二次加载主场景时标记已被消费，会退回开始界面（表现为偶发跳错界面）。
            if (backButton != null && backButton.onClick.GetPersistentEventCount() == 0)
                backButton.onClick.AddListener(ReturnToMenu);
            Refresh();
        }

        private void Update()
        {
            // Esc 快速返回主界面
            if (Input.GetKeyDown(KeyCode.Escape)) ReturnToMenu();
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

            int myBest = myIndex >= 0 ? list[myIndex].score : 0;
            if (myRankText != null) myRankText.text = myIndex >= 0 ? "第 " + (myIndex + 1) + " 名" : "未上榜";
            if (myBestText != null) myBestText.text = myBest > 0 ? myBest.ToString("N0") + " 分" : "-- 分";

            BuildRows(list, user, myIndex);
        }

        private void BuildRows(List<LeaderboardEntry> list, string user, int myIndex)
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
                FillRow(row.transform, i, list[i], i == myIndex);
            }

            if (emptyHint != null) emptyHint.SetActive(list.Count == 0);

            RectTransform contentRt = rowsRoot as RectTransform;
            if (contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private static void FillRow(Transform row, int index, LeaderboardEntry entry, bool isMe)
        {
            TMP_Text rankText = FindText(row, "名次");
            TMP_Text nameText = FindText(row, "玩家");
            TMP_Text scoreText = FindText(row, "积分");

            if (rankText != null)
            {
                rankText.text = (index + 1).ToString();
                rankText.color = index == 0 ? Gold : index == 1 ? PodiumSilver : index == 2 ? PodiumBronze : Grey;
            }

            if (nameText != null)
            {
                nameText.text = entry.playerName;
                nameText.color = index < 3 ? White : Grey;
            }

            if (scoreText != null)
            {
                scoreText.text = entry.score.ToString("N0");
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

            // 自己的那条记录用金色底突出显示
            Image bg = row.GetComponent<Image>();
            if (bg != null)
            {
                if (isMe) bg.color = new Color(244f / 255f, 199f / 255f, 108f / 255f, 0.14f);
                else bg.color = index % 2 == 0 ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.015f);
            }
        }

        private static TMP_Text FindText(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }
    }
}
