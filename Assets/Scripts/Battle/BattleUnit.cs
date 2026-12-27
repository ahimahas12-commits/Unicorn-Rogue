using System.Collections.Generic;

namespace UnicornRogue.Battle
{
    public enum Team { Ally, Enemy }

    /// <summary>디버프 종류 (무너짐은 디버프가 아님).</summary>
    public enum DebuffKind { Stun, Taunt, Mark, Delay, AccuracyDown, DefenseDown, SpeedDown, AttackDown, GuardBreak, Bind }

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
        /// <summary>회유되어 전장에서 빠졌다 (쓰러진 게 아님, 되살아나지 않음)</summary>
        public bool recruited;
        /// <summary>광폭 같은 '맞을수록 공격 상승' 패시브로 쌓인 공격 +% (다음 공격 후 0)</summary>
        public int attackUpPercent;
        /// <summary>이번 전투 내내 공격 +% (탁주 아이템, 12-21)</summary>
        public int itemAttackPercent;
        /// <summary>도발한 적 (다음 행동 1번은 이 유닛만 노림). 그 행동을 하면 풀린다.</summary>
        public BattleUnit tauntedBy;
        /// <summary>기절: 다음 행동 1번을 건너뛴다.</summary>
        public bool stunned;
        /// <summary>이 라운드까지는 기절에 다시 걸리지 않는다.</summary>
        public int stunImmuneUntilRound;
        /// <summary>명중 감소 (화살비). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int accuracyDown;
        /// <summary>방어 감소 % (흔들기). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int defenseDownPercent;
        /// <summary>회피 상승 (치고 빠지기). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int evasionUp;
        /// <summary>속도 감소 % (발목 사격). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int speedDownPercent;
        /// <summary>공격 감소 % (GDD 18.4). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int attackDownPercent;
        /// <summary>표식: 이 유닛을 치는 적의 명중률 +20%p, 받는 피해 +25%. 행동 2번이 끝나거나 표식 터뜨리기에 쓰이면 풀린다.</summary>
        public bool marked;
        /// <summary>몰매: 표식이 걸린 동안 맞은 횟수 (표식이 풀리면 0).</summary>
        public int markHits;
        /// <summary>속도 상승 % (날랜 몸). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int speedUpPercent;
        /// <summary>바위 뒤로: 이번 행동이 끝나면 걸 회피 상승</summary>
        public int pendingEvasionUp;
        /// <summary>방어 상승 % (베고 막기). 이 유닛의 행동 2번이 끝나면 풀린다 (BattleSimulator.StatTurns).</summary>
        public int defenseUpPercent;
        public int pendingDefenseUp;
        /// <summary>가드 불가 (가드 파괴). 이 유닛의 다음 행동 1번이 끝나면 풀린다.</summary>
        public bool guardBroken;
        /// <summary>마지막으로 공격한 적 · 그 라운드 (농성 반격 같은 '스스로 대상을 고르는 효과'가 쓴다, 12-22)</summary>
        public BattleUnit lastAttackTarget;
        public int lastAttackRound = -1;
        /// <summary>관문 (황권): 절반만 받은 버팀칸 피해의 나머지 (0.5가 두 번 쌓이면 1칸)</summary>
        public float breakCarry;
        /// <summary>낙성 농성 (리더 효과): HP 1로 버티기를 이미 썼나</summary>
        public bool lastStandUsed;
        /// <summary>낙성의 인장 (아이템): HP 1로 버티기를 이미 썼나</summary>
        public bool lastStandSelfUsed;
        /// <summary>지연 (GDD 14.4): 차례가 라운드 맨 뒤로 밀린다 (이미 움직였으면 다음 라운드 맨 뒤). 이 유닛이 행동하면 풀린다.</summary>
        public bool delayed;
        /// <summary>이 라운드까지는 지연에 다시 걸리지 않는다.</summary>
        public int delayImmuneUntilRound;
        /// <summary>묶임 (형남): 행동 2번이 끝날 때까지 (12-25, 전에는 1번) 회피 0 · 속도 -10% · 패시브가 발동하지 않음 (보스는 패시브 유지).</summary>
        public bool bound;
        /// <summary>묶임이 다음 행동 뒤에 행동 몇 번 더 이어지나 (걸릴 때 1, 몰아붙이기로 +1)</summary>
        public int boundExtra;
        /// <summary>이 라운드까지는 다시 묶이지 않는다.</summary>
        public int boundImmuneUntilRound;
        /// <summary>추격 본능: 이번 행동이 끝나면 걸 속도 상승 %</summary>
        public int pendingSpeedUp;
        /// <summary>묶여서 패시브가 발동하지 않는 상태인가. 적 보스(리더)는 묶여도 패시브가 그대로다. (능력치 ±는 묶여도 그대로)</summary>
        public bool BindPassivesOff => bound && !(team == Team.Enemy && IsLeader);
        /// <summary>지금 패시브가 발동하지 않는 상태인가: 묶임 또는 무너짐 (무너짐은 보스도, 12-24).</summary>
        public bool PassivesOff => broken || BindPassivesOff;
        /// <summary>이번 라운드에 공격받았나 (몰려 베기).</summary>
        public bool attackedThisRound;

