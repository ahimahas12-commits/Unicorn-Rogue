using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>땅 하나의 진행 상태.</summary>
    public class LandProgress
    {
        /// <summary>주인: 세력 번호, CampaignProgress.OwnerMe = 나, OwnerNone = 빈 땅</summary>
        public int owner;
        /// <summary>남은 수비 칸. 신야는 산적의 수비.</summary>
        public int defense;
        /// <summary>마지막으로 공격받은 뒤 (또는 수비를 회복한 뒤) 지난 턴</summary>
        public int idle;
    }

    /// <summary>적 세력 하나의 진행 상태: 바깥 땅에 나와 있는 장수 (땅이 여럿인 세력만).</summary>
    public class FactionProgress
    {
        /// <summary>나와 있는 장수 = 장수전 웨이브의 후보 부대 번호 (-1 = 없음 또는 물러남)</summary>
        public int general = -1;
        /// <summary>그 장수가 있는 땅 번호</summary>
        public int generalLand = -1;
        /// <summary>다음에 옮기기까지 남은 턴</summary>
        public int moveIn;
        /// <summary>바깥 땅에서 꺾은 장수 (후보 번호, -1 = 아직). 나머지 한 명은 본거지의 성문을 지킨다</summary>
        public int beaten = -1;
        /// <summary>이 세력에게서 내가 뺏은 땅 수</summary>
        public int taken;
    }

    /// <summary>
    /// 땅 · 점령 · 턴 (GDD 12.2, 12.20, 12-26).
    ///   한 턴 = 출진 한 번 · 쉬기 한 번 · 빈 땅 얻기 한 번. 어느 쪽이든 끝에 EndTurn을 부른다.
    ///   내 땅과 붙은 땅만 칠 수 있다. 이기면 수비가 깎이고 (정찰 1 · 공략 2), 0칸이 되면 내 땅. 장수가 있으면 그다음에 장수와 단판.
    ///   지금 이벤트의 땅만 열려 있다 (CampaignEvents.cs).
    ///   땅이 여럿인 세력: 장수 한 명이 바깥 땅을 무작위로 옮겨 다니고, 본거지는 바깥 땅을 정해진 수만큼 (capitalOpenAfter, 0 = 모두) 뺏어야 열린다 (수비 없이 총공격, CampaignAssault.cs). 본거지가 무너지면 남은 땅은 항복한다.
    ///   땅은 모두 번호 (CampaignData.lands 순서)로 부른다. 신야도 땅이고, 내 땅이지만 산적과 싸울 수 있다.
    /// </summary>
    public partial class CampaignProgress
    {
        public const int OwnerMe = -2, OwnerNone = -1;
        /// <summary>땅 번호 자리의 "없음"</summary>
        public const int NoLand = -1;

        /// <summary>이만큼의 턴 동안 치지 않으면 적 땅의 수비가 1칸 회복된다 (신야는 회복하지 않는다)</summary>
        public const int DefenseRecoverTurns = 2;
        /// <summary>장수에게 전멸하면 회복되는 수비 칸 (★ 임시: 공략 한 번이면 다시 장수)</summary>
        public const int DefenseAfterBossLoss = 2;
        /// <summary>빈 땅 값 = 수비 칸 × 이 값 (★ 임시: 300 · 400 · 500)</summary>
        public const int LandPricePerDefense = 100;
        /// <summary>나와 있는 장수가 옮기는 간격 (턴, 무작위)</summary>
        public const int GeneralMoveMin = 1, GeneralMoveMax = 3;
        /// <summary>장수전의 적 레벨 = 기본 레벨 + 이 값 (★ 임시)</summary>
        public const int BossLevelUp = 4;

        public readonly LandProgress[] lands;
        public readonly FactionProgress[] factions;
        /// <summary>지금 싸우러 간 땅 (NoLand = 없음).</summary>
        public int attackingLand = NoLand;
        /// <summary>모병소에 나올 수 있다고 이미 알린 유닛 (에셋 이름). 전황 일지는 바뀐 것만 알린다.</summary>
        public readonly HashSet<string> knownPool = new HashSet<string>();

        /// <summary>새 판의 땅 주인 · 수비 · 나와 있는 장수.</summary>
        private void ResetLands()
        {
            for (int t = 0; t < lands.Length; t++) lands[t] = new LandProgress { owner = OwnerNone, defense = MaxDefense(t) };
            if (data == null) return;
            foreach (var name in data.playerLands) SetOwner(name, OwnerMe);
            for (int f = 0; f < factions.Length; f++)
            {
                factions[f] = new FactionProgress();
                foreach (var name in Faction(f).lands) SetOwner(name, f);
            }
            for (int f = 0; f < factions.Length; f++) PlaceGeneral(f);
            ResetEvents();
        }

        private void SetOwner(string landName, int owner)
        {
            int t = LandIndex(landName);
            if (t >= 0) lands[t].owner = owner;
        }

        /// <summary>장수 후보 중 하나를 무작위 바깥 땅에 세운다 (땅이 여럿인 세력만).</summary>
        private void PlaceGeneral(int f)
        {
            if (!IsBig(f)) return;
            var outer = OuterLands(f);
            if (outer.Count == 0) return;
            var p = factions[f];
            p.generalLand = outer[rng.Next(outer.Count)];
            int count = BossCandidates(p.generalLand).Length;
            p.general = count > 0 ? rng.Next(count) : -1;
            p.moveIn = rng.Next(GeneralMoveMin, GeneralMoveMax + 1);
        }

        // ── 땅 · 세력 ──

        public CampaignFaction Faction(int f) =>
            data != null && data.factions != null && f >= 0 && f < data.factions.Length ? data.factions[f] : null;

        /// <summary>땅 데이터 (없는 번호면 null)</summary>
        public CampaignLand Land(int t) => data != null && data.lands != null && t >= 0 && t < data.lands.Length ? data.lands[t] : null;

        public string LandName(int t) => Land(t) != null ? Land(t).landName : "";

        public int LandIndex(string name)
        {
            for (int t = 0; data != null && data.lands != null && t < data.lands.Length; t++) if (data.lands[t].landName == name) return t;
            return NoLand;
        }

        /// <summary>신야 (내 본거지, 산적이 있는 땅)</summary>
        public int HomeLand => data != null ? LandIndex(data.playerRegionName) : NoLand;

        public int OwnerOf(int t) => t >= 0 && t < lands.Length ? lands[t].owner : OwnerNone;
        public bool IsMine(int t) => OwnerOf(t) == OwnerMe;
        public bool IsEmptyLand(int t) => t >= 0 && t < lands.Length && lands[t].owner == OwnerNone;
        /// <summary>그 땅을 가진 세력 (내 땅 · 빈 땅이면 null)</summary>
        public CampaignFaction OwnerFaction(int t) => Faction(OwnerOf(t));

        public int MaxDefense(int t) => Land(t) != null ? Mathf.Max(1, Land(t).defense) : 1;
        public int Defense(int t) => t >= 0 && t < lands.Length ? lands[t].defense : 0;

        /// <summary>땅이 여럿인 세력인가 (유장 · 조조): 장수가 옮겨 다니고 본거지가 닫혀 있다.</summary>
        public bool IsBig(int f) => Faction(f) != null && Faction(f).lands != null && Faction(f).lands.Length > 1;

        /// <summary>큰 세력의 본거지인가 (아직 그 세력 땅일 때)</summary>
        public bool IsCapital(int t) => IsBig(OwnerOf(t)) && LandName(t) == OwnerFaction(t).regionName;

        /// <summary>이 세력이 지금 가진 땅 수</summary>
        public int LandCount(int owner)
        {
            int n = 0;
            foreach (var l in lands) if (l.owner == owner) n++;
            return n;
        }

        /// <summary>이 세력에게서 뺏은 땅 수</summary>
        public int TakenCount(int f) => Faction(f) != null ? factions[f].taken : 0;

        public bool IsDestroyed(int f) => Faction(f) != null && !IsDisplayOnly(f) && LandCount(f) == 0;

        /// <summary>지도에 표시만 하는 세력인가 (칠 수 없고 클리어 조건에도 없다)</summary>
        public bool IsDisplayOnly(int f) => Faction(f) != null && Faction(f).displayOnly;

        private List<int> OuterLands(int f)
        {
            var list = new List<int>();
            for (int t = 0; t < lands.Length; t++) if (lands[t].owner == f && !IsCapital(t)) list.Add(t);
            return list;
        }

        /// <summary>모든 적 세력 멸망 = 클리어 (빈 땅 · 표시만 하는 세력은 없어도 된다).</summary>
        public bool IsCleared
        {
            get
            {
                bool any = false;
                for (int f = 0; f < factions.Length; f++)
                {
                    if (IsDisplayOnly(f)) continue;
                    if (!IsDestroyed(f)) return false;
                    any = true;
                }
                return any;
            }
        }

        public bool AreNeighbors(int a, int b) =>
            Land(a) != null && Land(b) != null && (System.Array.IndexOf(Land(a).neighbors, LandName(b)) >= 0 || System.Array.IndexOf(Land(b).neighbors, LandName(a)) >= 0);

        /// <summary>내 땅과 붙어 있나</summary>
        public bool IsNextToMine(int t)
        {
            for (int k = 0; k < lands.Length; k++) if (k != t && IsMine(k) && AreNeighbors(k, t)) return true;
            return false;
        }

        /// <summary>본거지가 열렸나: 바깥 땅을 정해진 수만큼 (0 = 모두) 뺏었다.</summary>
        public bool IsCapitalOpen(int t) => IsCapital(t) && OuterLeft(OwnerOf(t)) == 0;

        /// <summary>본거지를 열려면 더 뺏어야 하는 바깥 땅 수</summary>
        public int OuterLeft(int f)
        {
            int left = OuterLands(f).Count;
            int need = Faction(f).capitalOpenAfter;
            return need > 0 ? Mathf.Clamp(need - TakenCount(f), 0, left) : left;
        }

        /// <summary>지금 싸우러 갈 수 있는 땅인가 (신야 산적, 지금 이벤트의 붙은 적 땅, 열린 본거지).</summary>
        public bool CanAttackLand(int t) =>
            StageOf(t) != null && IsEventLand(t) && (t == HomeLand || (IsNextToMine(t) && (!IsCapital(t) || IsCapitalOpen(t))));

        // ── 장수 ──

        /// <summary>이 땅의 장수전 후보 부대들 (없으면 빈 배열)</summary>
        private EnemyFormation[] BossCandidates(int t)
        {
            var s = StageOf(t);
            return HasBoss(s) ? Duel(s.bossRoute.wave) : new EnemyFormation[0];
        }

        /// <summary>장수전 웨이브의 후보 부대들</summary>
        private static EnemyFormation[] Duel(WaveData wave)
        {
            if (wave.battles != null)
                foreach (var b in wave.battles)
                    if (b != null && b.isBoss && b.candidates != null) return b.candidates;
            return new EnemyFormation[0];
        }

        /// <summary>이 땅을 장수가 지키나 (신야 = 두목, 본거지 · 땅이 하나인 세력 = 늘, 큰 세력의 바깥 땅 = 나와 있는 장수가 거기 있을 때)</summary>
        public bool HasGeneral(int t)
        {
            if (!HasBoss(StageOf(t))) return false;
            int f = OwnerOf(t);
            return t == HomeLand || !IsBig(f) || IsCapital(t) || (factions[f].general >= 0 && factions[f].generalLand == t);
        }

        /// <summary>장수전에 나올 후보 부대 번호 (-1 = 그 땅에 정해진 것이 없음)</summary>
        public int BossPick(int t)
        {
            int f = OwnerOf(t);
            if (IsBig(f) && !IsCapital(t)) return HasGeneral(t) ? factions[f].general : -1;
            var gear = BossNext(t) ? TurnGearOf(t, 0) : null;
            return gear != null ? gear.bossPick : -1;
        }

        /// <summary>이 땅을 지키는 장수 (본거지에서 아직 정해지지 않았으면 첫 후보, 없으면 null).</summary>
        public UnitData BossUnit(int t)
        {
            if (!HasGeneral(t)) return null;
            var list = BossCandidates(t);
            return list.Length > 0 ? BossOf(list[Mathf.Clamp(BossPick(t), 0, list.Length - 1)]) : null;
        }

        // ── 싸움 ──

        private static readonly CampaignRoute[] NoRoutes = new CampaignRoute[0];

        /// <summary>이 땅에서 벌이는 싸움 (신야 = 지금 토벌 단계, 빈 땅 · 내 땅 · 표시만 하는 세력의 땅이면 null).</summary>
        private CampaignStage StageOf(int t)
        {
            if (t < 0) return null;
            if (t == HomeLand) return HomeStage;
            return OwnerOf(t) >= 0 && !IsDisplayOnly(OwnerOf(t)) ? Land(t).stage : null;
        }

        /// <summary>다음에 이 땅을 치면 장수와의 단판인가.</summary>
        public bool BossNext(int t) => HasGeneral(t) && (IsCapital(t) || Defense(t) <= 0);

        /// <summary>
        /// 이 땅의 적 레벨. 내 레벨은 보지 않는다. route = 치려는 길 (null = 가장 쉬운 레벨).
        ///   기본 레벨 (+ 큰 세력의 바깥 땅이면 그 세력에게서 뺏은 땅 수), 신야 · 형남의 공략은 깎인 수비만큼 더, 장수전은 BossLevelUp만큼 더.
        /// </summary>
        public int EnemyLevel(int t, CampaignRoute route)
        {
            var s = StageOf(t);
            if (s == null) return 1;
            int up = IsBig(OwnerOf(t)) && !IsCapital(t) ? TakenCount(OwnerOf(t)) : 0;
            if (route != null && route == s.bossRoute) up += BossLevelUp;
            else if (route != null && route.levelRises && !(t == HomeLand && IsHomeCalm)) up += MaxDefense(t) - Defense(t);
            return Mathf.Clamp(Mathf.Max(1, BaseEnemyLevel(t)) + up, 1, SquadMember.MaxLevel);
        }

        /// <summary>지금 싸우고 있는 웨이브의 적 레벨.</summary>
        public int AttackingLevel => assault != null && assault.Gate != null ? assault.Gate.level : EnemyLevel(attackingLand, attackingRoute);

        /// <summary>지금 이 땅에서 고를 수 있는 길 (장수 차례 · 본거지면 비어 있다).</summary>
        public CampaignRoute[] Routes(int t)
        {
            var s = StageOf(t);
            return s == null || s.routes == null || BossNext(t) || IsCapital(t) ? NoRoutes : s.routes;
        }

        /// <summary>이 땅을 치면 나오는 웨이브와 보상. route = 고른 길 번호 (고를 것이 없으면 무시). 없으면 null.</summary>
        public CampaignRoute NextRoute(int t, int route)
        {
            if (BossNext(t)) return StageOf(t).bossRoute;
            var list = Routes(t);
            return list.Length > 0 ? list[Mathf.Clamp(route, 0, list.Length - 1)] : null;
        }

        /// <summary>장수가 쓰는 기술 단계 (BossGrowth): 산적두목 = 토벌 1단계 처음 기술 · 2단계부터 모두, 나머지 = 데이터 (bossStep). 메인 화면 테스트 스위치가 켜져 있으면 그것.</summary>
        public int BossStep(int t)
        {
            if (BossGrowth.TestStep >= 0) return BossGrowth.TestStep;
            if (t == HomeLand) return homeLevel > 0 ? BossGrowth.MaxStep : 0;
            var s = StageOf(t);
            return HasBoss(s) ? s.bossRoute.bossStep : 0;
        }

        // ── 점령 ──

        /// <summary>결과 화면 왼쪽 아래에 보일 땅: 수비가 얼마나 줄었나 / 손에 넣었나. change = 결과를 땅에 반영하는 일.</summary>
        private void ReportLand(WaveReport r, int t, System.Action change)
        {
            int level = homeLevel, before = Defense(t);
            bool mine = IsMine(t), calm = t == HomeLand && IsHomeCalm;
            change?.Invoke();
            if (calm || lands == null || t < 0) return; // 평정한 신야: 보일 것이 없다
            r.landName = LandName(t);
            if (t == HomeLand && homeLevel > level) r.landCaption = IsHomeCalm ? "평정!" : $"산적 {homeLevel}단계 토벌!";
            else if (t != HomeLand && !mine && IsMine(t)) r.landCaption = "우리 땅이 되었다!";
            else if (IsCapital(t)) r.landCaption = "성문이 다시 닫혔다";
            else
            {
                r.defenseMax = MaxDefense(t);
                r.defenseBefore = before;
                r.defenseAfter = Defense(t);
            }
            r.landWon = r.landCaption != "" && r.outcome == WaveOutcome.Won;
        }

        /// <summary>이긴 결과를 땅에 반영한다: 수비 깎기 · 땅 얻기 · 신야 토벌 단계. EndWave 전에 부른다.</summary>
        private void WinLand(int t, bool boss, List<string> lines)
        {
            var land = lands[t];
            if (t == HomeLand && boss)
            {
                if (homeLevel < HomeSlotCount - 1) homeLevel++;
                land.defense = MaxDefense(t);
                lines.Add(IsHomeCalm ? "이제 두목은 나타나지 않는다." : "산적두목이 크게 다쳐 달아났다! 남은 산적들이 다시 무리를 짓는다.");
                if (IsHomeCalm) HintOrigins(t);
                SettleEvents(lines);
                return;
            }
            if (t == HomeLand && IsHomeCalm) return; // 평정한 뒤에는 수비가 없다
            if (!boss)
            {
                land.defense = Mathf.Max(0, land.defense - (attackingRoute != null ? attackingRoute.defenseDown : 1));
                if (land.defense > 0) return;
                if (HasGeneral(t))
                {
                    var general = BossUnit(t);
                    lines.Add(t == HomeLand ? "산적두목이 모습을 드러냈다! 다음 토벌은 두목과의 싸움이다."
                        : $"수비가 무너지자 {Korean.With(general != null ? general.unitName : "적의 장수", "이", "가")} 직접 나섰다! 다음은 장수와의 단판이다.");
                    return;
                }
            }
            Conquer(t, boss, lines);
        }

        private void Conquer(int t, bool beatGeneral, List<string> lines)
        {
            int f = OwnerOf(t);
            var fa = Faction(f);
            bool capital = IsCapital(t), wasOpen = IsBig(f) && OuterLeft(f) == 0;
            if (beatGeneral && IsBig(f) && !capital)
            {
                var general = BossUnit(t);
                if (general != null) lines.Add($"{Korean.With(general.unitName, "은", "는")} 패하여 싸움터에서 물러났다.");
                factions[f].beaten = factions[f].general;
                factions[f].general = -1;
                factions[f].generalLand = NoLand;
            }
            TakeLand(t);
            factions[f].taken++;
            if (capital) Surrender(f, lines);
            if (IsDestroyed(f)) lines.Add($"{Korean.With(fa.factionName, "이", "가")} 멸망했다!");
            else if (IsBig(f) && !wasOpen && OuterLeft(f) == 0) lines.Add($"{(OuterLands(f).Count == 0 ? $"{fa.factionName}의 바깥 땅을 모두 뺏었다." : $"{fa.factionName}이 크게 흔들린다.")} 본거지 {Korean.With(fa.regionName, "이", "가")} 열렸다!");
            SettleEvents(lines);
        }

        /// <summary>본거지가 무너진 세력의 남은 땅은 싸우지 않고 내 땅이 된다.</summary>
        private void Surrender(int f, List<string> lines)
        {
            var rest = new List<int>();
            for (int t = 0; t < lands.Length; t++) if (lands[t].owner == f) rest.Add(t);
            factions[f].general = -1;
            factions[f].generalLand = NoLand;
            if (rest.Count == 0) return;
            foreach (int t in rest) TakeLand(t);
            lines.Add($"남은 땅이 항복했다: {string.Join(" · ", rest.ConvertAll(LandName))}");
        }

        private void TakeLand(int t)
        {
            lands[t].owner = OwnerMe;
            lands[t].defense = MaxDefense(t);
            lands[t].idle = 0;
            HintOrigins(t);
        }

        /// <summary>장수에게 전멸: 수비가 조금 회복된다 (본거지는 수비가 없다).</summary>
        private void LoseToGeneral(int t, List<string> lines)
        {
            if (IsCapital(t)) return;
            lands[t].defense = Mathf.Min(MaxDefense(t), DefenseAfterBossLoss);
            lines.Add((t == HomeLand ? "산적두목이 의기양양하게 산채로 돌아갔다." : "적의 장수가 의기양양하게 돌아갔다."));
        }

        // ── 빈 땅 · 쉬기 ──

        /// <summary>빈 땅을 얻는 값 (땅 크기 = 수비 칸에 따라)</summary>
        public int LandPrice(int t) => MaxDefense(t) * LandPricePerDefense;

        /// <summary>돈을 내고 얻을 수 있는 땅인가 (돈이 모자라도 true)</summary>
        public bool IsClaimable(int t) => IsEmptyLand(t) && IsEventLand(t) && IsNextToMine(t);

        public bool CanClaim(int t) => !InWave && IsClaimable(t) && gold >= LandPrice(t);

        /// <summary>빈 땅 얻기: 싸우지 않고 군자금으로. 한 턴이 지난다.</summary>
        public bool Claim(int t)
        {
            if (!CanClaim(t)) return false;
            gold -= LandPrice(t);
            pendingNews.Add(new NewsItem(NewsKind.Info, $"{Korean.With(LandName(t), "을", "를")} 얻었다", $"군자금 {LandPrice(t)}을 들여 다스리기 시작했다. 내 땅은 이제 {LandCount(OwnerMe) + 1}곳이다.", null));
            TakeLand(t);
            PassQuietTurn();
            return true;
        }

        /// <summary>쉬기: 싸우지 않고 한 턴을 보낸다.</summary>
        public void Rest()
        {
            if (!InWave) PassQuietTurn();
        }

        /// <summary>싸우지 않고 지나는 턴. 모병 후보와 땅에 걸린 아이템은 그대로다 (쉬기만 반복해 고르지 못하게).</summary>
        private void PassQuietTurn()
        {
            bool sameRecruits = recruitTurn == turn, sameGear = gearTurn == turn;
            gotBooks = false;
            newRecruits.Clear();
            EndTurn(NoLand);
            if (sameRecruits) recruitTurn = turn;
            if (sameGear) gearTurn = turn;
        }

        // ── 턴이 지날 때 ──

        /// <summary>한 턴이 지난다: 회복소 · 적 땅의 수비 회복 · 장수 이동 · 모병 소식. attacked = 이번 턴에 친 땅.</summary>
        private void EndTurn(int attacked)
        {
            turn++;
            turnEvents.Clear();
            turnEvents.AddRange(pendingNews); // 이번 턴에 벌어진 일 (얻은 땅 · 출신 유닛) 먼저
            pendingNews.Clear();
            lastReturned.Clear();
            TickBeds();
            RecoverDefense(attacked);
            MoveGenerals();
            NoteRecruitPool();
            newsPending = true;
        }

        private void RecoverDefense(int attacked)
        {
            var names = new List<string>();
            int first = NoLand;
            for (int t = 0; t < lands.Length; t++)
            {
                var l = lands[t];
                if (l.owner < 0) continue; // 내 땅 (신야 포함) · 빈 땅
                if (t == attacked || l.defense >= MaxDefense(t)) { l.idle = 0; continue; }
                if (++l.idle < DefenseRecoverTurns) continue;
                l.idle = 0;
                l.defense++;
                names.Add($"{LandName(t)} {l.defense}칸");
                if (first < 0) first = t;
            }
            if (first < 0) return;
            turnEvents.Add(new NewsItem(NewsKind.Danger, "적이 수비를 다시 쌓았다", $"{string.Join(", ", names)}. {DefenseRecoverTurns}턴 동안 치지 않은 땅은 1칸씩 회복한다.", BossUnit(first), NewsAction.Land, first));
        }

        /// <summary>나와 있는 장수가 자기 세력의 붙은 바깥 땅으로 옮긴다. 공격받아 수비가 깎인 땅에서는 자리를 지킨다.</summary>
        private void MoveGenerals()
        {
            for (int f = 0; f < factions.Length; f++)
            {
                var p = factions[f];
                int from = p.generalLand;
                if (p.general < 0 || OwnerOf(from) != f || Defense(from) < MaxDefense(from) || --p.moveIn > 0) continue;
                p.moveIn = rng.Next(GeneralMoveMin, GeneralMoveMax + 1);
                var next = OuterLands(f).FindAll(t => AreNeighbors(from, t));
                if (next.Count == 0) continue;
                p.generalLand = next[rng.Next(next.Count)];
                var general = BossUnit(p.generalLand);
                if (general == null) continue;
                bool rescue = Defense(p.generalLand) < MaxDefense(p.generalLand);
                turnEvents.Add(new NewsItem(rescue ? NewsKind.Danger : NewsKind.Info,
                    $"{Korean.With(general.unitName, "이", "가")} {Korean.To(LandName(p.generalLand))} 옮겼다",
                    rescue ? "우리가 치던 땅을 구하러 왔다. 수비를 무너뜨리면 장수와 싸워야 한다." : $"{Korean.With(LandName(from), "은", "는")} 이제 장수가 없다.",
                    general, NewsAction.Land, p.generalLand) { movedFrom = from });
            }
        }

        // ── 출신지와 모병 ──

        /// <summary>유닛 정보의 출신 글 (예: 출신: 성도). 출신 땅이 없는 유닛은 빈 글</summary>
        public string OriginLine(UnitData unit)
        {
            var names = new List<string>();
            for (int t = 0; t < lands.Length; t++)
                if (Land(t) != null && System.Array.IndexOf(Land(t).originUnits, unit) >= 0) names.Add(LandName(t));
            return names.Count > 0 ? "출신: " + string.Join(" · ", names) : "";
        }

        /// <summary>출신 유닛이 모병소에 나올 수 있게 내 것인 땅인가 (신야는 평정한 뒤)</summary>
        private bool GivesRecruits(int t) => IsMine(t) && (t != HomeLand || IsHomeCalm);

        /// <summary>이번 턴에 벌어져 다음 전황 일지에 올릴 소식</summary>
        private readonly List<NewsItem> pendingNews = new List<NewsItem>();

        /// <summary>새로 얻은 땅의 출신 유닛 중 아직 회유한 적 없는 유닛을 알려준다 (땅마다 얻을 때 한 번).</summary>
        private void HintOrigins(int t)
        {
            if (Land(t) == null) return;
            var units = new List<UnitData>();
            foreach (var u in Land(t).originUnits) if (u != null && !persuaded.Contains(u.name) && !waveRecruits.Exists(m => m.data == u)) units.Add(u);
            if (units.Count == 0) return;
            string names = string.Join(" · ", units.ConvertAll(u => u.unitName));
            pendingNews.Add(new NewsItem(NewsKind.Info, $"{Korean.With(LandName(t), "은", "는")} {names}의 고향이다", "싸움터에서 한 번 회유하면 모병에서도 등장한다.", units[0]));
        }

        /// <summary>모병소에 나올 수 있는 유닛이 달라졌으면 알린다.</summary>
        private void NoteRecruitPool()
        {
            var now = RecruitPool(null);
            var added = now.FindAll(u => !knownPool.Contains(u.name));
            var lost = OriginUnits().FindAll(u => knownPool.Contains(u.name) && !now.Contains(u));
            knownPool.Clear();
            foreach (var u in now) knownPool.Add(u.name);
            string Names(List<UnitData> list) => string.Join(" · ", list.ConvertAll(u => u.unitName));
            if (added.Count > 0)
                turnEvents.Add(new NewsItem(NewsKind.Chance, $"이제 {Korean.With(Names(added), "이", "가")} 모병에서 등장합니다", "고향이 우리 땅이고, 회유한 적이 있는 유닛이다.", added[0], NewsAction.Recruit));
            if (lost.Count > 0)
                turnEvents.Add(new NewsItem(NewsKind.Danger, $"{Korean.With(Names(lost), "이", "가")} 더 이상 모병에 등장하지 않습니다", "고향 땅을 잃었다. 데리고 있는 유닛은 남는다.", lost[0]));
        }

        private List<UnitData> OriginUnits()
        {
            var list = new List<UnitData>();
            for (int t = 0; t < lands.Length; t++)
                foreach (var u in Land(t).originUnits) if (u != null && !list.Contains(u)) list.Add(u);
            return list;
        }
    }
}
