using System;

namespace UnicornRogue
{
    /// <summary>세력. 유닛 목록을 세력별로 묶을 때 쓴다.</summary>
    public enum Faction
    {
        Shu, // 촉
        Wei, // 위
        Wu,  // 오
        LiuZhang, // 유장 (익주)
        Jingnan,  // 형남 4군 (12-23)
    }

    /// <summary>클래스 타입. 여러 개를 동시에 가질 수 있다 (예: 기마궁병 = 기병 + 궁병).</summary>
    [Flags]
    public enum ClassType
    {
        None     = 0,
        Infantry = 1 << 0, // 보병
        Cavalry  = 1 << 1, // 기병
        Archer   = 1 << 2, // 궁병
    }

    /// <summary>무기 타입.</summary>
    public enum WeaponType
    {
        Sword, // 검
        Spear, // 창
        Bow,   // 활
        Axe,   // 도끼
    }

    /// <summary>진형의 열.</summary>
    public enum Row
    {
        Front, // 전열
        Back,  // 후열
    }

    /// <summary>스킬을 쓸 수 있는 열.</summary>
    public enum RowRestriction
    {
        Any,       // 어디서나
        FrontOnly, // 전열 전용
        BackOnly,  // 후열 전용
    }

    /// <summary>액티브 스킬의 대상 고르기 규칙.</summary>
    public enum TargetRule
    {
        FrontFirst,   // 전열 우선 (전열이 비면 후열)
        BackFirst,    // 후열 우선 (후열이 비면 전열)
        HighestMaxHp, // 열과 상관없이 최대 HP가 가장 높은 적
        LowestHpFrontFirst, // 전열 우선 (전열이 비면 후열), 그중 남은 HP가 가장 낮은 적
        HighestEvasionFrontFirst, // 전열 우선 (전열이 비면 후열), 그중 회피가 가장 높은 적
        StatusFirst,  // 디버프가 걸린 적 우선 (열 상관없이, 무너짐 포함), 없으면 전열 우선
        LowHpInfantryFirst, // HP가 절반 아래인 보병 계열 적 우선 (열 상관없이, HP 비율 낮은 순), 없으면 전열 우선
        BoundFirst,   // 묶인 적 우선 (열 상관없이), 없으면 전열 우선 (몰이 돌격)
        AnyRow,       // 전열 · 후열 아무나 (비차 던지기). 자동이면 아직 안 묶인 적 중 공격이 가장 높은 적
        BrokenFirst,  // 무너진 적 우선 (열 상관없이), 없으면 전열 우선 (약점 사격)
    }
    // 참고: 대상이 여럿이면 표식 걸린 적을 먼저 노린다 (기본 규칙).
    // 열 규칙 (12-27): 근접 무기는 바로 앞 칸의 적이 버티고 있으면 그 뒤의 적을 칠 수 없다 (BattleSimulator.CanReach).
    //   '전열 우선'은 플레이어라면 앞이 뚫린 후열도 고를 수 있고 (자동 · 적은 전열부터), 근접의 '후열 우선'은 앞이 뚫린 후열 먼저 · 없으면 전열이다.

    /// <summary>패시브가 발동하는 때.</summary>
    public enum PassiveTrigger
    {
        SelfAttacked,        // 내가 공격받을 때
        FrontAllyAttacked,   // 전열의 (다른) 아군이 공격받았을 때
        SelfAttacking,       // 내가 공격할 때
        Always,              // 항상 적용 (확률·횟수 제한 없음)
        SameRowAllyAttacked, // 같은 열의 (다른) 아군이 공격받으려 할 때
        FrontAllyGuarded,    // 전열의 (다른) 아군이 가드했을 때
        RoundEnd,            // 라운드가 끝날 때
        SelfEvaded,          // 내가 적의 공격을 회피했을 때 (라운드당 횟수 제한 없음)
        BackAllyAttacked,    // 후열의 (다른) 아군이 공격받으려 할 때 (내 열과 상관없이) — 호표기 호위
        SelfGuarded,         // 내가 가드에 성공했을 때 (조인 방패 반격)
        SelfAttackedByWeapon, // 내가 (weaponType) 무기로 공격받았을 때 (맞든 빗나가든) — 하후돈 화살 반격
        SelfAttackedByClass,  // 내가 (targetClass) 유닛에게 공격받았을 때 (맞든 빗나가든) — 동주병 창 세우기
        AllyEvaded,           // (다른) 아군이 적의 공격을 회피했을 때 — 그림자 사수 덤불 엄호
        FrontAllyHit,         // 전열의 (다른) 아군이 자기 차례의 공격으로 적을 맞혔을 때 (행동 1번에 1번) — 장착 아이템 낙봉파의 활
        FrontAllyCrit,        // 전열의 (다른) 아군이 자기 차례의 공격으로 치명타를 냈을 때 (행동 1번에 1번) — 의용궁병 연계 사격
    }

