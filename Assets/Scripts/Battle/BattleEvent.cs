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
        Recruit,    // 회유 성공 · 부하 도망: 적이 쓰러지지 않고 전장에서 빠짐 (actor = 그 적, label = 머리 위 글자, line = 대사)
        Support,    // 공격하지 않는 기술 (응급 처치, actor = 쓰는 유닛, target = 받는 아군)
        Swap,       // 교대: actor가 물러나고 target이 같은 칸에 들어온다
        Energy,     // 기력이 바뀜 (actor = 그 아군, energyAfter)
        Gimmick,    // 보스 기믹 (actor = 보스, gimmickPhase, label = 기믹 이름, line = 대사, hint = 띠 둘째 줄)
    }

    /// <summary>보스 기믹 단계 (GDD 14.5)</summary>
    public enum GimmickPhase { Warn, Banner /* 예고 띠 (표적 디버프가 걸린 뒤) */, Cancel, Fire, End, Call /* 부하 다시 부르기 · 날뛰기 시작 (컷인만) */ }

    /// <summary>보스마다 다른 기믹의 박자 (GDD 17.2). 화면은 이것을 보고 그 보스만의 리듬으로 보여준다. 계산에는 쓰지 않는다.</summary>
    public enum GimmickBeat
    {
        None,
        MobRush,  // 산적두목: 부하들이 표적을 둘러싼다 (Gimmick, beatUnits = 때릴 부하들, target = 표적)
        MobHit,   // 산적두목: 부하의 매 (Act)
        MobBlow,  // 산적두목: 두목의 한 방 (Act, beatCount = 맞힌 부하 수)
        RopeTaut, // 진응: 줄이 팽팽해짐 (PassiveProc, beatFrom = 진응, beatCount = 지금 팽팽한 줄 수)
        RopeDrag, // 진응: 말에 끌려감 (Act, beatIndex / beatCount = 몇 번째 / 모두 몇 명)
        RopeFall, // 진응: 줄에 당겨져 낙마 (Gimmick, beatUnits = 줄을 당긴 아군들)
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
        /// <summary>앞 일에 바로 이어지는 공격 (반격 · 엄호 · 이어 쏘기). 화면은 콤보로 이어서 보여준다.</summary>
        public bool isCounter;
        /// <summary>앞 일에 바로 이어지는 공격 아닌 일 (긴급 구조의 회복 등). 화면은 콤보로 이어서 보여준다.</summary>
        public bool followUp;
        /// <summary>콤보의 한 마디인가 (BattleEventGroups.ComboAt이 이것만 보고 묶는다). 새 연계 기술은 isCounter나 followUp만 붙이면 된다.</summary>
        public bool IsLink => isCounter || followUp;
        /// <summary>Hit: 앞에서 준비해 둔 것을 터뜨린 한 방 (무너진 적 약점 사격, 묶인 적 몰이 돌격 등). 화면은 치명타처럼 크게 보여준다.</summary>
        public bool payoff;
        /// <summary>Morale: 바뀐 뒤 우리 사기 (0 ~ 10)</summary>
        public int morale;
        /// <summary>Stagger: 바뀐 뒤 남은 버팀칸</summary>
        public int breakAfter = -1;
        /// <summary>Stagger: 바뀐 뒤 무너진 상태인가</summary>
        public bool broken;
        /// <summary>Energy: 바뀐 뒤 기력</summary>
        public int energyAfter = -1;
        /// <summary>대신 맞기 (PassiveProc): 앞으로 나서서 맞는 유닛 · 지켜지는 유닛. 화면은 공격이 닿기 전에 앞으로 뛰어나가게 한다.</summary>
        public BattleUnit coverBy, coverFor;
        /// <summary>PassiveProc: 이 유닛이 던진 것 (진응의 그물). 화면은 던진 유닛 → actor 보라색 포물선이 지나간 뒤 상태를 보여준다.</summary>
        public BattleUnit thrownBy;
        /// <summary>Hit: 약점 무기로 맞혔나</summary>
        public bool weakness;
        /// <summary>Hit: 관통 (방어력을 100% 무시한 공격)</summary>
        public bool pierced;
        /// <summary>Gimmick: 예고 · 취소 · 발동 · 끝</summary>
        public GimmickPhase gimmickPhase;
        /// <summary>Gimmick: 장수 대사</summary>
        public string line;
        /// <summary>Gimmick: 띠 둘째 줄 (막는 방법)</summary>
        public string hint;
        /// <summary>보스 기믹의 박자 (GimmickBeat의 설명 참고)</summary>
        public GimmickBeat beat;
        public int beatIndex, beatCount;
        public BattleUnit beatFrom;
        public System.Collections.Generic.List<BattleUnit> beatUnits;
        /// <summary>MobRush: beatUnits와 같은 순서로, 그 부하가 때리러 갈 아군 (도발당한 부하는 도발한 아군)</summary>
        public System.Collections.Generic.List<BattleUnit> beatAims;
        /// <summary>여기서부터는 새 행동 (한 번 더 움직임). 열 공격으로 묶을 때 넘어가지 않는다.</summary>
        public bool newAction;
        /// <summary>유닛 머리 위에 띄울 짧은 글 (패시브 이름 등)</summary>
        public string label;
        /// <summary>전투 기록 한 줄</summary>
        public string message;
    }
}
