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
///     그 뒤 인스펙터에서 고친 수치는 보존된다. (액티브 기술의 이름 · 설명 글은 늘 이 파일을 따른다, 12-23) 다시 만들고 싶으면 파일을 지우고 실행.
/// </summary>
public static class URUnitDataBuilder
{
    public const string ArtDir   = "Assets/Art/Units";
    public const string SkillDir = "Assets/Data/Skills";
    public const string UnitDir  = "Assets/Data/Units";
    public const string LeaderDir = "Assets/Data/Leaders";
    public const string GimmickDir = "Assets/Data/Gimmicks";
    public const string PersuadeDir = "Assets/Data/Persuade";
    /// <summary>회유 대화 데이터 (성격마다 질문 · 답, GDD 19장). 4번 메뉴가 전투 씬에 연결한다.</summary>
    public const string PersuadeTalkPath = PersuadeDir + "/PersuadeTalk.asset";
    public const int PixelsPerUnit = 16;

    /// <summary>이 숫자보다 낮은 버전으로 만들어진 데이터는 새 수치로 덮어쓴다. 수치를 크게 바꿀 때만 올린다.</summary>
    public const int DataVersion = 51; // 12-27: 기력 (아군 전용 기술 ②③을 따로 만들고 기력만큼 세게) · 이전: 12-27: 새 열 규칙 (근접은 앞이 막힌 후열을 못 친다)에 맞춘 산길 기습 · 우회 기습, 의용궁병 · 낭인 · 의무병 · 계양 기병 · 유장군 유닛 4종 기술 · 이전: 12-25: 약점 사격 = 디버프가 하나라도 있으면 · 이전: 12-24: 몰이 돌격 묶인 적 150 → 120% · 버티기 가드 성공 시 50% 확률로 회복 · 방패 뒤 사격 100 → 50% 확률 · 이전: 진응 = 부하도 말 탄 동안 피해 −50% · 부하 전멸이면 2페이즈 · 기술 번갈아 · HP 1.8배, 관통 돌격 80 → 60%, 관문 함성 60 → 40% · 이전: 기병 = 보병보다 살짝 약하고 공격은 세게 (단창기병 · 계양 기병 · 추격기병 능력치) · 이전: 군수 보급 = 고치는 유닛 자신의 HP 기준, 그물줄은 조건이 채워진 순간 발동 · 이전: 진응 기믹 = 그물줄 (사냥감 지목 대신), 그물 사냥꾼 속도 14 → 17 · 이전: 12-24: 장궁병 → 의용궁병 이름, 단창기병 = 버팀칸 깨는 돌파 기병 (빈틈 찌르기 · 흔들기 바꿈 · 회피 25), 갑옷 꿰기 = 적 방어가 높을수록 위력↑, 수성 지휘 단점 = 막는 피해 -10%p, 갑옷 꿰기 관통 100%, 군수 보급 10%, 모래 뿌리기 50% 확률, 몰매 1라운드부터 예고, 날뛰기 HP 절반 조건, 부하 부르기 2번 (한 명씩 줄어듦), 몰매 2라운드부터 · 쉼 2 · 수치, 몰매는 예고한 다음 라운드 시작에 한꺼번에, 산적두목 후열 · '부하 뒤에 숨기', 산적두목 몰매 기믹, 능력치 ↑↓ 행동 2번, 탈영병 첫 기술 = 모래 뿌리기

