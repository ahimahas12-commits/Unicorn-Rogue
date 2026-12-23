using System.Collections.Generic;

namespace UnicornRogue
{
    /// <summary>
    /// 특성 (개체마다 다른 무작위 성격). GDD 12.9 "특성 목록 초안".
    /// 처음 1개, Lv15에 1개, Lv30에 1개 → 최대 3개. 서로 반대인 특성은 한 유닛에 같이 나오지 않는다.
    /// 수치는 아래 TraitTable.All 한 곳에서 바꾼다. 효과 계산은 BattleSimulator (전투)와 SquadState · FormationView (편성 표시).
    /// </summary>
    public enum TraitId
    {
        None = 0,
        // 장점만 (작은 수치)
        Sturdy,          // 강골
        Strong,          // 장사
        Tough,           // 튼튼함
        HawkEye,         // 매의 눈
        Nimble,          // 날렵함
        VitalAim,        // 급소 노림
        Quick,           // 발빠름
        ShieldSkill,     // 방패 숙련
        GoodRecovery,    // 회복 체질
        Endurance,       // 인내
        // 능력치 (장점 + 단점)
        Brave,           // 용맹
        Careful,         // 신중
        Giant,           // 거구
        Frail,           // 허약
        Reckless,        // 저돌
        Marksman,        // 명사수
        // 위치
        Vanguard,        // 선봉
        Coward,          // 겁쟁이
        RearCommand,     // 후방 지휘
        // 상황
        LastStand,       // 배수진
        Blitz,           // 초전박살
        LateBloomer,     // 늦깎이
        Grit,            // 끈기
        Vengeful,        // 복수심
        // 상성
        CavalryHunter,   // 기병 사냥꾼
        InfantryHunter,  // 보병 사냥꾼
        GiantHunter,     // 거인 사냥꾼
        // 동료
        SwornBrother,    // 의형제
        LoneWolf,        // 외톨이
        Loyal,           // 충성
        // 컨셉
        IronWall,        // 철벽 (가드)
        HotBlooded,      // 다혈질 (도발)
        Calm,            // 침착 (도발 · 기절)
        Agile,           // 몸놀림 (회피)
        Lucky,           // 행운아 (치명)
    }

    /// <summary>특성 하나의 이름 · 설명 · 항상 적용되는 능력치 변화.</summary>
    public class TraitInfo
    {
        public TraitId id;
        public string name;
        public string description;
        /// <summary>반대 특성 (한 유닛에 같이 안 나옴). None = 없음.</summary>
        public TraitId opposite;
        /// <summary>항상 적용되는 자신 능력치 ±% (HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도 순서).</summary>
        public int[] percent = new int[7];
        /// <summary>항상 적용되는 자신 능력치 ± (더하기, 같은 순서). 명중 · 회피 · 치명처럼 작은 수치에 쓴다.</summary>
        public int[] flat = new int[7];
    }

    public static class TraitTable
    {
        // 능력치 번호 (패시브 자신 능력치 · 리더 효과와 같은 순서)
        /// <summary>글 속에서 특성 이름을 강조하는 색 (편성 특성 칸의 보라를 어두운 대화창에서 읽히게 밝힌 색, 12-23)</summary>
        public const string TextColorHex = "#B8A0FF";

        public const int HP = 0, ATK = 1, DEF = 2, ACC = 3, EVA = 4, CRIT = 5, SPD = 6;

        // ── 상황 · 위치 특성 수치 (전투 규칙에서 쓴다) ──
        public const int ShieldSkillGuard = 5;          // 방패 숙련: 가드 확률 +%p
        public const int GoodRecoveryHeal = 15;         // 회복 체질: 받는 회복 +%
        public const int EnduranceHeal = 2;             // 인내: 라운드 끝 최대 HP의 %
        public const int VanguardFront = 15, VanguardBack = -10;      // 선봉: 전열 / 후열 공격 %
        public const int CowardBack = 15, CowardFront = -15;          // 겁쟁이: 후열 / 전열 회피 +
        public const int RearCommandAcc = 5;            // 후방 지휘: 후열일 때 같은 열 아군 명중 +
        public const int LastStandLowHp = 30, LastStandAtk = 30, LastStandFullAtk = -10; // 배수진
        public const int BlitzRound1Spd = 50, BlitzLateSpd = -10;     // 초전박살: 1라운드 / 3라운드부터 속도 %
        public const int LateBloomerAtk = 15, LateBloomerEarlyAtk = -10; // 늦깎이: 3라운드부터 / 1~2라운드 공격 %
        public const int LateRound = 3;
        public const int GritFatiguePercent = 50;       // 끈기: (피로도 삭제로 지금은 쓰지 않음)
        public const int VengefulStep = 10, VengefulMax = 30;        // 복수심: 아군이 쓰러질 때마다 공격 +%
        public const int HunterBonus = 25, HunterPenalty = -10;       // 기병 · 보병 사냥꾼: 피해 %
        public const int GiantHunterBonus = 20, GiantHunterPenalty = -10; // 거인 사냥꾼: 피해 %
        public const int SwornBrotherDef = 5;           // 의형제: 같은 열 같은 병종 1명당 방어 %
        public const int LoneWolfBonus = 20, LoneWolfPenalty = -5;    // 외톨이: 공격 · 회피 %
        public const int LoyalAtk = 10, LoyalFallenAtk = -20;         // 충성: 리더 살아 있음 / 쓰러짐 공격 %
        public const int IronWallGuard = 10;            // 철벽: 가드할 때 받는 피해 추가 -%p
        public const int HotBloodedTaunt = 20;          // 다혈질: 도발에 걸릴 확률 +%p
        public const int CalmPercent = 50;              // 침착: 도발 · 기절에 걸릴 확률 %
        public const int AgileNextAtk = 20;             // 몸놀림: 회피하면 다음 공격 +%

