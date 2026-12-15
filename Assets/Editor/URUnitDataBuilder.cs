using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnicornRogue;

/// <summary>
/// [Tools > Unicorn Rogue > 1. 유닛 데이터 만들기]
///
///   · Assets/Art/Units/ 의 가로 띠 이미지(프레임 = 세로 크기 정사각형)를 도트용으로 설정하고 프레임별로 자른다.
///   · Assets/Data/Skills, Leaders, Units 에 유닛 9종(촉 5 · 위 4)과 스킬 · 리더 효과를 만든다.
///   · 이미 있는 파일은 DataVersion보다 낮은 버전일 때만 새 수치로 덮어쓴다.
///     그 뒤 인스펙터에서 고친 수치는 보존된다. 다시 만들고 싶으면 파일을 지우고 실행.
/// </summary>
public static class URUnitDataBuilder
{
    public const string ArtDir   = "Assets/Art/Units";
    public const string SkillDir = "Assets/Data/Skills";
    public const string UnitDir  = "Assets/Data/Units";
    public const string LeaderDir = "Assets/Data/Leaders";
    public const int PixelsPerUnit = 16;

    /// <summary>이 숫자보다 낮은 버전으로 만들어진 데이터는 새 수치로 덮어쓴다. 수치를 크게 바꿀 때만 올린다.</summary>
    public const int DataVersion = 11;

