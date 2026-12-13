using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 메인 화면 왼쪽의 유닛 상세.
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 3. 메인 화면 씬 만들기)가 미리 만들어 두고,
    /// 여기서는 글자·그림·색만 바꾼다.
    /// </summary>
    public class UnitDetailView : MonoBehaviour
    {
        /// <summary>능력치 칸 순서. statValues도 이 순서.</summary>
        public static readonly string[] StatOrder = { "HP", "물리 공격", "물리 방어", "명중", "회피", "치명타율", "행동 속도" };
        /// <summary>능력치 칸 아이콘 옆에 붙는 짧은 이름 (StatOrder와 같은 순서).</summary>
        public static readonly string[] StatShortNames = { "HP", "공격", "방어", "명중", "회피", "치명", "속도" };

        [Header("위쪽")]
        public Text costText;
        public Text nameText;
        public Text levelText;
        public Image expFill;

        [Header("그림 · 능력치")]
        public Image portrait;
        public Text[] statValues = new Text[7];

        [Header("탭")]
        public Image skillTabImage;
        public Image detailTabImage;
        public GameObject skillPanel;
        public GameObject detailPanel;
        public Color tabOnColor = new Color(0.95f, 0.72f, 0.2f);
        public Color tabOffColor = new Color(0.55f, 0.45f, 0.25f);

        [Header("스킬 탭")]
        public SkillSlotView[] activeSlots = new SkillSlotView[3];
        public SkillSlotView[] passiveSlots = new SkillSlotView[3];

        [Header("상세 탭")]
        public Text classText;
        public Text weaponText;
        public Text leaderText;
        public Text infoText;

        [Header("스킬 설명창")]
        public GameObject tooltip;
        public Text tooltipText;

        private Sprite[] frames;
        private float frameRate = 10f;
        private float frameTimer;
        private int frame;

        private void Awake()
        {
            HideTooltip();
            ShowSkillTab();
        }

        /// <param name="level">현재 레벨 (스킬 습득 여부를 정함)</param>
        /// <param name="expRatio">경험치 바 비율 0~1</param>
        public void Show(UnitData data, int level, float expRatio)
        {
            HideTooltip();
            gameObject.SetActive(data != null);
            if (data == null) return;

            costText.text = data.cost.ToString();
            nameText.text = (data.isLeader ? "★" : "") + data.unitName;
            levelText.text = $"Lv.{level}";
            expFill.fillAmount = Mathf.Clamp01(expRatio);

            // 그림 (대기 애니메이션)
            frames = data.idleFrames;
            frameRate = Mathf.Max(1f, data.frameRate);
            frame = 0;
            frameTimer = 0f;
            portrait.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            portrait.enabled = portrait.sprite != null;

            // 능력치
            for (int i = 0; i < statValues.Length && i < StatOrder.Length; i++)
                if (statValues[i] != null) statValues[i].text = FormatStat(data.stats, i);

            // 스킬
            for (int i = 0; i < activeSlots.Length; i++)
            {
                var sk = data.learnableActives != null && i < data.learnableActives.Length ? data.learnableActives[i] : null;
                int lv = UnitData.ActiveLearnLevels[i];
                activeSlots[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? RowPrefix(sk.usableRow) + sk.description : null, level >= lv, lv);
            }
            for (int i = 0; i < passiveSlots.Length; i++)
            {
                var sk = data.learnablePassives != null && i < data.learnablePassives.Length ? data.learnablePassives[i] : null;
                int lv = UnitData.PassiveLearnLevels[i];
                passiveSlots[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? RowPrefix(sk.usableRow) + sk.description : null, level >= lv, lv);
            }

            // 상세
            classText.text = UnitTextUtil.ToKorean(data.classTypes);
            weaponText.text = UnitTextUtil.ToKorean(data.weaponType);
            if (leaderText != null) leaderText.text = LeaderEffectText(data);
            infoText.text = string.IsNullOrEmpty(data.description) ? "-" : data.description;
        }

        public void ShowSkillTab() => SetTab(true);
        public void ShowDetailTab() => SetTab(false);

        private void SetTab(bool skill)
        {
            HideTooltip();
            skillPanel.SetActive(skill);
            detailPanel.SetActive(!skill);
            skillTabImage.color = skill ? tabOnColor : tabOffColor;
            detailTabImage.color = skill ? tabOffColor : tabOnColor;
        }

        public void ShowTooltip(string text)
        {
            if (tooltip == null) return;
            tooltipText.text = text;
            tooltip.SetActive(true);
        }

        public void HideTooltip()
        {
            if (tooltip != null) tooltip.SetActive(false);
        }

        /// <summary>StatOrder 순서의 i번째 능력치를 글자로 (치명타율은 %).</summary>
        public static string FormatStat(UnitStats s, int i)
        {
            int[] values = { s.hp, s.attack, s.defense, s.accuracy, s.evasion, s.critRate, s.speed };
            if (i < 0 || i >= values.Length) return "-";
            return i == 5 ? $"{values[i]}%" : values[i].ToString();
        }

        /// <summary>리더 효과 한 줄 (리더가 아니면 "-").</summary>
        public static string LeaderEffectText(UnitData data)
        {
            if (data == null || !data.isLeader || data.leaderEffect == null) return "-";
            return $"{data.leaderEffect.effectName}: {data.leaderEffect.description}";
        }

        public static string RowPrefix(RowRestriction r)
        {
            switch (r)
            {
                case RowRestriction.FrontOnly: return "[전열 전용] ";
                case RowRestriction.BackOnly:  return "[후열 전용] ";
                default:                       return "";
            }
        }

        private void Update()
        {
            if (frames == null || frames.Length < 2) return;
            frameTimer += Time.deltaTime;
            if (frameTimer < 1f / frameRate) return;
            frameTimer = 0f;
            frame = (frame + 1) % frames.Length;
            portrait.sprite = frames[frame];
        }
    }
}
