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
        [Tooltip("정예 (적 전용)로 나올 때 부대에 주는 리더 효과. 없으면 정예여도 능력치만 오른다 (1번 메뉴가 채움)")]
        public LeaderEffectData eliteEffect;

        [Header("보스 기믹 (GDD 14.5, 적 보스로 나올 때만)")]
        public BossGimmickData bossGimmick;

        [Header("무너짐 (GDD 14.2)")]
        [Tooltip("버팀칸 수 (일반 3 · 리더 4 · 보스 5). 0이면 빌드 스크립트가 채운다")]
        public int breakSlots;
        [Tooltip("약점 무기 (이 무기로 맞으면 버팀칸 −1)")]
        public WeaponType[] weaknesses;

        [Header("회유 (GDD 19장)")]
        [Tooltip("성격: 회유 대화에서 묻는 질문 묶음 (1번 메뉴가 채움)")]
        public Personality personality;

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
        [Tooltip("고유 패시브 (12-25): 이 유닛이 처음부터 늘 갖는 패시브 하나. 비어 있으면 (보스 장수) 아래 패시브 3개를 쓴다 (1번 메뉴가 채움)")]
        public PassiveSkillData innatePassive;

        [Header("배울 수 있는 스킬 (각 3개)")]
        [Tooltip("첫 기술은 처음부터, 나머지는 병법서로 해금하고 기술마다 한 번 강화한다 (적은 Lv.1 / 8 / 15에 열림, 강화 없음)")]
        public ActiveSkillData[] learnableActives = new ActiveSkillData[3];
        [Tooltip("아군이 쓰는 액티브 3개 (12-27): 기력이 적게 드는 것부터. 비어 있으면 위의 것을 그대로 쓴다. 적은 늘 위의 것 (1번 메뉴가 채움)")]
        public ActiveSkillData[] allyActives = new ActiveSkillData[0];
        [Tooltip("보스 장수의 패시브 (이긴 횟수 · 웨이브 데이터로 정함). 다른 유닛은 고유 패시브 하나만 쓴다")]
        public PassiveSkillData[] learnablePassives = new PassiveSkillData[3];

        /// <summary>아군이 쓰는 i번째 액티브 (없으면 null). 적은 learnableActives를 쓴다.</summary>
        public ActiveSkillData AllyActive(int i)
        {
            var list = allyActives != null && allyActives.Length > 0 ? allyActives : learnableActives;
            return list != null && i >= 0 && i < list.Length ? list[i] : null;
        }

        /// <summary>액티브 1·2·3번째를 배우는 레벨 (12-22부터 적만 — 아군은 숙련도로만 연다).</summary>
        public static readonly int[] ActiveLearnLevels = { 1, 8, 15 };
        /// <summary>이 유닛이 쓸 수 있는 패시브: 고유 패시브 하나, 보스 장수는 3개까지.</summary>
        public PassiveSkillData[] Passives => innatePassive != null ? new[] { innatePassive } : learnablePassives;

        [HideInInspector] public int builderVersion;

        public bool HasClass(ClassType type) => (classTypes & type) != 0;

        public bool IsWeakTo(WeaponType w) => weaknesses != null && System.Array.IndexOf(weaknesses, w) >= 0;
    }
}
