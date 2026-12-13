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
    /// - 확률 패시브는 한 유닛당 라운드마다 최대 maxPassivePerRound번. '항상' 패시브, 100% 공격 보조 패시브, 회피 반격은 횟수에 안 셈.
    /// - 리더 효과는 리더가 살아 있을 때만 적용된다.
    /// </summary>
    public class BattleSimulator
    {
        public const float CritMultiplier = 1.5f;

        public readonly List<BattleUnit> units = new List<BattleUnit>();
        public int maxPassivePerRound = 2;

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

        public BattleUnit AddUnit(UnitData data, Team team, Row row, int slot, ActiveSkillData active, PassiveSkillData passive,
            SquadMember member, float hpRatio)
        {
            if (data == null || hpRatio <= 0f) return null;
            var u = new BattleUnit(data, team, row, slot, active, passive, member, hpRatio);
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

        public float Attack(BattleUnit u) =>
            u.data.stats.attack * SmallSquadFactor(u) * LargeSquadFactor(u) * (1f + u.attackUpPercent / 100f);

        public float Accuracy(BattleUnit u) => u.data.stats.accuracy * LargeSquadFactor(u);

        public float Defense(BattleUnit u)
        {
            float d = u.data.stats.defense * SmallSquadFactor(u);
            var e = LeaderEffect(u.team, LeaderEffectType.ClassDefenseUp);
            if (e != null && u.HasClass(e.allyClass)) d *= 1f + e.percent / 100f;
            return d;
        }

        public float Speed(BattleUnit u)
        {
            float s = u.data.stats.speed * SmallSquadFactor(u);
            if (HasPassive(u, PassiveEffect.SpeedUp)) s *= 1f + u.passive.value / 100f;
            return s;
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

        public List<BattleEvent> RunRound()
        {
            events = new List<BattleEvent>();
            if (IsOver) return events;

            Round++;
            foreach (var u in units) u.passiveUsedThisRound = 0;
            string fatigue = FatigueStage > 0
                ? $" (피로: 공격 +{FatigueStage * fatigueStepPercent}% · 방어 -{FatigueStage * fatigueStepPercent}% · 회복력 -{FatigueStage * fatigueStepPercent}%)"
                : "";
            Add(new BattleEvent { type = BattleEventType.RoundStart, message = $"── {Round} 라운드 ──{fatigue}" });
            if (!prepared) Prepare();

            // 행동속도 순 (같으면 무작위)
            var order = units.Where(u => u.IsAlive)
                             .Select(u => new { u, speed = Speed(u), tie = rng.Next() })
                             .OrderByDescending(x => x.speed)
                             .ThenBy(x => x.tie)
                             .Select(x => x.u)
                             .ToList();

            for (int i = 0; i < order.Count; i++)
            {
                var actor = order[i];
                if (!actor.IsAlive) continue;
                DoActive(actor, i == 0);
                if (CheckWipe()) return events;
            }

            RoundEndPassives();
            if (CheckWipe()) return events;

            if (Round >= safetyMaxRounds) JudgeByHp();
            return events;
        }

        private void DoActive(BattleUnit actor, bool firstStrike)
        {
            var skill = actor.active;
            if (skill == null)
            {
                Add(new BattleEvent { type = BattleEventType.Skip, actor = actor, message = $"{actor.Name}: 액티브 스킬 없음 — 대기" });
                return;
            }
            if (!RowUtil.CanUse(skill.usableRow, actor.row))
            {
                Add(new BattleEvent { type = BattleEventType.Skip, actor = actor,
                    message = $"{actor.Name}: {skill.skillName}은(는) {RowUtil.ToKorean(actor.row)}에서 쓸 수 없음 — 대기" });
                return;
            }

            var target = PickTarget(actor, skill.targetRule);
            if (target == null) return;

            int power = skill.physicalPower + (firstStrike ? skill.firstStrikePowerBonus : 0);
            int acc   = skill.accuracyMultiplier + (firstStrike ? skill.firstStrikeAccuracyBonus : 0);
            string fs = firstStrike ? " (선공)" : "";

            int hits = Mathf.Max(1, skill.hitCount);
            for (int h = 0; h < hits; h++)
            {
                if (!actor.IsAlive || !target.IsAlive) break;
                string n = hits > 1 ? $" {h + 1}타" : "";
                Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target,
                    message = $"{actor.Name}{fs} → {skill.skillName}{n} → {target.Name}" });
                ResolveAttack(actor, target, power, acc, skill, false);
                if (IsOver || CheckWipe()) return;
            }

            // 특정 클래스 상대로 추가 공격
            if (skill.vsClassExtraHitChance > 0 && skill.vsClass != ClassType.None && actor.IsAlive && target.IsAlive
                && target.HasClass(skill.vsClass) && Roll(skill.vsClassExtraHitChance))
            {
                Add(new BattleEvent { type = BattleEventType.Act, actor = actor, target = target,
                    message = $"{actor.Name} → 추가 공격! → {target.Name}" });
                ResolveAttack(actor, target, power, acc, skill, false);
            }

            // 광폭: 쌓인 공격 상승은 자신의 공격이 끝나면 원래대로
            if (actor.attackUpPercent > 0 && actor.IsAlive && actor.passive != null)
            {
                actor.attackUpPercent = 0;
                Info($"   [{actor.passive.skillName}] {actor.Name}의 공격 상승이 원래대로 돌아왔다");
            }
        }

        // ─────────────────────────────────────────────────────
        // 공격 처리
        // ─────────────────────────────────────────────────────

        private void ResolveAttack(BattleUnit attacker, BattleUnit target, int power, int accMultiplier, ActiveSkillData skill, bool isCounter)
        {
            // 대신 맞기 (같은 열 아군이 막아선다)
            int coverReduction = 0;
            if (!isCounter)
            {
                var cover = FindCover(target);
                if (cover != null)
                {
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = cover, target = target, label = cover.passive.skillName,
                        message = $"   [{cover.passive.skillName}] {cover.Name}이(가) {target.Name} 대신 공격을 받는다" });
                    target = cover;
                    coverReduction = cover.passive.guardReduction;
                }
            }

            var a = attacker.data.stats;
            var d = target.data.stats;

            // 명중
            int evasion = d.evasion;
            if (HasPassive(target, PassiveEffect.EvasionVsWeapon) && target.passive.weaponType == attacker.data.weaponType)
                evasion += target.passive.value;
            int hitChance = Mathf.Clamp(Mathf.RoundToInt((Accuracy(attacker) - evasion) * (accMultiplier / 100f)), 0, 100);
            if (!Roll(hitChance))
            {
                Add(new BattleEvent { type = BattleEventType.Miss, actor = attacker, target = target, isCounter = isCounter,
                    message = $"   빗나감! (명중률 {hitChance}%)" });
                OnAttacked(target);
                EvadeCounter(attacker, target, isCounter);
                TriggerAllyCounters(attacker, target, isCounter, false);
                return;
            }

            // 공격력 (조홍: 다른 기병 수만큼)
            float atk = Attack(attacker) * AttackMultiplier;
            var ap = attacker.passive;
            if (HasPassive(attacker, PassiveEffect.AttackPerAlly) && ap.trigger == PassiveTrigger.SelfAttacking)
            {
                int n = units.Count(u => u != attacker && u.team == attacker.team && u.IsAlive && u.HasClass(ap.allyClass));
                if (n > 0 && TryPassive(attacker, ap))
                {
                    atk *= 1f + n * ap.value / 100f;
                    Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, label = ap.skillName,
                        message = $"   [{ap.skillName}] 아군 {n}기 → 공격 +{n * ap.value}%" });
                }
            }
            float def = Defense(target) * DefenseMultiplier;

            float pw = power;
            // 조운: 적 HP가 많이 남아 있을수록 위력 상승
            if (HasPassive(attacker, PassiveEffect.PowerByTargetHp) && TryPassive(attacker, ap))
            {
                float bonus = ap.value * target.HpRatio;
                pw *= 1f + bonus / 100f;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, label = ap.skillName,
                    message = $"   [{ap.skillName}] 위력 +{Mathf.RoundToInt(bonus)}%" });
            }

            float dmg = Mathf.Max(0f, atk - def) * (pw / 100f);

            // 패시브: 특정 클래스 대상 피해 배율
            if (HasPassive(attacker, PassiveEffect.DamageMultiplier) && ap.trigger == PassiveTrigger.SelfAttacking
                && target.HasClass(ap.targetClass) && TryPassive(attacker, ap))
            {
                dmg *= ap.damageMultiplier;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = attacker, target = target, label = ap.skillName,
                    message = $"   [{ap.skillName}] 피해 ×{ap.damageMultiplier}" });
            }
            // 액티브: 특정 클래스 대상 피해 배율
            if (skill != null && skill.vsClass != ClassType.None && target.HasClass(skill.vsClass)
                && !Mathf.Approximately(skill.vsClassDamageMultiplier, 1f))
                dmg *= skill.vsClassDamageMultiplier;

            // 치명타 (조홍 리더 효과: 정해진 라운드 동안 확정)
            int critChance = a.critRate;
            var ce = LeaderEffect(attacker.team, LeaderEffectType.ClassCritVsClass);
            if (ce != null && Round >= ce.fromRound && Round <= ce.toRound && attacker.HasClass(ce.allyClass) && target.HasClass(ce.targetClass))
                critChance = Mathf.Max(critChance, ce.percent);
            bool crit = Roll(Mathf.Clamp(critChance, 0, 100));
            if (crit) dmg *= CritMultiplier;

            // 가드
            bool guarded = false, pierced = false;
            var tp = target.passive;
            if (tp != null && tp.trigger == PassiveTrigger.SelfAttacked && tp.effect == PassiveEffect.Guard && TryPassive(target, tp))
            {
                guarded = true;
                pierced = HasPassive(attacker, PassiveEffect.GuardPierce);
                if (!pierced) dmg *= (100 - tp.guardReduction) / 100f;
                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = tp.skillName,
                    message = pierced ? $"   [{tp.skillName}] 발동 — 하지만 [{ap.skillName}]로 가드 무시!" : $"   [{tp.skillName}] 발동" });
            }
            if (coverReduction > 0) dmg *= (100 - coverReduction) / 100f;

            int final = Mathf.Max(1, Mathf.RoundToInt(dmg));
            target.hp = Mathf.Max(0, target.hp - final);

            string tags = (crit ? " 치명타!" : "") + (guarded ? (pierced ? " 가드 무시!" : " 가드!") : "");
            Add(new BattleEvent { type = BattleEventType.Hit, actor = attacker, target = target, damage = final,
                hpAfter = target.hp, maxHpAfter = target.maxHp, critical = crit, guarded = guarded && !pierced, isCounter = isCounter,
                message = $"   {target.Name} {final} 피해{tags} (남은 HP {target.hp}/{target.maxHp})" });

            OnAttacked(target);
            if (!target.IsAlive)
            {
                OnDeath(target);
                // 처치 보너스 (조인)
                if (skill != null && skill.healOnKillPercent > 0 && attacker.IsAlive)
                    Heal(attacker, attacker, attacker.maxHp * skill.healOnKillPercent / 100f, skill.skillName);
            }

            TriggerAllyCounters(attacker, target, isCounter, guarded);
        }

        /// <summary>광폭: 공격받을 때마다 공격 +value% (최대 maxValue%). '항상' 패시브라 횟수 제한 없음.</summary>
        private void OnAttacked(BattleUnit target)
        {
            if (!target.IsAlive || !HasPassive(target, PassiveEffect.AttackUpWhenHit)) return;
            var p = target.passive;
            int max = p.maxValue > 0 ? p.maxValue : int.MaxValue;
            if (target.attackUpPercent >= max) return;
            target.attackUpPercent = Mathf.Min(max, target.attackUpPercent + p.value);
            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} 공격 +{target.attackUpPercent}%" });
        }

        /// <summary>흘려 베기: 공격을 회피하면 그 적에게 반격. 반격을 피했을 때는 발동하지 않는다.</summary>
        private void EvadeCounter(BattleUnit attacker, BattleUnit target, bool isCounter)
        {
            if (isCounter || IsOver || !attacker.IsAlive) return;
            var p = target.passive;
            if (p == null || p.trigger != PassiveTrigger.SelfEvaded || p.effect != PassiveEffect.Counter || !TryPassive(target, p)) return;

            Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = target, target = attacker, isCounter = true, label = p.skillName,
                message = $"   [{p.skillName}] {target.Name} → {attacker.Name} 반격" });
            Add(new BattleEvent { type = BattleEventType.Act, actor = target, target = attacker, isCounter = true });
            ResolveAttack(target, attacker, p.counterPower, p.counterAccuracyMultiplier, null, true);
        }

        /// <summary>같은 열의 다른 아군 중 '대신 맞기' 패시브가 발동하는 유닛.</summary>
        private BattleUnit FindCover(BattleUnit target)
        {
            foreach (var u in units)
            {
                if (u == target || !u.IsAlive || u.team != target.team || u.row != target.row) continue;
                var p = u.passive;
                if (p == null || p.effect != PassiveEffect.Cover || p.trigger != PassiveTrigger.SameRowAllyAttacked) continue;
                if (TryPassive(u, p)) return u;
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
                if (!attacker.IsAlive || IsOver) return;
                var p = h.passive;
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

        // ─────────────────────────────────────────────────────
        // 라운드 끝 · 회복
        // ─────────────────────────────────────────────────────

        private void RoundEndPassives()
        {
            foreach (var u in units.ToList())
            {
                if (!u.IsAlive) continue;
                var p = u.passive;
                if (p == null || p.trigger != PassiveTrigger.RoundEnd || p.effect != PassiveEffect.HealLowestAlly) continue;

                var target = units.Where(x => x.IsAlive && x.team == u.team && x.hp < x.maxHp)
                                  .OrderBy(x => x.HpRatio).FirstOrDefault();
                if (target == null || !TryPassive(u, p)) continue;

                Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = target, label = p.skillName,
                    message = $"   [{p.skillName}] {u.Name} → {target.Name} 치료" });
                Heal(u, target, target.maxHp * p.value / 100f, p.skillName);
            }
        }

        private void Heal(BattleUnit healer, BattleUnit target, float amount, string source)
        {
            int heal = Mathf.Max(0, Mathf.RoundToInt(amount * HealMultiplier));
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

        /// <summary>이 효과의 패시브를 장착했고 지금 열에서 쓸 수 있나 (확률은 안 굴림).</summary>
        private static bool HasPassive(BattleUnit u, PassiveEffect effect)
        {
            var p = u.passive;
            return p != null && p.effect == effect && RowUtil.CanUse(p.usableRow, u.row);
        }

        /// <summary>라운드당 횟수에 세지 않는 패시브: '항상' + 확률 100%의 공격 보조.</summary>
        private static bool IsFree(PassiveSkillData p) =>
            p.IsAlways || p.trigger == PassiveTrigger.SelfEvaded || (p.trigger == PassiveTrigger.SelfAttacking && p.chance >= 100);

        private bool TryPassive(BattleUnit owner, PassiveSkillData p)
        {
            if (p == null || !owner.IsAlive) return false;
            if (!RowUtil.CanUse(p.usableRow, owner.row)) return false;
            if (IsFree(p)) return true;
            if (owner.passiveUsedThisRound >= maxPassivePerRound) return false;
            if (!Roll(p.chance)) return false;
            owner.passiveUsedThisRound++;
            return true;
        }

        // ─────────────────────────────────────────────────────
        // 대상 / 종료
        // ─────────────────────────────────────────────────────

        private BattleUnit PickTarget(BattleUnit actor, TargetRule rule)
        {
            var enemies = units.Where(u => u.IsAlive && u.team != actor.team).ToList();
            if (enemies.Count == 0) return null;

            if (rule == TargetRule.HighestMaxHp)
                return enemies.OrderByDescending(u => u.maxHp).ThenBy(u => rng.Next()).First();

            Row first = rule == TargetRule.BackFirst ? Row.Back : Row.Front;
            var pool = enemies.Where(u => u.row == first).ToList();
            if (pool.Count == 0) pool = enemies;

            if (rule == TargetRule.LowestHpFrontFirst)
                return pool.OrderBy(u => u.hp).ThenBy(u => rng.Next()).First();
            if (rule == TargetRule.HighestEvasionFrontFirst)
                return pool.OrderByDescending(u => u.data.stats.evasion).ThenBy(u => rng.Next()).First();

            // 같은 가로줄 우선, 없으면 가까운 줄
            return pool.OrderBy(u => Mathf.Abs(u.slot - actor.slot)).ThenBy(u => u.slot).First();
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
