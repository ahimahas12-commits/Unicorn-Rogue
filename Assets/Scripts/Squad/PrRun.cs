using System.Collections.Generic;
using UnityEngine;
using UnicornRogue.Battle;

namespace UnicornRogue
{
    /// <summary>
    /// PR 모드 (12-23 새 구조, GDD 19장): 지도 없이 정해진 이야기의 전투를 이어서 한다. 전멸 = 게임 오버 → 메인 화면.
    ///   유비 편 20전투 = 산적 (1~5) → 형남 4군 (6~10) → 유장군 1단계 (11~15) → 유장군 2단계 (16~20).
    ///   한 단계 = 전투 5번 (일반 4 + 보스 1). 단계를 끝낼 때마다 (= 보스를 잡을 때마다) 모두 HP 100% + 부활.
    ///   적 레벨 = 아군 예상 레벨 (전투 번호로 계산) 언저리 ~ 살짝 위, 레벨에 따라 쓰는 기술이 늘어난다 (EnemyLevels).
    /// 웨이브는 CampaignData.prStories의 것을 순서대로 WaveController에 넘긴다.
    /// </summary>
    public class PrRun
    {
        /// <summary>한 단계 = 전투 5번 (일반 4 + 보스 1)</summary>
        public const int BattlesPerSegment = 5;

        public readonly PrStory story;
        public readonly SquadState squad;

        /// <summary>지금 단계 번호 (0 = 산적 토벌)</summary>
        public int segment;
        /// <summary>시작한 단계 번호 (0 = 처음부터). 중간부터면 재화 · 해금은 그대로, 장수 클리어만 치지 않는다 (12-23)</summary>
        public readonly int startSegment;
        /// <summary>이긴 전투 수</summary>
        public int battlesWon;

        public PrRun(SquadState squad, PrStory story, int startSegment = 0)
        {
            this.startSegment = Mathf.Clamp(startSegment, 0, story.stages.Length - 1);
            segment = this.startSegment;
            this.squad = squad;
            this.story = story;
            HealAll(squad);
        }

        /// <summary>끝까지 플레이할 수 있는 이야기인가 (모든 단계의 웨이브가 있음).</summary>
        public static bool IsPlayable(PrStory st)
        {
            if (st == null || st.stages == null || st.stages.Length == 0) return false;
            foreach (var s in st.stages)
                if (s == null || s.wave == null || s.wave.battles == null || s.wave.battles.Length != BattlesPerSegment) return false;
            return true;
        }

        public int TotalBattles => BattlesPerSegment * story.stages.Length;

        /// <summary>지금 단계 이름 (제목 줄)</summary>
        public string SegmentName => story.stages[segment].stageName;

        /// <summary>지금이 마지막 단계인가</summary>
        public bool IsLastSegment => segment >= story.stages.Length - 1;

        public WaveData CurrentWave => story.stages[segment].wave;

        /// <summary>다음 단계로 넘어가고 그 웨이브를 돌려준다 (마지막이면 null).</summary>
        public WaveData NextSegment()
        {
            if (IsLastSegment) return null;
            segment++;
            return CurrentWave;
        }

        /// <summary>전체 몇 번째 전투인가 (1부터). 지금 단계 안 번호(0부터)를 받는다.</summary>
        public int GlobalBattleNumber(int indexInSegment) => segment * BattlesPerSegment + indexInSegment + 1;

        // ─────────────────────────────────────────────────────
        // 보상 (★ 임시): 전투마다 공적. 보스를 이기면 병법서 1권을 꼭 준다 (가방과 상관없이 따로 챙김, 12-23)
        // ─────────────────────────────────────────────────────

        public const int NormalBattleMerit = 1, BossBattleMerit = 4;

        public int merit;
        /// <summary>보스를 이겨 받은 병법서 (가방에 넣지 않고 바로 챙긴 것)</summary>
        private readonly Dictionary<ClassType, int> bossBooks = new Dictionary<ClassType, int>();

