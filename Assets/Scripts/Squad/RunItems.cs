using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 전투와 전투 사이에 쓰는 것 (GDD 20장): 가방 · 이어지는 사기 · 다음 전투에 적용할 아이템 · 보상 카드 받기.
    /// PR 모드 (PrRun)와 캠페인 (CampaignProgress)이 같이 쓴다 (12-25에 PrRun에서 나눔).
    /// </summary>
    public abstract class RunItems
    {
        /// <summary>환혼단으로 유닛이 일어났을 때 (캠페인: 상처를 셀 때 쓴다)</summary>
        protected virtual void OnRevived(SquadMember m) { }

        /// <summary>아이템을 쓸 부대</summary>
        protected abstract SquadState ItemSquad { get; }

        /// <summary>가방 창 위쪽에 보이는 가진 것 (PR = 공적, 캠페인 = 모은 전리품)</summary>
        public abstract string MoneyText { get; }
        /// <summary>전투 사이 회복량 배율 (땅 특성, 캠페인만)</summary>
        public virtual float HealFactor => 1f;

        public readonly Bag bag = new Bag();
        /// <summary>지금 우리 사기: 보스까지 전투마다 이어지고, 다음 구간 (캠페인은 다음 출진)에서 다시 가득 찬다 (GDD 14.3, 12-24)</summary>
        public int morale = Battle.BattleSimulator.MoraleMax;
        /// <summary>전고: 다음 전투 시작 사기 + (전투를 시작하면 0)</summary>
        public int pendingMorale;
        /// <summary>탁주: 다음 전투 동안 아군 공격 +% (전투를 시작하면 0)</summary>
        public int pendingAttackPercent;

        public const int RewardChoices = 3;

        // ─────────────────────────────────────────────────────
        // 회유 (GDD 19장): PR과 캠페인이 같은 방법으로 데려온다
        // ─────────────────────────────────────────────────────

        /// <summary>회유한 유닛이 들어갈 칸: 빈 대기 칸 → 빈 출진 칸 (그 유닛에 맞는 열 먼저, 다음 전투부터 싸움). 모두 찼으면 -1.</summary>
        public int FreeSlotFor(UnitData data)
        {
            int reserve = FreeReserveSlot(ItemSquad);
            return reserve >= 0 ? reserve : FreeBattleSlot(ItemSquad, data);
        }

        /// <summary>빈 대기 칸 (열린 칸만, 없으면 -1).</summary>
        public static int FreeReserveSlot(SquadState squad)
        {
            for (int i = SquadState.BattleSlots; i < SquadState.TotalSlots; i++) if (squad.IsOpen(i) && squad.IsEmpty(i)) return i;
            return -1;
        }

        /// <summary>
        /// 빈 출진 칸: 궁병 계열은 후열, 나머지는 전열 먼저 (없으면 다른 열, 모두 찼으면 -1).
        /// 같은 열에서는 앞뒤가 짝이 맞는 가로줄부터 (12-27: 후열은 바로 앞 칸의 전열이 막아 준다).
        /// </summary>
        public static int FreeBattleSlot(SquadState squad, UnitData data)
        {
            bool back = PrTestSquad.IsBackUnit(data);
            for (int pass = 0; pass < 2; pass++)
            {
                bool wantFront = back != (pass == 0);
                int any = -1;
                for (int i = 0; i < SquadState.BattleSlots; i++)
                {
                    if (!squad.IsEmpty(i) || SquadState.IsFront(i) != wantFront) continue;
                    if (!squad.IsEmpty((i + SquadState.FrontSlots) % SquadState.BattleSlots)) return i;
                    if (any < 0) any = i;
                }
                if (any >= 0) return any;
            }
            return -1;
        }

        /// <summary>회유한 유닛은 잃은 HP의 이만큼 (%)을 회복하고 들어온다 (12-23, 사용자).</summary>
        public const int RecruitHealLostPercent = 50;

        /// <summary>회유한 유닛이 들어올 때의 HP 비율 (예: 40% → 70%).</summary>
        public static float RecruitHpRatio(float hpRatio)
        {
            float r = Mathf.Clamp01(hpRatio);
            return r + (1f - r) * RecruitHealLostPercent / 100f;
        }

        /// <summary>
        /// 회유한 적을 slot (대기 칸, 또는 빈 출진 칸)에 넣는다 (그 적의 레벨 그대로, 잃은 HP의 절반 회복, 특성은 새로 뽑음).
        /// 그 칸에 유닛이 있으면 내보내고 바꾼다 (12-23). 리더와 회복소에 있는 유닛의 칸은 바꿀 수 없다 (null).
        /// </summary>
        public SquadMember Recruit(UnitData data, int level, float hpRatio, int slot, System.Random rng)
        {
            var squad = ItemSquad;
            if (data == null || !squad.IsOpen(slot) || (!SquadState.IsReserve(slot) && !squad.IsEmpty(slot))) return null;
            if (!squad.IsEmpty(slot) && (squad.slots[slot].IsLeader || squad.slots[slot].IsRecovering)) return null;
            var m = NewMember(data, level, rng);
            m.hpRatio = RecruitHpRatio(hpRatio);
            if (!squad.IsEmpty(slot)) OnReplaced(squad.slots[slot]);
            squad.slots[slot] = m;
            OnRecruited(m);
            return m;
        }

        /// <summary>이 레벨의 새 부대원: 지금 레벨까지의 성장은 평균값 (적으로 있을 때와 같음), 특성은 새로 뽑음.</summary>
        protected static SquadMember NewMember(UnitData data, int level, System.Random rng)
        {
            var m = new SquadMember(data, Mathf.Clamp(level, 1, SquadMember.MaxLevel), 0);
            m.SetEnemyGrowth();
            m.RollTraits(rng);
            return m;
        }

        /// <summary>회유한 유닛이 부대에 들어온 뒤 (PR = 해금 기록, 캠페인 = 이번 웨이브에서 데려온 유닛).</summary>
        protected abstract void OnRecruited(SquadMember m);

        /// <summary>회유한 유닛에게 자리를 내주고 떠나는 유닛 (캠페인 = 끼던 아이템을 돌려받는다).</summary>
        protected virtual void OnReplaced(SquadMember m) { }

        /// <summary>부대에 쓰러진 유닛이 있나 (환혼단이 잘 나온다)</summary>
        protected bool AnyDead
        {
            get
            {
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!ItemSquad.IsEmpty(i) && ItemSquad.slots[i].IsDead && !ItemSquad.slots[i].IsRecovering) return true;
                return false;
            }
        }

        /// <summary>후보 (w = 잘 나오는 정도) 중에서 겹치지 않게 3장을 뽑는다.</summary>
        protected static List<RewardOption> PickRewards(List<(RewardOption o, int w)> pool, System.Random rng)
        {
            var list = new List<RewardOption>();
            while (list.Count < RewardChoices && pool.Count > 0)
            {
                int total = 0;
                foreach (var p in pool) total += p.w;
                int r = rng.Next(total), k = 0;
                for (; k < pool.Count - 1; k++) { if (r < pool[k].w) break; r -= pool[k].w; }
                list.Add(pool[k].o);
                pool.RemoveAt(k);
            }
            return list;
        }

        /// <summary>보상 한 장을 받는다. 가방이 꽉 차 못 받으면 false (discard = 대신 버릴 칸, 있으면 버리고 받는다).</summary>
        public virtual bool TakeReward(RewardOption o, BagItem discard = null)
        {
            if (o == null) return false;
            if (!bag.CanAdd(o.kind, o.bookClass))
            {
                if (discard == null) return false;
                bag.Discard(discard);
            }
            return bag.Add(o.kind, o.bookClass);
        }

        /// <summary>주먹밥: 이 아군이 있는 열에서 HP를 회복할 아군들 (출진 칸 · 살아 있고 · 다친 유닛). 고른 유닛이 쓰러졌거나 대기 칸이면 없음.</summary>
        public List<SquadMember> HealRowTargets(SquadMember target)
        {
            var list = new List<SquadMember>();
            int slot = target != null ? ItemSquad.IndexOf(target) : -1;
            if (slot < 0 || SquadState.IsReserve(slot) || target.IsDead) return list;
            int from = SquadState.IsFront(slot) ? 0 : SquadState.FrontSlots;
            for (int i = from; i < from + SquadState.FrontSlots; i++)
                if (!ItemSquad.IsEmpty(i) && ItemInfo.CanUseOn(ItemKind.HealRow, ItemSquad.slots[i])) list.Add(ItemSquad.slots[i]);
            return list;
        }

        /// <summary>가방에서 이 아이템을 쓸 때 이 아군을 고를 수 있나.</summary>
        public bool CanUseOn(ItemKind k, SquadMember m) =>
            k == ItemKind.HealRow ? HealRowTargets(m).Count > 0 : ItemInfo.CanUseOn(k, m);

        /// <summary>
        /// 아이템을 쓴다. target = 회복 · 부활 대상 (아니면 null). 성공하면 결과 문장, 못 쓰면 null + why.
        /// </summary>
        public string UseItem(BagItem it, SquadMember target, out string why)
        {
            why = null;
            if (it == null) { why = "아이템이 없다."; return null; }
            var k = it.kind;
            string name = it.Name;
            if (k == ItemKind.Book) { why = "병법서는 PR이 끝난 뒤 메인 화면에서 쓴다."; return null; }
            if (k == ItemKind.HealRow)
            {
                var row = HealRowTargets(target);
                if (row.Count == 0) { why = "HP가 줄어든 아군이 있는 열을 고르세요."; return null; }
                foreach (var m in row) m.hpRatio = Mathf.Min(1f, m.hpRatio + ItemInfo.HealRatio(k, m) * HealFactor);
                bag.UseOne(it);
                return $"「{name}」 사용 → {(SquadState.IsFront(ItemSquad.IndexOf(target)) ? "전열" : "후열")} 아군 {row.Count}명 HP 회복";
            }
            if (ItemInfo.NeedsTarget(k))
            {
                if (!ItemInfo.CanUseOn(k, target)) { why = k == ItemKind.Revive ? "쓰러진 아군에게만 쓸 수 있다." : "HP가 줄어든 아군에게만 쓸 수 있다."; return null; }
                if (k == ItemKind.Revive)
                {
                    target.hpRatio = ItemInfo.RevivePercent / 100f;
                    OnRevived(target);
                }
                else target.hpRatio = Mathf.Min(1f, target.hpRatio + ItemInfo.HealRatio(k, target) * HealFactor);
                bag.UseOne(it);
                return k == ItemKind.Revive
                    ? $"「{name}」 사용 → {target.data.unitName} 부활! (HP {target.CurrentHp}/{target.MaxHp})"
                    : $"「{name}」 사용 → {target.data.unitName} HP {target.CurrentHp}/{target.MaxHp}";
            }
            if (k == ItemKind.WarDrum)
            {
                if (pendingMorale > 0) { why = "이미 다음 전투에 전고를 울리기로 했다."; return null; }
                if (morale >= Battle.BattleSimulator.MoraleMax) { why = "사기가 이미 가득 차 있다."; return null; }
                pendingMorale = ItemInfo.WarDrumMorale;
                bag.UseOne(it);
                return $"「전고」 사용 → 다음 전투를 시작할 때 사기 +{ItemInfo.WarDrumMorale}.";
            }
            if (k == ItemKind.Wine)
            {
                if (pendingAttackPercent > 0) { why = "이미 다음 전투에 탁주를 돌렸다."; return null; }
                pendingAttackPercent = ItemInfo.WinePercent;
                bag.UseOne(it);
                return $"「탁주」 사용 → 다음 전투 동안 아군 공격 +{ItemInfo.WinePercent}%.";
            }
            why = "쓸 수 없는 아이템이다.";
            return null;
        }
    }
}
