using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>보상 종류 (지도 보상 칸 · 결과 화면 아이콘).</summary>
    public enum RewardKind { Gold, Book, Merit, Exp, Gear, Item }

    /// <summary>보상 한 칸: 종류 · 양 (병법서는 계열도).</summary>
    public class RewardItem
    {
        public RewardKind kind;
        public int amount;
        public ClassType bookClass;
        /// <summary>장착 아이템 (kind가 Gear일 때)</summary>
        public GearItem gear;
        /// <summary>가방 아이템 (kind가 Item일 때, 잃은 것을 보일 때만)</summary>
        public ItemKind item;

        public RewardItem(ItemKind item, int amount)
        {
            kind = RewardKind.Item;
            this.item = item;
            this.amount = amount;
        }

        public RewardItem(GearItem gear)
        {
            kind = RewardKind.Gear;
            amount = 1;
            this.gear = gear;
        }

        public RewardItem(RewardKind kind, int amount, ClassType bookClass = ClassType.None)
        {
            this.kind = kind;
            this.amount = amount;
            this.bookClass = bookClass;
        }

        /// <summary>아이콘 안 짧은 이름 (예: 금, 기병서, 공적, 경험)</summary>
        public string ShortName
        {
            get
            {
                switch (kind)
                {
                    case RewardKind.Gold: return "금";
                    case RewardKind.Book: return CampaignProgress.ClassShort(bookClass) + "병서";
                    case RewardKind.Merit: return "공적";
                    case RewardKind.Gear: return gear.Name;
                    case RewardKind.Item: return ItemInfo.Name(item, ClassType.None);
                    default: return "경험";
                }
            }
        }

        /// <summary>임시 아이콘 바탕색 (그림 아이콘이 생기기 전까지)</summary>
        public Color IconColor
        {
            get
            {
                switch (kind)
                {
                    case RewardKind.Gold: return new Color(0.75f, 0.6f, 0.15f);
                    case RewardKind.Book: return new Color(0.25f, 0.45f, 0.75f);
                    case RewardKind.Merit: return new Color(0.7f, 0.25f, 0.22f);
                    case RewardKind.Gear: return Color.Lerp(gear.Color, Color.black, 0.45f);
                    case RewardKind.Item: return ItemInfo.ColorOf(item);
                    default: return new Color(0.25f, 0.6f, 0.35f);
                }
            }
        }

        /// <summary>아이콘 아래 개수 글 (군자금 · 경험치는 숫자, 아이템은 등급, 나머지는 ×N)</summary>
        public string CountText => kind == RewardKind.Gear ? gear.GradeName : kind == RewardKind.Gold || kind == RewardKind.Exp ? amount.ToString() : "×" + amount;

        /// <summary>마우스를 올렸을 때의 설명 (군자금 · 공적은 이름으로 알 수 있어 빈 글)</summary>
        public string Desc => kind == RewardKind.Gear ? $"{gear.GradeName} {gear.ColoredName}\n{gear.Desc}"
            : kind == RewardKind.Book ? ItemInfo.Desc(ItemKind.Book, bookClass) : kind == RewardKind.Item ? ItemInfo.Desc(item, ClassType.None) : "";
    }

    /// <summary>웨이브가 어떻게 끝났나.</summary>
    public enum WaveOutcome { Won, Retreat, Lost }

    /// <summary>웨이브 결과 화면에 보여줄 내용 (군자금 · 땅 · 리더 상처).</summary>
    public class WaveReport
    {
        public WaveOutcome outcome;
        /// <summary>이긴 전투 수</summary>
        public int battlesWon;
        /// <summary>전투마다 모은 전리품 군자금 (전멸이면 잃은 양)</summary>
        public int lootGold;
        /// <summary>결과 화면에 아이콘으로 하나씩 보여줄 보상 (군자금 · 병법서 · 공적)</summary>
        public readonly List<RewardItem> rewards = new List<RewardItem>();
        /// <summary>유닛별 경험치 반영 결과 (부대 칸 번호 순, 빈 칸은 null)</summary>
        public SquadMember.ExpResult[] exp;
        /// <summary>웨이브 완료 보너스 (클리어만)</summary>
        public int bonusGold;
        /// <summary>결과 반영 뒤 보유 군자금</summary>
        public int goldAfter;
        /// <summary>퇴각 · 전멸로 잃은 것 (어둡게 보인다)</summary>
        public readonly List<RewardItem> lost = new List<RewardItem>();
        /// <summary>싸운 땅 이름 (빈 글 = 보이지 않음: 평정한 신야)</summary>
        public string landName = "";
        /// <summary>수비 칸 대신 보일 글: 땅을 얻음 · 두목을 잡음 · 성문이 닫힘 (빈 글 = 수비 칸)</summary>
        public string landCaption = "";
        /// <summary>landCaption이 좋은 소식인가</summary>
        public bool landWon;
        /// <summary>싸운 땅의 수비 칸: 최대 · 싸우기 전 · 지금</summary>
        public int defenseMax, defenseBefore, defenseAfter;
        /// <summary>이번에 상처를 입었나 (부대 칸 번호 순)</summary>
        public readonly bool[] wounded = new bool[SquadState.TotalSlots];
        /// <summary>큰 소식만 한 줄씩: 이벤트 완료 · 세력 멸망 · 본거지 열림 · 장수 출현 · 전사 · 화면에 없는 부대의 소식. 땅 · 상처 · 보상은 그림으로 보인다</summary>
        public readonly List<string> lines = new List<string>();
        public bool gameOver;
        /// <summary>결과를 반영하기 직전의 부대 (칸 번호 순, 빈 칸은 null). 전사해서 부대에서 빠진 유닛도 결과 카드에는 나온다.</summary>
        public SquadMember[] members;
    }

    /// <summary>
    /// 천하 지도 한 판의 진행 (땅 · 턴 · 군자금 · 회복소 · 가방 · 병법서 · 숙련도). 씬이 바뀌어도 RunState에 남는다.
    ///   땅 · 점령 · 턴은 CampaignLands.cs, 시나리오 이벤트는 CampaignEvents.cs, 장착 아이템은 CampaignGear.cs, 전황 일지는 CampaignNews.cs.
    ///   부대: 처음 하나, 이벤트를 시작해 동료가 합류할 때마다 하나 더 (최대 3, CampaignEvents.cs). 한 턴에 한 부대만 출진. 공용 대기 칸 = 평정한 지역 수.
    ///   전투를 이길 때마다 보상 카드 3장 중 1장. 끝까지 이기면 모두 챙김, 퇴각 = 조금만 챙김, 전멸 = 그 웨이브에서 얻은 것을 모두 잃음.
    ///   웨이브가 끝날 때: 군자금 받기, 회복소 남은 턴 -1 (0이면 HP 100%로 복귀),
    ///   쓰러졌던 리더는 HP 1로 돌아오고 상처 +1 (3개면 게임 오버).
    ///   쓰러진 채 끝난 일반 유닛도 상처 +1 (3개면 전사, 12-25).
    /// 지도로 돌아오면 살아 있는 유닛은 모두 HP 100% (12-15). 쓰러진 유닛은 회복소 부활로만.
    /// </summary>
    public partial class CampaignProgress : RunItems
    {
        // ── 군자금 (임시 수치) ──
        //   전투마다 전리품을 모으고 (퇴각하면 조금만 가져감, 전멸하면 잃음), 웨이브를 끝까지 이기면 완료 보너스 (18.5)
        //   길마다 주는 군자금 · 경험치 · 병법서 · 공적은 데이터에 있다 (CampaignRoute)
        public const int StartGold = 200;
        /// <summary>퇴각할 때 들고 돌아가는 것 (★ 임시, 12-25 사용자: 대부분 잃고 조금만): 모은 군자금의 % · 보상 카드로 얻은 것 중 무작위 개수</summary>
        public const int RetreatGoldPercent = 25, RetreatKeepCards = 1;

        // ── 보상 카드가 나오는 정도 (★ 임시) ──
        /// <summary>적 세력: 그 지역의 책 / 다른 책 / 한 번에 나오는 책 카드 수</summary>
        public const int RegionBookWeight = 4, OtherBookWeight = 1, FactionBookCards = 2;
        /// <summary>신야 산적: 궁병서 (다른 책은 OtherBookWeight), 책 카드는 한 번에 1장까지 — 책보다 군자금을 많이 주는 곳</summary>
        public const int HomeArcherBookWeight = 2, HomeBookCards = 1;
        /// <summary>회복약 등급이 오르는 적 레벨: 약초 → 탕약 → 화타의 비약</summary>
        public const int HealMediumLevel = 8, HealLargeLevel = 15;

        // ── 회복소 (임시 수치) ──
        /// <summary>병상 수 (부활 · 상처 치료가 함께 쓴다)</summary>
        public const int BedCount = 3;
        /// <summary>부활 비용 (12-25, 사용자: 모든 유닛 같음)</summary>
        public const int ReviveCost = 80;
        /// <summary>병상에 눕는 턴 수: 부활 · 상처 치료 (12-26, 사용자: 상처도 병상 1턴)</summary>
        public const int ReviveTurns = 1, CureTurns = 1;
        /// <summary>상처 1개 치료 비용: 장수 / 일반 유닛 (★ 임시)</summary>
        public const int WoundCureCost = 400, UnitWoundCureCost = 200;

        // ── 모병소 (★ 임시 수치, 12-25) ──
        /// <summary>한 턴에 나오는 후보 수 / 그중 같은 종류는 이만큼까지</summary>
        public const int RecruitCount = 3, RecruitSameMax = 2;
        /// <summary>모병 비용 = 유닛 코스트 × 이 값 (코스트 2 = 120, 3 = 180)</summary>
        public const int RecruitCostPerUnitCost = 60;
        /// <summary>후보 레벨 = 부대 평균 레벨 − 이 값 (최소 1)</summary>
        public const int RecruitLevelGap = 2;

        // ── 부대 (12-25) ──
        public const int MaxSquads = 3;
        /// <summary>공용 대기 칸의 최대 수 (평정한 지역 하나에 1칸)</summary>
        public const int MaxBench = 4;
        /// <summary>합류하는 장수의 레벨 = 첫 부대 평균 레벨 − 이 값 (최소 1)</summary>
        public const int JoinLevelGap = 2;
        /// <summary>평정한 신야의 산적에게서는 적 레벨 + 이 값이 될 때까지만 경험치를 얻는다 (★ 임시)</summary>
        public const int CalmExpLevels = 2;

        public readonly CampaignData data;
        /// <summary>지금 턴 (출진 · 쉬기 · 빈 땅 얻기마다 +1).</summary>
        public int turn = 1;
        public int gold = StartGold;
        /// <summary>자동 저장하는 판인가 (메인 화면에서 시작하거나 이어한 판만, CampaignSave).</summary>
        public bool autosave;
        /// <summary>지금 웨이브에 나가 있나 (출진 ~ 결과가 정해질 때까지). 총공격은 한 번이라도 싸웠으면 문을 고르는 동안에도.</summary>
        public bool InWave => attackingRoute != null || (assault != null && assault.fought);
        /// <summary>지금 싸우러 간 웨이브가 보스 웨이브인가.</summary>
        public bool attackingBoss;
        /// <summary>지금 싸우러 간 길 (웨이브 + 보상)</summary>
        public CampaignRoute attackingRoute;
        /// <summary>산적 토벌 단계 (0 = 1단계). 두목을 이길 때마다 +1, 마지막 두목까지 이기면 평정 (IsHomeCalm).</summary>
        public int homeLevel;
        /// <summary>이번 웨이브에서 모은 전리품 군자금 (아직 손에 넣지 않음).</summary>
        public int waveLootGold;
        /// <summary>이번 웨이브에서 보상 카드로 얻은 병법서: 계열 (0 보병 · 1 궁병 · 2 기병). 아직 손에 넣지 않음.</summary>
        public readonly int[] waveBooks = new int[3];
        /// <summary>이번 웨이브에서 이긴 전투 수.</summary>
        public int waveBattlesWon;
        /// <summary>지도로 돌아오면 전황 일지 창을 띄울까 (턴이 지날 때 켜지고, 한 번 보여주면 꺼짐).</summary>
        public bool newsPending;
        /// <summary>지난 턴이 끝날 때 회복소에서 돌아온 유닛 이름 (전황 일지용).</summary>
        public readonly List<string> lastReturned = new List<string>();
        /// <summary>이번 턴에 일어난 사건 (얻은 땅 · 장수 이동 · 수비 회복 · 모병 소식, 전황 일지에 올린다).</summary>
        public readonly List<NewsItem> turnEvents = new List<NewsItem>();

        /// <summary>가진 병법서: 계열 (0 보병 · 1 궁병 · 2 기병). [편성]에서 숙련도를 올리는 데 쓴다.</summary>
        private readonly int[] books = new int[3];
        /// <summary>캠페인 숙련도 (유닛 에셋 이름 → 0~5단계). PR의 숙련도 (MetaProgress)와 따로다.</summary>
        private readonly Dictionary<string, int> mastery = new Dictionary<string, int>();
        /// <summary>캠페인에서 모은 공적 (쌓이기만 한다, 쓰는 곳은 나중에 정한다).</summary>
        public int merit;
        /// <summary>내 부대들 (첫 부대 = 시작할 때의 부대). 지금 고른 부대 = RunState.Squad.</summary>
        public readonly List<SquadState> squads = new List<SquadState>();
        /// <summary>공용 대기 칸: 어느 부대에도 속하지 않은 유닛 (경험치 없음). BenchOpen칸까지 쓸 수 있다.</summary>
        public readonly SquadMember[] bench = new SquadMember[MaxBench];
        /// <summary>리더 상처가 3개가 되어 게임 오버.</summary>
        public bool IsGameOver { get; private set; }

        /// <summary>회복소의 병상 (null = 빈 칸).</summary>
        public readonly SquadMember[] beds = new SquadMember[BedCount];

        public CampaignProgress(CampaignData data)
        {
            this.data = data;
            lands = new LandProgress[data != null && data.lands != null ? data.lands.Length : 0];
            factions = new FactionProgress[data != null && data.factions != null ? data.factions.Length : 0];
            ResetLands();
        }

        // ─────────────────────────────────────────────────────
        // 신야 산적 (12-25): 토벌 단계 → 평정
        // ─────────────────────────────────────────────────────

        /// <summary>산적 토벌 데이터 칸 수 (마지막 = 평정한 뒤).</summary>
        private int HomeSlotCount => data != null && data.homeStages != null ? data.homeStages.Length : 0;

        private static bool HasBoss(CampaignStage s) => s != null && s.bossRoute != null && s.bossRoute.wave != null;

        /// <summary>두목이 있는 산적 토벌 단계 수.</summary>
        public int HomeLevelCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < HomeSlotCount; i++) if (HasBoss(data.homeStages[i])) n++;
                return n;
            }
        }

        /// <summary>신야를 평정했나: 마지막 두목까지 이겨 두목 · 수비가 없다.</summary>
        public bool IsHomeCalm => HomeStage != null && !HasBoss(HomeStage);

        /// <summary>지금 단계의 산적 토벌 (데이터가 없으면 null).</summary>
        public CampaignStage HomeStage => HomeSlotCount > 0 ? data.homeStages[Mathf.Clamp(homeLevel, 0, HomeSlotCount - 1)] : null;

        // ─────────────────────────────────────────────────────
        // 출진
        // ─────────────────────────────────────────────────────

        /// <summary>출진: 어느 땅의 어떤 웨이브인지 기억해 두고, 그 웨이브를 돌려준다. (사기는 가득, 이번 웨이브에서 얻은 것은 0부터). 본거지는 BeginAssault로.</summary>
        public WaveData BeginAttack(int t, int route)
        {
            var next = CanAttackLand(t) && !IsCapital(t) ? NextRoute(t, route) : null;
            if (next == null || InWave) return null;
            attackingLand = t;
            attackingBoss = BossNext(t);
            attackingRoute = next;
            attackingGear = TurnGearOf(t, route);
            attackingPick = attackingBoss ? BossPick(t) : -1;
            morale = Battle.BattleSimulator.MoraleMax;
            StartLoot();
            return next.wave;
        }

        /// <summary>출진 · 총공격을 시작할 때: 얻은 것은 0부터, 이미 쓰러져 있던 유닛을 적어 둔다.</summary>
        private void StartLoot()
        {
            booksBefore = TotalBooks;
            fallenBefore.Clear();
            foreach (var m in AllMembers()) if (m.IsDead) fallenBefore.Add(m);
            ResetLoot();
        }

        /// <summary>이 부대로 출진할 수 있나: 싸울 유닛이 있고, 장수가 병상에 누워 있지 않다.</summary>
        public static bool CanSortie(SquadState squad) =>
            squad != null && squad.AliveBattleCount > 0 && (LeaderOf(squad) == null || !LeaderOf(squad).IsRecovering);

        /// <summary>출진할 때 이미 쓰러져 있던 유닛 (이번 웨이브에서 쓰러진 것이 아니므로 상처가 늘지 않는다)</summary>
        private readonly HashSet<SquadMember> fallenBefore = new HashSet<SquadMember>();

        /// <summary>환혼단으로 일어난 유닛이 이번 웨이브에서 다시 쓰러지면 상처를 센다.</summary>
        protected override void OnRevived(SquadMember m) => fallenBefore.Remove(m);

        private void ResetLoot()
        {
            waveRecruits.Clear();
            waveLootGold = 0;
            waveBattlesWon = 0;
            System.Array.Clear(waveBooks, 0, waveBooks.Length);
            foreach (var it in bag.items) it.fromThisWave = false;
        }

        // ─────────────────────────────────────────────────────
        // 전리품 (진군 · 퇴각)
        // ─────────────────────────────────────────────────────

        /// <summary>지금 싸우는 땅의 특성 (없으면 null).</summary>
        public LandTrait AttackingTrait => Land(attackingLand) != null ? Land(attackingLand).trait : null;

        /// <summary>땅 특성에 따라 전투 사이의 회복량도 달라진다 (깊은 밀림).</summary>
        public override float HealFactor => AttackingTrait != null ? AttackingTrait.HealFactor : 1f;

        public bool AttackingHome => attackingLand != NoLand && attackingLand == HomeLand;

        /// <summary>지금 웨이브에서 전투 1번 이길 때마다 얻는 전리품.</summary>
        public int BattleGold => attackingRoute != null ? attackingRoute.battleGold : 0;

        /// <summary>지금 웨이브를 끝까지 이기면 받는 완료 보너스.</summary>
        public int ClearGold => attackingRoute != null ? attackingRoute.clearGold * ClearTimes : 0;

        /// <summary>완료 보너스 · 공적의 배수 (총공격 = 문 수)</summary>
        private int ClearTimes => assault != null ? assault.gates.Count : 1;
        /// <summary>완료 병법서의 배수</summary>
        public int ClearBookTimes => assault != null ? AssaultBookTimes : 1;

        /// <summary>전투 1번 승리: 전리품을 모은다 (웨이브가 끝날 때 손에 들어옴). 얻은 양을 돌려준다.</summary>
        public int AddBattleLoot()
        {
            waveBattlesWon++;
            int g = BattleGold;
            waveLootGold += g;
            return g;
        }

        /// <summary>전투 1번 이길 때 받는 경험치 (보스 전투는 더 많이).</summary>
        public int BattleExp => attackingRoute != null ? attackingRoute.battleExp : 0;

        /// <summary>웨이브를 끝까지 이기면 받는 경험치 보너스.</summary>
        public int WaveClearExp => attackingRoute != null ? attackingRoute.clearExp : 0;

        // ─────────────────────────────────────────────────────
        // 전투 뒤 보상 카드 (12-25, PR과 같은 3장 중 1장). 지역마다 나오는 책이 다르다
        // ─────────────────────────────────────────────────────

        protected override SquadState ItemSquad => RunState.Squad;

        public override string MoneyText => $"모은 전리품  군자금 <color=#ffd27a>{waveLootGold}</color>  ·  {BookLine(waveBooks)}";

        /// <summary>"보병서 1 · 궁병서 2" (없으면 "병법서 없음")</summary>
        public static string BookLine(int[] counts)
        {
            var parts = new List<string>();
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0) parts.Add($"{ItemInfo.Name(ItemKind.Book, BookClasses[i])} {counts[i]}");
            return parts.Count > 0 ? string.Join(" · ", parts) : "병법서 없음";
        }

        /// <summary>회복약 등급: 그 지역의 적 레벨로. 보스전 · 공략의 마지막 전투는 한 등급 위.</summary>
        private static ItemKind HealTier(int enemyLevel, bool better)
        {
            int tier = (enemyLevel >= HealLargeLevel ? 2 : enemyLevel >= HealMediumLevel ? 1 : 0) + (better ? 1 : 0);
            return tier <= 0 ? ItemKind.HealSmall : tier == 1 ? ItemKind.HealMedium : ItemKind.HealLarge;
        }

        /// <summary>이번 승리의 보상 후보 3장. lastBattle = 웨이브의 마지막 전투.</summary>
        public List<RewardOption> RollRewards(bool bossBattle, bool lastBattle, System.Random rng)
        {
            if (attackingRoute != null && attackingRoute.noCards) return new List<RewardOption>(); // 평정한 뒤의 산적
            var pool = new List<(RewardOption o, int w)>();
            // 책: 이 지역의 책이 잘 나오고, 다른 책도 조금씩. 책은 가방과 상관없이 따로 챙긴다
            var fa = OwnerFaction(attackingLand);
            var main = AttackingHome || fa == null ? ClassType.Archer : fa.bookClass;
            int mainWeight = AttackingHome ? HomeArcherBookWeight : RegionBookWeight;
            var bookPool = new List<ClassType>(BookClasses);
            for (int n = AttackingHome ? HomeBookCards : FactionBookCards; n > 0; n--)
            {
                int Weight(ClassType c) => BookIndex(c) == BookIndex(main) ? mainWeight : OtherBookWeight;
                int total = 0;
                foreach (var c in bookPool) total += Weight(c);
                int r = rng.Next(total), k = 0;
                for (; k < bookPool.Count - 1; k++) { if (r < Weight(bookPool[k])) break; r -= Weight(bookPool[k]); }
                pool.Add((new RewardOption { kind = ItemKind.Book, bookClass = bookPool[k] }, Weight(bookPool[k])));
                bookPool.RemoveAt(k);
            }

            int level = AttackingLevel;
            void AddItem(ItemKind kind, int weight)
            {
                if (!bag.IsMaxed(kind, ClassType.None)) pool.Add((new RewardOption { kind = kind }, weight));
            }
            AddItem(HealTier(level, bossBattle || (lastBattle && attackingRoute != null && attackingRoute.betterLastReward)), 3);
            if (level < HealLargeLevel) AddItem(ItemKind.HealRow, 2);
            AddItem(ItemKind.Revive, AnyDead ? 3 : 1);
            AddItem(ItemKind.WarDrum, 1);
            AddItem(ItemKind.Wine, 1);
            return PickRewards(pool, rng);
        }

        /// <summary>보상 한 장을 받는다. 병법서는 가방에 넣지 않고 따로 챙긴다 (전멸하면 잃는다).</summary>
        public override bool TakeReward(RewardOption o, BagItem discard = null)
        {
            if (o != null && o.kind == ItemKind.Book) { waveBooks[BookIndex(o.bookClass)]++; return true; }
            if (!base.TakeReward(o, discard)) return false;
            var it = bag.Find(o.kind, o.bookClass);
            if (it != null) it.fromThisWave = true;
            return true;
        }

        /// <summary>
        /// 경험치를 부대에 모은다 (pendingExp). fought = 이 전투에 나온 유닛. 끝까지 살아남은 출전 유닛 = 전부,
        /// 쓰러진 유닛 · 대기 유닛 = 절반, 회복소 = 없음. 쉬는 부대 · 공용 대기 유닛도 없음.
        /// </summary>
        public void GiveExp(SquadState squad, int amount, ICollection<SquadMember> fought)
        {
            if (squad == null || amount <= 0) return;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.IsRecovering || m.level >= ExpLevelCap) continue;
                bool full = fought != null && fought.Contains(m) && !m.IsDead;
                m.pendingExp += full ? amount : amount / 2;
            }
        }

        /// <summary>
        /// 이 레벨부터는 지금 웨이브에서 경험치를 얻지 못한다. 평정한 신야의 남은 산적 = 그곳의 적 레벨 + CalmExpLevels (새 부대를 키우는 곳), 나머지 = 제한 없음.
        /// </summary>
        private int ExpLevelCap => AttackingHome && IsHomeCalm ? CalmExpLevel : SquadMember.MaxLevel + 1;

        /// <summary>평정한 신야에서는 이 레벨보다 낮은 유닛만 경험치를 얻는다.</summary>
        public int CalmExpLevel => EnemyLevel(HomeLand, null) + CalmExpLevels;

        public static string ClassShort(ClassType c) =>
            (c & ClassType.Infantry) != 0 ? "보" : (c & ClassType.Archer) != 0 ? "궁" : (c & ClassType.Cavalry) != 0 ? "기" : "?";

        /// <summary>병법서 계열 순서 (책 칸 번호 0 · 1 · 2)</summary>
        public static readonly ClassType[] BookClasses = { ClassType.Infantry, ClassType.Archer, ClassType.Cavalry };

        private static int BookIndex(ClassType c) =>
            (c & ClassType.Infantry) != 0 ? 0 : (c & ClassType.Archer) != 0 ? 1 : 2;

        public int BookCount(ClassType c) => books[BookIndex(c)];

        public void AddBooks(ClassType c, int amount)
        {
            int i = BookIndex(c);
            books[i] = Mathf.Max(0, books[i] + amount);
        }

        public int Skills(string unit) => mastery.TryGetValue(unit, out int skills) ? skills : 0;

        /// <summary>숙련도 전부 (저장용)</summary>
        public IEnumerable<KeyValuePair<string, int>> AllMastery => mastery;

        public void SetSkills(string unit, int skills) => mastery[unit] = skills & MetaProgress.AllSkills;

        /// <summary>
        /// 이 길을 끝까지 이기면 받는 보상 (지도 보상 칸). 경험치는 출전 유닛 1명 기준. 전투마다 고르는 보상 카드는 따로.
        /// </summary>
        public static List<RewardItem> WaveRewards(CampaignRoute route)
        {
            var list = new List<RewardItem>();
            if (route == null) return list;
            int battles = route.wave != null && route.wave.battles != null ? route.wave.battles.Length : 0;
            list.Add(new RewardItem(RewardKind.Gold, battles * route.battleGold + route.clearGold));
            if (route.clearBooks != null)
                foreach (var b in route.clearBooks) if (b != null) list.Add(new RewardItem(RewardKind.Book, b.count, b.bookClass));
            if (route.merit > 0) list.Add(new RewardItem(RewardKind.Merit, route.merit));
            int exp = battles * route.battleExp + route.clearExp;
            if (exp > 0) list.Add(new RewardItem(RewardKind.Exp, exp));
            return list;
        }

        /// <summary>모은 것을 손에 넣는다: 군자금 · 카드로 얻은 병법서 (+ 끝까지 이겼으면 완료 보상). 결과 화면 아이콘도 채운다.</summary>
        private void TakeLoot(WaveReport r, bool cleared)
        {
            r.lootGold = waveLootGold;
            r.bonusGold = cleared ? ClearGold : 0;
            int total = r.lootGold + r.bonusGold;
            gold += total;
            r.goldAfter = gold;
            if (total > 0) r.rewards.Add(new RewardItem(RewardKind.Gold, total));

            var got = (int[])waveBooks.Clone();
            if (cleared && attackingRoute != null && attackingRoute.clearBooks != null)
                foreach (var b in attackingRoute.clearBooks) if (b != null) got[BookIndex(b.bookClass)] += b.count * ClearBookTimes;
            for (int i = 0; i < got.Length; i++)
            {
                if (got[i] <= 0) continue;
                books[i] += got[i];
                r.rewards.Add(new RewardItem(RewardKind.Book, got[i], BookClasses[i]));
            }
            if (cleared && attackingRoute != null && attackingRoute.merit > 0)
            {
                merit += attackingRoute.merit * ClearTimes;
                r.rewards.Add(new RewardItem(RewardKind.Merit, attackingRoute.merit * ClearTimes));
            }
        }

        /// <summary>
        /// 웨이브 승리 처리 (전리품 + 완료 보너스 · 땅 · 회복소 · 리더 상처). 결과 화면에 보여줄 내용을 돌려준다.
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveWon(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Won, battlesWon = waveBattlesWon };
            var lines = r.lines;
            int pacified = PacifiedCount;
            TakeGear(r, attackingGear != null ? attackingGear.gear : null);
            TakeLoot(r, true); // 군자금 = 전리품 + 완료 보너스, 병법서 = 카드 + 완료 보상, 공적
            ReportLand(r, attackingLand, () => WinLand(attackingLand, attackingBoss, lines));

            EndWave(squad, r, squad != null && squad.LeaderSlot >= 0 && squad.slots[squad.LeaderSlot].IsDead);
            if (PacifiedCount > pacified) lines.Add($"공용 대기 칸이 {BenchOpen}칸이 되었다.");
            return r;
        }

        // ── 테스트: [성공] (전투를 건너뛰고 지도 구조를 시험) ──
        /// <summary>남은 전투를 건너뛸 때 쓰러지는 일반 유닛의 최대 수: 정찰 / 공략 · 장수전</summary>
        private const int TestFallenScout = 1, TestFallenHard = 2;

        /// <summary>
        /// 테스트: 남은 전투 (from번부터)를 모두 이긴 것으로 친다. 군자금 · 경험치는 실제와 같은 양, 보상 카드는 전투마다 실제 후보 3장 중 하나를 무작위로 받는다.
        /// 일반 유닛은 무작위로 몇 명 쓰러진다 (정찰 0 ~ 1명, 나머지 0 ~ 2명). 리더는 쓰러지지 않는다. 이어서 OnWaveWon을 부른다.
        /// </summary>
        public void TestWinBattles(SquadState squad, WaveData wave, int from)
        {
            int total = wave.battles.Length;
            int max = !attackingBoss && attackingRoute.defenseDown <= 1 ? TestFallenScout : TestFallenHard;
            // 몇 명이 어느 전투에서 쓰러지나
            var fallsAt = new List<int>();
            for (int n = rng.Next(max + 1); n > 0; n--) fallsAt.Add(rng.Next(from, total));
            for (int b = from; b < total; b++)
            {
                var fought = new List<SquadMember>();
                for (int i = 0; i < SquadState.BattleSlots; i++)
                    if (!squad.IsEmpty(i) && squad.slots[i].CanFight) fought.Add(squad.slots[i]);
                foreach (int at in fallsAt)
                {
                    var units = fought.FindAll(m => !m.IsLeader && !m.IsDead);
                    if (at == b && units.Count > 0) units[rng.Next(units.Count)].hpRatio = 0f;
                }
                bool last = b == total - 1;
                AddBattleLoot();
                GiveExp(squad, BattleExp, fought);
                if (last) GiveExp(squad, WaveClearExp, fought);
                var cards = RollRewards(wave.battles[b].isBoss, last, rng);
                // 가방이 꽉 차 못 받는 카드면 다른 카드
                while (cards.Count > 0)
                {
                    var o = cards[rng.Next(cards.Count)];
                    if (TakeReward(o)) break;
                    cards.Remove(o);
                }
            }
        }

        /// <summary>
        /// 진군 대신 퇴각 (전투 전에 고름, 첫 전투 전에도): 모은 것의 대부분을 잃고 조금만 들고 돌아간다 (12-25, 사용자).
        /// 턴은 지나가고, 수비는 그대로이고 완료 보너스는 없다. 회유한 유닛과 경험치는 남는다.
        /// 리더가 이미 쓰러져 있었으면 상처 +1 (승리 때와 같음). 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveRetreat(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Retreat, battlesWon = waveBattlesWon };
            LoseMostLoot(r.lost);
            ReportLand(r, attackingLand, null);
            TakeLoot(r, false);
            EndWave(squad, r, squad != null && squad.LeaderSlot >= 0 && squad.slots[squad.LeaderSlot].IsDead);
            return r;
        }

        /// <summary>퇴각하면 들고 돌아갈 군자금.</summary>
        public int RetreatGold => waveLootGold * RetreatGoldPercent / 100;

        /// <summary>이번 웨이브에서 보상 카드로 얻어 아직 가지고 있는 것 (병법서 권수 + 아이템 수).</summary>
        public int WaveCardCount
        {
            get
            {
                int n = 0;
                foreach (int b in waveBooks) n += b;
                foreach (var it in bag.items) if (it.fromThisWave) n++;
                return n;
            }
        }

        /// <summary>퇴각: 군자금은 일부만, 보상 카드로 얻은 책 · 아이템은 무작위로 몇 개만 남기고 버린다.</summary>
        private void LoseMostLoot(List<RewardItem> lost)
        {
            var booksBeforeLoss = (int[])waveBooks.Clone();
            int goldLost = waveLootGold - RetreatGold;
            waveLootGold -= goldLost;
            if (goldLost > 0) lost.Add(new RewardItem(RewardKind.Gold, goldLost));
            while (WaveCardCount > RetreatKeepCards)
            {
                int k = rng.Next(WaveCardCount);
                int book = 0;
                for (; book < waveBooks.Length && k >= waveBooks[book]; book++) k -= waveBooks[book];
                if (book < waveBooks.Length)
                {
                    waveBooks[book]--;
                    continue;
                }
                var item = bag.items.FindAll(it => it.fromThisWave)[k];
                bag.items.Remove(item);
                lost.Add(new RewardItem(item.kind, item.count));
            }
            for (int i = 0; i < waveBooks.Length; i++)
                if (booksBeforeLoss[i] > waveBooks[i]) lost.Add(new RewardItem(RewardKind.Book, booksBeforeLoss[i] - waveBooks[i], BookClasses[i]));
        }

        /// <summary>
        /// 웨이브 전멸 = 지도로 퇴각. 턴은 지나가고 (회복소 진행) 이번 웨이브에서 얻은 것 (군자금 · 병법서 · 아이템)은 잃는다. 수비는 그대로 (장수에게 졌으면 조금 회복된다).
        /// 리더는 쓰러졌든 대기 칸에 있었든 상처 +1 (쓰러졌으면 HP 1). 일반 유닛은 쓰러진 채 상처 +1 (3개면 전사, 아니면 회복소에서 부활).
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveLost(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Lost, battlesWon = waveBattlesWon };
            LoseLoot(r, squad);
            ReportLand(r, attackingLand, () => { if (attackingBoss) LoseToGeneral(attackingLand, r.lines); });
            EndWave(squad, r, true);
            return r;
        }

        /// <summary>이번 웨이브에서 얻은 것 (군자금 · 병법서 · 아이템 · 회유한 유닛)을 모두 잃는다.</summary>
        private void LoseLoot(WaveReport r, SquadState squad)
        {
            r.lootGold = waveLootGold; // 잃은 양
            r.goldAfter = gold;
            var gone = new List<string>();
            if (r.lootGold > 0) r.lost.Add(new RewardItem(RewardKind.Gold, r.lootGold));
            for (int i = 0; i < waveBooks.Length; i++)
                if (waveBooks[i] > 0) r.lost.Add(new RewardItem(RewardKind.Book, waveBooks[i], BookClasses[i]));
            foreach (var it in bag.items) if (it.fromThisWave) r.lost.Add(new RewardItem(it.kind, it.count));
            bag.items.RemoveAll(it => it.fromThisWave);
            foreach (var m in waveRecruits)
            {
                int at = squad != null ? squad.IndexOf(m) : -1;
                if (at < 0) continue; // 웨이브 도중에 다른 유닛과 바꿔 이미 떠남
                squad.Remove(at);
                gone.Add(m.data.unitName);
            }
            waveRecruits.Clear();
            if (gone.Count > 0) r.lines.Add($"회유했던 {Korean.With(string.Join(" · ", gone), "이", "가")} 떠났다");
        }

        /// <summary>웨이브가 끝날 때 공통: 턴 넘기기 (EndTurn), 상처 (리더 · 일반 유닛), 살아 있는 유닛 HP 100%, 전황 일지 예약. moreWounds = 함께 싸운 다른 부대의 상처 (총공격).</summary>
        private void EndWave(SquadState squad, WaveReport r, bool woundLeader, System.Action moreWounds = null)
        {
            int land = attackingLand;
            lastLand = land; // 전황 일지가 보여줄 땅
            gotBooks = TotalBooks > booksBefore;
            attackingLand = NoLand;
            attackingRoute = null;
            attackingGear = null;
            assault = null;
            // 다음 전투에 쓰려던 전고 · 탁주는 웨이브가 끝나면 사라진다
            pendingMorale = 0;
            pendingAttackPercent = 0;
            foreach (var m in waveRecruits) persuaded.Add(m.data.name); // 살아 돌아온 종류만 (전멸이면 이미 비어 있다)
            ResetLoot();

            // 경험치 반영 (웨이브 동안 모은 것, 넘치면 다음 레벨로)
            r.exp = new SquadMember.ExpResult[SquadState.TotalSlots];
            r.members = new SquadMember[SquadState.TotalSlots];
            var woundsBefore = new int[SquadState.TotalSlots];
            for (int i = 0; squad != null && i < SquadState.TotalSlots; i++)
            {
                r.members[i] = squad.IsEmpty(i) ? null : squad.slots[i];
                if (r.members[i] != null) woundsBefore[i] = r.members[i].wounds;
            }
            if (squad != null)
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!squad.IsEmpty(i)) r.exp[i] = squad.slots[i].ApplyPendingExp(rng);

            EndTurn(land);

            if (squad != null) WoundFallenUnits(squad, r.lines, true);
            int ls = squad != null ? squad.LeaderSlot : -1;
            if (ls >= 0 && woundLeader) WoundLeader(squad.slots[ls], r.lines, true);
            for (int i = 0; i < SquadState.TotalSlots; i++) r.wounded[i] = r.members[i] != null && r.members[i].wounds > woundsBefore[i];
            moreWounds?.Invoke();
            r.gameOver = IsGameOver;
            if (!IsGameOver) HealAllAlive();
        }

        /// <summary>지도로 돌아올 때: 살아 있는 유닛(돌아온 리더 포함)은 모두 HP 100%. 쓰러진 유닛은 그대로.</summary>
        private void HealAllAlive()
        {
            foreach (var m in AllMembers())
                if (!m.IsDead && !m.IsRecovering && m.hpRatio < 1f) m.hpRatio = 1f;
        }

        /// <summary>이번 웨이브에서 쓰러진 채 끝난 일반 유닛: 상처 +1. 3개면 전사 (부대에서 영영 빠진다, 12-25 사용자). shown = 결과 화면에 서 있는 부대 (상처는 유닛 밑에 보이므로 글로 쓰지 않는다).</summary>
        private void WoundFallenUnits(SquadState squad, List<string> lines, bool shown = false)
        {
            var killed = new List<string>();
            var hurt = new List<string>();
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                var m = squad.IsEmpty(i) ? null : squad.slots[i];
                if (m == null || m.IsLeader || !m.IsDead || m.IsRecovering || fallenBefore.Contains(m)) continue;
                m.wounds++;
                if (m.IsKilled)
                {
                    squad.Remove(i);
                    Unequip(m); // 아이템은 보관함으로
                    killed.Add($"{m.data.unitName} (Lv {m.level})");
                }
                else hurt.Add($"{m.data.unitName} {m.wounds} / {SquadMember.MaxWounds}");
            }
            // 전사는 가장 큰 소식이라 맨 위에
            if (killed.Count > 0) lines.Insert(0, $"<color=#ff6b5e>전사: {string.Join(", ", killed)}</color>");
            if (hurt.Count > 0 && !shown) lines.Add($"상처를 입었다: {string.Join(", ", hurt)}");
        }

        /// <summary>리더 상처 +1 (쓰러져 있었으면 HP 1로). 3개면 게임 오버.</summary>
        private void WoundLeader(SquadMember leader, List<string> lines, bool shown = false)
        {
            leader.wounds++;
            if (leader.IsDead) leader.hpRatio = 1f / leader.MaxHp; // 살아 돌아옴 (지도로 오면 HP 100%로 회복)
            if (leader.wounds >= SquadMember.MaxWounds)
            {
                IsGameOver = true;
                lines.Add($"<color=#ff6b5e>{Korean.With(leader.data.unitName, "이", "가")} 세 번째 상처를 입었다. 게임 오버</color>");
            }
            else if (!shown)
                lines.Add($"상처를 입었다: {leader.data.unitName} {leader.wounds} / {SquadMember.MaxWounds}");
        }

        /// <summary>병상의 남은 턴을 줄이고, 다 된 유닛은 HP 100%로 있던 자리에 돌려보낸다. 상처 치료면 상처 −1.</summary>
        private void TickBeds()
        {
            for (int i = 0; i < beds.Length; i++)
            {
                var m = beds[i];
                if (m == null || --m.recoveryTurns > 0) continue;
                if (m.recovery == RecoveryKind.Cure) m.wounds = Mathf.Max(0, m.wounds - 1);
                m.hpRatio = 1f;
                LeaveBed(i);
                lastReturned.Add(m.data.unitName);
            }
        }

        private readonly System.Random rng = new System.Random(System.Environment.TickCount);

        // ─────────────────────────────────────────────────────
        // 회유 · 모병소 · 내보내기 (12-25, GDD 12.8)
        // ─────────────────────────────────────────────────────

        /// <summary>이번 웨이브에서 회유한 유닛 (전멸하면 잃는다)</summary>
        private readonly List<SquadMember> waveRecruits = new List<SquadMember>();
        /// <summary>이 캠페인에서 회유해 데려온 적이 있는 유닛 종류 (에셋 이름). 그 유닛의 고향이 내 땅이면 모병 후보로 나온다.</summary>
        public readonly HashSet<string> persuaded = new HashSet<string>();
        /// <summary>지금 모병 후보 (데려간 칸은 null)</summary>
        public readonly SquadMember[] recruits = new SquadMember[RecruitCount];
        /// <summary>후보를 뽑은 턴 (지금 턴과 다르면 새로 뽑는다)</summary>
        public int recruitTurn;

        protected override void OnRecruited(SquadMember m) => waveRecruits.Add(m);
        protected override void OnReplaced(SquadMember m) => Unequip(m); // 떠나는 유닛의 아이템은 보관함으로

        public static int RecruitCost(UnitData d) => d != null ? d.cost * RecruitCostPerUnitCost : 0;

        /// <summary>
        /// 지금 모병 후보로 나올 수 있는 유닛: 기본 유닛 + 회유한 적이 있고 고향 땅이 내 것인 유닛 (12-26, 신야는 평정한 뒤).
        /// </summary>
        public List<UnitData> RecruitPool(UnitData[] basics)
        {
            var pool = new List<UnitData>();
            void Add(UnitData u) { if (u != null && !u.isLeader && !pool.Contains(u)) pool.Add(u); }
            if (basics != null) foreach (var u in basics) Add(u);
            for (int t = 0; t < lands.Length; t++)
                if (GivesRecruits(t)) foreach (var u in Land(t).originUnits) if (u != null && persuaded.Contains(u.name)) Add(u);
            return pool;
        }

        /// <summary>연구소 목록 (12-25): 합류한 장수 → 모병소에 나올 수 있는 유닛 → 그 밖에 데리고 있는 유닛, 종류마다 하나씩.</summary>
        public List<UnitData> ResearchUnits(UnitData[] basics)
        {
            var list = new List<UnitData>();
            var mine = AllMembers();
            foreach (var m in mine) if (m.IsLeader && !list.Contains(m.data)) list.Add(m.data);
            foreach (var u in RecruitPool(basics)) if (!list.Contains(u)) list.Add(u);
            foreach (var m in mine) if (!list.Contains(m.data)) list.Add(m.data);
            return list;
        }

        /// <summary>턴이 바뀌었으면 모병 후보를 새로 뽑는다 (지도에 들어올 때마다 부른다). 데려가지 않은 후보는 떠난다.</summary>
        public void RollRecruits(UnitData[] basics)
        {
            if (recruitTurn == turn) return;
            var pool = RecruitPool(basics);
            if (pool.Count == 0) return; // 지도 씬을 아직 다시 만들지 않음 (5번 메뉴) → 만든 뒤 바로 뽑는다
            recruitTurn = turn;
            int best = 1; // 가장 강한 부대 기준 (새 부대를 채울 때도 쓸 만하게)
            foreach (var s in squads) best = Mathf.Max(best, AverageLevel(s));
            int level = Mathf.Max(1, best - RecruitLevelGap);

            var used = new Dictionary<UnitData, int>();
            for (int i = 0; i < recruits.Length; i++)
            {
                recruits[i] = null;
                if (pool.Count == 0) continue;
                var u = pool[rng.Next(pool.Count)];
                recruits[i] = NewMember(u, level, rng);
                used.TryGetValue(u, out int k);
                used[u] = k + 1;
                if (k + 1 >= RecruitSameMax) pool.Remove(u);
            }
            NoteNewRecruits(basics);
        }

        /// <summary>모병한 유닛이 들어갈 칸: 빈 출진 칸 (그 유닛에 맞는 열 먼저) → 빈 대기 칸. 모두 찼으면 -1.</summary>
        public static int HireSlot(SquadState squad, UnitData data)
        {
            int battle = FreeBattleSlot(squad, data);
            return battle >= 0 ? battle : FreeReserveSlot(squad);
        }

        /// <summary>이 부대에 자리가 있거나, 없으면 공용 대기 칸이 비어 있나.</summary>
        public bool HasRoomFor(SquadState squad, UnitData data) => HireSlot(squad, data) >= 0 || FreeBenchSlot >= 0;

        public bool CanHire(SquadState squad, int i) =>
            i >= 0 && i < recruits.Length && recruits[i] != null && squad != null
            && gold >= RecruitCost(recruits[i].data) && HasRoomFor(squad, recruits[i].data);

        /// <summary>후보 하나를 군자금으로 데려온다. 부대가 꽉 찼으면 공용 대기 칸으로.</summary>
        public bool Hire(SquadState squad, int i)
        {
            if (!CanHire(squad, i)) return false;
            var m = recruits[i];
            gold -= RecruitCost(m.data);
            int at = HireSlot(squad, m.data);
            if (at >= 0) squad.slots[at] = m;
            else bench[FreeBenchSlot] = m;
            recruits[i] = null;
            return true;
        }

        /// <summary>부대에서 내보낼 수 있나: 리더와 회복소에 있는 유닛은 안 된다.</summary>
        public static bool CanDismiss(SquadMember m) => m != null && m.data != null && !m.IsLeader && !m.IsRecovering;

        /// <summary>부대 · 공용 대기 칸에서 내보낸다 (돈은 돌려받지 않고, 돌아오지 않는다).</summary>
        public bool Dismiss(SquadMember m)
        {
            if (!CanDismiss(m)) return false;
            int b = System.Array.IndexOf(bench, m);
            if (b >= 0) { Unequip(m); bench[b] = null; return true; }
            var squad = SquadOf(m);
            if (squad == null) return false;
            Unequip(m);
            squad.Remove(squad.IndexOf(m));
            return true;
        }

        // ─────────────────────────────────────────────────────
        // 부대 · 공용 대기 칸 (12-25, GDD 12.6)
        // ─────────────────────────────────────────────────────

        public static SquadMember LeaderOf(SquadState s) => s != null && s.LeaderSlot >= 0 ? s.slots[s.LeaderSlot] : null;

        /// <summary>모든 부대원 + 공용 대기 유닛</summary>
        public IEnumerable<SquadMember> AllMembers()
        {
            foreach (var s in squads)
                for (int i = 0; i < SquadState.TotalSlots; i++) if (!s.IsEmpty(i)) yield return s.slots[i];
            foreach (var m in bench) if (m != null) yield return m;
        }

        /// <summary>이 유닛이 속한 부대 (공용 대기 칸이면 null)</summary>
        public SquadState SquadOf(SquadMember m) => m != null ? squads.Find(s => s.IndexOf(m) >= 0) : null;

        /// <summary>있는 곳 글: "부대 2" · "공용 대기"</summary>
        public string PlaceName(SquadMember m)
        {
            int i = squads.IndexOf(SquadOf(m));
            return i >= 0 ? $"부대 {i + 1}" : "공용 대기";
        }

        /// <summary>부대 평균 레벨 (빈 부대 = 1)</summary>
        public static int AverageLevel(SquadState s)
        {
            int sum = 0, n = 0;
            for (int i = 0; s != null && i < SquadState.TotalSlots; i++)
                if (!s.IsEmpty(i)) { sum += s.slots[i].level; n++; }
            return n > 0 ? Mathf.RoundToInt((float)sum / n) : 1;
        }

        /// <summary>평정한 지역 수 (신야 평정 + 멸망시킨 세력)</summary>
        public int PacifiedCount
        {
            get
            {
                int n = IsHomeCalm ? 1 : 0;
                for (int f = 0; f < factions.Length; f++) if (IsDestroyed(f)) n++;
                return n;
            }
        }

        /// <summary>열린 공용 대기 칸 수 = 평정한 지역 수</summary>
        public int BenchOpen => Mathf.Min(PacifiedCount, MaxBench);

        /// <summary>빈 공용 대기 칸 (없으면 -1)</summary>
        public int FreeBenchSlot
        {
            get
            {
                for (int i = 0; i < BenchOpen; i++) if (bench[i] == null) return i;
                return -1;
            }
        }

        /// <summary>
        /// 부대 칸과 공용 대기 칸을 맞바꾼다 (빈 칸과도 가능). 장수는 부대를 떠날 수 없고, 회복소 유닛은 움직일 수 없다.
        /// </summary>
        public bool SwapWithBench(SquadState squad, int slot, int benchSlot)
        {
            if (squad == null || !squad.IsOpen(slot) || benchSlot < 0 || benchSlot >= BenchOpen) return false;
            var a = squad.IsEmpty(slot) ? null : squad.slots[slot];
            var b = bench[benchSlot];
            if ((a != null && (a.IsLeader || a.IsRecovering)) || (b != null && b.IsRecovering)) return false;
            squad.slots[slot] = b;
            bench[benchSlot] = a;
            return true;
        }

        // ─────────────────────────────────────────────────────
        // 회복소
        // ─────────────────────────────────────────────────────

        /// <summary>상처 1개 치료 비용: 장수는 비싸고 일반 유닛은 싸다.</summary>
        public static int CureCost(SquadMember m) => m != null && m.IsLeader ? WoundCureCost : UnitWoundCureCost;

        /// <summary>이 유닛에게 병상에서 할 수 있는 일: 쓰러졌으면 부활, 상처가 있으면 상처 치료, 아니면 (또는 이미 누워 있으면) 없음.</summary>
        public static RecoveryKind CareFor(SquadMember m) =>
            m == null || m.data == null || m.IsRecovering ? RecoveryKind.None : m.IsDead ? RecoveryKind.Revive : m.wounds > 0 ? RecoveryKind.Cure : RecoveryKind.None;

        public static int CareCost(SquadMember m)
        {
            var care = CareFor(m);
            return care == RecoveryKind.Revive ? ReviveCost : care == RecoveryKind.Cure ? CureCost(m) : 0;
        }

        /// <summary>빈 병상 (없으면 -1)</summary>
        public int FreeBed => System.Array.IndexOf(beds, null);

        /// <summary>빈 병상에 눕힌다 (into = 고른 병상, 없으면 첫 빈 병상): 돈을 내고, 그 부대의 대기 칸으로 옮겨 잠근다 (공용 대기 유닛은 그 자리에서).</summary>
        public bool PutInBed(SquadMember m, int into = -1)
        {
            var care = CareFor(m);
            int bed = into >= 0 ? into : FreeBed, cost = CareCost(m);
            if (care == RecoveryKind.None || bed < 0 || bed >= beds.Length || beds[bed] != null || gold < cost) return false;
            var squad = SquadOf(m);
            int from = squad != null ? squad.IndexOf(m) : -1;
            if (squad == null && System.Array.IndexOf(bench, m) < 0) return false;
            if (squad != null) squad.MoveToReserve(from); // 대기 칸이 모자라면 (한 부대에서 3명째) 출진 칸에 남은 채 쉰다

            gold -= cost;
            m.recovery = care;
            m.recoveryTurns = care == RecoveryKind.Revive ? ReviveTurns : CureTurns;
            m.recoveryStartTurn = turn;
            m.recoveryPaid = cost;
            m.recoveryFromSlot = from;
            beds[bed] = m;
            return true;
        }

        /// <summary>넣은 그 턴 안이면 뺄 수 있다 (낸 돈을 돌려받음).</summary>
        public bool CanTakeFromBed(int bed) =>
            bed >= 0 && bed < beds.Length && beds[bed] != null && beds[bed].recoveryStartTurn == turn;

        public bool TakeFromBed(int bed)
        {
            if (!CanTakeFromBed(bed)) return false;
            gold += beds[bed].recoveryPaid;
            LeaveBed(bed);
            return true;
        }

        /// <summary>병상에서 일어난다. 눕기 전의 출진 칸이 비어 있으면 그 자리로, 아니면 대기 칸에 그대로.</summary>
        private void LeaveBed(int bed)
        {
            var m = beds[bed];
            beds[bed] = null;
            m.recovery = RecoveryKind.None;
            m.recoveryTurns = 0;
            m.recoveryPaid = 0;
            var squad = SquadOf(m);
            int from = m.recoveryFromSlot;
            if (squad != null && from >= 0 && from < SquadState.BattleSlots && squad.IsEmpty(from)) squad.Swap(squad.IndexOf(m), from);
        }

        /// <summary>상처 입은 모든 사람 (장수 먼저, 그다음 상처가 많은 순서)</summary>
        public List<SquadMember> Wounded()
        {
            var list = new List<SquadMember>();
            for (int n = SquadMember.MaxWounds; n > 0; n--)
                foreach (var m in AllMembers()) if (m.IsLeader && m.wounds == n) list.Add(m);
            for (int n = SquadMember.MaxWounds; n > 0; n--)
                foreach (var m in AllMembers()) if (!m.IsLeader && m.wounds == n) list.Add(m);
            return list;
        }
    }
}
