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
    }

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
        /// <summary>유닛 머리 위에 띄울 짧은 글 (패시브 이름 등)</summary>
        public string label;
        /// <summary>전투 기록 한 줄</summary>
        public string message;
    }
}
