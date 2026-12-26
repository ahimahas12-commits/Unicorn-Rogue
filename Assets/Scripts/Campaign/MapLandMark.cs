using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>천하 지도의 땅 위 표시: 이름 · 주인 · 남은 수비 칸 · 빈 땅 값 · 나와 있는 장수의 얼굴 (12-26). 오브젝트는 빌드 스크립트가 만든다.</summary>
    public class MapLandMark : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text nameText;
        [Tooltip("성이 있는 땅에만: 주인 이름")]
        public Text ownerText;
        [Tooltip("남은 수비 칸 (그 땅의 수비보다 많은 칸은 숨김)")]
        public Image[] pips;
        [Tooltip("수비 칸 자리의 글 (빈 땅 값 · 두목 출현 등)")]
        public Text noteText;
        [Tooltip("장수가 와 있을 때만 보이는 얼굴")]
        public GameObject generalBox;
        public UIFrameAnimator generalAnim;

        public Color pipOnColor = new Color(0.95f, 0.75f, 0.25f), pipOffColor = new Color(0.12f, 0.12f, 0.16f);
        public Color nameColor = Color.white, emptyNameColor = new Color(0.77f, 0.75f, 0.69f);

        private UnitData shown;

        /// <param name="maxDefense">0 = 수비 칸을 보이지 않는다</param>
        /// <param name="general">지금 이 땅에 나와 있는 장수 (없으면 null)</param>
        public void Bind(bool owned, string owner, int defense, int maxDefense, string note, UnitData general)
        {
            nameText.color = owned ? nameColor : emptyNameColor;
            if (ownerText != null) ownerText.text = owner;
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < maxDefense);
                pips[i].color = i < defense ? pipOnColor : pipOffColor;
            }
            // 칸 수가 달라도 줄이 가운데 오게
            if (maxDefense > 0)
            {
                float step = pips.Length > 1 ? pips[1].rectTransform.anchoredPosition.x - pips[0].rectTransform.anchoredPosition.x : 0f;
                float left = -((Mathf.Min(maxDefense, pips.Length) - 1) * step + pips[0].rectTransform.sizeDelta.x) / 2f;
                for (int i = 0; i < pips.Length; i++)
                    pips[i].rectTransform.anchoredPosition = new Vector2(left + i * step, pips[i].rectTransform.anchoredPosition.y);
            }
            noteText.text = note;
            generalBox.SetActive(general != null);
            if (general == null || general == shown) return;
            shown = general;
            generalAnim.SetFrames(general.idleFrames, general.frameRate);
            generalAnim.SetPlaying(true);
        }
    }
}
