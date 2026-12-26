using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 리더 효과 = 리더 유닛이 부대 전체에 주는 효과.
    /// 리더가 출진해 있고 살아 있을 때만 적용된다 (쓰러지면 꺼짐).
    /// </summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Leader Effect", fileName = "Leader_")]
    public class LeaderEffectData : ScriptableObject
    {
        public string effectName;
        [TextArea] public string description;

        public LeaderEffectType type = LeaderEffectType.None;
        [Tooltip("효과 크기 (%)")]
        public int percent;
        [Tooltip("효과를 받는 아군 클래스")]
        public ClassType allyClass = ClassType.None;
        [Tooltip("ClassCritVsClass: 공격 대상 클래스")]
        public ClassType targetClass = ClassType.None;
        [Tooltip("ClassCritVsClass: 적용 라운드 (시작~끝)")]
        public int fromRound = 1;
        public int toRound = 3;
        [Tooltip("SmallSquadBoost: 출진 유닛 수가 이 수 이하일 때")]
        public int maxUnits = 3;
        [Tooltip("LargeSquadBoost: 출진 유닛 수가 이 수 이상일 때")]
        public int minUnits = 5;
        [Tooltip("MarkFocus: 쌓이는 피해 상승의 최대치 (%) / BackArcherAccCrit · SquadAccCrit: 치명 +%p")]
        public int maxPercent = 50;

        [HideInInspector] public int builderVersion;
    }
}
