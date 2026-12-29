using UnityEngine;
using UnityEngine.UI;

namespace UbiquitousChainsaw
{
    /// <summary>
    /// 联机邀请面板控制器。
    /// 房主点邀请按钮 → 弹出面板 → 左边显示在线玩家，右边显示邀请按钮。
    /// </summary>
    public class InvitePanelController : MonoBehaviour
    {
        [Header("邀请面板")]
        public GameObject Panel;

        [Header("邀请按钮（房主点击弹出面板）")]
        public Button InviteButton;

        private void Start()
        {
            if (Panel != null) Panel.SetActive(false);
            if (InviteButton != null)
                InviteButton.onClick.AddListener(OpenPanel);
        }

        public void OpenPanel()
        {
            if (Panel != null) Panel.SetActive(true);
        }

        public void ClosePanel()
        {
            if (Panel != null) Panel.SetActive(false);
        }
    }
}