        /// <summary>전투 승리 보상을 더하고 대화창 글을 돌려준다. bossStep = 이긴 보스가 강해진 단계 (BossGrowth, 0 = 처음).</summary>
        public string AddBattleReward(bool bossBattle, System.Random rng, int bossStep = 0)
        {
            int m = bossBattle ? BossBattleMerit + BossGrowth.BonusMerit(bossStep, segment) : NormalBattleMerit;
            merit += m;
            if (!bossBattle) return $"공적 +{m}";
            string text = $"공적 +{m}";
            var got = new Dictionary<ClassType, int>();
            for (int i = 0; i < 1 + BossGrowth.BonusBooks(bossStep); i++)
            {
                var cls = SquadBookClass(rng);
                got.TryGetValue(cls, out int n);
                got[cls] = n + 1;
            }
            foreach (var kv in got)
            {
                bossBooks.TryGetValue(kv.Key, out int have);
                bossBooks[kv.Key] = have + kv.Value;
                text += $" · {ItemInfo.Name(ItemKind.Book, kv.Key)} {kv.Value}권";
            }
            return text;
        }

        /// <summary>출진 중인 부대원 하나를 뽑아 그 계열 책으로 (쓸 데 있는 책이 나오게).</summary>
        private ClassType SquadBookClass(System.Random rng)
        {
            var list = new List<ClassType>();
            for (int i = 0; i < SquadState.BattleSlots; i++)
                if (!squad.IsEmpty(i)) list.Add(MetaProgress.BookClassOf(squad.slots[i].data));
            return list.Count > 0 ? list[rng.Next(list.Count)] : ClassType.Infantry;
        }

        // ─────────────────────────────────────────────────────
        // 회유 · 회차를 넘어 남기기 (GDD 19장 · 21장)
        // ─────────────────────────────────────────────────────

        /// <summary>이번 PR에서 회유로 대기 칸에 데려온 유닛 종류. PR이 끝나면 (클리어 · 전멸 모두) 처음 데려온 종류는 해금.</summary>
        public readonly List<UnitData> recruited = new List<UnitData>();
        private bool savedToMeta;

        /// <summary>회유한 유닛이 들어갈 칸: 빈 대기 칸 → 빈 출진 칸 (그 유닛에 맞는 열 먼저, 다음 전투부터 싸움). 모두 찼으면 -1.</summary>
        public int FreeSlotFor(UnitData data)
        {
            for (int i = SquadState.BattleSlots; i < SquadState.TotalSlots; i++) if (squad.IsOpen(i) && squad.IsEmpty(i)) return i;
            return FreeBattleSlot(squad, data);
        }

        /// <summary>빈 출진 칸: 궁병 계열은 후열, 나머지는 전열 먼저 (없으면 다른 열, 모두 찼으면 -1).</summary>
        public static int FreeBattleSlot(SquadState squad, UnitData data)
        {
            bool back = PrTestSquad.IsBackUnit(data);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < SquadState.BattleSlots; i++)
                    if (squad.IsEmpty(i) && SquadState.IsFront(i) != (back == (pass == 0))) return i;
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
        /// 그 칸에 유닛이 있으면 내보내고 바꾼다 (12-23). 리더 칸은 바꿀 수 없다 (null).
        /// </summary>
        public SquadMember Recruit(UnitData data, int level, float hpRatio, int slot, System.Random rng)
        {
            if (data == null || !squad.IsOpen(slot) || (!SquadState.IsReserve(slot) && !squad.IsEmpty(slot))) return null;
            if (!squad.IsEmpty(slot) && squad.slots[slot].IsLeader) return null;
            var m = new SquadMember(data, Mathf.Min(level, SquadMember.MaxLevel), 0);
            m.SetEnemyGrowth(); // 지금 레벨까지의 성장 (적으로 있을 때와 같은 평균값)
            m.RollTraits(rng);
            m.hpRatio = RecruitHpRatio(hpRatio);
            squad.slots[slot] = m;
            if (!recruited.Contains(data)) recruited.Add(data);
            return m;
        }

