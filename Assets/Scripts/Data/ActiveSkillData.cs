using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>액티브 스킬 = 자기 차례에 쓰는 공격 기술. 라운드마다 1번.</summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Active Skill", fileName = "Active_")]
    public class ActiveSkillData : ScriptableObject
    {
        public string skillName;
        [TextArea] public string description;
        [Tooltip("기술 카드의 작은 그림 (빌드 스크립트가 기술 이름으로 연결). 없으면 무기 그림")]
        public Sprite icon;

        [Tooltip("쓸 때 드는 기력 (0~3, 아군만. 적은 기력을 따지지 않는다, GDD 14.6)")]
        [Range(0, 3)] public int energyCost;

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
        [Tooltip("던지는 기술: 근접 무기라도 앞이 막힌 후열을 노릴 수 있다 (비차 던지기)")]
        public bool thrown;

        [Header("가드 횟수 보너스")]
        [Tooltip("이번 전투에서 아군이 가드한 횟수 1번마다 위력 +% (0 = 없음)")]
        public int powerPerTeamGuard;
        [Tooltip("가드 횟수 보너스의 최대치 (%)")]
        public int powerPerTeamGuardMax;

        [Header("스턴 · 지연 · 관통")]
        [Tooltip("맞은 적이 기절할 확률 (%). 기절 = 다음 행동 1번을 건너뜀. 풀린 뒤 1라운드 동안은 다시 안 걸림")]
        [Range(0, 100)] public int stunChance;
        [Tooltip("맞은 적이 지연될 확률 (%). 지연 = 차례가 라운드 맨 뒤로 (이미 움직였으면 다음 라운드 맨 뒤). 풀린 뒤 1라운드 동안 다시 안 걸림 (GDD 14.4)")]
        [Range(0, 100)] public int delayChance;
        [Tooltip("맞는 적이 이번 라운드에 이미 행동했으면 위력 +% (지연 베기)")]
        public int powerVsActedBonus;
        [Tooltip("맞는 적이 이번 라운드에 아직 행동하지 않았으면 위력 +% (선수 찌르기)")]
        public int powerVsNotActedBonus;
        [Tooltip("적 방어를 몇 % 무시")]
        [Range(0, 100)] public int defenseIgnorePercent;
        [Tooltip("적 방어의 이만큼(%)을 피해에 더한다 (갑옷 꿰기: 단단한 적일수록 아프다). 방어↓로 깎인 만큼은 빼지 않는다. 0 = 없음")]
        public int targetDefenseDamagePercent;
        [Tooltip("적 방어로 오를 때 위력의 최대 (%, 기본 위력 포함). 0 = 제한 없음")]
        public int targetDefensePowerCap;
        [Tooltip("이 공격은 가드당하지 않는다")]
        public bool unguardable;

        [Header("치명 · 상태이상 · 약화")]
        [Tooltip("치명타 확률 + (%p)")]
        public int critBonus;
        [Tooltip("디버프가 걸린 적이면 (무너짐 포함) 위력 +%")]
        public int powerVsStatusBonus;
        [Tooltip("맞은 적의 최종 명중률 -%p (100%로 자른 뒤에 뺌, 다음 행동 1번이 끝날 때까지)")]
        public int accuracyDownOnHit;
        [Tooltip("명중률 감소가 걸릴 확률 (100 = 맞히면 반드시, 화살비 50, 12-22)")]
        [Range(0, 100)] public int accuracyDownChance = 100;

        [Header("표식 · 몰매 · 디버프")]
        [Tooltip("맞은 적에게 표식이 걸릴 확률 (%). 표식 = 행동 2번 동안 그 적을 치는 아군 명중률 +20%p, 받는 피해 +25%")]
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
        [Header("유장군 (12-19)")]
        [Tooltip("공격한 뒤 내 다음 행동까지 내 회피 + (바위 뒤로)")]
        public int evasionUpAfterAttack;
        [Tooltip("공격한 뒤 내 다음 행동까지 내 방어 +% (베고 막기, 12-22)")]
        public int defenseUpAfterAttack;
        [Tooltip("맞은 적이 이 확률로 다음 행동이 끝날 때까지 가드하지 못함 (가드 파괴, 12-22)")]
        [Range(0, 100)] public int guardBreakChance;
        [Tooltip("대상의 공격이 나보다 높으면 위력 +% (틈 노리기)")]
        public int powerVsStrongerBonus;
        [Tooltip("같은 열의 같은 유닛 (자신 제외) 1명마다 위력 +% (창벽 찌르기)")]
        public int powerPerSameUnitInRow;
        [Tooltip("쓰고 나면 같은 열 (다른) 아군의 다음 행동까지 가드 확률 +%p (대열 정비 · 방책 지시)")]
        public int rowGuardUpChance;
        [Tooltip("대상이 나보다 느리면 위력 +% (급소 저격)")]
        public int powerVsSlowerBonus;
        [Tooltip("대상의 버팀칸이 1칸 남았으면 위력 +% (마무리 찍기)")]
        public int powerVsLastBreakSlot;
        [Tooltip("공격한 뒤 이 클래스의 (다른) 아군이 같은 대상을 한 번씩 따라 공격 (사격 신호). None = 없음")]
        public ClassType followUpClass = ClassType.None;
        [Tooltip("따라 공격의 위력 (%)")]
        public int followUpPower = 60;
        [Tooltip("쓰고 나면 내 다음 행동까지 내 가드 확률 +%p (방패 세우기)")]
        public int selfGuardUpChance;
        [Tooltip("공격한 뒤 HP 비율이 가장 낮은 (다른) 아군의 HP를 최대 HP의 %만큼 회복 (유순 독려)")]
        public int healLowestAllyPercent;
        [Tooltip("위 회복을 받은 아군의 다음 행동까지 회피 +N (유순 독려)")]
        public int allyEvasionUp;
        [Header("형남 (12-23, 묶임)")]
        [Tooltip("맞은 적이 묶일 확률 (%). 묶임 = 다음 행동이 끝날 때까지 회피 0 · 속도 -10% · 패시브 발동 안 함 (보스는 패시브 유지). [방어] 중이면 안 묶인다")]
        [Range(0, 100)] public int bindChance;
        [Tooltip("묶인 적이면 위력 +% (몰이 돌격 · 숨통 끊기)")]
        public int powerVsBoundBonus;
        [Tooltip("디버프가 하나라도 걸린 적이면 위력 +% (사냥감 노리기)")]
        public int powerVsDebuffedBonus;
        [Tooltip("이미 묶인 적을 맞히면 묶임이 행동 1번 더 이어진다 (몰아붙이기)")]
        public bool extendBind;
        [Tooltip("묶인 적을 맞히면 그물이 풀린다 (몰이 돌격)")]
        public bool releaseBind;
        [Header("전열 · 후열 규칙 (12-27)")]
        [Tooltip("앞이 뚫린 후열 적이면 위력 +% (산길 기습)")]
        public int powerVsOpenBackBonus;
        [Tooltip("무너진 적이면 위력 +% (약점 사격). 무너진 적이 원래 더 받는 피해와 곱해진다")]
        public int powerVsBrokenBonus;
        [Header("힐러 (12-22, 의무병) — 회복량은 모두 쓰는 유닛 자신의 최대 HP 기준")]
        [Tooltip("공격하지 않고 아군 한 명 (자신 포함)에게 쓰는 기술 (응급 처치). 도발당했으면 못 쓴다")]
        public bool targetsAlly;
        [Tooltip("고른 아군을 '내 최대 HP'의 %만큼 회복 (targetsAlly일 때)")]
        public int healTargetBySelfHpPercent;
        [Tooltip("고른 아군에게 먼저 걸린 디버프부터 N개 제거 (targetsAlly일 때)")]
        public int cleanseCount;
        [Tooltip("고른 아군의 다음 공격 +% (기운 북돋기, targetsAlly일 때)")]
        public int allyNextAttackUp;
        [Tooltip("공격한 뒤 HP 비율이 가장 낮은 아군 (자신 포함)을 '내 최대 HP'의 %만큼 회복 (치유의 일격)")]
        public int healLowestBySelfHpPercent;

        [HideInInspector] public int builderVersion;

        // ── 강화 (숙련도, 12-25 ★ 임시 수치): 위력 · 회복량 +15%, 효과가 걸릴 확률 +10%p ──

        public const int EnhancePowerPercent = 15, EnhanceChance = 10;
        private static readonly Dictionary<ActiveSkillData, ActiveSkillData> enhanced = new Dictionary<ActiveSkillData, ActiveSkillData>();

        /// <summary>강화된 기술 (이름 뒤에 +). 원본은 그대로 두고, 한 번 만든 것을 계속 돌려준다.</summary>
        public ActiveSkillData Enhanced()
        {
            if (enhanced.TryGetValue(this, out var s) && s != null) return s;
            s = Instantiate(this);
            s.name = name;
            s.skillName = skillName + "+";
            s.description = description + "\n강화: " + EnhanceText();
            s.physicalPower = Up(physicalPower);
            s.targetDefenseDamagePercent = Up(targetDefenseDamagePercent);
            s.targetDefensePowerCap = Up(targetDefensePowerCap);
            s.healTargetBySelfHpPercent = Up(healTargetBySelfHpPercent);
            s.healLowestBySelfHpPercent = Up(healLowestBySelfHpPercent);
            s.healLowestAllyPercent = Up(healLowestAllyPercent);
            s.stunChance = UpChance(stunChance);
            if (taunt) s.tauntChance = UpChance(tauntChance);
            s.markChance = UpChance(markChance);
            if (accuracyDownOnHit > 0) s.accuracyDownChance = UpChance(accuracyDownChance);
            s.extendDebuffChance = UpChance(extendDebuffChance);
            s.guardBreakChance = UpChance(guardBreakChance);
            s.delayChance = UpChance(delayChance);
            s.bindChance = UpChance(bindChance);
            s.vsClassExtraHitChance = UpChance(vsClassExtraHitChance);
            enhanced[this] = s;
            return s;
        }

        private static int Up(int v) => Mathf.RoundToInt(v * (1f + EnhancePowerPercent / 100f));
        private static int UpChance(int c) => c > 0 ? Mathf.Min(100, c + EnhanceChance) : c;

        /// <summary>강화하면 이 기술에서 무엇이 좋아지나 (해당하는 것만).</summary>
        public string EnhanceText()
        {
            var parts = new List<string>();
            if (physicalPower > 0 && !targetsAlly) parts.Add($"위력 +{EnhancePowerPercent}%");
            if (healTargetBySelfHpPercent > 0 || healLowestBySelfHpPercent > 0 || healLowestAllyPercent > 0) parts.Add($"회복량 +{EnhancePowerPercent}%");
            bool Rolls(int c) => c > 0 && c < 100;
            if (Rolls(stunChance) || (taunt && Rolls(tauntChance)) || Rolls(markChance) || (accuracyDownOnHit > 0 && Rolls(accuracyDownChance)) || Rolls(extendDebuffChance)
                || Rolls(guardBreakChance) || Rolls(delayChance) || Rolls(bindChance) || Rolls(vsClassExtraHitChance)) parts.Add($"효과 확률 +{EnhanceChance}%p");
            return string.Join(", ", parts);
        }
    }
}