    [MenuItem("Tools/Unicorn Rogue/1. 유닛 데이터 만들기", priority = 2)]
    public static void Build()
    {
        URBuildUtil.EnsureFolder(ArtDir);
        URBuildUtil.EnsureFolder(SkillDir);
        URBuildUtil.EnsureFolder(UnitDir);
        URBuildUtil.EnsureFolder(LeaderDir);
        URBuildUtil.EnsureFolder(GimmickDir);

        foreach (var path in Directory.GetFiles(ArtDir, "*.png", SearchOption.AllDirectories))
            SliceStrip(path.Replace('\\', '/'));
        AssetDatabase.Refresh();

        // ───────── 촉 (플레이어) — 기본 유닛 ─────────
        // 경보병 (주 컨셉 가드, 다른 컨셉과 걸치는 스킬: 방패 치기 = 스턴, 빈틈 찌르기 = 관통, 대열 유지 = 인원수, 버티기 = 회복)
        var liStrike = Active("Active_LightInfantry_Strike", "베고 막기", "적 하나를 공격한 뒤, 내 행동 2번 동안 방어 +20%.", s =>
        { s.powerVsActedBonus = 0; s.defenseUpAfterAttack = 20; }); // 12-22: 지연 베기 → 베고 막기
        var liBash = Active("Active_LightInfantry_ShieldBash", "방패 치기", "적 하나를 공격한다. 30% 확률로 기절시킨다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.physicalPower = 60; s.stunChance = 30; });
        var liPierce = Active("Active_LightInfantry_Pierce", "도발", "적 하나를 공격한다. 50% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.taunt = true; s.tauntChance = 50; }); // 12-22: 빈틈 찌르기 → 도발 (방어 관통은 단창기병으로)
        var liGuard = Passive("Passive_LightInfantry_Guard", "방패 막기", "적의 공격을 40% 확률로 가드한다.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 40; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfSpeedPercent = -10; });
        var liRank = Passive("Passive_LightInfantry_Ranks", "대열 유지", "같은 열의 보병 계열 1명마다 (자신 포함) 자신 방어 +10%. (최대 +30%, 항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefensePerRowClass; p.allyClass = ClassType.Infantry; p.value = 10; p.maxValue = 30; p.selfAccuracyPercent = -10; });
        var liEndure = Passive("Passive_LightInfantry_Endure", "버티기", "가드에 성공하면 50% 확률로 자신 HP를 최대 HP의 10% 회복한다.\n단점: 자신 공격 -20%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.HealOnGuard; p.chance = 50; p.value = 10; p.selfAttackPercent = -20; });
        // 탈영병 (주 컨셉 인원수, 연계: 표식 · 회피(모래) · 디버프 연장)
        var ytStrike = Active("Active_YellowTurban_Strike", "몰려 베기", "적 하나를 공격한다. 이번 라운드에 이미 공격받은 적이면 공격 배율 +(소).", s =>
        { s.powerVsAttackedBonus = 20; });
        var ytSand = Active("Active_YellowTurban_Sand", "모래 뿌리기", "적 하나를 공격한다. 맞은 적은 50% 확률로 행동 2번 동안 명중률 -35%p.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.accuracyDownOnHit = 35; s.accuracyDownChance = 50; });
        var ytCling = Active("Active_YellowTurban_Cling", "물고 늘어지기", "적 하나를 공격한다. 맞힌 적에게 걸린 디버프마다 40% 확률로 지속이 행동 1번 늘어난다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.extendDebuffChance = 40; });
        var ytSandWind = Passive("Passive_YellowTurban_SandWind", "모래 바람", "내가 공격해 맞힌 적은 그 적의 행동 2번 동안 명중률 -20%p. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AccuracyDownOnHit; p.value = 20; p.selfAttackPercent = -10; });
        var ytHorde = Passive("Passive_YellowTurban_Horde", "인해전술", "같은 열의 아군 1명마다 (자신 포함) 공격 +8%. (항상 적용)\n단점: 같은 열의 아군 1명마다 자신 방어 -4%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackPerRowAlly; p.value = 8; p.rowDefensePercent = -4; });
        var ytFlee = Passive("Passive_YellowTurban_Flee", "줄행랑", "내 HP가 30% 아래면 회피 +30. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionWhenLowHp; p.value = 30; p.maxValue = 30; p.selfAccuracyPercent = -10; });

        // 단창기병 (12-24: 버팀칸을 깨는 돌파 기병. 먼저 달려들어 칸을 깎고 방어를 낮추면 느린 경보병 · 의용궁병이 이어 친다)
        // 12-22: 단단한 적을 잡는 기병 — 방어 관통 · 가드 무효 · 줄 관통
        var spFirst = Active("Active_Spear_FirstThrust", "갑옷 꿰기", "적 하나를 공격한다. 적 방어를 무시하고, 적 방어가 높을수록 피해가 커진다.", s =>
        { s.defenseIgnorePercent = 100; s.physicalPower = 30; s.targetDefenseDamagePercent = 100; s.targetDefensePowerCap = 100; }); // 12-24: 내 공격의 30% + 적 방어의 100%, 위력 100%까지
        var spThrust = Active("Active_Scout_Raid", "가드 파괴", "적 하나를 공격한다. 가드를 무시하고, 50% 확률로 가드 불가로 만든다.", s =>
        { s.unguardable = true; s.guardBreakChance = 50; });
        var spLance = Active("Active_Spear_LanceCharge", "관통 돌격", "적 전열과 후열을 함께 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsLine = true; s.physicalPower = 60; });
        var spGap = Passive("Passive_Spear_Gap", "빈틈 찌르기", "내가 공격해 맞힌 적의 버팀칸을 30% 확률로 1칸 더 깎는다.\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.ExtraBreakOnHit; p.chance = 30; p.value = 1; p.selfEvasionPercent = -10; });
        var spShake = Passive("Passive_Spear_Shake", "흔들기", "내가 버팀칸을 깎은 적은 그 적의 행동 2번 동안 방어 -20%. (항상 적용)\n단점: 자신 명중 -5%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefenseDownOnBreakChip; p.value = 20; p.selfAccuracyPercent = -5; });
        var spMobility = Passive("Passive_Spear_Mobility", "기동력", "자신 속도 +20%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 20; p.selfDefensePercent = -10; });
        // 치고 빠지기: 단창기병에서 뺌 (12-24). 회피 탱으로 만들 낭인이 쓸 수 있게 데이터만 남겨 둔다
        Passive("Passive_Spear_HitAndRun", "치고 빠지기", "공격한 뒤 내 행동 2번 동안 회피 +20. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionUpAfterAttack; p.value = 20; p.selfAttackPercent = -10; });

        // 의용궁병 (주 컨셉 가드 후열 + 회복, 연계: 약점 사격 = 기절 · 도발)
        var lbShot = Active("Active_ShortBow_BackShot", "정밀 사격", "적 후열 하나를 공격한다. (후열이 비면 전열) 치명타 확률 +15%\n명중 배율 " + SkillTier.Describe(120), s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BackFirst; s.accuracyMultiplier = 120; s.critBonus = 15; });
        var lbWeak = Active("Active_LongBow_WeakSpot", "약점 사격", "적 하나를 공격한다. 무너진 적이면 공격 배율 " + SkillTier.Describe(200) + ".", s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BrokenFirst; s.powerVsBrokenBonus = 100; });
        var lbRain = Active("Active_LongBow_ArrowRain", "화살비", "적 후열 전원을 공격한다. 맞은 적은 50% 확률로 행동 2번 동안 명중률 -35%p.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 60; s.accuracyDownOnHit = 35; s.accuracyDownChance = 50; });
        var lbSupply = Passive("Passive_ShortBow_Supply", "군수 보급", "라운드가 끝날 때 HP 비율이 가장 낮은 아군의 HP를 자신 최대 HP의 10%만큼 회복한다.\n단점: 자신 공격 -30%", p =>
        { p.trigger = PassiveTrigger.RoundEnd; p.chance = 100; p.effect = PassiveEffect.HealLowestAlly; p.value = 10; p.selfAttackPercent = -30; });
        var lbGuardCounter = Passive("Passive_LongBow_GuardCounter", "방패 뒤 사격", "전열 아군이 가드에 성공하면 50% 확률로 공격한 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(80) + "\n단점: 자신 속도 -20%", p =>
        { p.trigger = PassiveTrigger.FrontAllyGuarded; p.chance = 50; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.selfSpeedPercent = -20; });
        var lbCover = Passive("Passive_ShortBow_CoverFire", "연계 사격", "전열 아군이 공격해 치명타를 내면 그 적을 이어서 강하게 쏜다.\n공격 배율 " + SkillTier.Describe(250), p => // 12-27: 치명타가 났을 때만, 대신 세게
        { p.trigger = PassiveTrigger.FrontAllyCrit; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 250; });

        // ───────── 촉 리더 ─────────
        var zyLeader = Leader("Leader_ZhaoYun", "소수정예", "출진 유닛이 3명 이하면 부대 전원의 HP · 공격 · 방어 · 행동속도 +100%.", e =>
        { e.type = LeaderEffectType.SmallSquadBoost; e.maxUnits = 3; e.percent = 100; });
        var zyCharge = Active("Active_ZhaoYun_Charge", "단기 돌파", "적 하나를 공격한다.", s =>
        { s.targetRule = TargetRule.HighestMaxHp; });
        var zyValor = Passive("Passive_ZhaoYun_Valor", "담력", "공격할 때 적의 남은 HP가 많을수록 위력이 오른다.\n(HP 가득 = 위력 +60%, 절반 = +30%)", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.PowerByTargetHp; p.value = 60; });

        var mzLeader = Leader("Leader_MiZhu", "후방 보급", "전투가 끝날 때마다 대기 유닛의 HP를 최대 HP의 20% 회복한다.", e =>
        { e.type = LeaderEffectType.ReserveHealAfterBattle; e.percent = 20; });
        var mzShot = Active("Active_MiZhu_Shot", "견제 사격", "적 하나를 공격한다. 대상이 기병 계열이면 피해 2배.", s =>
        { s.usableRow = RowRestriction.BackOnly; s.vsClass = ClassType.Cavalry; s.vsClassDamageMultiplier = 2f; });
        var mzAid = Passive("Passive_MiZhu_Aid", "군수 보급", "라운드가 끝날 때 HP 비율이 가장 낮은 아군의 HP를 자신 최대 HP의 10%만큼 회복한다.", p =>
        { p.trigger = PassiveTrigger.RoundEnd; p.chance = 100; p.effect = PassiveEffect.HealLowestAlly; p.value = 10; });

        // ───────── 위 (조조군) ─────────
        // 청주병 (주 컨셉 배수진 · 강타, 연계: 무너뜨리기(강타) · 분노(아군이 쓰러질수록))
        var qzCleave = Active("Active_Qingzhou_Cleave", "내려찍기", "적 하나를 공격한다.\n강타: 약점으로 맞히면 버팀칸 −2.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(120), s =>
        { s.physicalPower = 120; s.accuracyMultiplier = 80; s.heavyBreak = true; });
        var qzFury = Active("Active_Qingzhou_FuryBlow", "분노의 일격", "적 하나를 공격한다. 내 HP가 절반 이하면 공격 배율 +50%.", s =>
        { s.powerWhenLowHpBonus = 50; });
        var qzReckless = Active("Active_Qingzhou_Reckless", "막무가내", "적 하나를 공격한다. 가드당하지 않는다.\n강타: 약점으로 맞히면 버팀칸 −2.\n명중 배율 " + SkillTier.Describe(70), s =>
        { s.unguardable = true; s.heavyBreak = true; s.accuracyMultiplier = 70; });
        var qzBreak = Passive("Passive_Qingzhou_GuardBreak", "방패 부수기", "적이 가드해도 피해가 줄지 않는다. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.GuardPierce; p.selfAccuracyPercent = -10; });
        var qzRage = Passive("Passive_Qingzhou_Rage", "분노", "아군이 쓰러질 때마다 공격 +15%. (최대 +45%, 전투 끝까지)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpOnAllyDeath; p.value = 15; p.maxValue = 45; p.selfDefensePercent = -10; });
        var qzLast = Passive("Passive_Qingzhou_LastStand", "배수진", "내 HP가 절반 이하면 공격 +30%. (항상 적용)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenLowHp; p.value = 30; p.selfEvasionPercent = -10; });

        // 추격기병 (주 컨셉 속도 · 보병 사냥, 연계: 사기(쓰러뜨리면 사기 +) · 후열 기습)
        var puCharge = Active("Active_Pursuit_Charge", "추격 돌격", "적 하나를 공격한다. 이 공격으로 쓰러뜨리면 사기 +1.\n선공이면 공격 배율 " + SkillTier.Describe(120) + " · 명중 배율 " + SkillTier.Describe(120), s =>
        { s.usableRow = RowRestriction.FrontOnly; s.targetRule = TargetRule.LowHpInfantryFirst; s.moraleOnKill = 1; s.firstStrikePowerBonus = 20; s.firstStrikeAccuracyBonus = 20; });
        var puDash = Active("Active_Pursuit_Dash", "질주 베기", "적 하나를 공격한다. 이 공격으로 적을 쓰러뜨리면 바로 한 번 더 행동한다.\n공격 배율 " + SkillTier.Describe(90), s =>
        { s.physicalPower = 90; s.extraActionOnKill = true; });
        var puFlank = Active("Active_Pursuit_Flank", "우회 기습", "적 하나를 공격한다. 앞이 뚫린 후열 적을 먼저 노린다. 선공이면 공격 배율 " + SkillTier.Describe(140) + ".", s =>
        { s.targetRule = TargetRule.BackFirst; s.firstStrikePowerBonus = 40; });
        var puHunt = Passive("Passive_Scout_InfantryHunter", "보병 사냥", "보병 계열을 공격할 때 피해 1.5배. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.DamageMultiplier; p.targetClass = ClassType.Infantry; p.damageMultiplier = 1.5f; p.selfDefensePercent = -10; });
        var puSwift = Passive("Passive_Pursuit_Swift", "질풍", "자신 속도 +15%. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 15; p.selfAccuracyPercent = -10; });
        var puChase = Passive("Passive_Pursuit_Chase", "추격전", "우리 사기가 우세 이상이면 속도 +20%. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.SpeedUpWhenMoraleAdvantage; p.value = 20; p.selfAttackPercent = -10; });

        // 궁노병 (주 컨셉 집중 사격 · 사기 깎기, 연계: 표식 · 가드 반격(조인의 방패 뒤))
        var cbVolley = Active("Active_Crossbow_Volley", "일제 사격", "적 하나를 공격한다. 이번 라운드에 이미 공격받은 적이면 공격 배율 " + SkillTier.Describe(140) + ".", s =>
        { s.usableRow = RowRestriction.BackOnly; s.powerVsAttackedBonus = 40; });
        var cbMark = Active("Active_Crossbow_Mark", "표적 지정", "적 하나를 공격한다. 맞은 적에게 65% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(70), s =>
        { s.usableRow = RowRestriction.BackOnly; s.physicalPower = 70; s.markChance = 65; });
        var cbCurtain = Active("Active_Crossbow_Curtain", "화살 장막", "적 전열 전원을 공격한다. 맞은 적은 행동 2번 동안 명중률 -35%p.\n공격 배율 " + SkillTier.Describe(50), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 50; s.accuracyDownOnHit = 35; });
        var cbCover = Passive("Passive_Crossbow_ShieldCover", "방패 뒤 엄호", "전열 아군이 가드에 성공하면 공격한 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(60) + "\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.FrontAllyGuarded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 60; p.selfEvasionPercent = -10; });
        var cbBreak = Passive("Passive_Crossbow_BreakSpirit", "기세 꺾기", "내 공격이 맞으면 30% 확률로 상대 사기 -1.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.chance = 30; p.effect = PassiveEffect.MoraleDownOnHit; p.selfSpeedPercent = -10; });
        var cbRanks = Passive("Passive_Crossbow_Ranks", "노궁 대열", "후열의 궁병 계열 아군 1명마다 (자신 포함) 내 피해 +10%. (최대 +30%, 항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DamagePerBackClass; p.allyClass = ClassType.Archer; p.value = 10; p.maxValue = 30; p.selfDefensePercent = -10; });

        // 호표기 (주 컨셉 가드 · 후열 호위, 연계: 강타 · 도발 · 기절) — 후열에 서서 뒤를 지키는 조조의 친위 중기병
        var hbCharge = Active("Active_Tiger_IronCharge", "철기 돌격", "적 하나를 공격한다.\n강타: 약점으로 맞히면 버팀칸 −2.\n명중 배율 " + SkillTier.Describe(90) + " · 공격 배율 " + SkillTier.Describe(120), s =>
        { s.physicalPower = 120; s.accuracyMultiplier = 90; s.heavyBreak = true; });
        var hbGuardCharge = Active("Active_Tiger_GuardCharge", "호위 돌격", "적 하나를 공격한다. 50% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.taunt = true; s.tauntChance = 50; });
        var hbTrample = Active("Active_Tiger_Trample", "짓밟기", "적 전열 전원을 공격한다. 맞은 적마다 25% 확률로 기절.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.physicalPower = 60; s.stunChance = 25; });
        var hbArmor = Passive("Passive_Tiger_HeavyArmor", "중갑", "적의 공격을 40% 확률로 가드한다.\n단점: 자신 속도 -15%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 40; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfSpeedPercent = -15; });
        var hbEscort = Passive("Passive_Tiger_Escort", "호위", "후열 아군이 공격받을 때 40% 확률로 대신 맞는다. (받는 피해 30% 감소)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.BackAllyAttacked; p.chance = 40; p.effect = PassiveEffect.Cover; p.guardReduction = 30; p.selfAttackPercent = -10; });
        var hbPride = Passive("Passive_Tiger_Pride", "정예의 긍지", "우리 사기가 우세 이상이면 방어 +20%. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefenseUpWhenMoraleAdvantage; p.value = 20; p.selfAccuracyPercent = -10; });

        // 하후돈 (2단계 보스 · 주 컨셉 정면 돌파, 기믹 '눈알을 삼키다': HP 처음 절반 아래 → 버팀칸 가득 → 무너졌을 때 한 번에 절반 아래로 몰아치기)
        var xdLeader = Leader("Leader_XiahouDun", "눈알을 삼키다", "리더의 HP가 처음 절반 아래로 떨어지면 버팀칸이 다시 가득 차고 (무너져 있었다면 바로 일어남), 전투 끝까지 공격 +20%. 전투 중 한 번.", e =>
        { e.type = LeaderEffectType.HalfHpBreakRefill; e.percent = 20; });
        var xdCharge = Active("Active_XiahouDun_Breakthrough", "정면 돌파", "적 하나를 공격한다.\n강타: 약점으로 맞히면 버팀칸 −2.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(130), s =>
        { s.physicalPower = 130; s.accuracyMultiplier = 80; s.heavyBreak = true; });
        var xdSweep = Active("Active_XiahouDun_Sweep", "대도 휩쓸기", "적 전열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.physicalPower = 60; });
        var xdRoar = Active("Active_XiahouDun_Roar", "일갈", "적 하나를 공격한다. 맞히면 상대 사기 −1.\n공격 배율 " + SkillTier.Describe(90), s =>
        { s.physicalPower = 90; s.moraleOnHit = 1; });
        var xdArrow = Passive("Passive_XiahouDun_ArrowCounter", "화살 반격", "활 공격을 받으면 (맞든 빗나가든) 쏜 적에게 반격한다. 무너졌거나 기절했을 때는 못 한다.\n공격 배율 " + SkillTier.Describe(80) + "\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttackedByWeapon; p.weaponType = WeaponType.Bow; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.selfEvasionPercent = -10; });
        var xdRage = Passive("Passive_XiahouDun_Rage", "분노", "아군이 쓰러질 때마다 공격 +15%. (최대 +45%, 전투 끝까지)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpOnAllyDeath; p.value = 15; p.maxValue = 45; p.selfDefensePercent = -10; });
        var xdIndomitable = Passive("Passive_XiahouDun_Indomitable", "불굴", "무너져도 한 번은 행동이 취소되지 않고, 그 자리에서 일어나 그대로 행동한다. (전투 중 한 번)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.ActWhileBroken; p.selfSpeedPercent = -10; });

        // 장료 (2단계 보스 · 주 컨셉 사기 깎기 · 속공, 기믹 '공포의 돌격대': 라운드마다 내 사기가 깎임 → 빠르고 약한 호위부터 잡아 사기를 되찾기)
        var zlLeader = Leader("Leader_ZhangLiao", "공포의 돌격대", "라운드가 시작될 때마다 상대 사기 -1.\n단점: 수가 적은 부대라, 우리 편 (리더 아닌) 유닛이 쓰러지면 상대 사기가 +1 더 오른다.", e =>
        { e.type = LeaderEffectType.RoundMoraleDrain; e.percent = 1; });
        var zlVanguard = Active("Active_ZhangLiao_Vanguard", "선봉 돌격", "적 하나를 공격한다. 선공이면 공격 배율 " + SkillTier.Describe(140) + ".", s =>
        { s.firstStrikePowerBonus = 40; });
        var zlHefei = Active("Active_ZhangLiao_Hefei", "합비 돌파", "적 한 열 전원을 공격한다. (앞이 뚫린 후열 먼저, 없으면 전열)\n공격 배율 " + SkillTier.Describe(70), s =>
        { s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 70; });
        var zlShout = Active("Active_ZhangLiao_Shout", "요래요래!", "적 하나를 공격한다. 맞히면 상대 사기 -1. 이번 전투의 첫 행동이면 -2.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.moraleOnHit = 1; s.firstActionMoraleBonus = 1; });
        var zlSwift = Passive("Passive_ZhangLiao_Swift", "신속", "자신 속도 +20%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 20; p.selfDefensePercent = -10; });
        var zlStir = Passive("Passive_ZhangLiao_Stir", "적진 휘젓기", "우리 사기가 밀어붙인 칸 수만큼 공격 +5%/칸. (최대 +25%, 항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackPerMoraleLead; p.value = 5; p.maxValue = 25; p.selfAccuracyPercent = -10; });
        var zlGale = Passive("Passive_ZhangLiao_Gale", "질풍 연격", "적을 쓰러뜨리거나 무너뜨리면 한 번 더 행동한다. (라운드당 1번)\n단점: 자신 HP -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.ExtraActionOnKillOrBreak; p.selfHpPercent = -10; });

        // ───────── 유장군 (12-19, GDD 16.4~16.6: 발목 잡기(지연) + 회피) ─────────
        // 판순병 (주 컨셉 회피, 걸침: 강한 적 노리기)
        var bsRock = Active("Active_Banshun_Rock", "바위 뒤로", "적 하나를 공격한 뒤 숨는다. 내 행동 2번 동안 회피 +40.", s =>
        { s.evasionUpAfterAttack = 40; });
        var bsGap = Active("Active_Banshun_Gap", "틈 노리기", "적 하나를 공격한다. 나보다 공격이 높은 적이면 공격 배율 " + SkillTier.Describe(140) + ".", s =>
        { s.powerVsStrongerBonus = 40; });
        var bsAmbush = Active("Active_Banshun_Ambush", "산길 기습", "적 하나를 공격한다. 앞이 뚫린 후열 적이면 공격 배율 " + SkillTier.Describe(160) + ".", s =>
        { s.targetRule = TargetRule.BackFirst; s.powerVsOpenBackBonus = 60; });
        var bsStep = Passive("Passive_Banshun_Step", "산길 발걸음", "적의 공격을 회피하면 그 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(150), p =>
        { p.trigger = PassiveTrigger.SelfEvaded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 150; });
        var bsLow = Passive("Passive_Banshun_Low", "몸 낮추기", "자신 회피 +30%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfEvasionPercent = 30; p.selfDefensePercent = -10; });
        var bsNimble = Passive("Passive_Banshun_Nimble", "날랜 몸", "적의 공격을 회피하면 내 행동 2번 동안 속도 +30%.\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.SelfEvaded; p.effect = PassiveEffect.SpeedUpAfterEvade; p.value = 30; p.selfAccuracyPercent = -10; });

        // 동주병 (주 컨셉 방진 가드, 걸침: 공격↓)
        var dzWall = Active("Active_Dongzhou_Wall", "창벽 찌르기", "적 하나를 공격한다. 같은 열의 다른 동주병 1명마다 공격 배율 +25%.", s =>
        { s.powerPerSameUnitInRow = 25; });
        var dzRanks = Active("Active_Dongzhou_Ranks", "대열 정비", "적 하나를 공격한다. 같은 열의 다른 아군은 각자 다음 행동까지 가드 확률 +20%p.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.physicalPower = 80; s.rowGuardUpChance = 20; });
        var dzSweep = Active("Active_Dongzhou_Sweep", "창 휘두르기", "적 전열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.physicalPower = 60; });
        var dzRow = Passive("Passive_Dongzhou_Row", "동주 대열", "같은 열의 보병 계열 1명마다 (자신 포함) 자신 방어 +10%. (최대 +30%, 항상 적용)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefensePerRowClass; p.allyClass = ClassType.Infantry; p.value = 10; p.maxValue = 30; p.selfSpeedPercent = -10; });
        var dzBrace = Passive("Passive_Dongzhou_Brace", "창 세우기", "기병에게 공격받으면 (맞든 빗나가든) 50% 확률로 반격한다.\n공격 배율 " + SkillTier.Describe(80) + "\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttackedByClass; p.targetClass = ClassType.Cavalry; p.chance = 50; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.selfEvasionPercent = -10; });
        var dzTurf = Passive("Passive_Dongzhou_Turf", "텃세", "HP가 절반 이상이면 적의 공격을 30% 확률로 가드한다.\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.requireHpAboveHalf = true; p.selfAttackPercent = -10; });

        // 그림자 사수 (주 컨셉 엄호 사격, 디버프는 다리 꿰기의 지연뿐) — 모두 후열 전용
        var saLeg = Active("Active_ShadowArcher_Leg", "다리 꿰기", "적 하나를 공격한다. 맞은 적은 65% 확률로 지연된다.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.usableRow = RowRestriction.BackOnly; s.physicalPower = 80; s.delayChance = 65; });
        var saVital = Active("Active_ShadowArcher_Vital", "급소 저격", "적 하나를 공격한다. 치명타 확률 +40%", s =>
        { s.usableRow = RowRestriction.BackOnly; s.critBonus = 40; });
        var saScatter = Active("Active_ShadowArcher_Scatter", "흩뿌려 쏘기", "적 후열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 40; });
        var saEye = Passive("Passive_ShadowArcher_Eye", "매의 눈", "자신 명중 +12%. (항상 적용)\n단점: 자신 방어 -5%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfAccuracyPercent = 12; p.selfDefensePercent = -5; });
        var saBind = Passive("Passive_ShadowArcher_Bind", "잔상", "나보다 속도가 낮은 적에게 공격받으면 회피 +30. (항상 적용)\n단점: 나보다 속도가 높은 적에게 맞으면 받는 피해 +20%", p => // 12-22: 발 묶는 화살 리메이크 (파일 이름은 그대로)
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionVsSlower; p.value = 30; p.damageFromFasterPercent = 20; });
        var saCover = Passive("Passive_ShadowArcher_Cover", "덤불 엄호", "숨은 (회피↑) 아군이 적의 공격을 회피하면 그 적을 함께 쏜다.\n공격 배율 " + SkillTier.Describe(80), p =>
        { p.trigger = PassiveTrigger.AllyEvaded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 80; p.requireEvasionUp = true; });

        // 산악 도끼병 (2단계부터, 주 컨셉 강타 · 마무리)
        var maChop = Active("Active_MountainAxe_Chop", "산도끼 찍기", "적 하나를 공격한다.\n강타: 약점으로 맞히면 버팀칸 −2.", s =>
        { s.heavyBreak = true; });
        var maBlock = Active("Active_MountainAxe_Block", "길 막기", "적 하나를 있는 힘껏 내려친다.\n명중 배율 " + SkillTier.Describe(60) + " · 공격 배율 " + SkillTier.Describe(200), s =>
        { s.accuracyMultiplier = 60; s.physicalPower = 200; });
        var maFinish = Active("Active_MountainAxe_Finish", "마무리 찍기", "적 하나를 공격한다. 버팀칸이 1칸 남은 적이면 공격 배율 " + SkillTier.Describe(160) + ".", s =>
        { s.powerVsLastBreakSlot = 60; });
        var maRegen = Passive("Passive_MountainAxe_Regen", "산사람 체력", "라운드가 끝날 때 자신 HP를 최대 HP의 5% 회복한다.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.RoundEnd; p.effect = PassiveEffect.RegenSelf; p.value = 5; p.selfSpeedPercent = -10; });
        var maHeavy = Passive("Passive_MountainAxe_Heavy", "육중한 도끼", "자신 치명타 확률 2배. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfCritPercent = 100; p.selfAccuracyPercent = -10; });
        var maProp = Passive("Passive_MountainAxe_Prop", "버팀목", "버팀칸 +1. (항상 적용)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.BreakSlotUp; p.value = 1; p.selfEvasionPercent = -10; });

        // 장임 (1단계 보스, 궁수 지휘관 · 보스 기믹 '낙봉파 매복')
        var zrLeader = Leader("Leader_ZhangRen", "매복 지휘", "후열의 궁병 계열 아군 명중 +15, 치명 +10%p.", e =>
        { e.type = LeaderEffectType.BackArcherAccCrit; e.allyClass = ClassType.Archer; e.percent = 15; e.maxPercent = 10; });
        var zrSignal = Active("Active_ZhangRen_Signal", "사격 신호", "적 하나를 공격한다. 다른 궁병 계열 아군이 같은 적을 한 번씩 따라 쏜다. (따라 쏘기 공격 배율 " + SkillTier.Describe(60) + ")\n공격 배율 " + SkillTier.Describe(90) + "", s =>
        { s.physicalPower = 90; s.followUpClass = ClassType.Archer; s.followUpPower = 60; });
        var zrPierce = Active("Active_ZhangRen_Pierce", "꿰뚫는 창", "적 하나를 공격한다. 맞은 적은 행동 2번 동안 공격 -30%.", s =>
        { s.attackDownOnHit = 30; });
        var zrCut = Active("Active_ZhangRen_Cut", "퇴로 차단", "적 하나를 공격한다. 맞은 적은 65% 확률로 지연된다.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.physicalPower = 80; s.delayChance = 65; });
        var zrGuard = Passive("Passive_ZhangRen_Guard", "버티는 창", "적의 공격을 35% 확률로 가드한다.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 35; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfSpeedPercent = -10; });
        var zrVeteran = Passive("Passive_ZhangRen_Veteran", "백전노장", "내 HP가 절반 이하면 공격 +30%. (항상 적용)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenLowHp; p.value = 30; p.selfEvasionPercent = -10; });
        var zrSpur = Passive("Passive_ZhangRen_Spur", "독전", "아군이 쓰러질 때마다 공격 +15%. (최대 +45%, 전투 끝까지)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpOnAllyDeath; p.value = 15; p.maxValue = 45; p.selfDefensePercent = -10; });

        // 엄안 (1단계 보스, 전열의 노장 · 보스 기믹 '항복하는 장군은 없다')
        var yyLeader = Leader("Leader_YanYan", "노장의 고집", "리더의 HP가 낮을수록 부대 전원 공격 상승. (잃은 HP 비율만큼, HP 0에 가까우면 최대 +40%)", e =>
        { e.type = LeaderEffectType.AttackByLeaderMissingHp; e.percent = 40; });
        var yyTaunt = Active("Active_YanYan_Taunt", "노장의 도발", "적 하나를 공격한다. 70% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.physicalPower = 80; s.taunt = true; s.tauntChance = 70; });
        var yyHelm = Active("Active_YanYan_Helm", "투구 깨기", "적 하나를 공격한다. 맞은 적은 행동 2번 동안 공격 -30%.", s =>
        { s.attackDownOnHit = 30; });
        var yyHold = Active("Active_YanYan_Hold", "버티며 찌르기", "적 하나를 공격한다. 내 다음 행동까지 가드 확률 +20%p.", s =>
        { s.selfGuardUpChance = 20; });
        var yyGuard = Passive("Passive_YanYan_Guard", "노익장", "적의 공격을 30% 확률로 가드한다.\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfAttackPercent = -10; });
        var yyEye = Passive("Passive_YanYan_Eye", "매서운 눈", "자신 명중 +10%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfAccuracyPercent = 10; p.selfDefensePercent = -10; });
        var yyFury = Passive("Passive_YanYan_Fury", "노장의 분노", "내 HP가 절반 이하면 공격 +30%. (항상 적용)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenLowHp; p.value = 30; p.selfEvasionPercent = -10; });

        // 황권 (2단계 보스, 후열의 책사 · 관문 · 보스 기믹 '관문 역습')
        var hqLeader = Leader("Leader_HuangQuan", "익주 방어책", "부대의 보병 계열 방어 +10%.", e =>
        { e.type = LeaderEffectType.ClassDefenseUp; e.allyClass = ClassType.Infantry; e.percent = 10; });
        var hqPlan = Active("Active_HuangQuan_Plan", "방책 지시", "적 하나를 공격한다. 같은 열의 다른 아군은 각자 다음 행동까지 가드 확률 +20%p.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.physicalPower = 80; s.rowGuardUpChance = 20; });
        var hqTerrain = Active("Active_HuangQuan_Terrain", "지형 활용", "적 하나를 공격한다. 맞은 적은 50% 확률로 지연된다.\n공격 배율 " + SkillTier.Describe(80) + "", s =>
        { s.physicalPower = 80; s.delayChance = 50; });
        var hqCold = Active("Active_HuangQuan_Cold", "냉정한 판단", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(140) + "", s =>
        { s.targetRule = TargetRule.LowestHpFrontFirst; s.accuracyMultiplier = 140; });
        var hqGate = Passive("Passive_HuangQuan_Gate", "관문", "전열에 다른 아군이 살아 있으면 내가 받는 버팀칸 피해가 절반이 된다. (항상 적용)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.GateBreakHalf; p.selfSpeedPercent = -10; });
        var hqEye = Passive("Passive_HuangQuan_Eye", "책사의 눈", "자신 명중 +10%. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfAccuracyPercent = 10; p.selfAttackPercent = -10; });
        var hqEscort = Passive("Passive_HuangQuan_Escort", "호위 사수", "내가 공격받을 때 30% 확률로 같은 열의 (리더 아닌) 아군이 대신 맞는다.\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.ReverseCover; p.selfDefensePercent = -10; });

        // 기믹 기술 (보스 전용, 플레이어가 배우지 않음)
        var gmAmbush = Active("Active_Gimmick_AmbushArrow", "매복 화살", "적 하나를 공격한다. 맞으면 반드시 지연.", s =>
        { s.physicalPower = 100; s.delayChance = 100; });
        var gmSmash = Active("Active_Gimmick_NoSurrender", "단호한 일격", "적 전열 전원을 공격한다.\n강타: 약점으로 맞히면 버팀칸 −2.", s =>
        { s.physicalPower = 140; s.heavyBreak = true; });
        var gmGate = Active("Active_Gimmick_GateCharge", "관문 역습", "적 하나를 공격한다.", s =>
        { s.physicalPower = 110; });
        var gmOpen = Active("Active_Gimmick_GateOpen", "성문 돌격", "적 하나를 공격한다.", s =>
        { s.physicalPower = 100; });

        // 유순 (2단계 보스, 낙성 농성 · 보스 기믹 '성문을 열어라')
        var ysLeader = Leader("Leader_LiuXun", "낙성 농성", "아군이 쓰러질 때 30% 확률로 HP 1로 버틴다. (유닛마다 전투당 1번, 리더 자신은 제외)", e =>
        { e.type = LeaderEffectType.LastStand; e.percent = 30; });
        var ysWall = Active("Active_LiuXun_Wall", "성벽 사격", "적 하나를 공격한다. 전열 · 후열 어디서나 쓸 수 있다. 치명 +15%p.\n공격 배율 " + SkillTier.Describe(90) + "", s =>
        { s.physicalPower = 90; s.critBonus = 15; });
        var ysCharge = Active("Active_LiuXun_Charge", "결사 돌격", "적 하나를 공격한다. 내 HP가 절반 이하면 공격 배율 +50%.", s =>
        { s.powerWhenLowHpBonus = 50; });
        var ysCheer = Active("Active_LiuXun_Cheer", "독려", "적 하나를 공격한다. HP가 가장 낮은 다른 아군의 HP를 최대 HP의 20% 회복하고, 그 아군의 행동 2번 동안 회피 +30.\n공격 배율 " + SkillTier.Describe(70) + "", s =>
        { s.physicalPower = 70; s.healLowestAllyPercent = 20; s.allyEvasionUp = 30; });
        var ysYouth = Passive("Passive_LiuXun_Youth", "젊은 패기", "자신 속도 +20%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 20; p.selfDefensePercent = -10; });
        var ysSiege = Passive("Passive_LiuXun_Siege", "농성 경험", "적의 공격을 30% 확률로 가드한다.\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfAttackPercent = -10; });
        var ysFather = Passive("Passive_LiuXun_Father", "부친의 명", "아군이 쓰러질 때마다 공격 +15%. (최대 +45%, 전투 끝까지)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpOnAllyDeath; p.value = 15; p.maxValue = 45; p.selfEvasionPercent = -10; });

        // ───────── 형남 4군 (12-23, GDD 16.7: 묶기) ─────────
        // 그물 사냥꾼 (주 컨셉 묶임) — 모두 후열 전용
        var nhNet = Active("Active_NetHunter_Net", "그물 사격", "적 하나를 공격한다. 50% 확률로 묶는다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.AnyRow; s.physicalPower = 80; s.bindChance = 50; });
        // 12-23: 전열 · 후열 아무나. 이미 만들어진 파일도 여기만 바꾼다 (다른 수치는 보존)
        if (nhNet.targetRule == TargetRule.FrontFirst) { nhNet.targetRule = TargetRule.AnyRow; EditorUtility.SetDirty(nhNet); }
        var nhPrey = Active("Active_NetHunter_Prey", "사냥감 노리기", "적 하나를 공격한다. 디버프가 걸린 적이면 공격 배율 " + SkillTier.Describe(130) + ". 묶인 적은 후열에 있어도 노릴 수 있다.", s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BoundFirst; s.powerVsDebuffedBonus = 30; });
        var nhWide = Active("Active_NetHunter_WideNet", "큰 그물", "적 전열 전원을 공격한다. 맞은 적마다 25% 확률로 묶인다.\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 40; s.bindChance = 25; });
        var nhTight = Passive("Passive_NetHunter_Tight", "촘촘한 그물", "내가 적을 묶을 확률 +10%. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.BindChanceUp; p.value = 10; p.selfAttackPercent = -10; });
        var nhSignal = Passive("Passive_NetHunter_Signal", "승전 신호", "묶인 적이 쓰러지면 우리 사기 +1. (누가 쓰러뜨려도 발동)\n단점: 자신 명중 -5%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.MoraleOnBoundDeath; p.value = 1; p.selfAccuracyPercent = -5; });
        var nhVital = Passive("Passive_NetHunter_Vital", "급소 겨누기", "묶인 적을 공격하면 치명타 확률 +20%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.CritVsBound; p.value = 20; p.selfDefensePercent = -10; });

        // 계양 기병 (주 컨셉 묶인 적 몰아치기, 걸침: 속도)
        var gcDrive = Active("Active_GuiyangCavalry_Drive", "몰이 돌격", "적 하나를 공격한다. 묶인 적이면 공격 배율 " + SkillTier.Describe(180) + ", 대신 그물이 풀린다.", s =>
        { s.targetRule = TargetRule.BoundFirst; s.powerVsBoundBonus = 80; s.releaseBind = true; });
        var gcRope = Active("Active_GuiyangCavalry_Rope", "말 위 찌르기", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(120), s => // 12-27: 밧줄 던지기 대신 (묶는 것은 그물 사냥꾼만)
        { s.accuracyMultiplier = 120; });
        var gcPress = Active("Active_GuiyangCavalry_Press", "힘껏 찌르기", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(120), s => // 12-27: 몰아붙이기 대신
        { s.accuracyMultiplier = 80; s.physicalPower = 120; });
        var gcChase = Passive("Passive_GuiyangCavalry_Chase", "추격 본능", "적이 묶이면 내 행동 2번 동안 속도 +20%.\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.SpeedUpOnBind; p.value = 20; p.selfDefensePercent = -10; });
        var gcControl = Passive("Passive_GuiyangCavalry_Control", "기선 제압", "묶인 적에게 받는 피해 -25%. (항상 적용)\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DamageCutFromBound; p.value = 25; p.selfEvasionPercent = -10; });
        var gcSpoils = Passive("Passive_GuiyangCavalry_Spoils", "사냥의 성과", "묶인 적을 쓰러뜨리면 자신을 " + HealTier.Describe(HealTier.Small) + "한다.\n단점: 자신 명중 -5%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.HealOnBoundKill; p.value = HealTier.Small; p.selfAccuracyPercent = -5; });

        // 진응 (1단계 보스, 기믹 '그물줄')
        var cyLeader = Leader("Leader_ChenYing", "사냥 대형", "묶인 적은 우리 부대에게 받는 피해 +15%.", e =>
        { e.type = LeaderEffectType.BoundDamageUp; e.percent = 15; });
        var cyToss = Active("Active_ChenYing_Toss", "비차 던지기", "적 하나를 공격한다. 전열 · 후열 누구든 노릴 수 있고, 맞은 적은 60% 확률로 묶인다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.targetRule = TargetRule.AnyRow; s.thrown = true; s.physicalPower = 80; s.bindChance = 60; });
        var cySweep = Active("Active_ChenYing_Sweep", "비차 휘두르기", "적 전열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.physicalPower = 60; });
        var cyFinish = Active("Active_ChenYing_Finish", "숨통 끊기", "적 하나를 공격한다. 묶인 적이면 공격 배율 " + SkillTier.Describe(150) + ".", s =>
        { s.targetRule = TargetRule.BoundFirst; s.powerVsBoundBonus = 50; });
        var cyThrowBack = Passive("Passive_ChenYing_ThrowBack", "비차 되던지기", "보병에게 공격받으면 (맞든 빗나가든) 30% 확률로 반격한다.\n공격 배율 " + SkillTier.Describe(70) + "\n단점: 자신 회피 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttackedByClass; p.targetClass = ClassType.Infantry; p.chance = 30; p.effect = PassiveEffect.Counter; p.counterPower = 70; p.selfEvasionPercent = -10; });
        var cyEye = Passive("Passive_ChenYing_Eye", "사냥꾼의 눈", "묶인 적을 공격하면 치명타 확률 +20%. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.CritVsBound; p.value = 20; p.selfDefensePercent = -10; });
        var cyBeast = Passive("Passive_ChenYing_Beast", "몰린 맹수", "내 HP가 절반 이하면 공격 +30%. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenLowHp; p.value = 30; p.selfAccuracyPercent = -10; });
        // 진응 기믹 (12-24, GDD 14.5, ★ 임시 수치). 묶지는 않는다
        var gmDrag = Active("Active_Gimmick_HuntMark", "끌고 달리기", "그물에 걸린 적을 말로 끌고 달린다. 맞으면 다음 행동을 잃는다.\n공격 배율 " + SkillTier.Describe(160), s =>
        { s.physicalPower = 160; s.accuracyMultiplier = 200; s.bindChance = 0; });
        var gmWildSpear = Active("Active_Gimmick_WildSpear", "성난 비차", "말을 잃은 뒤, 라운드가 시작될 때마다 적 하나를 한 번 더 공격한다.\n공격 배율 " + SkillTier.Describe(100), s =>
        { s.physicalPower = 100; });

        // 조인 (보스 · 주 컨셉 가드, 기믹 '방패 뒤의 화살': 후열 궁병이 살아 있으면 버팀칸이 계속 찬다 → 궁수부터)
        var crLeader = Leader("Leader_CaoRen", "방패 뒤의 화살", "라운드가 끝날 때 후열에 궁병 계열 아군이 한 명이라도 살아 있으면 리더의 버팀칸 +2.", e =>
        { e.type = LeaderEffectType.BackArcherBreakRegen; e.allyClass = ClassType.Archer; e.percent = 2; });
        // 은신처 척후병 (주 컨셉 표식, 연계: 속도 카운터 · 인원수(숨어 쏘기) · 궁병 무리)
        var hsShot = Active("Active_HideoutScout_Shot", "표식 사격", "적 하나를 공격한다. 맞은 적에게 65% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BackFirst; s.physicalPower = 80; s.markChance = 65; });
        var hsAnkle = Active("Active_HideoutScout_Ankle", "발목 사격", "적 하나를 공격한다. 맞은 적은 행동 2번 동안 속도 -50%.", s =>
        { s.usableRow = RowRestriction.BackOnly; s.speedDownOnHit = 50; });
        var hsSmoke = Active("Active_HideoutScout_Smoke", "연막 뿌리기", "적 전열 전원을 공격한다. 맞은 적마다 40% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 40; s.markChance = 40; });
        var hsHide = Passive("Passive_HideoutScout_Hide", "숨어 쏘기", "전열에 아군이 한 명이라도 살아 있으면 회피 +15. (항상 적용)", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EvasionIfFrontAlly; p.value = 15; });
        var hsPop = Passive("Passive_HideoutScout_Pop", "표식 터뜨리기", "표식 걸린 적을 공격하면 위력 +40%. 대신 그 표식은 풀린다. (항상 적용)\n단점: 자신 방어 -15%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.ConsumeMark; p.value = 40; p.selfDefensePercent = -15; });
        var hsPack = Passive("Passive_HideoutScout_Pack", "궁수 무리", "후열의 궁병 계열 아군 1명마다 (자신 포함) 내 피해 +10%. (최대 +30%, 항상 적용)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DamagePerBackClass; p.allyClass = ClassType.Archer; p.value = 10; p.maxValue = 30; p.selfSpeedPercent = -10; });
        // 곽준 (가드 컨셉 리더): 막아서 모으고, 모은 걸 돌려준다
        var gjLeader = Leader("Leader_GuoJun", "농성 반격", "라운드 동안 아군이 가드로 막아낸 피해를 모아, 라운드가 끝날 때 적 하나(전열 우선)에게 1.5배로 돌려준다. (방어 무시)", e =>
        { e.type = LeaderEffectType.GuardPoolCounter; e.percent = 150; });
        var gjTaunt = Active("Active_GuoJun_Taunt", "격장", "적 하나를 공격한다. 70% 확률로 도발한다.", s =>
        { s.taunt = true; s.tauntChance = 70; });
        var gjRiposte = Active("Active_GuoJun_Riposte", "가맹관 역습", "적 하나를 공격한다. 이번 전투에서 아군이 가드한 횟수 1번마다 위력 +10% (최대 +100%).", s =>
        { s.powerPerTeamGuard = 10; s.powerPerTeamGuardMax = 100; });
        var gjShout = Active("Active_GuoJun_Shout", "관문 함성", "적 전열 전원을 공격한다. 맞은 적마다 70% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.hitsWholeRow = true; s.taunt = true; s.tauntChance = 70; s.physicalPower = 40; });
        var gjShield = Passive("Passive_GuoJun_Shield", "굳건한 방패", "적의 공격을 50% 확률로 가드한다.\n단점: 자신 공격 -15%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 50; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfAttackPercent = -15; });
        var gjCommand = Passive("Passive_GuoJun_Command", "수성 지휘", "같은 열 아군의 가드 확률 +15%. (항상 적용)\n단점: 자신이 가드할 때 막는 피해 -50% → -40%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.GuardChanceAura; p.value = 15; p.selfGuardReduction = -10; });
        var gjFortress = Passive("Passive_GuoJun_Fortress", "철옹성", "같은 열 아군이 공격받을 때 50% 확률로 대신 맞는다. (대신 맞은 공격도 가드할 수 있다)\n단점: 자신 방어 -20%", p =>
        { p.trigger = PassiveTrigger.SameRowAllyAttacked; p.chance = 50; p.effect = PassiveEffect.Cover; p.guardReduction = 0; p.selfDefensePercent = -20; });

        var rnInsight = Active("Active_Ronin_Insight", "간파", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(140), s =>
        { s.targetRule = TargetRule.HighestEvasionFrontFirst; s.accuracyMultiplier = 140; });
        var rnVital = Active("Active_Ronin_Vital", "급소 베기", "적 하나를 공격한다. 치명타 확률 +40%", s =>
        { s.critBonus = 40; });
        var rnFlurry = Active("Active_Ronin_Flurry", "연속 베기", "적 하나를 세 번 공격한다.\n공격 배율 " + SkillTier.Describe(45), s =>
        { s.hitCount = 3; s.physicalPower = 45; });
        var rnParry = Passive("Passive_Ronin_Parry", "받아 흘리기", "적의 공격을 회피하면 다음에 맞히는 공격은 반드시 치명타.", p => // 12-27: 반격 (흘려 베기)은 판순병에게
        { p.trigger = PassiveTrigger.SelfEvaded; p.chance = 100; p.effect = PassiveEffect.SureCritAfterEvade; });
        // 산적두목 (주 컨셉 인원수 + 표식, 연계: 처치 연쇄(내려찍기) · 회복(약탈) · 대신 맞기(부하 방패))
        var bcLeader = Leader("Leader_BanditChief", "몰매", "표식 걸린 적은 아군에게 맞을 때마다 받는 피해가 +10%씩 쌓인다. (최대 +50%, 표식 자체의 +25%와 따로) 표식이 풀리면 처음부터 다시 쌓인다.", e =>
        { e.type = LeaderEffectType.MarkFocus; e.percent = 10; e.maxPercent = 50; });
        var bcHunt = Active("Active_BanditChief_Hunt", "사냥감 노리기", "적 하나를 공격한다.\n공격 배율 " + SkillTier.Describe(120) + " · 명중 배율 " + SkillTier.Describe(80), s =>
        { s.targetRule = TargetRule.LowestHpFrontFirst; s.physicalPower = 120; s.accuracyMultiplier = 80; });
        var bcChop = Active("Active_BanditChief_Chop", "도끼 내려찍기", "적 하나를 공격한다. 이 공격으로 적을 쓰러뜨리면 바로 한 번 더 행동한다.\n강타: 약점으로 맞히면 버팀칸 −2.", s =>
        { s.extraActionOnKill = true; s.heavyBreak = true; });
        var bcSpin = Active("Active_BanditChief_Spin", "도끼 회전", "적 전열 전원을 공격한다. 맞힌 적 1명마다 광폭처럼 공격 +10%가 쌓인다. (다음 공격 뒤 풀림)\n공격 배율 " + SkillTier.Describe(40), s =>
        { s.hitsWholeRow = true; s.physicalPower = 40; s.attackUpPerTargetHit = 10; });
        var bcRage = Passive("Passive_BanditChief_Rage", "광폭", "공격에 맞을 때마다 공격 +10% (최대 +50%). 자신이 다음에 공격하고 나면 원래대로 돌아온다. (항상 적용)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.AttackUpWhenHit; p.value = 10; p.maxValue = 50; p.selfDefensePercent = -10; });
        var bcLoot = Passive("Passive_BanditChief_Loot", "약탈", "적을 쓰러뜨리면 자신 HP를 최대 HP의 15% 회복한다. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.HealOnKill; p.value = 15; p.selfAccuracyPercent = -10; });
        var bcMinion = Passive("Passive_BanditChief_Minion", "부하 방패", "내가 공격받을 때 30% 확률로 같은 열의 부하(리더 아닌 아군)가 대신 맞는다.\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 30; p.effect = PassiveEffect.ReverseCover; p.selfSpeedPercent = -10; });
        var crStrike = Active("Active_CaoRen_Strike", "수성 일격", "적 하나를 공격한다. 이 공격으로 적을 쓰러뜨리면 자신의 최대 HP의 10%를 회복한다.", s =>
        { s.healOnKillPercent = 10; });
        var crCommand = Active("Active_CaoRen_Command", "궁수 지휘", "적 하나를 공격한다. 맞은 적에게 65% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(70), s =>
        { s.physicalPower = 70; s.markChance = 65; });
        var crRaise = Active("Active_CaoRen_RaiseShield", "방패 세우기", "적 하나를 공격한다. 내 다음 행동까지 가드 확률 +30%p.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.physicalPower = 60; s.selfGuardUpChance = 30; });
        var crShield = Passive("Passive_CaoRen_Shield", "철벽 방패", "적의 공격을 40% 확률로 가드한다.\n단점: 자신 공격 -15%", p =>
        { p.trigger = PassiveTrigger.SelfAttacked; p.chance = 40; p.effect = PassiveEffect.Guard; p.guardReduction = 50; p.selfAttackPercent = -15; });
        var crCover = Passive("Passive_CaoRen_Cover", "철벽 수호", "같은 열의 아군이 공격받을 때 50% 확률로 대신 맞는다. (받는 피해 50% 감소)\n단점: 자신 속도 -10%", p =>
        { p.trigger = PassiveTrigger.SameRowAllyAttacked; p.chance = 50; p.effect = PassiveEffect.Cover; p.guardReduction = 50; p.selfSpeedPercent = -10; });
        var crRiposte = Passive("Passive_CaoRen_Riposte", "방패 반격", "가드에 성공하면 공격한 적에게 반격한다.\n공격 배율 " + SkillTier.Describe(60) + "\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.SelfGuarded; p.chance = 100; p.effect = PassiveEffect.Counter; p.counterPower = 60; p.selfDefensePercent = -10; });

        // 조홍 (보스 · 주 컨셉 기병 몰아치기, 기믹 '기마 군단': 표식 찍힌 적에게 기병이 몰려들어 치명타로 무너뜨린다 → 창으로 기병 수 줄이기)
        var chLeader = Leader("Leader_CaoHong", "돌격 신호", "표식이 걸린 적을 아군 기병 계열이 공격하면 치명타 확률 +30%p.", e =>
        { e.type = LeaderEffectType.MarkedCritForClass; e.allyClass = ClassType.Cavalry; e.percent = 30; });
        var chTwin = Active("Active_CaoHong_Twin", "쌍창", "적 하나를 두 번 공격한다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.hitCount = 2; s.physicalPower = 80; });
        var chSignal = Active("Active_CaoHong_Signal", "돌격 신호", "적 하나를 공격한다. 맞은 적에게 65% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(70), s =>
        { s.physicalPower = 70; s.markChance = 65; });
        var chBreak = Active("Active_CaoHong_Breakthrough", "기마 돌파", "한 가로줄의 전열과 후열 적을 함께 공격한다. 치명타 확률 +15%\n공격 배율 " + SkillTier.Describe(90), s =>
        { s.hitsLine = true; s.physicalPower = 90; s.critBonus = 15; });
        var chCav = Passive("Passive_CaoHong_Cavalry", "기마 군단", "공격할 때 부대의 다른 기병 1기당 공격 +20%. (최대 5기, +100%)\n단점: 자신 방어 -10%", p =>
        { p.trigger = PassiveTrigger.SelfAttacking; p.chance = 100; p.effect = PassiveEffect.AttackPerAlly; p.allyClass = ClassType.Cavalry; p.value = 20; p.selfDefensePercent = -10; });
        var chVanguard = Passive("Passive_CaoHong_Vanguard", "선봉장", "자신 속도 +20%. (항상 적용)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.StatOnly; p.selfSpeedPercent = 20; p.selfAccuracyPercent = -10; });
        var chMomentum = Passive("Passive_CaoHong_Momentum", "기세 타기", "우리 사기가 우세 이상이면 속도 +20%. (항상 적용)\n단점: 자신 공격 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.SpeedUpWhenMoraleAdvantage; p.value = 20; p.selfAttackPercent = -10; });

        // 의무병 (12-22, 주 컨셉 회복: 회복량은 자신의 최대 HP 기준 · 걸침: 기운 북돋기 = 다음 공격 강화)
        var mdStrike = Active("Active_Medic_Strike", "치유의 일격", "적 하나를 공격하고, HP가 가장 낮은 아군을 " + HealTier.Describe(HealTier.Small) + "시킨다.\n공격 배율 " + SkillTier.Describe(80), s =>
        { s.physicalPower = 80; s.healLowestBySelfHpPercent = HealTier.Small; });
        var mdAid = Active("Active_Medic_FirstAid", "응급 처치", "아군 한 명을 " + HealTier.Describe(HealTier.Medium) + "시키고, 가장 먼저 걸린 디버프 1개를 없앤다.", s =>
        { s.physicalPower = 0; s.targetsAlly = true; s.healTargetBySelfHpPercent = HealTier.Medium; s.cleanseCount = 1; });
        var mdCheer = Active("Active_Medic_Cheer", "기운 북돋기", "아군 한 명을 " + HealTier.Describe(HealTier.Small) + "시키고, 그 아군의 다음 공격을 50% 강하게 한다.", s => // 12-27: 상처 벌리기 대신
        { s.physicalPower = 0; s.targetsAlly = true; s.healTargetBySelfHpPercent = HealTier.Small; s.allyNextAttackUp = 50; });
        var mdBandage = Passive("Passive_Medic_Bandage", "강화 붕대", "내가 회복시킨 아군은 행동 2번 동안 방어 +10%. (항상 적용)\n단점: 자신 HP -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.DefenseUpOnHeal; p.value = 10; p.selfHpPercent = -10; });
        var mdRescue = Passive("Passive_Medic_Rescue", "긴급 구조", "아군의 HP가 30% 아래로 떨어지면 바로 " + HealTier.Describe(HealTier.Large) + "시킨다. (전투당 1번)\n단점: 자신 명중 -10%", p =>
        { p.trigger = PassiveTrigger.Always; p.effect = PassiveEffect.EmergencyHeal; p.value = HealTier.Large; p.maxValue = 30; p.selfAccuracyPercent = -10; });

        // ───────── 유닛 ─────────
        // 능력치 순서: HP, 공격, 방어, 명중, 회피, 치명, 속도
        Unit("Unit_LightInfantry", "경보병", Faction.Shu, 2, ClassType.Infantry, WeaponType.Sword, St(110, 42, 18, 120, 25, 5, 10),
            new[] { liStrike, liBash, liPierce }, new[] { liGuard, liRank, liEndure }, "Soldier",
            "방패와 검을 든 가장 기본적인 보병. HP와 방어가 조금 높아 전열에서 버티는 역할을 맡는다. 적의 공격을 방패로 막아내는 기술이 많다.");
        Unit("Unit_ScoutCavalry", "단창기병", Faction.Shu, 3, ClassType.Cavalry, WeaponType.Spear, St(105, 52, 16, 117, 25, 5, 18),
            new[] { spFirst, spThrust, spLance }, new[] { spGap, spMobility, spShake }, "Lancer",
            "가장 기본적인 기병. HP는 조금 낮지만 공격이 보병보다 높고 행동이 빠르다. 누구보다 먼저 달려들어 적의 버팀칸을 깎아 놓고, 긴 창으로 앞뒤 적을 한 번에 꿰뚫는다.");
        Unit("Unit_ShortBowman", "의용궁병", Faction.Shu, 2, ClassType.Archer, WeaponType.Bow, St(65, 38, 6, 125, 25, 5, 14),
            new[] { lbShot, lbWeak, lbRain }, new[] { lbSupply, lbGuardCounter, lbCover }, "Archer",
            "가장 기본적인 궁병. 후열에서 적 후열을 노리고, 전열 아군이 급소를 찌르면 놓치지 않고 이어 쏜다. HP와 방어가 낮다.",
            defaultPassive: 1);
        Unit("Unit_ZhaoYun", "조운", Faction.Shu, 5, ClassType.Cavalry, WeaponType.Sword, St(130, 55, 16, 140, 40, 12, 22),
            new[] { zyCharge }, new[] { zyValor }, "Knight Templar",
            "장판에서 홀로 조조의 대군을 뚫고 아두를 구해낸 명장. 적은 인원으로 싸울수록 강해지며, 힘이 넘치는 적일수록 더 매섭게 벤다.",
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
            new[] { rnInsight, rnVital, rnFlurry }, new[] { rnParry }, "Werewolf",
            "주인 없이 떠도는 검객. 방어와 HP는 낮지만 눈이 매서워 날랜 적도 놓치지 않고, 상대의 칼을 흘려 피한 뒤 급소를 벤다. 치명타가 높다.");

        Unit("Unit_Medic", "의무병", Faction.Shu, 2, ClassType.Infantry, WeaponType.Sword, St(80, 28, 8, 120, 25, 3, 16),
            new[] { mdStrike, mdAid, mdCheer }, new[] { mdRescue, mdBandage }, "Slime",
            "다친 아군을 돌보는 병사. 싸우면서 아군을 회복시키고, 쓰러지려는 아군에게 가장 먼저 달려간다. 자신의 HP가 높을수록 회복량도 커진다. 공격은 약하고 활에 약하다.",
            preferredRow: RowRestriction.BackOnly);

        Unit("Unit_Qingzhou", "청주병", Faction.Wei, 3, ClassType.Infantry, WeaponType.Axe, St(95, 54, 14, 105, 23, 10, 8),
            new[] { qzCleave, qzFury, qzReckless }, new[] { qzBreak, qzRage, qzLast }, "Armored Axeman",
            "조조가 거둔 황건 출신 정예 보병. 큰 도끼를 휘둘러 한 방 한 방이 강하고 방패로 막아도 소용없다. 동료가 쓰러지고 자신이 다칠수록 더 사나워진다. 다만 명중이 낮고 활에 약하다.",
            playable: false);
        Unit("Unit_PursuitCavalry", "추격기병", Faction.Wei, 3, ClassType.Cavalry, WeaponType.Spear, St(90, 43, 13, 115, 32, 5, 20),
            new[] { puCharge, puDash, puFlank }, new[] { puSwift, puHunt, puChase }, "Orc rider",
            "조조군 기병대의 선봉. HP와 방어는 낮지만 행동이 매우 빨라, 무너져 가는 보병을 끝까지 쫓아가 쓰러뜨리고 기세를 올린다. 창에 약하다.",
            playable: false, defaultPassive: 1);
        Unit("Unit_Crossbow", "궁노병", Faction.Wei, 3, ClassType.Archer, WeaponType.Bow, St(60, 40, 6, 120, 22, 5, 12),
            new[] { cbVolley, cbMark, cbCurtain }, new[] { cbCover, cbBreak, cbRanks }, "Priest",
            "쇠뇌를 든 조조군 사수. 여럿이 한 적에게 화살을 모아 쏘고, 맞힐 때마다 상대의 기세를 꺾는다. 방패병 뒤에서 가장 강하며, 검에 약하다.",
            playable: false, defaultPassive: 1);
        Unit("Unit_TigerCavalry", "호표기", Faction.Wei, 4, ClassType.Cavalry, WeaponType.Spear, St(120, 50, 22, 115, 20, 5, 9),
            new[] { hbCharge, hbGuardCharge, hbTrample }, new[] { hbArmor, hbEscort, hbPride }, "Armored Skeleton",
            "조조의 친위 중기병. 약점이 없고 단단하며, 후열에 서서 궁노병을 대신 막아 준다. 느리지만 한 번 들이받으면 전열이 흔들린다. 무너뜨리려면 치명타나 사기 붕괴가 필요하다.",
            playable: false, defaultPassive: 1, preferredRow: RowRestriction.BackOnly);
        Unit("Unit_CaoRen", "조인", Faction.Wei, 5, ClassType.Infantry, WeaponType.Sword, St(150, 46, 28, 140, 25, 6, 9),
            new[] { crStrike, crCommand, crRaise }, new[] { crShield, crCover, crRiposte }, "Knight",
            "조조의 사촌 동생. 검과 방패로 성을 지키는 수비형 장수. 방패로 막아 내는 동안 뒤의 궁수들이 적을 쏘아 쓰러뜨린다. 궁수가 살아 있는 한 좀처럼 무너지지 않는다.",
            leader: crLeader, playable: false);
        Unit("Unit_CaoHong", "조홍", Faction.Wei, 5, ClassType.Cavalry, WeaponType.Spear, St(120, 54, 14, 138, 35, 8, 21),
            new[] { chTwin, chSignal, chBreak }, new[] { chCav, chVanguard, chMomentum }, "Lancer",
            "조조의 사촌 동생. 부대에 기병이 많을수록 강해지는 기병 장수. 먼저 달려 나가 표식을 찍으면 기병들이 그 적에게 몰려들어 순식간에 무너뜨린다. 기병을 잃을수록 약해진다.",
            leader: chLeader, playable: false);
        Unit("Unit_XiahouDun", "하후돈", Faction.Wei, 5, ClassType.Infantry, WeaponType.Sword, St(165, 58, 24, 130, 20, 8, 12),
            new[] { xdCharge, xdSweep, xdRoar }, new[] { xdArrow, xdRage, xdIndomitable }, "Greatsword Skeleton",
            "조조의 맹장. 화살에 눈을 맞고도 그 눈알을 삼키고 싸웠다는 애꾸눈 장수. 중장 보병을 이끌고 정면으로 밀고 들어온다. 활에 약하지만 쏜 적에게 되받아친다. HP가 절반 아래로 떨어지는 순간 다시 일어선다.",
            leader: xdLeader, playable: false);
        Unit("Unit_ZhangLiao", "장료", Faction.Wei, 5, ClassType.Cavalry, WeaponType.Sword, St(115, 52, 14, 135, 32, 8, 26),
            new[] { zlVanguard, zlHefei, zlShout }, new[] { zlSwift, zlStir, zlGale }, "Swordsman",
            "조조군의 맹장. 적은 수의 결사대를 이끌고 누구보다 먼저 적진에 뛰어든다. \"장료가 왔다!\" 한마디에 적군이 겁에 질려, 싸울수록 상대의 기세가 꺾인다. 창에 약하고, 부하를 잃으면 오히려 기세가 넘어간다.",
            leader: zlLeader, playable: false);
        // 탈영병 (12-23 이름 바꿈): 파일 이름은 저장 기록 때문에 그대로 둔다. 진짜 황건적은 조조 편 때 새 유닛으로 만든다
        const string banditDesc = "군대에서 도망쳐 산적 무리에 끼어든 병사. 혼자서는 경보병보다 약하지만, 떼로 몰려 이미 얻어맞은 적이나 표식이 찍힌 적에게 달려든다. 모래를 뿌려 눈을 가리는 비겁한 수도 쓴다.";
        // 정예 리더 효과 (12-25, 적 전용, ★ 임시 수치): 정예로 나올 때만. 기믹 없이 부대를 단순하게 강하게 만든다
        var eliteGrunt = Leader("Leader_Elite_YellowTurban", "앞장서기", "부대 전원 공격 +20%.", e =>
        { e.type = LeaderEffectType.SquadAttackUp; e.percent = 20; });
        var eliteScout = Leader("Leader_Elite_HideoutScout", "길목 지휘", "부대 전원 명중 +15, 치명 +10%p.", e =>
        { e.type = LeaderEffectType.SquadAccCrit; e.percent = 15; e.maxPercent = 10; });
        var banditGrunt = Unit("Unit_YellowTurban", "탈영병", Faction.Wei, 2, ClassType.Infantry, WeaponType.Sword, St(100, 38, 16, 115, 24, 4, 9),
            new[] { ytSand, ytStrike, ytCling }, new[] { ytSandWind, ytHorde, ytFlee }, "Skeleton",
            banditDesc);
        RefreshText(banditGrunt, "황건적", "탈영병", banditDesc);
        RefreshText(banditGrunt, "산적 졸개", "탈영병", banditDesc); // 12-23에 잠깐 쓴 이름
        var hideoutScout = Unit("Unit_HideoutScout", "은신처 척후병", Faction.Wei, 3, ClassType.Archer, WeaponType.Bow, St(68, 34, 5, 117, 24, 4, 13),
            new[] { hsShot, hsAnkle, hsSmoke }, new[] { hsHide, hsPop, hsPack }, "Skeleton Archer",
            "산속 은신처를 지키며 길목을 살피는 도적 무리의 궁수. 적에게 표식을 찍어 동료들이 몰려들게 하고, 발목을 쏘아 빠른 적을 늦춘다. 부하들 뒤에 숨어 쏘는 초반 잡병.");
        SetElite(banditGrunt, eliteGrunt); // 수치 버전과 따로, 늘 연결 (직접 고친 유닛 수치는 그대로)
        SetElite(hideoutScout, eliteScout);
        // 산적두목 기믹 (12-24, GDD 14.5, ★ 임시 수치): 부하 가림막 · 몰매 · 부하 다시 부르기 · 날뛰기
        var gmMob = Active("Active_Gimmick_MobBlow", "두목의 한 방", "적 하나를 공격한다. 이번 라운드에 몰매를 맞힌 부하가 많을수록 강하다.", s =>
        { s.physicalPower = 40; });
        var gmRampage = Active("Active_Gimmick_Rampage", "날뛰기", "적 전열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(60), s =>
        { s.hitsWholeRow = true; s.physicalPower = 60; });
        var gmBanditChief = Gimmick("Gimmick_BanditChief", g =>
        {
            g.gimmickName = "몰매";
            g.description = "예고할 때 무작위 아군 하나에게 '몰매 표적'을 걸고, 다음 라운드가 시작되자마자 그 아군 하나를 부하 전원이 때리고, 산적두목이 바로 이어서 맞힌 부하 수만큼 강한 한 방을 날린다. 부하가 한 명이라도 살아 있으면 산적두목에게 '부하 뒤에 숨기' 버프가 붙어 받는 피해 -90%. 부하가 모두 쓰러지면 산적두목이 무너지고, 2라운드 뒤 부하를 다시 부른다. 부를 때마다 한 명씩 적게 오고, HP가 절반 아래거나 더 올 부하가 없으면 날뛰기를 쓴다.";
            g.type = BossGimmickType.Mob;
            g.cancel = BossGimmickCancel.BreakBoss;
            g.cancelHint = "1턴 뒤";
            g.warnLine = ""; // 예고는 이름 + "1턴 뒤"만 (12-24)
            g.fireLine = "저놈부터 조져라! 다 같이 달려들어!";
            g.cancelLine = "이놈들, 다 어디 갔어?!";
            g.callLine = "아직 안 끝났다! 다 나와라!";
            g.rageLine = "오, 오지 마! 다 부숴 버리겠다!";
            g.skill = gmMob;
            g.rageSkill = gmRampage;
            g.targets = 1;
            g.awakenedTargets = 1;
            g.firstWarnRound = 1;
            g.restRounds = 2;
            g.bossHpPercent = 170;
            g.followerGuardPercent = 90;
            g.followerPower = 40;
            g.powerPerFollowerHit = 40;
            g.maxFollowerHits = 3;
            g.callTimes = 2;
            g.callDelayRounds = 2;
            g.rageHpPercent = 50;
            g.halveBreakOnWarn = false;
        });
        const string chiefDesc = "떠돌던 산적들을 끌어모아 산채를 차린 우두머리. 비열하고 겁이 많아 늘 부하들 뒤에 숨는다. 부하들이 표식을 찍은 적을 다 같이 두들겨 패게 만들고, 약해진 적에게만 큰 도끼를 휘두른다. 혼자 남으면 사납게 날뛴다.";
        var banditChief = Unit("Unit_BanditChief", "산적두목", Faction.Wei, 5, ClassType.Infantry, WeaponType.Axe, St(140, 56, 22, 110, 23, 8, 11),
            new[] { bcHunt, bcChop, bcSpin }, new[] { bcRage, bcLoot, bcMinion }, "Werebear",
            chiefDesc,
            leader: bcLeader, gimmick: gmBanditChief);
        if (banditChief.description.StartsWith("황건")) RefreshText(banditChief, "산적두목", "산적두목", chiefDesc);

        // 형남 4군 유닛 (그림은 유비 편에 안 나오는 조조군 그림을 임시로 같이 쓴다)
        Unit("Unit_NetHunter", "그물 사냥꾼", Faction.Jingnan, 3, ClassType.Archer, WeaponType.Bow, St(64, 37, 5, 120, 26, 5, 17),
            new[] { nhNet, nhPrey, nhWide }, new[] { nhTight, nhSignal, nhVital }, "Priest",
            "형남의 깊은 숲에서 짐승을 잡던 사냥꾼. 그물을 매단 화살로 적을 묶어 피하지도 못하게 만든다. 묶인 적은 동료들의 손쉬운 사냥감이 된다. HP와 방어가 낮고 검에 약하다.",
            playable: false, preferredRow: RowRestriction.BackOnly);
        Unit("Unit_GuiyangCavalry", "계양 기병", Faction.Jingnan, 3, ClassType.Cavalry, WeaponType.Spear, St(100, 44, 14, 117, 30, 5, 17),
            new[] { gcDrive, gcRope, gcPress }, new[] { gcChase, gcControl, gcSpoils }, "Orc rider",
            "형남 계양 땅의 기병. 사냥꾼의 그물에 걸린 적을 향해 온 힘으로 달려들어 꿰뚫는다. 창에 약하다.",
            playable: false);
        // 정예 리더 효과 (12-25, 캠페인 형남 4군, ★ 임시 수치)
        SetElite(AssetDatabase.LoadAssetAtPath<UnitData>($"{UnitDir}/Unit_NetHunter.asset"), Leader("Leader_Elite_NetHunter", "사냥 신호", "묶인 적이 우리 부대에게 받는 피해 +20%.", e =>
        { e.type = LeaderEffectType.BoundDamageUp; e.percent = 20; }));
        SetElite(AssetDatabase.LoadAssetAtPath<UnitData>($"{UnitDir}/Unit_GuiyangCavalry.asset"), Leader("Leader_Elite_GuiyangCavalry", "몰이 선봉", "부대 전원 공격 +20%.", e =>
        { e.type = LeaderEffectType.SquadAttackUp; e.percent = 20; }));
        var gmChenYing = Gimmick("Gimmick_ChenYing", g =>
        {
            g.gimmickName = "그물줄";
            g.description = "라운드가 시작될 때마다 아군 1명에게 말안장에 이은 그물을 던진다. 그물에 걸린 채 공격하면 줄이 팽팽해지고, 또 공격하면 바로 말에 끌려간다. 팽팽한 줄이 3개가 되는 순간 진응이 말에서 떨어져 무너지고 그물이 모두 풀린다. 아군이 모두 그물에 걸리면 전원이 끌려간다. 말을 탄 동안 받는 피해 -80%, 부하는 -50%. 두 번 떨어지면 말이 달아나고 부하들도 도망치며 (부하가 먼저 모두 쓰러지면 스스로 말을 버린다), 그 뒤로는 라운드가 시작될 때마다 한 번 더 공격한다.";
            g.type = BossGimmickType.Rope;
            g.cancel = BossGimmickCancel.BreakBoss;
            g.cancelHint = "";
            g.warnLine = "사냥감이 많구나. 그물을 던져라!";
            g.callLine = "한 놈도 빠짐없이 걸렸구나!";
            g.fireLine = "어디 한번 끌려와 봐라!";
            g.cancelLine = "줄이... 이놈들이 나를 당겨?!";
            g.rageLine = "말 따위 없어도, 이 비차 하나면 충분하다!";
            g.skill = gmDrag;
            g.rageSkill = gmWildSpear;
            g.targets = 1; // 12-24: 2 → 1. 바로 터지게 바꾸니 2명이면 참지 않아도 낙마가 너무 쉬웠다
            g.awakenedTargets = 2;
            g.bossHpPercent = 180;
            g.rideGuardPercent = 80;
            g.rideFollowerGuardPercent = 50;
            g.alternateSkills = true;
            g.ropeNeed = 3;
            g.ropeFalls = 2;
            g.halveBreakOnWarn = false;
        });
        const string chenYingDesc = "형남 계양의 장수. 사냥꾼 출신으로, 말을 달리며 쇠창 비차를 던져 사냥감을 잡는다. 한번 지목한 사냥감은 끝까지 놓치지 않는다. 창에 약하다.";
        var chenYing = Unit("Unit_ChenYing", "진응", Faction.Jingnan, 5, ClassType.Cavalry, WeaponType.Spear, St(135, 48, 16, 135, 28, 7, 17),
            new[] { cyToss, cySweep, cyFinish }, new[] { cyThrowBack, cyEye, cyBeast }, "Armored Skeleton",
            chenYingDesc,
            leader: cyLeader, playable: false, gimmick: gmChenYing);
        // 처음 만든 설명 (조운 이야기)이 남아 있으면 짧은 설명으로 바꾼다 (12-23, 수치 버전은 그대로)
        if (chenYing.description.StartsWith("조운과 의형제")) RefreshText(chenYing, "진응", "진응", chenYingDesc);

        // 유장군 유닛 (그림: 그림 팩에서 아직 안 가져온 Orc · Elite Orc가 Art/Units에 있으면 그것, 없으면 있는 그림을 임시로)
        Unit("Unit_Banshun", "판순병", Faction.LiuZhang, 3, ClassType.Infantry, WeaponType.Sword, St(85, 40, 10, 120, 45, 6, 15),
            new[] { bsRock, bsGap, bsAmbush }, new[] { bsStep, bsLow, bsNimble }, "Orc|Soldier",
            "파 지역에서 나무 방패를 들고 싸우던 이민족 용병. 날래기로 이름났다. 산길 바위 사이로 몸을 숨기며 공격을 흘려 피하고, 피한 틈에 되받아 벤다. HP와 방어는 낮아 한 번 맞으면 크게 흔들린다. 활에 약하다.",
            playable: false);
        Unit("Unit_Dongzhou", "동주병", Faction.LiuZhang, 3, ClassType.Infantry, WeaponType.Spear, St(115, 40, 20, 115, 20, 4, 9),
            new[] { dzWall, dzRanks, dzSweep }, new[] { dzRow, dzBrace, dzTurf }, "Elite Orc|Knight Templar",
            "유언 · 유장 부자가 거둔 외지 출신 병사들. 창을 나란히 세운 방진으로 버티고, 달려드는 기병을 창끝으로 받아친다. 같은 열에 동료가 많을수록 단단하다. 활에 약하다.",
            playable: false);
        var shadowArcher = Unit("Unit_ShadowArcher", "그림자 사수", Faction.LiuZhang, 3, ClassType.Archer, WeaponType.Bow, St(60, 42, 3, 128, 40, 6, 15),
            new[] { saLeg, saVital, saScatter }, new[] { saEye, saBind, saCover }, "Archer",
            "촉의 험한 산길 곳곳에 숨어 있는 날쌘 사수. 의용궁병보다 한발 빠르고 화살도 매섭다. 다리를 쏘아 적의 차례를 늦추고 급소를 노리며, 바위 뒤에 숨은 동료가 공격을 피하면 일제히 쏜다. 대신 한 번 맞으면 크게 다친다. 검에 약하다.",
            playable: false, defaultPassive: 1, preferredRow: RowRestriction.BackOnly);
        Unit("Unit_MountainAxe", "산악 도끼병", Faction.LiuZhang, 3, ClassType.Infantry, WeaponType.Axe, St(110, 50, 14, 105, 18, 8, 8),
            new[] { maChop, maBlock, maFinish }, new[] { maRegen, maHeavy, maProp }, "Armored Axeman",
            "산을 타며 나무를 베던 산사람들로 꾸린 도끼 부대. 느리지만 한 번 내려찍으면 묵직하고, 길을 막아선 적을 힘으로 내려치고 무너지기 직전의 적을 마무리한다. 창에 약하다. (2단계부터)",
            playable: false);

        var gmZhangRen = Gimmick("Gimmick_ZhangRen", g =>
        {
            g.gimmickName = "낙봉파 매복";
            g.description = "보라 선의 아군에게 그림자 사수 전원이 일제 사격하고, 맞으면 지연시킨다.";
            g.type = BossGimmickType.Volley;
            g.cancel = BossGimmickCancel.BreakBossOrFollowers;
            g.cancelHint = "장임 무너뜨리기 · 그림자 사수 모두 쓰러뜨리거나 무너뜨리기";
            g.warnLine = "저기 저자를 노려라. 화살을 아끼지 마라!";
            g.fireLine = "쏴라! 한 놈도 살려 보내지 마라!";
            g.cancelLine = "매복이 들켰단 말인가...!";
            g.skill = gmAmbush;
            g.follower = shadowArcher;
            g.targets = 1;
            g.awakenedTargets = 2;
        });
        var gmYanYan = Gimmick("Gimmick_YanYan", g =>
        {
            g.gimmickName = "항복하는 장군은 없다";
            g.description = "상대 전열 전원을 강타하고, 다음 라운드 동안 엄안의 부대는 공격받으면 반드시 가드하고 반격한다.";
            g.type = BossGimmickType.FrontSmash;
            g.cancel = BossGimmickCancel.BreakBoss;
            g.cancelHint = "엄안을 무너뜨리면 취소";
            g.warnLine = "목을 칠 장군은 있어도, 항복할 장군은 없다!";
            g.fireLine = "이 늙은이의 창을 받아 보아라!";
            g.cancelLine = "크윽... 늙은 몸이 말을 듣지 않는구나.";
            g.skill = gmSmash;
            g.awakenedCounterBonus = 30;
        });
        var gmHuangQuan = Gimmick("Gimmick_HuangQuan", g =>
        {
            g.gimmickName = "관문 역습";
            g.description = "관문을 열고 전열 호위 전원이 보라 선의 아군 하나에게 차례로 돌격한다. 각성이면 그림자 사수도 쏜다.";
            g.type = BossGimmickType.FocusCharge;
            g.cancel = BossGimmickCancel.BreakBoss;
            g.cancelHint = "황권 무너뜨리기 (전열이 있으면 버팀칸 피해 절반)";
            g.warnLine = "관문을 열 준비를 하라. 저 장수부터 친다.";
            g.fireLine = "지금이다! 관문을 열어라!";
            g.cancelLine = "계책이 읽혔는가...";
            g.skill = gmGate;
            g.follower = shadowArcher;
        });

        var gmLiuXun = Gimmick("Gimmick_LiuXun", g =>
        {
            g.gimmickName = "성문을 열어라";
            g.description = "쓰러진 호위를 HP 50% (각성 70%)로 모두 되살리고, 되살아난 호위가 보라 선의 아군에게 곧바로 한 번씩 공격한다. 되살릴 호위가 없으면 살아 있는 호위가 공격한다.";
            g.type = BossGimmickType.Revive;
            g.cancel = BossGimmickCancel.BreakBoss;
            g.cancelHint = "유순을 무너뜨리면 취소";
            g.warnLine = "성문을 열 준비를 하라! 쓰러진 자들도 다시 일으켜라!";
            g.fireLine = "성문을 열어라! 낙성은 아직 무너지지 않았다!";
            g.cancelLine = "성문이... 열리지 않는다...";
            g.skill = gmOpen;
            g.targets = 1;
            g.awakenedTargets = 1;
            g.reviveHpPercent = 50;
            g.awakenedReviveHpPercent = 70;
        });

        Unit("Unit_ZhangRen", "장임", Faction.LiuZhang, 5, ClassType.Infantry, WeaponType.Spear, St(145, 48, 20, 135, 28, 7, 14),
            new[] { zrSignal, zrPierce, zrCut }, new[] { zrGuard, zrVeteran, zrSpur }, "Lancer",
            "유장의 충직한 장수. 낙봉파에 사수들을 숨겨 두었다가 일제히 쏘아 방통을 쓰러뜨렸다. 후열의 궁수들을 지휘해 노린 적을 끝까지 쏘아 맞힌다. 활에 약하다.",
            leader: zrLeader, playable: false, gimmick: gmZhangRen);
        Unit("Unit_YanYan", "엄안", Faction.LiuZhang, 5, ClassType.Infantry, WeaponType.Spear, St(150, 48, 22, 130, 25, 7, 18),
            new[] { yyTaunt, yyHelm, yyHold }, new[] { yyGuard, yyEye, yyFury }, "Knight",
            "파군을 지키던 노장. 사로잡혀서도 \"목을 칠 장군은 있어도 항복할 장군은 없다\"며 굽히지 않았다. 나이에 비해 몸이 날래 누구보다 먼저 움직이고, 다칠수록 부하들이 분발한다. 활에 약하다.",
            leader: yyLeader, playable: false, gimmick: gmYanYan);
        Unit("Unit_HuangQuan", "황권", Faction.LiuZhang, 5, ClassType.Infantry, WeaponType.Sword, St(120, 44, 14, 140, 28, 6, 13),
            new[] { hqPlan, hqTerrain, hqCold }, new[] { hqGate, hqEye, hqEscort }, "Wizard",
            "유장의 책사. 관문 뒤에 서서 방책을 세우고, 전열이 버티는 동안에는 좀처럼 무너지지 않는다. 때를 보아 관문을 열고 한 명에게 병력을 몰아친다. 활에 약하다.",
            leader: hqLeader, playable: false, preferredRow: RowRestriction.BackOnly, gimmick: gmHuangQuan);
        Unit("Unit_LiuXun", "유순", Faction.LiuZhang, 5, ClassType.Infantry, WeaponType.Sword, St(140, 48, 18, 135, 30, 6, 15),
            new[] { ysWall, ysCharge, ysCheer }, new[] { ysYouth, ysSiege, ysFather }, "Knight Templar",
            "유장의 맏아들. 낙성에서 1년 가까이 성을 지켜 내며 유비군을 막았다. 쓰러진 병사도 다시 일으켜 세우는 끈질긴 농성이 특기. 창과 활에 약하다.",
            leader: ysLeader, playable: false, preferredRow: RowRestriction.BackOnly, gimmick: gmLiuXun);

        // ───────── 아군이 쓰는 기술 (12-27, GDD 14.6 기력) ─────────
        // 첫 기술은 기력 0이고 적과 같은 것을 쓴다. ②③은 기력이 드는 만큼 센 아군 전용 (적은 위의 기술을 그대로 쓰므로 여기를 고쳐도 적은 안 바뀐다).
        // 세기 기준 ★: 기력 1 = 1.5배 안팎, 2 = 2배 남짓, 3 = 2.5~3배 이상. 기력이 적게 드는 기술이 앞에 온다. 미축 · 조운 · 다른 장수는 아직 없음 (원래 기술, 기력 0)
        // 경보병
        var aLightInfantry2 = Active("Active_Ally_LightInfantry_Taunt", "도발", "적 하나를 공격한다. 80% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.taunt = true; s.tauntChance = 80; });
        var aLightInfantry3 = Active("Active_Ally_LightInfantry_ShieldBash", "방패 치기", "적 하나를 공격한다. 50% 확률로 기절시킨다.\n공격 배율 " + SkillTier.Describe(220), s =>
        { s.energyCost = 2; s.physicalPower = 220; s.stunChance = 50; });
        AllySkills("Unit_LightInfantry", liStrike, aLightInfantry2, aLightInfantry3);
        // 단창기병
        var aScoutCavalry2 = Active("Active_Ally_ScoutCavalry_GuardCrush", "가드 파괴", "적 하나를 공격한다. 가드를 무시하고, 50% 확률로 가드 불가로 만든다.\n공격 배율 " + SkillTier.Describe(160), s =>
        { s.energyCost = 1; s.physicalPower = 160; s.unguardable = true; s.guardBreakChance = 50; });
        var aScoutCavalry3 = Active("Active_Ally_ScoutCavalry_LanceCharge", "관통 돌격", "적 전열과 후열을 함께 공격한다.\n공격 배율 " + SkillTier.Describe(240), s =>
        { s.energyCost = 3; s.hitsLine = true; s.physicalPower = 240; });
        AllySkills("Unit_ScoutCavalry", spFirst, aScoutCavalry2, aScoutCavalry3);
        // 의용궁병
        var aShortBowman2 = Active("Active_Ally_ShortBowman_WeakSpot", "약점 사격", "적 하나를 공격한다. 무너진 적이면 위력이 2배가 된다.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BrokenFirst; s.physicalPower = 150; s.powerVsBrokenBonus = 100; });
        var aShortBowman3 = Active("Active_Ally_ShortBowman_ArrowRain", "화살비", "적 후열 전원을 공격한다. 맞은 적은 50% 확률로 행동 2번 동안 명중률 -35%p.\n공격 배율 " + SkillTier.Describe(120), s =>
        { s.energyCost = 2; s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 120; s.accuracyDownOnHit = 35; s.accuracyDownChance = 50; });
        AllySkills("Unit_ShortBowman", lbShot, aShortBowman2, aShortBowman3);
        // 곽준
        var aGuoJun2 = Active("Active_Ally_GuoJun_Shout", "관문 함성", "적 전열 전원을 공격한다. 맞은 적마다 70% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(70), s =>
        { s.energyCost = 1; s.hitsWholeRow = true; s.physicalPower = 70; s.taunt = true; s.tauntChance = 70; });
        var aGuoJun3 = Active("Active_Ally_GuoJun_Riposte", "가맹관 역습", "적 하나를 공격한다. 이번 전투에서 아군이 가드한 횟수 1번마다 위력 +10% (최대 +100%).\n공격 배율 " + SkillTier.Describe(280), s =>
        { s.energyCost = 3; s.physicalPower = 280; s.powerPerTeamGuard = 10; s.powerPerTeamGuardMax = 100; });
        AllySkills("Unit_GuoJun", gjTaunt, aGuoJun2, aGuoJun3);
        // 낭인
        var aRonin2 = Active("Active_Ally_Ronin_Vital", "급소 베기", "적 하나를 공격한다. 치명타 확률 +50%\n공격 배율 " + SkillTier.Describe(140), s =>
        { s.energyCost = 1; s.physicalPower = 140; s.critBonus = 50; });
        var aRonin3 = Active("Active_Ally_Ronin_Flurry", "연속 베기", "적 하나를 세 번 공격한다.\n공격 배율 " + SkillTier.Describe(110), s =>
        { s.energyCost = 3; s.hitCount = 3; s.physicalPower = 110; });
        AllySkills("Unit_Ronin", rnInsight, aRonin2, aRonin3);
        // 의무병
        var aMedic2 = Active("Active_Ally_Medic_FirstAid", "응급 처치", "아군 한 명을 " + HealTier.Describe(HealTier.Large) + "시키고, 가장 먼저 걸린 디버프 1개를 없앤다.", s =>
        { s.energyCost = 1; s.physicalPower = 0; s.targetsAlly = true; s.healTargetBySelfHpPercent = HealTier.Large; s.cleanseCount = 1; });
        var aMedic3 = Active("Active_Ally_Medic_Cheer", "기운 북돋기", "아군 한 명을 " + HealTier.Describe(HealTier.Medium) + "시키고, 그 아군의 다음 공격을 2배로 강하게 한다.", s =>
        { s.energyCost = 2; s.physicalPower = 0; s.targetsAlly = true; s.healTargetBySelfHpPercent = HealTier.Medium; s.allyNextAttackUp = 100; });
        AllySkills("Unit_Medic", mdStrike, aMedic2, aMedic3);
        // 탈영병
        var aYellowTurban2 = Active("Active_Ally_YellowTurban_Strike", "몰려 베기", "적 하나를 공격한다. 이번 라운드에 이미 공격받은 적이면 위력 +30%.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.powerVsAttackedBonus = 30; });
        var aYellowTurban3 = Active("Active_Ally_YellowTurban_Cling", "물고 늘어지기", "적 하나를 공격한다. 맞힌 적에게 걸린 디버프마다 40% 확률로 지속이 행동 1번 늘어난다.\n공격 배율 " + SkillTier.Describe(230), s =>
        { s.energyCost = 2; s.physicalPower = 230; s.extendDebuffChance = 40; });
        AllySkills("Unit_YellowTurban", ytSand, aYellowTurban2, aYellowTurban3);
        // 은신처 척후병
        var aHideoutScout2 = Active("Active_Ally_HideoutScout_Ankle", "발목 사격", "적 하나를 공격한다. 맞은 적은 행동 2번 동안 속도 -50%.\n공격 배율 " + SkillTier.Describe(160), s =>
        { s.energyCost = 1; s.usableRow = RowRestriction.BackOnly; s.physicalPower = 160; s.speedDownOnHit = 50; });
        var aHideoutScout3 = Active("Active_Ally_HideoutScout_Smoke", "연막 뿌리기", "적 전열 전원을 공격한다. 맞은 적마다 50% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(100), s =>
        { s.energyCost = 2; s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 100; s.markChance = 50; });
        AllySkills("Unit_HideoutScout", hsShot, aHideoutScout2, aHideoutScout3);
        // 그물 사냥꾼
        var aNetHunter2 = Active("Active_Ally_NetHunter_Prey", "사냥감 노리기", "적 하나를 공격한다. 디버프가 걸린 적이면 위력 +40%.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.usableRow = RowRestriction.BackOnly; s.targetRule = TargetRule.BoundFirst; s.physicalPower = 150; s.powerVsDebuffedBonus = 40; });
        var aNetHunter3 = Active("Active_Ally_NetHunter_WideNet", "큰 그물", "적 전열 전원을 공격한다. 맞은 적마다 35% 확률로 묶인다.\n공격 배율 " + SkillTier.Describe(100), s =>
        { s.energyCost = 2; s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 100; s.bindChance = 35; });
        AllySkills("Unit_NetHunter", nhNet, aNetHunter2, aNetHunter3);
        // 계양 기병
        var aGuiyangCavalry2 = Active("Active_Ally_GuiyangCavalry_Rope", "말 위 찌르기", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(120) + " · 공격 배율 " + SkillTier.Describe(160), s =>
        { s.energyCost = 1; s.accuracyMultiplier = 120; s.physicalPower = 160; });
        var aGuiyangCavalry3 = Active("Active_Ally_GuiyangCavalry_Press", "힘껏 찌르기", "적 하나를 공격한다.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(380), s =>
        { s.energyCost = 3; s.accuracyMultiplier = 80; s.physicalPower = 380; });
        AllySkills("Unit_GuiyangCavalry", gcDrive, aGuiyangCavalry2, aGuiyangCavalry3);
        // 판순병
        var aBanshun2 = Active("Active_Ally_Banshun_Gap", "틈 노리기", "적 하나를 공격한다. 나보다 공격이 높은 적이면 위력 +40%.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.powerVsStrongerBonus = 40; });
        var aBanshun3 = Active("Active_Ally_Banshun_Ambush", "산길 기습", "적 하나를 공격한다. 앞이 뚫린 후열 적이면 위력 +50%.\n공격 배율 " + SkillTier.Describe(200), s =>
        { s.energyCost = 2; s.targetRule = TargetRule.BackFirst; s.physicalPower = 200; s.powerVsOpenBackBonus = 50; });
        AllySkills("Unit_Banshun", bsRock, aBanshun2, aBanshun3);
        // 동주병
        var aDongzhou2 = Active("Active_Ally_Dongzhou_Ranks", "대열 정비", "적 하나를 공격한다. 같은 열의 다른 아군은 각자 다음 행동까지 가드 확률 +30%p.\n공격 배율 " + SkillTier.Describe(140), s =>
        { s.energyCost = 1; s.physicalPower = 140; s.rowGuardUpChance = 30; });
        var aDongzhou3 = Active("Active_Ally_Dongzhou_Sweep", "창 휘두르기", "적 전열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(120), s =>
        { s.energyCost = 2; s.hitsWholeRow = true; s.physicalPower = 120; });
        AllySkills("Unit_Dongzhou", dzWall, aDongzhou2, aDongzhou3);
        // 그림자 사수
        var aShadowArcher2 = Active("Active_Ally_ShadowArcher_Vital", "급소 저격", "적 하나를 공격한다. 치명타 확률 +40%\n공격 배율 " + SkillTier.Describe(210), s =>
        { s.energyCost = 2; s.usableRow = RowRestriction.BackOnly; s.physicalPower = 210; s.critBonus = 40; });
        var aShadowArcher3 = Active("Active_Ally_ShadowArcher_Scatter", "흩뿌려 쏘기", "적 후열 전원을 공격한다.\n공격 배율 " + SkillTier.Describe(170), s =>
        { s.energyCost = 3; s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.wholeRowBackFirst = true; s.physicalPower = 170; });
        AllySkills("Unit_ShadowArcher", saLeg, aShadowArcher2, aShadowArcher3);
        // 산악 도끼병
        var aMountainAxe2 = Active("Active_Ally_MountainAxe_Block", "길 막기", "적 하나를 있는 힘껏 내려친다.\n명중 배율 " + SkillTier.Describe(70) + " · 공격 배율 " + SkillTier.Describe(300), s =>
        { s.energyCost = 2; s.accuracyMultiplier = 70; s.physicalPower = 300; });
        var aMountainAxe3 = Active("Active_Ally_MountainAxe_Finish", "마무리 찍기", "적 하나를 공격한다. 버팀칸이 1칸 남은 적이면 위력 +60%.\n공격 배율 " + SkillTier.Describe(280), s =>
        { s.energyCost = 3; s.physicalPower = 280; s.powerVsLastBreakSlot = 60; });
        AllySkills("Unit_MountainAxe", maChop, aMountainAxe2, aMountainAxe3);
        // 청주병
        var aQingzhou2 = Active("Active_Ally_Qingzhou_FuryBlow", "분노의 일격", "적 하나를 공격한다. 내 HP가 절반 이하면 위력 +50%.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.powerWhenLowHpBonus = 50; });
        var aQingzhou3 = Active("Active_Ally_Qingzhou_Reckless", "막무가내", "적 하나를 공격한다. 가드당하지 않는다.\n강타: 약점으로 맞히면 버팀칸 −2.\n명중 배율 " + SkillTier.Describe(80) + " · 공격 배율 " + SkillTier.Describe(250), s =>
        { s.energyCost = 2; s.unguardable = true; s.heavyBreak = true; s.accuracyMultiplier = 80; s.physicalPower = 250; });
        AllySkills("Unit_Qingzhou", qzCleave, aQingzhou2, aQingzhou3);
        // 추격기병
        var aPursuitCavalry2 = Active("Active_Ally_PursuitCavalry_Dash", "질주 베기", "적 하나를 공격한다. 이 공격으로 적을 쓰러뜨리면 바로 한 번 더 행동한다.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.extraActionOnKill = true; });
        var aPursuitCavalry3 = Active("Active_Ally_PursuitCavalry_Flank", "우회 기습", "적 하나를 공격한다. 앞이 뚫린 후열 적을 먼저 노린다. 선공이면 위력이 더 오른다.\n공격 배율 " + SkillTier.Describe(210), s =>
        { s.energyCost = 2; s.targetRule = TargetRule.BackFirst; s.physicalPower = 210; s.firstStrikePowerBonus = 60; });
        AllySkills("Unit_PursuitCavalry", puCharge, aPursuitCavalry2, aPursuitCavalry3);
        // 궁노병
        var aCrossbow2 = Active("Active_Ally_Crossbow_Mark", "표적 지정", "적 하나를 공격한다. 맞은 적에게 80% 확률로 표식을 건다.\n공격 배율 " + SkillTier.Describe(140), s =>
        { s.energyCost = 1; s.usableRow = RowRestriction.BackOnly; s.physicalPower = 140; s.markChance = 80; });
        var aCrossbow3 = Active("Active_Ally_Crossbow_Curtain", "화살 장막", "적 전열 전원을 공격한다. 맞은 적은 행동 2번 동안 명중률 -35%p.\n공격 배율 " + SkillTier.Describe(110), s =>
        { s.energyCost = 2; s.usableRow = RowRestriction.BackOnly; s.hitsWholeRow = true; s.physicalPower = 110; s.accuracyDownOnHit = 35; });
        AllySkills("Unit_Crossbow", cbVolley, aCrossbow2, aCrossbow3);
        // 호표기
        var aTigerCavalry2 = Active("Active_Ally_TigerCavalry_GuardCharge", "호위 돌격", "적 하나를 공격한다. 80% 확률로 도발한다.\n공격 배율 " + SkillTier.Describe(150), s =>
        { s.energyCost = 1; s.physicalPower = 150; s.taunt = true; s.tauntChance = 80; });
        var aTigerCavalry3 = Active("Active_Ally_TigerCavalry_Trample", "짓밟기", "적 전열 전원을 공격한다. 맞은 적마다 30% 확률로 기절시킨다.\n공격 배율 " + SkillTier.Describe(170), s =>
        { s.energyCost = 3; s.hitsWholeRow = true; s.physicalPower = 170; s.stunChance = 30; });
        AllySkills("Unit_TigerCavalry", hbCharge, aTigerCavalry2, aTigerCavalry3);

        // 고유 패시브 (12-25, GDD 13.1): 유닛마다 하나, 처음부터 늘 켜져 있고 단점이 없다. 보스 장수는 예전처럼 패시브 3개
        Innate("Unit_LightInfantry", liGuard);
        Innate("Unit_ScoutCavalry", spGap);
        Innate("Unit_ShortBowman", lbCover);
        Innate("Unit_GuoJun", gjShield);
        Innate("Unit_MiZhu", mzAid);
        Innate("Unit_ZhaoYun", zyValor);
        Innate("Unit_Ronin", rnParry);
        Innate("Unit_Medic", mdRescue);
        Innate("Unit_YellowTurban", ytHorde);
        Innate("Unit_HideoutScout", hsPop);
        Innate("Unit_NetHunter", nhTight);
        Innate("Unit_GuiyangCavalry", gcChase);
        Innate("Unit_Banshun", bsStep);
        Innate("Unit_Dongzhou", dzBrace);
        Innate("Unit_ShadowArcher", saCover);
        Innate("Unit_MountainAxe", maProp);
        Innate("Unit_Qingzhou", qzRage);
        Innate("Unit_PursuitCavalry", puHunt);
        Innate("Unit_Crossbow", cbBreak);
        Innate("Unit_TigerCavalry", hbEscort);

        BuildPersuadeTalk();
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
              : a is LeaderEffectData l ? l.builderVersion
              : a is BossGimmickData g ? g.builderVersion : 0;
        update = v < DataVersion;
        return a;
    }

    private const string SkillIconDir = "Assets/Art/Icons/Skills";

    /// <summary>기술 카드 그림 (12-27): 기술 이름 → 그림 파일 (UR_Skill_*.png). 여기 없는 기술은 카드가 무기 그림을 쓴다.</summary>
    private static readonly Dictionary<string, string> SkillIconFiles = new Dictionary<string, string>
    {
        { "베고 막기", "Active_LightInfantry_Strike" },
        { "도발", "Active_LightInfantry_Pierce" },
        { "방패 치기", "Active_LightInfantry_ShieldBash" },
        { "갑옷 꿰기", "Active_Spear_FirstThrust" },
        { "가드 파괴", "Active_Scout_Raid" },
        { "관통 돌격", "Active_Spear_LanceCharge" },
        { "정밀 사격", "Active_ShortBow_BackShot" },
        { "약점 사격", "Active_LongBow_WeakSpot" },
        { "화살비", "Active_LongBow_ArrowRain" },
        { "단기 돌파", "Active_ZhaoYun_Charge" },
        { "견제 사격", "Active_MiZhu_Shot" },
        { "격장", "Active_GuoJun_Taunt" },
        { "관문 함성", "Active_GuoJun_Shout" },
        { "가맹관 역습", "Active_GuoJun_Riposte" },
        { "간파", "Active_Ronin_Insight" },
        { "급소 베기", "Active_Ronin_Vital" },
        { "연속 베기", "Active_Ronin_Flurry" },
        { "치유의 일격", "Active_Medic_Strike" },
        { "응급 처치", "Active_Medic_FirstAid" },
        { "기운 북돋기", "Active_Medic_Cheer" },
    };

    private static Sprite SkillIcon(string skillName) =>
        SkillIconFiles.TryGetValue(skillName, out var file) ? LoadSkillIcon(file) : null;

    /// <summary>24×24 기술 그림을 또렷한 픽셀 그림으로 불러온다 (무기 · 방어 · 회유 그림은 전투 씬 빌드가 쓴다).</summary>
    public static Sprite LoadSkillIcon(string file)
    {
        string path = $"{SkillIconDir}/UR_Skill_{file}.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning("[URUnitDataBuilder] 기술 그림이 없습니다: " + path);
            return null;
        }
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.filterMode != FilterMode.Point
            || imp.textureCompression != TextureImporterCompression.Uncompressed)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static ActiveSkillData Active(string file, string name, string desc, System.Action<ActiveSkillData> setup)
    {
        var s = LoadOrCreate<ActiveSkillData>($"{SkillDir}/{file}.asset", out bool update);
        var picture = SkillIcon(name); // 그림도 이름처럼 늘 이 파일을 따른다 (12-27)
        if (s.icon != picture) { s.icon = picture; EditorUtility.SetDirty(s); }
        if (!update)
        {
            // 이름 · 설명은 늘 이 파일을 따른다 (12-23). 수치는 DataVersion 규칙대로 보존
            if (s.skillName != name || s.description != desc) { s.skillName = name; s.description = desc; EditorUtility.SetDirty(s); }
            return s;
        }
        s.skillName = name;
        s.description = desc;
        s.energyCost = 0;
        s.usableRow = RowRestriction.Any;
        s.targetRule = TargetRule.FrontFirst;
        s.physicalPower = 100;
        s.accuracyMultiplier = 100;
        s.hitCount = 1;
        s.heavyBreak = false;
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
        s.delayChance = 0;
        s.powerVsActedBonus = 0;
        s.defenseIgnorePercent = 0;
        s.targetDefenseDamagePercent = 0;
        s.targetDefensePowerCap = 0;
        s.unguardable = false;
        s.wholeRowBackFirst = false;
        s.hitsLine = false;
        s.thrown = false;
        s.powerVsNotActedBonus = 0;
        s.critBonus = 0;
        s.powerVsStatusBonus = 0;
        s.accuracyDownOnHit = 0;
        s.accuracyDownChance = 100;
        s.markChance = 0;
        s.powerVsAttackedBonus = 0;
        s.extendDebuffChance = 0;
        s.speedDownOnHit = 0;
        s.extraActionOnKill = false;
        s.attackUpPerTargetHit = 0;
        s.moraleOnKill = 0;
        s.powerWhenLowHpBonus = 0;
        s.selfGuardUpChance = 0;
        s.evasionUpAfterAttack = 0;
        s.powerVsStrongerBonus = 0;
        s.powerPerSameUnitInRow = 0;
        s.rowGuardUpChance = 0;
        s.powerVsSlowerBonus = 0;
        s.powerVsLastBreakSlot = 0;
        s.followUpClass = ClassType.None;
        s.followUpPower = 60;
        s.healLowestAllyPercent = 0;
        s.allyEvasionUp = 0;
        s.defenseUpAfterAttack = 0;
        s.guardBreakChance = 0;
        s.bindChance = 0;
        s.powerVsBoundBonus = 0;
        s.powerVsDebuffedBonus = 0;
        s.extendBind = false;
        s.releaseBind = false;
        s.powerVsOpenBackBonus = 0;
        s.powerVsBrokenBonus = 0;
        s.targetsAlly = false;
        s.healTargetBySelfHpPercent = 0;
        s.cleanseCount = 0;
        s.allyNextAttackUp = 0;
        s.healLowestBySelfHpPercent = 0;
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
        s.selfGuardReduction = 0;
        s.allyClass = ClassType.Cavalry;
        s.maxValue = 0;
        s.damageFromFasterPercent = 0;
        s.rowDefensePercent = 0;
        s.requireHpAboveHalf = false;
        s.requireEvasionUp = false;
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

    /// <summary>
    /// 고유 패시브를 연결하고 그 패시브의 단점을 없앤다 (수치와 설명의 "단점" 줄). 장점 수치는 건드리지 않으므로 인스펙터에서 고친 값은 남는다.
    /// 위의 Passive(...) 정의에는 예전 단점이 그대로 적혀 있지만, 메뉴를 돌릴 때마다 여기서 지워진다.
    /// </summary>
    private static void Innate(string unitFile, PassiveSkillData p)
    {
        var u = AssetDatabase.LoadAssetAtPath<UnitData>($"{UnitDir}/{unitFile}.asset");
        if (u == null || p == null) { Debug.LogWarning($"[URUnitDataBuilder] 고유 패시브를 연결할 수 없습니다: {unitFile}"); return; }
        p.selfHpPercent = Mathf.Max(0, p.selfHpPercent);
        p.selfAttackPercent = Mathf.Max(0, p.selfAttackPercent);
        p.selfDefensePercent = Mathf.Max(0, p.selfDefensePercent);
        p.selfAccuracyPercent = Mathf.Max(0, p.selfAccuracyPercent);
        p.selfEvasionPercent = Mathf.Max(0, p.selfEvasionPercent);
        p.selfCritPercent = Mathf.Max(0, p.selfCritPercent);
        p.selfSpeedPercent = Mathf.Max(0, p.selfSpeedPercent);
        p.selfGuardChance = Mathf.Max(0, p.selfGuardChance);
        p.selfGuardReduction = Mathf.Max(0, p.selfGuardReduction);
        p.rowDefensePercent = Mathf.Max(0, p.rowDefensePercent);
        p.damageFromFasterPercent = 0;
        int cut = p.description.IndexOf("\n단점:");
        if (cut >= 0) p.description = p.description.Substring(0, cut);
        EditorUtility.SetDirty(p);
        u.innatePassive = p;
        EditorUtility.SetDirty(u);
    }

    /// <summary>아군이 쓰는 액티브 3개를 연결한다 (기력이 적게 드는 것부터). 적은 learnableActives를 그대로 쓴다.</summary>
    private static void AllySkills(string unitFile, params ActiveSkillData[] actives)
    {
        var u = AssetDatabase.LoadAssetAtPath<UnitData>($"{UnitDir}/{unitFile}.asset");
        if (u == null) { Debug.LogWarning($"[URUnitDataBuilder] 아군 기술을 연결할 수 없습니다: {unitFile}"); return; }
        u.allyActives = actives;
        EditorUtility.SetDirty(u);
    }

    /// <summary>정예로 나올 때 부대에 주는 리더 효과를 연결한다.</summary>
    private static void SetElite(UnitData u, LeaderEffectData effect)
    {
        u.eliteEffect = effect;
        EditorUtility.SetDirty(u);
    }

    /// <summary>유닛별 버팀칸 (0 = 일반 3 · 리더 4) · 약점 무기. 보스는 8, 약점 없는 정예(호표기)는 2. (GDD 14.2 · 16장, 정해지지 않은 유닛은 12-17 임시)</summary>
    private static readonly Dictionary<string, (int slots, WeaponType[] weak)> Breaks = new Dictionary<string, (int, WeaponType[])>
    {
        { "Unit_LightInfantry",   (0, new[] { WeaponType.Axe }) },
        { "Unit_ScoutCavalry",    (0, new[] { WeaponType.Spear }) },
        { "Unit_ShortBowman",     (0, new[] { WeaponType.Sword }) },
        { "Unit_ZhaoYun",         (0, new[] { WeaponType.Axe }) },   // 임시
        { "Unit_MiZhu",           (0, new[] { WeaponType.Sword }) }, // 임시
        { "Unit_GuoJun",          (0, new[] { WeaponType.Axe }) },   // 임시
        { "Unit_Ronin",           (0, new[] { WeaponType.Bow }) },   // 임시
        { "Unit_Medic",           (0, new[] { WeaponType.Bow }) },
        { "Unit_Qingzhou",        (0, new[] { WeaponType.Bow }) },
        { "Unit_PursuitCavalry",  (0, new[] { WeaponType.Spear }) },
        { "Unit_CaoRen",          (8, new[] { WeaponType.Spear }) }, // 보스 (궁수를 잡은 뒤 창으로)
        { "Unit_CaoHong",         (8, new[] { WeaponType.Spear }) }, // 보스 (창으로 기병 줄이기)
        { "Unit_ZhangLiao",       (8, new[] { WeaponType.Spear }) }, // 보스 (호위부터 잡아 사기를 되찾고 창으로)
        { "Unit_XiahouDun",       (8, new[] { WeaponType.Bow }) },   // 보스 (활에 약하지만 화살 반격 → 무너졌을 때 활로)
        { "Unit_Crossbow",        (0, new[] { WeaponType.Sword }) },
        { "Unit_TigerCavalry",    (2, new WeaponType[0]) },          // 약점 없음 → 버팀칸 2 (치명타 · 사기 붕괴로만)
        { "Unit_YellowTurban",    (0, new[] { WeaponType.Spear }) },
        { "Unit_HideoutScout",    (0, new[] { WeaponType.Sword }) },
        { "Unit_BanditChief",     (8, new[] { WeaponType.Spear, WeaponType.Bow }) }, // 보스
        // 형남 4군 (12-23, GDD 16.7)
        { "Unit_NetHunter",       (0, new[] { WeaponType.Sword }) },
        { "Unit_GuiyangCavalry",  (0, new[] { WeaponType.Spear }) },
        { "Unit_ChenYing",        (8, new[] { WeaponType.Spear }) }, // 보스
        // 유장군 (12-19, GDD 16.4~16.6)
        { "Unit_Banshun",         (0, new[] { WeaponType.Bow }) },
        { "Unit_Dongzhou",        (0, new[] { WeaponType.Bow }) },
        { "Unit_ShadowArcher",    (0, new[] { WeaponType.Sword }) },
        { "Unit_MountainAxe",     (0, new[] { WeaponType.Spear }) },
        { "Unit_ZhangRen",        (8, new[] { WeaponType.Bow }) },   // 보스
        { "Unit_YanYan",          (8, new[] { WeaponType.Bow }) },   // 보스
        { "Unit_HuangQuan",       (8, new[] { WeaponType.Bow }) },   // 보스
        { "Unit_LiuXun",          (8, new[] { WeaponType.Spear, WeaponType.Bow }) },   // 보스
    };

    /// <summary>이미 만든 유닛의 이름이 oldName일 때 이름과 설명만 바꾼다 (수치는 그대로).</summary>
    private static void RefreshText(UnitData u, string oldName, string newName, string description)
    {
        if (u.unitName != oldName) return;
        u.unitName = newName;
        u.description = description;
        EditorUtility.SetDirty(u);
    }

    private static UnitData Unit(string file, string name, Faction faction, int cost, ClassType cls, WeaponType weapon, UnitStats stats,
        ActiveSkillData[] actives, PassiveSkillData[] passives, string artPrefix, string description,
        LeaderEffectData leader = null, bool playable = true, int defaultPassive = 0, RowRestriction preferredRow = RowRestriction.Any,
        BossGimmickData gimmick = null)
    {
        var u = LoadOrCreate<UnitData>($"{UnitDir}/{file}.asset", out bool update);
        // 무너짐 (GDD 14.2): 버팀칸 · 약점 무기. 수치 버전과 따로 — 비어 있거나(처음) 수치를 덮어쓸 때만 채운다
        if (Breaks.TryGetValue(file, out var br) && (update || u.breakSlots <= 0 || u.weaknesses == null))
        {
            u.breakSlots = br.slots > 0 ? br.slots : (leader != null ? 4 : 3);
            u.weaknesses = br.weak;
        }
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
            u.preferredRow = preferredRow;
            u.isLeader = leader != null;
            u.leaderEffect = leader;
            u.bossGimmick = gimmick;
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

        // 회유 성격 (GDD 19장): 수치 버전과 따로, 늘 표대로
        u.personality = Personalities.TryGetValue(file, out var per) ? per : Personality.Loyalty;

        // 이미지가 비어 있을 때만 채운다
        if (u.idleFrames == null || u.idleFrames.Length == 0) u.idleFrames = LoadFrames(FindArt(artPrefix, "Idle"));
        if (u.attackFrames == null || u.attackFrames.Length == 0) u.attackFrames = LoadFrames(FindArt(artPrefix, "Attack"));
        if (u.walkFrames == null || u.walkFrames.Length == 0) u.walkFrames = LoadFrames(FindArt(artPrefix, "Walk"));
        if (u.idleFrames == null || u.idleFrames.Length == 0)
            Debug.LogWarning($"[URUnitDataBuilder] {name}: {ArtDir}/{artPrefix}-Idle.png 그림이 없습니다.");
        EditorUtility.SetDirty(u);
        return u;
    }

    // ─────────────────────────────────────────────────────────────
    // 회유 (GDD 19장): 유닛 성격 · 성격마다 질문과 답
    // ─────────────────────────────────────────────────────────────

    /// <summary>유닛 성격. 표에 없으면 의리.</summary>
    private static readonly Dictionary<string, Personality> Personalities = new Dictionary<string, Personality>
    {
        { "Unit_LightInfantry",  Personality.Loyalty },
        { "Unit_ShortBowman",    Personality.Homeland },
        { "Unit_ScoutCavalry",   Personality.Valor },
        { "Unit_Ronin",          Personality.Wealth },
        { "Unit_Medic",          Personality.Homeland },
        { "Unit_Qingzhou",       Personality.Wealth },
        { "Unit_PursuitCavalry", Personality.Ambition },
        { "Unit_Crossbow",       Personality.Timid },
        { "Unit_TigerCavalry",   Personality.Loyalty },
        { "Unit_YellowTurban",   Personality.Wealth },
        { "Unit_HideoutScout",   Personality.Timid },
        { "Unit_NetHunter",      Personality.Homeland },
        { "Unit_GuiyangCavalry", Personality.Valor },
        { "Unit_ChenYing",       Personality.Ambition },
        { "Unit_Banshun",        Personality.Homeland },
        { "Unit_Dongzhou",       Personality.Loyalty },
        { "Unit_ShadowArcher",   Personality.Ambition },
        { "Unit_MountainAxe",    Personality.Valor },
        // 장수 (지금은 회유 불가, 나중에 쓸 수 있게)
        { "Unit_ZhaoYun", Personality.Loyalty }, { "Unit_MiZhu", Personality.Wealth }, { "Unit_GuoJun", Personality.Loyalty },
        { "Unit_CaoRen", Personality.Loyalty }, { "Unit_CaoHong", Personality.Wealth }, { "Unit_XiahouDun", Personality.Valor },
        { "Unit_ZhangLiao", Personality.Valor }, { "Unit_BanditChief", Personality.Wealth }, { "Unit_ZhangRen", Personality.Loyalty },
        { "Unit_YanYan", Personality.Valor }, { "Unit_HuangQuan", Personality.Loyalty }, { "Unit_LiuXun", Personality.Homeland },
    };

    private static PersuadeQuestion Q(string question, string like, string neutral, string dislike) => new PersuadeQuestion
    {
        question = question,
        answers = new[]
        {
            new PersuadeAnswer { text = like, effect = 25 },
            new PersuadeAnswer { text = neutral, effect = 0 },
            new PersuadeAnswer { text = dislike, effect = -25 },
        },
    };

    /// <summary>회유 대화 데이터를 (다시) 만든다. 문장은 여기 표가 원본 — 질문을 더하려면 Q(...) 줄을 늘린다.</summary>
    private static void BuildPersuadeTalk()
    {
        URBuildUtil.EnsureFolder(PersuadeDir);
        var d = LoadOrCreate<PersuadeTalkData>(PersuadeTalkPath, out _);
        d.fullLine = "더 이상 나를 받아줄 수 없나 보네. 그럼 이만 물러날게.";
        d.likeReaction = "마음이 움직인 것 같다!";
        d.neutralReaction = "별 반응이 없다.";
        d.dislikeReaction = "표정이 굳었다…";
        d.talks = new[]
        {
            new PersonalityTalk { personality = Personality.Loyalty, name = "의리",
                successLine = "…너라면 믿어 보겠다.", failLine = "주인을 버릴 순 없다!",
                questions = new[]
                {
                    Q("주인을 버리고 너희 편에 서라고? 그런 자를 너는 믿겠나?",
                      "주인이 아니라 사람을 보고 따르라는 거다.", "믿고 말고는 나중 일이다.", "배신은 처음이 어렵지, 두 번째는 쉽다."),
                    Q("우리 대장은 나를 거두어 준 사람이다. 그 은혜는 어쩌고?",
                      "은혜는 살아서도 갚을 수 있다. 여기서 죽으면 끝이다.", "그건 네가 정할 일이다.", "은혜? 너를 이 싸움에 내몬 사람인데?"),
                    Q("너희 리더는 부하를 버리지 않는 사람인가?",
                      "쓰러진 병사도 업고 돌아오는 분이다.", "싸워 보면 알게 될 거다.", "쓸모 있는 동안은 버리지 않지."),
                } },
            new PersonalityTalk { personality = Personality.Wealth, name = "재물",
                successLine = "좋아, 거래 성립이다.", failLine = "남는 게 없는 장사군.",
                questions = new[]
                {
                    Q("나를 데려가면 뭘 줄 건데?",
                      "군자금에서 넉넉히 챙겨 주지.", "밥은 굶기지 않겠다.", "목숨을 살려 주는 걸로 충분하지 않나?"),
                    Q("거기 녹봉은 제때 나오나?",
                      "이기는 군대는 늘 제때 준다.", "사정 봐 가면서 나온다.", "돈 이야기는 천하가 평정된 뒤에 하자."),
                    Q("너희 편이 되면 내 몫은 얼마나 되지?",
                      "전리품은 공에 맞게 나눠 받는다.", "몫은 그때그때 다르다.", "욕심이 많구나."),
                } },
            new PersonalityTalk { personality = Personality.Valor, name = "용맹",
                successLine = "좋다! 네 깃발 아래에서 싸우마.", failLine = "말로는 나를 꺾을 수 없다!",
                questions = new[]
                {
                    Q("강한 자 밑에서만 싸운다. 너는 강한가?",
                      "지금 이 싸움판을 보면 알 텐데.", "강한지는 몰라도 지지는 않는다.", "싸움은 피할 수 있으면 피하는 게 좋지."),
                    Q("너희 편에 가면 앞장서서 싸울 수 있나?",
                      "가장 험한 자리를 맡기겠다.", "자리는 상황 봐서 정한다.", "뒤에서 쉬엄쉬엄 해도 된다."),
                    Q("칼을 섞던 상대에게 고개를 숙이라는 건가?",
                      "숙이라는 게 아니다. 같이 더 큰 적과 붙자는 거다.", "고개는 숙이지 않아도 된다.", "졌으면 숙여야지."),
                } },
            new PersonalityTalk { personality = Personality.Timid, name = "겁",
                successLine = "사, 살려만 줘… 따라갈게.", failLine = "히익… 싫어, 못 믿겠어!",
                questions = new[]
                {
                    Q("나… 나는 죽고 싶지 않아. 너희 편에 가면 살 수 있어?",
                      "우리 뒤에 있으면 아무도 손 못 댄다.", "싸움터에 안전한 곳은 없다.", "살고 싶으면 더 열심히 싸워야지."),
                    Q("거기 가면 맨 앞에 세우는 거 아니지?",
                      "처음엔 뒤에서 지켜보기만 해도 된다.", "실력 봐서 자리를 정하지.", "새로 온 자가 앞에 서는 법이다."),
                    Q("우리 대장이 알면 나를 가만두지 않을 거야…",
                      "이제 우리가 너를 지켜 준다.", "그건 네가 각오할 일이다.", "그럼 지금 여기서 끝낼까?"),
                } },
            new PersonalityTalk { personality = Personality.Ambition, name = "출세",
                successLine = "좋아, 네 밑에서 이름을 날려 보지.", failLine = "너희 밑에선 앞날이 안 보여.",
                questions = new[]
                {
                    Q("평생 졸병으로 살 생각은 없다. 너희 편에선 올라갈 수 있나?",
                      "공을 세우면 누구든 장수가 될 수 있다.", "노력하면 길은 있겠지.", "졸병이 졸병이지 뭘."),
                    Q("내 이름을 천하에 알릴 기회가 있을까?",
                      "곧 천하가 뒤집힐 싸움이 있다. 거기서 알려라.", "기회는 스스로 만드는 거다.", "이름보다 목숨을 챙겨라."),
                    Q("너희 리더는 부하의 공을 알아주나?",
                      "공은 반드시 상으로 돌아온다.", "알아줄 때도 있고 아닐 때도 있지.", "공은 윗사람 몫이다."),
                } },
            new PersonalityTalk { personality = Personality.Homeland, name = "고향",
                successLine = "…가족을 생각하면, 따르는 게 낫겠군.", failLine = "고향을 등질 수는 없다.",
                questions = new[]
                {
                    Q("고향에 두고 온 가족이 있다. 너희 편이 되면 가족은 어떻게 되나?",
                      "전쟁이 끝나면 꼭 돌려보내 주겠다.", "그건 나도 장담 못 한다.", "가족은 잊어라. 이제 여기가 집이다."),
                    Q("이 땅은 내 고향이다. 너희는 이 땅을 짓밟으러 온 거냐?",
                      "이 땅 사람들을 지키러 왔다.", "지나가는 길일 뿐이다.", "이긴 자가 땅의 주인이다."),
                    Q("싸움이 끝나면 고향에 돌아가도 되나?",
                      "언제든 돌아가도 좋다.", "끝나 봐야 알겠지.", "한 번 들어오면 나갈 수 없다."),
                } },
        };
        EditorUtility.SetDirty(d);
    }

    private static BossGimmickData Gimmick(string file, System.Action<BossGimmickData> setup)
    {
        var g = LoadOrCreate<BossGimmickData>($"{GimmickDir}/{file}.asset", out bool update);
        if (!update) return g;
        g.targets = 1;
        g.awakenedTargets = 1;
        g.awakenedCounterBonus = 30;
        g.firstWarnRound = 2;
        g.restRounds = 2;
        g.follower = null;
        g.skill = null;
        g.reviveHpPercent = 50;
        g.awakenedReviveHpPercent = 70;
        g.bossHpPercent = 100;
        g.followerGuardPercent = 0;
        g.callTimes = 0;
        g.rageSkill = null;
        g.rideGuardPercent = 0;
        g.rideFollowerGuardPercent = 0;
        g.alternateSkills = false;
        g.ropeNeed = 3;
        g.ropeFalls = 2;
        g.halveBreakOnWarn = true;
        setup(g);
        g.builderVersion = DataVersion;
        EditorUtility.SetDirty(g);
        return g;
    }

    /// <summary>"{prefix}-{kind}*.png" 중 첫 번째 (예: Lancer-Walk02.png, Archer-Attack01.png).</summary>
    private static string FindArt(string prefix, string kind)
    {
        // "Orc|Soldier" = 앞의 그림이 있으면 그것, 없으면 뒤의 그림 (그림 팩에서 아직 안 가져온 임시 그림)
        if (prefix.Contains("|"))
        {
            foreach (var one in prefix.Split('|'))
            {
                var f = FindArt(one, kind);
                if (f != null) return f;
            }
            return null;
        }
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