    /// <summary>패시브의 효과.</summary>
    public enum PassiveEffect
    {
        Guard,            // 가드: 받는 피해 감소
        Counter,          // 반격: 공격한 적에게 반격
        DamageMultiplier, // 특정 클래스 대상 피해 배율
        GuardPierce,      // 가드 무시: 적이 가드해도 피해가 줄지 않음
        Cover,            // 대신 맞기: 아군 대신 공격을 받고 피해 감소
        SpeedUp,          // 행동속도 +% (value)
        EvasionVsWeapon,  // 이 무기 타입의 공격을 받을 때 회피 + (value)
        AttackPerAlly,    // 부대의 다른 (allyClass) 유닛 1기당 공격 +% (value)
        PowerByTargetHp,  // 위력 + value% × (적 남은 HP ÷ 적 최대 HP)
        HealLowestAlly,   // HP 비율이 가장 낮은 아군 회복 (고치는 유닛 최대 HP의 value%)
        AttackUpWhenHit,  // 공격받을 때마다 공격 +value% (최대 maxValue%), 자신이 다음에 공격하고 나면 원래대로
        GuardChanceAura,  // 같은 열 (다른) 아군의 가드 확률 +value (%p)
        DefensePerRowClass, // 같은 열의 (allyClass) 유닛(자신 포함) 1명마다 자신 방어 +value% (최대 maxValue%)
        HealOnGuard,      // 가드에 성공하면 chance% 확률로 자신 HP를 최대 HP의 value% 회복
        DefenseDownOnHit, // 내가 공격해 맞힌 적은 그 적의 다음 행동이 끝날 때까지 방어 -value%
        EvasionUpAfterAttack, // 공격한 뒤 내 다음 행동이 끝날 때까지 회피 +value
        StatOnly,         // 특별한 효과 없이 자신 능력치 ±% 만 (selfXxxPercent)
        AccuracyDownOnHit,  // 내가 공격해 맞힌 적은 그 적의 다음 행동이 끝날 때까지 명중 -value (모래 바람)
        AttackPerRowAlly,   // 같은 열 아군(자신 포함) 1명마다 공격 +value%, 방어 +rowDefensePercent% (인해전술)
        EvasionWhenLowHp,   // 내 HP가 maxValue% 아래면 회피 +value (줄행랑)
        EvasionIfFrontAlly, // 전열에 (다른) 아군이 살아 있으면 회피 +value (숨어 쏘기)
        ConsumeMark,        // 표식 걸린 적을 공격하면 위력 +value%, 그 표식은 풀림 (표식 터뜨리기)
        DamagePerBackClass, // 후열의 (allyClass) 아군(자신 포함) 1명마다 피해 +value% (최대 maxValue%) (궁수 무리)
        HealOnKill,         // 적을 쓰러뜨리면 자신 HP를 최대 HP의 value% 회복 (약탈)
        ReverseCover,       // 내가 공격받을 때 같은 열 (리더 아닌) 아군이 chance% 확률로 대신 맞음 (부하 방패)
        AttackUpOnAllyDeath,  // 아군이 쓰러질 때마다 공격 +value% (최대 maxValue%), 전투 끝까지 (분노)
        AttackUpWhenLowHp,    // 내 HP가 절반 이하면 공격 +value% (배수진)
        SpeedUpWhenMoraleAdvantage,   // (조조군, 사기 개편 뒤 다시 설계) 적이 쓰면: 우리 부대가 동요 이하일 때 속도 +value% (추격전)
        DefenseUpWhenMoraleAdvantage, // (조조군, 사기 개편 뒤 다시 설계) 적이 쓰면: 우리 부대가 동요 이하일 때 방어 +value% (정예의 긍지)
        MoraleDownOnHit,      // 내 공격이 맞으면 chance% 확률로 상대 사기 −1 (= 우리 쪽으로 1칸) (기세 꺾기)
        AttackPerMoraleLead,  // 우리 사기가 밀어붙인 칸 수 × value% 공격 (최대 maxValue%) (장료 적진 휘젓기)
        ExtraActionOnKillOrBreak, // 적을 쓰러뜨리거나 무너뜨리면 한 번 더 행동 (라운드당 1번) (장료 질풍 연격)
        ActWhileBroken,       // 무너져도 다음 행동이 취소되지 않음 (전투 중 한 번, 그 차례에 바로 일어남) (하후돈 불굴)
        SpeedUpAfterEvade,    // 회피하면 내 다음 행동이 끝날 때까지 속도 +value% (판순병 날랜 몸)
        DelayOnHit,           // 내가 공격해 맞힌 적을 chance% 확률로 지연 (그림자 사수 발 묶는 화살)
        RegenSelf,            // 라운드가 끝날 때 자신 HP를 최대 HP의 value% 회복 (산악 도끼병 산사람 체력)
        BreakSlotUp,          // 버팀칸 +value (산악 도끼병 버팀목)
        GateBreakHalf,        // 전열에 (다른) 아군이 살아 있으면 내가 받는 버팀칸 피해 절반 (황권 관문)
        DefenseUpOnHeal,      // 내가 회복시킨 아군은 그 아군의 다음 행동까지 방어 +value% (의무병 강화 붕대)
        RoundEndCleanse,      // 라운드가 끝날 때 chance% 확률로 아군 한 명의 디버프 value개 제거 (의무병 정화)
        EmergencyHeal,        // 아군 HP가 maxValue% 아래로 떨어지면 바로 내 최대 HP의 value% 회복 (전투당 1번) (의무병 긴급 구조)
        EvasionVsSlower,      // 나보다 속도가 낮은 적에게 공격받으면 회피 + (value) (그림자 사수 잔상)
        BindChanceUp,         // 내가 거는 묶임 확률 +value%p (그물 사냥꾼 촘촘한 그물)
        MoraleOnBoundDeath,   // 묶인 적이 쓰러지면 (누가 쓰러뜨려도) 우리 사기 +value (그물 사냥꾼 승전 신호, 한 번에 하나만)
        CritVsBound,          // 묶인 적을 공격하면 치명타 확률 +value%p (그물 사냥꾼 급소 겨누기)
        SpeedUpOnBind,        // 적이 묶이면 내 다음 행동이 끝날 때까지 속도 +value% (계양 기병 추격 본능)
        DamageCutFromBound,   // 묶인 적에게 받는 피해 −value% (계양 기병 기선 제압)
        HealOnBoundKill,      // 묶인 적을 쓰러뜨리면 자신 HP를 최대 HP의 value% 회복 (계양 기병 사냥의 성과)
        ExtraBreakOnHit,      // 내 공격이 맞으면 chance% 확률로 버팀칸 −value 더 (약점이 아니어도) (단창기병 빈틈 찌르기)
        DefenseDownOnBreakChip, // 내가 버팀칸을 깎은 적은 그 적의 행동 2번 동안 방어 -value% (단창기병 흔들기)
        DefensePerRowAlly,    // 같은 열의 다른 아군 1명마다 (병종 상관없이) 자신 방어 +value% (장착 아이템 대열 깃발)
        LastStandSelf,        // 전투마다 한 번, 쓰러질 피해를 받아도 HP 1로 버틴다 (장착 아이템 낙성의 인장)
        SureCritAfterEvade,   // 적의 공격을 회피하면 다음에 맞히는 공격은 반드시 치명타 (낭인 받아 흘리기)
    }

