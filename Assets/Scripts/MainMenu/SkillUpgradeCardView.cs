using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 숙련도 창 · 연구소의 액티브 카드 하나 (12-25): 편성의 스킬 카드와 같은 모양 (빨간 이름 띠 + 어두운 설명 칸).
    /// 잠김 = 전체가 어둡고 큰 자물쇠, 해금됨 = 빨간 띠, 강화 완료 = 빨간 띠 + 황금 테두리.
    /// 카드를 눌러 고르고, 해금 · 강화는 창의 버튼 하나로 한다 (MasteryPanel).
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 글자 · 색 · 보이기만 바꾼다.
    /// </summary>
    public class SkillUpgradeCardView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("카드 전체 (눌러서 고른다)")]
        public Button button;
        [Tooltip("고른 카드의 흰 테두리")]
        public GameObject selectedMark;
        [Tooltip("강화 완료의 황금 테두리")]
        public GameObject doneMark;
        [Tooltip("이름 띠 · 설명 칸")]
        public Image nameBg, descBg;
        public Text nameText;
        [Tooltip("이름 띠 왼쪽: 드는 기력")]
        public Text energyText;
        public Text descText;
        [Tooltip("강화하면 좋아지는 것")]
        public Text enhanceText;
        [Tooltip("이름 띠 오른쪽: 잠김 · 해금됨 · 강화 완료")]
        public Text stateText;
        public GameObject lockIcon;

        [Header("색 (띠 · 설명 칸은 편성의 스킬 카드와 같다)")]
        public Color nameColor = Color.white;
        public Color descColor = Color.white;
        [Range(0f, 1f)] public float lockedDim = 0.4f;
        public Color lockedTextColor = new Color(0.58f, 0.58f, 0.62f), enhanceColor = new Color(0.78f, 0.82f, 0.9f), doneColor = new Color(1f, 0.85f, 0.3f), doneTextColor = new Color(1f, 0.95f, 0.7f);

        /// <param name="unit">유닛 종류</param>
        /// <param name="index">액티브 번호 0~2</param>
        public void Bind(UnitData unit, int index, bool selected)
        {
            var a = MetaProgress.BaseActive(unit, index);
            int level = a == null ? 0 : MetaProgress.SkillLevel(unit, index);
            bool locked = level == 0, done = level >= MetaProgress.MaxSkillLevel;

            selectedMark.SetActive(selected);
            doneMark.SetActive(done);
            nameBg.color = locked ? Dim(nameColor) : nameColor;
            descBg.color = locked ? Dim(descColor) : descColor;
            lockIcon.SetActive(locked);
            nameText.text = a == null ? "새 기술" : done ? a.Enhanced().skillName : a.skillName;
            if (energyText != null) energyText.text = a == null ? "" : UnitDetailView.EnergyTag(a, !locked);
            descText.text = a == null ? "아직 만들고 있는 기술이다." : UnitDetailView.RowPrefix(a.usableRow) + a.description;
            enhanceText.text = locked ? "" : (done ? "강화됨: " : "강화하면: ") + a.EnhanceText();
            stateText.text = a == null ? "준비 중" : locked ? "잠김" : done ? "강화 완료" : "해금됨";
            nameText.color = descText.color = locked ? lockedTextColor : Color.white;
            stateText.color = locked ? lockedTextColor : done ? doneTextColor : Color.white;
            enhanceText.color = done ? doneColor : enhanceColor;
        }

        private Color Dim(Color c) => new Color(c.r * lockedDim, c.g * lockedDim, c.b * lockedDim, c.a);
    }
}