        // 다음 행동 뒤에 '행동 몇 번 더' 남나 (0이면 다음 행동 뒤 풀림). 능력치 ↑↓는 걸릴 때 1, 물고 늘어지기로 연장되면 +1
        public int stunExtra, tauntExtra, markExtra, accuracyDownExtra, defenseDownExtra, speedDownExtra, attackDownExtra;
        public int evasionUpExtra, speedUpExtra, defenseUpExtra;

        // 보스 기믹 '몰매' (화면 표시용, BattleSimulator가 맞춘다)
        /// <summary>부하가 살아 있어서 받는 피해 −% (0 = 없음)</summary>
        public int followerGuardPercent;
        /// <summary>몰매 (산적두목): 이번 몰매에서 부하가 맞힌 횟수 · 그만큼 커진 마지막 한 방의 공격 배율 (+%). 0 = 없음</summary>
        public int mobStack, mobStackPower;

        /// <summary>몰매 표적 (디버프, 산적두목 기믹): 예고부터 몰매가 끝나거나 취소될 때까지</summary>
        public bool mobTarget;

        // 보스 기믹 '그물줄' (진응, BattleSimulator가 맞춘다)
        /// <summary>그물줄 (디버프): 0 없음 · 1 그물 · 2 팽팽 · 3 끌려감 (바로 터진다)</summary>
        public int ropeStage;
        /// <summary>보스가 말을 타고 있어서 받는 피해 −% (보스 · 부하, 0 = 없음) · 지금 팽팽한 줄 수 · 말에서 떨어지는 줄 수 (줄 수는 보스만)</summary>
        public int rideGuardPercent, ropeTaut, ropeNeed;

        // 기력 (12-27, GDD 14.6)
        public const int MaxEnergy = 3;
        /// <summary>남은 기력 (전투마다 가득 찬 채로 시작). 적은 기력을 따지지 않는다</summary>
        public int energy = MaxEnergy;
        /// <summary>기력을 쓰는 유닛인가 (아군만)</summary>
        public bool UsesEnergy => team == Team.Ally;
        /// <summary>이 기술에 드는 기력이 있나</summary>
        public bool HasEnergyFor(ActiveSkillData skill) => !UsesEnergy || skill == null || energy >= skill.energyCost;

        // 무너짐 (GDD 14.2)
        /// <summary>버팀칸 최대 (UnitData.breakSlots, 최소 1)</summary>
        public int breakMax;
        /// <summary>남은 버팀칸</summary>
        public int breakSlots;
        /// <summary>무너져서 이미 행동을 한 번 잃었나 (그 라운드가 끝나면 일어난다)</summary>
        public bool brokenTurnLost;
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
        /// <summary>[방어] 명령 (12-21): 차례를 넘기고 다음 행동까지 받는 피해 −50%, 버팀칸이 깎이지 않음</summary>
        public bool defending;
        /// <summary>적 전용: 이 전투에서 쓸 수 있는 액티브 (웨이브 데이터의 보스별 제한). 비어 있으면 배울 수 있는 것 전부.</summary>
        public List<ActiveSkillData> enemyActives;

        /// <summary>표식을 지운다 (몰매 횟수 · 연장도 같이).</summary>
        public void ClearMark()
        {
            marked = false;
            markHits = 0;
            markExtra = 0;
        }

