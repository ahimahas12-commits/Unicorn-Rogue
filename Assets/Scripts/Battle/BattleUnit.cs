using System.Collections.Generic;

namespace UnicornRogue.Battle
{
    public enum Team { Ally, Enemy }

    /// <summary>전투 중의 유닛 한 명 (현재 HP, 위치, 장착 스킬 등).</summary>
    public class BattleUnit
    {
        public readonly UnitData data;
        public readonly Team team;
        public Row row;
        public int slot; // 0~2 (위에서부터)

        /// <summary>기본 스킬 (배운 기술이 없을 때만 씀 — 자동 · 적은 배운 기술 중 가장 좋은 것을 고른다).</summary>
        public ActiveSkillData active;
        /// <summary>켜진 패시브 (여러 개). 단점(자신 능력치 -%)도 모두 적용된다.</summary>
        public readonly List<PassiveSkillData> passives = new List<PassiveSkillData>();
        /// <summary>플레이어 부대 유닛이면 그 부대원 (전투가 끝나면 HP를 돌려준다). 적은 null.</summary>
        public SquadMember member;

        /// <summary>리더 효과 등을 빼고 원래 최대 HP.</summary>
        public int baseMaxHp;
        public int maxHp;
        public int hp;
        /// <summary>광폭 같은 '맞을수록 공격 상승' 패시브로 쌓인 공격 +% (다음 공격 후 0)</summary>
        public int attackUpPercent;
        /// <summary>도발한 적 (다음 행동 1번은 이 유닛만 노림). 그 행동을 하면 풀린다.</summary>
        public BattleUnit tauntedBy;
        /// <summary>기절: 다음 행동 1번을 건너뛴다.</summary>
        public bool stunned;
        /// <summary>이 라운드까지는 기절에 다시 걸리지 않는다.</summary>
        public int stunImmuneUntilRound;
        /// <summary>명중 감소 (화살비). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public int accuracyDown;
        /// <summary>방어 감소 % (흔들기). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public int defenseDownPercent;
        /// <summary>회피 상승 (치고 빠지기). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public int evasionUp;
        /// <summary>속도 감소 % (발목 사격). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public int speedDownPercent;
        /// <summary>공격 감소 % (GDD 18.4). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public int attackDownPercent;
        /// <summary>표식: 이 유닛을 치는 적의 명중률 +20%p, 받는 피해 +10%. 다음 행동 1번이 끝나면 풀린다.</summary>
        public bool marked;
        /// <summary>몰매: 표식이 걸린 동안 맞은 횟수 (표식이 풀리면 0).</summary>
        public int markHits;
        /// <summary>이번 라운드에 공격받았나 (몰려 베기).</summary>
        public bool attackedThisRound;

        // 물고 늘어지기: 디버프마다 '행동 1번 더' 남은 횟수 (0이면 다음 행동 뒤 풀림)
        public int stunExtra, tauntExtra, markExtra, accuracyDownExtra, defenseDownExtra, speedDownExtra, attackDownExtra;

        // 무너짐 (GDD 14.2)
        /// <summary>버팀칸 최대 (UnitData.breakSlots, 최소 1)</summary>
        public int breakMax;
        /// <summary>남은 버팀칸</summary>
        public int breakSlots;
        /// <summary>무너짐: 다음 행동이 취소되고, 그때까지 받는 피해 +50% · 디버프 100%</summary>
        public bool broken;