        /// <summary>
        /// PR이 끝날 때 (클리어 · 전멸) 한 번: 회유한 유닛 종류 해금 · 클리어한 장수 · 공적 · 병법서를 저장 (MetaProgress).
        /// 새로 열린 것은 메인 화면에서 알림 창으로 하나씩 보여준다.
        /// </summary>
        public void SaveToMeta(bool cleared, int battleReached)
        {
            if (savedToMeta) return;
            savedToMeta = true;
            var sum = new RunSummary
            {
                cleared = cleared, storyName = story.storyName, battleReached = battleReached, totalBattles = TotalBattles,
                battlesWon = battlesWon, merit = merit, startStage = startSegment > 0 ? story.stages[startSegment].stageName : "",
            };
            foreach (var u in recruited)
            {
                if (u == null) continue;
                if (!sum.recruited.Contains(u.unitName)) sum.recruited.Add(u.unitName);
                if (MetaProgress.Unlock(u, story.faction)) sum.newUnits.Add(u.unitName);
            }
            MetaProgress.AddMerit(merit);
            // 병법서: 가방에 남은 것 + 보스에게 받은 것
            foreach (var it in bag.items)
            {
                if (it.kind != ItemKind.Book) continue;
                bossBooks.TryGetValue(it.bookClass, out int n);
                bossBooks[it.bookClass] = n + it.count;
            }
            foreach (var kv in bossBooks)
            {
                MetaProgress.AddBooks(kv.Key, kv.Value);
                sum.bookCount += kv.Value;
                sum.books.Add($"{ItemInfo.Name(ItemKind.Book, kv.Key)} {kv.Value}권");
            }
            if (cleared && startSegment == 0 && squad.HasLeader) MetaProgress.RecordClear(squad.slots[squad.LeaderSlot].data.name);
            MetaProgress.RecordRun();
            MetaProgress.LastRun = sum; // 메인 화면 요약 창 (12-21)
        }

        // ─────────────────────────────────────────────────────
        // 경험치 (★ 임시, GDD 19장)
        //   한 사람 평균 = 85 + 18 × 전투 번호 (보스전 ×1.5) → 덩어리 = 평균 × 출전 인원
        //   75% = 출전 모두 똑같이 (쓰러졌으면 절반), 25% = 공헌 점수 비율
        //   리더보다 레벨이 낮으면 1레벨마다 +10% (최대 +100%). 대기 칸 (살아 있음) = 기본 몫의 절반
        //   (12-23: 늘 출전한 6명이 전투 18쯤 Lv20, 대기는 끝날 때 Lv16쯤)
        // ─────────────────────────────────────────────────────

        public const int ExpBase = 85, ExpPerBattle = 18;
        public const float BossExpFactor = 1.5f;
        public const float BaseShare = 0.75f, DeadBaseFactor = 0.5f, ReserveBaseFactor = 0.5f;
        public const float CatchUpPerLevel = 0.1f, CatchUpMax = 1f;

        public class ExpShare
        {
            public SquadMember member;
            public int amount;
            public bool fought;
            public bool dead;
            public float contribution;
            /// <summary>이번 전투 공헌 1등</summary>
            public bool mvp;
        }

        public static int AverageExp(int battleNumber, bool bossBattle) =>
            Mathf.RoundToInt((ExpBase + ExpPerBattle * Mathf.Max(1, battleNumber)) * (bossBattle ? BossExpFactor : 1f));

