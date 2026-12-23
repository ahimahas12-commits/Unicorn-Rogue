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
        /// <summary>사냥감 지목: 보스가 직접 보라 선의 아군을 기믹 기술로 공격 (진응). [방어] 중이면 피해가 줄고 묶이지 않는다</summary>
        Hunt,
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

        [Header("주기")]
        [Tooltip("첫 예고 라운드 (2 = 1라운드가 끝나고 2라운드 시작 때)")]
        public int firstWarnRound = 2;
        [Tooltip("발동 · 취소 뒤 쉬는 라운드 수")]
        public int restRounds = 2;

        [HideInInspector] public int builderVersion;
    }
}