        /// <summary>적의 다음 수 (GDD 14.1): 이번 라운드에 노리기로 정한 대상 (라운드 시작 전에 정함, 행동하면 지움)</summary>
        public BattleUnit plannedTarget;
        /// <summary>적의 다음 수: 이번 라운드에 쓰기로 정한 기술 (배운 기술 중 가장 좋은 것, 행동하면 지움)</summary>
        public ActiveSkillData plannedSkill;
        /// <summary>분노: 아군이 쓰러져 쌓인 공격 +% (전투 끝까지)</summary>
        public int allyDeathAttackPercent;
        /// <summary>눈알을 삼키다 (리더 효과): 이미 발동했나 · 전투 끝까지 공격 +%</summary>
        public bool halfHpRefillUsed;
        public int rallyAttackPercent;
        /// <summary>불굴 (패시브): 무너져도 행동하는 한 번을 이미 썼나</summary>
        public bool actWhileBrokenUsed;
        /// <summary>이번 전투에서 이미 한 번이라도 차례가 왔나 (요래요래! 첫 행동 보너스)</summary>
        public bool hasActedInBattle;
        /// <summary>질풍 연격 (패시브)을 쓴 라운드</summary>
        public int extraActionRound;
        /// <summary>방패 세우기: 다음 행동까지 가드 확률 +%p</summary>
        public int guardUpChance;
        /// <summary>적 전용: 이 전투에서 쓸 수 있는 액티브 (웨이브 데이터의 보스별 제한). 비어 있으면 배울 수 있는 것 전부.</summary>
        public List<ActiveSkillData> enemyActives;

        /// <summary>표식을 지운다 (몰매 횟수 · 연장도 같이).</summary>
        public void ClearMark()
        {
            marked = false;
            markHits = 0;
            markExtra = 0;
        }

        /// <summary>기절 · 도발에 걸려 있나.</summary>
        public bool HasStatus => stunned || broken || (tauntedBy != null && tauntedBy.IsAlive);
        /// <summary>이번 라운드에 이미 차례가 지나갔나 (지연 베기).</summary>
        public bool actedThisRound;

        /// <summary>특성 (부대원만, 적은 없음).</summary>
        public readonly List<TraitId> traits = new List<TraitId>();
        /// <summary>복수심: 아군이 쓰러져 쌓인 공격 +%.</summary>
        public int vengefulPercent;
        /// <summary>몸놀림: 공격을 피해서 다음 공격이 강해진 상태 (자신의 공격이 끝나면 풀린다).</summary>
        public bool agileReady;

        public bool HasTrait(TraitId id) => traits.Contains(id);

        /// <summary>특성의 자신 능력치 (항상 + 지금 열의 위치 특성). stat 순서는 SelfFactor와 같다.</summary>
        public void TraitStat(int stat, out int percent, out int flat)
        {
            TraitTable.StaticStat(traits, stat, row, out percent, out flat);
            // 레벨업 성장 (HP는 이미 member.MaxHp에 들어 있다)
            if (member != null && stat != TraitTable.HP && stat >= 0 && stat < member.growthPercent.Length)
            {
                percent += member.growthPercent[stat];
                flat += member.growthFlat[stat];
            }
        }

        public bool IsAlive => hp > 0;
        public bool IsLeader => data.isLeader;
        public float HpRatio => maxHp <= 0 ? 0f : hp / (float)maxHp;
        public bool HasClass(ClassType c) => (data.classTypes & c) != 0;
        public string Name => (team == Team.Ally ? "[아군]" : "[적군]") + (IsLeader ? "★" : "") + data.unitName;

        /// <summary>켜진 패시브로 바뀐 자신 능력치 배율 (0 HP · 1 공격 · 2 방어 · 3 명중 · 4 회피 · 5 치명 · 6 속도).</summary>
        public float SelfFactor(int stat) => PassiveSkillData.SelfFactor(passives, stat);

        public BattleUnit(UnitData data, Team team, Row row, int slot, ActiveSkillData active, IEnumerable<PassiveSkillData> passives,
            SquadMember member, float hpRatio)
        {
            this.data = data;
            this.team = team;
            this.row = row;
            this.slot = slot;
            this.active = active;
            if (passives != null) foreach (var p in passives) if (p != null) this.passives.Add(p);
            this.member = member;
            if (member != null) traits.AddRange(member.traits);
            // 부대원은 상처 · 특성(HP)만큼 바뀐 최대 HP
            baseMaxHp = member != null ? member.MaxHp : UnityEngine.Mathf.Max(1, data.stats.hp);
            baseMaxHp = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(baseMaxHp * SelfFactor(0)));
            maxHp = baseMaxHp;
            hp = hpRatio <= 0f ? 0 : UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt(maxHp * hpRatio), 1, maxHp);
            breakMax = UnityEngine.Mathf.Max(1, data.breakSlots > 0 ? data.breakSlots : (data.isLeader ? 4 : 3));
            breakSlots = breakMax;
        }
    }
}
