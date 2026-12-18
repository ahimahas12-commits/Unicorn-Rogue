using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>적 세력 하나의 진행 상태.</summary>
    public class FactionProgress
    {
        /// <summary>지금 단계 (0 = 1단계). 단계 수 이상이면 멸망.</summary>
        public int stage;
        /// <summary>이번 단계 점령도 (0 ~ 목표).</summary>
        public int occupation;
        /// <summary>위협도 (0 ~ CampaignProgress.MaxThreat). 그 턴에 치지 않으면 +1, 치면 0 (15.5). 가득 차면 침공 (나중에).</summary>
        public int threat;
        /// <summary>지난 턴 위협도 (정세 보고에서 바뀐 양을 보여줄 때).</summary>
        public int lastThreat;
    }

    /// <summary>보상 종류 (지도 보상 칸 · 결과 화면 아이콘).</summary>
    public enum RewardKind { Gold, BookBasic, BookAdvanced, Merit, LeaderMerit, Exp }

    /// <summary>보상 한 칸: 종류 · 양 (병법서는 계열도).</summary>
    public class RewardItem
    {
        public RewardKind kind;
        public int amount;
        public ClassType bookClass;

        public RewardItem(RewardKind kind, int amount, ClassType bookClass = ClassType.None)
        {
            this.kind = kind;
            this.amount = amount;
            this.bookClass = bookClass;
        }

        /// <summary>아이콘 안 짧은 이름 (예: 금, 기병서, 기병서+, 공적, 장수, 경험)</summary>
        public string ShortName
        {
            get
            {
                switch (kind)
                {
                    case RewardKind.Gold: return "금";
                    case RewardKind.BookBasic: return CampaignProgress.ClassShort(bookClass) + "병서";
                    case RewardKind.BookAdvanced: return CampaignProgress.ClassShort(bookClass) + "병서+";
                    case RewardKind.Merit: return "공적";
                    case RewardKind.LeaderMerit: return "장수";
                    default: return "경험";
                }
            }
        }

        /// <summary>긴 이름 (예: 기병 초급 병법서)</summary>
        public string LongName
        {
            get
            {
                switch (kind)
                {
                    case RewardKind.Gold: return "군자금";
                    case RewardKind.BookBasic: return CampaignProgress.ClassShort(bookClass) + "병 초급 병법서";
                    case RewardKind.BookAdvanced: return CampaignProgress.ClassShort(bookClass) + "병 고급 병법서";
                    case RewardKind.Merit: return "공적";
                    case RewardKind.LeaderMerit: return "장수 공적";
                    default: return "경험치";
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
                    case RewardKind.BookBasic: return new Color(0.25f, 0.45f, 0.75f);
                    case RewardKind.BookAdvanced: return new Color(0.5f, 0.3f, 0.75f);
                    case RewardKind.Merit: return new Color(0.7f, 0.25f, 0.22f);
                    case RewardKind.LeaderMerit: return new Color(0.8f, 0.45f, 0.15f);
                    default: return new Color(0.25f, 0.6f, 0.35f);
                }
            }
        }

        /// <summary>아이콘 아래 개수 글 (군자금 · 경험치는 숫자, 나머지는 ×N)</summary>
        public string CountText => kind == RewardKind.Gold || kind == RewardKind.Exp ? amount.ToString() : "×" + amount;
    }

    /// <summary>웨이브가 어떻게 끝났나.</summary>
    public enum WaveOutcome { Won, Retreat, Lost }

    /// <summary>웨이브 결과 화면에 보여줄 내용 (군자금 · 점령도 · 리더 상처).</summary>
    public class WaveReport
    {
        public WaveOutcome outcome;
        /// <summary>이긴 전투 수</summary>
        public int battlesWon;
        /// <summary>전투마다 모은 전리품 군자금 (전멸이면 잃은 양)</summary>
        public int lootGold;
        /// <summary>결과 화면에 아이콘으로 하나씩 보여줄 보상 (군자금 · 병법서 · 공적 · 장수 공적)</summary>
        public readonly List<RewardItem> rewards = new List<RewardItem>();
        /// <summary>유닛별 경험치 반영 결과 (부대 칸 번호 순, 빈 칸은 null)</summary>
        public SquadMember.ExpResult[] exp;
        /// <summary>웨이브 완료 보너스 (클리어만)</summary>
        public int bonusGold;
        /// <summary>결과 반영 뒤 보유 군자금</summary>
        public int goldAfter;
        /// <summary>점령도 · 단계 · 산적 토벌 단계 · 리더 상처 같은 결과 글 (한 줄씩)</summary>
        public readonly List<string> lines = new List<string>();
        public bool gameOver;
    }

    /// <summary>정세 보고 한 줄의 색: 위험(빨강) · 기회(노랑) · 알림(회색).</summary>
    public enum NewsKind { Danger, Chance, Info }

    /// <summary>정세 보고 [가기] 버튼이 하는 일.</summary>
    public enum NewsAction { None, Recovery, Region, Home }

    /// <summary>정세 보고 한 줄.</summary>
    public class NewsItem
    {
        public NewsKind kind;
        public string text;
        public NewsAction action;
        /// <summary>action이 Region일 때 세력 번호</summary>
        public int region = -1;

        public NewsItem(NewsKind kind, string text, NewsAction action = NewsAction.None, int region = -1)
        {
            this.kind = kind;
            this.text = text;
            this.action = action;
            this.region = region;
        }
    }

    /// <summary>
    /// 천하 지도 한 판의 진행 (점령도 · 단계 · 턴 · 군자금 · 회복소). 씬이 바뀌어도 RunState에 남는다.
    ///   일반 웨이브 승리 → 점령도 +1. 점령도가 목표에 닿으면 다음은 보스 웨이브.
    ///   보스 승리 → 점령도 0, 다음 단계. 마지막 단계 보스까지 이기면 그 세력 멸망.
    ///   웨이브가 끝날 때: 군자금 받기, 회복소 남은 턴 -1 (0이면 HP 100%로 복귀),
    ///   쓰러졌던 리더는 HP 1로 돌아오고 상처 +1 (3개면 게임 오버).
    /// 지도로 돌아오면 살아 있는 유닛은 모두 HP 100% (12-15). 쓰러진 유닛은 회복소 부활로만.
    /// </summary>
    public class CampaignProgress
    {
        // ── 군자금 (임시 수치) ──
        //   전투마다 전리품을 모으고 (퇴각해도 가져감, 전멸하면 잃음), 웨이브를 끝까지 이기면 완료 보너스 (18.5)
        public const int StartGold = 200;
        /// <summary>일반 · 보스 웨이브 전투 1번 이길 때마다 전리품</summary>
        public const int NormalBattleGold = 20;
        /// <summary>일반 웨이브 완료 보너스 (전투 3번이면 합계 120)</summary>
        public const int NormalClearGold = 60;
        /// <summary>보스 웨이브 완료 보너스</summary>
        public const int BossClearGold = 300;
        /// <summary>내 영토 산적 토벌: 전투마다 전리품 · 완료 보너스 (전투 5번이면 합계 60)</summary>
        public const int HomeBattleGold = 10;
        public const int HomeClearGold = 10;

        // ── 경험치 (임시 수치, 12-18) ──
        //   전투 1번 이길 때마다 받고 (웨이브 결과 화면에서 한꺼번에 반영), 웨이브를 끝까지 이기면 완료 보너스.
        //   출진 칸에서 끝까지 살아남은 유닛 = 전부, 쓰러진 유닛 · 대기 유닛 = 절반, 회복소 = 없음.
        public const int NormalBattleExp = 30;
        public const int BossBattleExp = 80;
        public const int HomeBattleExp = 20;
        public const int ClearExp = 40;
        public const int HomeClearExp = 20;

        // ── 병법서 · 공적 (임시 수치, 웨이브를 끝까지 이겨야 받음) ──
        public const int NormalBooks = 1, BossBooks = 2, BossAdvancedBooksStage2 = 1;
        public const int NormalMerit = 5, BossMerit = 15, HomeMerit = 1;
        public const int BossLeaderMerit = 1;

        // ── 위협도 (15.5) ──
        public const int MaxThreat = 5;
        /// <summary>attackingFaction 값: 내 영토 산적 토벌</summary>
        public const int HomeAttack = -2;

        // ── 회복소 (임시 수치) ──
        public const int ReviveSlotCount = 2;
        public const int HealSlotCount = 0; // 12-15: 치료 칸 없앰 (지도로 돌아오면 살아 있는 유닛은 모두 HP 100%)
        /// <summary>부활 비용 = 유닛 코스트 × 이 값</summary>
        public const int ReviveCostPerUnitCost = 40;
        public const int ReviveTurns = 1;
        public const int HealTurns = 1;
        public const int WoundCureCost = 250;

        public readonly CampaignData data;
        public readonly FactionProgress[] factions;
        /// <summary>지금 턴 (웨이브 1번 = 1턴).</summary>
        public int turn = 1;
        public int gold = StartGold;
        /// <summary>지금 싸우러 간 세력 (-1 = 없음).</summary>
        public int attackingFaction = -1;
        /// <summary>지금 싸우러 간 웨이브가 보스 웨이브인가.</summary>
        public bool attackingBoss;
        /// <summary>산적 토벌 단계 (0 = 1단계). 이길 때마다 +1, 마지막 단계에서 멈춘다.</summary>
        public int homeLevel;
        /// <summary>이번 웨이브에서 모은 전리품 군자금 (아직 손에 넣지 않음).</summary>
        public int waveLootGold;
        /// <summary>이번 웨이브에서 이긴 전투 수.</summary>
        public int waveBattlesWon;
        /// <summary>지도로 돌아오면 정세 보고 창을 띄울까 (웨이브가 끝날 때 켜지고, 한 번 보여주면 꺼짐).</summary>
        public bool newsPending;
        /// <summary>지난 웨이브가 끝날 때 회복소에서 돌아온 유닛 이름 (정세 보고용).</summary>
        public readonly List<string> lastReturned = new List<string>();
        /// <summary>이번 턴에 일어난 사건 (턴 사건 자리, 정세 보고 맨 앞에 붙는다).</summary>
        public readonly List<NewsItem> turnEvents = new List<NewsItem>();

        /// <summary>가진 병법서: [계열 (0 보병 · 1 궁병 · 2 기병), 등급 (0 초급 · 1 고급)]. 숙련도 창은 다음 단계.</summary>
        public readonly int[,] books = new int[3, 2];
        /// <summary>이번 판에 모은 공적 (판이 끝나면 군영으로, 군영은 나중에).</summary>
        public int merit;
        /// <summary>이번 판에 모은 장수 공적.</summary>
        public int leaderMerit;
        /// <summary>리더 상처가 3개가 되어 게임 오버.</summary>
        public bool IsGameOver { get; private set; }

        /// <summary>회복소 부활 칸 · 치료 칸 (null = 빈 칸).</summary>
        public readonly SquadMember[] reviveSlots = new SquadMember[ReviveSlotCount];
        public readonly SquadMember[] healSlots = new SquadMember[HealSlotCount];

        public CampaignProgress(CampaignData data)
        {
            this.data = data;
            int n = data != null && data.factions != null ? data.factions.Length : 0;
            factions = new FactionProgress[n];
            for (int i = 0; i < n; i++) factions[i] = new FactionProgress();
        }

        // ─────────────────────────────────────────────────────
        // 세력 · 점령
        // ─────────────────────────────────────────────────────

        public CampaignFaction Faction(int f) =>
            data != null && data.factions != null && f >= 0 && f < data.factions.Length ? data.factions[f] : null;

        public int StageCount(int f)
        {
            var fa = Faction(f);
            return fa != null && fa.stages != null ? fa.stages.Length : 0;
        }

        public int Goal(int f)
        {
            var fa = Faction(f);
            return fa != null ? Mathf.Max(1, fa.occupationGoal) : 1;
        }

        public bool IsDestroyed(int f) => f >= 0 && f < factions.Length && factions[f].stage >= StageCount(f);

        /// <summary>다음에 이 세력을 치면 보스 웨이브인가.</summary>
        public bool IsBossNext(int f) => !IsDestroyed(f) && factions[f].occupation >= Goal(f);

        /// <summary>모든 적 세력 멸망 = 클리어.</summary>
        public bool IsCleared
        {
            get
            {
                if (factions.Length == 0) return false;
                for (int i = 0; i < factions.Length; i++) if (!IsDestroyed(i)) return false;
                return true;
            }
        }

        public CampaignStage CurrentStage(int f)
        {
            var fa = Faction(f);
            if (fa == null || IsDestroyed(f)) return null;
            return fa.stages[factions[f].stage];
        }

        /// <summary>이 세력을 치면 나오는 웨이브.</summary>
        public WaveData NextWave(int f)
        {
            var s = CurrentStage(f);
            if (s == null) return null;
            return IsBossNext(f) ? s.bossWave : s.normalWave;
        }

        /// <summary>내 영토 산적 토벌 웨이브 (없으면 null).</summary>
        public WaveData HomeWave
        {
            get
            {
                int n = HomeLevelCount;
                return n > 0 ? data.homeWaves[Mathf.Clamp(homeLevel, 0, n - 1)] : null;
            }
        }

        /// <summary>산적 토벌 단계 수.</summary>
        public int HomeLevelCount => data != null && data.homeWaves != null ? data.homeWaves.Length : 0;

        /// <summary>출진: 내 영토 산적 토벌 (점령도와 상관없음, 반복 가능).</summary>
        public void BeginHomeAttack()
        {
            attackingFaction = HomeAttack;
            attackingBoss = false;
            ResetLoot();
        }

        /// <summary>출진: 어느 세력의 어떤 웨이브인지 기억해 둔다.</summary>
        public void BeginAttack(int f)
        {
            attackingFaction = f;
            attackingBoss = IsBossNext(f);
            ResetLoot();
        }

        private void ResetLoot()
        {
            waveLootGold = 0;
            waveBattlesWon = 0;
        }

        // ─────────────────────────────────────────────────────
        // 전리품 (진군 · 퇴각)
        // ─────────────────────────────────────────────────────

        public bool AttackingHome => attackingFaction == HomeAttack;

        /// <summary>지금 웨이브에서 전투 1번 이길 때마다 얻는 전리품.</summary>
        public int BattleGold => AttackingHome ? HomeBattleGold : NormalBattleGold;

        /// <summary>지금 웨이브를 끝까지 이기면 받는 완료 보너스.</summary>
        public int ClearGold => AttackingHome ? HomeClearGold : attackingBoss ? BossClearGold : NormalClearGold;

        /// <summary>웨이브 하나를 끝까지 이기면 받는 군자금 합계 (지도 보상 표시용).</summary>
        public static int WaveTotalGold(WaveData wave, bool home, bool boss)
        {
            int battles = wave != null && wave.battles != null ? wave.battles.Length : 0;
            return home ? battles * HomeBattleGold + HomeClearGold
                : battles * NormalBattleGold + (boss ? BossClearGold : NormalClearGold);
        }

        /// <summary>전투 1번 승리: 전리품을 모은다 (웨이브가 끝날 때 손에 들어옴). 얻은 양을 돌려준다.</summary>
        public int AddBattleLoot()
        {
            waveBattlesWon++;
            int g = BattleGold;
            waveLootGold += g;
            return g;
        }

        /// <summary>전투 1번 이길 때 받는 경험치 (보스 전투는 더 많이).</summary>
        public int BattleExp(bool bossBattle) => AttackingHome ? HomeBattleExp : bossBattle ? BossBattleExp : NormalBattleExp;

        /// <summary>웨이브를 끝까지 이기면 받는 경험치 보너스.</summary>
        public int WaveClearExp => AttackingHome ? HomeClearExp : ClearExp;

        /// <summary>
        /// 경험치를 부대에 모은다 (pendingExp). fought = 이 전투에 나온 유닛. 끝까지 살아남은 출전 유닛 = 전부,
        /// 쓰러진 유닛 · 대기 유닛 = 절반, 회복소 = 없음.
        /// </summary>
        public static void GiveExp(SquadState squad, int amount, ICollection<SquadMember> fought)
        {
            if (squad == null || amount <= 0) return;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.IsRecovering) continue;
                bool full = fought != null && fought.Contains(m) && !m.IsDead;
                m.pendingExp += full ? amount : amount / 2;
            }
        }

        public static string ClassShort(ClassType c) =>
            (c & ClassType.Infantry) != 0 ? "보" : (c & ClassType.Archer) != 0 ? "궁" : (c & ClassType.Cavalry) != 0 ? "기" : "?";

        private static int BookIndex(ClassType c) =>
            (c & ClassType.Infantry) != 0 ? 0 : (c & ClassType.Archer) != 0 ? 1 : 2;

        public int BookCount(ClassType c, bool advanced) => books[BookIndex(c), advanced ? 1 : 0];

        /// <summary>
        /// 웨이브를 끝까지 이기면 받는 보상 (지도 보상 칸과 결과 화면이 같이 쓴다). 경험치는 출전 유닛 1명 기준.
        /// f = 세력 번호 (HomeAttack = 산적 토벌), boss = 보스 웨이브.
        /// </summary>
        public List<RewardItem> WaveRewards(int f, bool boss, WaveData wave)
        {
            var list = new List<RewardItem>();
            bool home = f == HomeAttack;
            list.Add(new RewardItem(RewardKind.Gold, WaveTotalGold(wave, home, boss)));
            var fa = Faction(f);
            if (!home && fa != null)
            {
                var c = fa.bookClass == ClassType.None ? ClassType.Cavalry : fa.bookClass;
                list.Add(new RewardItem(RewardKind.BookBasic, boss ? BossBooks : NormalBooks, c));
                if (boss && f >= 0 && f < factions.Length && factions[f].stage >= 1)
                    list.Add(new RewardItem(RewardKind.BookAdvanced, BossAdvancedBooksStage2, c));
            }
            list.Add(new RewardItem(RewardKind.Merit, home ? HomeMerit : boss ? BossMerit : NormalMerit));
            if (boss) list.Add(new RewardItem(RewardKind.LeaderMerit, BossLeaderMerit));
            int battles = wave != null && wave.battles != null ? wave.battles.Length : 0;
            int exp = 0;
            if (wave != null && wave.battles != null)
                foreach (var b in wave.battles)
                    exp += home ? HomeBattleExp : b != null && b.isBoss ? BossBattleExp : NormalBattleExp;
            exp += home ? HomeClearExp : ClearExp;
            if (battles > 0) list.Add(new RewardItem(RewardKind.Exp, exp));
            return list;
        }

        /// <summary>병법서 · 공적 보상을 가진 것에 더한다 (군자금 · 경험치는 따로).</summary>
        private void GrantItems(List<RewardItem> items)
        {
            foreach (var it in items)
            {
                switch (it.kind)
                {
                    case RewardKind.BookBasic: books[BookIndex(it.bookClass), 0] += it.amount; break;
                    case RewardKind.BookAdvanced: books[BookIndex(it.bookClass), 1] += it.amount; break;
                    case RewardKind.Merit: merit += it.amount; break;
                    case RewardKind.LeaderMerit: leaderMerit += it.amount; break;
                }
            }
        }

        /// <summary>
        /// 웨이브 승리 처리 (전리품 + 완료 보너스 · 점령도 · 회복소 · 리더 상처). 결과 화면에 보여줄 내용을 돌려준다.
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveWon(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Won, battlesWon = waveBattlesWon };
            var lines = r.lines;
            int f = attackingFaction;
            var fa = Faction(f);
            bool boss = attackingBoss;
            bool home = f == HomeAttack;
            var clearRewards = WaveRewards(f, boss, null); // 단계가 바뀌기 전에 계산 (2단계 보스 = 고급 병법서)

            if (home)
            {
                lines.Add("영토 안이 다시 평화로워졌다. (점령도는 그대로)");
                if (homeLevel < HomeLevelCount - 1)
                {
                    homeLevel++;
                    lines.Add($"산적들이 더 크게 무리를 짓는다… 산적 토벌 {homeLevel + 1}단계 / {HomeLevelCount}");
                }
            }

            // 점령도 · 단계
            if (fa != null && !IsDestroyed(f))
            {
                var p = factions[f];
                if (!boss)
                {
                    p.occupation = Mathf.Min(p.occupation + 1, Goal(f));
                    lines.Add(p.occupation >= Goal(f)
                        ? $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)} — 보스가 모습을 드러냈다!"
                        : $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)}");
                }
                else
                {
                    p.stage++;
                    p.occupation = 0;
                    lines.Add(IsDestroyed(f)
                        ? $"{fa.factionName}이(가) 멸망했다! {fa.regionName}이(가) 우리 영토가 되었다."
                        : $"{fa.factionName}의 보스를 쓰러뜨렸다! {fa.factionName} 공략 {p.stage + 1}단계로 넘어간다.");
                }
            }

            // 군자금 = 모은 전리품 + 완료 보너스, 병법서 · 공적 (끝까지 이겨야)
            r.lootGold = waveLootGold;
            r.bonusGold = ClearGold;
            gold += r.lootGold + r.bonusGold;
            r.goldAfter = gold;
            var all = clearRewards;
            r.rewards.Add(new RewardItem(RewardKind.Gold, r.lootGold + r.bonusGold));
            foreach (var it in all) if (it.kind != RewardKind.Gold && it.kind != RewardKind.Exp) r.rewards.Add(it);
            GrantItems(r.rewards);

            EndWave(squad, r, squad != null && squad.LeaderSlot >= 0 && squad.slots[squad.LeaderSlot].IsDead);
            return r;
        }

        /// <summary>
        /// 진군 대신 퇴각 (전투 사이에서 고름): 모은 전리품은 가져가고, 점령도 · 완료 보너스는 없다. 턴은 지나간다.
        /// 리더가 이미 쓰러져 있었으면 상처 +1 (승리 때와 같음). 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveRetreat(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Retreat, battlesWon = waveBattlesWon };
            r.lines.Add(AttackingHome ? "토벌을 멈추고 돌아왔다. (산적 토벌 단계는 그대로)" : "점령도는 오르지 않았다.");
            r.lootGold = waveLootGold;
            gold += r.lootGold;
            r.goldAfter = gold;
            if (r.lootGold > 0) r.rewards.Add(new RewardItem(RewardKind.Gold, r.lootGold));
            EndWave(squad, r, squad != null && squad.LeaderSlot >= 0 && squad.slots[squad.LeaderSlot].IsDead);
            return r;
        }

        /// <summary>
        /// 웨이브 전멸 = 지도로 퇴각. 턴은 지나가고 (회복소 진행) 모은 전리품은 잃는다. 점령도는 그대로.
        /// 리더는 쓰러졌든 대기 칸에 있었든 상처 +1 (쓰러졌으면 HP 1). 일반 유닛은 쓰러진 채 (회복소에서 부활).
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public WaveReport OnWaveLost(SquadState squad)
        {
            var r = new WaveReport { outcome = WaveOutcome.Lost, battlesWon = waveBattlesWon };
            r.lootGold = waveLootGold; // 잃은 양
            r.goldAfter = gold;
            if (r.lootGold > 0) r.lines.Add($"모아 둔 전리품 (군자금 {r.lootGold})을 잃었다.");
            EndWave(squad, r, true);
            return r;
        }

        /// <summary>웨이브가 끝날 때 공통: 턴 +1, 회복소 진행, 리더 상처, 살아 있는 유닛 HP 100%, 정세 보고 예약.</summary>
        private void EndWave(SquadState squad, WaveReport r, bool woundLeader)
        {
            int attacked = attackingFaction;
            attackingFaction = -1;
            ResetLoot();
            turn++;
            OnTurnPassed(attacked);

            // 경험치 반영 (웨이브 동안 모은 것, 넘치면 다음 레벨로)
            r.exp = new SquadMember.ExpResult[SquadState.TotalSlots];
            if (squad != null)
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!squad.IsEmpty(i)) r.exp[i] = squad.slots[i].ApplyPendingExp(rng);

            lastReturned.Clear();
            TickRecovery(reviveSlots, lastReturned);
            TickRecovery(healSlots, lastReturned);

            int ls = squad != null ? squad.LeaderSlot : -1;
            if (ls >= 0 && woundLeader) WoundLeader(squad.slots[ls], r.lines);
            r.gameOver = IsGameOver;
            if (!IsGameOver) HealAllAlive(squad);
            newsPending = true;
        }

        /// <summary>지도로 돌아올 때: 살아 있는 유닛(돌아온 리더 포함)은 모두 HP 100%. 쓰러진 유닛은 그대로.</summary>
        private static void HealAllAlive(SquadState squad)
        {
            if (squad == null) return;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.IsDead || m.IsRecovering || m.hpRatio >= 1f) continue;
                m.hpRatio = 1f;
            }
        }

        /// <summary>리더 상처 +1 (쓰러져 있었으면 HP 1로). 3개면 게임 오버.</summary>
        private void WoundLeader(SquadMember leader, List<string> lines)
        {
            leader.wounds++;
            if (leader.IsDead) leader.hpRatio = 1f / leader.MaxHp; // 살아 돌아옴 (지도로 오면 HP 100%로 회복)
            if (leader.wounds >= SquadMember.MaxWounds)
            {
                IsGameOver = true;
                lines.Add($"{leader.data.unitName}이(가) 세 번째 상처를 입었다… 더는 싸울 수 없다. 게임 오버.");
            }
            else
                lines.Add($"{leader.data.unitName}이(가) 상처를 입고 겨우 돌아왔다. (상처 {leader.wounds} / {SquadMember.MaxWounds}, 상처 1개마다 최대 HP −{SquadMember.WoundHpPercent}%)");
        }

        /// <summary>회복소 칸들의 남은 턴을 줄이고, 다 된 유닛은 HP 100%로 내보낸다.</summary>
        private static void TickRecovery(SquadMember[] slots, List<string> back)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var m = slots[i];
                if (m == null) continue;
                m.recoveryTurns--;
                if (m.recoveryTurns > 0) continue;
                m.hpRatio = 1f;
                m.recovery = RecoveryKind.None;
                m.recoveryTurns = 0;
                m.recoveryPaid = 0;
                slots[i] = null;
                back.Add(m.data.unitName);
            }
        }

        private readonly System.Random rng = new System.Random(System.Environment.TickCount);

        /// <summary>
        /// 턴이 하나 지날 때 (웨이브가 끝날 때마다, 승리 · 퇴각 · 전멸 모두).
        ///   · 위협도: 이번 턴에 친 세력은 0, 나머지 살아 있는 세력은 +1 (최대 MaxThreat, 가득 차면 침공 — 나중에)
        ///   · 턴 사건: 몇 턴이면 / 무작위로 일어나는 일 (지금은 비어 있음 → TurnEvents에 추가)
        /// </summary>
        private void OnTurnPassed(int attacked)
        {
            for (int f = 0; f < factions.Length; f++)
            {
                var p = factions[f];
                p.lastThreat = p.threat;
                if (IsDestroyed(f)) { p.threat = 0; continue; }
                p.threat = f == attacked ? 0 : Mathf.Min(MaxThreat, p.threat + 1);
            }
            turnEvents.Clear();
            TurnEvents(turnEvents);
        }

        /// <summary>턴 사건 자리: turn (막 시작한 턴)에 맞춰 사건을 넣는다. 예: if (turn == 10) list.Add(new NewsItem(...)).</summary>
        private void TurnEvents(List<NewsItem> list)
        {
            // (나중에) 특정 턴 사건 · 무작위 사건 · 위협도 가득 → 침공 예고
            for (int f = 0; f < factions.Length; f++)
                if (!IsDestroyed(f) && factions[f].threat >= MaxThreat && factions[f].lastThreat < MaxThreat)
                    list.Add(new NewsItem(NewsKind.Danger, $"{Faction(f).factionName}의 위협도가 가득 찼다! (침공은 나중에 추가)", NewsAction.Region, f));
        }

        /// <summary>정세 보고 위쪽 세력 한 줄: 단계 · 점령도 · 위협도 (바뀐 양).</summary>
        public string FactionLine(int f)
        {
            var fa = Faction(f);
            if (fa == null) return "";
            if (IsDestroyed(f)) return $"{fa.factionName}  <color=#aaaaaa>멸망 — {fa.regionName}은(는) 우리 영토</color>";
            var p = factions[f];
            string bar = "";
            for (int i = 0; i < MaxThreat; i++) bar += i < p.threat ? "■" : "□";
            int d = p.threat - p.lastThreat;
            string delta = d > 0 ? $" <color=#ff8a7a>(+{d})</color>" : d < 0 ? $" <color=#9fd0ff>({d})</color>" : "";
            string boss = IsBossNext(f) ? "  <color=#ffd27a>보스 출현</color>" : "";
            return $"{fa.factionName}  {p.stage + 1}단계 · 점령도 {p.occupation}/{Goal(f)}{boss}   위협 <color=#ff8a7a>{bar}</color>{delta}";
        }

        // ─────────────────────────────────────────────────────
        // 정세 보고 (지도로 돌아왔을 때 한 번)
        // ─────────────────────────────────────────────────────

        public const int MaxNews = 5;

        /// <summary>
        /// 지금 지도에서 챙길 일 (최대 5줄, 위험 → 기회 → 알림 순). 웨이브 결과 화면에 이미 나온 내용은 넣지 않는다.
        ///   위험: 리더 상처가 한 개만 더 생기면 게임 오버
        ///   기회: 보스가 기다리는 세력, 쓰러진 유닛 부활 가능
        ///   알림: 회복소에서 돌아온 유닛
        /// </summary>
        public List<NewsItem> BuildNews(SquadState squad)
        {
            var list = new List<NewsItem>(turnEvents);
            int ls = squad != null ? squad.LeaderSlot : -1;
            var leader = ls >= 0 ? squad.slots[ls] : null;
            if (leader != null && leader.wounds >= SquadMember.MaxWounds - 1)
                list.Add(new NewsItem(NewsKind.Danger,
                    $"{leader.data.unitName} 상처 {leader.wounds} / {SquadMember.MaxWounds} — 한 번 더 상처를 입으면 게임 오버. 회복소에서 치료 ({WoundCureCost})",
                    NewsAction.Recovery));

            for (int f = 0; f < factions.Length; f++)
            {
                if (!IsBossNext(f)) continue;
                var fa = Faction(f);
                list.Add(new NewsItem(NewsKind.Chance, $"{fa.factionName} 보스가 기다린다 — 이기면 다음 단계로", NewsAction.Region, f));
            }

            int dead = 0;
            if (squad != null)
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!squad.IsEmpty(i) && squad.slots[i].IsDead && !squad.slots[i].IsRecovering) dead++;
            if (dead > 0)
                list.Add(new NewsItem(NewsKind.Chance, $"쓰러진 유닛 {dead}명 — 회복소에서 부활시킬 수 있다", NewsAction.Recovery));

            if (lastReturned.Count > 0)
                list.Add(new NewsItem(NewsKind.Info, $"회복소에서 돌아옴: {string.Join(", ", lastReturned)} — 다시 출진할 수 있다"));

            if (list.Count > MaxNews) list.RemoveRange(MaxNews, list.Count - MaxNews);
            return list;
        }

        // ─────────────────────────────────────────────────────
        // 회복소
        // ─────────────────────────────────────────────────────

        public SquadMember[] RecoverySlots(bool revive) => revive ? reviveSlots : healSlots;

        public static int ReviveCost(SquadMember m) => m != null && m.data != null ? m.data.cost * ReviveCostPerUnitCost : 0;
        public static int RecoveryCost(SquadMember m, bool revive) => revive ? ReviveCost(m) : 0;

        /// <summary>이 칸에 넣을 수 있는 유닛인가 (돈은 따로 확인). 부활 = 쓰러진 유닛, 치료 = HP가 깎인 살아 있는 유닛.</summary>
        public static bool IsRecoveryCandidate(SquadMember m, bool revive)
        {
            if (m == null || m.data == null || m.IsRecovering) return false;
            return revive ? m.IsDead : !m.IsDead && m.hpRatio < 1f;
        }

        /// <summary>회복소 칸에 넣는다: 돈을 내고, 대기 칸으로 옮겨 잠근다.</summary>
        public bool PutInRecovery(SquadState squad, SquadMember m, bool revive, int slot)
        {
            var slots = RecoverySlots(revive);
            if (slot < 0 || slot >= slots.Length || slots[slot] != null || !IsRecoveryCandidate(m, revive)) return false;
            int cost = RecoveryCost(m, revive);
            if (gold < cost) return false;
            int at = squad.IndexOf(m);
            if (at < 0 || squad.MoveToReserve(at) < 0) return false;

            gold -= cost;
            m.recovery = revive ? RecoveryKind.Revive : RecoveryKind.Heal;
            m.recoveryTurns = revive ? ReviveTurns : HealTurns;
            m.recoveryStartTurn = turn;
            m.recoveryPaid = cost;
            slots[slot] = m;
            return true;
        }

        /// <summary>넣은 그 턴 안이면 뺄 수 있다 (낸 돈을 돌려받음).</summary>
        public bool CanRemoveFromRecovery(bool revive, int slot)
        {
            var slots = RecoverySlots(revive);
            return slot >= 0 && slot < slots.Length && slots[slot] != null && slots[slot].recoveryStartTurn == turn;
        }

        public bool RemoveFromRecovery(bool revive, int slot)
        {
            if (!CanRemoveFromRecovery(revive, slot)) return false;
            var slots = RecoverySlots(revive);
            var m = slots[slot];
            gold += m.recoveryPaid;
            m.recovery = RecoveryKind.None;
            m.recoveryTurns = 0;
            m.recoveryPaid = 0;
            slots[slot] = null;
            return true;
        }

        public bool CanCureWound(SquadMember leader) => leader != null && leader.wounds > 0 && gold >= WoundCureCost;

        /// <summary>리더 상처 1개 치료 (바로 적용).</summary>
        public bool CureWound(SquadMember leader)
        {
            if (!CanCureWound(leader)) return false;
            gold -= WoundCureCost;
            leader.wounds--;
            return true;
        }
    }
}
