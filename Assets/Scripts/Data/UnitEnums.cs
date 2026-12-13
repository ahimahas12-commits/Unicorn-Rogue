using System;

namespace UnicornRogue
{
    /// <summary>세력. 유닛 목록을 세력별로 묶을 때 쓴다.</summary>
    public enum Faction
    {
        Shu, // 촉
        Wei, // 위
        Wu,  // 오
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
    }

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
        HealLowestAlly,   // HP 비율이 가장 낮은 아군 회복 (최대 HP의 value%)
        AttackUpWhenHit,  // 공격받을 때마다 공격 +value% (최대 maxValue%), 자신이 다음에 공격하고 나면 원래대로
    }

    /// <summary>리더 효과 종류.</summary>
    public enum LeaderEffectType
    {
        None,
        ClassDefenseUp,       // 부대의 (allyClass) 유닛 방어 +percent%
        ClassCritVsClass,     // fromRound~toRound 라운드 동안 (allyClass)가 (targetClass)를 공격하면 치명타 확률 percent%
        SmallSquadBoost,      // 출진 유닛이 maxUnits 이하면 부대 전원 HP·공격·방어·속도 +percent%
        ReserveHealAfterBattle, // 전투가 끝날 때마다 대기 유닛 HP를 최대 HP의 percent% 회복
        LargeSquadBoost,      // 출진 유닛이 minUnits 이상이면 부대 전원 공격·명중 +percent%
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
            string size = a >= 60 ? "대" : a >= 40 ? "중" : "소";
            int n = a >= 60 ? 3 : a >= 40 ? 2 : 1;
            return new string(sign[0], n) + $"({size})";
        }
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
