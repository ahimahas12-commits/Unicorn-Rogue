namespace UnicornRogue
{
    /// <summary>
    /// 부대 10칸.
    ///   0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래), 6~9 = 대기.
    /// </summary>
    public class SquadState
    {
        public const int FrontSlots = 3;
        public const int BattleSlots = 6;
        public const int ReserveSlots = 4;
        public const int TotalSlots = BattleSlots + ReserveSlots;

        public readonly SquadMember[] slots = new SquadMember[TotalSlots];

        public static bool IsFront(int slot) => slot >= 0 && slot < FrontSlots;
        public static bool IsReserve(int slot) => slot >= BattleSlots;

        public bool IsEmpty(int slot) => slot < 0 || slot >= TotalSlots || slots[slot] == null || slots[slot].data == null;

        public int Count => CountRange(0, TotalSlots);
        public int BattleCount => CountRange(0, BattleSlots);
        public int ReserveCount => CountRange(BattleSlots, TotalSlots);
        public bool IsFull => Count >= TotalSlots;

        /// <summary>리더가 있는 칸 (없으면 -1).</summary>
        public int LeaderSlot
        {
            get
            {
                for (int i = 0; i < TotalSlots; i++)
                    if (!IsEmpty(i) && slots[i].IsLeader) return i;
                return -1;
            }
        }
        public bool HasLeader => LeaderSlot >= 0;
        /// <summary>리더가 출진 칸에 있고 살아 있나.</summary>
        public bool LeaderDeployed
        {
            get { int s = LeaderSlot; return s >= 0 && s < BattleSlots && !slots[s].IsDead; }
        }

        /// <summary>
        /// 리더 효과로 바뀌는 능력치 배율 (순서: HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도, 1 = 그대로).
        /// 리더가 출진해 살아 있고, 이 칸이 출진 칸일 때만. 전투 규칙(BattleSimulator)과 같게 맞춘다.
        /// 조건부 효과(기병 돌파: 특정 라운드 · 대상)와 전투 뒤 효과(후방 보급)는 넣지 않는다.
        /// </summary>
        public float[] LeaderStatFactors(int slot)
        {
            var f = new float[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f };
            if (slot < 0 || slot >= BattleSlots || IsEmpty(slot) || slots[slot].IsDead || !LeaderDeployed) return f;
            var e = slots[LeaderSlot].data.leaderEffect;
            if (e == null) return f;

            float p = 1f + e.percent / 100f;
            int alive = AliveBattleCount;
            switch (e.type)
            {
                case LeaderEffectType.SmallSquadBoost:
                    if (alive <= e.maxUnits) { f[0] *= p; f[1] *= p; f[2] *= p; f[6] *= p; }
                    break;
                case LeaderEffectType.LargeSquadBoost:
                    if (alive >= e.minUnits) { f[1] *= p; f[3] *= p; }
                    break;
                case LeaderEffectType.ClassDefenseUp:
                    if ((slots[slot].data.classTypes & e.allyClass) != 0) f[2] *= p;
                    break;
            }
            return f;
        }

        /// <summary>출진 칸에 살아 있는 유닛 수.</summary>
        public int AliveBattleCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < BattleSlots; i++) if (!IsEmpty(i) && !slots[i].IsDead) n++;
                return n;
            }
        }

        /// <summary>부대 전체에 살아 있는 유닛 수 (출진 + 대기).</summary>
        public int AliveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < TotalSlots; i++) if (!IsEmpty(i) && !slots[i].IsDead) n++;
                return n;
            }
        }

        /// <summary>출진 빈칸부터 채우고, 꽉 차면 대기. 들어간 칸 번호 (못 넣으면 -1).</summary>
        public int Add(SquadMember member)
        {
            for (int i = 0; i < TotalSlots; i++)
            {
                if (!IsEmpty(i)) continue;
                slots[i] = member;
                return i;
            }
            return -1;
        }

        public void Remove(int slot)
        {
            if (slot >= 0 && slot < TotalSlots) slots[slot] = null;
        }

        /// <summary>두 칸을 맞바꾼다 (빈칸과도 가능).</summary>
        public void Swap(int a, int b)
        {
            if (a < 0 || b < 0 || a >= TotalSlots || b >= TotalSlots || a == b) return;
            var t = slots[a];
            slots[a] = slots[b];
            slots[b] = t;
        }

        private int CountRange(int from, int to)
        {
            int n = 0;
            for (int i = from; i < to; i++) if (!IsEmpty(i)) n++;
            return n;
        }
    }
}