    /// <summary>리더 효과 종류.</summary>
    public enum LeaderEffectType
    {
        None,
        ClassDefenseUp,       // 부대의 (allyClass) 유닛 방어 +percent%
        ClassCritVsClass,     // fromRound~toRound 라운드 동안 (allyClass)가 (targetClass)를 공격하면 치명타 확률 +percent%p
        SmallSquadBoost,      // 출진 유닛이 maxUnits 이하면 부대 전원 HP·공격·방어·속도 +percent%
        ReserveHealAfterBattle, // 전투가 끝날 때마다 대기 유닛 HP를 최대 HP의 percent% 회복
        LargeSquadBoost,      // 출진 유닛이 minUnits 이상이면 부대 전원 공격·명중 +percent%
        GuardPoolCounter,     // 라운드 동안 아군이 가드로 막은 피해를 모아, 라운드 끝에 적 하나(전열 우선)에게 percent% 돌려줌 (방어 무시)
        MarkFocus,            // 표식 걸린 적은 아군에게 맞을 때마다 받는 피해 +percent% (최대 maxPercent%), 표식이 풀리면 처음부터 (몰매)
        MarkedCritForClass,   // 표식 걸린 적을 (allyClass) 아군이 공격하면 치명타 +percent%p (조홍 돌격 신호)
        BackArcherBreakRegen, // 라운드가 끝날 때 후열에 (allyClass) 아군이 살아 있으면 리더 버팀칸 +percent칸 (조인 방패 뒤의 화살)
        RoundMoraleDrain,     // 라운드가 시작될 때마다 상대 사기 −percent. 단점: 우리 편 (리더 아닌) 유닛이 쓰러지면 상대 사기 +1 더 (장료 공포의 돌격대)
        HalfHpBreakRefill,    // 리더 HP가 처음 절반 아래로 떨어지면 버팀칸 가득 (무너짐도 풀림) + 전투 끝까지 공격 +percent% (전투 중 한 번) (하후돈 눈알을 삼키다)
        BackArcherAccCrit,    // 후열의 (allyClass) 아군 명중 +percent, 치명 +maxPercent%p (장임)
        AttackByLeaderMissingHp, // 리더 HP가 낮을수록 부대 전원 공격 상승 (잃은 HP 비율 × percent%, 최대 percent%) (엄안 노장의 고집)
        LastStand,            // 아군이 쓰러질 때 percent% 확률로 HP 1로 버팀 (유닛마다 전투당 1번, 리더 자신 제외) (유순 낙성 농성)
        BoundDamageUp,        // 묶인 적은 우리 부대에게 받는 피해 +percent% (진응 사냥 대형)
        SquadAttackUp,        // 부대 전원 공격 +percent% (정예 탈영병)
        SquadAccCrit,         // 부대 전원 명중 +percent, 치명 +maxPercent%p (정예 척후병)
    }