    [MenuItem("Tools/Unicorn Rogue/1. 유닛 데이터 만들기", priority = 2)]
    public static void Build()
    {
        URBuildUtil.EnsureFolder(ArtDir);
        URBuildUtil.EnsureFolder(SkillDir);
        URBuildUtil.EnsureFolder(UnitDir);
        URBuildUtil.EnsureFolder(LeaderDir);

        foreach (var path in Directory.GetFiles(ArtDir, "*.png", SearchOption.AllDirectories))
            SliceStrip(path.Replace('\\', '/'));
        AssetDatabase.Refresh();

        // ───────── 촉 (플레이어) — 기본 유닛 ─────────
        // 경보병 (주 컨셉 가드, 다른 컨셉과 걸치는 스킬: 방패 치기 = 스턴, 빈틈 찌르기 = 관통, 대열 유지 = 인원수, 버티기 = 회복)
        var liStrike = Active("Active_LightInfantry_Strike", "지연 베기", "적 하나를 공격한다. (전열 우선) 이번 라운드에 이미 움직인 적이면 공격 배율 +(소).", s =>
        { s.powerVsActedBonus = 20; });
        var liBash = Active("Active_LightInfantry_ShieldBash", "방패 치기", "적 하나를 공격한다. (전열 우선) 25% 확률로 기절시킨다. (기절 = 다음 행동 1번을 건너뜀)\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.physicalPower = 60; s.stunChance = 25; });
        var liPierce = Active("Active_LightInfantry_Pierce", "빈틈 찌르기", "적 하나를 공격한다. (전열 우선) 적 방어를 50% 무시하고, 가드당하지 않는다.", s =>
        { s.defenseIgnorePercent = 50; s.unguardable = true; });
        var liGuard = Passive("Passive_LightInfantry_Guard", "방패 막기", "적의 공격을 30% 확률로 가드한다. (받는 피해 50% 감소)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfSpeedPercent = -10; });
        var liRank = Passive("Passive_LightInfantry_Ranks", "대열 유지", "같은 열의 보병 계열 1명마다 (자신 포함) 자신 방어 +10%. (최대 +30%, 항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefensePerRowClass; p.allyClass = ClassType.Infantry; p.value = 10; p.maxValue = 30; p.selfAccuracyPercent = -10; });
        var liEndure = Passive("Passive_LightInfantry_Endure", "버티기", "가드에 성공하면 자신 HP를 최대 HP의 10% 회복한다. (항상 적용)\n단점: 자신 공격 -20%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.HealOnGuard; p.value = 10; p.selfAttackPercent = -20; });
        // 황건적 (주 컨셉 인원수, 연계: 표식 · 회피(모래) · 디버프 연장)
        var ytStrike = Active("Active_YellowTurban_Strike", "몰려 베기", "적 하나를 공격한다. (전열 우선) 이번 라운드에 이미 공격받은 적이면 공격 배율 +(소).", s =>
        { s.powerVsAttackedBonus = 20; });
        var ytSand = Active("Active_YellowTurban_Sand", "모래 뿌리기", "적 하나를 공격한다. (전열 우선) 맞은 적은 다음 행동이 끝날 때까지 명중 -20.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.accuracyDownOnHit = 20; });
        var ytCling = Active("Active_YellowTurban_Cling", "물고 늘어지기", "적 하나를 공격한다. (전열 우선) 맞힌 적에게 걸린 디버프(기절 · 도발 · 표식 · 명중↓ · 방어↓ · 속도↓)마다 40% 확률로 지속이 행동 1번 늘어난다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.extendDebuffChance = 40; });
        var ytSandWind = Passive("Passive_YellowTurban_SandWind", "모래 바람", "내가 공격해 맞힌 적은 그 적의 다음 행동이 끝날 때까지 명중 -10. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AccuracyDownOnHit; p.value = 10; p.selfAttackPercent = -10; });
        var ytHorde = Passive("Passive_YellowTurban_Horde", "인해전술", "같은 열의 아군 1명마다 (자신 포함) 공격 +8%. (항상 적용)\n단점: 같은 열의 아군 1명마다 자신 방어 -4%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackPerRowAlly; p.value = 8; p.rowDefensePercent = -4; });
        var ytFlee = Passive("Passive_YellowTurban_Flee", "줄행랑", "내 HP가 30% 아래면 회피 +30. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionWhenLowHp; p.value = 30; p.maxValue = 30; p.selfAccuracyPercent = -10; });

        // 단창기병 (주 컨셉 속도, 연계: 흔들기 = 느린 경보병 · 장궁병이 이어 치기)
        var spFirst = Active("Active_Spear_FirstThrust", "선수 찌르기", "적 하나를 공격한다. (전열 우선) 이번 라운드에 아직 움직이지 않은 적이면 공격 배율 +(소).", s =>
        { s.powerVsNotActedBonus = 20; });
        var spThrust = Active("Active_Scout_Raid", "연속 찌르기", "적 하나를 공격한다. 대상이 보병 계열이면 50% 확률로 한 번 더 공격한다.", s =>
        { s.vsClass = ClassType.Infantry; s.vsClassExtraHitChance = 50; });
        var spLance = Active("Active_Spear_LanceCharge", "관통 돌격", "한 가로줄의 전열과 후열 적을 한 번에 공격한다. (내 줄 먼저, 적이 없으면 가까운 줄)\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.hitsLine = true; s.physicalPower = 80; });
        var spShake = Passive("Passive_Spear_Shake", "흔들기", "내가 공격해 맞힌 적은 그 적의 다음 행동이 끝날 때까지 방어 -20%. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefenseDownOnHit; p.value = 20; p.selfAccuracyPercent = -10; });
        var spMobility = Passive("Passive_Spear_Mobility", "기동력", "자신 속도 +20%. (항상 적용)\n단점: 자신 방어 -15%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 20; p.selfDefensePercent = -15; });
        var spHitRun = Passive("Passive_Spear_HitAndRun", "치고 빠지기", "공격한 뒤 내 다음 행동이 끝날 때까지 회피 +20. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionUpAfterAttack; p.value = 20; p.selfAttackPercent = -10; });

        // 장궁병 (주 컨셉 가드 후열 + 회복, 연계: 약점 사격 = 기절 · 도발)
        var lbShot = Active("Active_ShortBow_BackShot", "후열 저격", "적 후열을 노려 공격한다. 치명타 확률 +15%\n명중 배율 " + SkillTier.Describe(120), s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BackFirst; s.accuracyMultiplier = 120; s.critBonus = 15; });
        var lbWeak = Active("Active_LongBow_WeakSpot", "약점 사격", "기절하거나 도발에 걸린 적을 먼저 노린다. (없으면 전열 우선) 그 적이면 공격 배율 " + SkillTier.Describe(140) + ".", s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.StatusFirst; s.powerVsStatusBonus = 40; });
        var lbRain = Active("Active_LongBow_ArrowRain", "화살비", "적 후열 전원을 공격한다. 맞은 적은 다음 행동이 끝날 때까지 명중 -20.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 60; s.accuracyDownOnHit = 20; });
        var lbSupply = Passive("Passive_ShortBow_Supply", "군수 보급", "라운드가 끝날 때 HP 비율이 가장 낮은 아군의 HP를 최대 HP의 20% 회복한다.\n단점: 자신 공격 -30%", p =>
        { p.trigger = PassiveTrigger.RoundEnd; p.chance = 100; p.effect = PassiveEffect.HealLowestAlly; p.value = 20; p.selfAttackPercent = -30; });
        var lbGuardCounter = Passive("Passive_LongBow_GuardCounter", "방패 뒤 사격", "전열 아군이 가드에 성공하면 공격한 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(80) + "\n단점: 자신 속도 -20%", p =>
        { p.trigger = PassiveTrigger.FrontAllyGuarded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.selfSpeedPercent = -20; });
        var lbCover = Passive("Passive_ShortBow_CoverFire", "엄호 사격", "전열 아군이 공격받으면 30% 확률로 그 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(80) + "\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.FrontAllyAttacked; p.chance = 30; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.selfAccuracyPercent = -10; });

        // ───────── 촉 리더 ─────────
        var zyLeader = Leader("Leader_ZhaoYun", "소수정예", "출진 유닛이 3명 이하면 부대 전원의 HP · 공격 · 방어 · 행동속도 +100%.", e =>
        { e.type = LeaderEffectType.SmallSquadBoost; e.maxUnits = 3; e.percent = 100; });
        var zyCharge = Active("Active_ZhaoYun_Charge", "단기 돌파", "최대 HP가 가장 높은 적 하나를 공격한다. (전열 · 후열 상관없이)", s =>
        { s.targetRule = TargetRule.HighestMaxHp; });
        var zyValor = Passive("Passive_ZhaoYun_Valor", "담력", "공격할 때 적의 남은 HP가 많을수록 위력이 오른다.\n(HP 가득 = 위력 +60%, 절반 = +30%)", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.PowerByTargetHp; p.value = 60; });

        var mzLeader = Leader("Leader_MiZhu", "후방 보급", "전투가 끝날 때마다 대기 유닛의 HP를 최대 HP의 20% 회복한다.", e =>
        { e.type = LeaderEffectType.ReserveHealAfterBattle; e.percent = 20; });
        var mzShot = Active("Active_MiZhu_Shot", "견제 사격", "적 하나를 공격한다. 대상이 기병 계열이면 피해 2배.", s =>
        { s.usableRow = RowRestriction.BackOnly; s.vsClass = ClassType.Cavalry; s.vsClassDamageMultiplier = 2f; });
        var mzAid = Passive("Passive_MiZhu_Aid", "군수 보급", "라운드가 끝날 때 HP 비율이 가장 낮은 아군의 HP를 최대 HP의 20% 회복한다.", p =>
        { p.trigger = PassiveTrigger.RoundEnd; p.chance = 100; p.effect = PassiveEffect.HealLowestAlly; p.value = 20; });

        // ───────── 위 (조조군) ─────────
        var qzCleave = Active("Active_Qingzhou_Cleave", "내려찍기", "적 하나를 큰 칼로 힘껏 내려찍는다.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(120), s =>
        { s.physicalPower = 120; s.accuracyMultiplier = 80; });
        var qzBreak = Passive("Passive_Qingzhou_GuardBreak", "방패 부수기", "적이 가드해도 피해가 줄지 않는다. (항상 적용)", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.GuardPierce; });

        var puCharge = Active("Active_Pursuit_Charge", "추격 돌격", "적 하나를 공격한다. 선공이면 공격 배율 " + SkillTier.Describe(120) + " · 명중 배율 " + SkillTier.Describe(120), s =>
        { s.usableRow = RowRestriction.FrontOnly; s.firstStrikePowerBonus = 20; s.firstStrikeAccuracyBonus = 20; });
        var puSwift = Passive("Passive_Pursuit_Swift", "질풍", "행동속도 +10%. (항상 적용)", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.SpeedUp; p.value = 10; });
        var puHunt = Passive("Passive_Scout_InfantryHunter", "보병 사냥", "보병 계열을 공격할 때 피해 2배.", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.DamageMultiplier; p.targetClass = ClassType.Infantry; p.damageMultiplier = 2f; });

        var crLeader = Leader("Leader_CaoRen", "철벽 방진", "부대의 보병 계열 유닛 방어 +40%.", e =>
        { e.type = LeaderEffectType.ClassDefenseUp; e.allyClass = ClassType.Infantry; e.percent = 40; });
        // 은신처 척후병 (주 컨셉 표식, 연계: 속도 카운터 · 인원수(숨어 쏘기) · 궁병 무리)
        var hsShot = Active("Active_HideoutScout_Shot", "표식 사격", "적 하나를 공격한다. (후열 우선) 맞은 적에게 80% 확률로 표식을 건다.\n(표식 = 그 적의 다음 행동이 끝날 때까지, 그 적을 공격하는 쪽 명중률 +20%p · 받는 피해 +10%)\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BackFirst; s.physicalPower = 80; s.markChance = 80; });
        var hsAnkle = Active("Active_HideoutScout_Ankle", "발목 사격", "적 하나를 공격한다. (전열 우선) 맞은 적은 다음 행동이 끝날 때까지 속도 -30%.", s =>
        { s.usableRow = RowRestriction.BackOnly; s.speedDownOnHit = 30; });
        var hsSmoke = Active("Active_HideoutScout_Smoke", "연막 뿌리기", "적 전열 전원을 공격한다. 맞은 적마다 50% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 40; s.markChance = 50; });
        var hsHide = Passive("Passive_HideoutScout_Hide", "숨어 쏘기", "전열에 아군이 한 명이라도 살아 있으면 회피 +15. (항상 적용)", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionIfFrontAlly; p.value = 15; });
        var hsPop = Passive("Passive_HideoutScout_Pop", "표식 터뜨리기", "표식 걸린 적을 공격하면 위력 +40%. 대신 그 표식은 풀린다. (항상 적용)\n단점: 자신 방어 -15%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.ConsumeMark; p.value = 40; p.selfDefensePercent = -15; });
        var hsPack = Passive("Passive_HideoutScout_Pack", "궁수 무리", "후열의 궁병 계열 아군 1명마다 (자신 포함) 내 피해 +10%. (최대 +30%, 항상 적용)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DamagePerBackClass; p.allyClass = ClassType.Archer; p.value = 10; p.maxValue = 30; p.selfSpeedPercent = -10; });
        // 곽준 (가드 컨셉 리더): 막아서 모으고, 모은 걸 돌려준다
        var gjLeader = Leader("Leader_GuoJun", "농성 반격", "라운드 동안 아군이 가드로 막아낸 피해를 모아, 라운드가 끝날 때 적 하나(전열 우선)에게 그대로 돌려준다. (방어 무시)", e =>
        { e.type = LeaderEffectType.GuardPoolCounter; e.percent = 100; });
        var gjTaunt = Active("Active_GuoJun_Taunt", "도발", "전열 적 하나를 공격한다. 맞은 적은 80% 확률로 도발당해, 다음 행동 1번은 곽준만 공격한다.", s =>
        { s.taunt = true; s.tauntChance = 80; });
        var gjRiposte = Active("Active_GuoJun_Riposte", "가맹관 역습", "적 하나를 공격한다. (전열 우선) 이번 전투에서 아군이 가드한 횟수 1번마다 위력 +10% (최대 +100%).", s =>
        { s.powerPerTeamGuard = 10; s.powerPerTeamGuardMax = 100; });
        var gjShout = Active("Active_GuoJun_Shout", "관문 함성", "전열 적 전원을 공격하고, 맞은 적은 각각 80% 확률로 도발당해, 다음 행동 1번은 곽준만 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.taunt = true; s.tauntChance = 80; s.physicalPower = 60; });
        var gjShield = Passive("Passive_GuoJun_Shield", "굳건한 방패", "적의 공격을 40% 확률로 가드한다. (받는 피해 50% 감소)\n단점: 자신 공격 -15%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 40; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfAttackPercent = -15; });
        var gjCommand = Passive("Passive_GuoJun_Command", "수성 지휘", "같은 열 아군의 가드 확률 +15%. (항상 적용)\n단점: 자신 가드 확률 -20%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.GuardChanceAura; p.value = 15; p.selfGuardChance = -20; });
        var gjFortress = Passive("Passive_GuoJun_Fortress", "철옹성", "같은 열 아군이 공격받을 때 50% 확률로 대신 맞는다. (대신 맞은 공격도 가드할 수 있다)\n단점: 자신 방어 -20%", p =>
        { p.trigger = PassiveTrigger.SameRowAllyAttacked; p.chance = 50; p.effect = PassiveEffect.Cover; p.guardReduction = 0; p.selfDefensePercent = -20; });

        var rnInsight = Active("Active_Ronin_Insight", "간파", "회피가 가장 높은 적 하나를 공격한다. (전열 우선)\n명중 배율 " + SkillTier.Describe(140), s =>
        { s.targetRule = TargetRule.HighestEvasionFrontFirst; s.accuracyMultiplier = 140; });
        var rnParry = Passive("Passive_Ronin_Parry", "흘려 베기", "적의 공격을 회피하면 그 적에게 반격한다. (라운드당 횟수 제한 없음)\n공격 배율 " + SkillTier.Describe(80), p =>
        { p.trigger = PassiveTrigger.SelfEvaded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 80; });
        // 산적두목 (주 컨셉 인원수 + 표식, 연계: 처치 연쇄(내려찍기) · 회복(약탈) · 대신 맞기(부하 방패))
        var bcLeader = Leader("Leader_BanditChief", "몰매", "표식 걸린 적은 아군에게 맞을 때마다 받는 피해가 +10%씩 쌓인다. (최대 +50%, 표식 자체의 +10%와 따로) 표식이 풀리면 처음부터 다시 쌓인다.", e =>
        { e.type = LeaderEffectType.MarkFocus; e.percent = 10; e.maxPercent = 50; });
        var bcHunt = Active("Active_BanditChief_Hunt", "사냥감 노리기", "남은 HP가 가장 낮은 적 하나를 공격한다. (전열 우선)\n공격 배율 " + SkillTier.Describe(120) + " · 명중 배율 " + SkillTier.Describe(80), s =>
        { s.targetRule = TargetRule.LowestHpFrontFirst; s.physicalPower = 120; s.accuracyMultiplier = 80; });
        var bcChop = Active("Active_BanditChief_Chop", "도끼 내려찍기", "적 하나를 공격한다. (전열 우선) 이 공격으로 적을 쓰러뜨리면 바로 한 번 더 행동한다.", s =>
        { s.extraActionOnKill = true; });
        var bcSpin = Active("Active_BanditChief_Spin", "도끼 회전", "적 전열 전원을 공격한다. 맞힌 적 1명마다 광폭처럼 공격 +10%가 쌓인다. (다음 공격 뒤 풀림)\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.hitsWholeRow = true; s.physicalPower = 40; s.attackUpPerTargetHit = 10; });
        var bcRage = Passive("Passive_BanditChief_Rage", "광폭", "공격받을 때마다 공격 +10% (최대 +50%). 자신이 다음에 공격하고 나면 원래대로 돌아온다. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenHit; p.value = 10; p.maxValue = 50; p.selfDefensePercent = -10; });
        var bcLoot = Passive("Passive_BanditChief_Loot", "약탈", "적을 쓰러뜨리면 자신 HP를 최대 HP의 15% 회복한다. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.HealOnKill; p.value = 15; p.selfAccuracyPercent = -10; });
        var bcMinion = Passive("Passive_BanditChief_Minion", "부하 방패", "내가 공격받을 때 30% 확률로 같은 열의 부하(리더 아닌 아군)가 대신 맞는다.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.ReverseCover; p.selfSpeedPercent = -10; });
        var crStrike = Active("Active_CaoRen_Strike", "수성 일격", "적 하나를 공격한다. 이 공격으로 적을 쓰러뜨리면 자신의 최대 HP의 10%를 회복한다.", s =>
        { s.healOnKillPercent = 10; });
        var crCover = Passive("Passive_CaoRen_Cover", "철벽 수호", "같은 열의 아군이 공격받을 때 50% 확률로 대신 맞는다. (받는 피해 50% 감소)", p =>
        { p.trigger = PassiveTrigger.SameRowAllyAttacked; p.chance = 50; p.effect = PassiveEffect.Cover; p.guardReduction = 50; });

        var chLeader = Leader("Leader_CaoHong", "기병 돌파", "1~3 라운드 동안 부대의 기병 계열이 보병 계열을 공격하면 반드시 치명타.", e =>
        { e.type = LeaderEffectType.ClassCritVsClass; e.allyClass = ClassType.Cavalry; e.targetClass = ClassType.Infantry; e.fromRound = 1; e.toRound = 3; e.percent = 100; });
        var chTwin = Active("Active_CaoHong_Twin", "쌍창", "적 하나를 두 번 공격한다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.hitCount = 2; s.physicalPower = 80; });
        var chCav = Passive("Passive_CaoHong_Cavalry", "기마 군단", "공격할 때 부대의 다른 기병 1기당 공격 +20%. (최대 5기, +100%)", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.AttackPerAlly; p.allyClass = ClassType.Cavalry; p.value = 20; });

        // ───────── 유닛 ─────────
        // 능력치 순서: HP, 공격, 방어, 명중, 회피, 치명, 속도
        Unit("Unit_LightInfantry", "경보병", Faction.Shu, 2, ClassType.Infantry, WeaponType.Sword, St(110, 42, 18, 120, 25, 5, 10),
            new[] { liStrike, liBash, liPierce }, new[] { liGuard, liRank, liEndure }, "Soldier",
            "방패와 검을 든 가장 기본적인 보병. HP와 방어가 조금 높아 전열에서 버티는 역할을 맡는다. 적의 공격을 방패로 막아내는 기술이 많다.");
        Unit("Unit_ScoutCavalry", "단창기병", Faction.Shu, 3, ClassType.Cavalry, WeaponType.Spear, St(85, 46, 10, 117, 30, 5, 18),
            new[] { spFirst, spThrust, spLance }, new[] { spShake, spMobility, spHitRun }, "Lancer",
            "가장 기본적인 기병. HP는 조금 낮지만 공격이 보병보다 높고 행동이 빠르다. 누구보다 먼저 달려들어 적을 흔들어 놓고, 긴 창으로 앞뒤 적을 한 번에 꿰뚫는다.");
        Unit("Unit_ShortBowman", "장궁병", Faction.Shu, 2, ClassType.Archer, WeaponType.Bow, St(65, 38, 6, 125, 25, 5, 14),
            new[] { lbShot, lbWeak, lbRain }, new[] { lbSupply, lbGuardCounter, lbCover }, "Archer",
            "가장 기본적인 궁병. 후열에서 적 후열을 노리고, 전열 아군이 공격받을 때마다 화살로 반격해 전열을 지켜준다. HP와 방어가 낮다.",
            defaultPassive: 1);
        Unit("Unit_ZhaoYun", "조운", Faction.Shu, 5, ClassType.Cavalry, WeaponType.Sword, St(130, 55, 16, 140, 40, 12, 22),
            new[] { zyCharge }, new[] { zyValor }, "Knight Templar",
            "장판에서 홀로 조조의 대군을 뚫고 아두를 구해낸 명장. 적은 인원으로 싸울수록 강해지며, 가장 강한 적을 골라 단숨에 베어 들어간다.",
            leader: zyLeader);
        Unit("Unit_MiZhu", "미축", Faction.Shu, 4, ClassType.Archer, WeaponType.Bow, St(90, 42, 8, 145, 28, 6, 15),
            new[] { mzShot }, new[] { mzAid }, "Wizard",
            "유비의 살림을 도맡은 재정가. 후열에서 활로 기병을 견제하면서 라운드마다 다친 아군을 치료하고, 전투 사이에는 대기 부대까지 돌본다.",
            leader: mzLeader);

        Unit("Unit_GuoJun", "곽준", Faction.Shu, 5, ClassType.Infantry, WeaponType.Spear, St(150, 46, 28, 140, 25, 6, 9),
            new[] { gjTaunt, gjRiposte, gjShout }, new[] { gjShield, gjCommand, gjFortress }, "Armored Orc",
            "유비가 촉으로 들어갈 때 가맹관을 수백 명으로 1년 가까이 지켜낸 장수. 적의 공격을 자신에게 끌어모아 막아내고, 막아낸 만큼 되돌려준다.",
            leader: gjLeader);
        Unit("Unit_Ronin", "낭인", Faction.Shu, 3, ClassType.Infantry, WeaponType.Sword, St(90, 44, 10, 130, 50, 20, 15),
            new[] { rnInsight }, new[] { rnParry }, "Werewolf",
            "주인 없이 떠도는 검객. 방어와 HP는 낮지만 눈이 매서워 날랜 적도 놓치지 않고, 상대의 칼을 흘려 피하며 되받아 벤다. 치명타가 높다.");

        Unit("Unit_Qingzhou", "청주병", Faction.Wei, 3, ClassType.Infantry, WeaponType.Sword, St(95, 54, 14, 105, 23, 10, 8),
            new[] { qzCleave }, new[] { qzBreak }, "Armored Axeman",
            "조조가 거둔 황건 출신 정예 보병. 큰 칼을 휘둘러 한 방 한 방이 강하고 방패로 막아도 소용없다. 다만 명중이 낮아 날랜 적은 놓치기 쉽고, 경보병보다 HP와 방어가 조금 낮다.",
            playable: false);
        Unit("Unit_PursuitCavalry", "추격기병", Faction.Wei, 3, ClassType.Cavalry, WeaponType.Spear, St(70, 38, 8, 115, 32, 5, 20),
            new[] { puCharge }, new[] { puSwift, puHunt }, "Orc rider",
            "조조군 기병대의 선봉. HP와 방어는 낮지만 행동이 매우 빨라 먼저 치고 들어가며, 보병에게 특히 강하다. 상대 전열에 기병이나 잘 막아내는 병사가 있으면 고전한다.",
            playable: false, defaultPassive: 1);
        Unit("Unit_CaoRen", "조인", Faction.Wei, 5, ClassType.Infantry, WeaponType.Sword, St(150, 46, 28, 140, 25, 6, 9),
            new[] { crStrike }, new[] { crCover }, "Knight",
            "조조의 사촌 동생. 검과 방패로 부대를 지키는 수비형 장수. 공격은 조금 낮지만 HP와 방어가 높고, 같은 열의 아군 대신 공격을 받아낸다.",
            leader: crLeader, playable: false);
        Unit("Unit_CaoHong", "조홍", Faction.Wei, 5, ClassType.Cavalry, WeaponType.Spear, St(120, 54, 14, 138, 35, 8, 21),
            new[] { chTwin }, new[] { chCav }, "Lancer",
            "조조의 사촌 동생. 부대에 기병이 많을수록 강해지는 기병 장수. 추격기병과 함께 전투 초반에 보병을 몰아쳐 빠르게 무너뜨린다.",
            leader: chLeader, playable: false);
        Unit("Unit_YellowTurban", "황건적", Faction.Wei, 2, ClassType.Infantry, WeaponType.Sword, St(100, 38, 16, 115, 24, 4, 9),
            new[] { ytStrike, ytSand, ytCling }, new[] { ytSandWind, ytHorde, ytFlee }, "Skeleton",
            "누런 두건을 두르고 들고일어난 농민 반란군의 잔당. 혼자서는 경보병보다 약하지만, 떼로 몰려 이미 얻어맞은 적이나 표식이 찍힌 적에게 달려든다. 모래를 뿌려 눈을 가리는 비겁한 수도 쓴다.");
        Unit("Unit_HideoutScout", "은신처 척후병", Faction.Wei, 3, ClassType.Archer, WeaponType.Bow, St(58, 34, 5, 117, 24, 4, 13),
            new[] { hsShot, hsAnkle, hsSmoke }, new[] { hsHide, hsPop, hsPack }, "Skeleton Archer",
            "산속 은신처를 지키며 길목을 살피는 도적 무리의 궁수. 적에게 표식을 찍어 동료들이 몰려들게 하고, 발목을 쏘아 빠른 적을 늦춘다. 부하들 뒤에 숨어 쏘는 초반 잡병.");
        Unit("Unit_BanditChief", "산적두목", Faction.Wei, 5, ClassType.Infantry, WeaponType.Axe, St(140, 56, 22, 125, 23, 8, 11),
            new[] { bcHunt, bcChop, bcSpin }, new[] { bcRage, bcLoot, bcMinion }, "Werebear",
            "황건 잔당을 끌어모아 산채를 차린 우두머리. 부하들이 표식을 찍은 적을 다 같이 두들겨 패게 만들고, 큰 도끼로 약해진 적부터 내려찍는다. 맞을수록 사나워진다.",
            leader: bcLeader);

        AssetDatabase.SaveAssets();
        Debug.Log("[URUnitDataBuilder] 유닛 데이터 준비 완료 (Assets/Data). 다음: 4. 웨이브 데이터 만들기");
    }

    private static UnitStats St(int hp, int atk, int def, int acc, int eva, int crit, int spd) =>
        new UnitStats { hp = hp, attack = atk, defense = def, accuracy = acc, evasion = eva, critRate = crit, speed = spd };

    // ─────────────────────────────────────────────────────────────
    // 생성 · 갱신 (DataVersion보다 낮은 것만 덮어쓴다 → 그 뒤 인스펙터에서 고친 수치는 보존)
    // ─────────────────────────────────────────────────────────────

    private static T LoadOrCreate<T>(string path, out bool update) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            update = true;
            return a;
        }
        int v = a is UnitData u ? u.builderVersion
              : a is ActiveSkillData s ? s.builderVersion
              : a is PassiveSkillData p ? p.builderVersion
              : a is LeaderEffectData l ? l.builderVersion : 0;
        update = v < DataVersion;
        return a;
    }

    private static ActiveSkillData Active(string file, string name, string desc, System.Action<ActiveSkillData> setup)
    {
        var s = LoadOrCreate<ActiveSkillData>($"{SkillDir}/{file}.asset", out bool update);
        if (!update) return s;
        s.skillName = name;
        s.description = desc;
        s.usableRow = RowRestriction.Any;
        s.targetRule = TargetRule.FrontFirst;
        s.physicalPower = 100;
        s.accuracyMultiplier = 100;
        s.hitCount = 1;
        s.firstStrikePowerBonus = 0;
        s.firstStrikeAccuracyBonus = 0;
        s.vsClass = ClassType.None;
        s.vsClassDamageMultiplier = 1f;
        s.vsClassExtraHitChance = 0;
        s.healOnKillPercent = 0;
        s.taunt = false;
        s.hitsWholeRow = false;
        s.powerPerTeamGuard = 0;
        s.powerPerTeamGuardMax = 0;
        s.tauntChance = 100;
        s.stunChance = 0;
        s.powerVsActedBonus = 0;
        s.defenseIgnorePercent = 0;
        s.unguardable = false;
        s.wholeRowBackFirst = false;
        s.hitsLine = false;
        s.powerVsNotActedBonus = 0;
        s.critBonus = 0;
        s.powerVsStatusBonus = 0;
        s.accuracyDownOnHit = 0;
        s.markChance = 0;
        s.powerVsAttackedBonus = 0;
        s.extendDebuffChance = 0;
        s.speedDownOnHit = 0;
        s.extraActionOnKill = false;
        s.attackUpPerTargetHit = 0;
        setup(s);
        s.builderVersion = DataVersion;
        EditorUtility.SetDirty(s);
        return s;
    }

    private static PassiveSkillData Passive(string file, string name, string desc, System.Action<PassiveSkillData> setup)
    {
        var s = LoadOrCreate<PassiveSkillData>($"{SkillDir}/{file}.asset", out bool update);
        if (!update) return s;
        s.skillName = name;
        s.description = desc;
        s.usableRow = RowRestriction.Any;
        s.chance = 100;
        s.guardReduction = 50;
        s.counterPower = 100;
        s.counterAccuracyMultiplier = 100;
        s.targetClass = ClassType.Infantry;
        s.damageMultiplier = 2f;
        s.value = 0;
        s.selfHpPercent = s.selfAttackPercent = s.selfDefensePercent = s.selfAccuracyPercent = 0;
        s.selfEvasionPercent = s.selfCritPercent = s.selfSpeedPercent = 0;
        s.selfGuardChance = 0;
        s.allyClass = ClassType.Cavalry;
        s.maxValue = 0;
        s.rowDefensePercent = 0;
        setup(s);
        s.builderVersion = DataVersion;
        EditorUtility.SetDirty(s);
        return s;
    }

    private static LeaderEffectData Leader(string file, string name, string desc, System.Action<LeaderEffectData> setup)
    {
        var e = LoadOrCreate<LeaderEffectData>($"{LeaderDir}/{file}.asset", out bool update);
        if (!update) return e;
        e.effectName = name;
        e.description = desc;
        setup(e);
        e.builderVersion = DataVersion;
        EditorUtility.SetDirty(e);
        return e;
    }

    private static void Unit(string file, string name, Faction faction, int cost, ClassType cls, WeaponType weapon, UnitStats stats,
        ActiveSkillData[] actives, PassiveSkillData[] passives, string artPrefix, string description,
        LeaderEffectData leader = null, bool playable = true, int defaultPassive = 0)
    {
        var u = LoadOrCreate<UnitData>($"{UnitDir}/{file}.asset", out bool update);
        if (update)
        {
            u.unitName = name;
            u.faction = faction;
            u.cost = cost;
            u.classTypes = cls;
            u.weaponType = weapon;
            u.stats = stats;
            u.description = description;
            u.playable = playable;
            u.isLeader = leader != null;
            u.leaderEffect = leader;
            u.learnableActives = new ActiveSkillData[3];
            u.learnablePassives = new PassiveSkillData[3];
            for (int i = 0; i < 3 && i < actives.Length; i++) u.learnableActives[i] = actives[i];
            for (int i = 0; i < 3 && i < passives.Length; i++) u.learnablePassives[i] = passives[i];
            u.activeSkill = actives.Length > 0 ? actives[0] : null;
            u.passiveSkill = passives.Length > defaultPassive ? passives[defaultPassive] : null;
            u.idleFrames = null;
            u.attackFrames = null;
            u.walkFrames = null;
            u.builderVersion = DataVersion;
        }
        else Debug.Log($"[URUnitDataBuilder] {file} 은(는) 이미 최신이라 수치는 그대로 둡니다.");

        // 이미지가 비어 있을 때만 채운다
        if (u.idleFrames == null || u.idleFrames.Length == 0) u.idleFrames = LoadFrames(FindArt(artPrefix, "Idle"));
        if (u.attackFrames == null || u.attackFrames.Length == 0) u.attackFrames = LoadFrames(FindArt(artPrefix, "Attack"));
        if (u.walkFrames == null || u.walkFrames.Length == 0) u.walkFrames = LoadFrames(FindArt(artPrefix, "Walk"));
        if (u.idleFrames == null || u.idleFrames.Length == 0)
            Debug.LogWarning($"[URUnitDataBuilder] {name}: {ArtDir}/{artPrefix}-Idle.png 그림이 없습니다.");
        EditorUtility.SetDirty(u);
    }

    /// <summary>"{prefix}-{kind}*.png" 중 첫 번째 (예: Lancer-Walk02.png, Archer-Attack01.png).</summary>
    private static string FindArt(string prefix, string kind)
    {
        var files = Directory.GetFiles(ArtDir, $"{prefix}-{kind}*.png").Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToArray();
        return files.Length > 0 ? files[0] : null;
    }

    private static Sprite[] LoadFrames(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(s => FrameIndex(s.name)).ToArray();
    }

    private static int FrameIndex(string name)
    {
        int i = name.LastIndexOf('_');
        return i >= 0 && int.TryParse(name.Substring(i + 1), out int n) ? n : 0;
    }

    // ─────────────────────────────────────────────────────────────
    // 이미지 자르기
    // ─────────────────────────────────────────────────────────────

    private static void SliceStrip(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) return;
        int h = tex.height;
        int count = Mathf.Max(1, tex.width / h);
        string baseName = Path.GetFileNameWithoutExtension(path);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(importer);
        dp.InitSpriteEditorDataProvider();

        var old = new Dictionary<string, SpriteRect>();
        foreach (var r in dp.GetSpriteRects()) if (!string.IsNullOrEmpty(r.name)) old[r.name] = r;

        var rects = new List<SpriteRect>();
        for (int i = 0; i < count; i++)
        {
            string name = $"{baseName}_{i}";
            var sr = old.TryGetValue(name, out var prev) ? prev : new SpriteRect { spriteID = GUID.Generate() };
            sr.name = name;
            sr.rect = new Rect(i * h, 0, h, h);
            sr.alignment = SpriteAlignment.Center;
            sr.pivot = new Vector2(0.5f, 0.5f);
            rects.Add(sr);
        }
        dp.SetSpriteRects(rects.ToArray());
        var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names != null) names.SetNameFileIdPairs(rects.Select(x => new SpriteNameFileIdPair(x.name, x.spriteID)).ToList());
        dp.Apply();
        importer.SaveAndReimport();
    }
}
