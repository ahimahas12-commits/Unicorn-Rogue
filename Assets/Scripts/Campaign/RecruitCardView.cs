using UnityEngine;
using UnityEngine.UI;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 모병소의 후보 한 명 (그림 · 레벨 · 값 · 이름 · 병종 · 고유 패시브 · 능력치 · 특성). 눌러서 고르고, 모병은 [확인] 위의 버튼 하나로 한다 (12-25).
    /// 데려간 칸은 "모병 완료".
    /// </summary>
    public class RecruitCardView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("카드 전체 (눌러서 고른다)")]
        public Button button;
        [Tooltip("고른 카드의 흰 테두리")]
        public GameObject selectedMark;
        public Image inner;
        public GameObject content;
        public Text emptyText;
        public UIFrameAnimator anim;
        public Text levelText, costText;
        public Text nameText;
        public Text classText;
        [Tooltip("고유 패시브 이름 · 설명")]
        public Text innateNameText, innateText;
        [Tooltip("능력치 값: HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도")]
        public Text[] statTexts;
        public TraitChipView[] traitChips = new TraitChipView[TraitTable.MaxTraits];
        [Tooltip("특성이 없을 때")]
        public Text noTraitText;

        public Color affordColor = new Color(1f, 0.85f, 0.45f);
        public Color tooExpensiveColor = new Color(1f, 0.5f, 0.45f);
        public Color innerColor = new Color(0.13f, 0.14f, 0.18f), innerSelectedColor = new Color(0.2f, 0.23f, 0.33f);

        public void Bind(SquadMember m, int cost, bool enoughGold, bool selected)
        {
            bool has = m != null && m.data != null;
            content.SetActive(has);
            emptyText.gameObject.SetActive(!has);
            button.interactable = has;
            selectedMark.SetActive(has && selected);
            inner.color = has && selected ? innerSelectedColor : innerColor;
            if (!has) return;
            anim.SetFrames(m.data.idleFrames, m.data.frameRate);
            levelText.text = $"Lv.{m.level}";
            costText.text = $"군자금 {cost}";
            costText.color = enoughGold ? affordColor : tooExpensiveColor;
            nameText.text = m.data.unitName;
            classText.text = $"{UnitTextUtil.ToKorean(m.data.classTypes)} · {UnitTextUtil.ToKorean(m.data.weaponType)}";
            string origin = RunState.InCampaign ? RunState.Campaign.OriginLine(m.data) : "";
            if (origin != "") classText.text += " · " + origin;
            var innate = m.data.innatePassive;
            innateNameText.text = innate != null ? $"고유 「{innate.skillName}」" : "";
            innateText.text = innate != null ? innate.description.Replace("\n", " ") : "";
            for (int i = 0; i < statTexts.Length; i++) statTexts[i].text = Mathf.RoundToInt(m.EffectiveStat(i)).ToString();
            for (int i = 0; i < traitChips.Length; i++)
                traitChips[i].Set(i < m.traits.Count ? TraitTable.Get(m.traits[i]) : null);
            noTraitText.gameObject.SetActive(m.traits.Count == 0);
        }
    }
}