        // ── 디버프 걸린 순서 · 제거 (의무병, 12-22) ──

        /// <summary>지금 걸려 있는 디버프 (먼저 걸린 것부터). BattleSimulator가 일이 하나 일어날 때마다 SyncDebuffs로 맞춘다.</summary>
        public readonly List<DebuffKind> debuffOrder = new List<DebuffKind>();
        /// <summary>긴급 구조 (패시브)를 이번 전투에서 이미 썼나</summary>
        public bool emergencyHealUsed;

        private static readonly DebuffKind[] AllDebuffs = (DebuffKind[])System.Enum.GetValues(typeof(DebuffKind));

        public bool HasDebuff(DebuffKind k)
        {
            switch (k)
            {
                case DebuffKind.Stun:         return stunned;
                case DebuffKind.Taunt:        return tauntedBy != null && tauntedBy.IsAlive;
                case DebuffKind.Mark:         return marked;
                case DebuffKind.Delay:        return delayed;
                case DebuffKind.AccuracyDown: return accuracyDown > 0;
                case DebuffKind.DefenseDown:  return defenseDownPercent > 0;
                case DebuffKind.SpeedDown:    return speedDownPercent > 0;
                case DebuffKind.AttackDown:   return attackDownPercent > 0;
                case DebuffKind.Bind:         return bound;
                default:                      return guardBroken;
            }
        }

        /// <summary>풀린 디버프는 빼고 새로 걸린 디버프는 뒤에 붙인다.</summary>
        public void SyncDebuffs()
        {
            for (int i = debuffOrder.Count - 1; i >= 0; i--)
                if (!HasDebuff(debuffOrder[i])) debuffOrder.RemoveAt(i);
            foreach (var k in AllDebuffs)
                if (HasDebuff(k) && !debuffOrder.Contains(k)) debuffOrder.Add(k);
        }

        public void RemoveDebuff(DebuffKind k)
        {
            switch (k)
            {
                case DebuffKind.Stun:         stunned = false; stunExtra = 0; break;
                case DebuffKind.Taunt:        tauntedBy = null; tauntExtra = 0; break;
                case DebuffKind.Mark:         ClearMark(); break;
                case DebuffKind.Delay:        delayed = false; break;
                case DebuffKind.AccuracyDown: accuracyDown = 0; accuracyDownExtra = 0; break;
                case DebuffKind.DefenseDown:  defenseDownPercent = 0; defenseDownExtra = 0; break;
                case DebuffKind.SpeedDown:    speedDownPercent = 0; speedDownExtra = 0; break;
                case DebuffKind.AttackDown:   attackDownPercent = 0; attackDownExtra = 0; break;
                case DebuffKind.Bind:         bound = false; boundExtra = 0; break;
                default:                      guardBroken = false; break;
            }
            debuffOrder.Remove(k);
        }

        public static string DebuffName(DebuffKind k)
        {
            switch (k)
            {
                case DebuffKind.Stun:         return "기절";
                case DebuffKind.Taunt:        return "도발";
                case DebuffKind.Mark:         return "표식";
                case DebuffKind.Delay:        return "지연";
                case DebuffKind.AccuracyDown: return "명중↓";
                case DebuffKind.DefenseDown:  return "방어↓";
                case DebuffKind.SpeedDown:    return "속도↓";
                case DebuffKind.AttackDown:   return "공격↓";
                case DebuffKind.Bind:         return "묶임";
                default:                      return "가드 불가";
            }
        }

        /// <summary>디버프가 하나라도 걸려 있나 (무너짐 포함, 12-25. 전에는 기절 · 도발 · 무너짐만).</summary>
        public bool HasStatus => broken || System.Array.Exists(AllDebuffs, HasDebuff);
        /// <summary>이번 라운드에 이미 차례가 지나갔나 (지연 베기).</summary>
        public bool actedThisRound;

        /// <summary>특성 (부대원만, 적은 없음).</summary>
        public readonly List<TraitId> traits = new List<TraitId>();
        /// <summary>복수심: 아군이 쓰러져 쌓인 공격 +%.</summary>
        public int vengefulPercent;
        /// <summary>몸놀림: 공격을 피해서 다음 공격이 강해진 상태 (자신의 공격이 끝나면 풀린다).</summary>
        public bool agileReady;
        /// <summary>받아 흘리기 (낭인): 회피해서 다음에 맞히는 공격이 반드시 치명타인 상태 (맞히면 풀린다).</summary>
        public bool sureCrit;