        private static TraitInfo T(TraitId id, string name, string desc, TraitId opposite = TraitId.None,
            int hp = 0, int atk = 0, int def = 0, int spd = 0, int accFlat = 0, int evaFlat = 0, int critFlat = 0)
        {
            var t = new TraitInfo { id = id, name = name, description = desc, opposite = opposite };
            t.percent[HP] = hp; t.percent[ATK] = atk; t.percent[DEF] = def; t.percent[SPD] = spd;
            t.flat[ACC] = accFlat; t.flat[EVA] = evaFlat; t.flat[CRIT] = critFlat;
            return t;
        }

        /// <summary>모든 특성. 순서 = 표시 순서.</summary>
        public static readonly TraitInfo[] All =
        {
            // 장점만
            T(TraitId.Sturdy,       "강골",       "HP +8%", TraitId.Frail, hp: 8),
            T(TraitId.Strong,       "장사",       "공격 +5%", atk: 5),
            T(TraitId.Tough,        "튼튼함",     "방어 +8%", def: 8),
            T(TraitId.HawkEye,      "매의 눈",    "명중 +5", accFlat: 5),
            T(TraitId.Nimble,       "날렵함",     "회피 +4", evaFlat: 4),
            T(TraitId.VitalAim,     "급소 노림",  "치명 +4%p", critFlat: 4),
            T(TraitId.Quick,        "발빠름",     "속도 +5%", TraitId.Careful, spd: 5),
            T(TraitId.ShieldSkill,  "방패 숙련",  $"가드 확률 +{ShieldSkillGuard}%p (가드 패시브가 있을 때)"),
            T(TraitId.GoodRecovery, "회복 체질",  $"받는 회복량 +{GoodRecoveryHeal}%"),
            T(TraitId.Endurance,    "인내",       $"라운드가 끝날 때 HP {EnduranceHeal}% 회복"),
            // 능력치
            T(TraitId.Brave,        "용맹",       "공격 +15%, 방어 -10%", atk: 15, def: -10),
            T(TraitId.Careful,      "신중",       "방어 +15%, 속도 -10%", TraitId.Quick, def: 15, spd: -10),
            T(TraitId.Giant,        "거구",       "HP +20%, 회피 -10", hp: 20, evaFlat: -10),
            T(TraitId.Frail,        "허약",       "속도 +15%, HP -10%", TraitId.Sturdy, hp: -10, spd: 15),
            T(TraitId.Reckless,     "저돌",       "속도 +15%, 명중 -10", spd: 15, accFlat: -10),
            T(TraitId.Marksman,     "명사수",     "명중 +15, 공격 -10%", atk: -10, accFlat: 15),
            // 위치
            T(TraitId.Vanguard,     "선봉",       $"전열일 때 공격 +{VanguardFront}%, 후열일 때 공격 {VanguardBack}%", TraitId.Coward),
            T(TraitId.Coward,       "겁쟁이",     $"후열일 때 회피 +{CowardBack}, 전열일 때 회피 {CowardFront}", TraitId.Vanguard),
            T(TraitId.RearCommand,  "후방 지휘",  $"후열일 때 같은 열 다른 아군 명중 +{RearCommandAcc}, 자신 방어 -10%", def: -10),
            // 상황
            T(TraitId.LastStand,    "배수진",     $"HP {LastStandLowHp}% 이하면 공격 +{LastStandAtk}%, HP가 가득이면 공격 {LastStandFullAtk}%"),
            T(TraitId.Blitz,        "초전박살",   $"1라운드 속도 +{BlitzRound1Spd}%, {LateRound}라운드부터 속도 {BlitzLateSpd}%", TraitId.LateBloomer),
            T(TraitId.LateBloomer,  "늦깎이",     $"{LateRound}라운드부터 공격 +{LateBloomerAtk}%, 1~2라운드 공격 {LateBloomerEarlyAtk}%", TraitId.Blitz),
            T(TraitId.Grit,         "끈기",       "(피로도가 없어져 지금은 공격 -5%만 — 새 효과 정할 예정)", atk: -5),
            T(TraitId.Vengeful,     "복수심",     $"아군이 쓰러질 때마다 공격 +{VengefulStep}% (최대 +{VengefulMax}%), 방어 -5%", def: -5),
            // 상성
            T(TraitId.CavalryHunter,  "기병 사냥꾼", $"기병 상대 피해 +{HunterBonus}%, 보병 상대 피해 {HunterPenalty}%"),
            T(TraitId.InfantryHunter, "보병 사냥꾼", $"보병 상대 피해 +{HunterBonus}%, 궁병 상대 피해 {HunterPenalty}%"),
            T(TraitId.GiantHunter,    "거인 사냥꾼", $"나보다 최대 HP가 높은 적에게 피해 +{GiantHunterBonus}%, 낮은 적에게 {GiantHunterPenalty}%"),
            // 동료
            T(TraitId.SwornBrother, "의형제",     $"같은 열 같은 병종 아군 1명당 방어 +{SwornBrotherDef}%", TraitId.LoneWolf),
            T(TraitId.LoneWolf,     "외톨이",     $"같은 열에 다른 아군이 없으면 공격 · 회피 +{LoneWolfBonus}%, 있으면 {LoneWolfPenalty}%", TraitId.SwornBrother),
            T(TraitId.Loyal,        "충성",       $"리더가 살아 있으면 공격 +{LoyalAtk}%, 리더가 쓰러지면 공격 {LoyalFallenAtk}%"),
            // 컨셉
            T(TraitId.IronWall,     "철벽",       $"가드할 때 받는 피해 추가 -{IronWallGuard}%p, 속도 -10%", spd: -10),
            T(TraitId.HotBlooded,   "다혈질",     $"공격 +15%, 도발에 걸릴 확률 +{HotBloodedTaunt}%p", TraitId.Calm, atk: 15),
            T(TraitId.Calm,         "침착",       "도발 · 기절에 걸릴 확률 절반, 공격 -5%", TraitId.HotBlooded, atk: -5),
            T(TraitId.Agile,        "몸놀림",     $"회피하면 다음 공격 +{AgileNextAtk}%, 방어 -10%", def: -10),
            T(TraitId.Lucky,        "행운아",     "치명 +10%p, 명중 -5", critFlat: 10, accFlat: -5),
        };

