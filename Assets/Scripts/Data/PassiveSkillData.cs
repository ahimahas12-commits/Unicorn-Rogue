using System.Collections.Generic;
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
        [Tooltip("가드: HP가 절반 이상일 때만 (텃세)")]
        public bool requireHpAboveHalf;
        [Tooltip("AllyEvaded 반격: 회피한 아군에게 회피↑가 걸려 있을 때만 (덤불 엄호 = 바위 뒤에 숨은 아군)")]
        public bool requireEvasionUp;
        [Tooltip("이 클래스 타입을 공격할 때만 적용 (SelfAttackedByClass 반격이면 이 클래스에게 공격받을 때)")]
        public ClassType targetClass = ClassType.Infantry;
        public float damageMultiplier = 2f;

        [Header("수치 효과 (행동속도 · 회피 · 공격 · 위력 · 회복)")]
        [Tooltip("효과의 크기. SpeedUp = 속도 +%, EvasionVsWeapon = 회피 +, AttackPerAlly = 1기당 공격 +%, PowerByTargetHp = 최대 위력 +%, HealLowestAlly = 자신 최대 HP의 %")]
        public int value;
        [Tooltip("EvasionVsWeapon: 이 무기 타입의 공격일 때")]
        public WeaponType weaponType = WeaponType.Sword;
        [Tooltip("AttackPerAlly: 셀 아군 클래스")]
        public ClassType allyClass = ClassType.Cavalry;
        [Tooltip("AttackUpWhenHit: 쌓이는 공격 상승의 최대치 (%)")]
        public int maxValue;
        [Tooltip("EvasionVsSlower의 단점: 나보다 속도가 높은 적에게 맞으면 받는 피해 +% (잔상, 12-22)")]
        public int damageFromFasterPercent;
        [Tooltip("AttackPerRowAlly: 같은 열 아군 1명마다 자신 방어 ±% (단점이면 음수)")]
        public int rowDefensePercent;

        [Header("켜져 있는 동안 이 유닛 자신의 능력치 ±% (단점이면 음수, 0 = 그대로)")]
        public int selfHpPercent;
        public int selfAttackPercent;
        public int selfDefensePercent;
        public int selfAccuracyPercent;
        public int selfEvasionPercent;
        public int selfCritPercent;
        public int selfSpeedPercent;
        [Tooltip("켜져 있는 동안 자신의 가드 확률 ± (%p, 예: -20)")]
        public int selfGuardChance;
        [Tooltip("켜져 있는 동안 자신이 가드할 때 막는 피해 ± (%p, 예: -10 = 피해 -50%가 -40%로)")]
        public int selfGuardReduction;

        // 장착 아이템 전용 (GearTable이 실행 중에 채운다): 유닛의 원래 수치와 상관없이 더하는 값
        /// <summary>회피 + · 치명 +%p</summary>
        [System.NonSerialized] public int selfEvasionFlat, selfCritFlat;
        /// <summary>가드 확률 +%p. 가드 패시브가 없는 유닛도 이 확률로 가드한다 (selfGuardChance는 가드 패시브가 있을 때만)</summary>
        [System.NonSerialized] public int gearGuardChance;

        [HideInInspector] public int builderVersion;

        /// <summary>능력치 순서 (HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도)의 자신 능력치 ±%.</summary>
        public int SelfStatPercent(int stat)
        {
            switch (stat)
            {
                case 0: return selfHpPercent;
                case 1: return selfAttackPercent;
                case 2: return selfDefensePercent;
                case 3: return selfAccuracyPercent;
                case 4: return selfEvasionPercent;
                case 5: return selfCritPercent;
                case 6: return selfSpeedPercent;
                default: return 0;
            }
        }

        /// <summary>켜진 패시브들의 자신 능력치 배율 (±%를 더한 뒤 1 + 합/100, 0 아래로는 안 내려감).</summary>
        public static float SelfFactor(IEnumerable<PassiveSkillData> passives, int stat)
        {
            int sum = 0;
            if (passives != null) foreach (var p in passives) if (p != null) sum += p.SelfStatPercent(stat);
            return Mathf.Max(0f, 1f + sum / 100f);
        }

        /// <summary>확률 · 라운드당 횟수 제한 없이 항상 적용되는 패시브인가.</summary>
        public bool IsAlways => trigger == PassiveTrigger.Always;
    }
}