        /// <summary>이번 전투 경험치를 나눈다 (아직 주지는 않음).</summary>
        public static List<ExpShare> SplitExp(SquadState squad, BattleSimulator sim, int battleNumber, bool bossBattle)
        {
            var list = new List<ExpShare>();
            if (squad == null || sim == null) return list;
            int leaderLv = 1;
            int ls = squad.LeaderSlot;
            if (ls >= 0 && !squad.IsEmpty(ls)) leaderLv = squad.slots[ls].level;

            var fought = new List<BattleUnit>();
            foreach (var u in sim.units) if (u.team == Team.Ally && u.member != null) fought.Add(u);
            int n = Mathf.Max(1, fought.Count);
            float pool = AverageExp(battleNumber, bossBattle) * n;
            float basePer = pool * BaseShare / n;
            float sumC = 0f;
            foreach (var u in fought) sumC += Mathf.Max(0f, u.contribution);

            ExpShare best = null;
            foreach (var u in fought)
            {
                float c = Mathf.Max(0f, u.contribution);
                float amt = basePer * (u.IsAlive ? 1f : DeadBaseFactor)
                    + pool * (1f - BaseShare) * (sumC > 0f ? c / sumC : 1f / n);
                amt *= CatchUp(leaderLv, u.member.level);
                var sh = new ExpShare { member = u.member, amount = Mathf.Max(1, Mathf.RoundToInt(amt)), fought = true, dead = !u.IsAlive, contribution = c };
                list.Add(sh);
                if (best == null || c > best.contribution) best = sh;
            }
            if (best != null && best.contribution > 0f) best.mvp = true;

            // 대기 칸
            for (int i = SquadState.BattleSlots; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.IsDead || list.Exists(x => x.member == m)) continue;
                float amt = basePer * ReserveBaseFactor * CatchUp(leaderLv, m.level);
                list.Add(new ExpShare { member = m, amount = Mathf.Max(1, Mathf.RoundToInt(amt)) });
            }
            return list;
        }

        private static float CatchUp(int leaderLv, int lv) => 1f + Mathf.Min(CatchUpMax, CatchUpPerLevel * Mathf.Max(0, leaderLv - lv));

