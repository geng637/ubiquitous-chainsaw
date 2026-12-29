using UnityEngine;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 双人 PVE 选人界面控制器。
    /// 左侧 Player1（房主）：点选择按钮 → 跳转到 CharacterSelect 场景选人 → 返回填充
    /// 右侧 Player2（联机玩家）：等待远程玩家选择，本地不操作
    /// 
    /// 准备/前进逻辑：
    /// - 房主选完 Player1 → 房主准备按钮可用
    /// - 联机玩家选完 Player2（本地模拟）→ 联机玩家准备按钮可用
    /// - 两人都点准备 → 前进按钮可用 → 点击进地图
    /// </summary>
    public class PveCharacterSelectController : MonoBehaviour
    {
        [Header("角色卡槽位（中间两个）")]
        public Image Player1Slot;
        public Image Player2Slot;

        [Header("未知角色卡 Sprite")]
        public Sprite UnknownSprite;

        [Header("选择按钮（下方）")]
        public Button SelectButton;

        [Header("准备按钮（两个玩家各一个）")]
        public Button Player1ReadyButton;
        public Button Player2ReadyButton;

        [Header("开始按钮（两人都准备后启用）")]
        public Button StartButton;

        [Header("玩家名字显示（选中角色后显示，空则不显示）")]
        public Text Player1NameText;
        public Text Player2NameText;

        private bool _player1Ready = false;
        private bool _player2Ready = false;
        private bool _player1Selected = false;
        private bool _player2Selected = false;

        private void Start()
        {
            // 初始化为未知卡
            if (Player1Slot != null && UnknownSprite != null) Player1Slot.sprite = UnknownSprite;
            if (Player2Slot != null && UnknownSprite != null) Player2Slot.sprite = UnknownSprite;

            // 初始禁用准备按钮和开始按钮
            if (Player1ReadyButton != null) Player1ReadyButton.interactable = false;
            if (Player2ReadyButton != null) Player2ReadyButton.interactable = false;
            if (StartButton != null) StartButton.interactable = false;

            // 检查是否是从 CharacterSelect 返回（带选中角色数据）
            ApplyPendingSelection();
        }

        /// <summary>跳转到独立的 CharacterSelect 场景选人（房主只选 Player1）</summary>
        public void JumpToCharacterSelect()
        {
            // 房主已选完，不再跳转
            if (_player1Selected)
            {
                Debug.Log("[PVE选人] 房主已选完 Player1");
                return;
            }

            // 记录要填充的槽位（固定为 0 = Player1）
            PveRunState.PendingSlot = 0;
            Debug.Log("[PVE选人] 房主跳转 CharacterSelect 选 Player1");

            // 跳转到选人场景
            SceneJumpController.JumpToScene("CharacterSelect");
        }

        /// <summary>从 CharacterSelect 返回后，应用选中的角色到对应槽位</summary>
        private void ApplyPendingSelection()
        {
            if (PveRunState.PendingSlot < 0 || string.IsNullOrEmpty(PveRunState.SelectedCharacterName))
                return;

            int slot = PveRunState.PendingSlot;
            string charName = PveRunState.SelectedCharacterName;
            string spritePath = PveRunState.SelectedCharacterSpritePath;

            // 根据角色名加载对应 sprite
            Sprite charSprite = null;
            if (!string.IsNullOrEmpty(spritePath))
            {
#if UNITY_EDITOR
                charSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
#endif
            }

            if (slot == 0 && Player1Slot != null)
            {
                if (charSprite != null) Player1Slot.sprite = charSprite;
                if (Player1NameText != null) Player1NameText.text = charName;
                _player1Selected = true;
                Debug.Log("[PVE选人] Player1 = " + charName);

                // 房主选完 → 房主准备按钮可用
                if (Player1ReadyButton != null) Player1ReadyButton.interactable = true;
            }
            else if (slot == 1 && Player2Slot != null)
            {
                if (charSprite != null) Player2Slot.sprite = charSprite;
                if (Player2NameText != null) Player2NameText.text = charName;
                _player2Selected = true;
                Debug.Log("[PVE选人] Player2 = " + charName);

                // 联机玩家选完 → 联机玩家准备按钮可用
                if (Player2ReadyButton != null) Player2ReadyButton.interactable = true;
            }

            // 清空跨场景数据
            PveRunState.Reset();
        }

        /// <summary>房主准备按钮点击</summary>
        public void OnPlayer1Ready()
        {
            if (!_player1Selected) return;

            _player1Ready = !_player1Ready;
            UpdateReadyButtonVisual(Player1ReadyButton, _player1Ready);
            CheckAllReady();
        }

        /// <summary>联机玩家准备按钮点击（本地模拟，实际由网络同步触发）</summary>
        public void OnPlayer2Ready()
        {
            if (!_player2Selected) return;

            _player2Ready = !_player2Ready;
            UpdateReadyButtonVisual(Player2ReadyButton, _player2Ready);
            CheckAllReady();
        }

        /// <summary>更新准备按钮视觉（绿色=已准备，白色=未准备）</summary>
        private void UpdateReadyButtonVisual(Button btn, bool ready)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = ready ? new Color(0.3f, 0.85f, 0.35f, 1f) : Color.white;
            }
        }

        /// <summary>检查两人是否都准备，启用/禁用前进按钮</summary>
        private void CheckAllReady()
        {
            if (StartButton == null) return;
            StartButton.interactable = _player1Ready && _player2Ready;
            Debug.Log("[PVE选人] Player1Ready=" + _player1Ready + " Player2Ready=" + _player2Ready + " StartButton=" + StartButton.interactable);
        }

        /// <summary>清空两个槽位（重新选择）</summary>
        public void ClearSlots()
        {
            if (Player1Slot != null && UnknownSprite != null) Player1Slot.sprite = UnknownSprite;
            if (Player2Slot != null && UnknownSprite != null) Player2Slot.sprite = UnknownSprite;
            if (Player1NameText != null) Player1NameText.text = "";
            if (Player2NameText != null) Player2NameText.text = "";

            _player1Selected = false;
            _player2Selected = false;
            _player1Ready = false;
            _player2Ready = false;

            if (Player1ReadyButton != null)
            {
                Player1ReadyButton.interactable = false;
                UpdateReadyButtonVisual(Player1ReadyButton, false);
            }
            if (Player2ReadyButton != null)
            {
                Player2ReadyButton.interactable = false;
                UpdateReadyButtonVisual(Player2ReadyButton, false);
            }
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
