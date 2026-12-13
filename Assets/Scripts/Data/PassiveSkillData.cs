using UnityEngine;

namespace UnicornRogue
{
    /// <summary>패시브 스킬 = 조건이 맞으면 발동하는 기술 (확률 발동 또는 항상 적용).</summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Passive Skill", fileName = "Passive_")]
    public class PassiveSkillData : ScriptableObject
    {
        public string skillName;
        [TextArea] public string description;

        [Tooltip("이 스킬이 발동할 수 있는 열")]
        public RowRestriction usableRow = RowRestriction.Any;
        [Tooltip("언제 발동하나 (Always = 항상 적용, 확률·횟수 제한 없음)")]
        public PassiveTrigger trigger = PassiveTrigger.SelfAttacked;
        [Tooltip("발동 확률 (%)")]
        [Range(0, 100)] public int chance = 100;
        [Tooltip("효과")]
        public PassiveEffect effect = PassiveEffect.Guard;

        [Header("가드 · 대신 맞기")]
        [Tooltip("받는 피해 감소율 (%)")]
        public int guardReduction = 50;

        [Header("반격")]
        [Tooltip("반격의 공격 배율 (%)")]
        public int counterPower = 100;
        [Tooltip("반격의 명중 배율 (%). 100 = 1배")]
        public int counterAccuracyMultiplier = 100;

        [Header("피해 배율")]
        [Tooltip("이 클래스 타입을 공격할 때만 적용")]
        public ClassType targetClass = ClassType.Infantry;
        public float damageMultiplier = 2f;

        [Header("수치 효과 (행동속도 · 회피 · 공격 · 위력 · 회복)")]
        [Tooltip("효과의 크기. SpeedUp = 속도 +%, EvasionVsWeapon = 회피 +, AttackPerAlly = 1기당 공격 +%, PowerByTargetHp = 최대 위력 +%, HealLowestAlly = 최대 HP의 %")]
        public int value;
        [Tooltip("EvasionVsWeapon: 이 무기 타입의 공격일 때")]
        public WeaponType weaponType = WeaponType.Sword;
        [Tooltip("AttackPerAlly: 셀 아군 클래스")]
        public ClassType allyClass = ClassType.Cavalry;
        [Tooltip("AttackUpWhenHit: 쌓이는 공격 상승의 최대치 (%)")]
        public int maxValue;

        [HideInInspector] public int builderVersion;

        /// <summary>확률 · 라운드당 횟수 제한 없이 항상 적용되는 패시브인가.</summary>
        public bool IsAlways => trigger == PassiveTrigger.Always;
    }
}
