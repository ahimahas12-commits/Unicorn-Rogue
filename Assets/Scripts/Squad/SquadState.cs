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

        /// <summary>열린 대기 칸 수 (12-23: 처음 2칸, 공적 상점에서 4칸까지). 메인 화면에서 만든 부대만 줄인다.</summary>
        public int reserveOpen = ReserveSlots;

        public readonly SquadMember[] slots = new SquadMember[TotalSlots];

        public static bool IsFront(int slot) => slot >= 0 && slot < FrontSlots;
        public static bool IsReserve(int slot) => slot >= BattleSlots;

        /// <summary>쓸 수 있는 칸인가 (아직 열지 않은 대기 칸이면 false).</summary>
        public bool IsOpen(int slot) => slot >= 0 && slot < BattleSlots + reserveOpen;

        public bool IsEmpty(int slot) => slot < 0 || slot >= TotalSlots || slots[slot] == null || slots[slot].data == null;

        public int Count => CountRange(0, TotalSlots);
        public int BattleCount => CountRange(0, BattleSlots);
        public int ReserveCount => CountRange(BattleSlots, TotalSlots);
        public bool IsFull => Count >= BattleSlots + reserveOpen;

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
            get { int s = LeaderSlot; return s >= 0 && s < BattleSlots && slots[s].CanFight; }
        }

        /// <summary>
        /// 리더 효과로 바뀌는 능력치 배율 (순서: HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도, 1 = 그대로).
        /// 리더가 출진해 살아 있고, 이 칸이 출진 칸일 때만. 전투 규칙(BattleSimulator)과 같게 맞춘다.
        /// 조건부 효과(기병 돌파: 특정 라운드 · 대상)와 전투 뒤 효과(후방 보급)는 넣지 않는다.
        /// </summary>
        public float[] LeaderStatFactors(int slot)
        {
            var f = new float[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f };
            if (slot < 0 || slot >= BattleSlots || IsEmpty(slot) || !slots[slot].CanFight || !LeaderDeployed) return f;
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
            int gear = 0; // 방패 (아이템): 가드 패시브가 없어도 가드한다
            foreach (var p in on) if (p != null) gear += p.gearGuardChance;
            if (guard == null) return gear;

            baseChance = guard.chance;
            int chance = guard.chance + gear;
            foreach (var p in on) if (p != null) chance += p.selfGuardChance;
            if (slots[slot].HasTrait(TraitId.ShieldSkill)) chance += TraitTable.ShieldSkillGuard; // 방패 숙련
            if (battle)
            {
                int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots;
                for (int i = from; i < to; i++)
                {
                    if (i == slot || IsEmpty(i) || !slots[i].CanFight) continue;
                    foreach (var p in slots[i].OnPassives)
                        if (p != null && p.effect == PassiveEffect.GuardChanceAura && RowUtil.CanUse(p.usableRow, row)) chance += p.value;
                }
            }
            return chance < 0 ? 0 : chance > 100 ? 100 : chance;
        }

        /// <summary>대열 유지 같은 '같은 열 (클래스) 유닛 수만큼 방어 +' 패시브의 방어 배율 (출진 칸만, 1 = 그대로).</summary>
        public float RowClassDefenseFactor(int slot)
        {
            if (IsEmpty(slot) || slot >= BattleSlots || !slots[slot].CanFight) return 1f;
            Row row = IsFront(slot) ? Row.Front : Row.Back;
            float banner = 1f; // 대열 깃발 (아이템): 같은 열의 다른 아군 1명마다
            foreach (var p in slots[slot].OnPassives)
            {
                if (p == null || p.effect != PassiveEffect.DefensePerRowAlly) continue;
                int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots, n = 0;
                for (int i = from; i < to; i++) if (i != slot && !IsEmpty(i) && slots[i].CanFight) n++;
                banner = 1f + n * p.value / 100f;
            }
            foreach (var p in slots[slot].OnPassives)
            {
                if (p == null || p.effect != PassiveEffect.DefensePerRowClass || !RowUtil.CanUse(p.usableRow, row)) continue;
                int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots, n = 0;
                for (int i = from; i < to; i++)
                    if (!IsEmpty(i) && slots[i].CanFight && (slots[i].data.classTypes & p.allyClass) != 0) n++;
                int bonus = n * p.value;
                if (p.maxValue > 0) bonus = System.Math.Min(bonus, p.maxValue);
                return banner * (1f + bonus / 100f);
            }
            return banner;
        }

        /// <summary>의형제 (특성): 같은 열 같은 병종 다른 아군 1명마다 방어 +% (출진 칸만, 1 = 그대로). 전투 계산 (BattleSimulator.Defense)과 같게.</summary>
        public float SwornBrotherDefenseFactor(int slot)
        {
            if (IsEmpty(slot) || slot >= BattleSlots || !slots[slot].CanFight || !slots[slot].HasTrait(TraitId.SwornBrother)) return 1f;
            int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots, n = 0;
            for (int i = from; i < to; i++)
                if (i != slot && !IsEmpty(i) && slots[i].CanFight && (slots[i].data.classTypes & slots[slot].data.classTypes) != 0) n++;
            return 1f + n * TraitTable.SwornBrotherDef / 100f;
        }

        /// <summary>
        /// 부대 구성으로 정해지는 특성 (출진 칸만, 12-23). 전투 계산 (BattleSimulator)과 같게.
        ///   후방 지휘 = 같은 후열의 다른 아군이 주는 명중 · 외톨이 = 공격 · 회피 % · 충성 = 공격 %.
        /// 라운드 · 남은 HP에 따라 전투 중 바뀌는 특성 (배수진 · 늦깎이 등)은 넣지 않는다.
        /// </summary>
        public void SquadTraitStat(int slot, int stat, out int percent, out int flat)
        {
            percent = 0; flat = 0;
            if (IsEmpty(slot) || slot >= BattleSlots || !slots[slot].CanFight) return;
            int from = IsFront(slot) ? 0 : FrontSlots, to = IsFront(slot) ? FrontSlots : BattleSlots, others = 0, commanders = 0;
            for (int i = from; i < to; i++)
            {
                if (i == slot || IsEmpty(i) || !slots[i].CanFight) continue;
                others++;
                if (slots[i].HasTrait(TraitId.RearCommand)) commanders++;
            }
            if (stat == TraitTable.ACC && !IsFront(slot)) flat += commanders * TraitTable.RearCommandAcc;
            if ((stat == TraitTable.ATK || stat == TraitTable.EVA) && slots[slot].HasTrait(TraitId.LoneWolf))
                percent += others == 0 ? TraitTable.LoneWolfBonus : TraitTable.LoneWolfPenalty;
            if (stat == TraitTable.ATK && slots[slot].HasTrait(TraitId.Loyal))
                percent += LeaderDeployed ? TraitTable.LoyalAtk : TraitTable.LoyalFallenAtk;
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
            slots[slot].StatBonus(stat, row, out percent, out flat); // 특성 + 레벨업 성장
        }

        /// <summary>출진 칸에 살아 있는 유닛 수.</summary>
        public int AliveBattleCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < BattleSlots; i++) if (!IsEmpty(i) && slots[i].CanFight) n++;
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
                if (!IsEmpty(i) || !IsOpen(i)) continue;
                slots[i] = member;
                return i;
            }
            return -1;
        }

        /// <summary>
        /// 이 칸의 유닛을 대기 칸으로 옮긴다 (회복소에 들어갈 때). 빈 대기 칸이 없으면 회복소에 없는 대기 유닛과 자리를 바꾼다.
        /// 옮겨간 칸 번호. 대기 칸이 모두 병상에 있는 유닛이면 -1 (그 유닛은 출진 칸에 남은 채 쉰다).
        /// </summary>
        public int MoveToReserve(int slot)
        {
            if (IsEmpty(slot)) return -1;
            if (IsReserve(slot)) return slot;
            for (int i = BattleSlots; i < TotalSlots; i++)
                if (IsOpen(i) && IsEmpty(i)) { Swap(slot, i); return i; }
            for (int i = BattleSlots; i < TotalSlots; i++)
                if (!IsEmpty(i) && !slots[i].IsRecovering) { Swap(slot, i); return i; }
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
            if (!IsOpen(a) || !IsOpen(b)) return; // 아직 열지 않은 대기 칸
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
