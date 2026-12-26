using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>회복소의 "돌봐야 할 유닛" 한 줄: 그림 · 이름 · 있는 곳 · HP 막대 · 상처 점 · 상태 이름표. 눌러서 고른다 (12-25).</summary>
    public class RecoveryCandidateRow : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        public Image frame, inner;
        public UIFrameAnimator anim;
        public Text nameText;
        [Tooltip("있는 곳: 부대 1 · 전열")]
        public Text placeText;
        [Tooltip("HP 막대 (너비를 바꾼다). 상처가 있으면 그만큼 짧다")]
        public RectTransform hpFill;
        public float hpWidth = 150f;
        [Tooltip("상처 점 (켜짐 = 상처)")]
        public Image[] woundDots;
        public Image tagBack;
        public Text tagText;

        public Color normalColor = new Color(0.36f, 0.37f, 0.46f), selectedColor = Color.white;
        public Color innerColor = new Color(0.13f, 0.14f, 0.18f), innerSelectedColor = new Color(0.3f, 0.33f, 0.45f);
        public Color woundOnColor = new Color(1f, 0.42f, 0.37f), woundOffColor = new Color(0.27f, 0.28f, 0.34f);
        [Tooltip("이름표 색: 위독 · 쓰러짐 · 상처 · 회복 중")]
        public Color[] tagColors = { new Color(0.6f, 0.16f, 0.16f), new Color(0.42f, 0.3f, 0.12f), new Color(0.28f, 0.29f, 0.36f), new Color(0.16f, 0.3f, 0.24f) };

        private static readonly string[] TagNames = { "위독", "쓰러짐", "상처", "회복 중" };

        public void Bind(SquadMember member, string place, bool selected)
        {
            bool has = member != null && member.data != null;
            gameObject.SetActive(has);
            if (!has) return;
            frame.color = selected ? selectedColor : normalColor;
            inner.color = selected ? innerSelectedColor : innerColor;
            anim.SetFrames(member.data.idleFrames, member.data.frameRate);
            anim.SetPlaying(false);
            nameText.text = (member.IsLeader ? "★" : "") + member.data.unitName;
            placeText.text = place;
            float hp = member.IsDead ? 0f : member.hpRatio * (1f - member.wounds * SquadMember.WoundHpPercent / 100f);
            hpFill.sizeDelta = new Vector2(hpWidth * Mathf.Clamp01(hp), hpFill.sizeDelta.y);
            for (int i = 0; i < woundDots.Length; i++) woundDots[i].color = i < member.wounds ? woundOnColor : woundOffColor;
            int tag = member.IsRecovering ? 3 : member.IsCritical ? 0 : member.IsDead ? 1 : 2;
            tagBack.color = tagColors[tag];
            tagText.text = TagNames[tag];
        }
    }
}
