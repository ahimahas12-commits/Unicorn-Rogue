using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// [테스트] 콤보 보기 (GDD 17.1): 지금 살아 있는 유닛들로 콤보 모양의 전투 기록을 꾸며 낸다. 전투 계산은 하지 않고 유닛 값도 바꾸지 않는다.
    /// 화면은 진짜 전투와 똑같이 BattlePlayer가 재생한다.
    /// </summary>
    public static class ComboPreview
    {
        public static readonly string[] Names = { "회피 → 반격 · 사격", "치명타 → 이어 쏘기", "가드 → 반격", "위급 → 긴급 구조", "무너진 적 마무리",
            "산적두목 · 몰매", "진응 · 끌려가기", "진응 · 낙마" };

        /// <summary>보여줄 순서: 지금 전투의 보스 기믹이 있으면 그것부터.</summary>
        public static List<int> Order(BattleSimulator sim)
        {
            var type = sim != null && sim.GimmickBoss != null && sim.Gimmick != null ? (BossGimmickType?)sim.Gimmick.type : null;
            bool First(int k) => (k == 5 && type == BossGimmickType.Mob) || (k > 5 && type == BossGimmickType.Rope);
            return Enumerable.Range(0, Names.Length).OrderBy(k => First(k) ? 0 : 1).ToList();
        }

        public static List<BattleEvent> Build(BattleSimulator sim, int kind)
        {
            var ev = new List<BattleEvent>();
            var allies = Living(sim, Team.Ally);
            var enemies = Living(sim, Team.Enemy);
            if (allies.Count == 0 || enemies.Count == 0) return ev;
            var ally = allies[0];
            var enemy = enemies[0];
            // 뒤따르는 아군: 궁병 먼저, 최대 3명
            var others = allies.Where(u => u != ally).OrderBy(u => u.HasClass(ClassType.Archer) ? 0 : 1).Take(3).ToList();
            var hp = new Dictionary<BattleUnit, int>();

            switch (kind)
            {
                case 0:
                    Act(ev, enemy, ally, false);
                    ev.Add(new BattleEvent { type = BattleEventType.Miss, actor = enemy, target = ally });
                    Follow(ev, hp, ally, enemy, "반격", 0.12f);
                    foreach (var o in others) Follow(ev, hp, o, enemy, "엄호 사격", 0.08f);
                    break;
                case 1:
                    Act(ev, ally, enemy, false);
                    Hit(ev, hp, ally, enemy, 0.2f, false, crit: true);
                    foreach (var o in others) Follow(ev, hp, o, enemy, "연계 사격", 0.12f);
                    break;
                case 2:
                    Act(ev, enemy, ally, false);
                    ev.Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = ally, label = "가드" });
                    Hit(ev, hp, enemy, ally, 0.05f, false, guarded: true);
                    Follow(ev, hp, ally, enemy, "반격", 0.2f);
                    break;
                case 3:
                    Act(ev, enemy, ally, false);
                    Hit(ev, hp, enemy, ally, 0.3f, false);
                    var healer = others.Count > 0 ? others[0] : ally;
                    ev.Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = healer, target = ally, label = "긴급 구조", followUp = true });
                    ev.Add(new BattleEvent { type = BattleEventType.Heal, actor = healer, target = ally, damage = ally.hp - hp[ally], hpAfter = ally.hp, maxHpAfter = ally.maxHp, followUp = true });
                    break;
                case 5:
                {
                    var chief = BossOf(sim, enemies);
                    var gang = enemies.Where(u => u != chief).ToList();
                    ev.Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, beat = GimmickBeat.MobRush, actor = chief, target = ally, label = "몰매", line = "저놈부터 조져라! 다 같이 달려들어!", beatUnits = gang });
                    foreach (var g in gang)
                    {
                        ev.Add(new BattleEvent { type = BattleEventType.Act, actor = g, target = ally, beat = GimmickBeat.MobHit });
                        Hit(ev, hp, g, ally, 0.08f, false);
                        ev.Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = chief, target = chief, label = BattleSimulator.MobStackLabel });
                    }
                    ev.Add(new BattleEvent { type = BattleEventType.Act, actor = chief, target = ally, beat = GimmickBeat.MobBlow, beatCount = Mathf.Min(3, gang.Count) });
                    Hit(ev, hp, chief, ally, 0.12f + 0.1f * Mathf.Min(3, gang.Count), false);
                    break;
                }
                case 6:
                {
                    var rider = BossOf(sim, enemies);
                    Taut(ev, rider, ally, 1);
                    if (others.Count > 0) Taut(ev, rider, others[0], 2);
                    ev.Add(new BattleEvent { type = BattleEventType.Act, actor = rider, target = ally, beat = GimmickBeat.RopeDrag, beatCount = 1 });
                    Hit(ev, hp, rider, ally, 0.35f, false);
                    break;
                }
                case 7:
                {
                    var rider = BossOf(sim, enemies);
                    ev.Add(new BattleEvent { type = BattleEventType.Gimmick, gimmickPhase = GimmickPhase.Call, beat = GimmickBeat.RopeFall, actor = rider, label = "낙마", line = "줄이... 이놈들이 나를 당겨?!", beatUnits = allies.Take(3).ToList() });
                    break;
                }
                default:
                    Act(ev, ally, enemy, false);
                    Hit(ev, hp, ally, enemy, 0.4f, false, crit: true, payoff: true);
                    break;
            }
            return ev;
        }

        private static BattleUnit BossOf(BattleSimulator sim, List<BattleUnit> enemies) =>
            enemies.Contains(sim.GimmickBoss) ? sim.GimmickBoss : enemies[enemies.Count - 1];

        private static void Taut(List<BattleEvent> ev, BattleUnit rider, BattleUnit u, int count) =>
            ev.Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = u, target = u, label = BattleSimulator.RopeTautName, beat = GimmickBeat.RopeTaut, beatFrom = rider, beatCount = count });

        /// <summary>전열 가운데부터.</summary>
        private static List<BattleUnit> Living(BattleSimulator sim, Team team) =>
            sim.units.Where(u => u.IsAlive && u.team == team).OrderBy(u => u.row == Row.Front ? 0 : 1).ThenBy(u => Mathf.Abs(u.slot - 1)).ToList();

        private static void Act(List<BattleEvent> ev, BattleUnit a, BattleUnit t, bool counter) =>
            ev.Add(new BattleEvent { type = BattleEventType.Act, actor = a, target = t, isCounter = counter });

        private static void Follow(List<BattleEvent> ev, Dictionary<BattleUnit, int> hp, BattleUnit a, BattleUnit t, string label, float part)
        {
            ev.Add(new BattleEvent { type = BattleEventType.PassiveProc, actor = a, target = t, label = label, isCounter = true });
            Act(ev, a, t, true);
            Hit(ev, hp, a, t, part, true);
        }

        /// <param name="part">최대 HP에 견준 피해</param>
        private static void Hit(List<BattleEvent> ev, Dictionary<BattleUnit, int> hp, BattleUnit a, BattleUnit t, float part, bool counter,
            bool crit = false, bool guarded = false, bool payoff = false)
        {
            if (!hp.TryGetValue(t, out int left)) left = t.hp;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(t.maxHp * part));
            hp[t] = left = Mathf.Max(1, left - dmg);
            ev.Add(new BattleEvent { type = BattleEventType.Hit, actor = a, target = t, damage = dmg, hpAfter = left, maxHpAfter = t.maxHp,
                critical = crit, guarded = guarded, payoff = payoff, isCounter = counter });
        }
    }
}
