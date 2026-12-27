using System.Collections.Generic;

namespace UnicornRogue.Battle
{
    /// <summary>콤보의 한 마디 (GDD 17.1): 알림 → 공격 → 맞음 · 빗나감 · 회복. 모두 기록 번호, 없으면 -1.</summary>
    public class BattleComboLink
    {
        /// <summary>이 마디의 첫 기록 · 다음 마디의 첫 기록 (포함 안 함)</summary>
        public int from, to;
        public int act = -1, impact = -1;
    }

    /// <summary>
    /// 콤보 = 시작 (공격 1번과 그 결과) + 이어지는 마디 1개 이상 (GDD 17.1). 어떤 기술인지는 보지 않는다.
    /// 시작이 없는 것도 있다 (라운드 끝 농성 반격).
    /// </summary>
    public class BattleCombo
    {
        /// <summary>시작의 첫 기록 · 첫 마디의 첫 기록 · 콤보가 끝난 다음 기록 (마지막 마디가 닿은 바로 뒤)</summary>
        public int start, firstLink, end;
        /// <summary>시작이 여러 명을 치는 공격 (일제 사격 · 근접 열 공격)이면 그 묶음이 끝나는 위치, 아니면 start</summary>
        public int groupEnd;
        public bool HasStarter => firstLink > start;
        public readonly List<BattleComboLink> links = new List<BattleComboLink>();
    }

    /// <summary>전투 기록을 화면에서 묶어 보여주기 위한 도우미.</summary>
    public static class BattleEventGroups
    {
        /// <summary>
        /// 궁병이 여러 대상을 한꺼번에 쏘는 공격(화살비 등)이면, 그 묶음이 끝나는 위치(포함 안 함)를 돌려준다. 아니면 start.
        /// 같은 궁병의 공격(Act)이 서로 다른 대상으로 2번 이상 이어질 때만 묶는다 (다른 유닛의 반격이 끼면 거기서 끊음).
        /// </summary>
        public static int VolleyEnd(List<BattleEvent> ev, int start)
        {
            var a = ev[start];
            if (!IsMainAct(a) || !a.actor.HasClass(ClassType.Archer)) return start;
            var targets = new HashSet<BattleUnit> { a.target };
            int lastAct = start;
            int i = start + 1;
            for (; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.type == BattleEventType.RoundStart || e.type == BattleEventType.BattleEnd || e.isCounter || e.newAction) break;
                if (e.type != BattleEventType.Act) continue;
                if (e.actor != a.actor || e.target == null || targets.Contains(e.target)) break;
                targets.Add(e.target);
                lastAct = i;
            }
            if (targets.Count < 2) return start;
            // 마지막 화살 뒤에 바로 이어지는 일 (긴급 구조 등)은 콤보로 넘긴다
            for (int j = lastAct + 1; j < i; j++) if (ev[j].IsLink) return j;
            return i;
        }

        /// <summary>
        /// 근접 유닛이 한 번의 공격으로 여러 명을 치면 (비차 휘두르기 등), 그 묶음이 끝나는 위치 (포함 안 함). 아니면 start.
        /// 반격 등 이어지는 일이 끼면 거기서 끊는다. 그 뒤에 이어 치는 공격 (resumed, ResumedActs)은 한 명만 남았어도 묶음이다.
        /// </summary>
        public static int SweepEnd(List<BattleEvent> ev, int start, HashSet<BattleEvent> resumed = null)
        {
            if (!IsMainAct(ev[start]) || ev[start].actor.HasClass(ClassType.Archer)) return start;
            int end = RunEnd(ev, start, true, out int targets, out _);
            return targets < 2 && (resumed == null || !resumed.Contains(ev[start])) ? start : end;
        }

        /// <summary>여러 명을 치는 공격이면 (활 · 근접 모두) 그 묶음이 끝나는 위치, 아니면 start.</summary>
        public static int GroupEnd(List<BattleEvent> ev, int start, HashSet<BattleEvent> resumed = null)
        {
            int end = VolleyEnd(ev, start);
            return end > start ? end : SweepEnd(ev, start, resumed);
        }

