namespace UnicornRogue.Battle
{
    public enum BattleEventType
    {
        RoundStart, // 라운드 시작
        Act,        // 액티브 사용 (공격 동작)
        Skip,       // 행동 못 함 (열이 안 맞음 등)
        PassiveProc,// 패시브 · 리더 효과 발동 알림
        Miss,       // 빗나감
        Hit,        // 피해
        Heal,       // 회복
        Death,      // 쓰러짐
        BattleEnd,  // 전투 종료
        Info,       // 기록만 (연출 없음)
        Morale,     // 사기 막대가 움직임 (morale = 움직인 뒤 값)
        Stagger,    // 버팀칸이 바뀜 (actor = 그 유닛, breakAfter · broken)
        Revive,     // 쓰러졌던 유닛이 되살아남 (actor = 그 유닛, hpAfter)
        Recruit,    // 회유 성공: 적이 전장에서 빠짐 (actor = 그 적, line = 대사)
        Support,    // 공격하지 않는 기술 (응급 처치, actor = 쓰는 유닛, target = 받는 아군)
        Gimmick,    // 보스 기믹 (actor = 보스, gimmickPhase, label = 기믹 이름, line = 대사, hint = 띠 둘째 줄)
    }

    /// <summary>보스 기믹 단계 (GDD 14.5)</summary>
    public enum GimmickPhase { Warn, Cancel, Fire, End }

    /// <summary>전투에서 일어난 일 하나. 화면은 이 목록을 순서대로 보여준다.</summary>
    public class BattleEvent
    {
        public BattleEventType type;
        public BattleUnit actor;
        public BattleUnit target;
        public int damage;
        /// <summary>이 일이 일어난 직후 target의 HP (Info는 actor의 HP). 화면은 라운드 계산이 끝난 뒤 재생하므로 이 값을 쓴다.</summary>
        public int hpAfter = -1;
        public int maxHpAfter = -1;
        public bool critical;
        public bool guarded;
        public bool isCounter;
        /// <summary>Morale: 움직인 뒤 사기 막대 값 (-5 ~ +5, + = 아군 우세)</summary>
        public int morale;
        /// <summary>Morale: 사기 붕괴가 일어난 순간</summary>
        public bool collapse;
        /// <summary>Stagger: 바뀐 뒤 남은 버팀칸</summary>
        public int breakAfter = -1;
        /// <summary>Stagger: 바뀐 뒤 무너진 상태인가</summary>
        public bool broken;
        /// <summary>Hit: 약점 무기로 맞혔나</summary>
        public bool weakness;
        /// <summary>Gimmick: 예고 · 취소 · 발동 · 끝</summary>
        public GimmickPhase gimmickPhase;
        /// <summary>Gimmick: 장수 대사</summary>
        public string line;
        /// <summary>Gimmick: 띠 둘째 줄 (막는 방법)</summary>
        public string hint;
        /// <summary>유닛 머리 위에 띄울 짧은 글 (패시브 이름 등)</summary>
        public string label;
        /// <summary>전투 기록 한 줄</summary>
        public string message;
    }
}
