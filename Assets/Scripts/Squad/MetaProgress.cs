using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>메인 화면으로 돌아왔을 때 하나씩 보여줄 알림: 새 유닛 · 새 장수 · 새 기능 (12-23).</summary>
    public class UnlockNotice
    {
        public string title;
        /// <summary>유닛 에셋 이름 (그림을 보여준다). 기능 알림이면 null</summary>
        public string unit;
        /// <summary>기능 알림 문장 (유닛이면 비워 두고 "OO를 해금하였습니다")</summary>
        public string message;
    }

    /// <summary>
    /// 회차를 넘어 남는 기록 (GDD 12.16 · 21장): 해금한 유닛 (세력 이야기별), 클리어한 장수, 공적, 병법서, 숙련도, 가방 칸, 보스 격파 수.
    /// PlayerPrefs 한 칸에 JSON으로 저장한다.
    /// 12-23: 기능은 하나씩 열린다 — 숙련도 (한 판을 끝낸 뒤) → 공적 상점 (산적두목 첫 격파) → 다음 장수 (앞 장수로 클리어).
    /// 12-25: 캠페인은 처음부터 열려 있고, 병법서 · 숙련도가 PR과 따로다 (캠페인 중에는 Books · Mastery가 CampaignProgress의 것을 본다).
    /// </summary>
    public static class MetaProgress
    {
        private const string Key = "UR_MetaProgress";

        /// <summary>저장 모양이 바뀔 때 올린다 (Load에서 옛 저장을 옮긴다).</summary>
        private const int SaveVersion = 4;

        /// <summary>어느 세력 리더든 처음부터 쓰는 기본 유닛 (에셋 이름): 경보병 · 의용궁병 · 단창기병.</summary>
        public static readonly string[] BasicUnits = { "Unit_LightInfantry", "Unit_ShortBowman", "Unit_ScoutCavalry" };

        /// <summary>플레이할 수 있는 장수와 여는 조건 (need = 이 장수로 PR을 클리어, null = 처음부터). 세력마다 3명이 목표.</summary>
        public static readonly (string leader, string need)[] Leaders =
        {
            ("Unit_GuoJun", null),
            ("Unit_MiZhu", "Unit_GuoJun"),
            ("Unit_ZhaoYun", "Unit_MiZhu"),
        };

        /// <summary>이 보스를 처음 쓰러뜨리면 [공적 상점]이 열린다.</summary>
        public const string ShopNeedBoss = "Unit_BanditChief";

        [Serializable]
        private class BookEntry { public ClassType cls; public int count; }

        [Serializable]
        private class MasteryEntry { public string unit; public int step, skills; } // step = 12-25 전의 저장 (읽을 때 skills로 옮긴다)

        [Serializable]
        private class StoryUnlock { public Faction story; public string unit; }

        [Serializable]
        private class KillEntry { public string unit; public int count; }

        [Serializable]
        private class SaveData
        {
            public int version;
            /// <summary>예전 (버전 1까지) 해금 목록. 지금은 storyUnlocks를 쓴다</summary>
            public List<string> unlocked = new List<string>();
            public List<StoryUnlock> storyUnlocks = new List<StoryUnlock>();
            public List<string> cleared = new List<string>();
            public List<KillEntry> bossKills = new List<KillEntry>();
            public int runs;
            public int merit;
            public int bagExtra;
            public int startExtra;
            public int reserveExtra;
            public List<BookEntry> books = new List<BookEntry>();
            public List<MasteryEntry> mastery = new List<MasteryEntry>();
        }

        private static SaveData data;

        private static SaveData D
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static void Load()
        {
            data = null;
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { data = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception e) { Debug.LogWarning("[MetaProgress] 저장 읽기 실패, 새로 시작: " + e.Message); }
            }
            if (data == null) data = NewData();
            if (data.version < SaveVersion) Migrate(data);
        }

        /// <summary>
        /// 버전 1 → 2 (12-23): 회유로 얻은 유닛은 유비 편에서 얻은 것으로 옮긴다. 장수는 클리어로만 열리고, 의무병은 뺀다.
        /// 숙련도는 5단계까지.
        /// 버전 2 → 3 (12-23): 유비 편에 조조군이 나오지 않게 되어, 유비 편에서 얻은 조조군 유닛은 해금에서 뺀다.
        /// 버전 3 → 4 (12-27): 기력 때문에 순서가 바뀐 기술의 해금 · 강화를 옮긴다.
        /// </summary>
        private static void Migrate(SaveData d)
        {
            foreach (var m in d.mastery)
            {
                m.skills = ToEnergyOrder(m.unit, m.skills | SkillsFromStep(m.step));
                m.step = 0;
            }
            if (d.version >= 3) { d.version = SaveVersion; return; }
            foreach (var n in d.unlocked)
            {
                if (IsBasicName(n) || n == "Unit_Medic" || Array.Exists(Leaders, l => l.leader == n)) continue;
                if (!d.storyUnlocks.Exists(u => u.unit == n)) d.storyUnlocks.Add(new StoryUnlock { story = Faction.Shu, unit = n });
            }
            d.unlocked.Clear();
            // 이미 플레이하던 저장이면 숙련도 · 상점을 다시 잠그지 않는다
            if (d.runs == 0 && (d.merit > 0 || d.mastery.Count > 0 || d.storyUnlocks.Count > 0))
            {
                d.runs = 1;
                d.bossKills.Add(new KillEntry { unit = ShopNeedBoss, count = 1 });
            }
            d.storyUnlocks.RemoveAll(u => u.story == Faction.Shu && Array.IndexOf(CaoUnits, u.unit) >= 0);
            d.version = SaveVersion;
        }

        private static readonly string[] CaoUnits = { "Unit_Qingzhou", "Unit_PursuitCavalry", "Unit_Crossbow", "Unit_TigerCavalry" };

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }

        private static SaveData NewData() => new SaveData { version = SaveVersion };

        /// <summary>테스트 "모두 초기화": 모든 기록을 처음 상태로.</summary>
        public static void ResetAll()
        {
            data = NewData();
            Pending.Clear();
            Save();
        }

        // ── 알림 ──

        /// <summary>메인 화면에서 차례로 보여줄 알림 (저장하지 않음)</summary>
        public static readonly List<UnlockNotice> Pending = new List<UnlockNotice>();

        /// <summary>지난 한 판 요약 (PR이 끝날 때 채우고, 메인 화면이 요약 창으로 한 번 보여준 뒤 비움. 저장하지 않음, 12-21)</summary>
        public static RunSummary LastRun;

        // ── 해금: 일반 유닛은 회유로만, 얻은 이야기의 세력 리더만 쓴다 ──

        private static bool IsBasicName(string n) => Array.IndexOf(BasicUnits, n) >= 0;

        /// <summary>이 세력 리더로 시작할 때 고를 수 있나. 장수는 세력과 상관없이 여는 조건만 본다.</summary>
        public static bool IsUnlocked(UnitData unit, Faction story)
        {
            if (unit == null) return false;
            if (unit.isLeader) return IsPlayableLeader(unit) && (LeaderNeed(unit) == null || IsCleared(LeaderNeed(unit)));
            return IsBasicName(unit.name) || D.storyUnlocks.Exists(u => u.unit == unit.name && u.story == story);
        }

        /// <summary>어느 세력에서든 얻은 적이 있나.</summary>
        public static bool IsUnlockedAnywhere(UnitData unit) =>
            unit != null && (IsUnlocked(unit, unit.faction) || D.storyUnlocks.Exists(u => u.unit == unit.name));

        /// <summary>회유로 얻은 유닛을 그 이야기 세력에 해금. 새로 해금했으면 true.</summary>
        public static bool Unlock(UnitData unit, Faction story)
        {
            if (unit == null || unit.isLeader || IsUnlocked(unit, story)) return false;
            D.storyUnlocks.Add(new StoryUnlock { story = story, unit = unit.name });
            Pending.Add(new UnlockNotice { title = "새 유닛 해금!", unit = unit.name });
            Save();
            return true;
        }

        // ── 장수 · 클리어 ──

        /// <summary>메인 화면 장수 칸에 보이는 장수인가 (잠겼으면 검은 실루엣).</summary>
        public static bool IsPlayableLeader(UnitData unit) => unit != null && Array.Exists(Leaders, l => l.leader == unit.name);

        /// <summary>이 장수를 열려면 누구로 클리어해야 하나 (에셋 이름, 처음부터 열려 있으면 null).</summary>
        public static string LeaderNeed(UnitData unit)
        {
            if (unit != null) foreach (var l in Leaders) if (l.leader == unit.name) return l.need;
            return null;
        }

        public static bool IsCleared(string leader) => D.cleared.Contains(leader);

        /// <summary>이 장수로 PR을 클리어했다: 다음 장수를 연다.</summary>
        public static void RecordClear(string leader)
        {
            if (string.IsNullOrEmpty(leader) || D.cleared.Contains(leader)) return;
            D.cleared.Add(leader);
            foreach (var l in Leaders)
                if (l.need == leader) Pending.Add(new UnlockNotice { title = "새 장수 해금!", unit = l.leader });
            Save();
        }

        // ── 하나씩 열리는 기능 ──

        public static bool MasteryOpen => D.runs > 0;
        public static bool ShopOpen => BossKills(ShopNeedBoss) > 0;

        /// <summary>PR 한 판이 끝났다 (클리어 · 전멸 모두). 처음이면 숙련도가 열린다.</summary>
        public static void RecordRun()
        {
            D.runs++;
            if (D.runs == 1)
                Pending.Add(new UnlockNotice { title = "새 기능!", message = "<color=#ffd27a>숙련도</color>가 열렸습니다\n<size=24>병법서로 유닛의 기술을 열고 강화한다. 유닛을 고르고 [수련]</size>" });
            Save();
        }

        public static int BossKills(string boss)
        {
            var e = D.bossKills.Find(k => k.unit == boss);
            return e != null ? e.count : 0;
        }

        /// <summary>PR에서 보스를 쓰러뜨렸다 (소문 조건에도 쓸 기록). 산적두목을 처음 잡으면 공적 상점이 열린다.</summary>
        public static void AddBossKill(string boss)
        {
            if (string.IsNullOrEmpty(boss)) return;
            var e = D.bossKills.Find(k => k.unit == boss);
            if (e == null) { e = new KillEntry { unit = boss }; D.bossKills.Add(e); }
            e.count++;
            if (boss == ShopNeedBoss && e.count == 1)
                Pending.Add(new UnlockNotice { title = "새 기능!", message = "<color=#ffd27a>공적 상점</color>이 열렸습니다\n<size=24>공적으로 병법서를 사고 부대와 가방을 늘린다</size>" });
            Save();
        }

        // ── 공적 ──

        public static int Merit => D.merit;

        public static void AddMerit(int amount)
        {
            D.merit = Mathf.Max(0, D.merit + amount);
            Save();
        }

        // ── 공적 상점 (★ 임시 가격) ──

        public const int BookPrice = 10;
        /// <summary>가방 칸 늘리기 값 (4번째 칸, 5번째 칸)</summary>
        public static readonly int[] BagPrices = { 40, 80 };

        /// <summary>상점에서 늘린 가방 칸 수</summary>
        public static int BagExtra => D.bagExtra;

        /// <summary>다음 가방 칸 값 (다 늘렸으면 0)</summary>
        public static int NextBagPrice => D.bagExtra < BagPrices.Length ? BagPrices[D.bagExtra] : 0;

        /// <summary>한 판을 시작할 때 고를 수 있는 인원 (리더 포함): 처음 4명, 상점에서 6명까지 (12-23)</summary>
        public const int BaseStartUnits = 4;
        public static readonly int[] StartPrices = { 60, 120 };
        public static int StartUnits => BaseStartUnits + D.startExtra;
        public static int NextStartPrice => D.startExtra < StartPrices.Length ? StartPrices[D.startExtra] : 0;

        /// <summary>대기 칸: 처음 2칸, 상점에서 4칸까지 (12-23)</summary>
        public const int BaseReserveSlots = 2;
        public static readonly int[] ReservePrices = { 30, 60 };
        public static int ReserveSlots => BaseReserveSlots + D.reserveExtra;
        public static int NextReservePrice => D.reserveExtra < ReservePrices.Length ? ReservePrices[D.reserveExtra] : 0;

        public static bool BuyStartUnit()
        {
            int price = NextStartPrice;
            if (price <= 0 || D.merit < price) return false;
            D.merit -= price;
            D.startExtra++;
            Save();
            return true;
        }

        public static bool BuyReserveSlot()
        {
            int price = NextReservePrice;
            if (price <= 0 || D.merit < price) return false;
            D.merit -= price;
            D.reserveExtra++;
            Save();
            return true;
        }

        public static bool BuyBook(ClassType cls)
        {
            if (D.merit < BookPrice) return false;
            D.merit -= BookPrice;
            AddBooks(cls, 1);
            return true;
        }

        public static bool BuyBagSlot()
        {
            int price = NextBagPrice;
            if (price <= 0 || D.merit < price) return false;
            D.merit -= price;
            D.bagExtra++;
            Save();
            return true;
        }

        // ── 병법서 (계열별 개수). 캠페인 중에는 캠페인에서 얻은 책 ──

        public static int Books(ClassType cls)
        {
            if (RunState.InCampaign) return RunState.Campaign.BookCount(cls);
            var e = D.books.Find(b => b.cls == cls);
            return e != null ? e.count : 0;
        }

        public static void AddBooks(ClassType cls, int amount)
        {
            if (RunState.InCampaign) { RunState.Campaign.AddBooks(cls, amount); return; }
            var e = D.books.Find(b => b.cls == cls);
            if (e == null) { e = new BookEntry { cls = cls }; D.books.Add(e); }
            e.count = Mathf.Max(0, e.count + amount);
            Save();
        }

        // ── 숙련도 (유닛 종류별): 액티브 해금 2개 + 강화 3개. 캠페인 중에는 캠페인의 것 (모두 처음부터) ──

        /// <summary>해금 2 + 강화 3을 모두 하면 5</summary>
        public const int MaxMastery = 5;
        /// <summary>기술 상태: 0 = 잠김, 1 = 해금됨, 2 = 강화됨 (강화는 한 번)</summary>
        public const int MaxSkillLevel = 2;
        /// <summary>액티브 1·2·3번째의 해금 · 강화에 드는 그 계열 병법서 (첫 기술은 처음부터 열려 있다). ★ 임시</summary>
        public static readonly int[] UnlockBookCost = { 0, 1, 2 }, EnhanceBookCost = { 1, 2, 3 };
        // 저장은 비트로: 순서는 예전 1~5단계와 같다 (액티브② · ① 강화 · 액티브③ · ② 강화 · ③ 강화) → 예전 N단계 = 앞의 N개
        private static readonly int[] UnlockBits = { 0, 1, 4 }, EnhanceBits = { 2, 8, 16 };
        public const int AllSkills = 31;
        /// <summary>예전 저장의 숙련도 단계 → 해금 · 강화 비트</summary>
        public static int SkillsFromStep(int step) => (1 << Mathf.Clamp(step, 0, MaxMastery)) - 1;

        /// <summary>12-27: 기력이 적게 드는 기술이 앞에 오도록 ②와 ③의 자리를 바꾼 유닛 (경보병 도발 ↔ 방패 치기 · 곽준 관문 함성 ↔ 가맹관 역습)</summary>
        private static readonly string[] SwappedUnits = { "Unit_LightInfantry", "Unit_GuoJun" };

        /// <summary>12-27 전 저장의 해금 · 강화 비트 → 지금 기술 순서의 비트 (연 기술이 그대로 열려 있게)</summary>
        public static int ToEnergyOrder(string unit, int skills)
        {
            if (Array.IndexOf(SwappedUnits, unit) < 0) return skills;
            int swapped = skills & ~(UnlockBits[1] | UnlockBits[2] | EnhanceBits[1] | EnhanceBits[2]);
            if ((skills & UnlockBits[1]) != 0) swapped |= UnlockBits[2];
            if ((skills & UnlockBits[2]) != 0) swapped |= UnlockBits[1];
            if ((skills & EnhanceBits[1]) != 0) swapped |= EnhanceBits[2];
            if ((skills & EnhanceBits[2]) != 0) swapped |= EnhanceBits[1];
            return swapped;
        }

        /// <summary>이 유닛 숙련도에 쓰는 병법서 계열 (보 → 궁 → 기 순서로 첫 계열)</summary>
        public static ClassType BookClassOf(UnitData unit)
        {
            if (unit == null) return ClassType.Infantry;
            if ((unit.classTypes & ClassType.Infantry) != 0) return ClassType.Infantry;
            if ((unit.classTypes & ClassType.Archer) != 0) return ClassType.Archer;
            if ((unit.classTypes & ClassType.Cavalry) != 0) return ClassType.Cavalry;
            return ClassType.Infantry;
        }

        /// <summary>강화하지 않은 원래 액티브 (없으면 null: 미축 · 조운은 아직 기술이 하나뿐)</summary>
        public static ActiveSkillData BaseActive(UnitData unit, int i) =>
            unit != null ? unit.AllyActive(i) : null;

        /// <summary>기술 상태: 0 = 잠김, 1 = 해금됨, 2 = 강화됨</summary>
        public static int SkillLevel(UnitData unit, int i)
        {
            if (i < 0 || i >= UnlockBits.Length) return 0;
            int s = Skills(unit);
            if ((s & UnlockBits[i]) != UnlockBits[i]) return 0;
            return (s & EnhanceBits[i]) != 0 ? 2 : 1;
        }

        /// <summary>다음에 할 일 (해금 또는 강화)에 드는 병법서. 다 했으면 0</summary>
        public static int UpgradeCost(UnitData unit, int i)
        {
            int level = SkillLevel(unit, i);
            return level == 0 ? UnlockBookCost[i] : level == 1 ? EnhanceBookCost[i] : 0;
        }

        /// <summary>지금 가진 병법서로 이 기술을 해금 · 강화할 수 있나</summary>
        public static bool CanUpgrade(UnitData unit, int i) =>
            BaseActive(unit, i) != null && SkillLevel(unit, i) < MaxSkillLevel && Books(BookClassOf(unit)) >= UpgradeCost(unit, i);

        /// <summary>지금 해금 · 강화할 수 있는 기술이 하나라도 있나</summary>
        public static bool CanUpgradeAny(UnitData unit) => CanUpgrade(unit, 0) || CanUpgrade(unit, 1) || CanUpgrade(unit, 2);

        /// <summary>병법서로 잠긴 기술을 해금하거나, 해금된 기술을 강화한다. 성공하면 true.</summary>
        public static bool UpgradeSkill(UnitData unit, int i)
        {
            if (!CanUpgrade(unit, i)) return false;
            int bit = SkillLevel(unit, i) == 0 ? UnlockBits[i] : EnhanceBits[i];
            AddBooks(BookClassOf(unit), -UpgradeCost(unit, i));
            SetSkills(unit, Skills(unit) | bit);
            return true;
        }

        /// <summary>해금 · 강화한 수 (0~5, 화면의 '숙련도 N/5')</summary>
        public static int Mastery(UnitData unit)
        {
            int n = 0;
            for (int s = Skills(unit); s != 0; s >>= 1) n += s & 1;
            return n;
        }

        private static int Skills(UnitData unit)
        {
            if (unit == null) return 0;
            if (RunState.InCampaign) return RunState.Campaign.Skills(unit.name);
            var e = D.mastery.Find(m => m.unit == unit.name);
            return e != null ? e.skills | SkillsFromStep(e.step) : 0;
        }

        private static void SetSkills(UnitData unit, int skills)
        {
            if (RunState.InCampaign) { RunState.Campaign.SetSkills(unit.name, skills); return; }
            var e = D.mastery.Find(m => m.unit == unit.name);
            if (e == null) { e = new MasteryEntry { unit = unit.name }; D.mastery.Add(e); }
            e.skills = skills;
            e.step = 0;
            Save();
        }
    }

    /// <summary>한 판 요약 (메인 화면 요약 창, 12-21).</summary>
    public class RunSummary
    {
        public bool cleared;
        /// <summary>이야기 이름 (유비 편)</summary>
        public string storyName = "";
        /// <summary>마지막으로 싸운 전투 번호 (클리어면 전체 수)</summary>
        public int battleReached;
        public int totalBattles;
        public int battlesWon;
        /// <summary>중간부터 시작했으면 그 단계 이름 (처음부터면 빈칸). 중간 시작은 클리어해도 장수 클리어가 아니다</summary>
        public string startStage = "";
        public int merit;
        /// <summary>가지고 돌아온 병법서 ("보병 2권" 같은 줄)</summary>
        public readonly List<string> books = new List<string>();
        public int bookCount;
        /// <summary>새로 해금한 유닛 이름</summary>
        public readonly List<string> newUnits = new List<string>();
        /// <summary>회유로 데려온 유닛 (이미 해금돼 있던 것 포함)</summary>
        public readonly List<string> recruited = new List<string>();
    }
}