        /// <summary>근접 열 공격이 도중의 반격 등으로 끊겼다가 다시 이어지는 공격들: 기술 이름 없이 바로 다음 대상을 친다 (GDD 18.1).</summary>
        public static HashSet<BattleEvent> ResumedActs(List<BattleEvent> ev)
        {
            var found = new HashSet<BattleEvent>();
            for (int i = 0; i < ev.Count; i++)
            {
                if (!IsMainAct(ev[i]) || ev[i].actor.HasClass(ClassType.Archer)) continue;
                RunEnd(ev, i, false, out int targets, out int lastAct);
                if (targets < 2) continue;
                bool link = false;
                for (int j = i + 1; j <= lastAct; j++)
                {
                    if (ev[j].IsLink) link = true;
                    else if (ev[j].type == BattleEventType.Act)
                    {
                        if (link) found.Add(ev[j]);
                        link = false;
                    }
                }
                i = lastAct;
            }
            return found;
        }

        private static bool IsMainAct(BattleEvent e) =>
            e.type == BattleEventType.Act && e.actor != null && e.target != null && !e.IsLink && e.beat == GimmickBeat.None;

        /// <summary>같은 유닛이 한 행동으로 잇달아 치는 공격이 끝나는 위치. targets = 서로 다른 대상 수, lastAct = 마지막 공격의 번호.</summary>
        private static int RunEnd(List<BattleEvent> ev, int start, bool stopAtLink, out int targets, out int lastAct)
        {
            var seen = new HashSet<BattleUnit> { ev[start].target };
            lastAct = start;
            int i = start + 1;
            for (; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.newAction) break;
                if (e.IsLink) { if (stopAtLink) break; continue; }
                if (e.type != BattleEventType.Act) { if (EndsCombo(e)) break; continue; }
                if (!IsMainAct(e) || e.actor != ev[start].actor) break;
                if (e.target != ev[lastAct].target && !seen.Add(e.target)) break; // 이미 친 대상으로 되돌아오면 다른 공격
                lastAct = i;
            }
            targets = seen.Count;
            return i;
        }

        /// <summary>
        /// 여러 명을 쏘는 활 공격 도중에 낀 반격 · 엄호 등을 마지막 화살 뒤로 모은다: 화살은 한꺼번에 날아가 맞고, 반격은 그 뒤에 콤보로 몰아친다 (GDD 18.1).
        /// 근접은 모으지 않는다: 맞은 그 자리에서 바로 반격한다 (사용자 12-27).
        /// 보여주는 순서만 바꾼다. 순서를 바꾸면 HP 등이 틀리게 보일 때는 그대로 둔다.
        /// </summary>
        public static List<BattleEvent> GatherLinks(List<BattleEvent> ev)
        {
            List<BattleEvent> result = null;
            for (int i = 0; i < ev.Count; i++)
            {
                if (!IsMainAct(ev[i]) || !ev[i].actor.HasClass(ClassType.Archer)) continue;
                int end = RunEnd(ev, i, false, out int targets, out int lastAct);
                if (targets < 2) continue;
                int put = lastAct + 1;
                while (put < end && !ev[put].IsLink) put++;
                var late = new List<int>();
                bool link = false;
                for (int j = i; j < lastAct; j++)
                {
                    if (ev[j].IsLink) link = true;
                    else if (ev[j].type == BattleEventType.Act) link = false;
                    if (link) late.Add(j);
                }
                if (late.Count > 0 && CanMove(ev, late, put))
                {
                    if (result == null) result = new List<BattleEvent>(ev);
                    var moved = new HashSet<int>(late);
                    int w = i;
                    for (int j = i; j < put; j++) if (!moved.Contains(j)) result[w++] = ev[j];
                    foreach (int j in late) result[w++] = ev[j];
                }
                i = lastAct;
            }
            return result ?? ev;
        }

        /// <summary>late의 기록들을 put 앞으로 옮겨도, 뛰어넘는 기록들과 같은 값을 다투지 않나.</summary>
        private static bool CanMove(List<BattleEvent> ev, List<int> late, int put)
        {
            var moved = new HashSet<int>(late);
            foreach (int d in late)
                for (int k = d + 1; k < put; k++)
                    if (!moved.Contains(k) && Clash(ev[d], ev[k])) return false;
            return true;
        }

        private static bool Clash(BattleEvent a, BattleEvent b)
        {
            if (a.type == BattleEventType.Morale && b.type == BattleEventType.Morale) return true;
            if (a.actor != null && a.actor == b.actor && a.type == b.type && (a.type == BattleEventType.Stagger || a.type == BattleEventType.Energy)) return true;
            var hp = HpOf(a);
            if (hp != null && hp == HpOf(b)) return true;
            return Falls(b, a) || Falls(a, b);
        }

        /// <summary>이 기록이 HP를 바꾸는 유닛 (없으면 null).</summary>
        private static BattleUnit HpOf(BattleEvent e) =>
            e.type == BattleEventType.Hit || e.type == BattleEventType.Heal ? e.target
            : e.type == BattleEventType.Death || (e.type == BattleEventType.Info && e.hpAfter >= 0) ? e.actor : null;

        /// <summary>fall에서 쓰러지거나 무너진 유닛이 other에 나오나.</summary>
        private static bool Falls(BattleEvent fall, BattleEvent other) =>
            fall.actor != null && (fall.type == BattleEventType.Death || (fall.type == BattleEventType.Stagger && fall.broken))
            && (other.actor == fall.actor || other.target == fall.actor);

        /// <summary>
        /// start에서 콤보가 시작되면 그 묶음, 아니면 null (GDD 17.1).
        /// 공격 (Act) 뒤, 다음 공격이 나오기 전에 이어지는 일 (IsLink)이 하나라도 있으면 콤보다. 이어지는 일이 몇 개든, 누가 하든 같다.
        /// </summary>
        public static BattleCombo ComboAt(List<BattleEvent> ev, int start, HashSet<BattleEvent> resumed = null)
        {
            var c = new BattleCombo { start = start, firstLink = start, groupEnd = start };
            int i = start;
            if (!ev[start].IsLink)
            {
                if (ev[start].type != BattleEventType.Act || ev[start].target == null) return null;
                c.groupEnd = GroupEnd(ev, start, resumed);
                i = c.groupEnd > start ? c.groupEnd : start + 1;
            }
            BattleComboLink link = null;
            for (; i < ev.Count; i++)
            {
                var e = ev[i];
                if (EndsCombo(e)) break;
                if (!e.IsLink) continue; // 버팀칸 · 디버프 같은 결과는 앞 마디에 딸린다
                bool same = link != null && ev[link.from].actor == e.actor;
                bool impact = e.type == BattleEventType.Hit || e.type == BattleEventType.Miss || e.type == BattleEventType.Heal;
                if (same && impact && link.impact < 0) { link.impact = i; continue; }
                if (same && e.type == BattleEventType.Act && link.act < 0 && link.impact < 0) { link.act = i; continue; }
                // 시작이 없으면 (라운드 끝) 양쪽 편의 것을 하나로 묶지 않는다
                if (link != null && c.firstLink == start && e.actor != null && ev[start].actor != null && e.actor.team != ev[start].actor.team) break;
                if (link != null) link.to = i;
                else c.firstLink = i;
                link = new BattleComboLink { from = i, to = i + 1, act = e.type == BattleEventType.Act ? i : -1, impact = impact ? i : -1 };
                c.links.Add(link);
            }
            if (link == null) return null;
            c.end = link.to = System.Math.Max(link.from, System.Math.Max(link.act, link.impact)) + 1;
            return c;
        }

        /// <summary>콤보가 넘어갈 수 없는 일: 다음 공격, 라운드 · 전투의 경계, 화면을 따로 쓰는 장면 (기믹 · 회유 · 던지기 등).</summary>
        private static bool EndsCombo(BattleEvent e)
        {
            switch (e.type)
            {
                case BattleEventType.RoundStart:
                case BattleEventType.BattleEnd:
                case BattleEventType.Gimmick:
                case BattleEventType.Recruit:
                case BattleEventType.Revive:
                case BattleEventType.Support:
                case BattleEventType.Skip:
                    return true;
                case BattleEventType.Act:
                    return !e.isCounter;
                default:
                    return e.thrownBy != null;
            }
        }
    }
}