        /// <summary>한 묶음을 끝냈을 때 (보스를 잡았을 때): 모두 HP 100% + 부활.</summary>
        public static void HealAll(SquadState squad)
        {
            if (squad == null) return;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                m.hpRatio = 1f;
                m.recovery = RecoveryKind.None;
                m.recoveryTurns = 0;
            }
        }

        // ─────────────────────────────────────────────────────
        // 전투 뒤 보상 고르기 · 가방 (GDD 20장, 12-21, ★ 임시 수치)
        //   이길 때마다 3장 중 1장: 병법서 (계열 2가지까지) · 회복약 (약초 → 탕약 → 화타의 비약) · 주먹밥 (한 열, 전투 1~17) · 환혼단 · 전고 · 탁주
        //   회복약 등급: 전투 1~8 약초, 9~17 탕약, 18~ 화타의 비약 (보스전은 한 등급 위)
        //   이미 가진 아이템 (병법서는 5권 찬 것)은 나오지 않는다. 쓰러진 아군이 있으면 환혼단이 잘 나온다.
        // ─────────────────────────────────────────────────────

        public readonly Bag bag = new Bag();
        /// <summary>전고: 다음 전투 시작 사기 + (전투를 시작하면 0)</summary>
        public int pendingMorale;
        /// <summary>탁주: 다음 전투 동안 아군 공격 +% (전투를 시작하면 0)</summary>
        public int pendingAttackPercent;

        public const int RewardChoices = 3;
        /// <summary>주먹밥 (한 열 회복)이 나오는 마지막 전투 (화타의 비약이 나오기 전까지, 12-23)</summary>
        public const int HealRowLastBattle = 17;

        public static ItemKind HealTier(int battleNumber, bool bossBattle)
        {
            int tier = battleNumber >= 18 ? 2 : battleNumber >= 9 ? 1 : 0;
            if (bossBattle) tier++;
            return tier <= 0 ? ItemKind.HealSmall : tier == 1 ? ItemKind.HealMedium : ItemKind.HealLarge;
        }

        /// <summary>이번 승리의 보상 후보 3장.</summary>
        public List<RewardOption> RollRewards(int battleNumber, bool bossBattle, System.Random rng)
        {
            var pool = new List<(RewardOption o, int w)>();
            var classes = new List<ClassType> { ClassType.Infantry, ClassType.Archer, ClassType.Cavalry };
            for (int k = 0; k < 2; k++)
            {
                var bookClass = classes[rng.Next(classes.Count)];
                classes.Remove(bookClass);
                if (!bag.IsMaxed(ItemKind.Book, bookClass)) pool.Add((new RewardOption { kind = ItemKind.Book, bookClass = bookClass }, k == 0 ? 2 : 1));
            }
            var heal = HealTier(battleNumber, bossBattle);
            if (!bag.IsMaxed(heal, ClassType.None)) pool.Add((new RewardOption { kind = heal }, 3));
            if (battleNumber <= HealRowLastBattle && !bag.IsMaxed(ItemKind.HealRow, ClassType.None)) pool.Add((new RewardOption { kind = ItemKind.HealRow }, 2));
            bool anyDead = false;
            for (int i = 0; i < SquadState.TotalSlots; i++) if (!squad.IsEmpty(i) && squad.slots[i].IsDead) anyDead = true;
            if (!bag.IsMaxed(ItemKind.Revive, ClassType.None)) pool.Add((new RewardOption { kind = ItemKind.Revive }, anyDead ? 3 : 1));
            if (!bag.IsMaxed(ItemKind.WarDrum, ClassType.None)) pool.Add((new RewardOption { kind = ItemKind.WarDrum }, 1));
            if (!bag.IsMaxed(ItemKind.Wine, ClassType.None)) pool.Add((new RewardOption { kind = ItemKind.Wine }, 1));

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
        public bool TakeReward(RewardOption o, BagItem discard = null)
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
            int slot = target != null ? squad.IndexOf(target) : -1;
            if (slot < 0 || SquadState.IsReserve(slot) || target.IsDead) return list;
            int from = SquadState.IsFront(slot) ? 0 : SquadState.FrontSlots;
            for (int i = from; i < from + SquadState.FrontSlots; i++)
                if (!squad.IsEmpty(i) && ItemInfo.CanUseOn(ItemKind.HealRow, squad.slots[i])) list.Add(squad.slots[i]);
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
                foreach (var m in row) m.hpRatio = Mathf.Min(1f, m.hpRatio + ItemInfo.HealRatio(k, m));
                bag.UseOne(it);
                return $"「{name}」 사용 → {(SquadState.IsFront(squad.IndexOf(target)) ? "전열" : "후열")} 아군 {row.Count}명 HP 회복";
            }
            if (ItemInfo.NeedsTarget(k))
            {
                if (!ItemInfo.CanUseOn(k, target)) { why = k == ItemKind.Revive ? "쓰러진 아군에게만 쓸 수 있다." : "HP가 줄어든 아군에게만 쓸 수 있다."; return null; }
                if (k == ItemKind.Revive) target.hpRatio = ItemInfo.RevivePercent / 100f;
                else target.hpRatio = Mathf.Min(1f, target.hpRatio + ItemInfo.HealRatio(k, target));
                bag.UseOne(it);
                return k == ItemKind.Revive
                    ? $"「{name}」 사용 → {target.data.unitName} 부활! (HP {target.CurrentHp}/{target.MaxHp})"
                    : $"「{name}」 사용 → {target.data.unitName} HP {target.CurrentHp}/{target.MaxHp}";
            }
            if (k == ItemKind.WarDrum)
            {
                if (pendingMorale > 0) { why = "이미 다음 전투에 전고를 울리기로 했다."; return null; }
                pendingMorale = ItemInfo.WarDrumMorale;
                bag.UseOne(it);
                return $"「전고」 사용 → 다음 전투를 사기 +{ItemInfo.WarDrumMorale}로 시작한다.";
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
