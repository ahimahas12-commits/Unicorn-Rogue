using System.Collections.Generic;

namespace UnicornRogue
{
    /// <summary>
    /// PR을 중간 단계부터 시작할 때 쓰는 자동 부대 (12-23, 시험용, GDD 19장).
    /// 고른 리더 + 지금 쓸 수 있는 유닛을 컨셉에 맞게 무작위로: 전열 = 보병 · 기병, 후열 = 궁병, 리더와 어울리는 계열이 잘 나온다.
    /// 레벨 = 그 단계 첫 전투의 예상 레벨. 능력치는 실제 레벨업처럼 무작위로 오르고, 특성도 레벨만큼 붙는다.
    /// </summary>
    public static class PrTestSquad
    {
        /// <summary>같은 종류는 되도록 이만큼까지 (쓸 수 있는 종류가 모자라면 넘는다)</summary>
        private const int SameUnitSoftMax = 2;

        /// <summary>후열에 서는 유닛인가 (궁병 계열, 또는 후열 추천 유닛).</summary>
        public static bool IsBackUnit(UnitData u) =>
            u != null && (u.preferredRow == RowRestriction.BackOnly
                || (u.preferredRow != RowRestriction.FrontOnly && (u.classTypes & ClassType.Archer) != 0));

        /// <summary>이 단계를 시작할 때의 예상 레벨.</summary>
        public static int StageLevel(int segment) => EnemyLevels.PrExpected(segment * PrRun.BattlesPerSegment + 1);

        /// <param name="usable">쓸 수 있는 일반 유닛 (리더 제외)</param>
        /// <param name="count">리더 포함 출진 인원</param>
        public static SquadState Build(UnitData leader, List<UnitData> usable, int count, int level, int reserveOpen, System.Random rng)
        {
            var squad = new SquadState { reserveOpen = reserveOpen };
            if (leader == null) return squad;
            if (count > SquadState.BattleSlots) count = SquadState.BattleSlots;
            var leaderMember = new SquadMember(leader, 1, 0);
            squad.slots[IsBackUnit(leader) ? SquadState.FrontSlots + 1 : 1] = leaderMember; // 가운데 줄

            // 전열을 후열보다 같거나 하나 많게
            int frontLeft = (count + 1) / 2 - (IsBackUnit(leader) ? 0 : 1);
            int backLeft = count / 2 - (IsBackUnit(leader) ? 1 : 0);
            var front = usable.FindAll(u => u != null && !u.isLeader && !IsBackUnit(u));
            var back = usable.FindAll(u => u != null && !u.isLeader && IsBackUnit(u));
            var picked = new List<UnitData>();
            for (int k = frontLeft + backLeft; k > 0; k--)
            {
                bool wantFront = k > backLeft;
                var pool = wantFront ? front : back;
                if (pool.Count == 0) pool = wantFront ? back : front;
                if (pool.Count == 0) break;
                var u = Pick(pool, picked, leader, rng);
                picked.Add(u);
                squad.slots[PrRun.FreeBattleSlot(squad, u)] = new SquadMember(u, 1, 0);
            }
            for (int i = 0; i < SquadState.BattleSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                squad.slots[i].GrowTo(level, rng);
                squad.slots[i].RollTraits(rng);
            }
            return squad;
        }

        /// <summary>이 단계의 보스 (마지막 전투)를 만날 때의 예상 레벨.</summary>
        public static int BossLevel(int segment) => EnemyLevels.PrExpected((segment + 1) * PrRun.BattlesPerSegment);

        /// <summary>
        /// 보스 테스트용 부대 (12-24): 메인 화면 부대를 자리 그대로 베껴 이 레벨까지 키운다 (능력치 · 특성은 실제 레벨업처럼 무작위).
        /// 메인 화면 부대는 바꾸지 않는다.
        /// </summary>
        public static SquadState RaisedCopy(SquadState source, int level, System.Random rng)
        {
            var squad = new SquadState { reserveOpen = source.reserveOpen };
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (source.IsEmpty(i)) continue;
                var m = new SquadMember(source.slots[i].data, 1, 0) { equippedActive = source.slots[i].equippedActive };
                m.GrowTo(level, rng);
                m.RollTraits(rng);
                squad.slots[i] = m;
            }
            return squad;
        }

        private static UnitData Pick(List<UnitData> pool, List<UnitData> picked, UnitData leader, System.Random rng)
        {
            var list = pool.FindAll(u => picked.FindAll(p => p == u).Count < SameUnitSoftMax);
            if (list.Count == 0) list = pool;
            int total = 0;
            foreach (var u in list) total += Weight(u, leader);
            int r = rng.Next(total);
            foreach (var u in list) { r -= Weight(u, leader); if (r < 0) return u; }
            return list[list.Count - 1];
        }

        /// <summary>리더와 같은 계열은 2배로 잘 나온다 (곽준 = 보병 벽, 조운 = 기병).</summary>
        private static int Weight(UnitData u, UnitData leader) => (u.classTypes & leader.classTypes) != 0 ? 2 : 1;
    }
}
