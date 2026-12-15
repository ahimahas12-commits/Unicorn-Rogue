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

        /// <summary>
        /// 이 칸 유닛의 가드 확률 (전투 규칙 BattleSimulator.GuardChance와 같게).
        /// 켜진 가드 패시브 확률 + 켜진 패시브의 자신 가드 확률 ± + 같은 열 출진 아군의 가드 확률 + (수성 지휘).
        /// 가드 패시브가 꺼져 있거나 없으면 0. baseChance = 가드 패시브 원래 확률 (색 비교용).
        /// </summary>
        public int GuardChance(int slot, out int baseChance)
        {
            baseChance = 0;
            if (IsEmpty(slot)) return 0;
            bool battle = slot < BattleSlots;
            Row row = IsFront(slot) ? Row.Front : Row.Back;
            var on = slots[slot].OnPassives;
            PassiveSkillData guard = null;
            foreach (var p in on)
                if (p != null && p.effect == PassiveEffect.Guard && p.trigger == PassiveTrigger.SelfAttacked
                    && (!battle || RowUtil.CanUse(p.usableRow, row))) { guard = p; break; }
            if (guard == null) return 0;

            baseChance = guard.chance;
            int chance = guard.chance;
            foreach (var p in on) if (p != null) chance += p.selfGuardChance;
            if (slots[slot].HasTrait(TraitId.ShieldSkill)) chance += TraitTable.ShieldSkillGuard; // 방패 숙련
            if (battle)
            {
                int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots;
                for (int i = from; i < to; i++)
                {
                    if (i == slot || IsEmpty(i) || slots[i].IsDead) continue;
                    foreach (var p in slots[i].OnPassives)
                        if (p != null && p.effect == PassiveEffect.GuardChanceAura && RowUtil.CanUse(p.usableRow, row)) chance += p.value;
                }
            }
            return chance < 0 ? 0 : chance > 100 ? 100 : chance;
        }

        /// <summary>대열 유지 같은 '같은 열 (클래스) 유닛 수만큼 방어 +' 패시브의 방어 배율 (출진 칸만, 1 = 그대로).</summary>
        public float RowClassDefenseFactor(int slot)
        {
            if (IsEmpty(slot) || slot >= BattleSlots || slots[slot].IsDead) return 1f;
            Row row = IsFront(slot) ? Row.Front : Row.Back;
            foreach (var p in slots[slot].OnPassives)
            {
                if (p == null || p.effect != PassiveEffect.DefensePerRowClass || !RowUtil.CanUse(p.usableRow, row)) continue;
                int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots, n = 0;
                for (int i = from; i < to; i++)
                    if (!IsEmpty(i) && !slots[i].IsDead && (slots[i].data.classTypes & p.allyClass) != 0) n++;
                int bonus = n * p.value;
                if (p.maxValue > 0) bonus = System.Math.Min(bonus, p.maxValue);
                return 1f + bonus / 100f;
            }
            return 1f;
        }

        /// <summary>한 판을 시작할 때: 부대원 모두의 특성을 새로 뽑는다 (테스트 스위치가 켜져 있으면 3개씩).</summary>
        public void RollTraitsForRun()
        {
            var rng = new System.Random();
            for (int i = 0; i < TotalSlots; i++)
                if (!IsEmpty(i)) slots[i].RollTraits(rng);
        }

        /// <summary>
        /// 이 칸 유닛의 특성 능력치 (항상 적용 + 선봉 · 겁쟁이처럼 열로 정해지는 것). 순서 = HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도.
        /// percent = ±%, flat = 더하기. 대기 칸은 위치 특성을 넣지 않는다.
        /// </summary>
        public void TraitStat(int slot, int stat, out int percent, out int flat)
        {
            percent = 0; flat = 0;
            if (IsEmpty(slot)) return;
            Row? row = slot < BattleSlots ? (IsFront(slot) ? Row.Front : Row.Back) : (Row?)null;
            TraitTable.StaticStat(slots[slot].traits, stat, row, out percent, out flat);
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

        /// <summary>
        /// 이 칸의 유닛을 대기 칸으로 옮긴다 (회복소에 들어갈 때). 빈 대기 칸이 없으면 회복소에 없는 대기 유닛과 자리를 바꾼다.
        /// 옮겨간 칸 번호 (못 옮기면 -1).
        /// </summary>
        public int MoveToReserve(int slot)
        {
            if (IsEmpty(slot)) return -1;
            if (IsReserve(slot)) return slot;
            for (int i = BattleSlots; i < TotalSlots; i++)
                if (IsEmpty(i)) { Swap(slot, i); return i; }
            for (int i = BattleSlots; i < TotalSlots; i++)
                if (!slots[i].IsRecovering) { Swap(slot, i); return i; }
            return -1;
        }

        /// <summary>이 부대원이 있는 칸 (없으면 -1).</summary>
        public int IndexOf(SquadMember member)
        {
            for (int i = 0; i < TotalSlots; i++) if (slots[i] == member) return i;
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
