using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>연구소의 유닛 목록 한 칸: 그림 · 이름 · 숙련도 점. 다 끝낸 유닛은 황금 테두리, 고른 칸은 바탕이 밝다 (12-25).</summary>
    public class ResearchCellView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        [Tooltip("칸 테두리 (다 끝낸 유닛 = 금색)")]
        public Image frame;
        [Tooltip("칸 바탕 (고른 칸은 밝게)")]
        public Image inner;
        public UIFrameAnimator anim;
        public Text nameText;
        [Tooltip("숙련도 점 ●●○○○")]
        public Text pipText;
        [Tooltip("연구 가능 (지금 가진 병법서로) · 완료")]
        public Text stateText;

        public Color doneColor = new Color(1f, 0.85f, 0.3f);
        public Color normalColor = new Color(0.36f, 0.37f, 0.46f);
        [Tooltip("고른 칸의 테두리 (아직 다 끝내지 않은 유닛)")]
        public Color selectedColor = Color.white;
        public Color innerColor = new Color(0.13f, 0.14f, 0.18f), innerSelectedColor = new Color(0.3f, 0.33f, 0.45f);
        public Color readyTextColor = new Color(0.55f, 0.95f, 0.6f);

        public void Bind(UnitData unit, bool selected)
        {
            gameObject.SetActive(unit != null);
            if (unit == null) return;
            anim.SetFrames(unit.idleFrames, unit.frameRate);
            anim.SetPlaying(false);
            nameText.text = (unit.isLeader ? "★" : "") + unit.unitName;
            int m = MetaProgress.Mastery(unit);
            pipText.text = new string('●', m) + new string('○', MetaProgress.MaxMastery - m);
            bool done = m >= MetaProgress.MaxMastery;
            stateText.text = done ? "완료" : MetaProgress.CanUpgradeAny(unit) ? "연구 가능" : "";
            stateText.color = done ? doneColor : readyTextColor;
            frame.color = done ? doneColor : selected ? selectedColor : normalColor;
            inner.color = selected ? innerSelectedColor : innerColor;
        }
    }
}
