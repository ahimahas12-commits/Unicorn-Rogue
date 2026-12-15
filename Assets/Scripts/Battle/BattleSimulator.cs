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
    /// - 피로도: fatigueInterval 라운드마다 전원 공격 +step%, 방어 -step%, 회복력 -step%.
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
        public const int MarkDamagePercent = 10;

        public readonly List<BattleUnit> units = new List<BattleUnit>();

        // 피로도
        public int fatigueInterval = 2;
        public int fatigueStepPercent = 20;
        public int safetyMaxRounds = 50;

        public int FatigueStage => fatigueInterval > 0 ? Round / fatigueInterval : 0;
        public float AttackMultiplier  => 1f + FatigueStage * fatigueStepPercent / 100f;
        public float DefenseMultiplier => Mathf.Max(0f, 1f - FatigueStage * fatigueStepPercent / 100f);
        public float HealMultiplier    => Mathf.Max(0f, 1f - FatigueStage * fatigueStepPercent / 100f);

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
            u.data.stats.attack * SmallSquadFactor(u) * LargeSquadFactor(u) * u.SelfFactor(1) * (1f + u.attackUpPercent / 100f)
            * TraitFactor(u, TraitTable.ATK) * TraitAttackFactor(u) * RowCrowdFactor(u, true);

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
            + TraitFlat(u, TraitTable.ACC) + RearCommandBonus(u) - u.accuracyDown;

        public float Evasion(BattleUnit u)
        {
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

        public float CritRate(BattleUnit u) =>
            u.data.stats.critRate * u.SelfFactor(5) * TraitFactor(u, TraitTable.CRIT) + TraitFlat(u, TraitTable.CRIT);

        public float Defense(BattleUnit u)
        {
            float d = u.data.stats.defense * SmallSquadFactor(u) * u.SelfFactor(2) * TraitFactor(u, TraitTable.DEF);
            // 의형제: 같은 열 같은 병종 다른 아군 1명마다 방어 +
            if (u.HasTrait(TraitId.SwornBrother))
            {
                int n = units.Count(x => x != u && x.IsAlive && x.team == u.team && x.row == u.row && (x.data.classTypes & u.data.classTypes) != 0);
                d *= 1f + n * TraitTable.SwornBrotherDef / 100f;
            }
            if (u.defenseDownPercent > 0) d *= Mathf.Max(0f, 1f - u.defenseDownPercent / 100f); // 흔들기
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
            return d;
        }

        public float Speed(BattleUnit u)
        {
            float s = u.data.stats.speed * SmallSquadFactor(u) * u.SelfFactor(6) * TraitFactor(u, TraitTable.SPD);
            var su = GetPassive(u, PassiveEffect.SpeedUp);
            if (su != null) s *= 1f + su.value / 100f;
            if (u.speedDownPercent > 0) s *= Mathf.Max(0f, 1f - u.speedDownPercent / 100f); // 발목 사격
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
            if (u.traits.Count == 0) return 1f;
            u.TraitStat(stat, out int pct, out _);
            return Mathf.Max(0f, 1f + pct / 100f);
        }

        /// <summary>특성의 항상 적용 자신 능력치 더하기 (명중 · 회피 · 치명).</summary>
        private static int TraitFlat(BattleUnit u, int stat)
        {
            if (u.traits.Count == 0) return 0;
            u.TraitStat(stat, out _, out int flat);
            return flat;
        }

        /// <summary>상황에 따라 바뀌는 특성 공격 배율 (배수진 · 늦깎이 · 복수심 · 외톨이 · 충성).</summary>
        private float TraitAttackFactor(BattleUnit u)
        {
            if (u.traits.Count == 0) return 1f;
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

        /// <summary>끈기: 피로도 영향을 줄인다 (1 = 그대로).</summary>
        private float FatigueScale(BattleUnit u) => u != null && u.HasTrait(TraitId.Grit) ? TraitTable.GritFatiguePercent / 100f : 1f;

        private float AttackMul(BattleUnit u) => 1f + (AttackMultiplier - 1f) * FatigueScale(u);
        private float DefenseMul(BattleUnit u) => 1f - (1f - DefenseMultiplier) * FatigueScale(u);
        private float HealMul(BattleUnit u) => 1f - (1f - HealMultiplier) * FatigueScale(u);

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
            if (taunt && target.HasTrait(TraitId.HotBlooded)) chance += TraitTable.HotBloodedTaunt;
            if (target.HasTrait(TraitId.Calm)) chance = chance * TraitTable.CalmPercent / 100;
            return chance;
        }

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
                if (e.type == LeaderEffectType.GuardPoolCounter || e.type == LeaderEffectType.MarkFocus)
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

        /// <summary>새 라운드 시작: 라운드 수 · 피로 · 라운드 상태 초기화.</summary>
        public List<BattleEvent> StartRound()
        {
            events = new List<BattleEvent>();
            if (IsOver) return events;

            Round++;
            RoundOpen = true;
            PendingExtraActor = null;
            string fatigue = FatigueStage > 0
                ? $" (피로: 공격 +{FatigueStage * fatigueStepPercent}% · 방어 -{FatigueStage * fatigueStepPercent}% · 회복력 -{FatigueStage * fatigueStepPercent}%)"
                : "";
            Add(new BattleEvent { type = BattleEventType.RoundStart, message = $"── {Round} 라운드 ──{fatigue}" });
            if (!prepared) Prepare();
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
            return events;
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
            return events;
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
            else if (u.data.learnableActives != null)
            {
                foreach (var a in u.data.learnableActives) if (a != null && !list.Contains(a)) list.Add(a);
            }
            if (list.Count == 0 && u.active != null) list.Add(u.active);
            return list;
        }

        /// <summary>지금 자리에서 이 스킬을 쓸 수 있나 (열 제한).</summary>
        public static bool CanUseNow(BattleUnit u, ActiveSkillData skill) =>
            u != null && skill != null && RowUtil.CanUse(skill.usableRow, u.row);

        /// <summary>
        /// 플레이어가 직접 고르는 차례인가: 아군 · 살아 있음 · 기절 아님 · 지금 열에서 쓸 수 있는 스킬이 있음.
        /// (아니면 규칙대로 처리 → 기절 · 대기)
        /// </summary>
        public bool NeedsManualChoice(BattleUnit u)
        {
            if (u == null || u.team != Team.Ally || !u.IsAlive || u.stunned || IsOver) return false;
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
            if (skill.hitsWholeRow) return PickTargets(actor, skill, null);
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team ? actor.tauntedBy : null;
            if (taunter != null) return new List<BattleUnit> { taunter };
            if (skill.hitsLine || skill.targetRule == TargetRule.HighestMaxHp) return enemies;
            if (skill.targetRule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0) return bound;
            }
            Row first = skill.targetRule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            return pool.Count > 0 ? pool : enemies;
        }

        /// <summary>자동 모드였다면 노렸을 적 (수동 모드 키보드 커서의 처음 자리). 무작위를 쓰지 않는다.</summary>
        public BattleUnit AutoTarget(BattleUnit actor, ActiveSkillData skill)
        {
            if (actor == null || skill == null) return null;
            var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
            if (enemies.Count == 0) return null;
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive && actor.tauntedBy.team != actor.team ? actor.tauntedBy : null;
            if (taunter != null && !skill.hitsWholeRow) return taunter;
            if (skill.hitsWholeRow || skill.hitsLine) return PickTargets(actor, skill, null).FirstOrDefault();
            var rule = skill.targetRule;
            if (rule == TargetRule.HighestMaxHp) return enemies.OrderByDescending(u => u.maxHp).ThenBy(u => u.slot).First();
            if (rule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0)
                    return bound.OrderBy(u => u.row == Row.Front ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
            }
            Row first = rule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            if (pool.Count == 0) pool = enemies;
            if (rule == TargetRule.LowestHpFrontFirst) return pool.OrderBy(u => u.hp).ThenBy(u => u.slot).First();
            if (rule == TargetRule.HighestEvasionFrontFirst) return pool.OrderByDescending(u => u.data.stats.evasion).ThenBy(u => u.slot).First();
            return pool.OrderBy(u => u.marked ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
        }

        /// <summary>이 적을 고르면 실제로 맞는 적들 (열 전체 · 가로줄 공격 미리 보기).</summary>
        public List<BattleUnit> PreviewTargets(BattleUnit actor, ActiveSkillData skill, BattleUnit chosen) =>
            PickTargets(actor, skill, chosen);

        private void DoActive(BattleUnit actor, bool firstStrike, ActiveSkillData chosenSkill = null, BattleUnit chosenTarget = null)
        {
            actor.actedThisRound = true;
            bool attacked = DoActiveInner(actor, firstStrike, false, chosenSkill, chosenTarget);
            // 명중 감소 · 방어 감소 · 속도 감소 · 표식 · 회피 상승은 이 유닛의 행동 1번이 끝나면 풀린다
            // (물고 늘어지기로 연장된 디버프는 행동 1번 더 남는다)
            if (actor.accuracyDownExtra > 0) actor.accuracyDownExtra--; else actor.accuracyDown = 0;
            if (actor.defenseDownExtra > 0) actor.defenseDownExtra--; else actor.defenseDownPercent = 0;
            if (actor.speedDownExtra > 0) actor.speedDownExtra--; else actor.speedDownPercent = 0;
            if (actor.markExtra > 0) actor.markExtra--; else actor.ClearMark();
            actor.evasionUp = 0;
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
            bool manual = chosenSkill != null;
            var skill = manual ? chosenSkill : actor.active;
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

            var targets = PickTargets(actor, skill, manual ? chosenTarget : null);
            if (actor.tauntExtra > 0) actor.tauntExtra--; // 물고 늘어지기로 연장된 도발은 한 번 더
            else actor.tauntedBy = null; // 도발은 이 행동 1번으로 풀린다
            if (targets.Count == 0) return false;
            int enemiesBefore = units.Count(u => u.IsAlive && u.team != actor.team);
            int targetsHit = 0;

            int power = skill.physicalPower + (firstStrike ? skill.firstStrikePowerBonus : 0);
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
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target,
                        message = $"{actor.Name}{fs} → {skill.skillName}{n} → {target.Name}" });
                    if (ResolveAttack(actor, target, power, acc, skill, false) && h == 0) targetsHit++;
                    if (IsOver || CheckWipe()) return true;
                }

                // 특정 클래스 상대로 추가 공격
                if (skill.vsClassExtraHitChance > 0 && skill.vsClass != ClassType.None && actor.IsAlive && target.IsAlive
                    && target.HasClass(skill.vsClass) && Roll(skill.vsClassExtraHitChance))
                {
                    Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target,
                        message = $"{actor.Name} → 추가 공격! → {target.Name}" });
                    ResolveAttack(actor, target, power, acc, skill, false);
                    if (IsOver || CheckWipe()) return true;
                }
            }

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
            // 내려찍기: 이 행동으로 적을 쓰러뜨리면 바로 한 번 더 (연속으로는 1번만)
            int enemiesAfter = units.Count(u => u.IsAlive && u.team != actor.team);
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
            float evasion = Evasion(target);
            var ev = GetPassive(target, PassiveEffect.EvasionVsWeapon);
            if (ev != null && ev.weaponType == attacker.data.weaponType) evasion += ev.value;
            int hitChance = Mathf.RoundToInt((Accuracy(attacker) - evasion) * (accMultiplier / 100f));
            if (target.marked) hitChance += MarkAccuracyBonus; // 표식: 명중률 +20%p
            hitChance = Mathf.Clamp(hitChance, 0, 100);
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
                OnAttacked(target);
                EvadeCounter(attacker, target, isCounter);
                TriggerAllyCounters(attacker, target, isCounter, false);
                return false;
            }

            // 공격력 (조홍: 다른 기병 수만큼)
            float atk = Attack(attacker) * AttackMul(attacker);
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
            float def = Defense(target) * DefenseMul(target);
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

            // 치명타 (조홍 리더 효과: 정해진 라운드 동안 확정)
            int critChance = Mathf.RoundToInt(CritRate(attacker)) + (skill != null && !isCounter ? skill.critBonus : 0);
            var ce = LeaderEffect(attacker.team, LeaderEffectType.ClassCritVsClass);
            if (ce != null && Round >= ce.fromRound && Round <= ce.toRound && attacker.HasClass(ce.allyClass) && target.HasClass(ce.targetClass))
                critChance = Mathf.Max(critChance, ce.percent);
            bool crit = Roll(Mathf.Clamp(critChance, 0, 100));
            if (crit) dmg *= CritMultiplier;

            // 가드
            bool guarded = false, pierced = false;
            var tp = GetPassive(target, PassiveEffect.Guard, PassiveTrigger.SelfAttacked);
            bool unguardable = skill != null && skill.unguardable && !isCounter;
            if (tp != null && target.IsAlive && !unguardable && Roll(Mathf.Clamp(GuardChance(target, tp), 0, 100)))
            {
                guarded = true;
                var gp = GetPassive(attacker, PassiveEffect.GuardPierce);
                pierced = gp != null;
                if (!pierced)
                {
                    float before = dmg;
                    int reduction = tp.guardReduction + (target.HasTrait(TraitId.IronWall) ? TraitTable.IronWallGuard : 0); // 철벽
                    dmg *= Mathf.Max(0, 100 - reduction) / 100f;
                    guardCount[(int)target.team]++;
                    if (LeaderEffect(target.team, LeaderEffectType.GuardPoolCounter) != null)
                        guardPool[(int)target.team] += before - dmg; // 농성 반격에 모은다
                }
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = tp.skillName,
                    message = pierced ? $"   [{tp.skillName}] 발동 — 하지만 [{gp.skillName}]로 가드 무시!" : $"   [{tp.skillName}] 발동" });
            }
            if (coverReduction > 0) dmg *= (100 - coverReduction) / 100f;

            int final = Mathf.Max(1, Mathf.RoundToInt(dmg));
            target.hp = Mathf.Max(0, target.hp - final);

            string tags = (crit ? " 치명타!" : "") + (guarded ? (pierced ? " 가드 무시!" : " 가드!") : "");
            Add(new BattleEvent { type = BattleEventType.Hit, actor = attacker, target = target, damage = final,
                hpAfter = target.hp, maxHpAfter = target.maxHp, critical = crit, guarded = guarded && !pierced, isCounter = isCounter,
                message = $"   {target.Name} {final} 피해{tags} (남은 HP {target.hp}/{target.maxHp})" });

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
            if (sh != null && !isCounter && target.IsAlive && target.team != attacker.team && target.defenseDownPercent < sh.value)
            {
                target.defenseDownPercent = sh.value;
                target.defenseDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "방어↓",
                    message = $"   [{sh.skillName}] {target.Name} 방어 -{sh.value}% (다음 행동까지)" });
            }

            // 화살비: 맞은 적의 명중 감소 (다음 행동 1번이 끝날 때까지)
            if (skill != null && skill.accuracyDownOnHit > 0 && !isCounter && target.IsAlive && target.team != attacker.team
                && target.accuracyDown < skill.accuracyDownOnHit)
            {
                target.accuracyDown = skill.accuracyDownOnHit;
                target.accuracyDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                    message = $"   [{skill.skillName}] {target.Name} 명중 -{skill.accuracyDownOnHit} (다음 행동까지)" });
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

            // 모래 바람 (패시브): 내가 맞힌 적의 명중 감소 (다음 행동 1번이 끝날 때까지)
            var sw = GetPassive(attacker, PassiveEffect.AccuracyDownOnHit);
            if (sw != null && !isCounter && target.IsAlive && target.team != attacker.team && target.accuracyDown < sw.value)
            {
                target.accuracyDown = sw.value;
                target.accuracyDownExtra = 0;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = "명중↓",
                    message = $"   [{sw.skillName}] {target.Name} 명중 -{sw.value} (다음 행동까지)" });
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

            OnAttacked(target);
            if (!target.IsAlive)
            {
                OnDeath(target);
                // 처치 보너스 (조인)
                if (skill != null && skill.healOnKillPercent > 0 && attacker.IsAlive)
                    Heal(attacker, attacker, attacker.maxHp * skill.healOnKillPercent / 100f, skill.skillName);
                // 약탈 (패시브)
                var hk = GetPassive(attacker, PassiveEffect.HealOnKill);
                if (hk != null && attacker.IsAlive && target.team != attacker.team)
                    Heal(attacker, attacker, attacker.maxHp * hk.value / 100f, hk.skillName);
            }

            TriggerAllyCounters(attacker, target, isCounter, guarded);
            return true;
        }

        /// <summary>디버프가 걸리지 않았을 때: 맞은 유닛 위에 MISS.</summary>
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
            if (done.Count == 0) return;
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = t, label = "연장",
                message = $"   [{skill.skillName}] {t.Name} {string.Join(" · ", done)} 연장 (행동 1번 더)" });
        }

        /// <summary>광폭: 공격받을 때마다 공격 +value% (최대 maxValue%). '항상' 패시브라 횟수 제한 없음.</summary>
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
            int chance = guard.chance;
            foreach (var p in target.passives) if (p != null) chance += p.selfGuardChance;
            if (target.HasTrait(TraitId.ShieldSkill)) chance += TraitTable.ShieldSkillGuard; // 방패 숙련
            foreach (var u in units)
            {
                if (u == target || !u.IsAlive || u.team != target.team || u.row != target.row) continue;
                foreach (var p in u.passives)
                    if (p != null && p.effect == PassiveEffect.GuardChanceAura && RowUtil.CanUse(p.usableRow, u.row)) chance += p.value;
            }
            return chance;
        }

        /// <summary>농성 반격 (리더 효과): 이 라운드에 가드로 막은 피해를 적 하나(전열 우선, 가운데 줄부터)에게 돌려준다. 방어 무시.</summary>
        private void ReleaseGuardPool()
        {
            foreach (Team team in new[] { Team.Ally, Team.Enemy })
            {
                float pool = guardPool[(int)team];
                guardPool[(int)team] = 0f;
                var e = LeaderEffect(team, LeaderEffectType.GuardPoolCounter);
                var leader = Leader(team);
                if (e == null || leader == null || pool < 1f) continue;

                var enemies = units.Where(u => u.IsAlive && u.team != team).ToList();
                if (enemies.Count == 0) continue;
                var pick = enemies.Where(u => u.row == Row.Front).ToList();
                if (pick.Count == 0) pick = enemies;
                var target = pick.OrderBy(u => Mathf.Abs(u.slot - 1)).ThenBy(u => u.slot).First();

                int dmg = Mathf.Max(1, Mathf.RoundToInt(pool * (e.percent > 0 ? e.percent : 100) / 100f));
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = leader, target = target, label = e.effectName,
                    message = $"[리더 효과] {e.effectName}! 막아낸 피해 {Mathf.RoundToInt(pool)} → {target.Name}" });
                Add(new BattleEvent { type = BattleEventType.Act, actor = leader, target = target, isCounter = true });
                target.hp = Mathf.Max(0, target.hp - dmg);
                Add(new BattleEvent { type = BattleEventType.Hit, actor = leader, target = target, damage = dmg,
                    hpAfter = target.hp, maxHpAfter = target.maxHp, isCounter = true,
                    message = $"   {target.Name} {dmg} 피해 (남은 HP {target.hp}/{target.maxHp})" });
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
            // 인내: 라운드가 끝날 때 자신 HP 회복
            foreach (var u in units)
                if (u.IsAlive && u.hp < u.maxHp && u.HasTrait(TraitId.Endurance))
                    Heal(u, u, u.maxHp * TraitTable.EnduranceHeal / 100f, "인내");
        }

        private void Heal(BattleUnit healer, BattleUnit target, float amount, string source)
        {
            float gr = target.HasTrait(TraitId.GoodRecovery) ? 1f + TraitTable.GoodRecoveryHeal / 100f : 1f; // 회복 체질
            int heal = Mathf.Max(0, Mathf.RoundToInt(amount * HealMul(target) * gr));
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
            foreach (var p in u.passives)
                if (p != null && p.effect == effect && (trigger == null || p.trigger == trigger.Value) && RowUtil.CanUse(p.usableRow, u.row))
                    return p;
            return null;
        }

        private bool TryPassive(BattleUnit owner, PassiveSkillData p)
        {
            if (p == null || !owner.IsAlive) return false;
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

            if (rule == TargetRule.StatusFirst)
            {
                var bound = enemies.Where(u => u.HasStatus).ToList();
                if (bound.Count > 0)
                    return bound.OrderBy(u => u.row == Row.Front ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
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

        private void Add(BattleEvent e) => events.Add(e);
    }
}
