using UnityEngine;

namespace UnicornRogue
{
    /// <summary>보스 기믹이 하는 일 (GDD 14.5).</summary>
    public enum BossGimmickType
    {
        /// <summary>일제 사격: 보라 선의 아군에게 따르는 유닛(follower) 전원이 기믹 기술로 한 번씩 (장임 낙봉파 매복)</summary>
        Volley,
        /// <summary>전열 강타: 보스가 기믹 기술로 상대 전열 전원을 치고, 다음 라운드 동안 보스 부대는 공격받으면 반드시 가드 + 반격 (엄안)</summary>
        FrontSmash,
        /// <summary>집중 돌격: 보스 부대 전열 전원이 보라 선의 아군 하나에게 차례로 기믹 기술 (황권 관문 역습, 각성이면 follower도)</summary>
        FocusCharge,
        /// <summary>되살리기: 쓰러진 호위를 HP 50%로 되살리고, 되살아난 호위가 보라 선의 아군을 곧바로 공격 (없으면 살아 있는 호위가) (유순 성문을 열어라)</summary>
        Revive,
        /// <summary>그물줄 (진응, 12-24): 라운드가 시작될 때 아군에게 그물을 던진다. 걸린 아군이 공격하면 팽팽, 또 공격하면 바로 끌려간다. 팽팽한 줄이 ropeNeed개가 되는 순간 보스가 말에서 떨어져 무너진다. ropeFalls번 떨어지면 말을 잃고 혼자 싸운다</summary>
        Rope,
        /// <summary>몰매 (산적두목, 12-24): 예고한 다음 라운드에 살아 있는 부하 전원이 평소 행동 대신 보라 선의 아군을 때리고, 보스가 맨 마지막에 맞힌 수만큼 강한 한 방. 부하가 살아 있으면 보스가 받는 피해가 크게 준다</summary>
        Mob,
    }

    /// <summary>보스 기믹 취소 조건 (예고부터 발동 전까지).</summary>
    public enum BossGimmickCancel
    {
        /// <summary>보스를 무너뜨림</summary>
        BreakBoss,
        /// <summary>보스를 무너뜨림 · 또는 따르는 유닛(follower)이 모두 쓰러지거나 무너짐</summary>
        BreakBossOrFollowers,
    }

    /// <summary>
    /// 보스 기믹 (GDD 14.5): 보스로 나올 때만 쓰는 예고형 큰 기술. 그 장수를 해금해도 플레이어는 못 쓴다.
    /// 예고 라운드 (띠 · 대사 · 보라 선) → 다음 라운드 보스 차례에 평소 기술 대신 발동. 예고 중에는 보스 버팀칸 절반.
    /// </summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Boss Gimmick", fileName = "Gimmick_")]
    public class BossGimmickData : ScriptableObject
    {
        public string gimmickName;
        [TextArea] public string description;
        public BossGimmickType type = BossGimmickType.Volley;
        public BossGimmickCancel cancel = BossGimmickCancel.BreakBoss;
        [Tooltip("띠 둘째 줄: 막는 방법 (예: 장임을 무너뜨리면 취소)")]
        public string cancelHint;
        [Tooltip("예고할 때 장수 대사")]
        [TextArea(1, 2)] public string warnLine;
        [Tooltip("발동할 때 장수 대사")]
        [TextArea(1, 2)] public string fireLine;
        [Tooltip("취소될 때 장수 대사")]
        [TextArea(1, 2)] public string cancelLine;

        [Header("효과")]
        [Tooltip("기믹 공격에 쓰는 기술 (위력 · 지연 · 강타 등)")]
        public ActiveSkillData skill;
        [Tooltip("같이 공격하는 유닛 종류 (Volley · FocusCharge 각성) / 취소 조건 BreakBossOrFollowers의 대상")]
        public UnitData follower;
        [Tooltip("보라 선이 가리키는 아군 수 (보통 / 각성)")]
        public int targets = 1;
        public int awakenedTargets = 1;
        [Tooltip("FrontSmash: 각성이면 반격 위력 +%")]
        public int awakenedCounterBonus = 30;
        [Tooltip("되살리기: 되살아난 호위의 HP % (유순)")]
        public int reviveHpPercent = 50;
        [Tooltip("되살리기: 각성일 때 HP %")]
        public int awakenedReviveHpPercent = 70;

        [Header("몰매 (Mob, 산적두목)")]
        [Tooltip("보스로 나올 때 최대 HP % (100 = 능력치 그대로). 모든 기믹이 쓸 수 있다")]
        public int bossHpPercent = 100;
        [Tooltip("부하가 한 명이라도 살아 있으면 보스가 받는 피해 -%")]
        public int followerGuardPercent;
        [Tooltip("몰매 라운드에 부하 한 명의 공격 배율 % (명중 배율 100%)")]
        public int followerPower = 50;
        [Tooltip("보스의 마지막 한 방: 기믹 기술의 공격 배율 + 맞힌 부하 1명마다 이만큼")]
        public int powerPerFollowerHit = 60;
        [Tooltip("한 방을 키우는 부하 수 최대")]
        public int maxFollowerHits = 3;
        [Tooltip("부하가 모두 쓰러진 뒤 다시 부르는 횟수 최대 (부를 때마다 처음 부하 수보다 한 명씩 적게 온다)")]
        public int callTimes;
        [Tooltip("부하가 모두 쓰러진 라운드부터 몇 라운드 뒤에 부르나")]
        public int callDelayRounds = 2;
        [Tooltip("부하를 다시 부를 때 장수 대사")]
        [TextArea(1, 2)] public string callLine;
        [Tooltip("HP가 낮거나 부하를 더 못 부르면 평소 기술 대신 쓰는 기술")]
        public ActiveSkillData rageSkill;
        [Tooltip("위 기술을 쓰기 시작하는 보스 HP % (이 아래)")]
        public int rageHpPercent = 50;
        [Tooltip("위 기술을 쓰기 시작할 때 장수 대사")]
        [TextArea(1, 2)] public string rageLine;
        [Tooltip("예고 중 보스 버팀칸을 절반으로 줄이나")]
        public bool halveBreakOnWarn = true;

        [Header("그물줄 (Rope, 진응)")]
        [Tooltip("말을 타고 있는 동안 보스가 받는 피해 -%")]
        public int rideGuardPercent;
        [Tooltip("보스가 말을 타고 있는 동안 부하가 받는 피해 -%")]
        public int rideFollowerGuardPercent;
        [Tooltip("팽팽한 줄이 이만큼이면 말에서 떨어진다 (살아 있는 아군이 더 적으면 전원)")]
        public int ropeNeed = 3;
        [Tooltip("이만큼 떨어지면 말을 잃는다 (2페이즈: 부하는 도망, 라운드가 시작될 때마다 rageSkill로 한 번 더 공격)")]
        public int ropeFalls = 2;

        [Tooltip("보스가 같은 기술을 연달아 쓰지 않는다 (쓸 수 있는 다른 기술이 있을 때)")]
        public bool alternateSkills;

        [Header("주기")]
        [Tooltip("첫 예고 라운드 (2 = 1라운드가 끝나고 2라운드 시작 때)")]
        public int firstWarnRound = 2;
        [Tooltip("발동 · 취소 뒤 쉬는 라운드 수")]
        public int restRounds = 2;

        [HideInInspector] public int builderVersion;
    }
}
