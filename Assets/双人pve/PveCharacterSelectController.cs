using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 双人 PVE 选人界面控制器。
    /// 中间两个未知角色卡（Player1 / Player2），下方「选择」按钮弹出角色列表，选中后替换未知卡。
    /// </summary>
    public class PveCharacterSelectController : MonoBehaviour
    {
        [Header("角色卡槽位（中间两个）")]
        public Image Player1Slot;
        public Image Player2Slot;

        [Header("未知角色卡 Sprite")]
        public Sprite UnknownSprite;

        [Header("可选角色列表")]
        public List<CharacterOption> Characters = new List<CharacterOption>();

        [Header("选择按钮（下方）")]
        public Button SelectButton;

        [Header("开始按钮（选人完成后启用）")]
        public Button StartButton;

        [Header("角色选择弹窗（默认隐藏）")]
        public GameObject SelectPanel;

        [Header("玩家名字显示（选中角色后显示，空则不显示）")]
        public Text Player1NameText;
        public Text Player2NameText;

        private int _nextSlotIndex = 0; // 0 = Player1, 1 = Player2, 2 = 满

        [System.Serializable]
        public class CharacterOption
        {
            public string Name;
            public Sprite Sprite;
            public Button Button;
        }

        private void Start()
        {
            // 初始化为未知卡
            if (Player1Slot != null && UnknownSprite != null) Player1Slot.sprite = UnknownSprite;
            if (Player2Slot != null && UnknownSprite != null) Player2Slot.sprite = UnknownSprite;

            // 隐藏弹窗
            if (SelectPanel != null) SelectPanel.SetActive(false);

            // 绑定选择按钮 → 打开弹窗
            if (SelectButton != null)
                SelectButton.onClick.AddListener(OpenSelectPanel);

            // 绑定弹窗里的角色按钮
            for (int i = 0; i < Characters.Count; i++)
            {
                int idx = i;
                if (Characters[i].Button != null)
                    Characters[i].Button.onClick.AddListener(() => OnCharacterSelected(idx));
            }
        }

        /// <summary>打开角色选择弹窗</summary>
        public void OpenSelectPanel()
        {
            if (_nextSlotIndex > 1)
            {
                Debug.Log("[PVE选人] 两个槽位已满，请先清空");
                return;
            }
            if (SelectPanel != null) SelectPanel.SetActive(true);
        }

        /// <summary>关闭角色选择弹窗</summary>
        public void CloseSelectPanel()
        {
            if (SelectPanel != null) SelectPanel.SetActive(false);
        }

        /// <summary>从弹窗里选中角色 → 替换下一个未知槽位</summary>
        public void OnCharacterSelected(int index)
        {
            if (_nextSlotIndex > 1)
            {
                Debug.Log("[PVE选人] 两个槽位已满");
                return;
            }

            var opt = Characters[index];
            if (opt == null || opt.Sprite == null) return;

            if (_nextSlotIndex == 0 && Player1Slot != null)
            {
                Player1Slot.sprite = opt.Sprite;
                if (Player1NameText != null) Player1NameText.text = opt.Name;
                Debug.Log("[PVE选人] Player1 = " + opt.Name);
                _nextSlotIndex = 1;
            }
            else if (_nextSlotIndex == 1 && Player2Slot != null)
            {
                Player2Slot.sprite = opt.Sprite;
                if (Player2NameText != null) Player2NameText.text = opt.Name;
                Debug.Log("[PVE选人] Player2 = " + opt.Name);
                _nextSlotIndex = 2;

                // 两个都选完 → 启用开始按钮
                if (StartButton != null) StartButton.interactable = true;
            }

            CloseSelectPanel();
        }

        /// <summary>清空两个槽位（重新选择）</summary>
        public void ClearSlots()
        {
            if (Player1Slot != null && UnknownSprite != null) Player1Slot.sprite = UnknownSprite;
            if (Player2Slot != null && UnknownSprite != null) Player2Slot.sprite = UnknownSprite;
            if (Player1NameText != null) Player1NameText.text = "";
            if (Player2NameText != null) Player2NameText.text = "";
            _nextSlotIndex = 0;

            // 清空后开始按钮重新禁用，避免上一局遗留状态
            if (StartButton != null) StartButton.interactable = false;
        }

        /// <summary>返回按钮点击：先重置选人状态，再回模式选择界面。</summary>
        public void OnBackButtonClicked()
        {
            ClearSlots();
            var controller = FindObjectOfType<ModeSelectScreenController>();
            if (controller != null)
                controller.BackToModeSelect();
            else
                UnityEngine.Debug.LogWarning("[PVE选人] 未找到 ModeSelectScreenController");
        }
    }
}