    /// <summary>스킬 배율 표기: ±20 = 소, ±40 = 중, ±60 = 대.</summary>
    public static class SkillTier
    {
        /// <param name="percent">배율 (%). 100 = 기본</param>
        public static string Describe(int percent)
        {
            int d = percent - 100;
            if (d == 0) return "";
            string sign = d > 0 ? "+" : "-";
            int a = System.Math.Abs(d);
            if (d >= 100) return d >= 200 ? "+++++(최강)" : "++++(특대)"; // 기력을 쓰는 큰 기술 (12-27)
            string size = a >= 60 ? "대" : a >= 40 ? "중" : "소";
            int n = a >= 60 ? 3 : a >= 40 ? 2 : 1;
            return new string(sign[0], n) + $"({size})";
        }
    }

    /// <summary>회복량 3단계 (12-22, GDD 4.3.5): 쓰는 유닛 자신의 최대 HP 기준. 설명에는 숫자 대신 말로 보여준다.</summary>
    public static class HealTier
    {
        public const int Small = 20, Medium = 30, Large = 50;

        /// <summary>"약간 회복" · "회복" · "크게 회복"</summary>
        public static string Describe(int percent) =>
            percent <= Small ? "약간 회복" : percent < Large ? "회복" : "크게 회복";
    }

    public static class RowUtil
    {
        public static bool CanUse(RowRestriction restriction, Row row)
        {
            switch (restriction)
            {
                case RowRestriction.FrontOnly: return row == Row.Front;
                case RowRestriction.BackOnly:  return row == Row.Back;
                default:                       return true;
            }
        }

        public static string ToKorean(Row row) => row == Row.Front ? "전열" : "후열";
    }

    /// <summary>화면에 보여줄 한글 이름.</summary>
    public static class UnitTextUtil
    {
        public static string ToKorean(Faction f)
        {
            switch (f)
            {
                case Faction.Wei: return "위";
                case Faction.Wu:  return "오";
                case Faction.LiuZhang: return "유장";
                case Faction.Jingnan: return "형남";
                default:          return "촉";
            }
        }

        public static string ToKorean(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Spear: return "창";
                case WeaponType.Bow:   return "활";
                case WeaponType.Axe:   return "도끼";
                default:               return "검";
            }
        }

