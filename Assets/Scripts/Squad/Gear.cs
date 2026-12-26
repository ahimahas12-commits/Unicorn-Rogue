using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>장착 아이템 등급: 일반 (흰색) · 고급 (보라) · 전설 (주황).</summary>
    public enum GearGrade { Common, Fine, Legend }

    /// <summary>장착 아이템 종류. 앞의 12가지는 등급이 셋이고, 뒤는 보스를 쓰러뜨려야 얻는 전설이다. 저장에는 이름으로 적는다.</summary>
    public enum GearKind
    {
        None,
        Shield, Armor, Whetstone, Boots, HawkFeather, StrawCloak, BeastFang, MedicinePouch, GrainSack, Hammer, RowBanner, LastStandCharm,
        // 보스 전용 전설
        BanditAxe, ChenYingHook, ZhangRenBow, YanYanHelm, HuangQuanGate, LiuXunSeal, CaoRenShield, CaoHongHorse, XiahouDunPatch, ZhangLiaoSaddle,
    }

    /// <summary>장착 아이템 하나 (GDD 12.19). 유닛마다 하나씩 낀다. 바뀌지 않는 값이라 같은 것을 여럿 가질 수 있다.</summary>
    public class GearItem
    {
        public readonly GearKind kind;
        public readonly GearGrade grade;

        public GearItem(GearKind kind, GearGrade grade)
        {
            this.kind = kind;
            this.grade = GearTable.IsBossGear(kind) ? GearGrade.Legend : grade;
        }

        public string Name => GearTable.Name(kind);
        public string Desc => GearTable.Desc(kind, grade);
        public string GradeName => GearTable.GradeName(grade);
        public Color Color => GearTable.GradeColor(grade);
        /// <summary>등급 색을 입힌 이름</summary>
        public string ColoredName => $"<color=#{ColorUtility.ToHtmlStringRGB(Color)}>{Name}</color>";
        public bool Same(GearItem o) => o != null && o.kind == kind && o.grade == grade;
    }

    /// <summary>
    /// 장착 아이템 표 (12-25, ★ 임시 수치): 이름 · 설명 · 효과. 단점은 없다.
    /// 효과는 패시브와 같은 부품 (PassiveSkillData)으로 만들어 유닛의 패시브 뒤에 붙인다 → 전투 규칙은 패시브와 같고, 무너지거나 묶이면 능력치가 아닌 효과는 쉰다.
    /// 고유 패시브와 같은 효과면 둘을 합친다 (Combine).
    /// </summary>
    public static class GearTable
    {
        /// <summary>등급이 셋인 보통 아이템 수 (GearKind 1번부터)</summary>
        public const int NormalKinds = 12;

        public static bool IsBossGear(GearKind k) => (int)k > NormalKinds;

        public static Color GradeColor(GearGrade g) =>
            g == GearGrade.Legend ? new Color(1f, 0.62f, 0.2f) : g == GearGrade.Fine ? new Color(0.78f, 0.55f, 1f) : new Color(0.92f, 0.92f, 0.92f);

        public static string GradeName(GearGrade g) => g == GearGrade.Legend ? "전설" : g == GearGrade.Fine ? "고급" : "일반";

        /// <summary>효과 수치: 일반 / 고급 / 전설 (보스 전용은 설명과 효과에 바로 적는다)</summary>
        private static int V(GearKind k, GearGrade g)
        {
            int P(int a, int b, int c) => g == GearGrade.Legend ? c : g == GearGrade.Fine ? b : a;
            switch (k)
            {
                case GearKind.Shield:
                case GearKind.Armor:
                case GearKind.Boots:          return P(10, 15, 25);
                case GearKind.Whetstone:
                case GearKind.HawkFeather:
                case GearKind.StrawCloak:     return P(8, 12, 20);
                case GearKind.BeastFang:      return P(5, 8, 15);
                case GearKind.MedicinePouch:  return P(3, 5, 8);
                case GearKind.GrainSack:      return P(5, 8, 12);
                case GearKind.Hammer:
                case GearKind.LastStandCharm: return P(15, 25, 40);
                case GearKind.RowBanner:      return P(4, 6, 10);
                default: return 0;
            }
        }

        public static string Name(GearKind k)
        {
            switch (k)
            {
                case GearKind.Shield:          return "방패";
                case GearKind.Armor:           return "갑옷";
                case GearKind.Whetstone:       return "숫돌";
                case GearKind.Boots:           return "가죽신";
                case GearKind.HawkFeather:     return "매의 깃";
                case GearKind.StrawCloak:      return "짚 망토";
                case GearKind.BeastFang:       return "맹수 이빨";
                case GearKind.MedicinePouch:   return "약주머니";
                case GearKind.GrainSack:       return "군량 자루";
                case GearKind.Hammer:          return "쇠망치";
                case GearKind.RowBanner:       return "대열 깃발";
                case GearKind.LastStandCharm:  return "배수진 부적";
                case GearKind.BanditAxe:       return "두목의 도끼";
                case GearKind.ChenYingHook:    return "진응의 비차";
                case GearKind.ZhangRenBow:     return "장임의 강궁";
                case GearKind.YanYanHelm:      return "엄안의 투구";
                case GearKind.HuangQuanGate:   return "관문 방책";
                case GearKind.LiuXunSeal:      return "낙성의 인장";
                case GearKind.CaoRenShield:    return "철벽 방패";
                case GearKind.CaoHongHorse:    return "조홍의 백마";
                case GearKind.XiahouDunPatch:  return "외눈 안대";
                case GearKind.ZhangLiaoSaddle: return "질풍 안장";
                default: return "";
            }
        }

        public static string Desc(GearKind k, GearGrade g)
        {
            int v = V(k, g);
            switch (k)
            {
                case GearKind.Shield:          return $"가드 확률 +{v}%p";
                case GearKind.Armor:           return $"방어 +{v}%";
                case GearKind.Whetstone:       return $"공격 +{v}%";
                case GearKind.Boots:           return $"속도 +{v}%";
                case GearKind.HawkFeather:     return $"명중 +{v}%";
                case GearKind.StrawCloak:      return $"회피 +{v}";
                case GearKind.BeastFang:       return $"치명 +{v}%p";
                case GearKind.MedicinePouch:   return $"라운드가 끝날 때 자신의 HP {v}% 회복";
                case GearKind.GrainSack:       return $"라운드가 끝날 때 가장 다친 아군을 자신 최대 HP의 {v}%만큼 회복";
                case GearKind.Hammer:          return $"맞힌 적의 버팀칸을 {v}% 확률로 1칸 더 깎음";
                case GearKind.RowBanner:       return $"같은 열의 다른 아군 1명마다 방어 +{v}%";
                case GearKind.LastStandCharm:  return $"HP가 절반 이하면 공격 +{v}%";
                case GearKind.BanditAxe:       return "적을 쓰러뜨리면 자신의 HP 15% 회복";
                case GearKind.ChenYingHook:    return "묶인 적을 칠 때 치명 +20%p. 보병에게 공격받으면 30% 확률로 반격";
                case GearKind.ZhangRenBow:     return "전열 아군이 적을 맞히면 30% 확률로 이어서 공격";
                case GearKind.YanYanHelm:      return "아군이 쓰러질 때마다 공격 +20% (최대 +60%)";
                case GearKind.HuangQuanGate:   return "전열에 다른 아군이 살아 있으면 버팀칸 피해 절반";
                case GearKind.LiuXunSeal:      return "전투마다 한 번, 쓰러질 공격을 HP 1로 버팀";
                case GearKind.CaoRenShield:    return "같은 열 아군이 공격받을 때 50% 확률로 대신 맞음 (받는 피해 절반)";
                case GearKind.CaoHongHorse:    return "부대의 다른 기병 1명마다 공격 +12%";
                case GearKind.XiahouDunPatch:  return "전투마다 한 번, 무너져도 바로 일어나 행동";
                case GearKind.ZhangLiaoSaddle: return "적을 쓰러뜨리거나 무너뜨리면 한 번 더 행동 (라운드마다 1번)";
                default: return "";
            }
        }

        /// <summary>보스 장수 (유닛 에셋 이름)를 쓰러뜨리면 얻는 전설. 없으면 None.</summary>
        public static GearKind BossGear(UnitData boss)
        {
            switch (boss != null ? boss.name : "")
            {
                case "Unit_BanditChief": return GearKind.BanditAxe;
                case "Unit_ChenYing":    return GearKind.ChenYingHook;
                case "Unit_ZhangRen":    return GearKind.ZhangRenBow;
                case "Unit_YanYan":      return GearKind.YanYanHelm;
                case "Unit_HuangQuan":   return GearKind.HuangQuanGate;
                case "Unit_LiuXun":      return GearKind.LiuXunSeal;
                case "Unit_CaoRen":      return GearKind.CaoRenShield;
                case "Unit_CaoHong":     return GearKind.CaoHongHorse;
                case "Unit_XiahouDun":   return GearKind.XiahouDunPatch;
                case "Unit_ZhangLiao":   return GearKind.ZhangLiaoSaddle;
                default: return GearKind.None;
            }
        }

        /// <summary>보통 아이템 하나를 무작위로. except = 이 종류는 빼고.</summary>
        public static GearItem Roll(GearGrade grade, System.Random rng, GearKind except = GearKind.None)
        {
            GearKind k;
            do k = (GearKind)rng.Next(1, NormalKinds + 1); while (k == except);
            return new GearItem(k, grade);
        }

        // ── 정예 적 ──

        /// <summary>이 레벨부터 정예 적의 아이템은 고급 (그전에는 일반, ★ 임시)</summary>
        public const int EliteFineLevel = 8;

        /// <summary>정예 적이 들고 나오는 아이템 (고유 패시브 1개 + 아이템 1개).</summary>
        public static GearItem RollElite(int level, System.Random rng) => Roll(level >= EliteFineLevel ? GearGrade.Fine : GearGrade.Common, rng);

        // ── 효과 ──

        private static readonly Dictionary<int, PassiveSkillData[]> parts = new Dictionary<int, PassiveSkillData[]>();
        private static readonly Dictionary<(PassiveSkillData, PassiveSkillData), PassiveSkillData> combined =
            new Dictionary<(PassiveSkillData, PassiveSkillData), PassiveSkillData>();

        /// <summary>이 아이템의 효과 부품 (한 번 만든 것을 계속 쓴다).</summary>
        public static PassiveSkillData[] Parts(GearItem g)
        {
            if (g == null || g.kind == GearKind.None) return new PassiveSkillData[0];
            int key = (int)g.kind * 10 + (int)g.grade;
            if (parts.TryGetValue(key, out var made) && System.Array.TrueForAll(made, p => p != null)) return made;
            made = Make(g);
            parts[key] = made;
            return made;
        }

        private static PassiveSkillData[] Make(GearItem g)
        {
            int v = V(g.kind, g.grade);
            PassiveSkillData P(PassiveEffect effect, PassiveTrigger trigger = PassiveTrigger.Always)
            {
                var p = ScriptableObject.CreateInstance<PassiveSkillData>();
                p.name = "Gear_" + g.kind;
                p.skillName = g.Name;
                p.description = g.Desc;
                p.effect = effect;
                p.trigger = trigger;
                p.chance = 100;
                return p;
            }
            var a = P(PassiveEffect.StatOnly);
            switch (g.kind)
            {
                case GearKind.Shield:      a.gearGuardChance = v; break;
                case GearKind.Armor:       a.selfDefensePercent = v; break;
                case GearKind.Whetstone:   a.selfAttackPercent = v; break;
                case GearKind.Boots:       a.selfSpeedPercent = v; break;
                case GearKind.HawkFeather: a.selfAccuracyPercent = v; break;
                case GearKind.StrawCloak:  a.selfEvasionFlat = v; break;
                case GearKind.BeastFang:   a.selfCritFlat = v; break;
                case GearKind.MedicinePouch: a.effect = PassiveEffect.RegenSelf; a.trigger = PassiveTrigger.RoundEnd; a.value = v; break;
                case GearKind.GrainSack:     a.effect = PassiveEffect.HealLowestAlly; a.trigger = PassiveTrigger.RoundEnd; a.value = v; break;
                case GearKind.Hammer:        a.effect = PassiveEffect.ExtraBreakOnHit; a.chance = v; a.value = 1; break;
                case GearKind.RowBanner:     a.effect = PassiveEffect.DefensePerRowAlly; a.value = v; break;
                case GearKind.LastStandCharm: a.effect = PassiveEffect.AttackUpWhenLowHp; a.value = v; break;
                case GearKind.BanditAxe:     a.effect = PassiveEffect.HealOnKill; a.value = 15; break;
                case GearKind.ChenYingHook:
                    a.effect = PassiveEffect.CritVsBound;
                    a.value = 20;
                    var c = P(PassiveEffect.Counter, PassiveTrigger.SelfAttackedByClass);
                    c.targetClass = ClassType.Infantry;
                    c.chance = 30;
                    c.counterPower = 70;
                    return new[] { a, c };
                case GearKind.ZhangRenBow:   a.effect = PassiveEffect.Counter; a.trigger = PassiveTrigger.FrontAllyHit; a.chance = 30; a.counterPower = 70; break;
                case GearKind.YanYanHelm:    a.effect = PassiveEffect.AttackUpOnAllyDeath; a.value = 20; a.maxValue = 60; break;
                case GearKind.HuangQuanGate: a.effect = PassiveEffect.GateBreakHalf; break;
                case GearKind.LiuXunSeal:    a.effect = PassiveEffect.LastStandSelf; break;
                case GearKind.CaoRenShield:  a.effect = PassiveEffect.Cover; a.trigger = PassiveTrigger.SameRowAllyAttacked; a.chance = 50; a.guardReduction = 50; break;
                case GearKind.CaoHongHorse:  a.effect = PassiveEffect.AttackPerAlly; a.trigger = PassiveTrigger.SelfAttacking; a.allyClass = ClassType.Cavalry; a.value = 12; break;
                case GearKind.XiahouDunPatch:  a.effect = PassiveEffect.ActWhileBroken; break;
                case GearKind.ZhangLiaoSaddle: a.effect = PassiveEffect.ExtraActionOnKillOrBreak; break;
            }
            return new[] { a };
        }

        /// <summary>
        /// 유닛의 패시브 목록에 아이템 효과를 붙인다. 같은 효과가 이미 있으면 (단창기병 '빈틈 찌르기' + 쇠망치) 하나로 합친다:
        /// 전투는 효과마다 첫 패시브 하나만 보기 때문이다.
        /// </summary>
        public static void AddTo(List<PassiveSkillData> list, GearItem gear)
        {
            foreach (var p in Parts(gear))
            {
                int i = Merges(p) ? list.FindIndex(q => q != null && SameEffect(q, p)) : -1;
                if (i >= 0) list[i] = Combine(list[i], p);
                else list.Add(p);
            }
        }

        /// <summary>합쳐야 하는 효과인가 (능력치 · 라운드 끝 아군 회복은 전투가 여러 개를 모두 센다).</summary>
        private static bool Merges(PassiveSkillData p) => p.effect != PassiveEffect.StatOnly && p.effect != PassiveEffect.HealLowestAlly;

        private static bool SameEffect(PassiveSkillData a, PassiveSkillData b)
        {
            if (a.effect != b.effect || a.usableRow != b.usableRow) return false;
            if (a.effect == PassiveEffect.Counter) return a.trigger == b.trigger && (a.trigger != PassiveTrigger.SelfAttackedByClass || a.targetClass == b.targetClass);
            if (a.effect == PassiveEffect.Cover) return a.trigger == b.trigger;
            if (a.effect == PassiveEffect.AttackPerAlly) return a.allyClass == b.allyClass;
            return true;
        }

        private static PassiveSkillData Combine(PassiveSkillData own, PassiveSkillData gear)
        {
            if (combined.TryGetValue((own, gear), out var c) && c != null) return c;
            c = Object.Instantiate(own);
            c.name = own.name;
            bool rolls = own.chance < 100 && gear.chance < 100;
            c.chance = rolls ? Mathf.Min(100, own.chance + gear.chance) : 100;
            // 확률로 발동하는 효과는 확률만, 늘 켜진 효과는 크기를 더한다
            if (!rolls)
            {
                c.value = own.value + gear.value;
                if (own.maxValue > 0 && gear.maxValue > 0) c.maxValue = own.maxValue + gear.maxValue;
            }
            combined[(own, gear)] = c;
            return c;
        }
    }
}
