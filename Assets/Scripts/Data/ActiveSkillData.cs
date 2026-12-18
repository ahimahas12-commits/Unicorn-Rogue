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

        [Tooltip("강타: 약점 무기로 맞히면 버팀칸 −2 (보통은 −1). 약점이 아니면 깎지 않는다 (치명타 −1은 따로)")]
        public bool heavyBreak;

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

        [Header("도발 · 범위")]
        [Tooltip("맞은 적은 다음 행동 1번 동안 이 유닛만 공격한다")]
        public bool taunt;
        [Tooltip("도발이 걸릴 확률 (%)")]
        [Range(0, 100)] public int tauntChance = 100;
        [Tooltip("대상 열(전열 우선)의 적 전원을 공격한다")]
        public bool hitsWholeRow;
        [Tooltip("열 전체 공격을 후열부터 (후열이 비면 전열)")]
        public bool wholeRowBackFirst;
        [Tooltip("한 가로줄의 전열 + 후열 적을 함께 공격 (내 줄 먼저, 없으면 가까운 줄)")]
        public bool hitsLine;

        [Header("가드 횟수 보너스")]
        [Tooltip("이번 전투에서 아군이 가드한 횟수 1번마다 위력 +% (0 = 없음)")]
        public int powerPerTeamGuard;
        [Tooltip("가드 횟수 보너스의 최대치 (%)")]
        public int powerPerTeamGuardMax;

        [Header("스턴 · 지연 · 관통")]
        [Tooltip("맞은 적이 기절할 확률 (%). 기절 = 다음 행동 1번을 건너뜀. 풀린 뒤 1라운드 동안은 다시 안 걸림")]
        [Range(0, 100)] public int stunChance;
        [Tooltip("맞는 적이 이번 라운드에 이미 행동했으면 위력 +% (지연 베기)")]
        public int powerVsActedBonus;
        [Tooltip("맞는 적이 이번 라운드에 아직 행동하지 않았으면 위력 +% (선수 찌르기)")]
        public int powerVsNotActedBonus;
        [Tooltip("적 방어를 몇 % 무시")]
        [Range(0, 100)] public int defenseIgnorePercent;
        [Tooltip("이 공격은 가드당하지 않는다")]
        public bool unguardable;

        [Header("치명 · 상태이상 · 약화")]
        [Tooltip("치명타 확률 + (%p)")]
        public int critBonus;
        [Tooltip("기절 · 도발에 걸린 적이면 위력 +%")]
        public int powerVsStatusBonus;
        [Tooltip("맞은 적의 명중 - (다음 행동 1번이 끝날 때까지)")]
        public int accuracyDownOnHit;

        [Header("표식 · 몰매 · 디버프")]
        [Tooltip("맞은 적에게 표식이 걸릴 확률 (%). 표식 = 다음 행동이 끝날 때까지 그 적을 치는 아군 명중률 +20%p, 받는 피해 +10%")]
        [Range(0, 100)] public int markChance;
        [Tooltip("이번 라운드에 이미 공격받은 적이면 위력 +% (몰려 베기)")]
        public int powerVsAttackedBonus;
        [Tooltip("맞힌 적에게 걸린 디버프마다 이 확률(%)로 지속이 행동 1번 늘어남 (물고 늘어지기)")]
        [Range(0, 100)] public int extendDebuffChance;
        [Tooltip("맞은 적의 속도 -% (다음 행동 1번이 끝날 때까지)")]
        public int speedDownOnHit;
        [Tooltip("맞은 적의 공격 -% (다음 행동 1번이 끝날 때까지, GDD 18.4)")]
        public int attackDownOnHit;
        [Tooltip("이 행동으로 적을 쓰러뜨리면 바로 한 번 더 행동 (내려찍기)")]
        public bool extraActionOnKill;
        [Tooltip("맞힌 적 1명마다 자신 공격 +% 쌓임 (광폭과 같이 쌓이고, 다음 공격 뒤 풀림) (도끼 회전)")]
        public int attackUpPerTargetHit;

        [Header("조조군")]
        [Tooltip("이 공격으로 적을 쓰러뜨리면 사기를 이만큼 더 민다 (추격 돌격)")]
        public int moraleOnKill;
        [Tooltip("이 공격이 맞으면 사기를 이만큼 민다 = 상대 사기 −N (하후돈 일갈)")]
        public int moraleOnHit;
        [Tooltip("이번 전투에서 이 유닛의 첫 행동이면 moraleOnHit에 이만큼 더 (요래요래!)")]
        public int firstActionMoraleBonus;
        [Tooltip("내 HP가 절반 이하면 위력 +% (분노의 일격)")]
        public int powerWhenLowHpBonus;
        [Tooltip("쓰고 나면 내 다음 행동까지 내 가드 확률 +%p (방패 세우기)")]
        public int selfGuardUpChance;

        [HideInInspector] public int builderVersion;
    }
}
