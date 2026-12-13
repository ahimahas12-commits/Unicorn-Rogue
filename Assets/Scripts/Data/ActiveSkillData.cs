using UnityEngine;

namespace UnicornRogue
{
    /// <summary>액티브 스킬 = 자기 차례에 쓰는 공격 기술. 라운드마다 1번.</summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Active Skill", fileName = "Active_")]
    public class ActiveSkillData : ScriptableObject
    {
        public string skillName;
        [TextArea] public string description;

        [Tooltip("이 스킬을 쓸 수 있는 열")]
        public RowRestriction usableRow = RowRestriction.Any;
        [Tooltip("대상 고르기")]
        public TargetRule targetRule = TargetRule.FrontFirst;

        [Tooltip("공격 배율 (%). 피해 = (물리 공격 - 물리 방어) × 공격 배율 / 100.\n소 ±20 · 중 ±40 · 대 ±60 (예: + = 120, -- = 60)")]
        public int physicalPower = 100;

        [Tooltip("명중 배율 (%). 명중률 = (명중 - 회피) × 명중 배율 / 100.\n소 ±20 · 중 ±40 · 대 ±60")]
        public int accuracyMultiplier = 100;

        [Tooltip("공격 횟수 (같은 대상)")]
        [Min(1)] public int hitCount = 1;

        [Header("선공 보너스 (라운드에서 가장 먼저 행동할 때 배율에 더함)")]
        public int firstStrikePowerBonus;
        public int firstStrikeAccuracyBonus;

        [Header("특정 클래스 대상")]
        [Tooltip("이 클래스를 공격할 때 아래 효과 (None = 없음)")]
        public ClassType vsClass = ClassType.None;
        [Tooltip("vsClass 대상 피해 배율 (1 = 그대로)")]
        public float vsClassDamageMultiplier = 1f;
        [Tooltip("vsClass 대상이면 이 확률(%)로 한 번 더 공격")]
        [Range(0, 100)] public int vsClassExtraHitChance;

        [Header("처치 보너스")]
        [Tooltip("이 공격으로 적을 쓰러뜨리면 자신의 최대 HP의 몇 % 회복")]
        public int healOnKillPercent;

        [HideInInspector] public int builderVersion;
    }
}
