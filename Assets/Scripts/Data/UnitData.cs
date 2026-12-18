using System;
using UnityEngine;

namespace UnicornRogue
{
    [Serializable]
    public struct UnitStats
    {
        [Tooltip("체력")]        public int hp;
        [Tooltip("물리 공격")]   public int attack;
        [Tooltip("물리 방어")]   public int defense;
        [Tooltip("명중 (명중률 = 명중 - 상대 회피, %)")] public int accuracy;
        [Tooltip("회피")]        public int evasion;
        [Tooltip("치명타율 (%)")] public int critRate;
        [Tooltip("행동속도 — 높을수록 먼저 행동")] public int speed;
    }

    /// <summary>유닛 한 종류의 설정 (경보병, 척후기병 …).</summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Unit Data", fileName = "Unit_")]
    public class UnitData : ScriptableObject
    {
        [Header("기본 정보")]
        public string unitName;
        public Faction faction = Faction.Shu;
        public int cost = 1;
        [Tooltip("여러 개 체크 가능 (예: 기마궁병 = 기병 + 궁병)")]
        public ClassType classTypes = ClassType.Infantry;
        public WeaponType weaponType = WeaponType.Sword;
        [Tooltip("유닛 상세 > 상세 탭의 '유닛 정보'")]
        [TextArea(3, 6)] public string description;
        [Tooltip("플레이어가 메인 화면에서 고를 수 있나 (끄면 적 전용)")]
        public bool playable = true;

        [Header("리더")]
        [Tooltip("리더 유닛인가. 부대에는 리더가 1명 들어간다.")]
        public bool isLeader;
        public LeaderEffectData leaderEffect;

        [Header("무너짐 (GDD 14.2)")]
        [Tooltip("버팀칸 수 (일반 3 · 리더 4 · 보스 5). 0이면 빌드 스크립트가 채운다")]
        public int breakSlots;
        [Tooltip("약점 무기 (이 무기로 맞으면 버팀칸 −1)")]
        public WeaponType[] weaknesses;

        [Tooltip("적 무작위 배치 때 서는 열 (Any = 기술의 열 제한을 따름, 기술이 어디서나면 전열부터)")]
        public RowRestriction preferredRow = RowRestriction.Any;

        [Header("이미지")]
        public Sprite[] idleFrames;
        public Sprite[] attackFrames;
        [Tooltip("행군할 때 (없으면 대기 그림)")]
        public Sprite[] walkFrames;
        [Tooltip("초당 프레임 수")]
        public float frameRate = 10f;
        [Tooltip("공격 그림에서 타격이 들어가는 프레임 번호 (0부터). -1 = 자동 (60% 지점). 궁병은 화살을 놓는 프레임")]
        public int attackHitFrame = -1;

        [Header("능력치")]
        public UnitStats stats;

        [Header("장착 스킬")]
        public ActiveSkillData activeSkill;
        public PassiveSkillData passiveSkill;

        [Header("배울 수 있는 스킬 (각 3개)")]
        [Tooltip("Lv.1 / 10 / 20 에 배운다")]
        public ActiveSkillData[] learnableActives = new ActiveSkillData[3];
        [Tooltip("Lv.5 / 15 / 25 에 배운다")]
        public PassiveSkillData[] learnablePassives = new PassiveSkillData[3];

        /// <summary>액티브 1·2·3번째를 배우는 레벨.</summary>
        public static readonly int[] ActiveLearnLevels = { 1, 10, 20 };
        /// <summary>패시브 1·2·3번째를 배우는 레벨.</summary>
        public static readonly int[] PassiveLearnLevels = { 5, 15, 25 };

        [HideInInspector] public int builderVersion;

        public bool HasClass(ClassType type) => (classTypes & type) != 0;

        public bool IsWeakTo(WeaponType w) => weaknesses != null && System.Array.IndexOf(weaknesses, w) >= 0;
    }
}