        /// <summary>무기 한 칸 색 글자 (검 · 창 · 도끼 · 활). 전투 화면 · 유닛 정보 공통.</summary>
        public static string WeaponChip(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Spear: return "<color=#6FD3FF>[창]</color>";
                case WeaponType.Axe:   return "<color=#FF9A4D>[도끼]</color>";
                case WeaponType.Bow:   return "<color=#8BE36B>[활]</color>";
                default:               return "<color=#E6E6E6>[검]</color>";
            }
        }

        /// <summary>유닛 정보의 약점 한 줄: "[도끼][활]  버팀칸 2" (약점이 없으면 "없음").</summary>
        public static string WeaknessLine(UnitData d)
        {
            if (d == null) return "-";
            string w = "";
            if (d.weaknesses != null) foreach (var x in d.weaknesses) w += WeaponChip(x);
            if (w == "") w = "없음";
            return $"{w}  <color=#BBBBBB>버팀칸 {BreakSlotsOf(d)}</color>";
        }

        private static int BreakSlotsOf(UnitData d) => d.breakSlots > 0 ? d.breakSlots : (d.isLeader ? 4 : 3);

        /// <summary>편성 화면의 약점 한 줄: "약점 도끼 활 · 버팀 ■■■" (12-27).</summary>
        public static string WeaknessShort(UnitData d)
        {
            if (d == null) return "";
            string w = "";
            if (d.weaknesses != null) foreach (var x in d.weaknesses) w += (w == "" ? "" : " ") + WeaponChip(x).Replace("[", "").Replace("]", "");
            return $"약점 {(w == "" ? "없음" : w)} · 버팀 <color=#FFD94D>{new string('■', BreakSlotsOf(d))}</color>";
        }

        /// <summary>
        /// 설명에서 효과만 한 줄로 (12-27, 편성의 한 줄 목록). 누구나 하는 말 ("적 하나를 공격한다.")과 공격 배율 · 괄호 도움말은 빼고, 전체는 마우스를 올리면 보인다.
        /// </summary>
        public static string OneLine(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return "";
            const string plain = "적 하나를 공격한다.";
            var parts = new System.Collections.Generic.List<string>();
            foreach (var raw in desc.Split('\n'))
            {
                // 괄호로 덧붙인 말을 뺀다. "+(소)" 같은 배율 표시는 남긴다
                string l = System.Text.RegularExpressions.Regex.Replace(raw, @"\s*(?<![+\-−])\((?:[^()]|\([^()]*\))*\)", "").Trim();
                if (l == "" || l.StartsWith("공격 배율") || l.StartsWith("명중 배율") || l.StartsWith("단점:")) continue;
                parts.Add(l);
            }
            string s = string.Join(" ", parts);
            if (s.StartsWith(plain) && s.Length > plain.Length) s = s.Substring(plain.Length).Trim();
            return s.EndsWith(".") ? s.Substring(0, s.Length - 1) : s;
        }

        /// <summary>자동 모드 · 적이 이 기술을 쓸 때 노리는 대상 (스킬 설명 끝의 회색 한 줄).</summary>
        public static string AutoTargetHint(ActiveSkillData s)
        {
            if (s == null) return "";
            string t;
            if (s.targetsAlly) t = "HP가 낮거나 디버프에 걸린 아군";
            else if (s.hitsWholeRow) t = s.wholeRowBackFirst ? "적 후열 전원" : "적 전열 전원";
            else if (s.hitsLine) t = "가장 가까운 가로줄의 전열 + 후열";
            else switch (s.targetRule)
            {
                case TargetRule.HighestMaxHp:             t = "최대 HP가 가장 높은 적"; break;
                case TargetRule.StatusFirst:              t = "디버프 걸린 적 먼저, 없으면 전열"; break;
                case TargetRule.BackFirst:                t = "후열 적 (표식 걸린 적 먼저)"; break;
                case TargetRule.LowestHpFrontFirst:       t = "전열에서 HP가 가장 낮은 적"; break;
                case TargetRule.HighestEvasionFrontFirst: t = "전열에서 회피가 가장 높은 적"; break;
                case TargetRule.BrokenFirst:              t = "무너진 적 먼저, 없으면 전열"; break;
                case TargetRule.BoundFirst:               t = "묶인 적 먼저, 없으면 전열"; break;
                case TargetRule.AnyRow:                   t = "전열 · 후열 아무나"; break;
                case TargetRule.LowHpInfantryFirst:       t = "HP가 절반 아래인 보병 먼저, 없으면 전열"; break;
                default:                                  t = "전열 적 (표식 걸린 적 먼저)"; break;
            }
            return t;
        }

        /// <summary>편성 · 유닛 정보용 스킬 설명 (12-22부터 설명만).</summary>
        public static string SkillDescWithTarget(ActiveSkillData s) =>
            s == null ? null : s.description; // 12-22: 회색 '자동 대상' 줄은 뺌 (사용자)

        /// <summary>여러 클래스는 " · "로 이어서 보여준다 (예: 기병 · 궁병).</summary>
        public static string ToKorean(ClassType c)
        {
            var parts = new System.Collections.Generic.List<string>();
            if ((c & ClassType.Infantry) != 0) parts.Add("보병");
            if ((c & ClassType.Cavalry) != 0)  parts.Add("기병");
            if ((c & ClassType.Archer) != 0)   parts.Add("궁병");
            return parts.Count == 0 ? "-" : string.Join(" · ", parts);
        }
    }
}