        public bool HasTrait(TraitId id) => traits.Contains(id);

        /// <summary>공헌 점수 (PR 모드 경험치 나누기): 처치 3 · 무너뜨림 2 · 치명타 1 · 준 피해 · 받아 낸 피해 · 회복. BattleSimulator가 센다.</summary>
        public float contribution;
        /// <summary>쓰러뜨린 적 수</summary>
        public int kills;
        /// <summary>마지막으로 이 유닛을 때린 적 (처치 공헌 계산용)</summary>
        public BattleUnit lastHitBy;
        /// <summary>수동 모드에서 이 유닛이 지난번에 고른 대상 (12-21). 살아 있고 노릴 수 있으면 다음 차례 커서가 먼저 간다.</summary>
        public BattleUnit lastManualTarget;

        /// <summary>적 레벨 (PR 모드, 12-19). 1이면 데이터 능력치 그대로. 부대원은 member.level을 쓴다.</summary>
        public int level = 1;

        /// <summary>특성 · 레벨업 성장 · 적 레벨처럼 능력치를 바꾸는 것이 있나</summary>
        public bool HasStatMods => traits.Count > 0 || member != null || level > 1;

        /// <summary>
        /// 적 레벨을 정한다 (PR 모드). 부대원과 같은 성장 (12-24, HP만 더 큼): 레벨마다 Lv1 능력치의 HP +20%, 공격 · 방어 +10%
        /// + 무작위 포인트 3개의 평균 (SquadMember.BaseGrowth · AverageGainPerLevel). HP는 가득 찬 상태로.
        /// </summary>
        public void SetEnemyLevel(int lv)
        {
            if (member != null) return;
            level = UnityEngine.Mathf.Clamp(lv, 1, SquadMember.MaxEnemyLevel);
            float hpF = 1f + SquadMember.EnemyLevelHpPercent * (level - 1) / 100f;
            baseMaxHp = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Max(1, data.stats.hp) * hpF * SelfFactor(0)));
            maxHp = baseMaxHp;
            hp = maxHp;
        }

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
            // 적 레벨 (PR 모드): 레벨업 평균 성장
            if (member == null && level > 1)
            {
                int ups = level - 1;
                // 레벨업 평균 (실제 수치, 12-21). SquadMember.SetEnemyGrowth와 같게
                if (stat != TraitTable.HP) flat += SquadMember.BaseGrowth(data, stat, ups) + UnityEngine.Mathf.RoundToInt(ups * SquadMember.AverageGainPerLevel(stat));
            }
        }

        public bool IsAlive => hp > 0;
        public bool IsLeader => data.isLeader;
        public float HpRatio => maxHp <= 0 ? 0f : hp / (float)maxHp;
        public bool HasClass(ClassType c) => (data.classTypes & c) != 0;
        /// <summary>정예 (적 전용, 12-25): 버팀칸 +1, 살아 있는 동안 유닛 데이터의 정예 리더 효과를 부대에 준다. 회유 불가.</summary>
        public bool elite;
        public const int EliteBreakBonus = 1;
        public const string ElitePrefix = "정예 ";
        /// <summary>정예가 부대에 주는 리더 효과 (정예가 아니거나 없으면 null)</summary>
        public LeaderEffectData EliteEffect => elite ? data.eliteEffect : null;
        /// <summary>화면에 보이는 이름 (★ 리더 · 정예)</summary>
        public string DisplayName => (IsLeader ? "★" : "") + (elite ? ElitePrefix : "") + data.unitName;
        public string Name => (team == Team.Ally ? "[아군]" : "[적군]") + DisplayName;

        /// <summary>전투에 넣은 뒤 정예로 만든다 (버팀칸 +1).</summary>
        public void MakeElite()
        {
            if (elite) return;
            elite = true;
            breakMax += EliteBreakBonus;
            breakSlots = breakMax;
        }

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
            foreach (var p in this.passives)
                if (p.effect == PassiveEffect.BreakSlotUp) breakMax += UnityEngine.Mathf.Max(0, p.value); // 버팀목
            breakSlots = breakMax;
        }
    }
}
