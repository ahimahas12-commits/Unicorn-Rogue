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

        public int safetyMaxRounds = 50;

        // ── 사기 줄다리기 (GDD 14.3, 임시 수치) ──
        /// <summary>막대 한쪽 끝 칸 수</summary>
        public const int MoraleMax = 6; // 12-21: 5 → 6칸
        /// <summary>우세: 이 칸 이상 → 공격 +10%, 치명 +10%p</summary>
        public const int MoraleAdvantageAt = 2;
        /// <summary>압도: 이 칸 이상 → 공격 +20%, 방어 +20%, 치명 +10%p</summary>
        public const int MoraleDominateAt = 4;
        public const int MoraleAdvantageAttack = 10;
        public const int MoraleDominateAttack = 20;
        public const int MoraleDominateDefense = 20;
        public const int MoraleCritBonus = 10;
        /// <summary>사기 붕괴 뒤 막대가 돌아가는 칸 (우세)</summary>
        public const int MoraleAfterCollapse = 2;
        public const int MoraleKill = 1;
        public const int MoraleBreak = 1;
        public const int MoraleLeaderKill = 3;

        // ── 무너짐 (GDD 14.2, 임시 수치) ──
        /// <summary>무너진 유닛이 받는 피해 +%</summary>
        public const int BrokenDamagePercent = 50;
        /// <summary>묶임: 풀릴 때까지 속도 -% (12-23, 사용자)</summary>
        public const int BindSpeedDownPercent = 10;
        /// <summary>[방어] 명령: 다음 행동까지 받는 피해 −% (12-21)</summary>
        public const int DefendDamageCutPercent = 50;

        /// <summary>사기 막대 (-6 ~ +6). + = 아군 쪽으로 밀림 (아군 우세), - = 적 우세. 전투마다 0에서 시작.</summary>
        public int Morale { get; private set; }

        /// <summary>전투 시작 사기 (전고 아이템, 12-21). 전투가 시작되기 전에만 부른다.</summary>
        public void SetStartMorale(int value) => Morale = Mathf.Clamp(value, -MoraleMax, MoraleMax);

        /// <summary>이 팀 입장에서 본 사기 (+ = 이 팀이 우세).</summary>
        public int MoraleOf(Team team) => team == Team.Ally ? Morale : -Morale;

        /// <summary>이 팀의 사기 단계 이름 (우세 · 압도, 없으면 빈칸).</summary>
        public string MoraleStateName(Team team)
        {
            int m = MoraleOf(team);
            return m >= MoraleDominateAt ? "압도" : m >= MoraleAdvantageAt ? "우세" : "";
        }

        private float MoraleAttackFactor(BattleUnit u)
        {
            int m = MoraleOf(u.team);
            return m >= MoraleDominateAt ? 1f + MoraleDominateAttack / 100f : m >= MoraleAdvantageAt ? 1f + MoraleAdvantageAttack / 100f : 1f;
        }

        private float MoraleDefenseFactor(BattleUnit u) =>
            MoraleOf(u.team) >= MoraleDominateAt ? 1f + MoraleDominateDefense / 100f : 1f;

        private int MoraleCrit(BattleUnit u) => MoraleOf(u.team) >= MoraleAdvantageAt ? MoraleCritBonus : 0;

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

        /// <summary>기본 장착 스킬(UnitData의 activeSkill · passiveSkill)로, HP 가득 찬 상태로 넣는다.</summary>
        public BattleUnit AddUnit(UnitData data, Team team, Row row, int slot)
        {
            if (data == null) return null;
            return AddUnit(data, team, row, slot, data.activeSkill, data.passiveSkill, null, 1f);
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

        /// <summary>살아 있는 리더의 효과가 이 종류면 돌려준다.</summary>
        private LeaderEffectData LeaderEffect(Team team, LeaderEffectType type)
        {
            var l = Leader(team);
            var e = l != null ? l.data.leaderEffect : null;
            return e != null && e.type == type ? e : null;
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
            * Mathf.Max(0f, 1f - u.attackDownPercent / 100f) * LeaderMissingHpAttackFactor(u)
            * (1f + u.itemAttackPercent / 100f);

        /// <summary>적진 휘젓기 (패시브): 우리 사기가 밀어붙인 칸 수 × value% (최대 maxValue%).</summary>
        private float MoraleLeadAttackFactor(BattleUnit u)
        {
            var p = GetPassive(u, PassiveEffect.AttackPerMoraleLead);
            if (p == null) return 1f;
            int lead = Mathf.Max(0, MoraleOf(u.team));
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
        private bool HasMoraleAdvantage(BattleUnit u) => MoraleOf(u.team) >= MoraleAdvantageAt;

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
            + TraitFlat(u, TraitTable.ACC) + RearCommandBonus(u) + BackArcherAcc(u);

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
            return e + TraitFlat(u, TraitTable.EVA) + u.evasionUp;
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
            d *= RowCrowdFactor(u, false); // 인해전술 (방어 단점)
            var e = LeaderEffect(u.team, LeaderEffectType.ClassDefenseUp);
            if (e != null && u.HasClass(e.allyClass)) d *= 1f + e.percent / 100f;
            d *= MoraleDefenseFactor(u); // 사기 압도
            var mp = GetPassive(u, PassiveEffect.DefenseUpWhenMoraleAdvantage);
            if (mp != null && HasMoraleAdvantage(u)) d *= 1f + mp.value / 100f; // 정예의 긍지
            return d;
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
        // 사기 줄다리기
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// gainer 팀 쪽으로 사기를 amount칸 민다 (음수면 반대로). 끝(6칸)까지 밀리면 사기 붕괴:
        /// 밀린 쪽 전원 버팀칸 −1 (무너짐이 들어오면), 막대는 우세(2칸)로 돌아간다.
        /// </summary>
        public void PushMorale(Team gainer, int amount, string reason)
        {
            if (amount == 0 || IsOver) return;
            string beforeAlly = MoraleStateName(Team.Ally), beforeEnemy = MoraleStateName(Team.Enemy);
            int delta = gainer == Team.Ally ? amount : -amount;
            Morale = Mathf.Clamp(Morale + delta, -MoraleMax, MoraleMax);
            string who = gainer == Team.Ally ? "아군" : "적군";
            string sign = amount > 0 ? "+" : "";
            Add(new BattleEvent { type = BattleEventType.Morale, morale = Morale,
                message = $"   [사기] {reason} → {who} 사기 {sign}{amount} (막대 {MoraleText()})" });

            if (Mathf.Abs(Morale) >= MoraleMax)
            {
                Team winner = Morale > 0 ? Team.Ally : Team.Enemy;
                Team loser = winner == Team.Ally ? Team.Enemy : Team.Ally;
                Morale = winner == Team.Ally ? MoraleAfterCollapse : -MoraleAfterCollapse;
                Add(new BattleEvent { type = BattleEventType.Morale, morale = Morale, collapse = true,
                    label = "사기 붕괴!", actor = null,
                    message = $"   ★ {(loser == Team.Ally ? "아군" : "적군")} 사기 붕괴! 전원 버팀칸 −1 (막대가 {(winner == Team.Ally ? "아군" : "적군")} 우세로 돌아감)" });
                OnMoraleCollapse(loser);
                return;
            }
            string afterAlly = MoraleStateName(Team.Ally), afterEnemy = MoraleStateName(Team.Enemy);
            if (afterAlly != beforeAlly && afterAlly != "") Info($"   [사기] 아군 {afterAlly}! ({MoraleEffectText(afterAlly)})");
            if (afterEnemy != beforeEnemy && afterEnemy != "") Info($"   [사기] 적군 {afterEnemy}! ({MoraleEffectText(afterEnemy)})");
        }

        /// <summary>사기 붕괴로 밀린 팀: 전원 버팀칸 −1 (여러 명이 한꺼번에 무너질 수 있음). 이걸로 무너져도 사기는 다시 밀지 않는다.</summary>
        private void OnMoraleCollapse(Team loser)
        {
            foreach (var u in units.Where(x => x.IsAlive && x.team == loser).ToList())
                ChipBreak(u, 1, "사기 붕괴", null);
        }

        // ─────────────────────────────────────────────────────
        // 무너짐
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// 버팀칸을 amount만큼 깎는다. 0이 되면 무너짐 (다음 행동 취소, 받는 피해 +50%, 디버프 100%).
        /// breaker = 무너뜨린 쪽 팀 (null이면 사기를 밀지 않음).
        /// </summary>
        private void ChipBreak(BattleUnit target, int amount, string reason, Team? breaker)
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
            Add(new BattleEvent { type = BattleEventType.Stagger, actor = target, breakAfter = 0, broken = true, label = "무너짐!",
                message = $"   ★ [{reason}] {target.Name} 무너짐! (다음 행동 취소 · 받는 피해 +{BrokenDamagePercent}% · 디버프 100%)" });
            if (breaker.HasValue) PushMorale(breaker.Value, MoraleBreak, $"{target.Name} 무너뜨림");
        }

        /// <summary>무너진 유닛의 차례: 행동이 취소되고 일어나며 버팀칸이 가득 찬다.</summary>
        private void RecoverFromBreak(BattleUnit u)
        {
            u.broken = false;
            u.breakSlots = u.breakMax;
            Add(new BattleEvent { type = BattleEventType.Stagger, actor = u, breakAfter = u.breakSlots,
                message = $"{u.Name}: 무너져서 행동하지 못함 → 다시 일어남 (버팀칸 {u.breakMax})" });
        }

        public static string MoraleEffectText(string state) =>
            state == "압도" ? $"공격 +{MoraleDominateAttack}% · 방어 +{MoraleDominateDefense}% · 치명 +{MoraleCritBonus}%p"
            : state == "우세" ? $"공격 +{MoraleAdvantageAttack}% · 치명 +{MoraleCritBonus}%p" : "";

        private string MoraleText() => Morale > 0 ? $"아군 쪽 {Morale}" : Morale < 0 ? $"적군 쪽 {-Morale}" : "가운데";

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
        private static int StatusChance(BattleUnit target, int chance, bool taunt)
        {
            if (target.broken) return 100; // 무너짐: 디버프 100%
            if (taunt && target.HasTrait(TraitId.HotBlooded)) chance += TraitTable.HotBloodedTaunt;
            if (target.HasTrait(TraitId.Calm)) chance = chance * TraitTable.CalmPercent / 100;
            return chance;
        }

        /// <summary>명중↓에 걸릴 확률 (100인 기술은 맞히면 반드시, 확률 기술만 침착 · 무너짐의 영향을 받는다).</summary>
        private static int AccuracyDownChance(BattleUnit target, ActiveSkillData s) =>
            s.accuracyDownChance >= 100 ? 100 : StatusChance(target, s.accuracyDownChance, false);

        /// <summary>전투 시작 때 한 번: 소수정예처럼 시작 인원으로 정해지는 리더 효과.</summary>
        private void Prepare()
        {
            prepared = true;
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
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
            // 사기: 적을 쓰러뜨림 +1, 리더를 쓰러뜨림 +3 (쓰러진 쪽 반대 팀으로 민다)
            Team gainer = dead.team == Team.Ally ? Team.Enemy : Team.Ally;
            if (dead.IsLeader) PushMorale(gainer, MoraleLeaderKill, $"{dead.Name} 쓰러짐 (리더)");
            else
            {
                // 공포의 돌격대의 단점: 수가 적은 부대라 한 명 한 명이 크다 → 쓰러지면 상대 사기 +1 더
                bool few = LeaderEffect(dead.team, LeaderEffectType.RoundMoraleDrain) != null;
                PushMorale(gainer, MoraleKill + (few ? 1 : 0), few ? $"{dead.Name} 쓰러짐 (결사대)" : $"{dead.Name} 쓰러짐");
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
            if (!IsOver) all.AddRange(EndRound());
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
            foreach (var u in units) { u.actedThisRound = false; u.attackedThisRound = false; } // 도발 · 기절 · 표식은 '다음 행동 1번'까지라 여기서 풀지 않는다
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
        // 엄안 기믹 뒤: 이 팀은 이 라운드까지 공격받으면 반드시 가드 + 반격
        private int fortressTeam = -1, fortressUntilRound;

        /// <summary>보스전에서 적 보스(리더)의 기믹을 켠다. 보스 유닛 데이터에 기믹이 없으면 아무것도 안 함.</summary>
        public void EnableBossGimmick(BattleUnit boss, bool awakened)
        {
            if (boss == null || boss.data.bossGimmick == null) return;
            GimmickBoss = boss;
            Gimmick = boss.data.bossGimmick;
            GimmickAwakened = awakened;
            GimmickWarned = false;
            gimmickNextWarnRound = Mathf.Max(1, Gimmick.firstWarnRound);
        }

        /// <summary>이 유닛의 다음 행동이 기믹인가 (빨간 선 대신 보라 선).</summary>
        public bool NextActionIsGimmick(BattleUnit u)
        {
            if (!GimmickWarned || u == null || u != GimmickBoss) return false;
            int r = RoundOpen && !u.actedThisRound ? Round : Round + 1;
            return r >= gimmickFireRound;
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

        /// <summary>정해 둔 표적 중 살아 있는 것 (모자라면 HP가 가장 낮은 아군으로 채움).</summary>
        private List<BattleUnit> LiveGimmickTargets()
        {
            gimmickTargets.RemoveAll(t => t == null || !t.IsAlive);
            int want = GimmickAwakened ? Mathf.Max(1, Gimmick.awakenedTargets) : Mathf.Max(1, Gimmick.targets);
            foreach (var t in units.Where(u => u.IsAlive && GimmickBoss != null && u.team != GimmickBoss.team && !gimmickTargets.Contains(u))
                         .OrderBy(u => u.hp).ThenBy(u => TieOf(u)))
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
            if (GimmickWarned || Round < gimmickNextWarnRound) return;
            if (GimmickBoss.broken || GimmickBoss.stunned) { gimmickNextWarnRound = Round + 1; return; } // 쓰러져 있으면 다음 라운드에
            gimmickTargets.Clear();
            LiveGimmickTargets();
            GimmickWarned = true;
            gimmickFireRound = Round + 1;
            Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Warn, actor = GimmickBoss,
                label = Gimmick.gimmickName, line = Gimmick.warnLine, hint = Gimmick.cancelHint,
                message = $"◆ [보스 기믹 예고] {GimmickBoss.Name}: {Gimmick.gimmickName}! (다음 라운드 장수 차례에 발동 · {Gimmick.cancelHint})" });
            int half = Mathf.CeilToInt(GimmickBoss.breakMax / 2f);
            if (GimmickBoss.breakSlots > half)
            {
                GimmickBoss.breakSlots = half;
                Add(new BattleEvent { type = BattleEventType.Stagger, actor = GimmickBoss, breakAfter = half,
                    message = $"   {GimmickBoss.Name}이(가) 힘을 모으느라 빈틈이 생겼다 (버팀칸 {half}/{GimmickBoss.breakMax})" });
            }
            CheckGimmick();
        }

        /// <summary>예고 중 취소 조건 확인 (행동마다 · 라운드 끝). 보스가 쓰러지면 띠를 내린다.</summary>
        private void CheckGimmick()
        {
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
            gimmickNextWarnRound = Round + 1 + Mathf.Max(0, Gimmick.restRounds);
            // 힘을 다 썼거나 막혔으면 버팀칸은 원래대로 (무너진 상태면 일어날 때 가득 참)
            if (GimmickBoss != null && GimmickBoss.IsAlive && !GimmickBoss.broken && GimmickBoss.breakSlots < GimmickBoss.breakMax)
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
                            if (!f.IsAlive || !t.IsAlive) continue;
                            Add(new BattleEvent { type = BattleEventType.Act, actor = f, target = t, label = label,
                                message = $"{f.Name} → {label} → {t.Name}" });
                            ResolveAttack(f, t, power, acc, sk, false);
                            if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                        }
                    break;
                }
                case BossGimmickType.Hunt:
                {
                    foreach (var t in LiveGimmickTargets())
                    {
                        if (!boss.IsAlive) break;
                        if (!t.IsAlive) continue;
                        Add(new BattleEvent { type = BattleEventType.Act, actor = boss, target = t, label = label,
                            message = $"{boss.Name} → {label} → {t.Name}" });
                        ResolveAttack(boss, t, power, acc, sk, false);
                        if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    }
                    break;
                }
                case BossGimmickType.FrontSmash:
                {
                    foreach (var t in OpposingRow(boss.team))
                    {
                        if (!boss.IsAlive) break;
                        if (!t.IsAlive) continue;
                        Add(new BattleEvent { type = BattleEventType.Act, actor = boss, target = t, label = label,
                            message = $"{boss.Name} → {label} → {t.Name}" });
                        ResolveAttack(boss, t, power, acc, sk, false);
                        if (IsOver || CheckWipe()) { EndGimmickCycle(); return; }
                    }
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
                        d.hp = Mathf.Clamp(Mathf.RoundToInt(d.maxHp * rp / 100f), 1, d.maxHp);
                        d.broken = false;
                        d.breakSlots = d.breakMax;
                        d.breakCarry = 0f;
                        d.stunned = false;
                        d.delayed = false;
                        d.tauntedBy = null;
                        d.ClearMark();
                        d.accuracyDown = 0;
                        d.defenseDownPercent = 0;
                        d.speedDownPercent = 0;
                        d.attackDownPercent = 0;
                        d.evasionUp = 0;
                        d.defenseUpPercent = 0;
                        d.guardBroken = false;
                        d.bound = false;
                        d.boundExtra = 0;
                        d.pendingSpeedUp = 0;
                        d.actedThisRound = true; // 되살아나며 바로 공격하므로 이번 라운드 차례는 없음
                        d.plannedSkill = null;
                        d.plannedTarget = null;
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
                if (!fresh && u.plannedSkill != null && (u.plannedSkill.hitsWholeRow || (u.plannedTarget != null && u.plannedTarget.IsAlive))) continue;
                // 배운 기술 중 지금 가장 좋은 기술과 그 대상을 정해 둔다 (차례가 오면 그대로 쓴다)
                u.plannedSkill = ChooseSkill(u, false, out var t);
                u.plannedTarget = t;
            }
        }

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
            if (NextActionIsGimmick(u)) return list; // 기믹은 보라 선 (GimmickLineTargets)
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
                if (a.delayed != b.delayed) return a.delayed ? 1 : -1; // 지연: 맨 뒤로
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
                // 지연된 유닛은 지연 안 된 유닛이 모두 움직인 뒤에 (그 안에서는 속도 순)
                if (actor != null && actor.delayed != u.delayed) { if (!u.delayed) { actor = u; best = sp; } continue; }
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
            bool first = firstStrikePending;
            firstStrikePending = false;
            DoActive(actor, first, skill, target);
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
        /// 그 유닛의 다음 행동까지 받는 피해 −50%.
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
                message = $"   {actor.Name} 방어! (다음 행동까지 받는 피해 −{DefendDamageCutPercent}%)" });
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
            if (actor.accuracyDownExtra > 0) actor.accuracyDownExtra--; else actor.accuracyDown = 0;
            if (actor.defenseDownExtra > 0) actor.defenseDownExtra--; else actor.defenseDownPercent = 0;
            if (actor.speedDownExtra > 0) actor.speedDownExtra--; else actor.speedDownPercent = 0;
            if (actor.attackDownExtra > 0) actor.attackDownExtra--; else actor.attackDownPercent = 0;
            ClearBindAfterAction(actor);
            if (actor.markExtra > 0) actor.markExtra--; else actor.ClearMark();
            actor.evasionUp = 0;
            actor.speedUpPercent = 0;
            actor.defenseUpPercent = 0;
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
            if (IsOver) return events;
            RoundEndPassives();
            if (CheckWipe()) return events;
            ReleaseGuardPool();
            if (CheckWipe()) return events;
            if (Round >= safetyMaxRounds) JudgeByHp();
            CheckGimmick();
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
            else if (u.data.learnableActives != null)
            {
                foreach (var a in u.data.learnableActives) if (a != null && !list.Contains(a)) list.Add(a);
            }
            if (list.Count == 0 && u.active != null) list.Add(u.active);
            return list;
        }

        /// <summary>지금 자리에서 이 스킬을 쓸 수 있나 (열 제한).</summary>
        public static bool CanUseNow(BattleUnit u, ActiveSkillData skill) =>
            u != null && skill != null && RowUtil.CanUse(skill.usableRow, u.row) && !TauntBlocks(u, skill);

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

        /// <summary>
        /// 수동 모드에서 이 스킬로 고를 수 있는 적. 스킬의 대상 방식을 따른다.
        ///   전열 우선 · 후열 우선 (HP 최저 · 회피 최고 포함): 그 열의 적 (비었으면 다른 열)
        ///   최대 HP 우선: 모든 적 · 기절/도발 우선: 그런 적, 없으면 전열 우선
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
            if (skill.hitsLine || skill.targetRule == TargetRule.HighestMaxHp || skill.targetRule == TargetRule.AnyRow) return enemies;
            if (skill.targetRule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0) return bound;
            }
            Row first = skill.targetRule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            if (pool.Count == 0) return enemies;
            // 몰이 돌격: 전열 + 묶인 적 (열 상관없이)
            if (skill.targetRule == TargetRule.BoundFirst) return enemies.Where(u => u.row == first || u.bound).ToList();
            return pool;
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
            if (skill.hitsWholeRow || skill.hitsLine) return PickTargets(actor, skill, null).FirstOrDefault();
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
            if (rule == TargetRule.LowHpInfantryFirst)
            {
                var prey = LowHpInfantry(enemies);
                if (prey.Count > 0) return prey.OrderBy(u => u.HpRatio).ThenBy(u => u.slot).First();
            }
            Row first = rule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            if (pool.Count == 0) pool = enemies;
            if (rule == TargetRule.LowestHpFrontFirst) return pool.OrderBy(u => u.hp).ThenBy(u => u.slot).First();
            if (rule == TargetRule.HighestEvasionFrontFirst) return pool.OrderByDescending(u => u.data.stats.evasion).ThenBy(u => u.slot).First();
            return pool.OrderBy(u => u.marked ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
        }

        // ─────────────────────────────────────────────────────
        // 자동 · 적: 배운 기술 중 가장 좋은 것 고르기
        // ─────────────────────────────────────────────────────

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
            foreach (var s in ManualSkills(u))
            {
                if (!CanUseNow(u, s)) continue;
                var pick = AutoTarget(u, s);
                var hits = PickTargets(u, s, pick);
                if (hits.Count == 0) continue;
                float score = 0f;
                foreach (var t in hits) score += ScoreHit(u, s, t, firstStrike);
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
        private static float ScoreHeal(BattleUnit healer, BattleUnit t, int selfHpPercent)
        {
            if (t == null || selfHpPercent <= 0) return 0f;
            float heal = Mathf.Min(healer.maxHp * selfHpPercent / 100f, t.maxHp - t.hp);
            return heal / Mathf.Max(1, t.maxHp) * 100f * (t.HpRatio < 0.4f ? 1.8f : 1f);
        }

        /// <summary>아군에게 쓰는 기술 (응급 처치)의 기대 점수.</summary>
        private static float ScoreAid(BattleUnit u, ActiveSkillData s, BattleUnit t)
        {
            float score = ScoreHeal(u, t, s.healTargetBySelfHpPercent);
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
            float hitP = Mathf.Clamp(Mathf.Clamp((Accuracy(u) - EvasionAgainst(t, u)) * accMul / 100f + (t.marked ? MarkAccuracyBonus : 0), 0f, 100f) - u.accuracyDown, 0f, 100f) / 100f; // 명중↓는 최종 명중률에서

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
            float dmg = Mathf.Max(1f, Attack(u) - def) * pw / 100f * Mathf.Max(1, s.hitCount);
            if (s.vsClass != ClassType.None && t.HasClass(s.vsClass)) dmg *= s.vsClassDamageMultiplier;
            var dm = GetPassive(u, PassiveEffect.DamageMultiplier, PassiveTrigger.SelfAttacking);
            if (dm != null && t.HasClass(dm.targetClass)) dmg *= dm.damageMultiplier;
            if (t.broken) dmg *= 1f + BrokenDamagePercent / 100f;
            if (t.marked) dmg *= 1f + MarkDamagePercent / 100f;
            if (t.defending) dmg *= 1f - DefendDamageCutPercent / 100f;
            dmg *= FasterAttackerDamageFactor(t, u) * BoundDamageFactor(t, u);

            float score = hitP * Mathf.Min(dmg, t.hp) / Mathf.Max(1, t.maxHp) * 100f;
            // 쓰러뜨릴 수 있으면 크게 (+ 추가 행동 · 사기)
            if (dmg >= t.hp)
            {
                score += 60f * hitP;
                if (s.extraActionOnKill) score += 20f * hitP;
                if (s.moraleOnKill > 0) score += 10f * s.moraleOnKill * hitP;
            }
            // 버팀칸: 약점이면 깎임 (무너뜨리면 크게)
            if (!t.broken && t.data.IsWeakTo(u.data.weaponType))
            {
                int chip = s.heavyBreak ? 2 : 1;
                score += hitP * (chip >= t.breakSlots ? 40f : 10f * chip);
            }
            if (s.moraleOnHit > 0) score += 8f * (s.moraleOnHit + (!u.hasActedInBattle ? s.firstActionMoraleBonus : 0)) * hitP;
            // 상태이상
            if (s.stunChance > 0 && !t.stunned && t.stunImmuneUntilRound < Round) score += 30f * StatusChance(t, s.stunChance, false) / 100f * hitP;
            if (s.taunt && t.tauntedBy != u) score += 15f * StatusChance(t, s.tauntChance, true) / 100f * hitP;
            if (s.markChance > 0 && !t.marked) score += 10f * StatusChance(t, s.markChance, false) / 100f * hitP;
            if (s.delayChance > 0 && !t.delayed && t.delayImmuneUntilRound < Round)
                score += (t.actedThisRound ? 6f : 12f) * StatusChance(t, s.delayChance, false) / 100f * hitP;
            if (CanBind(u, s, t)) score += 14f * BindChance(u, t, s) / 100f * hitP;
            if (s.extendBind && t.bound && t.boundExtra == 0) score += 10f * hitP;
            if (s.accuracyDownOnHit > 0 && t.accuracyDown < s.accuracyDownOnHit) score += 5f * AccuracyDownChance(t, s) / 100f * hitP;
            if (s.speedDownOnHit > 0 && t.speedDownPercent < s.speedDownOnHit) score += 5f * hitP;
            if (s.attackDownOnHit > 0 && t.attackDownPercent < s.attackDownOnHit) score += 6f * hitP;
            if (s.extendDebuffChance > 0 && (t.HasStatus || t.marked || t.accuracyDown > 0 || t.defenseDownPercent > 0)) score += 5f * hitP;
            if (s.healLowestBySelfHpPercent > 0) score += ScoreHeal(u, MostHurtAlly(u), s.healLowestBySelfHpPercent);
            return score;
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
        }

        public AttackPreview PreviewAttack(BattleUnit u, ActiveSkillData s, BattleUnit t)
        {
            var p = new AttackPreview();
            if (u == null || s == null || t == null || !t.IsAlive) return p;
            int accMul = s.accuracyMultiplier;
            p.hitChance = Mathf.RoundToInt(Mathf.Clamp(Mathf.Clamp((Accuracy(u) - EvasionAgainst(t, u)) * accMul / 100f + (t.marked ? MarkAccuracyBonus : 0), 0f, 100f) - u.accuracyDown, 0f, 100f));
            float pw = s.physicalPower;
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
            var cm = GetPassive(u, PassiveEffect.ConsumeMark);
            if (cm != null && t.marked) pw *= 1f + cm.value / 100f;
            float def = Defense(t) * Mathf.Max(0f, 1f - s.defenseIgnorePercent / 100f);
            float dmg = Mathf.Max(0f, Attack(u) - def) * pw / 100f;
            if (s.vsClass != ClassType.None && t.HasClass(s.vsClass)) dmg *= s.vsClassDamageMultiplier;
            dmg *= TraitDamageFactor(u, t);
            var bc = GetPassive(u, PassiveEffect.DamagePerBackClass);
            if (bc != null)
            {
                int n = units.Count(x => x.IsAlive && x.team == u.team && x.row == Row.Back && x.HasClass(bc.allyClass));
                int bonus = n * bc.value;
                if (bc.maxValue > 0) bonus = Mathf.Min(bonus, bc.maxValue);
                dmg *= 1f + bonus / 100f;
            }
            if (t.marked) dmg *= 1f + MarkDamagePercent / 100f;
            if (t.broken) dmg *= 1f + BrokenDamagePercent / 100f;
            if (t.defending && t.team != u.team) dmg *= 1f - DefendDamageCutPercent / 100f;
            dmg *= FasterAttackerDamageFactor(t, u) * BoundDamageFactor(t, u);
            int per = s.physicalPower > 0 ? Mathf.Max(1, Mathf.RoundToInt(dmg)) : 0; // 피해 없는 기술 (함성 등)
            p.damage = per * Mathf.Max(1, s.hitCount);
            p.critChance = Mathf.Clamp(Mathf.RoundToInt(CritRate(u)) + s.critBonus + CritVsBound(u, t), 0, 100);
            p.weakness = t.team != u.team && t.data.IsWeakTo(u.data.weaponType);
            p.breakChip = p.weakness && !t.broken ? (s.heavyBreak ? 2 : 1) : 0;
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
            // 명중 감소 · 방어 감소 · 속도 감소 · 표식 · 회피 상승은 이 유닛의 행동 1번이 끝나면 풀린다
            // (물고 늘어지기로 연장된 디버프는 행동 1번 더 남는다)
            if (actor.accuracyDownExtra > 0) actor.accuracyDownExtra--; else actor.accuracyDown = 0;
            if (actor.defenseDownExtra > 0) actor.defenseDownExtra--; else actor.defenseDownPercent = 0;
            if (actor.speedDownExtra > 0) actor.speedDownExtra--; else actor.speedDownPercent = 0;
            if (actor.attackDownExtra > 0) actor.attackDownExtra--; else actor.attackDownPercent = 0;
            ClearBindAfterAction(actor);
            if (actor.markExtra > 0) actor.markExtra--; else actor.ClearMark();
            actor.evasionUp = 0;
            actor.speedUpPercent = 0;
            actor.defenseUpPercent = 0;
            actor.guardBroken = false;
            actor.SyncDebuffs();
            // 베고 막기 (기술): 공격한 뒤 다음 행동까지 방어 상승 (빗나가도)
            if (actor.pendingDefenseUp > 0 && actor.IsAlive && !IsOver)
            {
                actor.defenseUpPercent = actor.pendingDefenseUp;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "방어↑",
                    message = $"   {actor.Name} 방어 +{actor.pendingDefenseUp}% (다음 행동까지)" });
            }
            actor.pendingDefenseUp = 0;
            // 바위 뒤로 (기술): 공격한 뒤 다음 행동까지 회피 상승
            if (actor.pendingEvasionUp > 0 && actor.IsAlive && !IsOver)
            {
                actor.evasionUp = actor.pendingEvasionUp;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "회피↑",
                    message = $"   {actor.Name} 회피 +{actor.pendingEvasionUp} (다음 행동까지)" });
            }
            actor.pendingEvasionUp = 0;
            // 추격 본능: 자신의 행동으로 적을 묶었으면 행동이 끝난 뒤 속도 상승
            if (actor.pendingSpeedUp > 0 && actor.IsAlive && !IsOver) actor.speedUpPercent = Mathf.Max(actor.speedUpPercent, actor.pendingSpeedUp);
            actor.pendingSpeedUp = 0;
            // 치고 빠지기: 공격한 뒤 다음 행동까지 회피 상승
            var hr = GetPassive(actor, PassiveEffect.EvasionUpAfterAttack);
            if (attacked && hr != null && actor.IsAlive && !IsOver)
            {
                actor.evasionUp = hr.value;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = hr.skillName,
                    message = $"   [{hr.skillName}] {actor.Name} 회피 +{hr.value} (다음 행동까지)" });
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
                var ab = GetPassive(actor, PassiveEffect.ActWhileBroken);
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
                RecoverFromBreak(actor);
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
                return false;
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
                var pt = actor.plannedTarget != null && actor.plannedTarget.IsAlive
                    && (actor.plannedTarget.team == actor.team) == (ps != null && ps.targetsAlly) ? actor.plannedTarget : null;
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

            // 정해 둔 대상을 노린다 (도발이 먼저)
            actor.plannedTarget = null;
            var targets = PickTargets(actor, skill, manual ? chosenTarget : planned);
            if (actor.tauntExtra > 0) actor.tauntExtra--; // 물고 늘어지기로 연장된 도발은 한 번 더
            else actor.tauntedBy = null; // 도발은 이 행동 1번으로 풀린다
            if (targets.Count == 0) return false;
            if (skill.targetsAlly)
            {
                DoAid(actor, skill, targets[0]);
                return false; // 공격이 아니므로 '공격한 뒤' 패시브는 발동하지 않음
            }
            int enemiesBefore = units.Count(u => u.IsAlive && u.team != actor.team);
            int brokenBefore = units.Count(u => u.IsAlive && u.team != actor.team && u.broken);
            int targetsHit = 0;
            BattleUnit linkTarget = null; // 연계 사격이 이어 쏠 적 (처음 맞힌 적)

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
                if (!actor.IsAlive) break;
                if (!target.IsAlive) continue;

                int hits = Mathf.Max(1, skill.hitCount);
                for (int h = 0; h < hits; h++)
                {
                    if (!actor.IsAlive || !target.IsAlive) break;
                    string n = hits > 1 ? $" {h + 1}타" : "";
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target, label = skill.skillName,
                        message = $"{actor.Name}{fs} → {skill.skillName}{n} → {target.Name}" });
                    if (ResolveAttack(actor, target, power, acc, skill, false))
                    {
                        if (h == 0) targetsHit++;
                        if (linkTarget == null || !linkTarget.IsAlive) linkTarget = target;
                    }
                    if (IsOver || CheckWipe()) return true;
                }

                // 특정 클래스 상대로 추가 공격
                if (skill.vsClassExtraHitChance > 0 && skill.vsClass != ClassType.None && actor.IsAlive && target.IsAlive
                    && target.HasClass(skill.vsClass) && Roll(skill.vsClassExtraHitChance))
                {
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target, label = "추가 공격",
                        message = $"{actor.Name} → 추가 공격! → {target.Name}" });
                    ResolveAttack(actor, target, power, acc, skill, false);
                    if (IsOver || CheckWipe()) return true;
                }
            }

            // 사격 신호: 이 클래스의 (다른) 아군이 같은 대상을 한 번씩 따라 공격 (연쇄 없음)
            if (skill.followUpClass != ClassType.None && actor.IsAlive && !IsOver)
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
            // 연계 사격 (장궁병 패시브): 전열 아군이 맞힌 적을 이어서 쏜다 (행동 1번에 궁수마다 한 발, 연쇄 없음)
            if (linkTarget != null && linkTarget.IsAlive && actor.row == Row.Front && !IsOver)
            {
                bool wasBroken = linkTarget.broken;
                foreach (var h in units.Where(x => x != actor && x.IsAlive && x.team == actor.team && !x.broken && !x.stunned).ToList())
                {
                    var lp = GetPassive(h, PassiveEffect.Counter, PassiveTrigger.FrontAllyHit);
                    if (lp == null || !TryPassive(h, lp)) continue;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = linkTarget, isCounter = true, label = lp.skillName,
                        message = $"   [{lp.skillName}] {h.Name} → {linkTarget.Name} 이어 쏨" });
                    Add(new BattleEvent { type = BattleEventType.Act, actor = h, target = linkTarget, isCounter = true });
                    ResolveAttack(h, linkTarget, lp.counterPower, lp.counterAccuracyMultiplier, null, true);
                    if (IsOver || CheckWipe()) return true;
                    if (!linkTarget.IsAlive) break;
                }
                // 궁수가 쓰러뜨리거나 무너뜨린 것은 actor의 '한 번 더 행동' 조건에 넣지 않는다
                if (!linkTarget.IsAlive) { enemiesBefore--; if (wasBroken) brokenBefore--; }
                else if (!wasBroken && linkTarget.broken) brokenBefore++;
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
                        ally.evasionUp = Mathf.Max(ally.evasionUp, skill.allyEvasionUp);
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = ally, label = "회피↑",
                            message = $"   [{skill.skillName}] {ally.Name} 회피 +{skill.allyEvasionUp} (다음 행동까지)" });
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
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = xa.skillName,
                    message = $"   [{xa.skillName}] {actor.Name}이(가) 한 번 더 움직인다!" });
                if (manual) PendingExtraActor = actor;
                else DoActiveInner(actor, false, true);
                return true;
            }
            if (skill.extraActionOnKill && !isExtra && enemiesAfter < enemiesBefore && enemiesAfter > 0 && actor.IsAlive && !IsOver)
            {
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = actor, label = "추가 행동",
                    message = $"   [{skill.skillName}] 적을 쓰러뜨려 {actor.Name}이(가) 한 번 더 움직인다!" });
                // 수동 모드: 플레이어가 다시 고른다 (화면이 ActExtra로 이어서)
                if (manual) PendingExtraActor = actor;
                else DoActiveInner(actor, false, true);
            }
            return true;
        }

        // ─────────────────────────────────────────────────────
        // 공격 처리
        // ─────────────────────────────────────────────────────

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
                        Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = minion, label = rc.skillName,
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
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = cover, target = target, label = cp.skillName,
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
            hitChance = Mathf.Clamp(hitChance - attacker.accuracyDown, 0, 100); // 명중↓: 100%로 자른 뒤 최종 명중률에서 %p로 깎음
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
            // 빈틈 찌르기: 방어 % 무시
            if (skill != null && skill.defenseIgnorePercent > 0) def *= Mathf.Max(0f, 1f - skill.defenseIgnorePercent / 100f);

            float pw = power;
            // 약점 사격: 기절 · 도발에 걸린 적이면 위력 상승
            if (skill != null && skill.powerVsStatusBonus > 0 && target.HasStatus)
            {
                pw *= 1f + skill.powerVsStatusBonus / 100f;
                Info($"   [{skill.skillName}] 묶여 있는 적 → 위력 +{skill.powerVsStatusBonus}%");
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
            bool crit = Roll(Mathf.Clamp(critChance, 0, 100));
            if (crit) dmg *= CritMultiplier;

            // 가드
            bool guarded = false, pierced = false;
            var tp = GetPassive(target, PassiveEffect.Guard, PassiveTrigger.SelfAttacked);
            if (tp != null && tp.requireHpAboveHalf && target.HpRatio < 0.5f) tp = null; // 텃세: HP 절반 이상일 때만
            bool unguardable = (skill != null && skill.unguardable && !isCounter) || target.guardBroken; // 방패 꿰기에 맞은 적은 가드 못 함
            bool fortress = FortressOn(target) && target.team != attacker.team; // 엄안 기믹 뒤: 반드시 가드
            bool tempGuard = tp == null && target.guardUpChance > 0; // 가드 패시브가 없어도 방패 세우기 · 대열 정비로 가드
            int guardRoll = fortress ? 100 : tp != null ? GuardChance(target, tp) : target.guardUpChance;
            if ((tp != null || fortress || tempGuard) && target.IsAlive && !unguardable && Roll(Mathf.Clamp(guardRoll, 0, 100)))
            {
                guarded = true;
                var gp = GetPassive(attacker, PassiveEffect.GuardPierce);
                pierced = gp != null;
                if (!pierced)
                {
                    float before = dmg;
                    int reduction = (tp != null ? tp.guardReduction : 50) + (target.HasTrait(TraitId.IronWall) ? TraitTable.IronWallGuard : 0); // 철벽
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
                weakness = weak,
                message = $"   {target.Name} {final} 피해{tags} (남은 HP {target.hp}/{target.maxHp})" });
            TryLastStand(target);

            // 버팀칸 깎기: 약점 무기 −1 (강타면 −2), 치명타 −1. 디버프로는 깎지 않는다
            if (target.IsAlive && target.team != attacker.team && !wasBroken)
            {
                int chip = (weak ? (skill != null && skill.heavyBreak ? 2 : 1) : 0) + (crit ? 1 : 0);
                string why = weak && crit ? "약점 + 치명타" : weak ? (skill != null && skill.heavyBreak ? "약점 강타" : "약점") : "치명타";
                ChipBreak(target, chip, why, attacker.team);
            }
            CheckHalfHpRefill(target);
            CheckEmergencyHeal(target);

            // 버티기: 가드에 성공하면 자신 회복
            if (guarded && !pierced && target.IsAlive)
            {
                var hg = GetPassive(target, PassiveEffect.HealOnGuard);
                if (hg != null) Heal(target, target, target.maxHp * hg.value / 100f, hg.skillName);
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

            // 흔들기: 내가 공격한 적은 다음 행동이 끝날 때까지 방어 감소
            var sh = GetPassive(attacker, PassiveEffect.DefenseDownOnHit);
            if (sh != null && !isCounter && target.IsAlive && target.team != attacker.team && target.defenseDownPercent < sh.value
                && Roll(StatusChance(target, sh.chance, false))) // 12-22: 확률 (흔들기 30%)
            {
                target.defenseDownPercent = sh.value;
                target.defenseDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↓",
                    message = $"   [{sh.skillName}] {target.Name} 방어 -{sh.value}% (다음 행동까지)" });
            }

            // 방패 꿰기: 맞은 적은 다음 행동이 끝날 때까지 가드하지 못한다 (12-22)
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
                && target.accuracyDown < skill.accuracyDownOnHit)
            {
                if (Roll(AccuracyDownChance(target, skill))) // 12-22: 화살비는 50%
                {
                    target.accuracyDown = skill.accuracyDownOnHit;
                    target.accuracyDownExtra = 0;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                        message = $"   [{skill.skillName}] {target.Name} 명중률 -{skill.accuracyDownOnHit}%p (다음 행동까지)" });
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
                if (skill.extendBind && target.bound && target.boundExtra == 0)
                {
                    target.boundExtra = 1;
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
            if (sw != null && !isCounter && target.IsAlive && target.team != attacker.team && target.accuracyDown < sw.value)
            {
                target.accuracyDown = sw.value;
                target.accuracyDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                    message = $"   [{sw.skillName}] {target.Name} 명중률 -{sw.value}%p (다음 행동까지)" });
            }

            // 발목 사격: 맞은 적의 속도 감소 (다음 행동 1번이 끝날 때까지)
            if (skill != null && skill.speedDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && target.speedDownPercent < skill.speedDownOnHit)
            {
                target.speedDownPercent = skill.speedDownOnHit;
                target.speedDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "속도↓",
                    message = $"   [{skill.skillName}] {target.Name} 속도 -{skill.speedDownOnHit}% (다음 행동까지)" });
            }

            // 공격↓: 맞은 적의 공격 감소 (다음 행동 1번이 끝날 때까지, GDD 18.4)
            if (skill != null && skill.attackDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && target.attackDownPercent < skill.attackDownOnHit)
            {
                target.attackDownPercent = skill.attackDownOnHit;
                target.attackDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "공격↓",
                    message = $"   [{skill.skillName}] {target.Name} 공격 -{skill.attackDownOnHit}% (다음 행동까지)" });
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
                    target.markExtra = 0;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "표식",
                        message = $"   [{skill.skillName}] {target.Name}에게 표식! (다음 행동까지 명중률 +{MarkAccuracyBonus}%p · 받는 피해 +{MarkDamagePercent}%)" });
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
                else if (gc != null && TryPassive(target, gc))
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
                p = GetPassive(target, PassiveEffect.Counter, PassiveTrigger.SelfAttackedByClass);
                if (p != null && !attacker.HasClass(p.targetClass)) p = null;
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
        private static int BindChance(BattleUnit attacker, BattleUnit t, ActiveSkillData s)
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
            target.boundExtra = 0;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "묶임!",
                message = $"   [{skill.skillName}] {target.Name} 묶임! (다음 행동까지 회피 불가 · 속도 -{BindSpeedDownPercent}%{(target.PassivesOff ? " · 패시브 발동 안 함" : "")})" });
            // 추격 본능 (패시브): 적이 묶이면 속도 상승
            foreach (var u in units)
            {
                var sp = u.IsAlive && u.team != target.team ? GetPassive(u, PassiveEffect.SpeedUpOnBind) : null;
                if (sp == null) continue;
                if (u == attacker) u.pendingSpeedUp = sp.value; // 자신의 행동 중이면 행동이 끝난 뒤에
                else if (u.speedUpPercent >= sp.value) continue;
                else u.speedUpPercent = sp.value;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, label = sp.skillName,
                    message = $"   [{sp.skillName}] {u.Name} 속도 +{sp.value}% (다음 행동까지)" });
            }
        }

        private void StatusMiss(BattleUnit target, ActiveSkillData skill, string what)
        {
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "MISS",
                message = $"   [{skill.skillName}] {target.Name} {what} 실패" });
        }

        /// <summary>물고 늘어지기: 걸려 있는 디버프마다 확률로 지속을 행동 1번 늘린다 (이미 늘어난 것은 더 안 늘어남).</summary>
        private void ExtendDebuffs(BattleUnit t, ActiveSkillData skill)
        {
            var done = new List<string>();
            int c = skill.extendDebuffChance;
            if (t.stunned && t.stunExtra == 0 && Roll(c)) { t.stunExtra = 1; done.Add("기절"); }
            if (t.tauntedBy != null && t.tauntedBy.IsAlive && t.tauntExtra == 0 && Roll(c)) { t.tauntExtra = 1; done.Add("도발"); }
            if (t.marked && t.markExtra == 0 && Roll(c)) { t.markExtra = 1; done.Add("표식"); }
            if (t.accuracyDown > 0 && t.accuracyDownExtra == 0 && Roll(c)) { t.accuracyDownExtra = 1; done.Add("명중↓"); }
            if (t.defenseDownPercent > 0 && t.defenseDownExtra == 0 && Roll(c)) { t.defenseDownExtra = 1; done.Add("방어↓"); }
            if (t.speedDownPercent > 0 && t.speedDownExtra == 0 && Roll(c)) { t.speedDownExtra = 1; done.Add("속도↓"); }
            if (t.attackDownPercent > 0 && t.attackDownExtra == 0 && Roll(c)) { t.attackDownExtra = 1; done.Add("공격↓"); }
            if (t.bound && t.boundExtra == 0 && Roll(c)) { t.boundExtra = 1; done.Add("묶임"); }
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

        /// <summary>가드 확률 = 가드 패시브 확률 + 자신 가드 확률 ± (켜진 패시브) + 같은 열 아군의 가드 확률 +.</summary>
        private int GuardChance(BattleUnit target, PassiveSkillData guard)
        {
            int chance = guard.chance + target.guardUpChance;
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
            var enemies = units.Where(u => u.IsAlive && u.team != source.team).ToList();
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

                int dmg = Mathf.Max(1, Mathf.RoundToInt(pool * (e.percent > 0 ? e.percent : 100) / 100f));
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

        /// <summary>흘려 베기: 공격을 회피하면 그 적에게 반격. 반격을 피했을 때는 발동하지 않는다.</summary>
        private void EvadeCounter(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (isCounter || IsOver || !attacker.IsAlive) return;
            var p = GetPassive(target, PassiveEffect.Counter, PassiveTrigger.SelfEvaded);
            if (p == null || !TryPassive(target, p)) return;

            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} → {attacker.Name} 반격" });
            Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
            ResolveAttack(target, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
        }

        /// <summary>회피했을 때: 날랜 몸 (속도 상승) · 덤불 엄호 (다른 아군이 그 적을 쏨).</summary>
        private void OnEvaded(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (IsOver || attacker.team == target.team) return;
            var su = GetPassive(target, PassiveEffect.SpeedUpAfterEvade);
            if (su != null && target.IsAlive && target.speedUpPercent < su.value)
            {
                target.speedUpPercent = su.value;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = su.skillName,
                    message = $"   [{su.skillName}] {target.Name} 속도 +{su.value}% (다음 행동까지)" });
            }
            if (isCounter || !attacker.IsAlive) return;
            foreach (var h in units.Where(x => x != target && x.IsAlive && x.team == target.team && !x.broken && !x.stunned).ToList())
            {
                var p = GetPassive(h, PassiveEffect.Counter, PassiveTrigger.AllyEvaded);
                if (p == null || !TryPassive(h, p)) continue;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = attacker, isCounter = true, label = p.skillName,
                    message = $"   [{p.skillName}] {h.Name} → {attacker.Name} 엄호 사격" });
                Add(new BattleEvent { type = BattleEventType.Act, actor = h, target = attacker, isCounter = true });
                ResolveAttack(h, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
                if (!attacker.IsAlive || CheckWipe()) return;
            }
        }

        /// <summary>유장군 기술 위력 (틈 노리기 · 창벽 찌르기 · 급소 저격 · 마무리 찍기). log = 전투 기록에 남김.</summary>
        private float NewPowerFactor(BattleUnit u, BattleUnit t, ActiveSkillData s, bool log)
        {
            float f = 1f;
            if (s.powerVsStrongerBonus > 0 && Attack(t) > Attack(u))
            {
                f *= 1f + s.powerVsStrongerBonus / 100f;
                if (log) Info($"   [{s.skillName}] 나보다 강한 적 → 위력 +{s.powerVsStrongerBonus}%");
            }
            if (s.powerPerSameUnitInRow > 0)
            {
                int n = units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row && x.data == u.data);
                if (n > 0)
                {
                    f *= 1f + n * s.powerPerSameUnitInRow / 100f;
                    if (log) Info($"   [{s.skillName}] 같은 열 {u.data.unitName} {n}명 → 위력 +{n * s.powerPerSameUnitInRow}%");
                }
            }
            if (s.powerVsSlowerBonus > 0 && Speed(t) < Speed(u))
            {
                f *= 1f + s.powerVsSlowerBonus / 100f;
                if (log) Info($"   [{s.skillName}] 나보다 속도가 낮은 적 → 위력 +{s.powerVsSlowerBonus}%");
            }
            if (s.powerVsBoundBonus > 0 && t.bound)
            {
                f *= 1f + s.powerVsBoundBonus / 100f;
                if (log) Info($"   [{s.skillName}] 묶인 적 → 위력 +{s.powerVsBoundBonus}%");
            }
            if (s.powerVsDebuffedBonus > 0 && t.debuffOrder.Count > 0)
            {
                f *= 1f + s.powerVsDebuffedBonus / 100f;
                if (log) Info($"   [{s.skillName}] 디버프 걸린 적 → 위력 +{s.powerVsDebuffedBonus}%");
            }
            if (s.powerVsLastBreakSlot > 0 && !t.broken && t.breakSlots == 1)
            {
                f *= 1f + s.powerVsLastBreakSlot / 100f;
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
                    Heal(u, target, target.maxHp * p.value / 100f, p.skillName);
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
            if (t == null || t.hp > 0 || t.lastStandUsed) return;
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
            if (target.defenseUpPercent >= du.value) return;
            target.defenseUpPercent = du.value;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↑",
                message = $"   [{du.skillName}] {target.Name} 방어 +{du.value}% (다음 행동까지)" });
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
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = h, target = t, label = p.skillName,
                    message = $"   [{p.skillName}] {h.Name} → {t.Name}" });
                HealBySelfHp(h, t, p.value, p.skillName, false);
                return;
            }
        }

        private void Heal(BattleUnit healer, BattleUnit target, float amount, string source)
        {
            float gr = target.HasTrait(TraitId.GoodRecovery) ? 1f + TraitTable.GoodRecoveryHeal / 100f : 1f; // 회복 체질
            int heal = Mathf.Max(0, Mathf.RoundToInt(amount * gr));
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
        private static PassiveSkillData GetPassive(BattleUnit u, PassiveEffect effect, PassiveTrigger? trigger = null)
        {
            if (u.PassivesOff) return null; // 묶임: 패시브가 발동하지 않는다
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
                var row = enemies.Where(u => u.row == firstRow).ToList();
                if (row.Count == 0) row = enemies;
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
                : PickTarget(actor, skill.targetRule);
            if (t != null) list.Add(t);
            return list;
        }

        private BattleUnit PickTarget(BattleUnit actor, TargetRule rule)
        {
            var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
            if (enemies.Count == 0) return null;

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

            Row first = rule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            if (pool.Count == 0) pool = enemies;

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
            Add(new BattleEvent { type = BattleEventType.BattleEnd, message = ResultText(false) });
            return true;
        }

        private void JudgeByHp()
        {
            float ally  = HpRatio(Team.Ally);
            float enemy = HpRatio(Team.Enemy);
            Result = ally > enemy ? BattleResult.AllyWin : enemy > ally ? BattleResult.EnemyWin : BattleResult.Draw;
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
