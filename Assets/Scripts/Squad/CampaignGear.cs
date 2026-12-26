using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 캠페인의 장착 아이템 (GDD 12.19, 12-25): 보관함 · 이번 턴에 걸린 아이템 · 끼고 빼기.
    ///   · 얻는 법: 웨이브를 끝까지 이기면 출진 준비에 보이던 그 아이템 하나. 퇴각 · 전멸이면 없다. 출진하고 돌아오면 새로 뽑는다 (쉬기 · 빈 땅 얻기로는 그대로).
    ///   · 정찰 = 일반, 공략 = 고급 (남은 수비가 GearLegendDefense칸 이하면 가끔 전설), 장수전 = 그 장수의 전설 (산적두목 1단계는 고급). 평정한 신야 · 빈 땅은 없다.
    ///   · 보관함은 모든 부대가 함께 쓰고 개수 제한이 없다. 지도의 [편성]에서만 바꾼다.
    ///   · 전사하거나 부대를 떠난 유닛의 아이템은 보관함으로 돌아온다.
    /// </summary>
    public partial class CampaignProgress
    {
        /// <summary>공략할 땅의 남은 수비가 이만큼 이하면 GearLegendPercent% 확률로 전설 (★ 임시)</summary>
        public const int GearLegendDefense = 2, GearLegendPercent = 25;

        /// <summary>이번 턴 한 길에 걸린 아이템.</summary>
        public class TurnGear
        {
            /// <summary>땅 번호 · 길 번호 (장수전 = 0)</summary>
            public int land, route;
            /// <summary>장수전의 아이템인가 (길의 아이템이면 false)</summary>
            public bool boss;
            /// <summary>본거지에서 이번에 나올 장수 = 후보 부대 번호 (-1 = 정하지 않음)</summary>
            public int bossPick = -1;
            public GearItem gear;
        }

        /// <summary>끼지 않은 아이템 (얻은 순서)</summary>
        public readonly List<GearItem> storage = new List<GearItem>();
        public readonly List<TurnGear> turnGear = new List<TurnGear>();
        /// <summary>turnGear를 뽑은 턴 (지금 턴과 다르면 새로 뽑는다)</summary>
        public int gearTurn;
        /// <summary>지금 웨이브에 걸린 아이템 · 나올 장수 (출진할 때 정한다)</summary>
        private TurnGear attackingGear;
        private int attackingPick = -1;

        /// <summary>지금 웨이브의 보스 후보 부대 번호 (-1 = 무작위). 지도에서 보여준 보스가 그대로 나오게 한다.</summary>
        public int AttackingBossPick => attackingPick;

        /// <summary>
        /// 적 땅마다 걸린 아이템을 뽑는다 (지도에 들어올 때 · 턴이 지날 때마다 부른다). 출진하고 돌아왔으면 모두 새로,
        /// 쉬었으면 그대로 두고 길 ↔ 장수전이 바뀐 땅만 새로 뽑는다.
        /// </summary>
        public void RollTurnGear()
        {
            if (gearTurn != turn) turnGear.Clear();
            gearTurn = turn;
            for (int t = 0; t < lands.Length; t++)
            {
                bool offers = StageOf(t) != null && !(t == HomeLand && IsHomeCalm);
                bool boss = BossNext(t);
                turnGear.RemoveAll(g => g.land == t && (!offers || g.boss != boss));
                if (offers && !turnGear.Exists(g => g.land == t)) RollLandGear(t);
            }
        }

        /// <summary>장수를 이기면 받는 전설 (없으면 None). 산적두목은 2단계에서만 자기 전설.</summary>
        private GearKind LegendOf(int t, UnitData boss) => t == HomeLand && homeLevel == 0 ? GearKind.None : GearTable.BossGear(boss);

        private void RollLandGear(int t)
        {
            if (BossNext(t))
            {
                var g = new TurnGear { land = t, boss = true };
                var list = BossCandidates(t);
                if (IsCapital(t) && list.Length > 0) g.bossPick = rng.Next(list.Length);
                var kind = LegendOf(t, IsCapital(t) && list.Length > 0 ? BossOf(list[g.bossPick]) : BossUnit(t));
                g.gear = kind != GearKind.None ? new GearItem(kind, GearGrade.Legend) : GearTable.Roll(GearGrade.Fine, rng);
                turnGear.Add(g);
                return;
            }
            var routes = Routes(t);
            var last = GearKind.None; // 같은 땅의 두 길에는 다른 종류
            for (int i = 0; i < routes.Length; i++)
            {
                var grade = routes[i].defenseDown <= 1 ? GearGrade.Common
                    : Defense(t) <= GearLegendDefense && rng.Next(100) < GearLegendPercent ? GearGrade.Legend : GearGrade.Fine;
                var item = GearTable.Roll(grade, rng, last);
                last = item.kind;
                turnGear.Add(new TurnGear { land = t, route = i, gear = item });
            }
        }

        private static UnitData BossOf(EnemyFormation f)
        {
            if (f != null && f.slots != null) foreach (var e in f.slots) if (e != null && e.unit != null && e.unit.isLeader) return e.unit;
            return null;
        }

        private TurnGear TurnGearOf(int t, int route)
        {
            if (gearTurn != turn) return null;
            int n = Routes(t).Length;
            int r = n > 0 ? Mathf.Clamp(route, 0, n - 1) : 0;
            return turnGear.Find(g => g.land == t && g.route == r);
        }

        /// <summary>이 길을 끝까지 이기면 받는 아이템 (없으면 null).</summary>
        public GearItem OfferedGear(int t, int route)
        {
            var g = TurnGearOf(t, route);
            return g != null ? g.gear : null;
        }

        /// <summary>이겼을 때: 걸려 있던 아이템 (없으면 null)을 보관함에 넣고 결과 화면에 적는다.</summary>
        private void TakeGear(WaveReport r, GearItem g)
        {
            if (g == null) return;
            storage.Add(g);
            r.rewards.Insert(0, new RewardItem(g));
            r.lines.Insert(0, $"{g.GradeName} 아이템 {g.ColoredName}: {g.Desc}");
        }

        // ── 끼고 빼기 (지도의 [편성]) ──

        /// <summary>보관함의 아이템을 낀다. 끼고 있던 것은 보관함으로.</summary>
        public bool Equip(SquadMember m, GearItem g)
        {
            int i = g != null ? storage.FindIndex(x => x.Same(g)) : -1;
            if (m == null || i < 0) return false;
            var found = storage[i];
            storage.RemoveAt(i);
            Unequip(m);
            m.gear = found;
            return true;
        }

        /// <summary>아이템을 빼서 보관함에 넣는다 (전사 · 내보내기 때도 부른다).</summary>
        public bool Unequip(SquadMember m)
        {
            if (m == null || m.gear == null) return false;
            storage.Add(m.gear);
            m.gear = null;
            return true;
        }
    }
}
