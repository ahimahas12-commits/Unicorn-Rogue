using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>본거지의 문 하나 (서문 · 동문 · 본성): 장수 한 명과의 단판.</summary>
    public class AssaultGate
    {
        public string name;
        /// <summary>마지막 문인가: 나머지 문을 모두 뚫어야 열린다</summary>
        public bool isKeep;
        public WaveData wave;
        /// <summary>그 웨이브의 후보 부대 번호와 그 부대</summary>
        public int pick;
        public EnemyFormation formation;
        public UnitData boss;
        /// <summary>적 레벨</summary>
        public int level;
        /// <summary>총공격에 성공하면 받는 그 장수의 아이템</summary>
        public GearItem gear;
        public bool broken;
        /// <summary>이미 쓰러뜨린 적 칸 (다음에 다시 쳐도 나오지 않는다)</summary>
        public readonly bool[] fallen = new bool[SquadState.BattleSlots];
        /// <summary>적 칸마다의 레벨 (처음 갔을 때 정하고, 다시 가도 같다)</summary>
        public int[] slotLevels;

        public EnemyUnitEntry Enemy(int i)
        {
            var e = formation != null && formation.slots != null && i < formation.slots.Length ? formation.slots[i] : null;
            return e != null && e.unit != null ? e : null;
        }

        public int FallenCount { get { int n = 0; foreach (bool b in fallen) if (b) n++; return n; } }

        public bool BossFallen
        {
            get
            {
                for (int i = 0; i < fallen.Length; i++) if (fallen[i] && Enemy(i) != null && Enemy(i).unit == boss) return true;
                return false;
            }
        }
    }

    /// <summary>총공격에 나선 부대 하나의 상태.</summary>
    public class AssaultSquad
    {
        public SquadState squad;
        /// <summary>전멸해서 이번 총공격에는 더 나갈 수 없다</summary>
        public bool wiped;
        /// <summary>마지막으로 싸운 문 (-1 = 아직 싸우지 않음)</summary>
        public int lastGate = -1;
        /// <summary>문과 문 사이에 이어지는 이 부대의 사기</summary>
        public int morale = Battle.BattleSimulator.MoraleMax;
        public bool Fought => lastGate >= 0;
    }

    /// <summary>벌이고 있는 총공격.</summary>
    public class Assault
    {
        public int land;
        public string landName;
        public List<AssaultGate> gates;
        public readonly List<AssaultSquad> squads = new List<AssaultSquad>();
        /// <summary>한 번이라도 싸웠나 (아직이면 턴을 쓰지 않고 돌아갈 수 있다)</summary>
        public bool fought;
        /// <summary>지금 싸우러 간 문 (-1 = 문을 고르는 중)</summary>
        public int gate = -1;

        public AssaultGate Gate => gate >= 0 ? gates[gate] : null;
        public int GatesLeft => gates.FindAll(g => !g.broken).Count;
        /// <summary>지금 칠 수 있는 문인가 (본성은 나머지를 모두 뚫은 뒤)</summary>
        public bool IsOpen(AssaultGate g) => !g.broken && (!g.isKeep || GatesLeft == 1);
        public AssaultSquad Of(SquadState s) => squads.Find(x => x.squad == s);
        public bool CanSend(AssaultSquad s) => s != null && !s.wiped && CampaignProgress.CanSortie(s.squad);
    }

    /// <summary>
    /// 본거지 총공격 (GDD 12.20, 12-26).
    ///   · 바깥 땅을 정해진 수만큼 뺏으면 열린다 (capitalOpenAfter). 서문 · 동문 (순서는 자유)을 뚫으면 본성이 열리고, 본성까지 뚫으면 그 세력이 멸망한다. 통틀어 한 턴
    ///   · 문마다 장수 한 명과 단판. 본성 = 본거지 장수 둘 중 하나 (이번 턴에 정해진 쪽), 문 = 바깥에서 꺾지 않은 장수와 본거지의 다른 장수
    ///   · 싸울 때마다 부대를 고른다. 같은 부대를 또 보내도 된다. HP · 사기는 회복 없이 이어진다 (가방의 아이템만)
    ///   · 전멸한 부대는 빠지고 장수 상처 +1. 그 문에서 쓰러뜨린 적은 쓰러진 채로 남는다
    ///   · 보낼 부대가 없거나 물러나면 실패: 문이 모두 닫히고 적도 회복한다. 얻은 것은 잃고 경험치는 남는다
    /// 싸우는 동안은 저장하지 않는다 (끄면 총공격 전으로, 웨이브와 같은 규칙).
    /// </summary>
    public partial class CampaignProgress
    {
        /// <summary>본거지의 기본 적 레벨에 더하는 값: 성문 · 본성 (★ 임시. 세 판을 회복 없이 이어 싸우므로 바깥 장수전의 BossLevelUp보다 낮다)</summary>
        public const int GateLevelUp = 0, KeepLevelUp = 2;
        /// <summary>성공 보상 = 본거지 장수전 한 번의 보상 × 이 값: 군자금 · 공적은 문 수만큼, 병법서는 이만큼</summary>
        public const int AssaultBookTimes = 2;

        /// <summary>벌이고 있는 총공격 (없으면 null)</summary>
        public Assault assault;

        /// <summary>총공격으로 치는 땅인가: 열린 본거지</summary>
        public bool CanAssault(int t) => IsCapitalOpen(t) && CanAttackLand(t) && HasBoss(StageOf(t));

        /// <summary>나갈 수 있는 부대가 하나라도 있나</summary>
        public bool AnySquadReady => squads.Exists(CanSortie);

        /// <summary>이 본거지의 문들 (아직 아무도 싸우지 않은 상태로 새로 만든다). 순서: 서문 · 동문 · 본성</summary>
        public List<AssaultGate> AssaultGates(int t)
        {
            var gates = new List<AssaultGate>();
            var route = StageOf(t).bossRoute;
            int level = EnemyLevel(t, null);
            var inner = BossCandidates(t);
            int keep = Mathf.Clamp(BossPick(t), 0, Mathf.Max(0, inner.Length - 1));

            void Add(string name, WaveData wave, EnemyFormation[] list, int pick, bool isKeep)
            {
                var boss = BossOf(list[pick]);
                var kind = GearTable.BossGear(boss);
                gates.Add(new AssaultGate
                {
                    name = name, isKeep = isKeep, wave = wave, pick = pick, formation = list[pick], boss = boss,
                    level = Mathf.Clamp(level + (isKeep ? KeepLevelUp : GateLevelUp), 1, SquadMember.MaxLevel),
                    gear = kind != GearKind.None ? new GearItem(kind, GearGrade.Legend) : null,
                });
            }

            // 바깥에서 꺾지 않은 장수
            int f = OwnerOf(t);
            foreach (var name in Faction(f).lands)
            {
                var land = Land(LandIndex(name));
                if (name == LandName(t) || land == null || !HasBoss(land.stage)) continue;
                var outer = Duel(land.stage.bossRoute.wave);
                for (int i = 0; i < outer.Length && gates.Count == 0; i++)
                    if (i != factions[f].beaten) Add("서문", land.stage.bossRoute.wave, outer, i, false);
                break;
            }
            for (int i = 0; i < inner.Length && gates.Count < 2; i++)
                if (i != keep) Add(gates.Count == 0 ? "서문" : "동문", route.wave, inner, i, false);
            if (inner.Length > 0) Add("본성", route.wave, inner, keep, true);
            return gates;
        }

        /// <summary>성공하면 받는 것 (아이템은 따로: 문마다 gear). 경험치는 세 문을 모두 싸운 유닛 1명 기준.</summary>
        public List<RewardItem> AssaultRewards(int t)
        {
            var route = StageOf(t).bossRoute;
            int n = AssaultGates(t).Count;
            var list = new List<RewardItem> { new RewardItem(RewardKind.Gold, n * (route.battleGold + route.clearGold)) };
            foreach (var b in route.clearBooks) if (b != null) list.Add(new RewardItem(RewardKind.Book, b.count * AssaultBookTimes, b.bookClass));
            list.Add(new RewardItem(RewardKind.Merit, route.merit * n));
            list.Add(new RewardItem(RewardKind.Exp, n * (route.battleExp + route.clearExp)));
            return list;
        }

        /// <summary>총공격 화면을 연다. 아직 턴은 쓰지 않는다.</summary>
        public Assault BeginAssault(int t)
        {
            if (InWave || !CanAssault(t)) return null;
            assault = new Assault { land = t, landName = LandName(t), gates = AssaultGates(t) };
            foreach (var s in squads) assault.squads.Add(new AssaultSquad { squad = s });
            StartLoot();
            return assault;
        }

        /// <summary>싸우기 전에 되돌아간다 (턴을 쓰지 않는다).</summary>
        public bool CancelAssault()
        {
            if (assault == null || assault.fought) return false;
            pendingMorale = 0;
            pendingAttackPercent = 0;
            assault = null;
            return true;
        }

        /// <summary>이 문으로 부대를 보낸다. 싸울 웨이브를 돌려준다 (보낼 수 없으면 null).</summary>
        public WaveData EnterGate(int gate, SquadState squad)
        {
            var a = assault;
            var s = a != null ? a.Of(squad) : null;
            if (s == null || attackingRoute != null || !a.CanSend(s) || gate < 0 || gate >= a.gates.Count || !a.IsOpen(a.gates[gate])) return null;
            a.gate = gate;
            attackingLand = a.land;
            attackingRoute = StageOf(a.land).bossRoute;
            attackingBoss = true;
            attackingGear = null;
            attackingPick = a.gates[gate].pick;
            morale = s.morale;
            return a.gates[gate].wave;
        }

        /// <summary>싸우지 않고 문 고르기로 돌아간다.</summary>
        public void LeaveGate()
        {
            if (assault == null) return;
            assault.gate = -1;
            attackingLand = NoLand;
            attackingRoute = null;
            attackingPick = -1;
        }

        /// <summary>문 앞에서 전투를 시작했다: 여기서부터 되돌아가도 턴이 지난다.</summary>
        public void StartGateFight(SquadState squad)
        {
            if (assault == null || assault.gate < 0) return;
            assault.fought = true;
            assault.Of(squad).lastGate = assault.gate;
        }

        /// <summary>문을 뚫었다. 마지막 문이면 총공격 성공의 결과, 아니면 null (문 고르기로).</summary>
        public WaveReport WinGate(SquadState squad)
        {
            StartGateFight(squad);
            var g = assault.Gate;
            g.broken = true;
            for (int i = 0; i < g.fallen.Length; i++) g.fallen[i] = g.Enemy(i) != null;
            assault.Of(squad).morale = morale;
            if (assault.GatesLeft == 0) return EndAssault(WaveOutcome.Won, squad);
            LeaveGate();
            return null;
        }

        /// <summary>
        /// 부대가 전멸했다. down = 그 전투에서 쓰러뜨린 적 칸. 더 보낼 부대가 없으면 (또는 장수가 세 번째 상처를 입으면) 총공격 실패의 결과, 아니면 null.
        /// </summary>
        public WaveReport LoseGate(SquadState squad, bool[] down)
        {
            StartGateFight(squad);
            var g = assault.Gate;
            for (int i = 0; i < g.fallen.Length; i++) if (down[i]) g.fallen[i] = true;
            var s = assault.Of(squad);
            s.wiped = true;
            var leader = LeaderOf(squad);
            bool fatal = leader != null && leader.wounds + 1 >= SquadMember.MaxWounds;
            if (fatal || !assault.squads.Exists(assault.CanSend)) return EndAssault(WaveOutcome.Lost, squad);
            LeaveGate();
            return null;
        }

        /// <summary>[물러나기]: 문을 고르는 중에 총공격을 그만둔다. 결과는 전황 일지에도 올린다.</summary>
        public WaveReport RetreatAssault()
        {
            if (assault == null || !assault.fought || attackingRoute != null) return null;
            string name = assault.landName;
            attackingLand = assault.land;
            attackingRoute = StageOf(assault.land).bossRoute;
            attackingBoss = true;
            var last = assault.squads.Find(s => s.Fought);
            var before = new List<(SquadMember m, int wounds)>();
            foreach (var m in AllMembers()) before.Add((m, m.wounds));
            var r = EndAssault(WaveOutcome.Retreat, last.squad);
            turnEvents.Insert(0, new NewsItem(NewsKind.Info, $"{name} 총공격에서 물러났다", "성문이 모두 닫히고 적도 다시 일어섰다. 싸운 경험치는 남았다.", LeaderOf(last.squad) != null ? LeaderOf(last.squad).data : null));
            var hurt = before.FindAll(x => x.m.wounds > x.wounds)
                .ConvertAll(x => x.m.data.unitName + (x.m.IsKilled && !x.m.IsLeader ? " 전사" : $" 상처 {x.m.wounds}/{SquadMember.MaxWounds}"));
            if (hurt.Count > 0) turnEvents.Insert(1, new NewsItem(NewsKind.Danger, "총공격에서 다친 유닛", string.Join(", ", hurt), null, NewsAction.Recovery));
            return r;
        }

        /// <summary>총공격의 끝: 보상 (성공만) · 땅 · 경험치 · 상처. squad = 결과 화면에 보일 부대, 나머지 부대는 글로.</summary>
        private WaveReport EndAssault(WaveOutcome outcome, SquadState squad)
        {
            var a = assault;
            var r = new WaveReport { outcome = outcome, battlesWon = waveBattlesWon };
            int pacified = PacifiedCount;
            if (outcome == WaveOutcome.Won)
            {
                var got = a.gates.FindAll(g => g.gear != null).ConvertAll(g => g.gear);
                for (int i = 0; i < got.Count; i++)
                {
                    storage.Add(got[i]);
                    r.rewards.Add(new RewardItem(got[i]));
                }
                r.lines.Add($"전설 아이템: {string.Join(" · ", got.ConvertAll(g => g.ColoredName))}");
                TakeLoot(r, true);
                WinLand(a.land, true, r.lines);
            }
            else
            {
                LoseLoot(r, squad);
                LoseToGeneral(a.land, r.lines);
            }

            var others = a.squads.FindAll(s => s.Fought && s.squad != squad);
            bool LeaderHurt(AssaultSquad s) => s.wiped || (LeaderOf(s.squad) != null && LeaderOf(s.squad).IsDead);
            foreach (var s in others) ApplyExp(s.squad, r.lines);
            EndWave(squad, r, LeaderHurt(a.Of(squad)), () =>
            {
                foreach (var s in others)
                {
                    WoundFallenUnits(s.squad, r.lines);
                    if (LeaderHurt(s)) WoundLeader(LeaderOf(s.squad), r.lines);
                }
            });

            if (PacifiedCount > pacified) r.lines.Add($"공용 대기 칸이 {BenchOpen}칸이 되었다.");
            return r;
        }

        /// <summary>결과 화면의 카드에 나오지 않는 부대의 경험치를 반영하고, 레벨이 오른 유닛만 적는다.</summary>
        private void ApplyExp(SquadState squad, List<string> lines)
        {
            var ups = new List<string>();
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.ApplyPendingExp(rng).levelUps.Count > 0) ups.Add($"{m.data.unitName} Lv.{m.level}");
            }
            if (ups.Count > 0) lines.Add($"부대 {squads.IndexOf(squad) + 1} 레벨업: {string.Join(", ", ups)}");
        }
    }
}
