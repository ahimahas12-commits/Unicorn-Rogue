using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnicornRogue.Battle
{
    public enum BattleResult { InProgress, AllyWin, EnemyWin, Draw }

    /// <summary>
    /// 전투 규칙 (화면과 분리된 순수 계산).
    /// - 한쪽이 전멸할 때까지 싸운다. 한 라운드에 살아 있는 모든 유닛이 행동속도 순으로 액티브를 1번 쓴다.
    /// - 라운드에서 가장 먼저 행동하는 유닛 = 선공.
    /// - 사기 줄다리기 (GDD 14.3): 양군 사기 막대 하나, 가운데 0에서 양쪽으로 6칸. (+ = 아군 쪽 우세)
    /// - 물리 피해 = (물리 공격 - 물리 방어) × (공격 배율 / 100), 최소 1.
    /// - 명중률 = (명중 - 회피) × 명중 배율. 치명타 = 피해 ×1.5.
    /// - 패시브는 발동 횟수 제한이 없다 (확률 패시브는 조건이 맞을 때마다 확률을 굴린다).
    /// - 리더 효과는 리더가 살아 있을 때만 적용된다.
    /// </summary>
    public class BattleSimulator
    {
        public const float CritMultiplier = 1.5f;
        /// <summary>표식 걸린 적을 칠 때 명중률 +%p</summary>
        public const int MarkAccuracyBonus = 20;
        /// <summary>표식 걸린 적이 받는 피해 +%</summary>
        public const int MarkDamagePercent = 25;

        public readonly List<BattleUnit> units = new List<BattleUnit>();
        /// <summary>교대로 물러난 아군 (12-27): 전장에 없으니 units에서 빠진다. 이 전투에는 다시 못 나온다. HP · 경험치 계산에만 쓴다.</summary>
        public readonly List<BattleUnit> withdrawn = new List<BattleUnit>();

        public int safetyMaxRounds = 50;

        // ── 사기 (GDD 14.3, 12-24 다시 만듦, 임시 수치): 우리 부대만 가진 자원. 높으면 평소대로, 낮으면 벌칙 ──
        /// <summary>가득 찬 사기 (첫 전투는 가득 차서 시작)</summary>
        public const int MoraleMax = 10;
        /// <summary>동요: 이 값 이하 → 아군 명중 −, 적 치명 +</summary>
        public const int MoraleShakenAt = 4;
        /// <summary>공포: 이 값 이하 → 동요 효과 + 아군 공격 −</summary>
        public const int MoraleFearAt = 2;
        public const int MoraleAccuracyDown = 10;
        public const int MoraleEnemyCrit = 10;
        public const int MoraleFearAttackDown = 20;
        /// <summary>이 라운드 수가 지날 때마다 사기 −1</summary>
        public const int MoraleDrainRounds = 1;
        // 오름: 적을 무너뜨림 · 쓰러뜨림 · 적 리더를 쓰러뜨림
        public const int MoraleEnemyBreak = 1, MoraleEnemyKill = 1, MoraleEnemyLeaderKill = 2;
        // 내림: 아군이 무너짐 · 쓰러짐 · 아군 리더가 쓰러짐
        public const int MoraleAllyBreak = 1, MoraleAllyDeath = 2, MoraleAllyLeaderDeath = 3;

        // ── 무너짐 (GDD 14.2, 임시 수치) ──
        /// <summary>무너진 유닛이 받는 피해 +%</summary>
        public const int BrokenDamagePercent = 50;
        /// <summary>묶임: 풀릴 때까지 속도 -% (12-23, 사용자)</summary>
        public const int BindSpeedDownPercent = 10;
        /// <summary>[방어] 명령: 다음 행동까지 받는 피해 −% (12-21)</summary>
        public const int DefendDamageCutPercent = 50;
        /// <summary>[방어] 명령: 바로 회복하는 버팀칸 (12-24). 방어하는 동안 공격으로는 버팀칸이 깎이지 않는다</summary>
        public const int DefendBreakRecover = 1;
        /// <summary>명중 · 회피 · 공격 · 방어 · 속도 ↑↓가 · 표식이 이어지는 횟수 (그 유닛의 행동 기준, 12-24). 기절 · 도발 · 지연 · 묶임 · 가드는 다음 행동 1번</summary>
        public const int StatTurns = 2;

        /// <summary>묶임이 이어지는 행동 수 (12-25: 1 → 2. 묶는 유닛이 느려서 몰이 돌격이 노리기 전에 풀렸다)</summary>
        public const int BindTurns = 2;

        /// <summary>능력치 ↑↓를 새로 걸 만한가: 더 센 값이거나, 같은 값인데 남은 횟수가 줄어 있을 때.</summary>
        private static bool StatRefreshes(int now, int nowExtra, int value) => now < value || (now == value && nowExtra < StatTurns - 1);

        /// <summary>능력치 ↑↓를 건다 (행동 StatTurns번 동안). 더 센 것이 걸려 있으면 그대로 둔다.</summary>
        private static void SetStat(ref int now, ref int nowExtra, int value)
        {
            if (!StatRefreshes(now, nowExtra, value)) return;
            now = value;
            nowExtra = StatTurns - 1;
        }

        /// <summary>행동 1번이 끝났다: 남은 횟수를 줄이고, 다 됐으면 푼다.</summary>
        private static void TickStat(ref int now, ref int nowExtra)
        {
            if (nowExtra > 0) nowExtra--; else now = 0;
        }

        private static void TickStats(BattleUnit u)
        {
            TickStat(ref u.accuracyDown, ref u.accuracyDownExtra);
            TickStat(ref u.defenseDownPercent, ref u.defenseDownExtra);
            TickStat(ref u.speedDownPercent, ref u.speedDownExtra);
            TickStat(ref u.attackDownPercent, ref u.attackDownExtra);
            TickStat(ref u.evasionUp, ref u.evasionUpExtra);
            TickStat(ref u.speedUpPercent, ref u.speedUpExtra);
            TickStat(ref u.defenseUpPercent, ref u.defenseUpExtra);
        }

        /// <summary>우리 부대의 사기 (0 ~ MoraleMax).</summary>
        public int Morale { get; private set; } = MoraleMax;

        /// <summary>전투 시작 사기 (앞 전투에서 이어진 값 + 전고). 전투가 시작되기 전에만 부른다.</summary>
        public void SetStartMorale(int value) => Morale = Mathf.Clamp(value, 0, MoraleMax);

        /// <summary>사기 단계 이름 (동요 · 공포, 평소면 빈칸).</summary>
        public static string MoraleStateName(int morale) => morale <= MoraleFearAt ? "공포" : morale <= MoraleShakenAt ? "동요" : "";

        /// <summary>사기가 낮을 때 아군 공격 배율</summary>
        private float MoraleAttackFactor(BattleUnit u) =>
            u.team == Team.Ally && Morale <= MoraleFearAt ? 1f - MoraleFearAttackDown / 100f : 1f;

        /// <summary>최종 명중률에서 깎이는 %p: 명중↓ 디버프 + 낮은 사기 (아군)</summary>
        private int AccuracyPenalty(BattleUnit u) =>
            u.accuracyDown + (u.team == Team.Ally && Morale <= MoraleShakenAt ? MoraleAccuracyDown : 0);

        /// <summary>우리 사기가 낮으면 적의 치명 확률 +%p</summary>
        private int MoraleCrit(BattleUnit u) => u.team == Team.Enemy && Morale <= MoraleShakenAt ? MoraleEnemyCrit : 0;

        /// <summary>싸우는 땅의 특성 (캠페인만, 없으면 아무 효과도 없는 빈 특성). 전투가 시작되기 전에 넣는다.</summary>
        public LandTrait Land { get; set; } = new LandTrait();

        /// <summary>땅 특성의 공격 배율: 후열 · 기병</summary>
        private float LandAttackFactor(BattleUnit u) =>
            (u.row == Row.Back ? 1f + Land.backAttackPercent / 100f : 1f) * (u.HasClass(ClassType.Cavalry) ? 1f + Land.cavalryAttackPercent / 100f : 1f);

        /// <summary>땅 특성의 방어 배율: 보병</summary>
        private float LandDefenseFactor(BattleUnit u) => u.HasClass(ClassType.Infantry) ? 1f + Land.infantryDefensePercent / 100f : 1f;

        public int Round { get; private set; }
        public BattleResult Result { get; private set; } = BattleResult.InProgress;

        private readonly System.Random rng;
        private List<BattleEvent> events;
        private bool prepared;
        /// <summary>소수정예 같은 '전투 시작 때 정해지는' 리더 효과가 켜진 팀</summary>
        private readonly HashSet<Team> smallSquadTeams = new HashSet<Team>();
        /// <summary>머릿수 같은 '출진 인원이 많으면' 리더 효과가 켜진 팀</summary>
        private readonly HashSet<Team> largeSquadTeams = new HashSet<Team>();
        /// <summary>농성 반격: 이 라운드에 팀이 가드로 막아낸 피해 (팀 번호로)</summary>
        private readonly float[] guardPool = new float[2];
        /// <summary>이번 전투에서 팀이 가드한 횟수 (가맹관 역습)</summary>
        private readonly int[] guardCount = new int[2];

        public BattleSimulator(int seed)
        {
            rng = new System.Random(seed);
        }

        /// <summary>기본 장착 스킬 (UnitData의 activeSkill · 고유 패시브)로, HP 가득 찬 상태로 넣는다.</summary>
        public BattleUnit AddUnit(UnitData data, Team team, Row row, int slot)
        {
            if (data == null) return null;
            return AddUnit(data, team, row, slot, data.activeSkill, data.innatePassive != null ? data.innatePassive : data.passiveSkill, null, 1f);
        }

        /// <summary>패시브 하나만 켜서 넣는다 (null = 패시브 없음).</summary>
        public BattleUnit AddUnit(UnitData data, Team team, Row row, int slot, ActiveSkillData active, PassiveSkillData passive,
            SquadMember member, float hpRatio) =>
            AddUnit(data, team, row, slot, active, passive != null ? new[] { passive } : null, member, hpRatio);

        /// <summary>켜진 패시브 여러 개로 넣는다.</summary>
        public BattleUnit AddUnit(UnitData data, Team team, Row row, int slot, ActiveSkillData active, IEnumerable<PassiveSkillData> passives,
            SquadMember member, float hpRatio)
        {
            if (data == null || hpRatio <= 0f) return null;
            var u = new BattleUnit(data, team, row, slot, active, passives, member, hpRatio);
            units.Add(u);
            return u;
        }

        public bool IsOver => Result != BattleResult.InProgress;

        // ─────────────────────────────────────────────────────
        // 리더 효과 · 능력치
        // ─────────────────────────────────────────────────────

        public BattleUnit Leader(Team team) => units.FirstOrDefault(u => u.team == team && u.IsLeader && u.IsAlive);

        /// <summary>살아 있는 리더의 효과가 이 종류면 돌려준다. 리더가 무너져 있는 동안에는 효과가 없다 (12-24).</summary>
        private LeaderEffectData LeaderEffect(Team team, LeaderEffectType type)
        {
            var l = Leader(team);
            var e = l != null && !l.broken ? l.data.leaderEffect : null;
            if (e != null && e.type == type) return e;
            // 정예의 리더 효과 (12-25): 살아 있고 무너지지 않은 정예. 같은 효과는 겹치지 않는다
            foreach (var u in units)
                if (u.team == team && u.EliteEffect != null && u.EliteEffect.type == type && u.IsAlive && !u.broken) return u.EliteEffect;
            return null;
        }

        /// <summary>정예 탈영병 리더 효과: 부대 전원 공격 +percent%</summary>
        private float SquadAttackFactor(BattleUnit u)
        {
            var e = LeaderEffect(u.team, LeaderEffectType.SquadAttackUp);
            return e != null ? 1f + e.percent / 100f : 1f;
        }

        /// <summary>정예 척후병 리더 효과: 부대 전원 명중 +percent</summary>
        private int SquadAcc(BattleUnit u)
        {
            var e = LeaderEffect(u.team, LeaderEffectType.SquadAccCrit);
            return e != null ? e.percent : 0;
        }

        private float SmallSquadFactor(BattleUnit u)
        {
            if (!smallSquadTeams.Contains(u.team)) return 1f;
            var e = LeaderEffect(u.team, LeaderEffectType.SmallSquadBoost);
            return e != null ? 1f + e.percent / 100f : 1f;
        }

        private float LargeSquadFactor(BattleUnit u)
        {
            if (!largeSquadTeams.Contains(u.team)) return 1f;
            var e = LeaderEffect(u.team, LeaderEffectType.LargeSquadBoost);
            return e != null ? 1f + e.percent / 100f : 1f;
        }

        // 능력치 = 기본 × 리더 효과 × 켜진 패시브의 자신 능력치 ±% (단점) × 특성
        public float Attack(BattleUnit u) =>
            (u.data.stats.attack + TraitFlat(u, TraitTable.ATK)) * SmallSquadFactor(u) * LargeSquadFactor(u) * u.SelfFactor(1) * (1f + u.attackUpPercent / 100f)
            * TraitFactor(u, TraitTable.ATK) * TraitAttackFactor(u) * RowCrowdFactor(u, true) * MoraleAttackFactor(u)
            * (1f + u.allyDeathAttackPercent / 100f) * LowHpAttackFactor(u) * (1f + u.rallyAttackPercent / 100f) * MoraleLeadAttackFactor(u)
            * Mathf.Max(0f, 1f - u.attackDownPercent / 100f) * LeaderMissingHpAttackFactor(u) * SquadAttackFactor(u)
            * (1f + u.itemAttackPercent / 100f) * LandAttackFactor(u);

        /// <summary>적진 휘젓기 (패시브): 우리 사기가 밀어붙인 칸 수 × value% (최대 maxValue%).</summary>
        private float MoraleLeadAttackFactor(BattleUnit u)
        {
            var p = GetPassive(u, PassiveEffect.AttackPerMoraleLead);
            if (p == null) return 1f;
            int lead = u.team == Team.Enemy ? MoraleMax - Morale : 0; // 적이 쓸 때만: 우리 사기가 빈 칸 수 (조조군은 나중에 다시 설계)
            int pct = lead * p.value;
            if (p.maxValue > 0) pct = Mathf.Min(pct, p.maxValue);
            return 1f + pct / 100f;
        }

        /// <summary>배수진 (패시브): 내 HP가 절반 이하면 공격 +value%.</summary>
        private static float LowHpAttackFactor(BattleUnit u)
        {
            var p = GetPassive(u, PassiveEffect.AttackUpWhenLowHp);
            return p != null && u.HpRatio <= 0.5f ? 1f + p.value / 100f : 1f;
        }

        /// <summary>우리 사기가 우세 이상인가 (추격전 · 정예의 긍지).</summary>
        private bool HasMoraleAdvantage(BattleUnit u) => u.team == Team.Enemy ? Morale <= MoraleShakenAt : Morale >= MoraleMax; // 조조군은 나중에 다시 설계

        /// <summary>인해전술: 같은 열 아군(자신 포함) 1명마다 공격 +value%, 방어 +rowDefensePercent%.</summary>
        private float RowCrowdFactor(BattleUnit u, bool attack)
        {
            var p = GetPassive(u, PassiveEffect.AttackPerRowAlly);
            if (p == null) return 1f;
            int n = units.Count(x => x.IsAlive && x.team == u.team && x.row == u.row);
            return Mathf.Max(0f, 1f + n * (attack ? p.value : p.rowDefensePercent) / 100f);
        }

        public float Accuracy(BattleUnit u) =>
            u.data.stats.accuracy * LargeSquadFactor(u) * u.SelfFactor(3) * TraitFactor(u, TraitTable.ACC)
            + TraitFlat(u, TraitTable.ACC) + RearCommandBonus(u) + BackArcherAcc(u) + SquadAcc(u) + Land.accuracy;

        /// <summary>장임 리더 효과: 후열의 (allyClass) 아군 명중 +percent</summary>
        private int BackArcherAcc(BattleUnit u)
        {
            var e = LeaderEffect(u.team, LeaderEffectType.BackArcherAccCrit);
            return e != null && u.row == Row.Back && u.HasClass(e.allyClass) ? e.percent : 0;
        }

        /// <summary>엄안 리더 효과: 리더 HP가 낮을수록 부대 공격 상승</summary>
        private float LeaderMissingHpAttackFactor(BattleUnit u)
        {
            var e = LeaderEffect(u.team, LeaderEffectType.AttackByLeaderMissingHp);
            var l = e != null ? Leader(u.team) : null;
            return l == null ? 1f : 1f + (1f - l.HpRatio) * e.percent / 100f;
        }

        public float Evasion(BattleUnit u)
        {
            if (u.bound) return 0f; // 묶임: 회피할 수 없다
            float e = u.data.stats.evasion * u.SelfFactor(4) * TraitFactor(u, TraitTable.EVA);
            if (u.HasTrait(TraitId.LoneWolf)) e *= 1f + (IsAloneInRow(u) ? TraitTable.LoneWolfBonus : TraitTable.LoneWolfPenalty) / 100f; // 외톨이
            // 줄행랑: HP가 낮으면 회피 +
            var lh = GetPassive(u, PassiveEffect.EvasionWhenLowHp);
            if (lh != null && u.HpRatio * 100f < lh.maxValue) e += lh.value;
            // 숨어 쏘기: 전열에 다른 아군이 살아 있으면 회피 +
            var hf = GetPassive(u, PassiveEffect.EvasionIfFrontAlly);
            if (hf != null && units.Any(x => x != u && x.IsAlive && x.team == u.team && x.row == Row.Front)) e += hf.value;
            foreach (var p in u.passives) e += p.selfEvasionFlat; // 짚 망토
            e += TraitFlat(u, TraitTable.EVA) + u.evasionUp;
            return Land.evasion == 0 ? e : Mathf.Max(Mathf.Min(e, 0f), e + Land.evasion); // 땅 특성으로는 0 아래로 내려가지 않는다
        }

        /// <summary>이 공격자를 상대할 때의 회피 (상대 무기 · 속도에 따라 오르는 패시브까지). 명중 계산 · 예상 · 자동 판단이 함께 쓴다.</summary>
        public float EvasionAgainst(BattleUnit target, BattleUnit attacker)
        {
            if (target.bound) return 0f; // 묶임
            float e = Evasion(target);
            var ev = GetPassive(target, PassiveEffect.EvasionVsWeapon);
            if (ev != null && ev.weaponType == attacker.data.weaponType) e += ev.value;
            // 잔상: 나보다 속도가 낮은 적의 공격이면 회피 +
            var es = GetPassive(target, PassiveEffect.EvasionVsSlower);
            if (es != null && attacker.team != target.team && Speed(attacker) < Speed(target)) e += es.value;
            return e;
        }

        /// <summary>잔상의 단점: 나보다 속도가 높은 적의 공격이면 받는 피해가 커지는 배율 (아니면 1). 실제 피해 · 예상 · 자동 판단이 함께 쓴다.</summary>
        private float FasterAttackerDamageFactor(BattleUnit target, BattleUnit attacker)
        {
            var es = GetPassive(target, PassiveEffect.EvasionVsSlower);
            if (es == null || es.damageFromFasterPercent == 0 || attacker.team == target.team || Speed(attacker) <= Speed(target)) return 1f;
            return 1f + es.damageFromFasterPercent / 100f;
        }

        /// <summary>묶임에 따른 피해 배율: 사냥 대형 (묶인 적에게 주는 피해 +) · 기선 제압 (묶인 적에게 받는 피해 −). 실제 피해 · 예상 · 자동 판단이 함께 쓴다.</summary>
        private float BoundDamageFactor(BattleUnit target, BattleUnit attacker)
        {
            if (attacker.team == target.team) return 1f;
            float f = 1f;
            var hunt = target.bound ? LeaderEffect(attacker.team, LeaderEffectType.BoundDamageUp) : null;
            if (hunt != null) f *= 1f + hunt.percent / 100f;
            var cut = attacker.bound ? GetPassive(target, PassiveEffect.DamageCutFromBound) : null;
            if (cut != null) f *= Mathf.Max(0f, 1f - cut.value / 100f);
            return f;
        }

        /// <summary>급소 겨누기: 묶인 적을 공격하면 치명타 확률 +%p.</summary>
        private static int CritVsBound(BattleUnit attacker, BattleUnit target)
        {
            var p = target.bound && target.team != attacker.team ? GetPassive(attacker, PassiveEffect.CritVsBound) : null;
            return p != null ? p.value : 0;
        }

        public float CritRate(BattleUnit u)
        {
            float c = u.data.stats.critRate * u.SelfFactor(5) * TraitFactor(u, TraitTable.CRIT) + TraitFlat(u, TraitTable.CRIT) + MoraleCrit(u);
            var e = LeaderEffect(u.team, LeaderEffectType.BackArcherAccCrit);
            if (e != null && u.row == Row.Back && u.HasClass(e.allyClass)) c += e.maxPercent; // 장임: 후열 궁병 치명
            var se = LeaderEffect(u.team, LeaderEffectType.SquadAccCrit);
            if (se != null) c += se.maxPercent; // 정예 척후병: 부대 전원 치명
            foreach (var p in u.passives) c += p.selfCritFlat; // 맹수 이빨
            return c;
        }

        public float Defense(BattleUnit u)
        {
            float d = (u.data.stats.defense + TraitFlat(u, TraitTable.DEF)) * SmallSquadFactor(u) * u.SelfFactor(2) * TraitFactor(u, TraitTable.DEF);
            // 의형제: 같은 열 같은 병종 다른 아군 1명마다 방어 +
            if (u.HasTrait(TraitId.SwornBrother))
            {
                int n = units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row && (x.data.classTypes & u.data.classTypes) != 0);
                d *= 1f + n * TraitTable.SwornBrotherDef / 100f;
            }
            if (u.defenseDownPercent > 0) d *= Mathf.Max(0f, 1f - u.defenseDownPercent / 100f); // 흔들기
            if (u.defenseUpPercent > 0) d *= 1f + u.defenseUpPercent / 100f; // 베고 막기
            // 대열 유지: 같은 열 (allyClass) 유닛(자신 포함) 1명마다 방어 +
            var rp = GetPassive(u, PassiveEffect.DefensePerRowClass);
            if (rp != null)
            {
                int n = units.Count(x => x.IsAlive && x.team == u.team && x.row == u.row && x.HasClass(rp.allyClass));
                int bonus = n * rp.value;
                if (rp.maxValue > 0) bonus = Mathf.Min(bonus, rp.maxValue);
                d *= 1f + bonus / 100f;
            }
            // 대열 깃발: 같은 열의 다른 아군 1명마다 방어 +
            var rb = GetPassive(u, PassiveEffect.DefensePerRowAlly);
            if (rb != null) d *= 1f + units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row) * rb.value / 100f;
            d *= RowCrowdFactor(u, false); // 인해전술 (방어 단점)
            var e = LeaderEffect(u.team, LeaderEffectType.ClassDefenseUp);
            if (e != null && u.HasClass(e.allyClass)) d *= 1f + e.percent / 100f;
            var mp = GetPassive(u, PassiveEffect.DefenseUpWhenMoraleAdvantage);
            if (mp != null && HasMoraleAdvantage(u)) d *= 1f + mp.value / 100f; // 정예의 긍지
            return d * LandDefenseFactor(u);
        }

        public float Speed(BattleUnit u)
        {
            float s = u.data.stats.speed * SmallSquadFactor(u) * u.SelfFactor(6) * TraitFactor(u, TraitTable.SPD);
            var su = GetPassive(u, PassiveEffect.SpeedUp);
            if (su != null) s *= 1f + su.value / 100f;
            var ms = GetPassive(u, PassiveEffect.SpeedUpWhenMoraleAdvantage);
            if (ms != null && HasMoraleAdvantage(u)) s *= 1f + ms.value / 100f; // 추격전
            if (u.speedDownPercent > 0) s *= Mathf.Max(0f, 1f - u.speedDownPercent / 100f); // 발목 사격
            if (u.bound) s *= 1f - BindSpeedDownPercent / 100f; // 묶임 (속도↓와 따로 곱한다)
            if (u.speedUpPercent > 0) s *= 1f + u.speedUpPercent / 100f; // 날랜 몸
            if (u.HasClass(ClassType.Cavalry)) s *= Mathf.Max(0f, 1f + Land.cavalrySpeedPercent / 100f); // 땅 특성
            // 초전박살: 1라운드는 빠르고, 3라운드부터 느려진다
            if (u.HasTrait(TraitId.Blitz))
            {
                if (Round <= 1) s *= 1f + TraitTable.BlitzRound1Spd / 100f;
                else if (Round >= TraitTable.LateRound) s *= 1f + TraitTable.BlitzLateSpd / 100f;
            }
            return s;
        }

        // ─────────────────────────────────────────────────────
        // 특성
        // ─────────────────────────────────────────────────────

        /// <summary>특성의 항상 적용 자신 능력치 % (+ 지금 열의 선봉 · 겁쟁이) 배율.</summary>
        private static float TraitFactor(BattleUnit u, int stat)
        {
            if (!u.HasStatMods) return 1f;
            u.TraitStat(stat, out int pct, out _);
            return Mathf.Max(0f, 1f + pct / 100f);
        }

        /// <summary>특성 · 레벨업의 더하기 (명중 · 회피 · 치명, 레벨업은 공격 · 방어도 — 공격 · 방어는 배율 전에 더한다).</summary>
        private static int TraitFlat(BattleUnit u, int stat)
        {
            if (!u.HasStatMods) return 0;
            u.TraitStat(stat, out _, out int flat);
            return flat;
        }

        /// <summary>상황에 따라 바뀌는 특성 공격 배율 (배수진 · 늦깎이 · 복수심 · 외톨이 · 충성).</summary>
        private float TraitAttackFactor(BattleUnit u)
        {
            if (!u.HasStatMods) return 1f;
            int pct = 0;
            if (u.HasTrait(TraitId.LastStand))
            {
                if (u.HpRatio <= TraitTable.LastStandLowHp / 100f) pct += TraitTable.LastStandAtk;
                else if (u.hp >= u.maxHp) pct += TraitTable.LastStandFullAtk;
            }
            if (u.HasTrait(TraitId.LateBloomer))
                pct += Round >= TraitTable.LateRound ? TraitTable.LateBloomerAtk : TraitTable.LateBloomerEarlyAtk;
            if (u.HasTrait(TraitId.Vengeful)) pct += u.vengefulPercent;
            if (u.HasTrait(TraitId.LoneWolf)) pct += IsAloneInRow(u) ? TraitTable.LoneWolfBonus : TraitTable.LoneWolfPenalty;
            if (u.HasTrait(TraitId.Loyal)) pct += Leader(u.team) != null ? TraitTable.LoyalAtk : TraitTable.LoyalFallenAtk;
            return Mathf.Max(0f, 1f + pct / 100f);
        }

        /// <summary>외톨이: 같은 열에 살아 있는 다른 아군이 없나.</summary>
        private bool IsAloneInRow(BattleUnit u) => !units.Any(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row);

        /// <summary>후방 지휘: 내가 후열이면, 같은 후열에 있는 다른 아군의 후방 지휘 1명마다 명중 +.</summary>
        private int RearCommandBonus(BattleUnit u)
        {
            if (u.row != Row.Back) return 0;
            int n = units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == Row.Back && x.HasTrait(TraitId.RearCommand));
            return n * TraitTable.RearCommandAcc;
        }

        // ─────────────────────────────────────────────────────
        // 사기
        // ─────────────────────────────────────────────────────

        /// <summary>우리 사기를 amount만큼 바꾼다 (+ 오름, − 내림). 가득 찼거나 바닥이라 바뀌지 않으면 아무 일도 없다.</summary>
        public void ChangeMorale(int amount, string reason)
        {
            if (IsOver) return;
            int before = Morale;
            Morale = Mathf.Clamp(Morale + amount, 0, MoraleMax);
            int diff = Morale - before;
            if (diff == 0) return;
            Add(new BattleEvent { type = BattleEventType.Morale, morale = Morale,
                message = $"   [사기] {reason} → 사기 {(diff > 0 ? "+" : "−")}{Mathf.Abs(diff)} ({Morale}/{MoraleMax})" });
            string state = MoraleStateName(Morale);
            if (state != MoraleStateName(before))
                Info(state != "" ? $"   [사기] {state}! ({MoraleEffectText(state)})" : "   [사기] 부대가 평정을 되찾았다");
        }

        /// <summary>이 팀이 상대의 기세를 꺾었다 (기술 · 패시브 · 회유): 아군이면 우리 사기 +, 적이면 우리 사기 −.</summary>
        private void PushMorale(Team gainer, int amount, string reason) => ChangeMorale(gainer == Team.Ally ? amount : -amount, reason);

        // ─────────────────────────────────────────────────────
        // 무너짐
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// 버팀칸을 amount만큼 깎는다. 0이 되면 무너짐 (다음 행동 취소, 받는 피해 +50%, 디버프 100%).
        /// 무너지면 사기: 아군 −, 적 +.
        /// </summary>
        private void ChipBreak(BattleUnit target, int amount, string reason, BattleUnit breaker = null)
        {
            if (amount <= 0 || target == null || !target.IsAlive || target.broken) return;
            // 관문 (황권): 전열에 (다른) 아군이 살아 있으면 버팀칸 피해 절반 (반 칸은 쌓아 둠)
            var gate = GetPassive(target, PassiveEffect.GateBreakHalf);
            if (gate != null && units.Any(x => x != target && x.IsAlive && x.team == target.team && x.row == Row.Front))
            {
                float total = amount * 0.5f + target.breakCarry;
                amount = Mathf.FloorToInt(total);
                target.breakCarry = total - amount;
                if (amount <= 0)
                {
                    Info($"   [{gate.skillName}] {target.Name} 버팀칸 피해 절반 (반 칸 쌓임)");
                    return;
                }
                Info($"   [{gate.skillName}] {target.Name} 버팀칸 피해 절반");
            }
            target.breakSlots = Mathf.Max(0, target.breakSlots - amount);
            if (target.breakSlots > 0)
            {
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = target, breakAfter = target.breakSlots,
                    message = $"   [{reason}] {target.Name} 버팀칸 −{amount} (남은 {target.breakSlots}/{target.breakMax})" });
                return;
            }
            target.broken = true;
            target.brokenTurnLost = false;
            Add(new BattleEvent { type = BattleEventType.Stagger, actor = target, breakAfter = 0, broken = true, label = "무너짐!",
                message = $"   ★ [{reason}] {target.Name} 무너짐! (다음 행동 취소 · 받는 피해 +{BrokenDamagePercent}% · 디버프 100%)" });
            if (target.team == Team.Ally) ChangeMorale(-MoraleAllyBreak, $"{target.Name} 무너짐");
            else ChangeMorale(MoraleEnemyBreak, $"{target.Name} 무너뜨림");
            if (breaker != null && breaker.team != target.team) GainEnergy(breaker, "무너뜨림");
        }

        // ── 기력 (12-27, GDD 14.6): 아군만. 3으로 시작, 기술마다 0~3을 쓰고 [방어] · 직접 무너뜨림 · 직접 쓰러뜨림으로 +1 ──

        /// <summary>기력 +1 (가득이면 그대로).</summary>
        private void GainEnergy(BattleUnit u, string reason)
        {
            if (u == null || !u.UsesEnergy || !u.IsAlive || u.energy >= BattleUnit.MaxEnergy) return;
            u.energy++;
            Add(new BattleEvent { type = BattleEventType.Energy, actor = u, energyAfter = u.energy, label = "기력 +1",
                message = $"   [{reason}] {u.Name} 기력 +1 ({u.energy}/{BattleUnit.MaxEnergy})" });
        }

        /// <summary>기술을 쓰면서 기력을 낸다.</summary>
        private void PayEnergy(BattleUnit u, ActiveSkillData skill)
        {
            if (!u.UsesEnergy || skill == null || skill.energyCost <= 0) return;
            u.energy = Mathf.Max(0, u.energy - skill.energyCost);
            Add(new BattleEvent { type = BattleEventType.Energy, actor = u, energyAfter = u.energy,
                message = $"   [{skill.skillName}] {u.Name} 기력 −{skill.energyCost} ({u.energy}/{BattleUnit.MaxEnergy})" });
        }

        /// <summary>무너진 유닛의 차례: 행동이 취소되고 일어나며 버팀칸이 가득 찬다.</summary>
        private void RecoverFromBreak(BattleUnit u)
        {
            u.broken = u.brokenTurnLost = false;
            u.breakSlots = u.breakMax;
            Add(new BattleEvent { type = BattleEventType.Stagger, actor = u, breakAfter = u.breakSlots,
                message = $"   {u.Name} 다시 일어남 (버팀칸 {u.breakMax})" });
            CheckHalfHpRefill(u); // 눈알을 삼키다: 무너진 동안 절반 아래로 떨어졌으면 일어난 뒤 발동
        }

        public static string MoraleEffectText(string state)
        {
            string shaken = $"명중 −{MoraleAccuracyDown}%p · 적 치명 +{MoraleEnemyCrit}%p";
            return state == "공포" ? $"공격 −{MoraleFearAttackDown}% · {shaken}" : state == "동요" ? shaken : "";
        }

        private string MoraleText() => $"{Morale}/{MoraleMax}";

        /// <summary>상성 특성 피해 배율 (기병 · 보병 · 거인 사냥꾼).</summary>
        private static float TraitDamageFactor(BattleUnit attacker, BattleUnit target)
        {
            if (attacker.traits.Count == 0) return 1f;
            float f = 1f;
            if (attacker.HasTrait(TraitId.CavalryHunter))
            {
                if (target.HasClass(ClassType.Cavalry)) f *= 1f + TraitTable.HunterBonus / 100f;
                if (target.HasClass(ClassType.Infantry)) f *= 1f + TraitTable.HunterPenalty / 100f;
            }
            if (attacker.HasTrait(TraitId.InfantryHunter))
            {
                if (target.HasClass(ClassType.Infantry)) f *= 1f + TraitTable.HunterBonus / 100f;
                if (target.HasClass(ClassType.Archer)) f *= 1f + TraitTable.HunterPenalty / 100f;
            }
            if (attacker.HasTrait(TraitId.GiantHunter))
            {
                if (target.maxHp > attacker.maxHp) f *= 1f + TraitTable.GiantHunterBonus / 100f;
                else if (target.maxHp < attacker.maxHp) f *= 1f + TraitTable.GiantHunterPenalty / 100f;
            }
            return f;
        }

        /// <summary>도발 · 기절에 걸릴 확률 (다혈질: 도발 +, 침착: 둘 다 절반).</summary>
        private int StatusChance(BattleUnit target, int chance, bool taunt)
        {
            if (target.broken) return 100; // 무너짐: 디버프 100%
            chance = Mathf.Min(100, chance + Land.debuffChance); // 땅 특성
            if (taunt && target.HasTrait(TraitId.HotBlooded)) chance += TraitTable.HotBloodedTaunt;
            if (target.HasTrait(TraitId.Calm)) chance = chance * TraitTable.CalmPercent / 100;
            return chance;
        }

        /// <summary>명중↓에 걸릴 확률 (100인 기술은 맞히면 반드시, 확률 기술만 침착 · 무너짐의 영향을 받는다).</summary>
        private int AccuracyDownChance(BattleUnit target, ActiveSkillData s) =>
            s.accuracyDownChance >= 100 ? 100 : StatusChance(target, s.accuracyDownChance, false);

        /// <summary>전투 시작 때 한 번: 소수정예처럼 시작 인원으로 정해지는 리더 효과.</summary>
        private void Prepare()
        {
            prepared = true;
            if (!Land.IsNone) Info($"[땅 특성] {Land.Line} (우리와 적 모두)");
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
                // 정예의 리더 효과 (12-25): 시작 때 머리 위에 이름을 띄운다
                foreach (var el in units)
                    if (el.team == team && el.IsAlive && el.EliteEffect != null)
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = el, label = el.EliteEffect.effectName,
                            message = $"[리더 효과] {el.Name} — {el.EliteEffect.effectName}: {el.EliteEffect.description}" });
                var leader = Leader(team);
                if (leader == null || leader.data.leaderEffect == null) continue;
                var e = leader.data.leaderEffect;
                // 후방 보급은 전투가 끝난 뒤에만 일한다 → 시작 알림 없음 (WaveController가 마지막 라운드 끝에 띄움)
                if (e.type == LeaderEffectType.ReserveHealAfterBattle) continue;
                string who = team == Team.Ally ? "아군" : "적군";
                // 농성 반격 · 몰매처럼 나중에 조건이 될 때 발동하는 효과는 시작 때 머리 위에 띄우지 않는다 (기록만)
                if (e.type == LeaderEffectType.GuardPoolCounter || e.type == LeaderEffectType.MarkFocus || e.type == LeaderEffectType.BackArcherBreakRegen
                    || e.type == LeaderEffectType.MarkedCritForClass || e.type == LeaderEffectType.HalfHpBreakRefill
                    || e.type == LeaderEffectType.RoundMoraleDrain || e.type == LeaderEffectType.BoundDamageUp)
                {
                    Info($"[리더 효과] {who} {leader.data.unitName} — {e.effectName} (조건이 되면 발동)");
                    continue;
                }

                if (e.type == LeaderEffectType.SmallSquadBoost)
                {
                    int count = units.Count(u => u.team == team && u.IsAlive);
                    if (count > e.maxUnits)
                    {
                        Info($"[리더 효과] {e.effectName}: 출진 {count}명이라 발동하지 않음 ({e.maxUnits}명 이하일 때)");
                        continue;
                    }
                    smallSquadTeams.Add(team);
                    float f = 1f + e.percent / 100f;
                    foreach (var u in units.Where(x => x.team == team && x.IsAlive))
                    {
                        float ratio = u.HpRatio;
                        u.maxHp = Mathf.Max(1, Mathf.RoundToInt(u.baseMaxHp * f));
                        u.hp = Mathf.Clamp(Mathf.RoundToInt(u.maxHp * ratio), 1, u.maxHp);
                    }
                }
                if (e.type == LeaderEffectType.LargeSquadBoost)
                {
                    int count = units.Count(u => u.team == team && u.IsAlive);
                    if (count < e.minUnits)
                    {
                        Info($"[리더 효과] {e.effectName}: 출진 {count}명이라 발동하지 않음 ({e.minUnits}명 이상일 때)");
                        continue;
                    }
                    largeSquadTeams.Add(team);
                }
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = leader, label = e.effectName,
                    message = $"[리더 효과] {who} {leader.data.unitName} — {e.effectName}" });
            }
        }

        /// <summary>리더가 쓰러지면 리더 효과가 꺼진다. 최대 HP가 늘어 있던 효과는 원래대로 (비율 유지).</summary>
        private void OnDeath(BattleUnit dead)
        {
            Add(new BattleEvent { type = BattleEventType.Death, actor = dead, message = $"   {dead.Name} 쓰러짐" });
            if (dead.lastHitBy != null && dead.lastHitBy.team != dead.team) GainEnergy(dead.lastHitBy, "쓰러뜨림");
            // 사기: 아군이 쓰러지면 −, 적을 쓰러뜨리면 + (리더는 더 크게)
            if (dead.team == Team.Ally)
                ChangeMorale(-(dead.IsLeader ? MoraleAllyLeaderDeath : MoraleAllyDeath), $"{dead.Name} 쓰러짐" + (dead.IsLeader ? " (리더)" : ""));
            else
            {
                // 공포의 돌격대의 단점: 수가 적은 부대라 한 명 한 명이 크다 → 쓰러지면 우리 사기 +1 더
                bool few = !dead.IsLeader && LeaderEffect(dead.team, LeaderEffectType.RoundMoraleDrain) != null;
                ChangeMorale((dead.IsLeader ? MoraleEnemyLeaderKill : MoraleEnemyKill) + (few ? 1 : 0), $"{dead.Name} 쓰러짐" + (dead.IsLeader ? " (리더)" : few ? " (결사대)" : ""));
            }
            // 승전 신호 (패시브): 묶인 적이 쓰러지면 우리 사기 + (여러 명이 켜도 한 번)
            if (dead.bound)
            {
                foreach (var u in units)
                {
                    var vs = u.IsAlive && u.team != dead.team ? GetPassive(u, PassiveEffect.MoraleOnBoundDeath) : null;
                    if (vs == null) continue;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, label = vs.skillName,
                        message = $"   [{vs.skillName}] {u.Name}: 묶인 {dead.Name}이(가) 쓰러졌다" });
                    PushMorale(u.team, Mathf.Max(1, vs.value), vs.skillName);
                    break;
                }
            }
            // 분노 (패시브): 같은 편 아군이 쓰러질 때마다 공격 상승
            foreach (var u in units)
            {
                if (u == dead || !u.IsAlive || u.team != dead.team) continue;
                var rp = GetPassive(u, PassiveEffect.AttackUpOnAllyDeath);
                if (rp == null) continue;
                int max = rp.maxValue > 0 ? rp.maxValue : int.MaxValue;
                if (u.allyDeathAttackPercent >= max) continue;
                u.allyDeathAttackPercent = Mathf.Min(max, u.allyDeathAttackPercent + rp.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, label = rp.skillName,
                    message = $"   [{rp.skillName}] {u.Name} 공격 +{u.allyDeathAttackPercent}%" });
            }
            // 복수심: 같은 편 아군이 쓰러질 때마다 공격 상승
            foreach (var u in units)
            {
                if (u == dead || !u.IsAlive || u.team != dead.team || !u.HasTrait(TraitId.Vengeful) || u.vengefulPercent >= TraitTable.VengefulMax) continue;
                u.vengefulPercent = Mathf.Min(TraitTable.VengefulMax, u.vengefulPercent + TraitTable.VengefulStep);
                Info($"   [복수심] {u.Name} 공격 +{u.vengefulPercent}%");
            }
            if (dead.EliteEffect != null) Info($"   {dead.Name}이(가) 쓰러져 [{dead.EliteEffect.effectName}] 효과가 사라졌다");
            if (!dead.IsLeader || Leader(dead.team) != null) return;

            if (dead.data.leaderEffect != null)
                Info($"   리더가 쓰러져 [{dead.data.leaderEffect.effectName}] 효과가 사라졌다");

            if (smallSquadTeams.Remove(dead.team))
            {
                foreach (var u in units.Where(x => x.team == dead.team && x.IsAlive))
                {
                    float ratio = u.HpRatio;
                    u.maxHp = u.baseMaxHp;
                    u.hp = Mathf.Clamp(Mathf.RoundToInt(u.maxHp * ratio), 1, u.maxHp);
                    Add(new BattleEvent { type = BattleEventType.Info, actor = u, target = u, hpAfter = u.hp, maxHpAfter = u.maxHp });
                }
            }
        }

        // ─────────────────────────────────────────────────────
        // 라운드 진행
        // ─────────────────────────────────────────────────────

        /// <summary>한 라운드를 처음부터 끝까지 자동으로 (적 · 아군 모두 규칙대로). 수동 모드는 아래의 한 차례씩 API를 쓴다.</summary>
        public List<BattleEvent> RunRound()
        {
            var all = new List<BattleEvent>();
            if (IsOver) return all;
            all.AddRange(StartRound());
            while (!IsOver && NextActor() != null) all.AddRange(ActNext());
            all.AddRange(EndRound()); // 전투가 끝났어도 라운드 끝 효과까지
            return all;
        }

        // ─────────────────────────────────────────────────────
        // 한 차례씩 진행 (수동 모드 · 공격 순서 표시)
        //   StartRound → (NextActor → [플레이어가 고름] → ActNext / ActExtra)… → EndRound
        // ─────────────────────────────────────────────────────

        /// <summary>라운드 진행 중인가 (StartRound 뒤 EndRound 전).</summary>
        public bool RoundOpen { get; private set; }
        /// <summary>수동으로 고른 행동에서 적을 쓰러뜨려 한 번 더 움직일 유닛 (내려찍기). 없으면 null.</summary>
        public BattleUnit PendingExtraActor { get; private set; }

        private readonly Dictionary<BattleUnit, int> tieBreak = new Dictionary<BattleUnit, int>();
        private bool firstStrikePending;

        /// <summary>새 라운드 시작: 라운드 수 · 라운드 상태 초기화.</summary>
        public List<BattleEvent> StartRound()
        {
            events = new List<BattleEvent>();
            if (IsOver) return events;

            Round++;
            RoundOpen = true;
            PendingExtraActor = null;
            Add(new BattleEvent { type = BattleEventType.RoundStart, message = $"── {Round} 라운드 ── (사기: {MoraleText()})" });
            if (!prepared) Prepare();
            // 공포의 돌격대 (리더 효과): 라운드가 시작될 때마다 상대 사기 −N
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
                var md = LeaderEffect(team, LeaderEffectType.RoundMoraleDrain);
                if (md != null && !IsOver)
                {
                    var l = Leader(team);
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = l, label = md.effectName,
                        message = $"[리더 효과] {md.effectName}! {l.Name}의 부대가 몰려온다" });
                    PushMorale(team, Mathf.Max(1, md.percent), md.effectName);
                }
            }
            foreach (var u in units) { u.actedThisRound = false; u.attackedThisRound = false; } // 도발 · 기절 · 표식은 그 유닛의 행동 기준이라 여기서 풀지 않는다
            guardPool[0] = guardPool[1] = 0f;

            // 행동속도 순 (같으면 무작위). 같은 속도끼리의 순서는 라운드 시작 때 한 번 정한다
            // (1라운드는 전투 전에 미리 보여준 순서(PreviewOrder)와 같도록 그때 정한 것을 그대로 쓴다)
            if (!(Round == 1 && units.All(u => tieBreak.ContainsKey(u))))
            {
                tieBreak.Clear();
                foreach (var u in units) tieBreak[u] = rng.Next();
            }
            firstStrikePending = true;
            PlanIntents(false);
            GimmickRoundStart();
            return events;
        }

        // ─────────────────────────────────────────────────────
        // 보스 기믹 (GDD 14.5): 예고 라운드 → 다음 라운드 보스 차례에 발동, 조건을 채우면 취소
        // ─────────────────────────────────────────────────────

        /// <summary>기믹을 쓰는 보스 (없으면 null)</summary>
        public BattleUnit GimmickBoss { get; private set; }
        public BossGimmickData Gimmick { get; private set; }
        public bool GimmickAwakened { get; private set; }
        /// <summary>예고 중인가 (띠가 떠 있음)</summary>
        public bool GimmickWarned { get; private set; }
        private int gimmickFireRound, gimmickNextWarnRound;
        private readonly List<BattleUnit> gimmickTargets = new List<BattleUnit>();
        private int gimmickExtraTargets;
        // 엄안 기믹 뒤: 이 팀은 이 라운드까지 공격받으면 반드시 가드 + 반격
        private int fortressTeam = -1, fortressUntilRound;

        /// <summary>보스전에서 적 보스(리더)의 기믹을 켠다. 보스 유닛 데이터에 기믹이 없으면 아무것도 안 함.</summary>
        /// <param name="extraTargets">기믹 표적을 이만큼 더 (2단계 산적두목 = 1: 몰매 표적 2명)</param>
        public void EnableBossGimmick(BattleUnit boss, bool awakened, int extraTargets = 0)
        {
            if (boss == null || boss.data.bossGimmick == null) return;
            gimmickExtraTargets = Mathf.Max(0, extraTargets);
            GimmickBoss = boss;
            Gimmick = boss.data.bossGimmick;
            GimmickAwakened = awakened;
            GimmickWarned = false;
            gimmickNextWarnRound = Mathf.Max(1, Gimmick.firstWarnRound);
            // 보스로 나올 때만 HP를 더 준다 (능력치와 따로, 12-24)
            if (Gimmick.bossHpPercent > 0 && Gimmick.bossHpPercent != 100)
            {
                float ratio = boss.HpRatio;
                boss.baseMaxHp = Mathf.Max(1, Mathf.RoundToInt(boss.baseMaxHp * Gimmick.bossHpPercent / 100f));
                boss.maxHp = Mathf.Max(1, Mathf.RoundToInt(boss.maxHp * Gimmick.bossHpPercent / 100f));
                boss.hp = Mathf.Clamp(Mathf.RoundToInt(boss.maxHp * ratio), 1, boss.maxHp);
            }
            ResetMobHits();
            callsUsed = callRound = 0;
            rageShown = guardShown = false;
            firstFollowers = LiveFollowers();
            followersDown = callsOver = IsMob && LiveFollowers() == 0; // 처음부터 혼자면 가림막 · 몰매 없음
            SyncBossGuard();
            ropeFallen = 0;
            horseLost = ropeThrown = rideShown = false;
            bossLastSkill = null;
            foreach (var u in units) u.ropeStage = 0;
            SyncRope();
        }

        // ── 그물줄 (진응, 12-24): 그물 → 팽팽 → 끌려감 · 말에서 떨어뜨리기 · 말을 잃은 뒤 ──

        private int ropeFallen;    // 말에서 떨어진 횟수
        private bool horseLost;    // 말을 잃음 (2페이즈)
        private ActiveSkillData bossLastSkill; // 보스가 바로 앞에 쓴 기술 (alternateSkills)
        private bool ropeThrown;   // 첫 그물 장면을 보여줬나
        private bool rideShown;    // '말 위의 사냥꾼' 버프가 생겼다고 알렸나
        /// <summary>말을 타고 있는 동안 보스에게 붙는 버프 이름 · 아군에게 걸리는 디버프 이름 (화면 · 기록 공용)</summary>
        public const string RideGuardName = "말 위의 사냥꾼";
        public const string RopeNetName = "그물", RopeTautName = "팽팽!", RopeDragName = "끌려간다!";
        /// <summary>그물줄 단계 (끌려감은 바로 터지므로 남지 않는다)</summary>
        public const int RopeNet = 1, RopeTaut = 2, RopeDrag = 3;

        private bool IsRope => GimmickBoss != null && Gimmick != null && Gimmick.type == BossGimmickType.Rope;

        /// <summary>보스가 말을 타고 있나 (무너진 동안은 아님).</summary>
        private bool BossRiding => IsRope && GimmickBoss.IsAlive && !horseLost && !GimmickBoss.broken;

        private List<BattleUnit> RopeFoes() => units.Where(u => u.IsAlive && u.team != GimmickBoss.team).ToList();

        /// <summary>말에서 떨어뜨리는 데 필요한 팽팽한 줄 수: 살아 있는 아군이 모자라면 전원.</summary>
        private int RopeNeedNow() => Mathf.Max(1, Mathf.Min(Gimmick.ropeNeed, RopeFoes().Count));

        /// <summary>자동 전투: 줄이 팽팽하면 공격하지 않고 [방어]로 버틴다.</summary>
        private bool RopeHold(BattleUnit u) => BossRiding && u.team != GimmickBoss.team && u.ropeStage >= RopeTaut && NeedsManualChoice(u);

        /// <summary>화면에 보일 보스 상태 (말 · 팽팽한 줄 수).</summary>
        private void SyncRope()
        {
            if (!IsRope) return;
            foreach (var u in units) if (!u.IsAlive) u.ropeStage = 0; // 쓰러지면 그물도 풀린다 (부활해도 없음)
            GimmickBoss.rideGuardPercent = BossRiding ? Gimmick.rideGuardPercent : 0;
            foreach (var f in units)
                if (f != GimmickBoss && f.team == GimmickBoss.team) f.rideGuardPercent = BossRiding ? Gimmick.rideFollowerGuardPercent : 0;
            GimmickBoss.ropeTaut = RopeFoes().Count(u => u.ropeStage == RopeTaut);
            GimmickBoss.ropeNeed = RopeNeedNow();
        }

        /// <summary>줄이 한 단계 조여든다 (그물 → 팽팽 → 끌려감). 말을 타고 있을 때만.</summary>
        private void TightenRope(BattleUnit u, string reason, bool thrown = false)
        {
            if (!BossRiding || IsOver || !u.IsAlive || u.team == GimmickBoss.team || u.ropeStage >= RopeDrag) return;
            if (u.ropeStage == RopeTaut && GimmickBoss.stunned) return; // 기절한 보스는 끌고 가지 못한다
            u.ropeStage++;
            SyncRope();
            string label = u.ropeStage == RopeNet ? RopeNetName : u.ropeStage == RopeTaut ? RopeTautName : RopeDragName;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = u, label = label, thrownBy = thrown ? GimmickBoss : null,
                beat = u.ropeStage == RopeTaut ? GimmickBeat.RopeTaut : GimmickBeat.None, beatFrom = GimmickBoss, beatCount = GimmickBoss.ropeTaut,
                message = $"   [{Gimmick.gimmickName}] {u.Name}: {label} ({reason})" });
        }

        private void ClearRopes()
        {
            foreach (var u in units) u.ropeStage = 0;
            SyncRope();
        }

        /// <summary>'말 위의 사냥꾼' 버프가 생기거나 사라졌으면 알린다.</summary>
        private void AnnounceRide()
        {
            SyncRope();
            if (rideShown == BossRiding) return;
            rideShown = BossRiding;
            if (!GimmickBoss.IsAlive) return;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = GimmickBoss, target = GimmickBoss,
                label = rideShown ? RideGuardName : RideGuardName + " 해제",
                message = rideShown
                    ? $"   [{RideGuardName}] 말을 타고 있는 동안 {GimmickBoss.Name}이(가) 받는 피해 −{Gimmick.rideGuardPercent}%, 부하는 −{Gimmick.rideFollowerGuardPercent}%"
                    : $"   [{RideGuardName}] 해제: {GimmickBoss.Name}과 부하가 받는 피해가 원래대로" });
        }

        /// <summary>조건이 채워진 순간 터진다 (행동마다, 12-24): 팽팽한 줄이 다 모였으면 낙마, 아니면 끌려갈 아군을 끌고 간다.</summary>
        private void ResolveRopes()
        {
            if (!BossRiding || IsOver) return;
            if (!RopesReady && RopeFoes().Any(u => u.ropeStage >= RopeDrag) && !DragRopes(Gimmick.fireLine)) return;
            if (RopesReady) FallFromHorse(); // 끌려가다 쓰러져 필요한 줄 수가 줄었을 수도 있다
        }

        /// <summary>말에서 떨어뜨릴 만큼 팽팽한 줄이 모였나.</summary>
        private bool RopesReady => RopeFoes().Count(u => u.ropeStage == RopeTaut) >= RopeNeedNow();

        /// <summary>라운드 시작: 새 그물을 던진다. 더 던질 곳이 없으면 모두 끌고 간 뒤 다시 던진다. 말을 잃었으면 한 번 더 공격한다.</summary>
        private void RopeRoundStart()
        {
            LeaveHorse(); // 무너진 동안 부하를 모두 잃었으면 일어나자마자
            AnnounceRide();
            if (GimmickBoss.broken || GimmickBoss.stunned) return;
            if (horseLost) { RopeExtraAttack(); return; }
            if (RopeFoes().All(u => u.ropeStage > 0))
            {
                foreach (var u in RopeFoes()) u.ropeStage = RopeDrag;
                if (!DragRopes(Gimmick.callLine)) return;
            }
            var free = RopeFoes().Where(u => u.ropeStage == 0).OrderBy(u => rng.Next()).ToList();
            if (!ropeThrown)
            {
                ropeThrown = true;
                Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, actor = GimmickBoss, label = Gimmick.gimmickName, line = Gimmick.warnLine,
                    message = $"◆ [보스 기믹] {GimmickBoss.Name}: {Gimmick.gimmickName}!" });
            }
            foreach (var u in free.Take(Mathf.Max(1, GimmickAwakened ? Gimmick.awakenedTargets : Gimmick.targets))) TightenRope(u, "그물을 던졌다", true);
        }

        /// <summary>끌려갈 아군을 모두 끌고 간다: 큰 피해 + 다음 행동을 잃음. 보스가 아직 말 위에 있으면 true.</summary>
        private bool DragRopes(string line)
        {
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Fire, actor = GimmickBoss, label = Gimmick.skill != null ? Gimmick.skill.skillName : Gimmick.gimmickName, line = line,
                message = $"◆ [보스 기믹] {GimmickBoss.Name}이(가) 그물에 걸린 아군을 끌고 달린다!" });
            var sk = Gimmick.skill;
            var dragged = RopeFoes().Where(u => u.ropeStage >= RopeDrag).ToList();
            int order = 0;
            foreach (var t in dragged)
            {
                t.ropeStage = 0;
                if (!t.IsAlive || !BossRiding) continue; // 반격에 보스가 무너지면 나머지 줄은 풀린다
                Add(new BattleEvent { type = BattleEventType.Act, actor = GimmickBoss, target = t, label = sk != null ? sk.skillName : Gimmick.gimmickName,
                    beat = GimmickBeat.RopeDrag, beatIndex = order++, beatCount = dragged.Count,
                    message = $"{GimmickBoss.Name} → {(sk != null ? sk.skillName : Gimmick.gimmickName)} → {t.Name}" });
                ResolveAttack(GimmickBoss, t, sk != null ? sk.physicalPower : 100, sk != null ? sk.accuracyMultiplier : 100, sk, false);
                if (IsOver || CheckWipe()) return false;
                if (!t.IsAlive || t.stunned) continue;
                t.stunned = true;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, target = t, label = "기절!", message = $"   {t.Name} 끌려가서 다음 행동을 잃는다" });
            }
            AnnounceRide();
            PlanIntents(false);
            return BossRiding;
        }

        /// <summary>팽팽한 줄에 끌려 말에서 떨어진다: 무너짐 + 그물이 모두 풀림. 정해진 횟수만큼 떨어지면 말을 잃는다.</summary>
        private void FallFromHorse()
        {
            ropeFallen++;
            bool lost = ropeFallen >= Mathf.Max(1, Gimmick.ropeFalls) || LiveFollowers() == 0;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, actor = GimmickBoss, label = lost ? "말을 잃다" : "낙마", line = lost ? Gimmick.rageLine : Gimmick.cancelLine,
                beat = GimmickBeat.RopeFall, beatUnits = RopeFoes().Where(u => u.ropeStage == RopeTaut).ToList(),
                message = lost ? $"◆ [보스 기믹] {GimmickBoss.Name}이(가) 말에서 떨어지고, 말이 달아났다!" : $"◆ [보스 기믹] 팽팽한 줄에 끌려 {GimmickBoss.Name}이(가) 말에서 떨어졌다!" });
            horseLost = lost;
            ClearRopes();
            ChipBreak(GimmickBoss, GimmickBoss.breakSlots, "낙마");
            AnnounceRide();
            if (lost) FollowersFlee();
            PlanIntents(false);
        }

        /// <summary>부하가 모두 쓰러졌다: 말을 버리고 덤빈다 (낙마 횟수와 상관없이 2페이즈, 12-24). 무너져 있으면 일어난 뒤에.</summary>
        private void LeaveHorse()
        {
            if (!BossRiding || IsOver || RopesReady || LiveFollowers() > 0) return;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, actor = GimmickBoss, label = "말을 버리다", line = Gimmick.rageLine,
                message = $"◆ [보스 기믹] 부하를 모두 잃은 {GimmickBoss.Name}이(가) 말을 버리고 덤벼든다!" });
            horseLost = true;
            ClearRopes();
            PlanIntents(false);
        }

        /// <summary>말을 잃으면 남은 부하가 모두 도망친다 (쓰러짐 효과 없음).</summary>
        private void FollowersFlee()
        {
            foreach (var f in units.Where(u => u.IsAlive && u != GimmickBoss && u.team == GimmickBoss.team).ToList())
            {
                f.hp = 0;
                f.plannedTarget = null;
                f.plannedSkill = null;
                foreach (var u in units) if (u.tauntedBy == f) u.tauntedBy = null;
                Add(new BattleEvent { type = BattleEventType.Recruit, actor = f, label = "도망!", message = $"   {f.Name}이(가) 도망쳤다" });
            }
        }

        /// <summary>말을 잃은 뒤: 라운드가 시작될 때마다 무작위 아군 하나를 한 번 더 공격한다.</summary>
        private void RopeExtraAttack()
        {
            var sk = Gimmick.rageSkill;
            var t = RopeFoes().OrderBy(u => rng.Next()).FirstOrDefault();
            if (sk == null || t == null) return;
            Add(new BattleEvent { type = BattleEventType.Act, actor = GimmickBoss, target = t, label = sk.skillName, message = $"{GimmickBoss.Name} → {sk.skillName} → {t.Name}" });
            ResolveAttack(GimmickBoss, t, sk.physicalPower, sk.accuracyMultiplier, sk, false);
            if (!IsOver && !CheckWipe()) PlanIntents(false);
        }

        // ── 몰매 (산적두목, 12-24): 부하 가림막 · 몰매 · 부하 다시 부르기 · 날뛰기 ──

        private int mobHits;          // 이번 몰매에서 맞힌 부하 수 (표적이 둘이면 가장 많이 맞은 표적의 수 = 두목의 한 방을 키우는 수)
        /// <summary>표적이 둘 이상일 때 (2단계 두목): 표적마다 부하가 몇 번 노렸나 · 몇 번 맞혔나</summary>
        private readonly Dictionary<BattleUnit, int> mobSwingsOn = new Dictionary<BattleUnit, int>(), mobHitsOn = new Dictionary<BattleUnit, int>();
        private int callsUsed, callRound;
        private int firstFollowers;   // 전투를 시작할 때 부하 수
        private bool followersDown;   // 부하가 모두 쓰러져 있음
        private bool callsOver;       // 더는 부하를 못 부름 → 계속 날뛰기
        private bool guardShown;      // '부하 뒤에 숨기' 버프가 생겼다고 알렸나
        /// <summary>부하가 살아 있는 동안 보스에게 붙는 특별한 버프 이름 (화면 · 기록 공용)</summary>
        public const string FollowerGuardName = "부하 뒤에 숨기";
        private bool rageShown;

        private bool IsMob => GimmickBoss != null && Gimmick != null && Gimmick.type == BossGimmickType.Mob;

        private int LiveFollowers() => GimmickBoss == null ? 0 : units.Count(u => u.IsAlive && u != GimmickBoss && u.team == GimmickBoss.team);

        /// <summary>그 라운드가 몰매를 때리는 라운드인가 (예고한 다음 라운드).</summary>
        private bool MobRound(int round) => IsMob && GimmickWarned && GimmickBoss.IsAlive && round >= gimmickFireRound;

        /// <summary>이 유닛의 다음 행동이 몇 라운드인가.</summary>
        private int NextTurnRound(BattleUnit u) => RoundOpen && !u.actedThisRound ? Round : Round + 1;

        /// <summary>이 부하의 다음 행동이 몰매인가 (빨간 선 대신 보라 선).</summary>
        public bool NextActionIsMobHit(BattleUnit u) =>
            u != null && u != GimmickBoss && IsMob && u.IsAlive && u.team == GimmickBoss.team && MobRound(NextTurnRound(u));

        /// <summary>몰매 라운드에 이 유닛이 때릴 아군: 도발당했으면 도발한 아군, 아니면 몰매 표적인 아군.</summary>
        public BattleUnit MobTarget(BattleUnit u) =>
            u.tauntedBy != null && u.tauntedBy.IsAlive && u.tauntedBy.team != u.team ? u.tauntedBy : MobMarkFor(u);

        /// <summary>
        /// 이 유닛이 때릴 몰매 표적. 표적이 둘이면 부하는 나뉘어 (덜 노린 표적부터) 때리고, 두목은 더 많이 맞은 표적을 내려친다.
        /// </summary>
        private BattleUnit MobMarkFor(BattleUnit u)
        {
            var marks = LiveGimmickTargets();
            if (marks.Count < 2) return marks.FirstOrDefault();
            return u == GimmickBoss ? marks.OrderByDescending(t => CountOn(mobHitsOn, t)).First() : marks.OrderBy(t => CountOn(mobSwingsOn, t)).First();
        }

        private static int CountOn(Dictionary<BattleUnit, int> d, BattleUnit t) => d.TryGetValue(t, out int n) ? n : 0;

        private void ResetMobHits()
        {
            mobHits = 0;
            mobSwingsOn.Clear();
            mobHitsOn.Clear();
        }

        /// <summary>부하가 살아 있어서 보스가 받는 피해가 줄어 있나.</summary>
        private bool BossShielded => IsMob && GimmickBoss.IsAlive && Gimmick.followerGuardPercent > 0 && LiveFollowers() > 0;

        /// <summary>보스가 버프로 덜 받는 피해 % (부하 뒤에 숨기 · 말 위의 사냥꾼). 없으면 0.</summary>
        private int BossGuardPercent => BossShielded ? Gimmick.followerGuardPercent : BossRiding ? Gimmick.rideGuardPercent : 0;

        private float ShieldFactor(BattleUnit attacker, BattleUnit target) =>
            target != null && attacker.team != target.team ? Mathf.Clamp01(1f - TeamGuardPercent(target) / 100f) : 1f;

        /// <summary>보스 버프로 이 유닛이 덜 받는 피해 %: 보스 자신, 또는 말을 탄 보스의 부하.</summary>
        private int TeamGuardPercent(BattleUnit t) =>
            GimmickBoss == null || t.team != GimmickBoss.team ? 0 : t == GimmickBoss ? BossGuardPercent : BossRiding ? Gimmick.rideFollowerGuardPercent : 0;

        /// <summary>스스로 대상을 고를 때: 부하가 보스를 가리고 있거나 보스가 말을 타고 있으면 보스는 뺀다 (부하부터, 부하가 없으면 보스).</summary>
        private List<BattleUnit> WithoutShieldedBoss(List<BattleUnit> enemies)
        {
            if (BossGuardPercent <= 0 || !enemies.Contains(GimmickBoss) || enemies.Count < 2) return enemies;
            return enemies.Where(u => u != GimmickBoss).ToList();
        }

        /// <summary>지금 보스가 평소 기술 대신 날뛰기를 쓰나. HP가 낮거나 더 부를 부하가 없을 때 (부하 부르기 · 몰매와 겹칠 수 있다).</summary>
        private bool RageOn => IsMob && GimmickBoss.IsAlive && Gimmick.rageSkill != null
            && (callsOver || GimmickBoss.HpRatio < Gimmick.rageHpPercent / 100f);

        private int MobBlowPower(int hits) =>
            (Gimmick.skill != null ? Gimmick.skill.physicalPower : 50) + Gimmick.powerPerFollowerHit * Mathf.Min(hits, Mathf.Max(0, Gimmick.maxFollowerHits));

        /// <summary>몰매 라운드의 부하 차례: 평소 행동 대신 몰매 표적인 아군을 때린다.</summary>
        private void DoMobHit(BattleUnit actor)
        {
            actor.plannedSkill = null;
            actor.plannedTarget = null;
            var t = MobTarget(actor);
            if (actor.tauntExtra > 0) actor.tauntExtra--; else actor.tauntedBy = null;
            if (t == null) return;
            Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = t, label = "몰매", beat = GimmickBeat.MobHit,
                message = $"{actor.Name} → 몰매 → {t.Name}" });
            // 도발에 끌려 표적이 아닌 아군을 때린 부하는 두목의 한 방을 키우지 않는다
            bool onTarget = LiveGimmickTargets().Contains(t);
            if (onTarget) mobSwingsOn[t] = CountOn(mobSwingsOn, t) + 1;
            if (ResolveAttack(actor, t, Gimmick.followerPower, 100, null, false) && onTarget)
            {
                mobHitsOn[t] = CountOn(mobHitsOn, t) + 1;
                int before = mobHits;
                mobHits = GimmickTargetCount < 2 ? mobHits + 1 : Mathf.Max(mobHits, mobHitsOn[t]);
                SyncMobStack();
                if (mobHits > before && GimmickBoss.IsAlive && !IsOver)
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = GimmickBoss, target = GimmickBoss, label = MobStackLabel,
                        message = $"   [몰매] {GimmickBoss.Name}의 한 방이 세진다 (부하 {mobHits}명 맞힘 → 공격 배율 +{GimmickBoss.mobStackPower}%)" });
            }
        }

        /// <summary>부하가 표적을 맞힐 때마다 두목 위에 뜨는 글 (화면 · 기록 공용)</summary>
        public const string MobStackLabel = "몰매 +1";

        /// <summary>두목 버프 칸의 몰매 숫자를 지금 맞힌 부하 수에 맞춘다.</summary>
        private void SyncMobStack()
        {
            if (!IsMob) return;
            GimmickBoss.mobStack = mobHits;
            GimmickBoss.mobStackPower = MobBlowPower(mobHits) - MobBlowPower(0);
        }

        /// <summary>부하가 모두 쓰러졌다: 몰매 취소 + 보스 무너짐. 부를 부하가 남았으면 몇 라운드 뒤에 다시 부른다.</summary>
        private void OnFollowersDown()
        {
            followersDown = true;
            bool canCall = callsUsed < Gimmick.callTimes && NextCallCount() > 0;
            if (canCall) callRound = Round + Mathf.Max(1, Gimmick.callDelayRounds);
            else callsOver = true;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Cancel, actor = GimmickBoss,
                label = Gimmick.gimmickName, line = Gimmick.cancelLine,
                message = $"◆ [보스 기믹] 부하가 모두 쓰러졌다! {GimmickBoss.Name}을(를) 지킬 사람이 없다" + (canCall ? $" ({Gimmick.callDelayRounds}라운드 뒤 부하를 다시 부른다)" : "") });
            AnnounceGuard();
            if (GimmickWarned) EndGimmickCycle();
            if (!GimmickBoss.broken) ChipBreak(GimmickBoss, GimmickBoss.breakSlots, "부하 전멸");
        }

        /// <summary>다시 부를 수 있는 (쓰러진) 부하들: 앞열부터. 회유한 부하는 오지 않는다.</summary>
        private List<BattleUnit> CallableFollowers() =>
            units.Where(u => u.team == GimmickBoss.team && !u.IsAlive && !u.recruited && u != GimmickBoss).OrderBy(u => u.row == Row.Front ? 0 : 1).ToList();

        /// <summary>다음에 부르면 오는 부하 수: 처음 부하 수에서 부를 때마다 한 명씩 줄어든다.</summary>
        private int NextCallCount() => Mathf.Min(CallableFollowers().Count, firstFollowers - (callsUsed + 1));

        /// <summary>라운드 시작: 쓰러진 부하를 다시 부른다 (HP 가득, 부를 때마다 한 명씩 적게). 불렀으면 true.</summary>
        private bool TryCallFollowers()
        {
            if (!followersDown || callsOver || Round < callRound || GimmickBoss.broken || GimmickBoss.stunned) return false;
            var coming = CallableFollowers().Take(NextCallCount()).ToList();
            followersDown = false;
            callsUsed++;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, actor = GimmickBoss, label = "부하 부르기", line = Gimmick.callLine,
                message = $"◆ [보스 기믹] {GimmickBoss.Name}이(가) 부하를 다시 불렀다!" });
            foreach (var d in coming)
            {
                ReviveUnit(d, 100, false);
                Add(new BattleEvent { type = BattleEventType.Revive, actor = d, target = d, label = "합류!", hpAfter = d.hp, maxHpAfter = d.maxHp,
                    message = $"   {d.Name} 합류 (HP {d.hp}/{d.maxHp})" });
            }
            gimmickNextWarnRound = Round; // 돌아온 라운드에 바로 몰매 예고: 부하가 없던 라운드가 이미 쉬는 시간이다 (12-24)
            PlanIntents(false);
            return true;
        }

        /// <summary>날뛰기를 쓰기 시작하면 한 번 알린다.</summary>
        private void AnnounceRage()
        {
            if (rageShown || !RageOn || GimmickBoss.broken) return;
            rageShown = true;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, actor = GimmickBoss, label = Gimmick.rageSkill.skillName, line = Gimmick.rageLine,
                message = $"◆ [보스 기믹] {GimmickBoss.Name}이(가) 날뛰기 시작했다! (평소 공격 대신 {Gimmick.rageSkill.skillName})" });
        }

        /// <summary>몰매를 맞을 아군에게 걸리는 디버프 이름 (화면 · 기록 공용)</summary>
        public const string MobTargetName = "몰매 표적";

        /// <summary>몰매 표적 디버프를 지금 지목된 아군 (2단계 두목은 2명)에게만 맞춘다. 새로 걸리면 알린다 (표적이 쓰러지면 다음 아군으로 옮김).</summary>
        private void SyncMobTarget()
        {
            if (!IsMob) return;
            var marks = GimmickWarned && GimmickBoss.IsAlive && !IsOver ? LiveGimmickTargets() : new List<BattleUnit>();
            foreach (var u in units) if (!marks.Contains(u)) u.mobTarget = false;
            foreach (var t in marks)
            {
                if (t.mobTarget) continue;
                t.mobTarget = true;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, target = t, label = MobTargetName,
                    message = $"   [{MobTargetName}] {t.Name}에게 산적들이 몰려들려 한다" });
            }
        }

        /// <summary>'부하 뒤에 숨기' 버프가 생기거나 사라졌으면 알린다 (전투 시작 · 부하 전멸 · 부하 다시 부르기).</summary>
        private void AnnounceGuard()
        {
            SyncBossGuard();
            if (guardShown == BossShielded) return;
            guardShown = BossShielded;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = GimmickBoss, target = GimmickBoss,
                label = guardShown ? FollowerGuardName : FollowerGuardName + " 해제",
                message = guardShown
                    ? $"   [{FollowerGuardName}] 부하가 살아 있는 동안 {GimmickBoss.Name}이(가) 받는 피해 −{Gimmick.followerGuardPercent}%"
                    : $"   [{FollowerGuardName}] 해제: {GimmickBoss.Name}이(가) 받는 피해가 원래대로" });
        }

        /// <summary>화면에 보일 보스 상태 (부하 가림막).</summary>
        private void SyncBossGuard()
        {
            if (!IsMob) return;
            GimmickBoss.followerGuardPercent = BossShielded ? Gimmick.followerGuardPercent : 0;
        }

        /// <summary>쓰러진 유닛을 다시 세운다 (걸려 있던 것은 모두 지움).</summary>
        private static void ReviveUnit(BattleUnit d, int hpPercent, bool acted)
        {
            d.hp = Mathf.Clamp(Mathf.RoundToInt(d.maxHp * hpPercent / 100f), 1, d.maxHp);
            d.broken = d.brokenTurnLost = false;
            d.breakSlots = d.breakMax;
            d.breakCarry = 0f;
            foreach (DebuffKind k in System.Enum.GetValues(typeof(DebuffKind))) d.RemoveDebuff(k);
            d.evasionUp = d.evasionUpExtra = 0;
            d.speedUpPercent = d.speedUpExtra = 0;
            d.defenseUpPercent = d.defenseUpExtra = 0;
            d.pendingSpeedUp = d.pendingEvasionUp = d.pendingDefenseUp = 0;
            d.guardUpChance = 0;
            d.attackUpPercent = 0;
            d.actedThisRound = acted;
            d.plannedSkill = null;
            d.plannedTarget = null;
        }

        /// <summary>이 유닛의 다음 행동이 기믹인가 (빨간 선 대신 보라 선).</summary>
        public bool NextActionIsGimmick(BattleUnit u)
        {
            if (!GimmickWarned || u == null || u != GimmickBoss) return false;
            return NextTurnRound(u) >= gimmickFireRound;
        }

        /// <summary>보라 선이 가리키는 아군 (예고 중일 때만).</summary>
        public List<BattleUnit> GimmickLineTargets()
        {
            var list = new List<BattleUnit>();
            if (!GimmickWarned || GimmickBoss == null || !GimmickBoss.IsAlive || IsOver) return list;
            if (Gimmick.type == BossGimmickType.FrontSmash) return OpposingRow(GimmickBoss.team);
            return LiveGimmickTargets();
        }

        private List<BattleUnit> OpposingRow(Team bossTeam)
        {
            var foes = units.Where(u => u.IsAlive && u.team != bossTeam).ToList();
            var front = foes.Where(u => u.row == Row.Front).ToList();
            return front.Count > 0 ? front : foes;
        }

        /// <summary>기믹이 한 번에 노리는 아군 수.</summary>
        private int GimmickTargetCount => Mathf.Max(1, GimmickAwakened ? Gimmick.awakenedTargets : Gimmick.targets) + gimmickExtraTargets;

        /// <summary>정해 둔 표적 중 살아 있는 것 (모자라면 HP가 가장 낮은 아군으로, 몰매는 무작위 아군으로 채움).</summary>
        private List<BattleUnit> LiveGimmickTargets()
        {
            gimmickTargets.RemoveAll(t => t == null || !t.IsAlive);
            int want = GimmickTargetCount;
            foreach (var t in units.Where(u => u.IsAlive && GimmickBoss != null && u.team != GimmickBoss.team && !gimmickTargets.Contains(u))
                         .OrderBy(u => IsMob ? rng.Next() : u.hp).ThenBy(u => TieOf(u)))
            {
                if (gimmickTargets.Count >= want) break;
                gimmickTargets.Add(t);
            }
            return new List<BattleUnit>(gimmickTargets);
        }

        /// <summary>라운드 시작: 예고할 때가 되었으면 예고 (띠 · 대사 · 보라 선 · 버팀칸 절반).</summary>
        private void GimmickRoundStart()
        {
            if (Gimmick == null || GimmickBoss == null || !GimmickBoss.IsAlive || IsOver) return;
            if (IsRope) { RopeRoundStart(); return; }
            if (IsMob)
            {
                ResetMobHits();
                SyncMobStack();
                TryCallFollowers();
                AnnounceGuard();
                if (followersDown) return; // 부하가 없으면 몰매도 없다
                if (MobRound(Round))
                {
                    // 예고한 다음 라운드가 시작되자마자: 부하들 → 두목이 이어서 때린다 (TurnRank가 맨 앞으로 모아 준다)
                    var mark = gimmickTargets.FirstOrDefault(t => t != null && t.IsAlive); // LiveGimmickTargets는 주사위를 굴려서 쓰지 않는다
                    var gang = units.Where(u => u.IsAlive && u != GimmickBoss && u.team == GimmickBoss.team && !u.broken && !u.stunned).ToList();
                    Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Fire, actor = GimmickBoss, label = Gimmick.gimmickName, line = Gimmick.fireLine,
                        beat = GimmickBeat.MobRush, target = mark, beatUnits = gang,
                        beatAims = gang.Select(u => u.tauntedBy != null && u.tauntedBy.IsAlive && u.tauntedBy.team != u.team ? u.tauntedBy : mark).ToList(),
                        message = $"◆ [보스 기믹] {GimmickBoss.Name}: {Gimmick.gimmickName}!" });
                    return;
                }
            }
            if (GimmickWarned || Round < gimmickNextWarnRound) return;
            if (GimmickBoss.broken || GimmickBoss.stunned) { gimmickNextWarnRound = Round + 1; return; } // 쓰러져 있으면 다음 라운드에
            gimmickTargets.Clear();
            LiveGimmickTargets();
            GimmickWarned = true;
            gimmickFireRound = Round + 1;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Warn, actor = GimmickBoss,
                label = Gimmick.gimmickName, line = Gimmick.warnLine, hint = Gimmick.cancelHint,
                message = $"◆ [보스 기믹 예고] {GimmickBoss.Name}: {Gimmick.gimmickName}! ({(IsMob ? "다음 라운드가 시작되면 발동" : "다음 라운드 장수 차례에 발동")} · {Gimmick.cancelHint})" });
            int half = Mathf.CeilToInt(GimmickBoss.breakMax / 2f);
            if (Gimmick.halveBreakOnWarn && GimmickBoss.breakSlots > half)
            {
                GimmickBoss.breakSlots = half;
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = GimmickBoss, breakAfter = half,
                    message = $"   {GimmickBoss.Name}이(가) 힘을 모으느라 빈틈이 생겼다 (버팀칸 {half}/{GimmickBoss.breakMax})" });
            }
            CheckGimmick(); // 몰매 표적 디버프가 여기서 걸린다
            if (GimmickWarned)
                Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Banner, actor = GimmickBoss, label = Gimmick.gimmickName, hint = Gimmick.cancelHint });
        }

        /// <summary>예고 중 취소 조건 확인 (행동마다 · 라운드 끝). 보스가 쓰러지면 띠를 내린다.</summary>
        private void CheckGimmick()
        {
            if (IsMob && GimmickBoss.IsAlive && !IsOver && !followersDown && LiveFollowers() == 0) OnFollowersDown();
            SyncBossGuard();
            SyncMobTarget();
            if (IsRope)
            {
                if (GimmickBoss.IsAlive && !IsOver)
                {
                    if (PendingExtraActor == null) LeaveHorse(); // 추가 행동이 남았으면 그 뒤에
                    AnnounceRide();
                    if (PendingExtraActor == null) ResolveRopes();
                    return;
                }
                ClearRopes(); // 장수가 쓰러졌거나 전투가 끝났다
                return;
            }
            if (!GimmickWarned) return;
            if (GimmickBoss == null || !GimmickBoss.IsAlive || IsOver)
            {
                GimmickWarned = false;
                Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.End, actor = GimmickBoss, label = Gimmick.gimmickName,
                    message = $"   [{Gimmick.gimmickName}] 장수가 쓰러져 기믹이 사라졌다" });
                return;
            }
            bool cancel = GimmickBoss.broken;
            if (!cancel && Gimmick.cancel == BossGimmickCancel.BreakBossOrFollowers && Gimmick.follower != null)
                cancel = !units.Any(u => u.team == GimmickBoss.team && u.data == Gimmick.follower && u.IsAlive && !u.broken);
            if (!cancel) return;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Cancel, actor = GimmickBoss,
                label = Gimmick.gimmickName, line = Gimmick.cancelLine,
                message = $"◆ [보스 기믹 취소] {Gimmick.gimmickName}을(를) 막아냈다!" });
            EndGimmickCycle();
        }

        private void EndGimmickCycle()
        {
            GimmickWarned = false;
            gimmickTargets.Clear();
            ResetMobHits();
            SyncMobStack();
            SyncMobTarget();
            gimmickNextWarnRound = Round + 1 + Mathf.Max(0, Gimmick.restRounds);
            // 힘을 다 썼거나 막혔으면 버팀칸은 원래대로 (무너진 상태면 일어날 때 가득 참)
            if (Gimmick.halveBreakOnWarn && GimmickBoss != null && GimmickBoss.IsAlive && !GimmickBoss.broken && GimmickBoss.breakSlots < GimmickBoss.breakMax)
            {
                GimmickBoss.breakSlots = GimmickBoss.breakMax;
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = GimmickBoss, breakAfter = GimmickBoss.breakSlots,
                    message = $"   {GimmickBoss.Name} 버팀칸 회복 ({GimmickBoss.breakMax})" });
            }
        }

        /// <summary>보스 차례: 평소 기술 대신 기믹 발동.</summary>
        private void FireGimmick(BattleUnit boss)
        {
            var g = Gimmick;
            if (g.type != BossGimmickType.Mob) // 몰매는 라운드가 시작될 때 이미 알렸다
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Fire, actor = boss, label = g.gimmickName, line = g.fireLine,
                message = $"◆ [보스 기믹] {boss.Name}: {g.gimmickName}!" });
            var sk = g.skill;
            int power = sk != null ? sk.physicalPower : 100;
            int acc = sk != null ? sk.accuracyMultiplier : 100;
            string label = sk != null ? sk.skillName : g.gimmickName;
            switch (g.type)
            {
                case BossGimmickType.Volley:
                {
                    var tgs = LiveGimmickTargets();
                    var shooters = units.Where(u => u.team == boss.team && u.IsAlive && u.data == g.follower && !u.broken && !u.stunned).ToList();
                    foreach (var f in shooters)
                        foreach (var t in tgs)
                        {
                            if (!f.IsAlive || f.broken || !t.IsAlive) continue;
                            Add(new BattleEvent { type = BattleEventType.Act, actor = f, target = t, label = label,
                                message = $"{f.Name} → {label} → {t.Name}" });
                            ResolveAttack(f, t, power, acc, sk, false);
                            if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                        }
                    break;
                }
                case BossGimmickType.Mob:
                {
                    // 보스의 마지막 한 방: 이번 라운드에 맞힌 부하가 많을수록 강하다. 도발당했으면 도발한 아군에게
                    var t = MobTarget(boss);
                    if (boss.tauntExtra > 0) boss.tauntExtra--; else boss.tauntedBy = null;
                    if (t == null) break;
                    // 표적이 둘인데 가장 많이 맞은 아군이 이미 쓰러졌으면, 지금 치는 표적이 맞은 수로
                    if (GimmickTargetCount > 1 && LiveGimmickTargets().Contains(t)) mobHits = CountOn(mobHitsOn, t);
                    int blow = MobBlowPower(mobHits);
                    Add(new BattleEvent { type = BattleEventType.Act, actor = boss, target = t, label = label, beat = GimmickBeat.MobBlow, beatCount = Mathf.Min(mobHits, Mathf.Max(0, Gimmick.maxFollowerHits)),
                        message = $"{boss.Name} → {label} (부하 {mobHits}명이 맞힘 → 공격 배율 {blow}%) → {t.Name}" });
                    ResolveAttack(boss, t, blow, acc, sk, false);
                    if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    break;
                }
                case BossGimmickType.FrontSmash:
                {
                    foreach (var t in OpposingRow(boss.team))
                    {
                        if (!boss.IsAlive || boss.broken) break;
                        if (!t.IsAlive) continue;
                        Add(new BattleEvent { type = BattleEventType.Act, actor = boss, target = t, label = label,
                            message = $"{boss.Name} → {label} → {t.Name}" });
                        ResolveAttack(boss, t, power, acc, sk, false);
                        if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    }
                    if (!boss.IsAlive || boss.broken) break; // 때리다 무너지면 철벽 반격도 없다
                    fortressTeam = (int)boss.team;
                    fortressUntilRound = Round + 1;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = boss, label = "철벽 반격",
                        message = $"   [{g.gimmickName}] 다음 라운드가 끝날 때까지 {boss.Name}의 부대는 공격받으면 반드시 가드하고 반격한다" });
                    break;
                }
                case BossGimmickType.FocusCharge:
                {
                    var chargers = units.Where(u => u.team == boss.team && u.IsAlive && u != boss && !u.broken && !u.stunned
                        && (u.row == Row.Front || (GimmickAwakened && g.follower != null && u.data == g.follower))).ToList();
                    foreach (var c in chargers)
                    {
                        var t = LiveGimmickTargets().FirstOrDefault();
                        if (t == null || !c.IsAlive) continue;
                        Add(new BattleEvent { type = BattleEventType.Act, actor = c, target = t, label = label,
                            message = $"{c.Name} → {label} → {t.Name}" });
                        ResolveAttack(c, t, power, acc, sk, false);
                        if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    }
                    break;
                }
                case BossGimmickType.Revive:
                {
                    var revived = new List<BattleUnit>();
                    foreach (var d in units.Where(u => u.team == boss.team && !u.IsAlive && !u.recruited && u != boss && !u.IsLeader).ToList())
                    {
                        int rp = GimmickAwakened ? g.awakenedReviveHpPercent : g.reviveHpPercent;
                        ReviveUnit(d, rp, true); // 되살아나며 바로 공격하므로 이번 라운드 차례는 없음
                        revived.Add(d);
                        Add(new BattleEvent { type = BattleEventType.Revive, actor = d, target = d, hpAfter = d.hp, maxHpAfter = d.maxHp,
                            message = $"   [{g.gimmickName}] {d.Name} 되살아남 (HP {d.hp}/{d.maxHp})" });
                    }
                    var attackers = revived.Count > 0 ? revived
                        : units.Where(u => u.team == boss.team && u.IsAlive && u != boss && !u.broken && !u.stunned).ToList();
                    int ai = 0;
                    foreach (var a in attackers)
                    {
                        var tl = LiveGimmickTargets();
                        var t = tl.Count > 0 ? tl[ai++ % tl.Count] : null;
                        if (t == null || !a.IsAlive) continue;
                        Add(new BattleEvent { type = BattleEventType.Act, actor = a, target = t, label = label,
                            message = $"{a.Name} → {label} → {t.Name}" });
                        ResolveAttack(a, t, power, acc, sk, false);
                        if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    }
                    break;
                }
            }
            EndGimmickCycle();
        }

        /// <summary>엄안 기믹 뒤: 이 유닛은 지금 반드시 가드 + 반격하나.</summary>
        private bool FortressOn(BattleUnit u) => u != null && fortressTeam == (int)u.team && Round <= fortressUntilRound;

        // ─────────────────────────────────────────────────────
        // 적의 다음 수 (빨간 포물선, GDD 14.1)
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// 적이 이번 라운드에 노릴 아군을 정해 둔다 (라운드가 끝날 때 다음 라운드 것을, 전투 전 미리 보기 때 1라운드 것을).
        /// fresh = 지난 계획을 지우고 새로. 아니면 계획이 없는 적만.
        /// </summary>
        private void PlanIntents(bool fresh)
        {
            foreach (var u in units)
            {
                if (u.team != Team.Enemy || !u.IsAlive) { u.plannedTarget = null; u.plannedSkill = null; continue; }
                if (!fresh && u.plannedSkill != null && (u.plannedSkill.hitsWholeRow || PlanStands(u))) continue;
                // 산적두목 날뛰기: 평소 기술 대신
                if (u == GimmickBoss && RageOn && RowUtil.CanUse(Gimmick.rageSkill.usableRow, u.row))
                {
                    u.plannedSkill = Gimmick.rageSkill;
                    u.plannedTarget = PickTargets(u, Gimmick.rageSkill, null).FirstOrDefault();
                    continue;
                }
                // 배운 기술 중 지금 가장 좋은 기술과 그 대상을 정해 둔다 (차례가 오면 그대로 쓴다)
                u.plannedSkill = ChooseSkill(u, false, out var t);
                u.plannedTarget = t;
            }
        }

        /// <summary>정해 둔 대상을 아직 노릴 수 있나 (살아 있고, 앞이 다시 막히지 않았고).</summary>
        private bool PlanStands(BattleUnit u) =>
            u.plannedTarget != null && u.plannedTarget.IsAlive
            && (u.plannedTarget.team == u.team || CanReach(u, u.plannedSkill, u.plannedTarget));

        /// <summary>
        /// 화면에 그릴 이 적의 선 대상 (지금 기준). 이미 움직였거나 기절 · 무너짐이면 없음.
        /// 도발당했으면 도발한 아군, 열 전체 공격이면 맞을 열 전원. 노리던 아군이 쓰러졌으면 없음 (차례가 되면 다시 고름).
        /// </summary>
        public List<BattleUnit> IntentTargets(BattleUnit u)
        {
            var list = new List<BattleUnit>();
            if (u == null || !u.IsAlive || IsOver || u.team != Team.Enemy) return list;
            if (RoundOpen && u.actedThisRound) return list;
            if (u.stunned || u.broken) return list;
            if (NextActionIsGimmick(u) || NextActionIsMobHit(u)) return list; // 기믹은 보라 선 (GimmickLineTargets · MobTarget)
            var skill = u.plannedSkill;
            if (skill == null || skill.targetsAlly || !RowUtil.CanUse(skill.usableRow, u.row)) return list;
            if (skill.hitsWholeRow) return PickTargets(u, skill, null);
            var planned = u.plannedTarget != null && u.plannedTarget.IsAlive ? u.plannedTarget : null;
            bool taunted = u.tauntedBy != null && u.tauntedBy.IsAlive && u.tauntedBy.team != u.team;
            if (skill.hitsLine) return planned != null || taunted ? PickTargets(u, skill, planned) : list;
            if (taunted) list.Add(u.tauntedBy);
            else if (planned != null) list.Add(planned);
            return list;
        }

        /// <summary>
        /// 이번 라운드에 아직 행동하지 않은 유닛들의 예상 순서 (지금 속도 기준).
        /// 차례마다 남은 유닛 중 지금 가장 빠른 유닛이 움직이므로, 라운드 중에 속도가 바뀌면 순서도 바뀐다.
        /// </summary>
        public List<BattleUnit> PredictOrder()
        {
            if (!RoundOpen && Round == 0) return PreviewOrder();
            var list = units.Where(u => u.IsAlive && !u.actedThisRound).ToList();
            if (!RoundOpen) return list;
            list.Sort((a, b) =>
            {
                if (TurnRank(a) != TurnRank(b)) return TurnRank(a) - TurnRank(b); // 몰매: 부하 → 두목이 맨 앞 · 지연: 맨 뒤로
                int c = Speed(b).CompareTo(Speed(a));
                if (c != 0 && !Mathf.Approximately(Speed(a), Speed(b))) return c;
                return TieOf(a).CompareTo(TieOf(b));
            });
            return list;
        }

        /// <summary>
        /// 전투 시작 전: 1라운드 행동 순서 미리 보기 (같은 속도끼리의 순서도 이때 정해 1라운드에 그대로 쓴다).
        /// 부대를 다시 세우면(편성 뒤) 시뮬레이터가 새로 만들어지므로 다시 부르면 된다.
        /// </summary>
        public List<BattleUnit> PreviewOrder()
        {
            if (Round == 0 && !prepared) PlanIntents(false); // 1라운드에 노릴 대상도 미리 정해 둔다 (빨간 선)
            foreach (var u in units) if (!tieBreak.ContainsKey(u)) tieBreak[u] = rng.Next();
            var list = units.Where(u => u.IsAlive).ToList();
            list.Sort((a, b) =>
            {
                int c = Speed(b).CompareTo(Speed(a));
                if (c != 0 && !Mathf.Approximately(Speed(a), Speed(b))) return c;
                return TieOf(a).CompareTo(TieOf(b));
            });
            return list;
        }

        private int TieOf(BattleUnit u) => tieBreak.TryGetValue(u, out int t) ? t : 0;

        /// <summary>차례 묶음: 몰매 라운드에는 −2 부하 → −1 두목이 맨 먼저 이어서, 그다음 0 보통 · 1 지연.</summary>
        private int TurnRank(BattleUnit u) =>
            IsMob && u.team == GimmickBoss.team && MobRound(Round) ? (u == GimmickBoss ? -1 : -2) : u.delayed ? 1 : 0;

        /// <summary>다음에 움직일 유닛 (남은 유닛 중 지금 가장 빠른 유닛). 라운드가 끝났으면 null.</summary>
        public BattleUnit NextActor()
        {
            if (!RoundOpen || IsOver) return null;
            BattleUnit actor = null;
            float best = float.MinValue;
            foreach (var u in units)
            {
                if (!u.IsAlive || u.actedThisRound) continue;
                float sp = Speed(u);
                // 지연된 유닛은 지연 안 된 유닛이 모두 움직인 뒤에 (그 안에서는 속도 순). 몰매 라운드에는 부하 → 두목이 맨 먼저
                if (actor != null && TurnRank(actor) != TurnRank(u)) { if (TurnRank(u) < TurnRank(actor)) { actor = u; best = sp; } continue; }
                if (actor == null || sp > best || (Mathf.Approximately(sp, best) && TieOf(u) < TieOf(actor))) { actor = u; best = sp; }
            }
            return actor;
        }

        /// <summary>
        /// 다음 유닛이 행동한다. skill · target을 주면 그대로 (수동 모드), null이면 규칙대로 (자동 · 적).
        /// 수동으로 고른 행동에서 추가 행동이 생기면 PendingExtraActor에 남는다 → ActExtra로 이어서.
        /// </summary>
        public List<BattleEvent> ActNext(ActiveSkillData skill = null, BattleUnit target = null)
        {
            events = new List<BattleEvent>();
            PendingExtraActor = null;
            var actor = NextActor();
            if (actor == null) return events;
            if (skill == null && RopeHold(actor)) return Defend();
            bool first = firstStrikePending;
            firstStrikePending = false;
            bool netted = actor.ropeStage > 0;
            DoActive(actor, first, skill, target);
            // 그물줄: 걸린 채 공격하면 한 단계 조여든다 (공격하지 않는 기술 · 반격은 아님)
            if (netted && events.Any(e => e.type == BattleEventType.Act && e.actor == actor && !e.isCounter)) TightenRope(actor, "걸린 채 공격했다");
            CheckWipe();
            CheckGimmick();
            return events;
        }

        /// <summary>
        /// 회유 (GDD 19장, PR 모드): 다음 유닛 (리더)의 차례를 회유로 쓴다. 굴림은 화면 쪽 (대화 뒤)에서 하고 결과만 넘긴다.
        /// 성공 = 그 적은 쓰러지지 않고 전장에서 빠진다 (처치 · 동료 쓰러짐 효과 없음) + 아군 사기 +1. 실패 = 적 사기 +1.
        /// </summary>
        public List<BattleEvent> Persuade(BattleUnit target, bool success, string line)
        {
            events = new List<BattleEvent>();
            PendingExtraActor = null;
            var actor = NextActor();
            if (actor == null) return events;
            firstStrikePending = false;
            SpendTurnWithoutAttack(actor);

            if (target != null && target.IsAlive && success)
            {
                target.recruited = true;
                target.hp = 0;
                target.plannedTarget = null;
                target.plannedSkill = null;
                foreach (var u in units) if (u.tauntedBy == target) u.tauntedBy = null;
                Add(new BattleEvent { type = BattleEventType.Recruit, actor = target, label = "회유 성공!", line = line,
                    message = $"   {actor.Name}의 회유! {target.Name}이(가) 무기를 내려놓았다" });
                PushMorale(Team.Ally, 1, "회유 성공");
                if (!IsOver) PlanIntents(false); // 그 적을 노리던 · 그 적이 노리던 빨간 선 정리
            }
            else if (target != null)
            {
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "회유 실패",
                    message = $"   {actor.Name}의 회유! 그러나 {target.Name}이(가) 거절했다" });
                PushMorale(Team.Enemy, 1, "회유 실패");
            }
            CheckWipe();
            CheckGimmick();
            return events;
        }

        /// <summary>
        /// [방어] (12-21, 모든 유닛의 기본 명령 · 수동 조작 전용): 다음 유닛의 차례를 넘기고,
        /// 그 유닛의 다음 행동까지 받는 피해 −50%, 버팀칸 1칸 회복, 공격받아도 버팀칸이 깎이지 않음 (12-24).
        /// 자동 전투는 그물줄이 팽팽한 아군만 쓴다 (RopeHold).
        /// </summary>
        public List<BattleEvent> Defend()
        {
            events = new List<BattleEvent>();
            PendingExtraActor = null;
            var actor = NextActor();
            if (actor == null) return events;
            firstStrikePending = false;
            SpendTurnWithoutAttack(actor);
            actor.defending = true;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "방어",
                message = $"   {actor.Name} 방어! (다음 행동까지 받는 피해 −{DefendDamageCutPercent}% · 버팀칸이 깎이지 않음)" });
            GainEnergy(actor, "방어");
            if (!actor.broken && actor.breakSlots < actor.breakMax)
            {
                actor.breakSlots = Mathf.Min(actor.breakMax, actor.breakSlots + DefendBreakRecover);
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = actor, breakAfter = actor.breakSlots,
                    message = $"   {actor.Name} 버팀칸 +{DefendBreakRecover} ({actor.breakSlots}/{actor.breakMax})" });
            }
            CheckWipe();
            CheckGimmick();
            return events;
        }

        // ── 교대 (12-27, GDD 5.2.2): 차례인 아군이 물러나고 대기 유닛이 같은 칸에 들어온다 (수동 조작 전용) ──

        /// <summary>이 유닛이 지금 교대하러 물러날 수 있나 (리더 · 묶인 유닛은 안 됨).</summary>
        public static bool CanLeave(BattleUnit u) => u != null && u.team == Team.Ally && u.member != null && u.IsAlive && !u.IsLeader && !u.bound;

        /// <summary>이 부대원이 이 열에서 쓸 수 있는 (배운) 기술이 있나.</summary>
        public static bool FitsRow(SquadMember m, Row row)
        {
            if (m == null || m.data == null) return false;
            bool any = false;
            for (int i = 0; i < UnitData.ActiveLearnLevels.Length; i++)
            {
                var a = m.GetActive(i);
                if (a == null || !m.IsActiveLearned(i)) continue;
                any = true;
                if (RowUtil.CanUse(a.usableRow, row)) return true;
            }
            return !any && m.data.activeSkill != null && RowUtil.CanUse(m.data.activeSkill.usableRow, row);
        }

        /// <summary>이 부대원이 이번 전투에 이미 나왔나 (서 있거나, 쓰러졌거나, 교대로 물러남).</summary>
        public bool HasFought(SquadMember m) => units.Any(u => u.member == m) || withdrawn.Any(u => u.member == m);

        /// <summary>
        /// 다음 유닛이 차례를 써서 대기 유닛과 교대한다. 새 유닛은 다음 라운드부터 움직이고 자기 HP · 가득 찬 기력으로 들어온다.
        /// 물러난 유닛을 노리던 적의 다음 수 · 보스 기믹 표적 · 그물줄은 새 유닛이 이어받는다.
        /// </summary>
        public List<BattleEvent> Swap(SquadMember incoming)
        {
            events = new List<BattleEvent>();
            var actor = NextActor();
            if (!CanLeave(actor) || incoming == null || incoming.IsLeader || !incoming.CanFight || HasFought(incoming)) return events;
            PendingExtraActor = null;
            firstStrikePending = false;

            var act = incoming.EquippedActive != null ? incoming.EquippedActive : incoming.data.activeSkill;
            var u = new BattleUnit(incoming.data, actor.team, actor.row, actor.slot, act, incoming.OnPassives, incoming, incoming.hpRatio);
            u.itemAttackPercent = actor.itemAttackPercent; // 탁주: 이번 전투 내내 아군 모두
            if (smallSquadTeams.Contains(u.team) && Leader(u.team) != null)
            {
                float ratio = u.HpRatio;
                u.maxHp = Mathf.Max(1, Mathf.RoundToInt(u.baseMaxHp * (1f + Leader(u.team).data.leaderEffect.percent / 100f)));
                u.hp = Mathf.Clamp(Mathf.RoundToInt(u.maxHp * ratio), 1, u.maxHp);
            }
            u.actedThisRound = true;
            u.mobTarget = actor.mobTarget;
            u.ropeStage = actor.ropeStage;
            tieBreak[u] = TieOf(actor);

            units[units.IndexOf(actor)] = u;
            withdrawn.Add(actor);
            // 이 칸을 노리던 것은 모두 새 유닛에게
            foreach (var e in units)
            {
                if (e.plannedTarget == actor) e.plannedTarget = u;
                if (e.lastAttackTarget == actor) e.lastAttackTarget = u;
                if (e.tauntedBy == actor) e.tauntedBy = u; // 도발당한 적도 새 유닛을 노린다 (사용자)
            }
            for (int i = 0; i < gimmickTargets.Count; i++)
                if (gimmickTargets[i] == actor) gimmickTargets[i] = u;
            foreach (var d in new[] { mobSwingsOn, mobHitsOn })
                if (d.TryGetValue(actor, out int n)) { d.Remove(actor); d[u] = n; }

            Add(new BattleEvent { type = BattleEventType.Swap, actor = actor, target = u, label = "교대",
                message = $"   {actor.Name} 교대! {u.Name}이(가) 들어왔다 (다음 라운드부터 행동)" });
            CheckWipe();
            CheckGimmick();
            return events;
        }

        /// <summary>공격 없이 차례를 썼다 (회유 · 방어): 행동 1번이 끝났으니 '다음 행동까지' 디버프 · 버프는 공격했을 때와 같이 풀린다.</summary>
        private void SpendTurnWithoutAttack(BattleUnit actor)
        {
            actor.actedThisRound = true;
            actor.hasActedInBattle = true;
            actor.guardUpChance = 0;
            actor.defending = false;
            if (actor.delayed) { actor.delayed = false; actor.delayImmuneUntilRound = Round + 1; }
            TickStats(actor);
            ClearBindAfterAction(actor);
            if (actor.markExtra > 0) actor.markExtra--; else actor.ClearMark();
            actor.guardBroken = false;
            actor.SyncDebuffs();
        }

        /// <summary>행동 1번이 끝나면 묶임이 풀린다 (이어진 묶임은 한 번 더). 풀리면 다음 라운드까지는 다시 묶이지 않는다.</summary>
        private void ClearBindAfterAction(BattleUnit actor)
        {
            if (!actor.bound) return;
            if (actor.boundExtra > 0) { actor.boundExtra--; return; }
            actor.bound = false;
            actor.boundImmuneUntilRound = Round + 1;
        }

        /// <summary>수동 모드: 추가 행동(내려찍기)을 고른 스킬 · 대상으로.</summary>
        public List<BattleEvent> ActExtra(ActiveSkillData skill, BattleUnit target)
        {
            events = new List<BattleEvent>();
            var actor = PendingExtraActor;
            PendingExtraActor = null;
            if (actor == null || !actor.IsAlive || IsOver) return events;
            DoActiveInner(actor, false, true, skill, target);
            CheckWipe();
            CheckGimmick();
            return events;
        }

        /// <summary>라운드 끝: 라운드 끝 패시브 · 농성 반격 · 안전 판정.</summary>
        public List<BattleEvent> EndRound()
        {
            events = new List<BattleEvent>();
            RoundOpen = false;
            PendingExtraActor = null;
            if (IsOver)
            {
                // 이긴 라운드도 라운드 끝 효과 (군수 보급 · 정화 · 인내 등)까지 하고 끝낸다 (12-24)
                if (endAnnounced) return events;
                if (Result == BattleResult.AllyWin) RoundEndPassives();
                AnnounceEnd();
                return events;
            }
            RoundEndPassives();
            if (CheckWipe()) { AnnounceEnd(); return events; }
            ReleaseGuardPool();
            if (CheckWipe()) { AnnounceEnd(); return events; }
            if (Round >= safetyMaxRounds) JudgeByHp();
            if (Round % MoraleDrainRounds == 0) ChangeMorale(-1, "라운드가 지남"); // 오래 끌수록 사기가 떨어진다
            foreach (var u in units) if (u.IsAlive && u.broken && u.brokenTurnLost) RecoverFromBreak(u); // 행동을 잃은 라운드가 끝나면 일어난다
            CheckGimmick();
            if (!IsOver) AnnounceRage();
            if (!IsOver) PlanIntents(true); // 다음 라운드에 노릴 대상 (라운드 사이에도 빨간 선이 보이게)
            return events;
        }

        // ─────────────────────────────────────────────────────
        // 수동 모드: 고를 수 있는 스킬 · 대상
        // ─────────────────────────────────────────────────────

        /// <summary>수동 모드 메뉴에 보일 액티브 (배운 것 전부, 최대 3개). 부대원이 아니면 유닛의 배울 수 있는 액티브.</summary>
        public static List<ActiveSkillData> ManualSkills(BattleUnit u)
        {
            var list = new List<ActiveSkillData>();
            if (u == null) return list;
            if (u.member != null)
            {
                for (int i = 0; i < UnitData.ActiveLearnLevels.Length; i++)
                {
                    var a = u.member.GetActive(i);
                    if (a != null && u.member.IsActiveLearned(i) && !list.Contains(a)) list.Add(a);
                }
            }
            else if (u.enemyActives != null && u.enemyActives.Count > 0)
            {
                foreach (var a in u.enemyActives) if (a != null && !list.Contains(a)) list.Add(a);
            }
            else if (u.team == Team.Ally)
            {
                for (int i = 0; i < UnitData.ActiveLearnLevels.Length; i++) if (u.data.AllyActive(i) != null) list.Add(u.data.AllyActive(i));
            }
            else if (u.data.learnableActives != null)
            {
                foreach (var a in u.data.learnableActives) if (a != null && !list.Contains(a)) list.Add(a);
            }
            if (list.Count == 0 && u.active != null) list.Add(u.active);
            return list;
        }

        /// <summary>지금 이 스킬을 쓸 수 있나 (열 제한 · 도발 · 기력).</summary>
        public static bool CanUseNow(BattleUnit u, ActiveSkillData skill) =>
            u != null && skill != null && RowUtil.CanUse(skill.usableRow, u.row) && !TauntBlocks(u, skill) && u.HasEnergyFor(skill);

        /// <summary>도발당한 유닛은 도발한 적만 공격해야 하므로 아군에게 쓰는 기술은 못 쓴다.</summary>
        public static bool TauntBlocks(BattleUnit u, ActiveSkillData skill) =>
            skill.targetsAlly && u.tauntedBy != null && u.tauntedBy.IsAlive && u.tauntedBy.team != u.team;

        /// <summary>
        /// 플레이어가 직접 고르는 차례인가: 아군 · 살아 있음 · 기절 아님 · 지금 열에서 쓸 수 있는 스킬이 있음.
        /// (아니면 규칙대로 처리 → 기절 · 대기)
        /// </summary>
        public bool NeedsManualChoice(BattleUnit u)
        {
            if (u == null || u.team != Team.Ally || !u.IsAlive || u.stunned || u.broken || IsOver) return false;
            foreach (var s in ManualSkills(u)) if (CanUseNow(u, s)) return true;
            return false;
        }

        // ─────────────────────────────────────────────────────
        // 전열 · 후열 규칙 (12-27, GDD 4.2): 근접 무기는 바로 앞 칸의 적이 버티고 있으면 그 뒤의 적을 칠 수 없다
        // ─────────────────────────────────────────────────────

        /// <summary>이 후열 유닛을 가려 주는, 바로 앞 칸의 아군. 쓰러졌거나 무너졌거나 빈칸이면 null (= 길이 열림).</summary>
        public BattleUnit FrontBlocker(BattleUnit t) =>
            t == null || t.row == Row.Front ? null
            : units.FirstOrDefault(u => u.IsAlive && !u.broken && u.team == t.team && u.row == Row.Front && u.slot == t.slot);

        /// <summary>앞이 뚫린 후열 유닛인가.</summary>
        public bool IsOpenBack(BattleUnit t) => t != null && t.row == Row.Back && FrontBlocker(t) == null;

        /// <summary>
        /// 이 기술로 그 적에게 닿나: 전열과 앞이 뚫린 후열은 누구나, 가려진 후열은 활 · 가로줄 관통 · 던지는 기술만. skill = null이면 무기만 본다 (반격).
        /// 보스 기믹의 공격은 이 규칙을 따르지 않는다 (대상을 따로 정한다).
        /// </summary>
        public bool CanReach(BattleUnit attacker, ActiveSkillData skill, BattleUnit t) =>
            attacker.data.weaponType == WeaponType.Bow || (skill != null && (skill.hitsLine || skill.thrown)) || FrontBlocker(t) == null;

        /// <summary>
        /// 이 기술이 고를 수 있는 적들 (도발 · 열 전체 · 가로줄은 따로).
        ///   전열 우선: 전열 + 앞이 뚫린 후열 · 후열 우선: 활은 후열 (비었으면 전열), 근접은 전열 우선과 같음
        ///   아무나 (최대 HP · 무너진 적 먼저 · 비차 던지기): 닿는 적 전부 · 묶인 적 먼저: 전열 우선 + 닿는 묶인 적
        /// </summary>
        private List<BattleUnit> TargetPool(BattleUnit actor, ActiveSkillData skill, List<BattleUnit> enemies)
        {
            var reach = enemies.Where(u => CanReach(actor, skill, u)).ToList();
            switch (skill.targetRule)
            {
                case TargetRule.HighestMaxHp:
                case TargetRule.AnyRow:
                case TargetRule.StatusFirst:
                case TargetRule.BrokenFirst:
                case TargetRule.LowHpInfantryFirst:
                    return reach;
                case TargetRule.BackFirst when actor.data.weaponType == WeaponType.Bow:
                    var back = reach.Where(u => u.row == Row.Back).ToList();
                    return back.Count > 0 ? back : reach;
                case TargetRule.BoundFirst:
                    return reach.Where(u => u.row == Row.Front || IsOpenBack(u) || u.bound).ToList();
                default:
                    return reach.Where(u => u.row == Row.Front || IsOpenBack(u)).ToList();
            }
        }

        /// <summary>
        /// 수동 모드에서 이 스킬로 고를 수 있는 적. 스킬의 대상 방식 (TargetPool)을 따른다.
        ///   열 전체: 맞을 열 전원 (누르면 그 열 전체) · 가로줄: 모든 적 (누른 적의 가로줄)
        ///   도발당함: 도발한 적만 (열 전체 공격은 도발과 상관없음)
        /// </summary>
        public List<BattleUnit> SelectableTargets(BattleUnit actor, ActiveSkillData skill)
        {
            var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
            if (enemies.Count == 0 || skill == null) return new List<BattleUnit>();
            if (skill.targetsAlly) return units.Where(u => u.IsAlive && u.team == actor.team).ToList(); // 아군 고르기 (자신 포함)
            if (skill.hitsWholeRow) return PickTargets(actor, skill, null);
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team ? actor.tauntedBy : null;
            if (taunter != null) return new List<BattleUnit> { taunter };
            return skill.hitsLine ? enemies : TargetPool(actor, skill, enemies);
        }

        /// <summary>묶임 관련 대상 규칙 (묶인 적 먼저 · 아무나). 해당 없으면 null.</summary>
        private BattleUnit PickByBind(BattleUnit actor, TargetRule rule, List<BattleUnit> enemies)
        {
            if (rule == TargetRule.BoundFirst)
                return enemies.Where(u => u.bound).OrderBy(u => u.hp).ThenBy(u => u.slot).FirstOrDefault();
            if (rule == TargetRule.AnyRow)
                return enemies.OrderBy(u => u.bound || u.boundImmuneUntilRound >= Round ? 1 : 0).ThenByDescending(u => Attack(u)).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).FirstOrDefault();
            return null;
        }

        /// <summary>자동 모드였다면 노렸을 적 (수동 모드 키보드 커서의 처음 자리). 무작위를 쓰지 않는다.</summary>
        public BattleUnit AutoTarget(BattleUnit actor, ActiveSkillData skill)
        {
            if (actor == null || skill == null) return null;
            if (skill.targetsAlly) return AutoAlly(actor, skill);
            var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
            if (enemies.Count == 0) return null;
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team ? actor.tauntedBy : null;
            if (taunter != null && !skill.hitsWholeRow) return taunter;
            if (!skill.hitsLine && !skill.hitsWholeRow) enemies = TargetPool(actor, skill, enemies); // 닿는 적만
            enemies = WithoutShieldedBoss(enemies); // 산적두목: 부하부터
            if (skill.hitsLine) return PickTargets(actor, skill, enemies.OrderBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First()).FirstOrDefault();
            if (skill.hitsWholeRow) return PickTargets(actor, skill, null).FirstOrDefault();
            var rule = skill.targetRule;
            if (rule == TargetRule.HighestMaxHp) return enemies.OrderByDescending(u => u.maxHp).ThenBy(u => u.slot).First();
            var byBind = PickByBind(actor, rule, enemies);
            if (byBind != null) return byBind;
            if (rule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0)
                    return bound.OrderBy(u => u.row == Row.Front ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
            }
            if (rule == TargetRule.BrokenFirst)
            {
                var broken = enemies.Where(u => u.broken).ToList();
                if (broken.Count > 0) return broken.OrderBy(u => u.hp).ThenBy(u => u.slot).First();
            }
            if (rule == TargetRule.LowHpInfantryFirst)
            {
                var prey = LowHpInfantry(enemies);
                if (prey.Count > 0) return prey.OrderBy(u => u.HpRatio).ThenBy(u => u.slot).First();
            }
            var pool = PreferredPool(rule, enemies);
            if (rule == TargetRule.LowestHpFrontFirst) return pool.OrderBy(u => u.hp).ThenBy(u => u.slot).First();
            if (rule == TargetRule.HighestEvasionFrontFirst) return pool.OrderByDescending(u => u.data.stats.evasion).ThenBy(u => u.slot).First();
            return pool.OrderBy(u => u.marked ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
        }

        /// <summary>
        /// 자동 · 적이 먼저 볼 적들. 후열 우선 = 후열 (근접이면 앞이 뚫린 후열), 나머지 = 전열, 그 열이 비었으면 남은 적.
        /// (앞이 뚫렸다고 모두가 후열로 몰려가지는 않는다. 후열을 노리는 것은 산길 기습 · 우회 기습 같은 기술뿐)
        /// enemies는 이미 고를 수 있는 적만 남긴 것.
        /// </summary>
        private static List<BattleUnit> PreferredPool(TargetRule rule, List<BattleUnit> enemies)
        {
            Row first = rule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            return pool.Count > 0 ? pool : enemies;
        }

        // ─────────────────────────────────────────────────────
        // 자동 · 적: 배운 기술 중 가장 좋은 것 고르기
        // ─────────────────────────────────────────────────────

        private const float EnergyScore = 8f; // 기력 1의 값어치 (기대 점수, 100 = 그 적의 HP 전부)

        /// <summary>
        /// 자동 모드 아군 · 적이 쓸 기술과 대상: 배운 액티브 중 지금 열에서 쓸 수 있는 것마다
        /// 그 기술의 자동 대상에게 기대 점수(예상 피해 · 쓰러뜨림 · 버팀칸 · 기절/도발/표식 등)를 매겨 가장 높은 것.
        /// 쓸 수 있는 기술이 없으면 null.
        /// </summary>
        public ActiveSkillData ChooseSkill(BattleUnit u, bool firstStrike, out BattleUnit target)
        {
            target = null;
            ActiveSkillData best = null;
            float bestScore = float.MinValue;
            var usable = ManualSkills(u).Where(s => CanUseNow(u, s)).ToList();
            // 기술을 번갈아 쓰는 보스 (진응): 바로 앞에 쓴 기술은 뺀다
            if (u == GimmickBoss && Gimmick != null && Gimmick.alternateSkills && usable.Any(s => s != bossLastSkill)) usable.Remove(bossLastSkill);
            foreach (var s in usable)
            {
                var pick = AutoTarget(u, s);
                var hits = PickTargets(u, s, pick);
                if (hits.Count == 0) continue;
                float score = 0f;
                foreach (var t in hits) score += ScoreHit(u, s, t, firstStrike);
                if (u.UsesEnergy) score -= s.energyCost * EnergyScore; // 자동 전투 아군: 그 값을 할 때만 기력을 쓴다
                if (score > bestScore)
                {
                    bestScore = score;
                    best = s;
                    target = s.hitsWholeRow ? hits[0] : pick ?? hits[0];
                }
            }
            return best;
        }

        /// <summary>아군에게 쓰는 기술의 자동 대상: 도움이 가장 큰 아군 (같으면 HP 비율이 낮은 쪽).</summary>
        private BattleUnit AutoAlly(BattleUnit actor, ActiveSkillData s) =>
            units.Where(u => u.IsAlive && u.team == actor.team)
                 .OrderByDescending(u => ScoreAid(actor, s, u)).ThenBy(u => u.HpRatio).ThenBy(u => u.slot).FirstOrDefault();

        /// <summary>HP 비율이 가장 낮은 다친 아군 (자신 포함). 모두 가득이면 null.</summary>
        private BattleUnit MostHurtAlly(BattleUnit actor) =>
            units.Where(u => u.IsAlive && u.team == actor.team && u.hp < u.maxHp).OrderBy(u => u.HpRatio).ThenBy(u => u.slot).FirstOrDefault();

        /// <summary>회복의 기대 점수: 채워지는 HP 비율 (100 = 최대 HP 전부), 위험한 아군이면 더 높게.</summary>
        private float ScoreHeal(BattleUnit healer, BattleUnit t, int selfHpPercent)
        {
            if (t == null || selfHpPercent <= 0) return 0f;
            float heal = Mathf.Min(healer.maxHp * selfHpPercent / 100f * Land.HealFactor, t.maxHp - t.hp);
            return heal / Mathf.Max(1, t.maxHp) * 100f * (t.HpRatio < 0.4f ? 1.8f : 1f);
        }

        /// <summary>아군에게 쓰는 기술 (응급 처치)의 기대 점수.</summary>
        private float ScoreAid(BattleUnit u, ActiveSkillData s, BattleUnit t)
        {
            float score = ScoreHeal(u, t, s.healTargetBySelfHpPercent);
            if (s.allyNextAttackUp > t.attackUpPercent && t != u && !t.stunned && !t.broken) score += (s.allyNextAttackUp - t.attackUpPercent) / 100f * 30f * Attack(t) / Mathf.Max(1f, Attack(u)); // 센 아군일수록
            for (int i = 0; i < s.cleanseCount && i < t.debuffOrder.Count; i++)
                score += t.debuffOrder[i] == DebuffKind.Stun ? 30f : t.debuffOrder[i] == DebuffKind.Bind ? 15f : 8f;
            return score;
        }

        /// <summary>한 대상에 대한 기대 점수 (무작위 없이 대략). 100 = 그 적의 HP를 전부 깎는 정도.</summary>
        private float ScoreHit(BattleUnit u, ActiveSkillData s, BattleUnit t, bool firstStrike)
        {
            if (t == null || !t.IsAlive) return 0f;
            if (s.targetsAlly) return t.team == u.team ? ScoreAid(u, s, t) : 0f;
            if (t.team == u.team) return 0f;
            int accMul = s.accuracyMultiplier + (firstStrike ? s.firstStrikeAccuracyBonus : 0);
            float hitP = Mathf.Clamp(Mathf.Clamp((Accuracy(u) - EvasionAgainst(t, u)) * accMul / 100f + (t.marked ? MarkAccuracyBonus : 0), 0f, 100f) - AccuracyPenalty(u), 0f, 100f) / 100f; // 명중↓는 최종 명중률에서

            float pw = s.physicalPower + (firstStrike ? s.firstStrikePowerBonus : 0);
            if (s.powerWhenLowHpBonus > 0 && u.HpRatio <= 0.5f) pw *= 1f + s.powerWhenLowHpBonus / 100f;
            if (s.powerVsStatusBonus > 0 && t.HasStatus) pw *= 1f + s.powerVsStatusBonus / 100f;
            if (s.powerVsAttackedBonus > 0 && t.attackedThisRound) pw *= 1f + s.powerVsAttackedBonus / 100f;
            if (s.powerVsNotActedBonus > 0 && !t.actedThisRound) pw *= 1f + s.powerVsNotActedBonus / 100f;
            if (s.powerVsActedBonus > 0 && t.actedThisRound) pw *= 1f + s.powerVsActedBonus / 100f;
            pw *= NewPowerFactor(u, t, s, false);
            if (s.powerPerTeamGuard > 0)
            {
                int b = guardCount[(int)u.team] * s.powerPerTeamGuard;
                if (s.powerPerTeamGuardMax > 0) b = Mathf.Min(b, s.powerPerTeamGuardMax);
                pw *= 1f + b / 100f;
            }
            float def = Defense(t) * Mathf.Max(0f, 1f - s.defenseIgnorePercent / 100f);
            float dmg = Mathf.Max(1f, Attack(u) - def) * pw / 100f * Mathf.Max(1, s.hitCount) * ShieldFactor(u, t);
            if (s.vsClass != ClassType.None && t.HasClass(s.vsClass)) dmg *= s.vsClassDamageMultiplier;
            var dm = GetPassive(u, PassiveEffect.DamageMultiplier, PassiveTrigger.SelfAttacking);
            if (dm != null && t.HasClass(dm.targetClass)) dmg *= dm.damageMultiplier;
            if (t.broken) dmg *= 1f + BrokenDamagePercent / 100f;
            if (t.marked) dmg *= 1f + MarkDamagePercent / 100f;
            if (t.defending) dmg *= 1f - DefendDamageCutPercent / 100f;
            dmg *= FasterAttackerDamageFactor(t, u) * BoundDamageFactor(t, u);
            float extraCrit = Mathf.Clamp(u.sureCrit ? 100 : s.critBonus, 0, 100) / 100f; // 급소 저격 · 급소 베기: 치명타를 노리는 몫
            dmg *= 1f + extraCrit * (CritMultiplier - 1f);

            float score = hitP * Mathf.Min(dmg, t.hp) / Mathf.Max(1, t.maxHp) * 100f;
            // 쓰러뜨릴 수 있으면 크게 (+ 추가 행동 · 사기)
            if (dmg >= t.hp)
            {
                score += 60f * hitP;
                if (s.extraActionOnKill) score += 20f * hitP;
                if (s.moraleOnKill > 0) score += 10f * s.moraleOnKill * hitP;
            }
            // 버팀칸: 약점이면 깎임 (무너뜨리면 크게)
            if (!t.broken && !t.defending && t.data.IsWeakTo(u.data.weaponType))
            {
                int chip = s.heavyBreak ? 2 : 1;
                score += hitP * (chip >= t.breakSlots ? 40f : 10f * chip);
            }
            if (!t.broken && !t.defending) score += hitP * extraCrit * (t.breakSlots <= 1 ? 40f : 10f);
            // 바위 뒤로: 숨어 있지 않을 때 먼저, 이미 숨어 있으면 다른 기술
            if (s.evasionUpAfterAttack > 0) score += u.evasionUp > 0 ? -5f : 8f;
            if (s.moraleOnHit > 0) score += 8f * (s.moraleOnHit + (!u.hasActedInBattle ? s.firstActionMoraleBonus : 0)) * hitP;
            // 상태이상
            if (s.stunChance > 0 && !t.stunned && t.stunImmuneUntilRound < Round) score += 30f * StatusChance(t, s.stunChance, false) / 100f * hitP;
            if (s.taunt && t.tauntedBy != u) score += 15f * StatusChance(t, s.tauntChance, true) / 100f * hitP;
            if (s.markChance > 0 && !t.marked) score += 10f * StatusChance(t, s.markChance, false) / 100f * hitP;
            if (s.delayChance > 0 && !t.delayed && t.delayImmuneUntilRound < Round)
                score += (t.actedThisRound ? 6f : 12f) * StatusChance(t, s.delayChance, false) / 100f * hitP;
            if (CanBind(u, s, t)) score += 14f * BindChance(u, t, s) / 100f * hitP;
            if (s.extendBind && t.bound && t.boundExtra < BindTurns) score += 10f * hitP;
            if (s.accuracyDownOnHit > 0 && t.accuracyDown < s.accuracyDownOnHit) score += 5f * AccuracyDownChance(t, s) / 100f * hitP;
            if (s.speedDownOnHit > 0 && t.speedDownPercent < s.speedDownOnHit) score += 5f * hitP;
            if (s.attackDownOnHit > 0 && t.attackDownPercent < s.attackDownOnHit) score += 6f * hitP;
            if (s.extendDebuffChance > 0 && (t.HasStatus || t.marked || t.accuracyDown > 0 || t.defenseDownPercent > 0)) score += 5f * hitP;
            if (s.healLowestBySelfHpPercent > 0) score += ScoreHeal(u, MostHurtAlly(u), s.healLowestBySelfHpPercent);
            return score;
        }

        /// <summary>이 기술이 맞았을 때 그 적에게 디버프가 걸릴 실제 확률 (무너짐 100% · 특성 · 방금 풀려서 안 걸리는 것까지 반영, 12-25). 이미 걸려 있는 것은 뺀다.</summary>
        public List<(string label, int chance)> StatusChances(BattleUnit u, ActiveSkillData s, BattleUnit t)
        {
            var list = new List<(string label, int chance)>();
            if (u == null || s == null || t == null || !t.IsAlive || s.targetsAlly) return list;
            void Put(string label, int chance) => list.Add((label, Mathf.Clamp(chance, 0, 100)));
            if (s.stunChance > 0 && !t.stunned) Put("기절", t.stunImmuneUntilRound < Round ? StatusChance(t, s.stunChance, false) : 0);
            if (s.taunt) Put("도발", StatusChance(t, s.tauntChance, true));
            if (s.markChance > 0) Put("표식", StatusChance(t, s.markChance, false));
            if (s.bindChance > 0 && !t.bound) Put("묶임", CanBind(u, s, t) ? BindChance(u, t, s) : 0);
            if (s.delayChance > 0 && !t.delayed) Put("지연", t.delayImmuneUntilRound < Round ? StatusChance(t, s.delayChance, false) : 0);
            if (s.guardBreakChance > 0 && !t.guardBroken) Put("가드 불가", StatusChance(t, s.guardBreakChance, false));
            if (s.accuracyDownOnHit > 0) Put("명중↓", AccuracyDownChance(t, s));
            if (s.attackDownOnHit > 0) Put("공격↓", 100);
            if (s.speedDownOnHit > 0) Put("속도↓", 100);
            return list;
        }

        /// <summary>예상 피해 미리 보기 (GDD 18.2). 맞았을 때 기준, 치명 · 가드 · 확률 패시브는 빼고 계산한다.</summary>
        public struct AttackPreview
        {
            public int hitChance;   // 명중률 %
            public int damage;      // 맞았을 때 예상 피해 (여러 번 치는 기술은 합계)
            public int critChance;  // 치명 확률 %
            public int breakChip;   // 약점으로 깎일 버팀칸 (치명은 따로)
            public bool weakness;
            public bool canKill;    // 예상 피해로 쓰러뜨릴 수 있나
            public int baseDamage;  // 아래 가산 · 감산이 붙기 전 피해
            public List<DamageNote> notes; // 피해가 달라진 이유 (다 더하면 damage − baseDamage)
        }

        /// <summary>예상 피해가 달라진 이유 한 줄 ("가드 2회" +6).</summary>
        public struct DamageNote
        {
            public string label;
            public int amount;
        }

        public AttackPreview PreviewAttack(BattleUnit u, ActiveSkillData s, BattleUnit t)
        {
            var p = new AttackPreview();
            if (u == null || s == null || t == null || !t.IsAlive) return p;
            int accMul = s.accuracyMultiplier;
            p.hitChance = Mathf.RoundToInt(Mathf.Clamp(Mathf.Clamp((Accuracy(u) - EvasionAgainst(t, u)) * accMul / 100f + (t.marked ? MarkAccuracyBonus : 0), 0f, 100f) - AccuracyPenalty(u), 0f, 100f));
            // 기본 피해 (공격 − 방어) × 위력에서 시작해, 붙는 것마다 피해가 얼마나 달라지는지 적으면서 곱해 간다
            float atkFull = Attack(u), defFull = Defense(t);
            float atkUp = (1f + u.attackUpPercent / 100f) * (1f + u.rallyAttackPercent / 100f);
            float atkItem = 1f + u.itemAttackPercent / 100f;
            float atkDown = Mathf.Max(0f, 1f - u.attackDownPercent / 100f);
            float atkMorale = MoraleAttackFactor(u);
            float defDown = Mathf.Max(0f, 1f - t.defenseDownPercent / 100f);
            float defUp = 1f + t.defenseUpPercent / 100f;
            float atkLand = LandAttackFactor(u), defLand = LandDefenseFactor(t);
            float atkMul = atkUp * atkItem * atkDown * atkMorale * atkLand, defMul = defDown * defUp * defLand;
            float atk = atkMul > 0.001f ? atkFull / atkMul : atkFull;
            float def = defMul > 0.001f ? defFull / defMul : defFull;
            float mul = s.physicalPower / 100f;
            var notes = new List<DamageNote>();
            int Total() => s.physicalPower > 0 ? Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0f, atk - def) * mul)) * Mathf.Max(1, s.hitCount) : 0; // 피해 없는 기술 (함성 등) = 0
            int last = Total();
            void Note(string label)
            {
                int now = Total();
                if (now != last) notes.Add(new DamageNote { label = label, amount = now - last });
                last = now;
            }
            void Times(float factor, string label) { mul *= factor; Note(label); }
            p.baseDamage = last;

            if (atkMul > 0.001f)
            {
                atk *= atkUp; Note("공격↑");
                atk *= atkItem; Note(ItemInfo.Name(ItemKind.Wine, ClassType.None));
                atk *= atkDown; Note("공격↓");
                atk *= atkMorale; Note("낮은 사기");
                atk *= atkLand; Note(Land.traitName);
            }
            if (defMul > 0.001f)
            {
                def *= defDown; Note("적 방어↓");
                def *= defUp; Note("적 방어↑");
                def *= defLand; Note(Land.traitName);
            }
            atk = atkFull;
            def = defFull * Mathf.Max(0f, 1f - s.defenseIgnorePercent / 100f); Note("관통");

            if (s.powerWhenLowHpBonus > 0 && u.HpRatio <= 0.5f) Times(1f + s.powerWhenLowHpBonus / 100f, "내 HP 절반 이하");
            if (s.powerVsStatusBonus > 0 && t.HasStatus)
                Times(1f + s.powerVsStatusBonus / 100f, "적 디버프");
            if (s.powerVsAttackedBonus > 0 && t.attackedThisRound) Times(1f + s.powerVsAttackedBonus / 100f, "이미 공격받은 적");
            if (s.powerVsNotActedBonus > 0 && !t.actedThisRound) Times(1f + s.powerVsNotActedBonus / 100f, "아직 안 움직인 적");
            if (s.powerVsActedBonus > 0 && t.actedThisRound) Times(1f + s.powerVsActedBonus / 100f, "이미 움직인 적");
            NewPowerFactor(u, t, s, false, Times);
            if (s.powerPerTeamGuard > 0)
            {
                int n = guardCount[(int)u.team], b = n * s.powerPerTeamGuard;
                if (s.powerPerTeamGuardMax > 0) b = Mathf.Min(b, s.powerPerTeamGuardMax);
                Times(1f + b / 100f, $"가드 {n}회");
            }
            var cm = GetPassive(u, PassiveEffect.ConsumeMark);
            if (cm != null && t.marked) Times(1f + cm.value / 100f, cm.skillName);
            Times(ShieldFactor(u, t), IsRope ? RideGuardName : FollowerGuardName);
            if (s.vsClass != ClassType.None && t.HasClass(s.vsClass)) Times(s.vsClassDamageMultiplier, "병종 상성");
            Times(TraitDamageFactor(u, t), "특성");
            var bc = GetPassive(u, PassiveEffect.DamagePerBackClass);
            if (bc != null)
            {
                int n = units.Count(x => x.IsAlive && x.team == u.team && x.row == Row.Back && x.HasClass(bc.allyClass));
                int bonus = n * bc.value;
                if (bc.maxValue > 0) bonus = Mathf.Min(bonus, bc.maxValue);
                Times(1f + bonus / 100f, bc.skillName);
            }
            if (t.marked) Times(1f + MarkDamagePercent / 100f, "표식");
            if (t.broken) Times(1f + BrokenDamagePercent / 100f, "무너짐");
            if (t.defending && t.team != u.team) Times(1f - DefendDamageCutPercent / 100f, "적 방어 중");
            float faster = FasterAttackerDamageFactor(t, u);
            if (faster != 1f) Times(faster, GetPassive(t, PassiveEffect.EvasionVsSlower).skillName);
            Times(BoundDamageFactor(t, u), "묶임");
            p.damage = last;
            p.notes = notes;
            p.critChance = u.sureCrit ? 100 : Mathf.Clamp(Mathf.RoundToInt(CritRate(u)) + s.critBonus + CritVsBound(u, t), 0, 100);
            p.weakness = t.team != u.team && t.data.IsWeakTo(u.data.weaponType);
            p.breakChip = p.weakness && !t.broken && !t.defending ? (s.heavyBreak ? 2 : 1) : 0;
            p.canKill = p.hitChance > 0 && p.damage >= t.hp;
            return p;
        }

        /// <summary>이 적을 고르면 실제로 맞는 적들 (열 전체 · 가로줄 공격 미리 보기).</summary>
        public List<BattleUnit> PreviewTargets(BattleUnit actor, ActiveSkillData skill, BattleUnit chosen) =>
            PickTargets(actor, skill, chosen);

        private void DoActive(BattleUnit actor, bool firstStrike, ActiveSkillData chosenSkill = null, BattleUnit chosenTarget = null)
        {
            actor.actedThisRound = true;
            actor.guardUpChance = 0; // 방패 세우기는 다음 행동까지
            actor.defending = false; // [방어]는 다음 행동까지
            if (actor.delayed) { actor.delayed = false; actor.delayImmuneUntilRound = Round + 1; } // 지연은 밀린 차례가 오면 풀림
            bool attacked = DoActiveInner(actor, firstStrike, false, chosenSkill, chosenTarget);
            actor.hasActedInBattle = true;
            // 능력치 ↑↓는 이 유닛의 행동 StatTurns번 (표식도), 묶임 등은 1번이 끝나면 풀린다 (물고 늘어지기로 연장되면 1번 더)
            TickStats(actor);
            ClearBindAfterAction(actor);
            if (actor.markExtra > 0) actor.markExtra--; else actor.ClearMark();
            actor.guardBroken = false;
            actor.SyncDebuffs();
            // 베고 막기 (기술): 공격한 뒤 다음 행동까지 방어 상승 (빗나가도)
            if (actor.pendingDefenseUp > 0 && actor.IsAlive && !IsOver)
            {
                SetStat(ref actor.defenseUpPercent, ref actor.defenseUpExtra, actor.pendingDefenseUp);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "방어↑",
                    message = $"   {actor.Name} 방어 +{actor.pendingDefenseUp}% (행동 {StatTurns}번 동안)" });
            }
            actor.pendingDefenseUp = 0;
            // 바위 뒤로 (기술): 공격한 뒤 다음 행동까지 회피 상승
            if (actor.pendingEvasionUp > 0 && actor.IsAlive && !IsOver)
            {
                SetStat(ref actor.evasionUp, ref actor.evasionUpExtra, actor.pendingEvasionUp);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "회피↑",
                    message = $"   {actor.Name} 회피 +{actor.pendingEvasionUp} (행동 {StatTurns}번 동안)" });
            }
            actor.pendingEvasionUp = 0;
            // 추격 본능: 자신의 행동으로 적을 묶었으면 행동이 끝난 뒤 속도 상승
            if (actor.pendingSpeedUp > 0 && actor.IsAlive && !IsOver) SetStat(ref actor.speedUpPercent, ref actor.speedUpExtra, actor.pendingSpeedUp);
            actor.pendingSpeedUp = 0;
            // 치고 빠지기: 공격한 뒤 다음 행동까지 회피 상승
            var hr = GetPassive(actor, PassiveEffect.EvasionUpAfterAttack);
            if (attacked && hr != null && actor.IsAlive && !IsOver)
            {
                SetStat(ref actor.evasionUp, ref actor.evasionUpExtra, hr.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = hr.skillName,
                    message = $"   [{hr.skillName}] {actor.Name} 회피 +{hr.value} (행동 {StatTurns}번 동안)" });
            }
        }

        /// <param name="chosenSkill">수동 모드에서 고른 스킬 (null = 장착 스킬)</param>
        /// <param name="chosenTarget">수동 모드에서 고른 대상 (null = 규칙대로)</param>
        private bool DoActiveInner(BattleUnit actor, bool firstStrike, bool isExtra = false,
            ActiveSkillData chosenSkill = null, BattleUnit chosenTarget = null)
        {
            if (actor.tauntedBy != null && !actor.tauntedBy.IsAlive) actor.tauntedBy = null;
            // 무너짐: 이번 행동이 취소되고 일어난다 (기절도 같이 풀린다 — 한 번 쉬는 것으로 둘 다 끝)
            // 불굴 (패시브): 무너져도 한 번은 행동이 취소되지 않고, 그 자리에서 일어나 그대로 행동한다
            if (actor.broken && !actor.actWhileBrokenUsed)
            {
                var ab = GetPassive(actor, PassiveEffect.ActWhileBroken, null, true);
                if (ab != null)
                {
                    actor.actWhileBrokenUsed = true;
                    actor.broken = false;
                    actor.breakSlots = actor.breakMax;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = ab.skillName,
                        message = $"   [{ab.skillName}] {actor.Name} 무너졌지만 쓰러지지 않고 그대로 행동한다!" });
                    Add(new BattleEvent { type = BattleEventType.Stagger, actor = actor, breakAfter = actor.breakSlots,
                        message = $"   {actor.Name} 다시 일어남 (버팀칸 {actor.breakMax})" });
                }
            }
            if (actor.broken)
            {
                if (actor.stunned)
                {
                    actor.stunned = false;
                    actor.stunExtra = 0;
                    actor.stunImmuneUntilRound = Round + 1;
                }
                // 행동은 취소되지만 무너짐은 그 라운드가 끝날 때까지 이어진다 (12-24, EndRound에서 일어남)
                actor.brokenTurnLost = true;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "행동 불가",
                    message = $"{actor.Name}: 무너져서 행동하지 못함" });
                return false;
            }
            // 기절: 이번 행동을 건너뛰고 풀린다 (풀린 뒤 다음 라운드까지는 다시 안 걸림)
            if (actor.stunned)
            {
                if (actor.stunExtra > 0) actor.stunExtra--; // 물고 늘어지기로 연장: 한 번 더 기절
                else
                {
                    actor.stunned = false;
                    actor.stunImmuneUntilRound = Round + 1;
                }
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "기절",
                    message = $"{actor.Name}: 기절해서 행동하지 못함" });
                if (actor == GimmickBoss && MobRound(Round))
                {
                    Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Cancel, actor = actor, label = Gimmick.gimmickName, line = Gimmick.cancelLine,
                        message = $"◆ [보스 기믹 취소] {actor.Name}이(가) 기절해서 마지막 한 방을 못 쳤다!" });
                    EndGimmickCycle();
                }
                return false;
            }
            // 몰매 (산적두목): 예고한 다음 라운드의 부하 차례 → 평소 행동 대신 몰매 표적인 아군을 때린다
            if (actor != GimmickBoss && IsMob && actor.team == GimmickBoss.team && MobRound(Round))
            {
                DoMobHit(actor);
                return true;
            }
            // 보스 기믹 (GDD 14.5): 예고한 다음 라운드의 보스 차례 → 평소 기술 대신 발동
            if (actor == GimmickBoss && GimmickWarned && Round >= gimmickFireRound)
            {
                actor.plannedSkill = null;
                actor.plannedTarget = null;
                FireGimmick(actor);
                return true;
            }
            bool manual = chosenSkill != null;
            // 자동 · 적: 라운드 전에 정해 둔 기술 · 대상 (적), 아니면 지금 배운 기술 중 가장 좋은 것
            ActiveSkillData skill;
            BattleUnit planned = null;
            if (manual) skill = chosenSkill;
            else
            {
                var ps = !isExtra ? actor.plannedSkill : null;
                var pt = ps != null && PlanStands(actor)
                    && (actor.plannedTarget.team == actor.team) == ps.targetsAlly ? actor.plannedTarget : null;
                if (ps != null && CanUseNow(actor, ps) && (ps.hitsWholeRow || pt != null)) { skill = ps; planned = pt; }
                else skill = ChooseSkill(actor, firstStrike, out planned) ?? actor.active;
            }
            actor.plannedSkill = null;
            if (skill == null)
            {
                Add(new BattleEvent { type = BattleEventType.Skip, actor = actor, message = $"{actor.Name}: 액티브 스킬 없음 — 대기" });
                return false;
            }
            if (!RowUtil.CanUse(skill.usableRow, actor.row))
            {
                Add(new BattleEvent { type = BattleEventType.Skip, actor = actor,
                    message = $"{actor.Name}: {skill.skillName}은(는) {RowUtil.ToKorean(actor.row)}에서 쓸 수 없음 — 대기" });
                return false;
            }

            if (actor == GimmickBoss) bossLastSkill = skill;

            // 정해 둔 대상을 노린다 (도발이 먼저)
            actor.plannedTarget = null;
            var targets = PickTargets(actor, skill, manual ? chosenTarget : planned);
            if (actor.tauntExtra > 0) actor.tauntExtra--; // 물고 늘어지기로 연장된 도발은 한 번 더
            else actor.tauntedBy = null; // 도발은 이 행동 1번으로 풀린다
            if (targets.Count == 0) return false;
            PayEnergy(actor, skill);
            if (skill.targetsAlly)
            {
                DoAid(actor, skill, targets[0]);
                return false; // 공격이 아니므로 '공격한 뒤' 패시브는 발동하지 않음
            }
            int enemiesBefore = units.Count(u => u.IsAlive && u.team != actor.team);
            int brokenBefore = units.Count(u => u.IsAlive && u.team != actor.team && u.broken);
            int targetsHit = 0;
            BattleUnit linkTarget = null; // 전열 아군이 맞히면 이어 쏘는 효과 (낙봉파의 활)의 대상 (처음 맞힌 적)
            BattleUnit critTarget = null; // 치명타를 맞은 적 (의용궁병 연계 사격)

            int power = skill.physicalPower + (firstStrike ? skill.firstStrikePowerBonus : 0);
            if (skill.powerWhenLowHpBonus > 0 && actor.HpRatio <= 0.5f)
            {
                power = Mathf.RoundToInt(power * (1f + skill.powerWhenLowHpBonus / 100f));
                Info($"   [{skill.skillName}] HP 절반 이하 → 위력 +{skill.powerWhenLowHpBonus}%");
            }
            int acc   = skill.accuracyMultiplier + (firstStrike ? skill.firstStrikeAccuracyBonus : 0);
            string fs = firstStrike ? " (선공)" : "";

            foreach (var target in targets)
            {
                if (!actor.IsAlive || actor.broken) break; // 공격하는 도중 반격에 무너지면 남은 공격은 취소 (12-24)
                if (!target.IsAlive) continue;

                int hits = Mathf.Max(1, skill.hitCount);
                for (int h = 0; h < hits; h++)
                {
                    if (!actor.IsAlive || actor.broken || !target.IsAlive) break;
                    string n = hits > 1 ? $" {h + 1}타" : "";
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target, label = skill.skillName,
                        message = $"{actor.Name}{fs} → {skill.skillName}{n} → {target.Name}" });
                    if (ResolveAttack(actor, target, power, acc, skill, false))
                    {
                        if (h == 0) targetsHit++;
                        if (linkTarget == null || !linkTarget.IsAlive) linkTarget = target;
                        if (lastHitCrit && (critTarget == null || !critTarget.IsAlive)) critTarget = target;
                    }
                    if (IsOver || CheckWipe()) return true;
                }

                // 특정 클래스 상대로 추가 공격
                if (skill.vsClassExtraHitChance > 0 && skill.vsClass != ClassType.None && actor.IsAlive && !actor.broken && target.IsAlive
                    && target.HasClass(skill.vsClass) && Roll(skill.vsClassExtraHitChance))
                {
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target, label = "추가 공격",
                        message = $"{actor.Name} → 추가 공격! → {target.Name}" });
                    ResolveAttack(actor, target, power, acc, skill, false);
                    if (IsOver || CheckWipe()) return true;
                }
            }

            // 사격 신호: 이 클래스의 (다른) 아군이 같은 대상을 한 번씩 따라 공격 (연쇄 없음)
            if (skill.followUpClass != ClassType.None && actor.IsAlive && !actor.broken && !IsOver)
            {
                var ft = targets.FirstOrDefault(t => t.IsAlive);
                if (ft != null)
                    foreach (var f in units.Where(x => x != actor && x.IsAlive && x.team == actor.team && x.HasClass(skill.followUpClass) && !x.broken && !x.stunned).ToList())
                    {
                        if (!ft.IsAlive || IsOver) break;
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = f, target = ft, isCounter = true, label = skill.skillName,
                            message = $"   [{skill.skillName}] {f.Name} → {ft.Name} 따라 쏨" });
                        Add(new BattleEvent { type = BattleEventType.Act, actor = f, target = ft, isCounter = true });
                        ResolveAttack(f, ft, skill.followUpPower, 100, null, true);
                        if (IsOver || CheckWipe()) return true;
                    }
            }
            // 이어 쏘기: 전열 아군이 치명타를 맞힌 적 (의용궁병 연계 사격) · 맞힌 적 (낙봉파의 활)을 쏜다 (행동 1번에 궁수마다 한 발, 연쇄 없음)
            foreach (var (shotTarget, when) in new[] { (critTarget, PassiveTrigger.FrontAllyCrit), (linkTarget, PassiveTrigger.FrontAllyHit) })
            {
                if (shotTarget == null || !shotTarget.IsAlive || actor.row != Row.Front) continue;
                bool wasBroken = shotTarget.broken;
                FollowUpShots(actor, shotTarget, when);
                if (IsOver || CheckWipe()) return true;
                // 궁수가 쓰러뜨리거나 무너뜨린 것은 actor의 '한 번 더 행동' 조건에 넣지 않는다
                if (!shotTarget.IsAlive) { enemiesBefore--; if (wasBroken) brokenBefore--; }
                else if (!wasBroken && shotTarget.broken) brokenBefore++;
            }
            // 대열 정비 · 방책 지시: 같은 열 (다른) 아군 가드 확률 상승 (그 아군의 다음 행동까지)
            if (skill.rowGuardUpChance > 0 && actor.IsAlive)
            {
                foreach (var a in units.Where(x => x != actor && x.IsAlive && x.team == actor.team && x.row == actor.row))
                    a.guardUpChance = Mathf.Max(a.guardUpChance, skill.rowGuardUpChance);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "가드↑",
                    message = $"   [{skill.skillName}] 같은 열 아군 가드 확률 +{skill.rowGuardUpChance}%p (각자 다음 행동까지)" });
            }
            if (skill.evasionUpAfterAttack > 0) actor.pendingEvasionUp = skill.evasionUpAfterAttack;
            if (skill.defenseUpAfterAttack > 0) actor.pendingDefenseUp = skill.defenseUpAfterAttack;
            // 독려 (유순): HP 비율이 가장 낮은 (다른) 아군 회복 + 그 아군의 다음 행동까지 회피 상승
            if ((skill.healLowestAllyPercent > 0 || skill.allyEvasionUp > 0) && actor.IsAlive && !IsOver)
            {
                var ally = units.Where(x => x != actor && x.IsAlive && x.team == actor.team).OrderBy(x => x.HpRatio).FirstOrDefault();
                if (ally != null)
                {
                    if (skill.healLowestAllyPercent > 0) Heal(actor, ally, ally.maxHp * skill.healLowestAllyPercent / 100f, skill.skillName);
                    if (skill.allyEvasionUp > 0)
                    {
                        SetStat(ref ally.evasionUp, ref ally.evasionUpExtra, skill.allyEvasionUp);
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = ally, label = "회피↑",
                            message = $"   [{skill.skillName}] {ally.Name} 회피 +{skill.allyEvasionUp} (행동 {StatTurns}번 동안)" });
                    }
                }
            }

            // 치유의 일격 (의무병): 공격한 뒤 (빗나가도) HP 비율이 가장 낮은 아군 회복, 회복량은 내 최대 HP 기준
            if (skill.healLowestBySelfHpPercent > 0 && actor.IsAlive && !IsOver)
                HealBySelfHp(actor, MostHurtAlly(actor), skill.healLowestBySelfHpPercent, skill.skillName, true);

            // 광폭: 쌓인 공격 상승은 자신의 공격이 끝나면 원래대로
            var rage = actor.passives.FirstOrDefault(p => p != null && p.effect == PassiveEffect.AttackUpWhenHit);
            if (actor.attackUpPercent > 0 && actor.IsAlive)
            {
                actor.attackUpPercent = 0;
                Info($"   [{(rage != null ? rage.skillName : "공격 상승")}] {actor.Name}의 공격 상승이 원래대로 돌아왔다");
            }
            // 도끼 회전: 맞힌 적 1명마다 공격 상승이 쌓인다 (광폭과 같은 칸, 다음 공격 뒤 풀림)
            if (skill.attackUpPerTargetHit > 0 && targetsHit > 0 && actor.IsAlive)
            {
                int max = rage != null && rage.maxValue > 0 ? rage.maxValue : 50;
                actor.attackUpPercent = Mathf.Min(max, actor.attackUpPercent + targetsHit * skill.attackUpPerTargetHit);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = skill.skillName,
                    message = $"   [{skill.skillName}] {targetsHit}명 맞힘 → {actor.Name} 공격 +{actor.attackUpPercent}% (다음 공격까지)" });
            }
            // 방패 세우기: 다음 행동까지 내 가드 확률 상승
            if (skill.selfGuardUpChance > 0 && actor.IsAlive)
            {
                actor.guardUpChance = skill.selfGuardUpChance;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "가드↑",
                    message = $"   [{skill.skillName}] {actor.Name} 가드 확률 +{skill.selfGuardUpChance}%p (다음 행동까지)" });
            }
            // 내려찍기: 이 행동으로 적을 쓰러뜨리면 바로 한 번 더 (연속으로는 1번만)
            int enemiesAfter = units.Count(u => u.IsAlive && u.team != actor.team);
            // 질풍 연격 (패시브): 적을 쓰러뜨리거나 무너뜨리면 한 번 더 (라운드당 1번)
            var xa = GetPassive(actor, PassiveEffect.ExtraActionOnKillOrBreak);
            int brokenAfter = units.Count(u => u.IsAlive && u.team != actor.team && u.broken);
            if (xa != null && !isExtra && actor.extraActionRound != Round && enemiesAfter > 0 && actor.IsAlive && !IsOver
                && (enemiesAfter < enemiesBefore || brokenAfter > brokenBefore)
                && !(skill.extraActionOnKill && enemiesAfter < enemiesBefore))
            {
                actor.extraActionRound = Round;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = xa.skillName, newAction = true,
                    message = $"   [{xa.skillName}] {actor.Name}이(가) 한 번 더 움직인다!" });
                if (manual) PendingExtraActor = actor;
                else DoActiveInner(actor, false, true);
                return true;
            }
            if (skill.extraActionOnKill && !isExtra && enemiesAfter < enemiesBefore && enemiesAfter > 0 && actor.IsAlive && !actor.broken && !IsOver)
            {
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "추가 행동", newAction = true,
                    message = $"   [{skill.skillName}] 적을 쓰러뜨려 {actor.Name}이(가) 한 번 더 움직인다!" });
                // 수동 모드: 플레이어가 다시 고른다 (화면이 ActExtra로 이어서)
                if (manual) PendingExtraActor = actor;
                else DoActiveInner(actor, false, true);
            }
            return true;
        }

        /// <summary>전열 아군 (striker)이 맞히거나 치명타를 낸 적을, 그런 패시브가 있는 다른 아군이 한 발씩 이어 쏜다.</summary>
        private void FollowUpShots(BattleUnit striker, BattleUnit target, PassiveTrigger when)
        {
            foreach (var h in units.Where(x => x != striker && x.IsAlive && x.team == striker.team && !x.broken && !x.stunned).ToList())
            {
                var lp = GetPassive(h, PassiveEffect.Counter, when);
                if (lp == null || !CanReach(h, null, target) || !TryPassive(h, lp)) continue;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = target, isCounter = true, label = lp.skillName,
                    message = $"   [{lp.skillName}] {h.Name} → {target.Name} 이어 쏨" });
                Add(new BattleEvent { type = BattleEventType.Act, actor = h, target = target, isCounter = true });
                ResolveAttack(h, target, lp.counterPower, lp.counterAccuracyMultiplier, null, true);
                if (IsOver || CheckWipe() || !target.IsAlive) return;
            }
        }

        // ─────────────────────────────────────────────────────
        // 공격 처리
        // ─────────────────────────────────────────────────────

        /// <summary>마지막으로 끝난 공격 (ResolveAttack)이 치명타로 맞았나. 그 안에서 벌어진 반격이 아니라 그 공격 자체.</summary>
        private bool lastHitCrit;

        /// <returns>맞혔으면 true (빗나가면 false)</returns>
        private bool ResolveAttack(BattleUnit attacker, BattleUnit target, int power, int accMultiplier, ActiveSkillData skill, bool isCounter)
        {
            // 이번 라운드에 마지막으로 노린 적 (농성 반격처럼 스스로 대상을 고르는 효과가 먼저 쓴다, 12-22)
            if (!isCounter && target != null && target.team != attacker.team) { attacker.lastAttackTarget = target; attacker.lastAttackRound = Round; }
            // 몸놀림: 피한 뒤 다음 공격 1번이 강해진다 (빗나가도 쓴 것으로 본다)
            bool agile = attacker.agileReady;
            attacker.agileReady = false;

            // 대신 맞기 (같은 열 아군이 막아선다)
            int coverReduction = 0;
            bool reversed = false;
            if (!isCounter)
            {
                // 부하 방패: 공격받는 유닛이 같은 열 부하를 대신 내세운다
                var rc = GetPassive(target, PassiveEffect.ReverseCover);
                if (rc != null && TryPassive(target, rc))
                {
                    var minion = units.Where(u => u != target && u.IsAlive && u.team == target.team && u.row == target.row && !u.IsLeader)
                                      .OrderBy(u => rng.Next()).FirstOrDefault();
                    if (minion != null)
                    {
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = minion, label = rc.skillName, coverBy = minion, coverFor = target,
                            message = $"   [{rc.skillName}] {target.Name}이(가) {minion.Name}을(를) 앞세운다" });
                        target = minion;
                        reversed = true;
                    }
                }
            }
            if (!isCounter && !reversed)
            {
                var cover = FindCover(target, out var cp);
                if (cover != null)
                {
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = cover, target = target, label = cp.skillName, coverBy = cover, coverFor = target,
                        message = $"   [{cp.skillName}] {cover.Name}이(가) {target.Name} 대신 공격을 받는다" });
                    target = cover;
                    coverReduction = cp.guardReduction;
                }
            }

            // 명중
            float evasion = EvasionAgainst(target, attacker);
            int hitChance = Mathf.RoundToInt((Accuracy(attacker) - evasion) * (accMultiplier / 100f));
            if (target.marked) hitChance += MarkAccuracyBonus; // 표식: 명중률 +20%p
            hitChance = Mathf.Clamp(hitChance, 0, 100);
            hitChance = Mathf.Clamp(hitChance - AccuracyPenalty(attacker), 0, 100); // 명중↓: 100%로 자른 뒤 최종 명중률에서 %p로 깎음
            // 몰려 베기: 이번 라운드에 이미 공격받은 적인가 (이 공격 전에)
            bool wasAttacked = target.attackedThisRound;
            target.attackedThisRound = true;
            if (!Roll(hitChance))
            {
                Add(new BattleEvent { type = BattleEventType.Miss, actor = attacker, target = target, isCounter = isCounter,
                    message = $"   빗나감! (명중률 {hitChance}%)" });
                if (target.IsAlive && target.HasTrait(TraitId.Agile) && !target.agileReady)
                {
                    target.agileReady = true;
                    Info($"   [몸놀림] {target.Name} 다음 공격 +{TraitTable.AgileNextAtk}%");
                }
                // 광폭 (OnAttacked)은 맞았을 때만: 빗나가면 화를 돋우지 않는다 (12-22)
                EvadeCounter(attacker, target, isCounter);
                OnEvaded(attacker, target, isCounter);
                WeaponCounter(attacker, target, isCounter);
                TriggerAllyCounters(attacker, target, isCounter, false);
                return false;
            }

            // 공격력 (조홍: 다른 기병 수만큼)
            float atk = Attack(attacker);
            if (agile) atk *= 1f + TraitTable.AgileNextAtk / 100f;
            var ap = GetPassive(attacker, PassiveEffect.AttackPerAlly, PassiveTrigger.SelfAttacking);
            if (ap != null)
            {
                int n = units.Count(u => u != attacker && u.team == attacker.team && u.IsAlive && u.HasClass(ap.allyClass));
                if (n > 0 && TryPassive(attacker, ap))
                {
                    atk *= 1f + n * ap.value / 100f;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, label = ap.skillName,
                        message = $"   [{ap.skillName}] 아군 {n}기 → 공격 +{n * ap.value}%" });
                }
            }
            float def = Defense(target);
            // 관통: 방어 % 무시 (100% = 갑옷 조각 연출, 12-24)
            bool armorPierced = skill != null && skill.defenseIgnorePercent >= 100 && def > 0f;
            if (skill != null && skill.defenseIgnorePercent > 0) def *= Mathf.Max(0f, 1f - skill.defenseIgnorePercent / 100f);

            float pw = power;
            // 약점 사격: 디버프가 하나라도 걸린 적 (무너짐 포함)이면 위력 상승 (12-25)
            if (skill != null && skill.powerVsStatusBonus > 0 && target.HasStatus)
            {
                pw *= 1f + skill.powerVsStatusBonus / 100f;
                Info($"   [{skill.skillName}] 디버프 걸린 적 → 위력 +{skill.powerVsStatusBonus}%");
            }
            // 몰려 베기: 이번 라운드에 이미 공격받은 적이면 위력 상승
            if (skill != null && skill.powerVsAttackedBonus > 0 && wasAttacked)
            {
                pw *= 1f + skill.powerVsAttackedBonus / 100f;
                Info($"   [{skill.skillName}] 이미 공격받은 적 → 위력 +{skill.powerVsAttackedBonus}%");
            }
            // 표식 터뜨리기: 표식 걸린 적이면 위력 상승, 대신 표식이 풀린다
            var cm = GetPassive(attacker, PassiveEffect.ConsumeMark);
            bool consumeMark = false;
            if (cm != null && target.marked && target.team != attacker.team)
            {
                pw *= 1f + cm.value / 100f;
                consumeMark = true;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, target = target, label = cm.skillName,
                    message = $"   [{cm.skillName}] 표식을 터뜨려 위력 +{cm.value}%" });
            }
            // 선수 찌르기: 아직 움직이지 않은 적이면 위력 상승
            if (skill != null && !isCounter) pw *= NewPowerFactor(attacker, target, skill, true);
            if (skill != null && skill.powerVsNotActedBonus > 0 && !target.actedThisRound)
            {
                pw *= 1f + skill.powerVsNotActedBonus / 100f;
                Info($"   [{skill.skillName}] 아직 움직이지 않은 적 → 위력 +{skill.powerVsNotActedBonus}%");
            }
            // 지연 베기: 이미 행동한 적이면 위력 상승
            if (skill != null && skill.powerVsActedBonus > 0 && target.actedThisRound)
            {
                pw *= 1f + skill.powerVsActedBonus / 100f;
                Info($"   [{skill.skillName}] 이미 움직인 적 → 위력 +{skill.powerVsActedBonus}%");
            }
            // 조운: 적 HP가 많이 남아 있을수록 위력 상승
            var ph = GetPassive(attacker, PassiveEffect.PowerByTargetHp);
            if (ph != null && TryPassive(attacker, ph))
            {
                float bonus = ph.value * target.HpRatio;
                pw *= 1f + bonus / 100f;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, label = ph.skillName,
                    message = $"   [{ph.skillName}] 위력 +{Mathf.RoundToInt(bonus)}%" });
            }

            // 가맹관 역습: 이번 전투에서 아군이 가드한 횟수만큼 위력 상승
            if (skill != null && skill.powerPerTeamGuard > 0)
            {
                int n = guardCount[(int)attacker.team];
                int bonus = n * skill.powerPerTeamGuard;
                if (skill.powerPerTeamGuardMax > 0) bonus = Mathf.Min(bonus, skill.powerPerTeamGuardMax);
                if (bonus > 0)
                {
                    pw *= 1f + bonus / 100f;
                    Info($"   [{skill.skillName}] 아군 가드 {n}번 → 위력 +{bonus}%");
                }
            }

            float dmg = Mathf.Max(0f, atk - def) * (pw / 100f);
            float shield = ShieldFactor(attacker, target); // 몰매: 부하가 살아 있으면 보스가 받는 피해 −
            dmg *= shield;

            // 패시브: 특정 클래스 대상 피해 배율
            var dm = GetPassive(attacker, PassiveEffect.DamageMultiplier, PassiveTrigger.SelfAttacking);
            if (dm != null && target.HasClass(dm.targetClass) && TryPassive(attacker, dm))
            {
                dmg *= dm.damageMultiplier;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, target = target, label = dm.skillName,
                    message = $"   [{dm.skillName}] 피해 ×{dm.damageMultiplier}" });
            }
            // 액티브: 특정 클래스 대상 피해 배율
            if (skill != null && skill.vsClass != ClassType.None && target.HasClass(skill.vsClass)
                && !Mathf.Approximately(skill.vsClassDamageMultiplier, 1f))
                dmg *= skill.vsClassDamageMultiplier;
            // 특성: 기병 · 보병 · 거인 사냥꾼
            dmg *= TraitDamageFactor(attacker, target);
            // 궁수 무리: 후열의 궁병 계열 아군(자신 포함) 1명마다 피해 +
            var bc = GetPassive(attacker, PassiveEffect.DamagePerBackClass);
            if (bc != null)
            {
                int n = units.Count(u => u.IsAlive && u.team == attacker.team && u.row == Row.Back && u.HasClass(bc.allyClass));
                int bonus = n * bc.value;
                if (bc.maxValue > 0) bonus = Mathf.Min(bonus, bc.maxValue);
                if (bonus > 0) dmg *= 1f + bonus / 100f;
            }
            // 표식: 받는 피해 +10%, 몰매 (리더 효과): 표식 걸린 동안 맞을 때마다 피해 + 쌓임
            if (target.marked)
            {
                dmg *= 1f + MarkDamagePercent / 100f;
                var mf = LeaderEffect(attacker.team, LeaderEffectType.MarkFocus);
                if (mf != null)
                {
                    int bonus = target.markHits * mf.percent;
                    if (mf.maxPercent > 0) bonus = Mathf.Min(bonus, mf.maxPercent);
                    if (bonus > 0)
                    {
                        dmg *= 1f + bonus / 100f;
                        Info($"   [{mf.effectName}] {target.Name} 몰매 {target.markHits}번째 → 피해 +{bonus}%");
                    }
                    target.markHits++;
                }
            }

            // 무너짐: 받는 피해 +50% (이 공격으로 무너지는 경우는 다음 공격부터)
            bool wasBroken = target.broken;
            if (wasBroken) dmg *= 1f + BrokenDamagePercent / 100f;
            // [방어] (12-21): 다음 행동까지 받는 피해 −50%
            if (target.defending && target.team != attacker.team) dmg *= 1f - DefendDamageCutPercent / 100f;
            // 잔상의 단점 (12-22)
            float faster = FasterAttackerDamageFactor(target, attacker);
            if (faster > 1f)
            {
                dmg *= faster;
                Info($"   [{GetPassive(target, PassiveEffect.EvasionVsSlower).skillName}] 나보다 속도가 높은 적 → {target.Name} 받는 피해 +{Mathf.RoundToInt((faster - 1f) * 100f)}%");
            }

            // 묶임: 사냥 대형 · 기선 제압
            float bf = BoundDamageFactor(target, attacker);
            if (!Mathf.Approximately(bf, 1f))
            {
                dmg *= bf;
                Info($"   [묶임] {target.Name} 받는 피해 {(bf > 1f ? "+" : "−")}{Mathf.RoundToInt(Mathf.Abs(bf - 1f) * 100f)}%");
            }

            // 치명타 (조홍 리더 효과: 정해진 라운드 동안 확정)
            int critChance = Mathf.RoundToInt(CritRate(attacker)) + (skill != null && !isCounter ? skill.critBonus : 0) + CritVsBound(attacker, target);
            var ce = LeaderEffect(attacker.team, LeaderEffectType.ClassCritVsClass);
            if (ce != null && Round >= ce.fromRound && Round <= ce.toRound && attacker.HasClass(ce.allyClass) && target.HasClass(ce.targetClass))
                critChance += ce.percent; // (예전 조홍 기병 돌파) 치명 +%p
            var mc = LeaderEffect(attacker.team, LeaderEffectType.MarkedCritForClass);
            if (mc != null && target.marked && target.team != attacker.team && attacker.HasClass(mc.allyClass))
                critChance += mc.percent; // 조홍 돌격 신호: 표식 걸린 적을 기병이 치면 치명 +%p
            // 앞에서 준비해 둔 것을 터뜨리는 한 방인가 (화면이 크게 보여준다, 계산에는 안 쓴다)
            bool payoff = !isCounter && target.team != attacker.team && (attacker.sureCrit || consumeMark
                || (skill != null && ((skill.powerVsBrokenBonus > 0 && wasBroken) || (skill.powerVsBoundBonus > 0 && target.bound)
                    || (skill.powerVsLastBreakSlot > 0 && !wasBroken && target.breakSlots == 1))));
            if (attacker.sureCrit) critChance = 100; // 받아 흘리기: 회피한 뒤 다음에 맞히는 공격은 반드시 치명타
            attacker.sureCrit = false;
            bool crit = Roll(Mathf.Clamp(critChance, 0, 100));
            if (crit) dmg *= CritMultiplier;

            // 가드
            bool guarded = false, pierced = false;
            var tp = GetPassive(target, PassiveEffect.Guard, PassiveTrigger.SelfAttacked);
            if (tp != null && tp.requireHpAboveHalf && target.HpRatio < 0.5f) tp = null; // 텃세: HP 절반 이상일 때만
            bool unguardable = (skill != null && skill.unguardable && !isCounter) || target.guardBroken; // 가드 파괴에 맞은 적은 가드 못 함
            bool fortress = FortressOn(target) && target.team != attacker.team; // 엄안 기믹 뒤: 반드시 가드
            int extraGuard = target.guardUpChance + (target.PassivesOff ? 0 : GearGuard(target));
            bool tempGuard = tp == null && extraGuard > 0; // 가드 패시브가 없어도 방패 세우기 · 대열 정비 · 방패 (아이템)로 가드
            int guardRoll = fortress ? 100 : tp != null ? GuardChance(target, tp) : extraGuard;
            if ((tp != null || fortress || tempGuard) && target.IsAlive && !unguardable && Roll(Mathf.Clamp(guardRoll, 0, 100)))
            {
                guarded = true;
                var gp = GetPassive(attacker, PassiveEffect.GuardPierce);
                pierced = gp != null;
                if (!pierced)
                {
                    float before = dmg;
                    int reduction = (tp != null ? tp.guardReduction : 50) + (target.HasTrait(TraitId.IronWall) ? TraitTable.IronWallGuard : 0); // 철벽
                    foreach (var p in target.passives) if (p != null) reduction += p.selfGuardReduction; // 수성 지휘 단점
                    dmg *= Mathf.Max(0, 100 - reduction) / 100f;
                    guardCount[(int)target.team]++;
                    if (LeaderEffect(target.team, LeaderEffectType.GuardPoolCounter) != null)
                        guardPool[(int)target.team] += before - dmg; // 농성 반격에 모은다
                }
                string gName = tp != null ? tp.skillName : fortress ? "철벽 가드" : "가드";
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = gName,
                    message = pierced ? $"   [{gName}] 발동 — 하지만 [{gp.skillName}]로 가드 무시!" : $"   [{gName}] 발동" });
            }
            if (coverReduction > 0) dmg *= (100 - coverReduction) / 100f;

            int final = Mathf.Max(1, Mathf.RoundToInt(dmg));
            target.hp = Mathf.Max(0, target.hp - final);

            bool weak = target.team != attacker.team && target.data.IsWeakTo(attacker.data.weaponType);
            string tags = (crit ? " 치명타!" : "") + (weak ? " 약점!" : "") + (wasBroken ? " (무너짐 +50%)" : "")
                + (guarded ? (pierced ? " 가드 무시!" : " 가드!") : "");
            Add(new BattleEvent { type = BattleEventType.Hit, actor = attacker, target = target, damage = final,
                hpAfter = target.hp, maxHpAfter = target.maxHp, critical = crit, guarded = guarded && !pierced, isCounter = isCounter,
                weakness = weak, pierced = armorPierced, payoff = payoff,
                message = $"   {target.Name} {final} 피해{tags} (남은 HP {target.hp}/{target.maxHp})" });
            TryLastStand(target);

            // 버팀칸 깎기: 약점 무기 −1 (강타면 −2), 치명타 −1. 디버프로는 깎지 않는다. [방어] 중이면 안 깎인다
            bool chipped = false; // 이 공격으로 버팀칸이 실제로 깎였나 (흔들기)
            if (target.IsAlive && target.team != attacker.team && !wasBroken && !target.defending)
            {
                int slotsBefore = target.breakSlots;
                int chip = (weak ? (skill != null && skill.heavyBreak ? 2 : 1) : 0) + (crit ? 1 : 0);
                string why = weak && crit ? "약점 + 치명타" : weak ? (skill != null && skill.heavyBreak ? "약점 강타" : "약점") : "치명타";
                // 빈틈 찌르기: 약점이 아니어도 확률로 더 깎는다 (무너진 적은 이미 0칸이라 해당 없음)
                var gap = isCounter ? null : GetPassive(attacker, PassiveEffect.ExtraBreakOnHit);
                if (gap != null && Roll(gap.chance))
                {
                    why = chip > 0 ? why + " + " + gap.skillName : gap.skillName;
                    chip += gap.value;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, target = target, label = gap.skillName,
                        message = $"   [{gap.skillName}] {attacker.Name} → {target.Name} 버팀칸 −{gap.value} 더" });
                }
                ChipBreak(target, chip, why, attacker);
                chipped = target.breakSlots < slotsBefore;
            }
            CheckHalfHpRefill(target);
            CheckEmergencyHeal(target);

            // 버티기: 가드에 성공하면 확률로 자신 회복 (12-24: 100 → 50%)
            if (guarded && !pierced && target.IsAlive)
            {
                var hg = GetPassive(target, PassiveEffect.HealOnGuard);
                if (hg != null && Roll(hg.chance)) Heal(target, target, target.maxHp * hg.value / 100f, hg.skillName);
            }

            // 도발: 맞은 적은 다음 행동 1번 동안 이 유닛만 노린다
            if (skill != null && skill.taunt && !isCounter && target.IsAlive && target.team != attacker.team)
            {
                if (Roll(StatusChance(target, skill.tauntChance, true)))
                {
                    target.tauntedBy = attacker;
                    target.tauntExtra = 0;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, label = "도발",
                        message = $"   [{skill.skillName}] {target.Name}이(가) 다음 행동에 {attacker.Name}만 노린다" });
                }
                else StatusMiss(target, skill, "도발");
            }

            // 흔들기 (12-24): 내가 버팀칸을 깎은 적은 방어 감소
            var bs = GetPassive(attacker, PassiveEffect.DefenseDownOnBreakChip);
            if (bs != null && chipped && !isCounter && target.IsAlive && StatRefreshes(target.defenseDownPercent, target.defenseDownExtra, bs.value)
                && Roll(StatusChance(target, bs.chance, false)))
            {
                SetStat(ref target.defenseDownPercent, ref target.defenseDownExtra, bs.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↓",
                    message = $"   [{bs.skillName}] {target.Name} 방어 -{bs.value}% (행동 {StatTurns}번 동안)" });
            }

            // 맞히면 방어↓ (지금 쓰는 유닛 없음, 예전 흔들기)
            var sh = GetPassive(attacker, PassiveEffect.DefenseDownOnHit);
            if (sh != null && !isCounter && target.IsAlive && target.team != attacker.team && StatRefreshes(target.defenseDownPercent, target.defenseDownExtra, sh.value)
                && Roll(StatusChance(target, sh.chance, false))) // 12-22: 확률 (흔들기 30%)
            {
                SetStat(ref target.defenseDownPercent, ref target.defenseDownExtra, sh.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↓",
                    message = $"   [{sh.skillName}] {target.Name} 방어 -{sh.value}% (행동 {StatTurns}번 동안)" });
            }

            // 가드 파괴: 맞은 적은 다음 행동이 끝날 때까지 가드하지 못한다 (12-22)
            if (skill != null && skill.guardBreakChance > 0 && !isCounter && target.IsAlive && target.team != attacker.team && !target.guardBroken)
            {
                if (Roll(StatusChance(target, skill.guardBreakChance, false)))
                {
                    target.guardBroken = true;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "가드 불가",
                        message = $"   [{skill.skillName}] {target.Name} 다음 행동까지 가드 불가" });
                }
                else StatusMiss(target, skill, "가드 불가");
            }

            // 화살비: 맞은 적의 명중 감소 (다음 행동 1번이 끝날 때까지)
            if (skill != null && skill.accuracyDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && StatRefreshes(target.accuracyDown, target.accuracyDownExtra, skill.accuracyDownOnHit))
            {
                if (Roll(AccuracyDownChance(target, skill))) // 12-22: 화살비는 50%
                {
                    SetStat(ref target.accuracyDown, ref target.accuracyDownExtra, skill.accuracyDownOnHit);
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                        message = $"   [{skill.skillName}] {target.Name} 명중률 -{skill.accuracyDownOnHit}%p (행동 {StatTurns}번 동안)" });
                }
                else StatusMiss(target, skill, "명중 감소");
            }

            // 기절: 맞은 적의 다음 행동 1번을 건너뛴다
            if (skill != null && skill.stunChance > 0 && !isCounter && target.IsAlive && target.team != attacker.team && !target.stunned)
            {
                if (target.stunImmuneUntilRound < Round && Roll(StatusChance(target, skill.stunChance, false)))
                {
                    target.stunned = true;
                    target.stunExtra = 0;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "기절!",
                        message = $"   [{skill.skillName}] {target.Name} 기절! (다음 행동을 건너뜀)" });
                }
                else StatusMiss(target, skill, "기절");
            }

            // 지연: 맞은 적의 차례가 라운드 맨 뒤로 (이미 움직였으면 다음 라운드 맨 뒤) — GDD 14.4
            if (skill != null && skill.delayChance > 0 && !isCounter && target.IsAlive && target.team != attacker.team && !target.delayed)
                TryDelay(target, skill.delayChance, skill.skillName);

            // 묶임 (형남): 회피할 수 없고 속도가 떨어지며 패시브가 발동하지 않는다. 이미 묶인 적이면 몰아붙이기로 이어진다
            if (skill != null && !isCounter && target.IsAlive && target.team != attacker.team)
            {
                if (skill.releaseBind && target.bound)
                {
                    target.bound = false;
                    target.boundExtra = 0;
                    target.boundImmuneUntilRound = Round + 1;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "그물 풀림",
                        message = $"   [{skill.skillName}] {target.Name}의 그물이 풀렸다" });
                }
                else if (skill.extendBind && target.bound && target.boundExtra < BindTurns)
                {
                    target.boundExtra++;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "묶임 연장",
                        message = $"   [{skill.skillName}] {target.Name} 묶임이 행동 1번 더 이어진다" });
                }
                else if (skill.bindChance > 0 && !target.bound) TryBind(attacker, target, skill);
            }

            // 발 묶는 화살 (패시브): 내가 맞힌 적을 확률로 지연 (기술 자체의 지연과 겹치지 않게)
            var dh = GetPassive(attacker, PassiveEffect.DelayOnHit);
            if (dh != null && !isCounter && target.IsAlive && target.team != attacker.team && !target.delayed && (skill == null || skill.delayChance <= 0))
            {
                if (target.delayImmuneUntilRound < Round && Roll(StatusChance(target, dh.chance, false)))
                    TryDelay(target, 100, dh.skillName);
            }

            // 모래 바람 (패시브): 내가 맞힌 적의 명중 감소 (다음 행동 1번이 끝날 때까지)
            var sw = GetPassive(attacker, PassiveEffect.AccuracyDownOnHit);
            if (sw != null && !isCounter && target.IsAlive && target.team != attacker.team && StatRefreshes(target.accuracyDown, target.accuracyDownExtra, sw.value))
            {
                SetStat(ref target.accuracyDown, ref target.accuracyDownExtra, sw.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                    message = $"   [{sw.skillName}] {target.Name} 명중률 -{sw.value}%p (행동 {StatTurns}번 동안)" });
            }

            // 발목 사격: 맞은 적의 속도 감소 (다음 행동 1번이 끝날 때까지)
            if (skill != null && skill.speedDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && StatRefreshes(target.speedDownPercent, target.speedDownExtra, skill.speedDownOnHit))
            {
                SetStat(ref target.speedDownPercent, ref target.speedDownExtra, skill.speedDownOnHit);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "속도↓",
                    message = $"   [{skill.skillName}] {target.Name} 속도 -{skill.speedDownOnHit}% (행동 {StatTurns}번 동안)" });
            }

            // 공격↓: 맞은 적의 공격 감소 (다음 행동 1번이 끝날 때까지, GDD 18.4)
            if (skill != null && skill.attackDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && StatRefreshes(target.attackDownPercent, target.attackDownExtra, skill.attackDownOnHit))
            {
                SetStat(ref target.attackDownPercent, ref target.attackDownExtra, skill.attackDownOnHit);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "공격↓",
                    message = $"   [{skill.skillName}] {target.Name} 공격 -{skill.attackDownOnHit}% (행동 {StatTurns}번 동안)" });
            }

            // 표식 터뜨리기로 쓴 표식은 여기서 풀린다 (이 공격이 다시 표식을 걸 수는 있다)
            if (consumeMark && target.marked) target.ClearMark();

            // 표식: 맞은 적에게 확률로 표식 (실패하면 MISS)
            if (skill != null && skill.markChance > 0 && !isCounter && target.IsAlive && target.team != attacker.team)
            {
                if (Roll(StatusChance(target, skill.markChance, false)))
                {
                    if (!target.marked) target.markHits = 0;
                    target.marked = true;
                    target.markExtra = Mathf.Max(target.markExtra, StatTurns - 1); // 행동 2번 (12-24). 연장된 표식은 줄이지 않는다
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "표식",
                        message = $"   [{skill.skillName}] {target.Name}에게 표식! (행동 {StatTurns}번 동안 명중률 +{MarkAccuracyBonus}%p · 받는 피해 +{MarkDamagePercent}%)" });
                }
                else StatusMiss(target, skill, "표식");
            }

            // 물고 늘어지기: 걸려 있는 디버프마다 확률로 지속 +행동 1번
            if (skill != null && skill.extendDebuffChance > 0 && !isCounter && target.IsAlive && target.team != attacker.team)
                ExtendDebuffs(target, skill);

            // 기세 꺾기 (패시브): 맞히면 확률로 상대 사기 −1
            var md = GetPassive(attacker, PassiveEffect.MoraleDownOnHit);
            if (md != null && !isCounter && target.IsAlive && target.team != attacker.team && Roll(md.chance))
            {
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = md.skillName,
                    message = $"   [{md.skillName}] {target.Name}의 기세가 꺾였다" });
                PushMorale(attacker.team, 1, md.skillName);
            }
            // 일갈 (기술): 맞히면 상대 사기 −N
            if (skill != null && skill.moraleOnHit > 0 && !isCounter && target.team != attacker.team)
            {
                bool first = !attacker.hasActedInBattle && skill.firstActionMoraleBonus > 0;
                PushMorale(attacker.team, skill.moraleOnHit + (first ? skill.firstActionMoraleBonus : 0), first ? $"{skill.skillName} (첫 외침)" : skill.skillName);
            }

            OnAttacked(target);
            if (!target.IsAlive)
            {
                OnDeath(target);
                // 추격 돌격: 쓰러뜨리면 사기를 더 민다
                if (skill != null && skill.moraleOnKill > 0 && !isCounter && target.team != attacker.team)
                    PushMorale(attacker.team, skill.moraleOnKill, skill.skillName);
                // 처치 보너스 (조인)
                if (skill != null && skill.healOnKillPercent > 0 && attacker.IsAlive)
                    Heal(attacker, attacker, attacker.maxHp * skill.healOnKillPercent / 100f, skill.skillName);
                // 약탈 (패시브)
                var hk = GetPassive(attacker, PassiveEffect.HealOnKill);
                if (hk != null && attacker.IsAlive && target.team != attacker.team)
                    Heal(attacker, attacker, attacker.maxHp * hk.value / 100f, hk.skillName);
                // 사냥의 성과 (패시브): 묶인 적을 쓰러뜨리면 회복
                var bk = target.bound ? GetPassive(attacker, PassiveEffect.HealOnBoundKill) : null;
                if (bk != null && attacker.IsAlive && target.team != attacker.team)
                    Heal(attacker, attacker, attacker.maxHp * bk.value / 100f, bk.skillName);
            }

            // 방패 반격: 내가 가드에 성공하면 그 적에게 반격
            if (guarded && !pierced && !isCounter && target.IsAlive && attacker.IsAlive && !IsOver)
            {
                var gc = GetPassive(target, PassiveEffect.Counter, PassiveTrigger.SelfGuarded);
                if (gc == null && FortressOn(target))
                {
                    // 엄안 기믹 뒤: 가드하면 반드시 반격
                    int cp = 100 + (GimmickAwakened && Gimmick != null ? Gimmick.awakenedCounterBonus : 0);
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = "철벽 반격",
                        message = $"   [철벽 반격] {target.Name} → {attacker.Name} 반격" });
                    Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
                    ResolveAttack(target, attacker, cp, 100, null, true);
                    if (CheckWipe()) return true;
                }
                else if (gc != null && CanReach(target, null, attacker) && TryPassive(target, gc))
                {
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = gc.skillName,
                        message = $"   [{gc.skillName}] {target.Name} → {attacker.Name} 반격" });
                    Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
                    ResolveAttack(target, attacker, gc.counterPower, gc.counterAccuracyMultiplier, null, true);
                    if (CheckWipe()) return true;
                }
            }

            if (target.IsAlive) WeaponCounter(attacker, target, isCounter);
            if (CheckWipe()) return true;
            TriggerAllyCounters(attacker, target, isCounter, guarded);
            lastHitCrit = crit;
            return true;
        }

        /// <summary>화살 반격 (패시브): 정해진 무기(활)로 공격받으면 맞든 빗나가든 그 적에게 반격. 무너지거나 기절했으면 못 한다.</summary>
        private void WeaponCounter(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (isCounter || IsOver || !attacker.IsAlive || !target.IsAlive || target.broken || target.stunned) return;
            if (attacker.team == target.team) return;
            var p = GetPassive(target, PassiveEffect.Counter, PassiveTrigger.SelfAttackedByWeapon);
            if (p != null && p.weaponType != attacker.data.weaponType) p = null;
            if (p == null)
            {
                // 창 세우기: (targetClass) 유닛에게 공격받으면 반격
                // (고유 패시브와 아이템이 서로 다른 병종에 반격할 수 있어 모두 본다)
                p = target.PassivesOff ? null : target.passives.Find(x => x.effect == PassiveEffect.Counter && x.trigger == PassiveTrigger.SelfAttackedByClass
                    && RowUtil.CanUse(x.usableRow, target.row) && attacker.HasClass(x.targetClass) && CanReach(target, null, attacker));
            }
            if (p == null || !TryPassive(target, p)) return;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} → {attacker.Name} 반격" });
            Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
            ResolveAttack(target, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
        }

        /// <summary>눈알을 삼키다 (리더 효과): 리더 HP가 처음 절반 아래로 떨어지면 버팀칸 가득 (무너짐도 풀림) + 전투 끝까지 공격 +%. 전투 중 한 번.</summary>
        private void CheckHalfHpRefill(BattleUnit u)
        {
            if (u == null || !u.IsAlive || u.halfHpRefillUsed || u.HpRatio >= 0.5f) return;
            if (Leader(u.team) != u) return;
            var e = LeaderEffect(u.team, LeaderEffectType.HalfHpBreakRefill);
            if (e == null) return;
            u.halfHpRefillUsed = true;
            u.broken = false;
            u.breakSlots = u.breakMax;
            u.rallyAttackPercent = e.percent;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, label = e.effectName,
                message = $"   ★ [리더 효과] {e.effectName}! {u.Name} 버팀칸 가득 · 공격 +{e.percent}% (전투 끝까지)" });
            Add(new BattleEvent { type = BattleEventType.Stagger, actor = u, breakAfter = u.breakSlots,
                message = $"   {u.Name} 버팀칸 {u.breakMax}/{u.breakMax}" });
        }

        /// <summary>디버프가 걸리지 않았을 때: 맞은 유닛 위에 MISS.</summary>
        /// <summary>지연을 건다 (확률 · 다시 안 걸리는 라운드 · 무너지면 100%).</summary>
        private void TryDelay(BattleUnit target, int chance, string source)
        {
            if (target.delayImmuneUntilRound < Round && Roll(StatusChance(target, chance, false)))
            {
                target.delayed = true;
                string when = target.actedThisRound ? "다음 라운드 맨 뒤로" : "이번 라운드 맨 뒤로";
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "지연!",
                    message = $"   [{source}] {target.Name} 지연! (차례가 {when})" });
            }
            else
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "MISS",
                    message = $"   [{source}] {target.Name} 지연 실패" });
        }

        /// <summary>이 기술로 지금 묶을 수 있는 적인가 (이미 묶임 · 풀린 직후 · [방어] 중이면 안 됨).</summary>
        private bool CanBind(BattleUnit attacker, ActiveSkillData s, BattleUnit t) =>
            s.bindChance > 0 && t.team != attacker.team && !t.bound && !t.defending && t.boundImmuneUntilRound < Round;

        /// <summary>묶을 확률: 기술 확률 + 촘촘한 그물, 무너진 적은 100%.</summary>
        private int BindChance(BattleUnit attacker, BattleUnit t, ActiveSkillData s)
        {
            var up = GetPassive(attacker, PassiveEffect.BindChanceUp);
            return Mathf.Clamp(StatusChance(t, s.bindChance + (up != null ? up.value : 0), false), 0, 100);
        }

        private void TryBind(BattleUnit attacker, BattleUnit target, ActiveSkillData skill)
        {
            if (target.defending)
            {
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "막아냄",
                    message = $"   [{skill.skillName}] {target.Name}이(가) 방어 중이라 묶이지 않았다" });
                return;
            }
            if (!CanBind(attacker, skill, target) || !Roll(BindChance(attacker, target, skill)))
            {
                StatusMiss(target, skill, "묶임");
                return;
            }
            target.bound = true;
            target.boundExtra = BindTurns - 1;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "묶임!",
                message = $"   [{skill.skillName}] {target.Name} 묶임! (행동 {BindTurns}번 동안 회피 불가 · 속도 -{BindSpeedDownPercent}%{(target.BindPassivesOff ? " · 패시브 발동 안 함" : "")})" });
            TightenRope(target, "묶였다"); // 그물줄 (진응): 묶이면 줄도 한 단계 조여든다
            // 추격 본능 (패시브): 적이 묶이면 속도 상승
            foreach (var u in units)
            {
                var sp = u.IsAlive && u.team != target.team ? GetPassive(u, PassiveEffect.SpeedUpOnBind) : null;
                if (sp == null) continue;
                if (u == attacker) u.pendingSpeedUp = sp.value; // 자신의 행동 중이면 행동이 끝난 뒤에
                else if (!StatRefreshes(u.speedUpPercent, u.speedUpExtra, sp.value)) continue;
                else SetStat(ref u.speedUpPercent, ref u.speedUpExtra, sp.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, label = sp.skillName,
                    message = $"   [{sp.skillName}] {u.Name} 속도 +{sp.value}% (행동 {StatTurns}번 동안)" });
            }
        }

        private void StatusMiss(BattleUnit target, ActiveSkillData skill, string what)
        {
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "MISS",
                message = $"   [{skill.skillName}] {target.Name} {what} 실패" });
        }

        /// <summary>물고 늘어지기: 걸려 있는 디버프마다 확률로 지속을 행동 1번 늘린다 (연장은 한 번 몫까지만 쌓임).</summary>
        private void ExtendDebuffs(BattleUnit t, ActiveSkillData skill)
        {
            var done = new List<string>();
            int c = skill.extendDebuffChance;
            if (t.stunned && t.stunExtra == 0 && Roll(c)) { t.stunExtra = 1; done.Add("기절"); }
            if (t.tauntedBy != null && t.tauntedBy.IsAlive && t.tauntExtra == 0 && Roll(c)) { t.tauntExtra = 1; done.Add("도발"); }
            if (t.marked && t.markExtra < StatTurns && Roll(c)) { t.markExtra++; done.Add("표식"); }
            if (t.accuracyDown > 0 && t.accuracyDownExtra < StatTurns && Roll(c)) { t.accuracyDownExtra++; done.Add("명중↓"); }
            if (t.defenseDownPercent > 0 && t.defenseDownExtra < StatTurns && Roll(c)) { t.defenseDownExtra++; done.Add("방어↓"); }
            if (t.speedDownPercent > 0 && t.speedDownExtra < StatTurns && Roll(c)) { t.speedDownExtra++; done.Add("속도↓"); }
            if (t.attackDownPercent > 0 && t.attackDownExtra < StatTurns && Roll(c)) { t.attackDownExtra++; done.Add("공격↓"); }
            if (t.bound && t.boundExtra < BindTurns && Roll(c)) { t.boundExtra++; done.Add("묶임"); }
            if (done.Count == 0) return;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, label = "연장",
                message = $"   [{skill.skillName}] {t.Name} {string.Join(" · ", done)} 연장 (행동 1번 더)" });
        }

        /// <summary>광폭: 공격에 맞을 때마다 공격 +value% (최대 maxValue%). '항상' 패시브라 횟수 제한 없음.</summary>
        private void OnAttacked(BattleUnit target)
        {
            var p = GetPassive(target, PassiveEffect.AttackUpWhenHit);
            if (!target.IsAlive || p == null) return;
            int max = p.maxValue > 0 ? p.maxValue : int.MaxValue;
            if (target.attackUpPercent >= max) return;
            target.attackUpPercent = Mathf.Min(max, target.attackUpPercent + p.value);
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} 공격 +{target.attackUpPercent}%" });
        }

        /// <summary>장착 아이템 (방패)의 가드 확률 +</summary>
        private static int GearGuard(BattleUnit u)
        {
            int sum = 0;
            foreach (var p in u.passives) sum += p.gearGuardChance;
            return sum;
        }

        /// <summary>가드 확률 = 가드 패시브 확률 + 자신 가드 확률 ± (켜진 패시브) + 같은 열 아군의 가드 확률 +.</summary>
        private int GuardChance(BattleUnit target, PassiveSkillData guard)
        {
            int chance = guard.chance + target.guardUpChance + GearGuard(target);
            foreach (var p in target.passives) if (p != null) chance += p.selfGuardChance;
            if (target.HasTrait(TraitId.ShieldSkill)) chance += TraitTable.ShieldSkillGuard; // 방패 숙련
            foreach (var u in units)
            {
                if (u == target || !u.IsAlive || u.team != target.team || u.row != target.row || u.PassivesOff) continue;
                foreach (var p in u.passives)
                    if (p != null && p.effect == PassiveEffect.GuardChanceAura && RowUtil.CanUse(p.usableRow, u.row)) chance += p.value;
            }
            return chance;
        }

        /// <summary>농성 반격 (리더 효과): 이 라운드에 가드로 막은 피해를 적 하나(전열 우선, 가운데 줄부터)에게 돌려준다. 방어 무시.</summary>
        /// <summary>
        /// 스스로 대상을 고르는 효과 (리더 효과 등)의 대상 (12-22, GDD 0장): 그 유닛이 이번 라운드에 마지막으로 공격한 적이 살아 있으면 그 적,
        /// 아니면 기본 대상 (전열 우선, 가운데 칸부터).
        /// </summary>
        private BattleUnit AutoEffectTarget(BattleUnit source)
        {
            var last = source.lastAttackTarget;
            if (last != null && last.IsAlive && last.team != source.team && source.lastAttackRound == Round) return last;
            var enemies = WithoutShieldedBoss(units.Where(u => u.IsAlive && u.team != source.team).ToList());
            if (enemies.Count == 0) return null;
            var pick = enemies.Where(u => u.row == Row.Front).ToList();
            if (pick.Count == 0) pick = enemies;
            return pick.OrderBy(u => Mathf.Abs(u.slot - 1)).ThenBy(u => u.slot).First();
        }

        private void ReleaseGuardPool()
        {
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
                float pool = guardPool[(int)team];
                guardPool[(int)team] = 0f;
                var e = LeaderEffect(team, LeaderEffectType.GuardPoolCounter);
                var leader = Leader(team);
                if (e == null || leader == null || pool < 1f) continue;

                var target = AutoEffectTarget(leader);
                if (target == null) continue;

                float shield = ShieldFactor(leader, target);
                int dmg = Mathf.Max(1, Mathf.RoundToInt(pool * (e.percent > 0 ? e.percent : 100) / 100f * shield));
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = leader, target = target, label = e.effectName,
                    message = $"[리더 효과] {e.effectName}! 막아낸 피해 {Mathf.RoundToInt(pool)} → {target.Name}에게 {dmg}" });
                Add(new BattleEvent { type = BattleEventType.Act, actor = leader, target = target, isCounter = true });
                target.hp = Mathf.Max(0, target.hp - dmg);
                Add(new BattleEvent { type = BattleEventType.Hit, actor = leader, target = target, damage = dmg,
                    hpAfter = target.hp, maxHpAfter = target.maxHp, isCounter = true,
                    message = $"   {target.Name} {dmg} 피해 (남은 HP {target.hp}/{target.maxHp})" });
                TryLastStand(target);
                CheckHalfHpRefill(target);
                CheckEmergencyHeal(target);
                if (!target.IsAlive) OnDeath(target);
                if (CheckWipe()) return;
            }
        }

        /// <summary>산길 발걸음 (판순병): 공격을 회피하면 그 적에게 반격 (근접이면 닿는 적에게만). 반격을 피했을 때는 발동하지 않는다.</summary>
        private void EvadeCounter(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (isCounter || IsOver || !attacker.IsAlive) return;
            var p = GetPassive(target, PassiveEffect.Counter, PassiveTrigger.SelfEvaded);
            if (p == null || !CanReach(target, null, attacker) || !TryPassive(target, p)) return;

            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} → {attacker.Name} 반격" });
            Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
            ResolveAttack(target, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
        }

        /// <summary>회피했을 때: 날랜 몸 (속도 상승) · 덤불 엄호 (다른 아군이 그 적을 쏨).</summary>
        private void OnEvaded(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (IsOver || attacker.team == target.team) return;
            var sc = GetPassive(target, PassiveEffect.SureCritAfterEvade);
            if (sc != null && target.IsAlive && !target.sureCrit)
            {
                target.sureCrit = true;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = sc.skillName,
                    message = $"   [{sc.skillName}] {target.Name} 다음에 맞히는 공격은 반드시 치명타" });
            }
            var su = GetPassive(target, PassiveEffect.SpeedUpAfterEvade);
            if (su != null && target.IsAlive && StatRefreshes(target.speedUpPercent, target.speedUpExtra, su.value))
            {
                SetStat(ref target.speedUpPercent, ref target.speedUpExtra, su.value);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = su.skillName,
                    message = $"   [{su.skillName}] {target.Name} 속도 +{su.value}% (행동 {StatTurns}번 동안)" });
            }
            if (isCounter || !attacker.IsAlive) return;
            foreach (var h in units.Where(x => x != target && x.IsAlive && x.team == target.team && !x.broken && !x.stunned).ToList())
            {
                var p = GetPassive(h, PassiveEffect.Counter, PassiveTrigger.AllyEvaded);
                if (p == null || (p.requireEvasionUp && target.evasionUp <= 0) || !TryPassive(h, p)) continue;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = attacker, isCounter = true, label = p.skillName,
                    message = $"   [{p.skillName}] {h.Name} → {attacker.Name} 엄호 사격" });
                Add(new BattleEvent { type = BattleEventType.Act, actor = h, target = attacker, isCounter = true });
                ResolveAttack(h, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
                if (!attacker.IsAlive || CheckWipe()) return;
            }
        }

        /// <summary>유장군 기술 위력 (틈 노리기 · 창벽 찌르기 · 급소 저격 · 마무리 찍기). log = 전투 기록에 남김, note = 배율과 이유를 하나씩 알림 (예상 피해).</summary>
        private float NewPowerFactor(BattleUnit u, BattleUnit t, ActiveSkillData s, bool log, System.Action<float, string> note = null)
        {
            float f = 1f;
            if (s.targetDefenseDamagePercent > 0 && s.physicalPower > 0)
            {
                // 갑옷 꿰기: 적 방어가 높을수록 위력 ↑. 흔들기 같은 방어↓로 손해 보지 않게 깎이기 전 방어로 센다
                float down = Mathf.Max(0f, 1f - t.defenseDownPercent / 100f);
                int d = Mathf.RoundToInt(down > 0.001f ? Defense(t) / down : t.data.stats.defense);
                // 내 공격에 견준 비율로 더한다 (레벨이 올라 공격 · 방어가 함께 커져도 세기가 그대로)
                float add = d * s.targetDefenseDamagePercent / Mathf.Max(1f, Attack(u));
                if (s.targetDefensePowerCap > 0) add = Mathf.Min(add, Mathf.Max(0, s.targetDefensePowerCap - s.physicalPower));
                float df = (s.physicalPower + add) / s.physicalPower;
                f *= df;
                note?.Invoke(df, $"적 방어 {d}");
                if (log) Info($"   [{s.skillName}] 적 방어 {d} → 위력 +{add:0}%");
            }
            if (s.powerVsStrongerBonus > 0 && Attack(t) > Attack(u))
            {
                f *= 1f + s.powerVsStrongerBonus / 100f;
                note?.Invoke(1f + s.powerVsStrongerBonus / 100f, "나보다 강한 적");
                if (log) Info($"   [{s.skillName}] 나보다 강한 적 → 위력 +{s.powerVsStrongerBonus}%");
            }
            if (s.powerPerSameUnitInRow > 0)
            {
                int n = units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row && x.data == u.data);
                if (n > 0)
                {
                    f *= 1f + n * s.powerPerSameUnitInRow / 100f;
                    note?.Invoke(1f + n * s.powerPerSameUnitInRow / 100f, $"같은 열 {u.data.unitName} {n}명");
                    if (log) Info($"   [{s.skillName}] 같은 열 {u.data.unitName} {n}명 → 위력 +{n * s.powerPerSameUnitInRow}%");
                }
            }
            if (s.powerVsSlowerBonus > 0 && Speed(t) < Speed(u))
            {
                f *= 1f + s.powerVsSlowerBonus / 100f;
                note?.Invoke(1f + s.powerVsSlowerBonus / 100f, "나보다 느린 적");
                if (log) Info($"   [{s.skillName}] 나보다 속도가 낮은 적 → 위력 +{s.powerVsSlowerBonus}%");
            }
            if (s.powerVsBoundBonus > 0 && t.bound)
            {
                f *= 1f + s.powerVsBoundBonus / 100f;
                note?.Invoke(1f + s.powerVsBoundBonus / 100f, "적 디버프 (묶임)");
                if (log) Info($"   [{s.skillName}] 묶인 적 → 위력 +{s.powerVsBoundBonus}%");
            }
            if (s.powerVsBrokenBonus > 0 && t.broken)
            {
                f *= 1f + s.powerVsBrokenBonus / 100f;
                note?.Invoke(1f + s.powerVsBrokenBonus / 100f, s.skillName);
                if (log) Info($"   [{s.skillName}] 무너진 적 → 위력 +{s.powerVsBrokenBonus}%");
            }
            if (s.powerVsOpenBackBonus > 0 && IsOpenBack(t))
            {
                f *= 1f + s.powerVsOpenBackBonus / 100f;
                note?.Invoke(1f + s.powerVsOpenBackBonus / 100f, "앞이 뚫린 후열");
                if (log) Info($"   [{s.skillName}] 앞이 뚫린 후열 → 위력 +{s.powerVsOpenBackBonus}%");
            }
            if (s.powerVsDebuffedBonus > 0 && t.debuffOrder.Count > 0)
            {
                f *= 1f + s.powerVsDebuffedBonus / 100f;
                note?.Invoke(1f + s.powerVsDebuffedBonus / 100f, "적 디버프");
                if (log) Info($"   [{s.skillName}] 디버프 걸린 적 → 위력 +{s.powerVsDebuffedBonus}%");
            }
            if (s.powerVsLastBreakSlot > 0 && !t.broken && t.breakSlots == 1)
            {
                f *= 1f + s.powerVsLastBreakSlot / 100f;
                note?.Invoke(1f + s.powerVsLastBreakSlot / 100f, "버팀칸 1칸");
                if (log) Info($"   [{s.skillName}] 버팀칸 1칸 남은 적 → 위력 +{s.powerVsLastBreakSlot}%");
            }
            return f;
        }

        /// <summary>같은 열의 다른 아군 중 '대신 맞기' 패시브가 발동하는 유닛.</summary>
        private BattleUnit FindCover(BattleUnit target, out PassiveSkillData used)
        {
            used = null;
            foreach (var u in units)
            {
                if (u == target || !u.IsAlive || u.team != target.team || u.row != target.row) continue;
                var p = GetPassive(u, PassiveEffect.Cover, PassiveTrigger.SameRowAllyAttacked);
                if (p != null && TryPassive(u, p)) { used = p; return u; }
            }
            // 호위: 후열 아군이 공격받으면 (내 열과 상관없이) 대신 맞는다
            if (target.row == Row.Back)
            {
                foreach (var u in units)
                {
                    if (u == target || !u.IsAlive || u.team != target.team) continue;
                    var p = GetPassive(u, PassiveEffect.Cover, PassiveTrigger.BackAllyAttacked);
                    if (p != null && TryPassive(u, p)) { used = p; return u; }
                }
            }
            return null;
        }

        /// <summary>전열 아군이 공격받았을 때(또는 가드했을 때) 발동하는 반격. 반격이 또 반격을 부르지는 않는다.</summary>
        private void TriggerAllyCounters(BattleUnit attacker, BattleUnit target, bool isCounter, bool guarded)
        {
            if (isCounter || target.row != Row.Front) return;

            var helpers = units.Where(u => u.IsAlive && u.team == target.team && u != target).ToList();
            foreach (var h in helpers)
            {
                // 켜진 반격 패시브는 각각 따로 발동할 수 있다 (예: 방패 뒤 사격 + 엄호 사격)
                foreach (var p in h.passives.ToList())
                {
                    if (!attacker.IsAlive || IsOver) return;
                    if (!h.IsAlive) break;
                    if (p == null || p.effect != PassiveEffect.Counter) continue;
                    bool when = p.trigger == PassiveTrigger.FrontAllyAttacked || (p.trigger == PassiveTrigger.FrontAllyGuarded && guarded);
                    if (!when || !TryPassive(h, p)) continue;

                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = attacker, isCounter = true, label = p.skillName,
                        message = $"   [{p.skillName}] {h.Name} → {attacker.Name} 반격" });
                    Add(new BattleEvent { type = BattleEventType.Act, actor = h, target = attacker, isCounter = true });
                    ResolveAttack(h, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
                    if (CheckWipe()) return;
                }
            }
        }

        // ─────────────────────────────────────────────────────
        // 라운드 끝 · 회복
        // ─────────────────────────────────────────────────────

        private void RoundEndPassives()
        {
            foreach (var u in units.ToList())
            {
                foreach (var p in u.passives)
                {
                    if (!u.IsAlive) break;
                    if (p == null || p.trigger != PassiveTrigger.RoundEnd || p.effect != PassiveEffect.HealLowestAlly) continue;

                    var target = units.Where(x => x.IsAlive && x.team == u.team && x.hp < x.maxHp)
                                      .OrderBy(x => x.HpRatio).FirstOrDefault();
                    if (target == null || !TryPassive(u, p)) continue;

                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = target, label = p.skillName,
                        message = $"   [{p.skillName}] {u.Name} → {target.Name} 치료" });
                    Heal(u, target, u.maxHp * p.value / 100f, p.skillName); // 고치는 유닛 자신의 최대 HP 기준 (12-24)
                }
            }
            // 정화 (의무병): 라운드 끝 확률로 디버프 걸린 아군 한 명 (HP 비율이 낮은 쪽 먼저)의 디버프 제거
            foreach (var u in units.ToList())
            {
                var rc = u.IsAlive ? GetPassive(u, PassiveEffect.RoundEndCleanse) : null;
                if (rc == null) continue;
                var sick = units.Where(x => x.IsAlive && x.team == u.team && x.debuffOrder.Count > 0).OrderBy(x => x.HpRatio).FirstOrDefault();
                if (sick == null || !Roll(rc.chance)) continue;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = sick, label = rc.skillName,
                    message = $"   [{rc.skillName}] {u.Name} → {sick.Name}" });
                Cleanse(sick, rc.value, rc.skillName);
            }
            // 산사람 체력 (패시브): 라운드 끝 자신 회복
            foreach (var u in units.ToList())
            {
                var rg = u.IsAlive ? GetPassive(u, PassiveEffect.RegenSelf) : null;
                if (rg == null || u.hp >= u.maxHp) continue;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = u, label = rg.skillName,
                    message = $"   [{rg.skillName}] {u.Name} 회복" });
                Heal(u, u, u.maxHp * rg.value / 100f, rg.skillName);
            }
            // 방패 뒤의 화살 (리더 효과): 후열에 궁병이 살아 있으면 리더 버팀칸 회복
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
                var e = LeaderEffect(team, LeaderEffectType.BackArcherBreakRegen);
                var leader = Leader(team);
                if (e == null || leader == null || leader.broken || leader.breakSlots >= leader.breakMax) continue;
                if (!units.Any(x => x.IsAlive && x.team == team && x.row == Row.Back && x.HasClass(e.allyClass))) continue;
                int add = Mathf.Min(Mathf.Max(1, e.percent), leader.breakMax - leader.breakSlots);
                leader.breakSlots += add;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = leader, label = e.effectName,
                    message = $"[리더 효과] {e.effectName}: 후열 궁병이 버티는 한 {leader.Name} 버팀칸 +{add}" });
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = leader, breakAfter = leader.breakSlots,
                    message = $"   {leader.Name} 버팀칸 {leader.breakSlots}/{leader.breakMax}" });
            }
            // 인내: 라운드가 끝날 때 자신 HP 회복
            foreach (var u in units)
                if (u.IsAlive && u.hp < u.maxHp && u.HasTrait(TraitId.Endurance))
                    Heal(u, u, u.maxHp * TraitTable.EnduranceHeal / 100f, "인내");
        }

        /// <summary>낙성 농성 (유순 리더 효과): 쓰러질 피해를 받으면 확률로 HP 1로 버틴다 (유닛마다 전투당 1번, 살아 있는 리더 자신은 제외).</summary>
        private void TryLastStand(BattleUnit t)
        {
            if (t == null || t.hp > 0) return;
            // 낙성의 인장 (아이템): 전투마다 한 번 반드시 버틴다
            var seal = t.lastStandSelfUsed ? null : GetPassive(t, PassiveEffect.LastStandSelf, null, true);
            if (seal != null)
            {
                t.lastStandSelfUsed = true;
                t.hp = 1;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, label = seal.skillName,
                    message = $"   [{seal.skillName}] {t.Name}이(가) HP 1로 버텼다!" });
                Add(new BattleEvent { type = BattleEventType.Info, actor = t, target = t, hpAfter = t.hp, maxHpAfter = t.maxHp });
                return;
            }
            if (t.lastStandUsed) return;
            var e = LeaderEffect(t.team, LeaderEffectType.LastStand);
            if (e == null || !Roll(e.percent)) return;
            t.lastStandUsed = true;
            t.hp = 1;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, label = e.effectName,
                message = $"   [리더 효과 · {e.effectName}] {t.Name}이(가) HP 1로 버텼다!" });
            Add(new BattleEvent { type = BattleEventType.Info, actor = t, target = t, hpAfter = t.hp, maxHpAfter = t.maxHp });
        }

        // ── 힐러 (의무병, 12-22) ──

        /// <summary>아군에게 쓰는 기술 (응급 처치): 회복 + 먼저 걸린 디버프부터 제거.</summary>
        private void DoAid(BattleUnit actor, ActiveSkillData skill, BattleUnit ally)
        {
            Add(new BattleEvent { type = BattleEventType.Support, actor = actor, target = ally, label = skill.skillName,
                message = $"{actor.Name} → {skill.skillName} → {ally.Name}" });
            HealBySelfHp(actor, ally, skill.healTargetBySelfHpPercent, skill.skillName, true);
            Cleanse(ally, skill.cleanseCount, skill.skillName);
            // 기운 북돋기: 다음 공격이 강해진다 (광폭과 같은 칸, 자신의 공격이 끝나면 풀림)
            if (skill.allyNextAttackUp > ally.attackUpPercent)
            {
                ally.attackUpPercent = skill.allyNextAttackUp;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = ally, label = "공격↑",
                    message = $"   [{skill.skillName}] {ally.Name} 다음 공격 +{ally.attackUpPercent}%" });
            }
        }

        /// <summary>healer 최대 HP의 percent%만큼 회복 + 강화 붕대 (방어 상승). ownAction = healer 자신의 행동 중인가.</summary>
        private void HealBySelfHp(BattleUnit healer, BattleUnit target, int percent, string source, bool ownAction)
        {
            if (target == null || percent <= 0) return;
            int before = target.hp;
            Heal(healer, target, healer.maxHp * percent / 100f, source);
            var du = GetPassive(healer, PassiveEffect.DefenseUpOnHeal);
            if (du == null || target.hp <= before) return;
            // 내 행동 중 나를 회복하면 행동이 끝날 때 지워지므로, 행동이 끝난 뒤 걸리게 한다
            if (target == healer && ownAction) { healer.pendingDefenseUp = Mathf.Max(healer.pendingDefenseUp, du.value); return; }
            if (!StatRefreshes(target.defenseUpPercent, target.defenseUpExtra, du.value)) return;
            SetStat(ref target.defenseUpPercent, ref target.defenseUpExtra, du.value);
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↑",
                message = $"   [{du.skillName}] {target.Name} 방어 +{du.value}% (행동 {StatTurns}번 동안)" });
        }

        /// <summary>먼저 걸린 디버프부터 count개 제거.</summary>
        private void Cleanse(BattleUnit t, int count, string source)
        {
            for (int i = 0; i < count && t.IsAlive && t.debuffOrder.Count > 0; i++)
            {
                var k = t.debuffOrder[0];
                t.RemoveDebuff(k);
                string n = BattleUnit.DebuffName(k);
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, label = n + " 해제",
                    message = $"   [{source}] {t.Name} {n} 해제" });
            }
        }

        /// <summary>긴급 구조 (패시브): 맞은 아군의 HP가 maxValue% 아래면 바로 회복 (의무병마다 전투당 1번). 무너지거나 기절했으면 못 한다.</summary>
        private void CheckEmergencyHeal(BattleUnit t)
        {
            if (t == null || !t.IsAlive || IsOver) return;
            foreach (var h in units)
            {
                if (!h.IsAlive || h.team != t.team || h.emergencyHealUsed || h.broken || h.stunned) continue;
                var p = GetPassive(h, PassiveEffect.EmergencyHeal);
                if (p == null || t.HpRatio * 100f >= p.maxValue) continue;
                h.emergencyHealUsed = true;
                int first = events.Count;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = t, label = p.skillName,
                    message = $"   [{p.skillName}] {h.Name} → {t.Name}" });
                HealBySelfHp(h, t, p.value, p.skillName, false);
                // 화면: 맞자마자 이어지는 콤보로 (이름 · 회복만)
                for (int i = first; i < events.Count; i++)
                    if (i == first || events[i].type == BattleEventType.Heal) events[i].followUp = true;
                return;
            }
        }

        private void Heal(BattleUnit healer, BattleUnit target, float amount, string source)
        {
            float gr = target.HasTrait(TraitId.GoodRecovery) ? 1f + TraitTable.GoodRecoveryHeal / 100f : 1f; // 회복 체질
            int heal = Mathf.Max(0, Mathf.RoundToInt(amount * gr * Land.HealFactor));
            heal = Mathf.Min(heal, target.maxHp - target.hp);
            if (heal <= 0 || !target.IsAlive) return;
            target.hp += heal;
            Add(new BattleEvent { type = BattleEventType.Heal, actor = healer, target = target, damage = heal, label = source,
                hpAfter = target.hp, maxHpAfter = target.maxHp,
                message = $"   {target.Name} HP {heal} 회복 (HP {target.hp}/{target.maxHp})" });
        }

        // ─────────────────────────────────────────────────────
        // 패시브 판정
        // ─────────────────────────────────────────────────────

        /// <summary>켜진 패시브 중 이 효과(와 발동 때)이고 지금 열에서 쓸 수 있는 첫 번째 (확률은 안 굴림). 없으면 null.</summary>
        private static PassiveSkillData GetPassive(BattleUnit u, PassiveEffect effect, PassiveTrigger? trigger = null, bool evenBroken = false)
        {
            // 묶임 · 무너짐: 패시브가 발동하지 않는다 (evenBroken = 무너졌을 때 쓰는 불굴만)
            if (evenBroken ? u.BindPassivesOff : u.PassivesOff) return null;
            foreach (var p in u.passives)
                if (p != null && p.effect == effect && (trigger == null || p.trigger == trigger.Value) && RowUtil.CanUse(p.usableRow, u.row))
                    return p;
            return null;
        }

        private bool TryPassive(BattleUnit owner, PassiveSkillData p)
        {
            if (p == null || !owner.IsAlive || owner.PassivesOff) return false;
            if (!RowUtil.CanUse(p.usableRow, owner.row)) return false;
            if (p.IsAlways || p.chance >= 100) return true;
            return Roll(p.chance); // 횟수 제한 없음
        }

        // ─────────────────────────────────────────────────────
        // 대상 / 종료
        // ─────────────────────────────────────────────────────

        /// <summary>액티브의 대상들: 도발당했으면 도발한 적, 열 전체 공격이면 그 열(전열 우선) 전원, 아니면 대상 규칙대로 하나.</summary>
        /// <param name="chosen">수동 모드에서 플레이어가 고른 적 (null = 규칙대로). 열 전체 공격에는 영향 없음, 가로줄 공격은 그 적의 가로줄.</param>
        private List<BattleUnit> PickTargets(BattleUnit actor, ActiveSkillData skill, BattleUnit chosen = null)
        {
            if (chosen != null && !chosen.IsAlive) chosen = null;
            var list = new List<BattleUnit>();
            if (skill.targetsAlly)
            {
                var ally = chosen != null && chosen.team == actor.team ? chosen : AutoAlly(actor, skill);
                if (ally != null) list.Add(ally);
                return list;
            }
            if (skill.hitsWholeRow)
            {
                var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
                var firstRow = skill.wholeRowBackFirst ? Row.Back : Row.Front;
                var row = enemies.Where(u => u.row == firstRow && CanReach(actor, skill, u)).ToList(); // 근접 (합비 돌파)은 앞이 뚫린 후열만
                if (row.Count == 0) row = enemies.Where(u => u.row != firstRow).ToList();
                list.AddRange(row.OrderBy(u => u.slot));
                return list;
            }
            if (skill.hitsLine)
            {
                // 관통 돌격: 한 가로줄의 전열 + 후열 (내 줄 먼저, 없으면 가까운 줄). 도발당했으면 도발한 적의 줄
                var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
                if (enemies.Count == 0) return list;
                int line = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team
                    ? actor.tauntedBy.slot
                    : chosen != null && chosen.team != actor.team ? chosen.slot
                    : enemies.OrderBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First().slot;
                list.AddRange(enemies.Where(u => u.slot == line).OrderBy(u => u.row == Row.Front ? 0 : 1));
                return list;
            }
            var t = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team
                ? actor.tauntedBy
                : chosen != null && chosen.team != actor.team ? chosen
                : PickTarget(actor, skill);
            if (t != null) list.Add(t);
            return list;
        }

        private BattleUnit PickTarget(BattleUnit actor, ActiveSkillData skill)
        {
            var rule = skill.targetRule;
            var enemies = TargetPool(actor, skill, units.Where(u => u.IsAlive && u.team != actor.team).ToList());
            if (enemies.Count == 0) return null;
            enemies = WithoutShieldedBoss(enemies); // 산적두목: 부하부터

            if (rule == TargetRule.HighestMaxHp)
                return enemies.OrderByDescending(u => u.maxHp).ThenBy(u => rng.Next()).First();
            var byBind = PickByBind(actor, rule, enemies);
            if (byBind != null) return byBind;

            if (rule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0)
                    return bound.OrderBy(u => u.row == Row.Front ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
            }

            if (rule == TargetRule.LowHpInfantryFirst)
            {
                var prey = LowHpInfantry(enemies);
                if (prey.Count > 0) return prey.OrderBy(u => u.HpRatio).ThenBy(u => rng.Next()).First();
            }
            if (rule == TargetRule.BrokenFirst)
            {
                var broken = enemies.Where(u => u.broken).ToList();
                if (broken.Count > 0) return broken.OrderBy(u => u.hp).ThenBy(u => u.slot).First();
            }

            var pool = PreferredPool(rule, enemies);

            if (rule == TargetRule.LowestHpFrontFirst)
                return pool.OrderBy(u => u.hp).ThenBy(u => rng.Next()).First();
            if (rule == TargetRule.HighestEvasionFrontFirst)
                return pool.OrderByDescending(u => u.data.stats.evasion).ThenBy(u => rng.Next()).First();

            // 기본 규칙: 고른 열 안에서 표식 걸린 적 먼저, 그다음 같은 가로줄 우선, 없으면 가까운 줄
            return pool.OrderBy(u => u.marked ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
        }

        /// <summary>추격 돌격: HP가 절반 아래인 보병 계열 적.</summary>
        private static List<BattleUnit> LowHpInfantry(List<BattleUnit> enemies) =>
            enemies.Where(u => u.HasClass(ClassType.Infantry) && u.HpRatio < 0.5f).ToList();

        private bool CheckWipe()
        {
            if (IsOver) return true;
            bool allyAlive  = units.Any(u => u.team == Team.Ally  && u.IsAlive);
            bool enemyAlive = units.Any(u => u.team == Team.Enemy && u.IsAlive);
            if (allyAlive && enemyAlive) return false;

            Result = allyAlive ? BattleResult.AllyWin : enemyAlive ? BattleResult.EnemyWin : BattleResult.Draw;
            return true; // 승패 알림은 라운드 끝 효과까지 한 뒤 EndRound에서 (AnnounceEnd)
        }

        private bool endAnnounced; // 승패를 알렸나 (전투마다 한 번)

        private void AnnounceEnd()
        {
            if (endAnnounced) return;
            endAnnounced = true;
            Add(new BattleEvent { type = BattleEventType.BattleEnd, message = ResultText(false) });
        }

        private void JudgeByHp()
        {
            float ally  = HpRatio(Team.Ally);
            float enemy = HpRatio(Team.Enemy);
            Result = ally > enemy ? BattleResult.AllyWin : enemy > ally ? BattleResult.EnemyWin : BattleResult.Draw;
            endAnnounced = true;
            Add(new BattleEvent { type = BattleEventType.BattleEnd,
                message = ResultText(true) + $" (남은 HP 아군 {ally:P0} / 적군 {enemy:P0})" });
        }

        public float HpRatio(Team team)
        {
            var list = units.Where(u => u.team == team).ToList();
            int max = list.Sum(u => u.maxHp);
            return max == 0 ? 0f : list.Sum(u => u.hp) / (float)max;
        }

        private string ResultText(bool byJudge)
        {
            string how = byJudge ? $"{safetyMaxRounds}라운드 안전장치 판정" : "전멸";
            switch (Result)
            {
                case BattleResult.AllyWin:  return $"■ 아군 승리 ({how})";
                case BattleResult.EnemyWin: return $"■ 아군 패배 ({how})";
                default:                    return $"■ 무승부 ({how})";
            }
        }

        private void Info(string message) => Add(new BattleEvent { type = BattleEventType.Info, message = message });

        private bool Roll(int percent) => rng.Next(100) < percent;

        private void Add(BattleEvent e)
        {
            events.Add(e);
            foreach (var u in units) u.SyncDebuffs(); // 디버프 걸린 순서 (먼저 걸린 것부터 제거, 12-22)
            Tally(e);
        }

        // ─────────────────────────────────────────────────────
        // 공헌 점수 (PR 모드 경험치 나누기, GDD 19장)
        //   처치 3 · 무너뜨림 2 · 치명타 1 · 준 피해 (상대 최대 HP만큼 = 3) · 받아 낸 피해 (내 최대 HP만큼 = 1, 가드 +0.5) · 회복 (최대 HP만큼 = 3)
        // ─────────────────────────────────────────────────────

        public const float ContribKill = 3f, ContribBreak = 2f, ContribCrit = 1f, ContribDamage = 3f, ContribTank = 1f, ContribGuard = 0.5f, ContribHeal = 3f;

        /// <summary>지금 행동 중인 유닛 (무너뜨림 공헌을 줄 쪽)</summary>
        private BattleUnit tallyActor;

        private void Tally(BattleEvent e)
        {
            switch (e.type)
            {
                case BattleEventType.Act:
                    tallyActor = e.actor;
                    break;
                case BattleEventType.Hit:
                    if (e.actor == null || e.target == null || e.actor.team == e.target.team) break;
                    e.actor.contribution += Mathf.Min(ContribDamage, ContribDamage * e.damage / Mathf.Max(1f, e.target.maxHp));
                    if (e.critical) e.actor.contribution += ContribCrit;
                    e.target.contribution += Mathf.Min(ContribTank, ContribTank * e.damage / Mathf.Max(1f, e.target.maxHp))
                        + (e.guarded ? ContribGuard : 0f);
                    e.target.lastHitBy = e.actor;
                    break;
                case BattleEventType.Death:
                    var killer = e.actor != null ? e.actor.lastHitBy : null;
                    if (killer != null && killer.team != e.actor.team) { killer.contribution += ContribKill; killer.kills++; }
                    break;
                case BattleEventType.Stagger:
                    if (e.broken && e.actor != null && tallyActor != null && tallyActor.team != e.actor.team)
                        tallyActor.contribution += ContribBreak;
                    break;
                case BattleEventType.Heal:
                    if (e.actor != null && e.target != null && e.actor.team == e.target.team)
                        e.actor.contribution += Mathf.Min(ContribHeal, ContribHeal * e.damage / Mathf.Max(1f, e.target.maxHp));
                    break;
            }
        }
    }
}
