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
        public static readonly string[] StatOrder = { "HP", "물리 공격", "물리 방어", "명중", "회피", "치명타율", "가드 확률", "행동 속도" };
        /// <summary>능력치 칸 아이콘 옆에 붙는 짧은 이름 (StatOrder와 같은 순서).</summary>
        public static readonly string[] StatShortNames = { "HP", "공격", "방어", "명중", "회피", "치명", "가드", "속도" };
        /// <summary>StatOrder에서 가드 확률 칸 번호.</summary>
        public const int GuardStatIndex = 6;
        /// <summary>StatOrder 칸 → 능력치 배율 번호 (리더 효과 · 패시브 자신 능력치 순서: HP 공격 방어 명중 회피 치명 속도). -1 = 배율 없음.</summary>
        public static readonly int[] StatFactorIndex = { 0, 1, 2, 3, 4, 5, -1, 6 };

        [Header("위쪽")]
        public Text costText;
        public Text nameText;
        public Text levelText;
        public Image expFill;

        [Header("그림 · 능력치")]
        public Image portrait;
        public Text[] statValues = new Text[8];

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
        [Tooltip("약점 무기 · 버팀칸")]
        public Text weaknessText;
        public Text leaderText;
        public Text infoText;

        [Header("스킬 설명창")]
        public GameObject tooltip;
        public Text tooltipText;

        [Header("잠긴 장수 (12-23)")]
        [Tooltip("스킬 · 상세 자리를 덮는 칸 (자물쇠 + 여는 조건)")]
        public GameObject lockedRoot;
        public Text lockedText;
        public Color silhouetteColor = new Color(0.02f, 0.02f, 0.04f);

        private Sprite[] frames;
        private float frameRate = 10f;
        private float frameTimer;
        private int frame;

        private void Awake()
        {
            HideTooltip();
            ShowSkillTab();
        }

        /// <summary>잠긴 장수: 검은 실루엣 + 이름 + 여는 조건만 (능력치 · 기술은 가린다).</summary>
        public void ShowLocked(UnitData data, string condition)
        {
            Show(data, 1, 0f);
            if (data == null) return;
            portrait.color = silhouetteColor;
            frames = null; // 멈춘 그림
            costText.text = "?";
            foreach (var t in statValues) if (t != null) t.text = "?";
            if (lockedText != null) lockedText.text = $"<color=#ffd27a>{condition}</color>하면 열립니다";
            if (lockedRoot != null) lockedRoot.SetActive(true);
        }

        /// <param name="level">현재 레벨 (표시용)</param>
        /// <param name="expRatio">경험치 바 비율 0~1</param>
        public void Show(UnitData data, int level, float expRatio)
        {
            HideTooltip();
            gameObject.SetActive(data != null);
            if (data == null) return;

            if (lockedRoot != null) lockedRoot.SetActive(false);
            portrait.color = Color.white;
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
                if (statValues[i] != null) statValues[i].text = FormatStat(data, i);

            // 스킬
            for (int i = 0; i < activeSlots.Length; i++)
            {
                var sk = SquadMember.ActiveOf(data, i);
                activeSlots[i].Set(sk != null ? sk.skillName + EnergyDots(sk, SquadMember.SkillOpen(data, i)) : null,
                    sk != null ? SkillPrefix(sk) + UnitTextUtil.SkillDescWithTarget(sk) : null, SquadMember.SkillOpen(data, i),
                    SkillSlotView.NeedShort(i, false), SkillSlotView.NeedLong);
            }
            // 패시브: 고유 패시브 하나 (보스 장수는 3개). 처음부터 늘 켜져 있다
            var passives = data.Passives;
            for (int i = 0; i < passiveSlots.Length; i++)
            {
                var sk = passives != null && i < passives.Length ? passives[i] : null;
                passiveSlots[i].gameObject.SetActive(sk != null);
                if (sk != null) passiveSlots[i].Set(sk.skillName, RowPrefix(sk.usableRow) + sk.description, true, "", "");
            }

            // 상세
            classText.text = UnitTextUtil.ToKorean(data.classTypes);
            weaponText.text = UnitTextUtil.ToKorean(data.weaponType);
            if (weaknessText != null) weaknessText.text = UnitTextUtil.WeaknessLine(data);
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

        /// <summary>StatOrder 순서의 i번째 능력치 기본값 (가드 = 가드 패시브 확률, 없으면 0).</summary>
        public static int BaseStat(UnitData d, int i)
        {
            if (d == null) return 0;
            var s = d.stats;
            int[] values = { s.hp, s.attack, s.defense, s.accuracy, s.evasion, s.critRate, BaseGuardChance(d), s.speed };
            return i >= 0 && i < values.Length ? values[i] : 0;
        }

        /// <summary>가드 패시브의 확률 (가드 패시브가 없으면 0).</summary>
        public static int BaseGuardChance(UnitData d)
        {
            if (d == null || d.Passives == null) return 0;
            foreach (var p in d.Passives)
                if (p != null && p.effect == PassiveEffect.Guard && p.trigger == PassiveTrigger.SelfAttacked) return p.chance;
            return 0;
        }

        /// <summary>% 로 보여주는 칸인가 (치명타율 · 가드 확률).</summary>
        public static bool IsPercentStat(int i) => i == 5 || i == GuardStatIndex;

        /// <summary>StatOrder 순서의 i번째 능력치를 글자로 (치명타율 · 가드 확률은 %).</summary>
        public static string FormatStat(UnitData d, int i) => FormatValue(BaseStat(d, i), i);

        public static string FormatValue(int v, int i) => IsPercentStat(i) ? $"{v}%" : v.ToString();

        /// <summary>리더 효과 한 줄 (리더가 아니면 "-").</summary>
        public static string LeaderEffectText(UnitData data)
        {
            if (data == null || !data.isLeader || data.leaderEffect == null) return "-";
            return $"{data.leaderEffect.effectName}: {data.leaderEffect.description}";
        }

        private const string EnergyColor = "#66D1FF", EnergyLockedColor = "#4A7A90"; // 전투 화면의 기력과 같은 하늘색 · 잠긴 기술은 어둡게

        /// <summary>좁은 칸의 기술 이름 뒤에 붙는 기력 점 (0이면 빈 동그라미).</summary>
        public static string EnergyDots(ActiveSkillData s, bool open) =>
            $" <color={(open ? EnergyColor : EnergyLockedColor)}>{Dots(s)}</color>";

        /// <summary>편성 · 연구소 카드의 이름 띠 왼쪽에 쓰는 기력 ("기력 ●●", 0이면 빈 동그라미).</summary>
        public static string EnergyTag(ActiveSkillData s, bool open) =>
            $"<color={(open ? EnergyColor : EnergyLockedColor)}>기력 {Dots(s)}</color>";

        private static string Dots(ActiveSkillData s) => s.energyCost > 0 ? new string('●', s.energyCost) : "○";

        /// <summary>액티브 설명 앞에 붙는 것: 드는 기력 (0이면 없음) · 쓰는 열</summary>
        public static string SkillPrefix(ActiveSkillData s) =>
            (s.energyCost > 0 ? $"[기력 {s.energyCost}] " : "") + RowPrefix(s.usableRow);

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
