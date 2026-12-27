using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 캠페인 저장 (GDD 12.17, 12-25): 저장은 하나, 자동. PlayerPrefs 한 칸에 JSON으로 (PR 기록 MetaProgress와 따로).
    ///   · 저장하는 때: 천하 지도에 있을 때 바뀔 때마다 · 웨이브 결과가 정해진 순간 (WaveController). 웨이브 도중은 저장하지 않는다
    ///     → 도중에 끄면 그 웨이브에 출발하기 전으로 돌아간다.
    ///   · 리더 상처 3개로 게임 오버면 저장을 지운다.
    ///   · 메인 화면 [캠페인]에서 시작한 판만 저장한다 (지도 씬을 바로 Play 한 테스트 부대는 CampaignProgress.autosave가 꺼져 있다).
    /// 유닛 · 특성 · 아이템 · 땅 · 세력은 이름으로 적어, 목록 순서가 바뀌어도 읽을 수 있다.
    /// </summary>
    public static class CampaignSave
    {
        private const string Key = "UR_CampaignSave";

        /// <summary>저장 모양이 바뀔 때 올린다 (Load에서 옛 저장을 옮긴다).</summary>
        private const int SaveVersion = 5; // 5 = 기력에 맞춘 기술 순서 (12-27). 4 = 시나리오 이벤트 (12-26). 3 = 땅마다 주인 · 수비 (12-26). 2 = 부대 여러 개 · 공용 대기 칸 (12-25), 1은 부대 하나로 읽는다

        [Serializable]
        private class FactionEntry
        {
            public string name;
            public int stage, occupation; // 12-26 전의 저장
            /// <summary>나와 있는 장수 (후보 번호, -1 = 없음) · 있는 땅 이름 · 옮기기까지 남은 턴</summary>
            public int general = -1, moveIn;
            /// <summary>바깥에서 꺾은 장수 (예전 저장에는 없다 = -1)</summary>
            public int beaten = -1;
            /// <summary>내가 뺏은 땅 수 (4부터)</summary>
            public int taken;
            public string generalLand = "";
        }

        [Serializable]
        private class LandEntry { public string name, owner; public int defense, idle; }

        [Serializable]
        private class NewsEntry { public NewsKind kind; public string title, detail, unit; public NewsAction action; public int target; public int movedFrom = -1; }

        [Serializable]
        private class MasteryEntry { public string unit; public int step, skills; } // step = 12-25 전의 저장

        [Serializable]
        private class ItemEntry { public string kind; public ClassType bookClass; public int count; }

        [Serializable]
        private class MemberEntry
        {
            /// <summary>부대 번호 (0부터, 예전 저장에는 없다 = 첫 부대). 공용 대기 칸 = BenchSquad</summary>
            public int squad;
            /// <summary>부대 칸 번호 (0~9), 공용 대기 · 모병 후보면 그 칸 번호</summary>
            public int slot;
            /// <summary>유닛 에셋 이름</summary>
            public string unit;
            public int level, exp, equippedActive;
            public List<string> traits = new List<string>();
            public int[] growthPercent, growthFlat;
            public float hpRatio;
            public int wounds;
            /// <summary>병상 번호 (-1 = 회복소에 없음)</summary>
            public int reviveSlot = -1;
            public int recoveryTurns, recoveryStartTurn, recoveryPaid, recoveryFromSlot = -1;
            /// <summary>상처 치료 중 (아니면 부활)</summary>
            public bool curing;
            public GearEntry gear = new GearEntry();
        }

        [Serializable]
        private class GearEntry
        {
            /// <summary>GearKind 이름 (비어 있으면 없음)</summary>
            public string kind = "";
            public int grade;
            /// <summary>적 땅에 걸린 아이템일 때: 땅 이름 · 길 · 장수전인가 · 나올 장수</summary>
            public string land = "";
            public int route, bossPick = -1;
            public bool boss;
        }

        private const int BenchSquad = -1;

        [Serializable]
        private class SaveData
        {
            public int version;
            public int turn, gold, merit, homeLevel;
            public int homeAlert; // 12-26 전의 저장 (산적 경계도)
            public bool newsPending;
            public int[] books;
            public int reserveOpen;
            /// <summary>고른 부대 번호</summary>
            public int activeSquad;
            public List<string> lastReturned = new List<string>();
            public List<FactionEntry> factions = new List<FactionEntry>();
            public List<MasteryEntry> mastery = new List<MasteryEntry>();
            public List<ItemEntry> items = new List<ItemEntry>();
            public List<MemberEntry> members = new List<MemberEntry>();
            // 12-25 모병소 (예전 저장에는 없다 → 0이면 지도에서 후보를 새로 뽑는다)
            public int recruitTurn;
            public List<MemberEntry> recruits = new List<MemberEntry>();
            public List<string> persuaded = new List<string>();
            // 12-25 장착 아이템 (예전 저장에는 없다 → 보관함이 비어 있고, 지도에서 이번 턴 것을 새로 뽑는다)
            public int gearTurn;
            public List<GearEntry> storage = new List<GearEntry>();
            public List<GearEntry> turnGear = new List<GearEntry>();
            // 12-25 전황 일지 (예전 저장에는 없다 → 다음 목표를 보여주고, 모병소의 새 유닛은 처음 보는 것으로 친다)
            /// <summary>마지막으로 싸운 땅 이름 (빈 글 = 없음)</summary>
            public string lastLand = "";
            public bool gotBooks;
            public List<string> seenRecruits = new List<string>();
            // 12-26 땅 (예전 저장에는 없다 → 신야 · 멸망시킨 세력만 옮긴다)
            public List<LandEntry> lands = new List<LandEntry>();
            public List<string> knownPool = new List<string>();
            public List<NewsEntry> news = new List<NewsEntry>();
            // 12-26 이벤트 (예전 저장에는 없다 → 이미 끝낸 만큼 넘긴다)
            public string currentEvent = "";
            public List<string> doneEvents = new List<string>();
        }

        private const string OwnerMeName = "#me";

        public static bool Exists => !string.IsNullOrEmpty(PlayerPrefs.GetString(Key, ""));

        /// <summary>지금 캠페인을 저장한다. 저장하지 않는 판 (테스트)이거나 웨이브 도중이면 아무것도 하지 않는다.</summary>
        public static void Save()
        {
            var c = RunState.Campaign;
            var squad = RunState.Squad;
            if (c == null || squad == null || !c.autosave || c.InWave) return;
            string json = JsonUtility.ToJson(ToData(c));
            if (json == PlayerPrefs.GetString(Key, "")) return;
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }

        /// <summary>게임 오버: 저장하던 판이면 저장을 지운다 (다음은 새로 시작).</summary>
        public static void Delete()
        {
            var c = RunState.Campaign;
            if (c == null || !c.autosave) return;
            c.autosave = false;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        /// <summary>저장을 읽는다. findUnit = 에셋 이름으로 유닛 찾기. 저장이 없거나 읽을 수 없으면 false (저장은 지우지 않는다).</summary>
        public static bool TryLoad(CampaignData data, Func<string, UnitData> findUnit, out SquadState squad, out CampaignProgress progress)
        {
            squad = null;
            progress = null;
            if (data == null || !Exists) return false;
            SaveData d = null;
            try { d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key, "")); }
            catch (Exception e) { Debug.LogWarning("[CampaignSave] 저장 읽기 실패: " + e.Message); }
            if (d == null || d.version < 1 || d.version > SaveVersion || d.members == null) return false;

            var c = new CampaignProgress(data) { autosave = true };
            ReadSquads(d, c, findUnit);
            if (c.squads.Count == 0 || c.squads.Exists(x => !x.HasLeader))
            {
                Debug.LogWarning("[CampaignSave] 저장에서 리더를 찾을 수 없습니다.");
                return false;
            }
            ReadProgress(d, c, findUnit);
            ReadRecruits(d, c, findUnit);
            squad = c.squads[Mathf.Clamp(d.activeSquad, 0, c.squads.Count - 1)];
            progress = c;
            return true;
        }

        private static SaveData ToData(CampaignProgress c)
        {
            var d = new SaveData
            {
                version = SaveVersion,
                turn = c.turn,
                gold = c.gold,
                merit = c.merit,
                homeLevel = c.homeLevel,
                newsPending = c.newsPending,
                books = new int[CampaignProgress.BookClasses.Length],
                reserveOpen = c.squads[0].reserveOpen,
                activeSquad = Mathf.Max(0, c.squads.IndexOf(RunState.Squad)),
                lastReturned = new List<string>(c.lastReturned),
                recruitTurn = c.recruitTurn,
                gearTurn = c.gearTurn,
                lastLand = c.LandName(c.lastLand),
                knownPool = new List<string>(c.knownPool),
                gotBooks = c.gotBooks,
                seenRecruits = new List<string>(c.seenRecruits),
                persuaded = new List<string>(c.persuaded),
            };
            if (c.Event(c.currentEvent) != null) d.currentEvent = c.Event(c.currentEvent).id;
            foreach (int e in c.doneEvents) d.doneEvents.Add(c.Event(e).id);
            for (int i = 0; i < d.books.Length; i++) d.books[i] = c.BookCount(CampaignProgress.BookClasses[i]);
            for (int f = 0; f < c.factions.Length; f++)
            {
                var p = c.factions[f];
                d.factions.Add(new FactionEntry { name = c.Faction(f).factionName, general = p.general, generalLand = c.LandName(p.generalLand), moveIn = p.moveIn, beaten = p.beaten, taken = p.taken });
            }
            for (int t = 0; t < c.lands.Length; t++)
                d.lands.Add(new LandEntry { name = c.LandName(t), owner = c.IsMine(t) ? OwnerMeName : c.OwnerFaction(t) != null ? c.OwnerFaction(t).factionName : "", defense = c.lands[t].defense, idle = c.lands[t].idle });
            foreach (var n in c.turnEvents)
                d.news.Add(new NewsEntry { kind = n.kind, title = n.title, detail = n.detail, unit = n.unit != null ? n.unit.name : "", action = n.action, target = n.target, movedFrom = n.movedFrom });
            foreach (var m in c.AllMastery) d.mastery.Add(new MasteryEntry { unit = m.Key, skills = m.Value });
            foreach (var it in c.bag.items) d.items.Add(new ItemEntry { kind = it.kind.ToString(), bookClass = it.bookClass, count = it.count });
            for (int q = 0; q < c.squads.Count; q++)
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!c.squads[q].IsEmpty(i)) d.members.Add(ToEntry(c.squads[q].slots[i], i, c, q));
            for (int i = 0; i < c.bench.Length; i++)
                if (c.bench[i] != null) d.members.Add(ToEntry(c.bench[i], i, c, BenchSquad));
            for (int i = 0; i < c.recruits.Length; i++)
                if (c.recruits[i] != null) d.recruits.Add(ToEntry(c.recruits[i], i, c));
            foreach (var g in c.storage) d.storage.Add(ToEntry(g));
            foreach (var t in c.turnGear)
            {
                var e = ToEntry(t.gear);
                e.land = c.LandName(t.land);
                e.boss = t.boss;
                e.route = t.route;
                e.bossPick = t.bossPick;
                d.turnGear.Add(e);
            }
            return d;
        }

        private static GearEntry ToEntry(GearItem g) => g == null ? new GearEntry() : new GearEntry { kind = g.kind.ToString(), grade = (int)g.grade };

        /// <summary>저장의 아이템 (없거나 모르는 이름이면 null).</summary>
        private static GearItem ReadGear(GearEntry e) =>
            e != null && Enum.TryParse(e.kind, out GearKind kind) && kind != GearKind.None && Enum.IsDefined(typeof(GearKind), kind)
                ? new GearItem(kind, (GearGrade)Mathf.Clamp(e.grade, 0, (int)GearGrade.Legend)) : null;

        private static MemberEntry ToEntry(SquadMember m, int slot, CampaignProgress c, int squad = 0)
        {
            var e = new MemberEntry
            {
                squad = squad, slot = slot, unit = m.data.name, level = m.level, exp = m.exp, equippedActive = m.equippedActive,
                growthPercent = (int[])m.growthPercent.Clone(), growthFlat = (int[])m.growthFlat.Clone(),
                hpRatio = m.hpRatio, wounds = m.wounds,
                reviveSlot = Array.IndexOf(c.beds, m),
                recoveryTurns = m.recoveryTurns, recoveryStartTurn = m.recoveryStartTurn, recoveryPaid = m.recoveryPaid,
                recoveryFromSlot = m.recoveryFromSlot, curing = m.recovery == RecoveryKind.Cure,
                gear = ToEntry(m.gear),
            };
            foreach (var t in m.traits) e.traits.Add(t.ToString());
            return e;
        }

        private static void ReadSquads(SaveData d, CampaignProgress c, Func<string, UnitData> findUnit)
        {
            foreach (var e in d.members)
            {
                var data = findUnit(e.unit);
                bool onBench = e.squad == BenchSquad;
                if (data == null || e.slot < 0 || e.slot >= (onBench ? c.bench.Length : SquadState.TotalSlots) || e.squad < BenchSquad || e.squad >= CampaignProgress.MaxSquads)
                {
                    Debug.LogWarning($"[CampaignSave] 유닛을 찾을 수 없어 건너뜁니다: {e.unit}");
                    continue;
                }
                var m = ReadMember(e, data);
                if (e.reviveSlot >= 0 && e.reviveSlot < c.beds.Length)
                {
                    m.recovery = e.curing ? RecoveryKind.Cure : RecoveryKind.Revive;
                    m.recoveryTurns = e.recoveryTurns;
                    m.recoveryStartTurn = e.recoveryStartTurn;
                    m.recoveryPaid = e.recoveryPaid;
                    m.recoveryFromSlot = e.recoveryFromSlot;
                    c.beds[e.reviveSlot] = m;
                }
                if (onBench) { c.bench[e.slot] = m; continue; }
                while (c.squads.Count <= e.squad)
                    c.squads.Add(new SquadState { reserveOpen = Mathf.Clamp(d.reserveOpen, 0, SquadState.ReserveSlots) });
                c.squads[e.squad].slots[e.slot] = m;
            }
        }

        private static SquadMember ReadMember(MemberEntry e, UnitData data)
        {
            var m = new SquadMember(data, e.level, e.exp)
            {
                equippedActive = e.equippedActive,
                hpRatio = e.hpRatio,
                wounds = Mathf.Clamp(e.wounds, 0, SquadMember.MaxWounds),
                gear = ReadGear(e.gear),
            };
            Copy(e.growthPercent, m.growthPercent);
            Copy(e.growthFlat, m.growthFlat);
            foreach (var t in e.traits)
                if (Enum.TryParse(t, out TraitId id) && TraitTable.Get(id) != null) m.traits.Add(id);
            return m;
        }

        private static void ReadRecruits(SaveData d, CampaignProgress c, Func<string, UnitData> findUnit)
        {
            c.recruitTurn = d.recruitTurn;
            foreach (var name in d.persuaded) c.persuaded.Add(name);
            foreach (var e in d.recruits)
            {
                var data = findUnit(e.unit);
                if (data != null && e.slot >= 0 && e.slot < c.recruits.Length) c.recruits[e.slot] = ReadMember(e, data);
            }
        }

        private static void ReadProgress(SaveData d, CampaignProgress c, Func<string, UnitData> findUnit)
        {
            c.turn = Mathf.Max(1, d.turn);
            c.gold = d.gold;
            c.merit = d.merit;
            c.homeLevel = d.homeLevel;
            c.newsPending = d.newsPending;
            c.lastReturned.AddRange(d.lastReturned);
            for (int i = 0; d.books != null && i < d.books.Length && i < CampaignProgress.BookClasses.Length; i++)
                c.AddBooks(CampaignProgress.BookClasses[i], d.books[i]);
            if (d.version >= 3) ReadLands(d, c);
            else ReadOldRegions(d, c);
            ReadEvents(d, c);
            c.lastLand = c.LandIndex(d.lastLand);
            foreach (var name in d.knownPool) c.knownPool.Add(name);
            c.gotBooks = d.gotBooks;
            foreach (var name in d.seenRecruits) c.seenRecruits.Add(name);
            foreach (var m in d.mastery)
            {
                int skills = m.skills | MetaProgress.SkillsFromStep(m.step);
                c.SetSkills(m.unit, d.version < 5 ? MetaProgress.ToEnergyOrder(m.unit, skills) : skills);
            }
            foreach (var it in d.items)
                if (Enum.TryParse(it.kind, out ItemKind kind) && kind != ItemKind.None)
                    c.bag.items.Add(new BagItem { kind = kind, bookClass = it.bookClass, count = Mathf.Max(1, it.count) });
            c.gearTurn = d.gearTurn;
            foreach (var e in d.storage) { var g = ReadGear(e); if (g != null) c.storage.Add(g); }
            foreach (var e in d.turnGear)
                if (c.LandIndex(e.land) >= 0)
                    c.turnGear.Add(new CampaignProgress.TurnGear { land = c.LandIndex(e.land), route = e.route, boss = e.boss, bossPick = e.bossPick, gear = ReadGear(e) });
            foreach (var n in d.news) c.turnEvents.Add(new NewsItem(n.kind, n.title, n.detail, findUnit(n.unit), n.action, n.target) { movedFrom = n.movedFrom });
        }

        private static void ReadLands(SaveData d, CampaignProgress c)
        {
            for (int t = 0; t < c.lands.Length; t++)
            {
                var e = d.lands.Find(x => x.name == c.LandName(t)); // 새로 생긴 땅이면 처음 상태 그대로
                if (e == null) continue;
                c.lands[t].owner = e.owner == OwnerMeName ? CampaignProgress.OwnerMe : FactionIndex(c, e.owner);
                c.lands[t].defense = Mathf.Clamp(e.defense, 0, c.MaxDefense(t));
                c.lands[t].idle = e.idle;
            }
            for (int f = 0; f < c.factions.Length; f++)
            {
                var e = d.factions.Find(x => x.name == c.Faction(f).factionName);
                if (e == null) // 저장한 뒤에 새로 생긴 세력: 아직 비어 있는 자기 땅만 차지한다 (이미 얻은 땅은 내 것 그대로)
                {
                    foreach (var name in c.Faction(f).lands)
                    {
                        int t = c.LandIndex(name);
                        if (c.IsEmptyLand(t)) c.lands[t].owner = f;
                    }
                    continue;
                }
                c.factions[f].general = e.general;
                c.factions[f].generalLand = c.LandIndex(e.generalLand);
                c.factions[f].moveIn = e.moveIn;
                c.factions[f].beaten = e.beaten;
                c.factions[f].taken = e.taken;
            }
        }

        /// <summary>땅이 생기기 전의 저장: 신야는 경계도만큼 수비를 깎고, 이미 차지한 세력 (형남은 보스 1명, 나머지는 2명을 이긴 것)의 땅은 내 땅으로. 나머지는 새 판처럼 시작한다.</summary>
        private static void ReadOldRegions(SaveData d, CampaignProgress c)
        {
            if (c.HomeLand >= 0) c.lands[c.HomeLand].defense = Mathf.Max(0, c.MaxDefense(c.HomeLand) - d.homeAlert);
            for (int f = 0; f < c.factions.Length; f++)
            {
                var e = d.factions.Find(x => x.name == c.Faction(f).factionName);
                if (e == null) continue;
                if (e.stage >= (c.IsBig(f) ? 2 : 1))
                {
                    foreach (var name in c.Faction(f).lands) c.lands[c.LandIndex(name)].owner = CampaignProgress.OwnerMe;
                    c.factions[f].general = -1;
                    c.factions[f].generalLand = CampaignProgress.NoLand;
                }
                else if (!c.IsBig(f))
                    foreach (var name in c.Faction(f).lands) c.lands[c.LandIndex(name)].defense = Mathf.Max(0, c.MaxDefense(c.LandIndex(name)) - e.occupation);
            }
        }

        private static void ReadEvents(SaveData d, CampaignProgress c)
        {
            if (d.version < 4)
            {
                // 그때는 뺏은 땅 = 처음 땅 − 지금 가진 땅
                for (int f = 0; f < c.factions.Length; f++) c.factions[f].taken = Mathf.Max(0, c.Faction(f).lands.Length - c.LandCount(f));
            }
            else if (d.doneEvents.Count > 0 || !string.IsNullOrEmpty(d.currentEvent))
            {
                c.currentEvent = c.EventIndex(d.currentEvent);
                foreach (var id in d.doneEvents) if (c.EventIndex(id) >= 0) c.doneEvents.Add(c.EventIndex(id));
            }
            c.SettleEvents(null);
        }

        private static int FactionIndex(CampaignProgress c, string name)
        {
            for (int f = 0; f < c.factions.Length; f++) if (c.Faction(f).factionName == name) return f;
            return CampaignProgress.OwnerNone;
        }

        private static void Copy<T>(T[] from, T[] to)
        {
            if (from != null) Array.Copy(from, to, Mathf.Min(from.Length, to.Length));
        }
    }
}