        private static Dictionary<TraitId, TraitInfo> byId;

        public static TraitInfo Get(TraitId id)
        {
            if (byId == null)
            {
                byId = new Dictionary<TraitId, TraitInfo>();
                foreach (var t in All) byId[t.id] = t;
            }
            return byId.TryGetValue(id, out var info) ? info : null;
        }

        /// <summary>특성을 하나씩 얻는 레벨 (12-23: Lv1에는 없음).</summary>
        public static readonly int[] LearnLevels = { 5, 10, 15 };

        /// <summary>레벨에 따른 특성 개수.</summary>
        public static int CountForLevel(int level)
        {
            int n = 0;
            foreach (int lv in LearnLevels) if (level >= lv) n++;
            return n;
        }

        public const int MaxTraits = 3;

        /// <summary>이미 가진 특성과 겹치지 않고, 반대 특성도 아닌 것 하나를 무작위로 (없으면 None).</summary>
        public static TraitId RollOne(IList<TraitId> have, System.Random rng)
        {
            var pool = new List<TraitId>();
            foreach (var t in All)
            {
                if (have.Contains(t.id)) continue;
                bool clash = false;
                foreach (var h in have)
                {
                    var hi = Get(h);
                    if (t.opposite == h || (hi != null && hi.opposite == t.id)) { clash = true; break; }
                }
                if (!clash) pool.Add(t.id);
            }
            return pool.Count == 0 ? TraitId.None : pool[rng.Next(pool.Count)];
        }

        /// <summary>
        /// 항상 적용되는 자신 능력치 (특성 %, 더하기). row = 출진 칸의 열 (대기 · 모름 = null → 위치 특성은 안 넣음).
        /// 선봉 · 겁쟁이처럼 열만 알면 정해지는 위치 특성도 넣는다. 라운드 · HP 같은 상황 특성은 전투 중에만.
        /// </summary>
        public static void StaticStat(IList<TraitId> traits, int stat, Row? row, out int percent, out int flat)
        {
            percent = 0;
            flat = 0;
            if (traits == null) return;
            foreach (var id in traits)
            {
                var t = Get(id);
                if (t == null) continue;
                percent += t.percent[stat];
                flat += t.flat[stat];
                if (row == null) continue;
                if (id == TraitId.Vanguard && stat == ATK) percent += row == Row.Front ? VanguardFront : VanguardBack;
                if (id == TraitId.Coward && stat == EVA) flat += row == Row.Back ? CowardBack : CowardFront;
            }
        }
    }
}
