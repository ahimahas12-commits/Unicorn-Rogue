using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 명령 칸의 카드 한 장 (기술 · 회유 · 방어, 12-27). 오브젝트는 빌드 스크립트가 만들고 여기서는 그림 · 글자 · 색만 바꾼다.
    ///   고른 카드: 위로 올라오고 주황 바탕 + 흰 테두리 · 커서가 있는 카드: 흰 테두리 · 못 쓰는 카드: 회색
    /// </summary>
    public class SkillCardView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        [Tooltip("카드 테두리 (평소 검정, 커서 · 고름 = 흰색)")]
        public Image frame;
        [Tooltip("바탕: 위쪽 색 · 아래로 갈수록 진해지는 색")]
        public Image fillTop;
        public Image fillBottom;
        [Tooltip("그림 뒤 어두운 칸 (방어 · 회유 카드는 없음)")]
        public Image iconPanel;
        public Image icon;
        public Text keyText;
        public Text nameText;
        [Tooltip("카드 맨 아래 한마디 (효과, 못 쓰면 까닭)")]
        public Text wordText;
        [Tooltip("드는 기력 구슬 (오른쪽 위, 오른쪽 끝부터)")]
        public Image[] costOrbs;
        [Tooltip("한마디 자리에 대신 보이는 '+구슬' (방어 카드)")]
        public GameObject gainOrb;

        [Header("모양")]
        [Tooltip("평소 자리 (캔버스 왼쪽 아래 기준)")]
        public Vector2 restPosition;
        [Tooltip("고른 카드가 올라오는 높이")]
        public float lift = 28f;
        public Color topColor = new Color(0.235f, 0.298f, 0.455f, 1f);
        public Color bottomColor = new Color(0.133f, 0.169f, 0.271f, 1f);
        public Color selectedTop = new Color(0.722f, 0.337f, 0.173f, 1f);
        public Color selectedBottom = new Color(0.427f, 0.165f, 0.11f, 1f);
        public Color disabledFill = new Color(0.165f, 0.173f, 0.2f, 1f);
        public Color frameColor = new Color(0.047f, 0.059f, 0.094f, 1f);
        public Color wordColor = new Color(0.56f, 0.86f, 1f, 1f);
        public Color selectedWordColor = new Color(1f, 0.88f, 0.55f, 1f);
        public Color disabledWordColor = new Color(0.85f, 0.5f, 0.45f, 1f);

        public void Show(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        /// <summary>그림 · 이름 · 한마디 · 드는 기력.</summary>
        public void SetContent(Sprite picture, string title, string word, int cost)
        {
            if (icon != null)
            {
                icon.sprite = picture;
                icon.enabled = picture != null;
            }
            if (nameText != null) nameText.text = title;
            if (wordText != null) wordText.text = word;
            if (gainOrb != null) gainOrb.SetActive(string.IsNullOrEmpty(word));
            if (costOrbs != null)
                for (int i = 0; i < costOrbs.Length; i++)
                    if (costOrbs[i] != null) costOrbs[i].gameObject.SetActive(i < cost);
        }

        /// <summary>쓸 수 있나 · 골랐나 · 커서가 있나에 맞춰 색과 높이를 바꾼다.</summary>
        public void SetState(bool usable, bool selected, bool cursor)
        {
            if (button != null) button.interactable = usable;
            if (frame != null) frame.color = usable && (selected || cursor) ? Color.white : frameColor;
            if (fillTop != null) fillTop.color = !usable ? disabledFill : selected ? selectedTop : topColor;
            if (fillBottom != null) fillBottom.color = !usable ? disabledFill : selected ? selectedBottom : bottomColor;
            if (iconPanel != null) iconPanel.color = usable ? new Color(0.055f, 0.071f, 0.125f, 1f) : new Color(0.11f, 0.114f, 0.133f, 1f);
            if (icon != null) icon.color = usable ? Color.white : new Color(0.38f, 0.38f, 0.4f, 1f);
            if (nameText != null) nameText.color = usable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
            if (keyText != null) keyText.color = usable ? new Color(1f, 1f, 1f, 0.7f) : new Color(0.47f, 0.47f, 0.47f, 1f);
            if (wordText != null) wordText.color = !usable ? disabledWordColor : selected ? selectedWordColor : wordColor;
            if (costOrbs != null) foreach (var o in costOrbs) if (o != null) o.color = usable ? Color.white : new Color(0.55f, 0.5f, 0.5f, 1f);
            ((RectTransform)transform).anchoredPosition = restPosition + (selected ? new Vector2(0f, lift) : Vector2.zero);
        }
    }
}
