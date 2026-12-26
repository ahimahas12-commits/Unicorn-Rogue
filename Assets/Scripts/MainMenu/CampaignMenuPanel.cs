using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 저장이 있을 때 [캠페인]을 누르면 뜨는 창 (12-25, GDD 12.17): [이어하기] / [새로 시작].
    /// 새로 시작은 저장을 덮어쓰므로 두 번 눌러야 한다. 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class CampaignMenuPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button continueButton;
        public Text continueInfoText;
        public Button newButton;
        public Text newNameText;
        public Text newInfoText;
        public Button closeButton;

        [Header("새로 시작 글")]
        public Color normalInfoColor = new Color(1f, 0.85f, 0.45f);
        public Color warningColor = new Color(1f, 0.5f, 0.4f);

        private System.Action continued, started;
        private bool newArmed;
        private string newInfo;

        /// <param name="saveInfo">저장 요약 (읽을 수 없는 저장이면 null)</param>
        /// <param name="newInfo">새로 시작할 부대 요약, 또는 시작할 수 없는 까닭</param>
        public void Open(string saveInfo, bool canStartNew, string newInfo, System.Action onContinue, System.Action onNew)
        {
            continued = onContinue;
            started = onNew;
            newArmed = false;
            this.newInfo = newInfo;
            continueButton.interactable = saveInfo != null;
            continueInfoText.text = saveInfo ?? "저장을 읽을 수 없습니다";
            newButton.interactable = canStartNew;
            RefreshNew();
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        private void RefreshNew()
        {
            newNameText.text = newArmed ? "정말 새로 시작" : "새로 시작";
            newInfoText.text = newArmed ? "지금까지의 캠페인이 사라집니다. 한 번 더 누르면 시작합니다." : newInfo;
            newInfoText.color = newArmed ? warningColor : normalInfoColor;
        }

        public void OnClickContinue()
        {
            var a = continued;
            continued = started = null; // 두 번 눌러도 한 번만
            a?.Invoke();
        }

        public void OnClickNew()
        {
            if (!newArmed)
            {
                newArmed = true;
                RefreshNew();
                return;
            }
            var a = started;
            continued = started = null;
            a?.Invoke();
        }

        public void OnClickClose()
        {
            continued = started = null;
            gameObject.SetActive(false);
        }
    }
}
