using System.Collections.Generic;

namespace UnicornRogue.Battle
{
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
            if (a.type != BattleEventType.Act || a.actor == null || a.isCounter || a.target == null
                || !a.actor.HasClass(ClassType.Archer)) return start;
            var targets = new HashSet<BattleUnit> { a.target };
            int i = start + 1;
            for (; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.type == BattleEventType.RoundStart || e.type == BattleEventType.BattleEnd) break;
                if (e.type != BattleEventType.Act) continue;
                if (e.actor != a.actor || e.isCounter || e.target == null || targets.Contains(e.target)) break;
                targets.Add(e.target);
            }
            return targets.Count >= 2 ? i : start;
        }
    }
}
