using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnicornRogue;

/// <summary>
/// [Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기]
///
/// Assets/Data/Waves/Wave_01_Xinye.asset — "조조의 신야 침공" (208년) 5전투 웨이브를 만든다.
/// Assets/Data/Waves/Wave_02_BanditHideout.asset — "산적 은신처 소탕" 5전투 웨이브 (탈영병 · 은신처 척후병, 보스 산적두목).
///   (위 두 웨이브는 예전 시나리오. 지금은 메인 화면에서 고를 수 없고 보관만 한다. 웨이브 씬 testWave로는 쓸 수 있다)
/// Assets/Data/Campaign/Campaign_Main.asset — 천하 지도 구성: 땅 20곳 (붙은 땅 · 수비 · 출신 유닛) + 적 세력 (조조군 · 유장군 · 형남 4군).
///   신야 = 산적 토벌 (정찰 · 공략 · 두목), 적 땅마다 정찰 (3전투) · 공략 (5전투) (Wave_Land_*), 큰 세력의 장수전 · 본거지전 = Wave_Cao_*_Boss · Wave_Liu_*_Boss.
/// Assets/Data/Waves/Wave_PR_Shu_1~4.asset — PR 유비 편 20전투 (12-23). Campaign_Main의 prStories에 순서대로 연결.
///   · 전투마다 나올 수 있는 병과 목록과 인원수를 정하고, 칸마다 병과를 무작위로 뽑는다 (보스만 고정 자리).
///   · 5번째 = 보스: 조인 부대 / 조홍 부대 중 하나.
///   · 배경: Assets/Art/Backgrounds/Plains_Loop.png (가로로 이어지는 그림)
/// 먼저 1번(유닛 데이터)을 실행해야 한다.
/// 이미 있는 웨이브는 DataVersion보다 낮을 때만 덮어쓴다 (그 뒤 인스펙터에서 고친 구성은 보존).
/// </summary>
public static class URWaveDataBuilder
{
    public const string WaveDir = "Assets/Data/Waves";
    public const string Wave01Path = WaveDir + "/Wave_01_Xinye.asset";
    public const string Wave02Path = WaveDir + "/Wave_02_BanditHideout.asset";
    /// <summary>예전 시나리오 웨이브 (보관용)</summary>
    public static readonly string[] AllWavePaths = { Wave01Path, Wave02Path };

    public const string CampaignDir = "Assets/Data/Campaign";
    public const string CampaignPath = CampaignDir + "/Campaign_Main.asset";
    public const string CaoS1BossPath = WaveDir + "/Wave_Cao_S1_Boss.asset";
    public const string CaoS2BossPath = WaveDir + "/Wave_Cao_S2_Boss.asset";
    public const string LiuS1BossPath = WaveDir + "/Wave_Liu_S1_Boss.asset";
    public const string LiuS2BossPath = WaveDir + "/Wave_Liu_S2_Boss.asset";
    /// <summary>산적 토벌 1~3단계의 바탕 웨이브 (5전투). PR 유비 편 첫 단계와 캠페인 1단계 두목전이 여기서 전투를 가져온다</summary>
    public static readonly string[] HomeBanditPaths =
    {
        WaveDir + "/Wave_Home_Bandit_1.asset", WaveDir + "/Wave_Home_Bandit_2.asset", WaveDir + "/Wave_Home_Bandit_3.asset",
    };
    /// <summary>캠페인 신야 산적: 단계 · 길마다 웨이브 하나 (12-25, 정찰 · 공략 · 두목)</summary>
    public static string HomeRoutePath(int level, string route) => $"{WaveDir}/Wave_Home_Bandit_T{level}_{route}.asset";
    /// <summary>캠페인 신야 산적 버전 (올리면 길 웨이브 · 보상만 다시 덮어쓴다)</summary>
    public const int HomeRouteDataVersion = 3; // 12-25: 길 2개 (정찰 3전투 · 공략 5전투), 경계도 5 · 이전: 길 3 · 4 · 5전투, 마지막 전투 = 정예
    /// <summary>PR 유비 편 4단계 웨이브 (12-23): 산적 → 형남 4군 → 유장군 1단계 → 유장군 2단계</summary>
    public static readonly string[] PrShuPaths =
    {
        WaveDir + "/Wave_PR_Shu_1.asset", WaveDir + "/Wave_PR_Shu_2.asset", WaveDir + "/Wave_PR_Shu_3.asset", WaveDir + "/Wave_PR_Shu_4.asset",
    };
    /// <summary>PR 이야기 웨이브 버전 (올리면 이 웨이브들만 다시 덮어쓴다)</summary>
    public const int PrDataVersion = 8; // 12-24: 진응 보스전 = 계양 기병 2 + 그물 사냥꾼 2, 그물 매복 = 경보병 · 계양 기병 · 그물 사냥꾼 · 이전: 12-24: 산적두목 보스전 부하 고정 (탈영병 + 은신처 척후병 2), 두목은 후열
    /// <summary>산적 토벌 웨이브 버전 (올리면 이 웨이브들만 다시 덮어쓴다)</summary>
    public const int HomeDataVersion = 7; // 12-24: 1단계 보스전 = 산적두목 + 탈영병 + 은신처 척후병 2 고정, 두목은 후열
    /// <summary>천하 지도 · 조조군 웨이브 버전 (올리면 이것들만 다시 덮어쓴다)</summary>
    public const int CampaignDataVersion = 8;
    public const string BackgroundPath = "Assets/Art/Backgrounds/Plains_Loop.png";
    public const int DataVersion = 3;
    /// <summary>산적 은신처 소탕 웨이브만의 버전 (올리면 이 웨이브만 다시 덮어쓴다)</summary>
    public const int BanditDataVersion = 5;
    /// <summary>배경 높이 = 화면 높이 (카메라 크기 6 → 12 유닛)</summary>
    private const float BackgroundWorldHeight = 12f;

    [MenuItem("Tools/Unicorn Rogue/2. 웨이브 데이터 만들기", priority = 3)]
    public static void Build()
    {
        URBuildUtil.EnsureFolder(WaveDir);
        var bg = PrepareBackground();

        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(Wave01Path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, Wave01Path);
        }

        if (create || wave.builderVersion < DataVersion)
        {
            var pursuit = U("Unit_PursuitCavalry");
            var qingzhou = U("Unit_Qingzhou");
            var infantry = U("Unit_LightInfantry");
            var spear = U("Unit_ScoutCavalry");
            var bow = U("Unit_ShortBowman");
            var caoRen = U("Unit_CaoRen");
            var caoHong = U("Unit_CaoHong");
            if (pursuit == null || caoRen == null || caoHong == null)
            {
                Debug.LogError("[URWaveDataBuilder] 유닛 데이터가 없습니다. 먼저 Tools > Unicorn Rogue > 1. 유닛 데이터 만들기를 실행하세요.");
                return;
            }

            // 진형 칸: 0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래)
            // 무작위 병과: 자리는 스킬에 맞춰 자동 (추격기병 = 전열, 의용궁병 = 후열).
            // 추격기병 패시브 1 = 보병 사냥, 의용궁병 2 = 연계 사격 (0 = 군수 보급, 1 = 방패 뒤 사격). 숫자 = 잘 나오는 정도
            RandomUnitEntry[] xinyePool(bool withQingzhou) => withQingzhou
                ? new[] { R(pursuit, 1, 3), R(qingzhou, 0, 2), R(infantry, 0, 2), R(spear, 0, 2), R(bow, 2, 2) }
                : new[] { R(pursuit, 1, 3), R(infantry, 0, 2), R(spear, 0, 2), R(bow, 2, 2) };
            wave.waveName = "조조의 신야 침공";
            wave.introText = "208년, 조조의 대군이 남쪽으로 내려온다.\n그 선봉이 유비가 머무는 신야로 향하고 있다.";
            wave.clearText = "조조군의 선봉을 물리쳤다!\n신야는 잠시 숨을 돌린다… (웨이브 클리어)";
            wave.battles = new[]
            {
                Battle("전투 1", false, 3, 4, xinyePool(false),
                    F("추격기병 선봉대", "조조군의 추격기병대가 흙먼지를 일으키며 나타났다!"),
                    F("기병 정찰대", "조조군의 기병 정찰대가 길을 막아섰다!")),
                Battle("전투 2", false, 3, 4, xinyePool(true),
                    F("청주병 돌격대", "청주병을 앞세운 조조군 돌격대가 나타났다!"),
                    F("기마 사수대", "말 위에서 창을 겨눈 조조군 기마대가 나타났다!")),
                Battle("전투 3", false, 4, 5, xinyePool(true),
                    F("혼성대", "청주병과 추격기병이 함께 밀려온다!"),
                    F("추격기병 삼대", "추격기병 여러 부대가 한꺼번에 몰아친다!")),
                Battle("전투 4", false, 5, 5, xinyePool(true),
                    F("본대 전위", "조조군 본대가 가깝다! 적이 겹겹이 늘어섰다!"),
                    F("혼성 기병 선봉", "단창기병과 추격기병이 섞인 조조군 선봉이 나타났다!")),
                // 보스는 정해진 자리, 나머지 칸은 무작위
                Battle("보스: 조조군 선봉장", true, 6, 6, xinyePool(true),
                    F("조인 부대", "조조의 사촌 조인이 철벽 같은 방진을 이끌고 나타났다!",
                        null, E(caoRen, 0)),
                    F("조홍 부대", "조조의 사촌 조홍이 기병대를 이끌고 돌진해 온다!",
                        null, null, null, E(caoHong, 0))),
            };
            wave.builderVersion = DataVersion;
        }
        else Debug.Log("[URWaveDataBuilder] 웨이브가 이미 최신이라 적 구성은 그대로 둡니다.");

        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
        BuildBanditWave(bg);
        BuildCampaign(bg);
        AssetDatabase.SaveAssets();
        Debug.Log("[URWaveDataBuilder] 웨이브 · 천하 지도 데이터 준비 완료 — 다음: 3. 메인 화면 씬, 4. 전투 씬, 5. 천하 지도 씬");
    }

    /// <summary>"산적 은신처 소탕": 탈영병 · 은신처 척후병 위주, 보스 = 산적두목.</summary>
    private static void BuildBanditWave(Sprite bg)
    {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(Wave02Path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, Wave02Path);
        }

        if (create || wave.builderVersion < BanditDataVersion)
        {
            var turban = U("Unit_YellowTurban");
            var scout = U("Unit_HideoutScout");
            var chief = U("Unit_BanditChief");
            var ronin = U("Unit_Ronin");
            if (turban == null || scout == null || chief == null || ronin == null)
            {
                Debug.LogError("[URWaveDataBuilder] 탈영병 · 은신처 척후병 · 산적두목 · 낭인 데이터가 없습니다. 먼저 1. 유닛 데이터 만들기를 실행하세요.");
                return;
            }

            // 진형 칸: 0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래). 척후병의 사격은 후열 전용이라 자동으로 후열.
            // 숫자 = 잘 나오는 정도 (낭인은 드물게)
            var pool12 = new[] { R(turban, -1, 3), R(scout, -1, 2) };
            var pool34 = new[] { R(turban, -1, 3), R(scout, -1, 2), R(ronin, 0, 1) };
            wave.waveName = "산적 은신처 소탕";
            wave.introText = "떠돌던 산적들이 산속 은신처에 모여 마을을 털고 있다.\n은신처로 가는 산길에 들어선다.";
            wave.clearText = "산적두목을 쓰러뜨리고 은신처를 소탕했다!\n마을에 평화가 돌아온다… (웨이브 클리어)";
            wave.battles = new[]
            {
                Battle("전투 1", false, 2, 3, pool12,
                    F("산길 순찰조", "험상궂은 산적들이 길을 막아선다!"),
                    F("길목 감시조", "수풀 속에서 척후병이 활을 겨누고 있다!")),
                Battle("전투 2", false, 3, 4, pool12,
                    F("약탈대", "마을을 털고 돌아가던 산적 무리와 마주쳤다!"),
                    F("매복조", "바위 뒤에 숨어 있던 척후병들이 화살을 날린다!")),
                Battle("전투 3", false, 4, 5, pool34,
                    F("은신처 외곽 경비", "은신처 외곽을 지키는 산적 무리가 나타났다!"),
                    F("궁수 매복", "절벽 위에서 척후병들이 일제히 활을 당긴다!")),
                Battle("전투 4", false, 5, 6, pool34,
                    F("은신처 정문", "은신처 정문 앞에 산적들이 빽빽하게 늘어섰다!"),
                    F("두목 친위대", "두목을 지키는 친위대가 앞을 가로막는다!")),
                // 보스는 후열 가운데 (부하들 뒤에 숨는다, 12-24), 나머지 칸은 무작위
                Battle("보스: 산적두목", true, 6, 6, pool34,
                    F("산적두목 본대", "곰 같은 덩치의 산적두목이 부하들 뒤에 숨어 소리를 지른다!",
                        null, null, null, null, E(chief, 0)),
                    F("산적두목 궁수대", "산적두목이 부하들을 앞세워 은신처 앞을 막아선다!",
                        null, null, null, null, E(chief, 0))),
            };
            wave.builderVersion = BanditDataVersion;
        }
        else Debug.Log("[URWaveDataBuilder] 산적 은신처 소탕 웨이브가 이미 최신이라 적 구성은 그대로 둡니다.");

        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
    }

    // ─────────────────────────────────────────────────────────────
    // 천하 지도: 조조군 (1단계 · 2단계, 단계마다 일반 3전투 + 보스)
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// 내 영토 산적 토벌 1~3단계: 5전투 (잡병 4번 → 산적두목). 탈영병 · 은신처 척후병 · 산적두목만 나온다.
    /// 뒤 전투일수록 · 단계가 오를수록 적이 많아지고 스킬이 섞인다 (보스전 두목 포함 4명 → 4명 → 6명).
    /// </summary>
    private static WaveData[] BuildHomeWaves(Sprite bg)
    {
        var turban = U("Unit_YellowTurban");
        var scout = U("Unit_HideoutScout");
        var chief = U("Unit_BanditChief");
        if (turban == null || scout == null || chief == null)
        {
            Debug.LogError("[URWaveDataBuilder] 탈영병 · 은신처 척후병 · 산적두목 데이터가 없습니다. 먼저 1. 유닛 데이터 만들기를 실행하세요.");
            return null;
        }
        HomePools(out var basic, out var mixed, out var full);
        return new[]
        {
            // 잡병 전투 1~4: { 최소, 최대 } 인원 + 풀
            HomeWave(HomeBanditPaths[0], bg, 1, chief,
                new[] { basic, basic, basic, mixed }, new[] { 2, 2, 3, 3 }, new[] { 2, 3, 3, 4 }, basic, 4),
            HomeWave(HomeBanditPaths[1], bg, 2, chief,
                new[] { basic, basic, mixed, mixed }, new[] { 2, 3, 3, 4 }, new[] { 3, 3, 4, 4 }, mixed, 4),
            HomeWave(HomeBanditPaths[2], bg, 3, chief,
                new[] { mixed, mixed, full, full }, new[] { 3, 4, 4, 5 }, new[] { 4, 4, 5, 5 }, full, 6),
        };
    }

    /// <summary>산적 병과 풀: 쉬움 (basic) → 스킬 섞임 (mixed) → 모두 (full).</summary>
    private static void HomePools(out RandomUnitEntry[] basic, out RandomUnitEntry[] mixed, out RandomUnitEntry[] full)
    {
        var turban = U("Unit_YellowTurban");
        var scout = U("Unit_HideoutScout");
        // 액티브 번호: 탈영병 0 모래 뿌리기 · 1 몰려 베기 / 척후병 0 표식 사격 · 1 발목 사격 · 2 연막 뿌리기
        // 패시브 번호: 탈영병 1 인해전술 · 0 모래 바람 / 척후병 0 숨어 쏘기 / 두목 0 광폭
        // 척후병 스킬은 후열 전용이라 자동으로 후열. 숫자 = 잘 나오는 정도
        basic = new[] { RA(turban, 0, 1, 3), RA(scout, 0, 0, 2) };
        mixed = new[] { RA(turban, 0, 1, 3), RA(turban, 1, 0, 1), RA(scout, 0, 0, 2), RA(scout, 1, 0, 1) };
        full = new[] { RA(turban, 0, 1, 3), RA(turban, 1, 0, 2), RA(scout, 0, 0, 2), RA(scout, 1, 0, 1), RA(scout, 2, 0, 1) };
    }

    /// <summary>산적 잡병 전투의 등장 글 (마을 길목 → 산채 순서).</summary>
    private static EnemyFormation[][] HomeNormals() => new[]
    {
        new[] { F("산적 무리", "험상궂은 산적들이 마을 길목을 막아선다!"),
                F("숲속 매복", "수풀 속에서 척후병이 활을 겨누고 있다!") },
        new[] { F("약탈 무리", "마을을 털던 산적들이 무기를 들고 달려든다!"),
                F("고갯길 매복", "고갯길 바위 뒤에서 산적들이 튀어나온다!") },
        new[] { F("산길 초소", "산채로 가는 길목을 산적들이 지키고 있다!"),
                F("계곡 매복", "계곡 위에서 화살이 쏟아진다!") },
        new[] { F("산채 외곽", "산채 울타리 앞에 산적들이 모여 있다!"),
                F("산채 망루", "망루 위 척후병들이 활시위를 당긴다!") },
        new[] { F("산채 안마당", "산채 안마당에서 산적들이 한꺼번에 쏟아져 나온다!"),
                F("산채 창고지기", "빼앗은 재물을 쌓아 둔 창고 앞을 산적들이 막아선다!") },
    };

    // ─────────────────────────────────────────────────────────────
    // 캠페인 신야 산적 (12-25, GDD 12.15): 단계마다 정찰 · 공략 + 두목
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// 신야 산적: 1단계 → 2단계 → 평정한 뒤 (두목 없음, 군자금만).
    ///   정찰 (3전투) = 기본 유닛만, 조합 · 정예 없음. 레벨을 올리거나 군자금을 모을 때, 부대가 위험할 때.
    ///   공략 (5전투) = 손발이 맞는 조합, 마지막 전투는 정예 2명이 이끈다. 2단계는 처음부터 조합이고 일반 전투에도 정예가 가끔 섞인다.
    ///   두목전: 2단계는 몰매 표적이 2명.
    /// </summary>
    private static CampaignStage[] BuildHomeStages(Sprite bg, WaveData[] bases)
    {
        HomePools(out var basic, out var mixed, out var full);
        var turban = U("Unit_YellowTurban");
        var scout = U("Unit_HideoutScout");
        var chief = U("Unit_BanditChief");
        // 액티브 번호: 탈영병 0 모래 뿌리기 · 1 몰려 베기 / 척후병 0 표식 사격 · 1 발목 사격 · 2 연막 뿌리기
        EnemyUnitEntry Turban(int active = 0) => new EnemyUnitEntry { unit = turban, activeIndex = active, passiveIndex = -1 };
        EnemyUnitEntry Scout(int active = 0) => new EnemyUnitEntry { unit = scout, activeIndex = active, passiveIndex = -1 };
        var normals = HomeNormals();
        // 잡병 전투 i (0부터): 무작위 병과. combos = 손발이 맞는 조합 (한 부대가 무작위로 뽑히고 남는 칸은 풀로 채움), elites = 정예가 가끔 섞임
        WaveBattle Mob(int i, int lo, int hi, RandomUnitEntry[] pool, bool combos = false, bool elites = false)
        {
            var list = normals[i % normals.Length].ToList();
            if (combos)
            {
                list = new List<EnemyFormation>
                {
                    F("표식 사냥조", "척후병이 활을 겨누자 탈영병들이 달려들 채비를 한다!", null, Turban(1), null, null, Scout()),
                    F("연막 매복조", "연기가 피어오르더니 산적들이 튀어나온다!", null, Turban(1), null, null, Scout(2)),
                };
                if (elites) list.Add(F("정예가 이끄는 무리", "유난히 날랜 탈영병 하나가 무리를 이끌고 나타났다!", null, Turban(1).Elite(), null));
            }
            return Battle($"전투 {i + 1}", false, lo, hi, pool, list.ToArray());
        }
        // 공략의 마지막 전투: 정예가 이끄는 부대
        WaveBattle LastSiege(int i, int lo, int hi, RandomUnitEntry[] pool) => Battle($"전투 {i + 1}", false, lo, hi, pool,
            F("산채 창고지기", "빼앗은 재물을 쌓아 둔 창고 앞을 정예 산적들이 막아선다!", null, Turban(1).Elite(), null, null, Scout().Elite(), null));

        // 1단계의 길 전투들 (평정한 뒤에도 같은 구성)
        WaveBattle[] Scout1() => new[] { Mob(0, 2, 2, basic), Mob(1, 2, 3, basic), Mob(2, 2, 3, basic) };
        WaveBattle[] Siege1() => new[] { Mob(0, 2, 2, basic), Mob(1, 2, 3, basic), Mob(2, 3, 3, basic, true), Mob(3, 3, 3, mixed, true), LastSiege(4, 3, 3, basic) };
        // 2단계 (정예는 두 번째 전투부터 셋 중 하나꼴)
        WaveBattle[] Scout2() => new[] { Mob(0, 3, 3, mixed), Mob(1, 3, 3, mixed), Mob(2, 3, 4, mixed) };
        WaveBattle[] Siege2() => new[] { Mob(0, 3, 3, mixed, true), Mob(1, 3, 4, mixed, true, true), Mob(2, 4, 4, mixed, true, true), Mob(3, 4, 4, mixed, true, true), LastSiege(4, 4, 5, mixed) };
        // 2단계 두목전: 부하 4명 고정 (표적이 둘이라 둘씩 나뉘어 친다)
        var boss2 = Battle("보스: 산적두목", true, 5, 5, null,
            F("산적두목 본대", "산적두목이 더 많은 부하를 끌고 돌아왔다!", Turban(), null, Turban(1), Scout(), E(chief, 0), Scout()));
        boss2.candidates[0].fixedSlots = true;

        return new[]
        {
            HomeStageOf(1, bg, Scout1(), Siege1(), bases[0].battles.First(b => b.isBoss), false),
            HomeStageOf(2, bg, Scout2(), Siege2(), boss2, false),
            HomeStageOf(3, bg, Scout1(), Siege1(), null, true),
        };
    }

    /// <summary>산적 토벌 한 단계의 길 둘 + 두목전. calm = 평정한 뒤: 두목 없이 군자금만. ★ 임시 수치: 군자금 80 · 200, 경험치 60 · 130 (첫 레벨업 = 80)</summary>
    private static CampaignStage HomeStageOf(int level, Sprite bg, WaveBattle[] scouts, WaveBattle[] sieges, WaveBattle boss, bool calm)
    {
        string Name(string route) => calm ? $"남은 산적 ({route})" : $"산적 토벌 {level}단계 ({route})";
        int Exp(int e) => calm ? 0 : e;
        RewardBook[] Books(params RewardBook[] b) => calm ? new RewardBook[0] : b;
        var stage = new CampaignStage
        {
            routes = new[]
            {
                new CampaignRoute
                {
                    label = "정찰", battleGold = 20, clearGold = 20, battleExp = Exp(15), clearExp = Exp(15), noCards = calm,
                    wave = HomeRouteWave(HomeRoutePath(level, "Scout"), bg, Name("정찰"),
                        "마을 길목에 산적 몇이 나타났다는 소식이다.\n빠르게 쫓아내고 돌아오자.", "마을 길목의 산적을 쫓아냈다!", scouts),
                },
                new CampaignRoute
                {
                    label = "공략", battleGold = 25, clearGold = 75, battleExp = Exp(15), clearExp = Exp(55), merit = calm ? 0 : 3, noCards = calm,
                    betterLastReward = true, defenseDown = 2, levelRises = true,
                    clearBooks = Books(Book(ClassType.Archer, 1), Book(ClassType.Infantry, 1)),
                    wave = HomeRouteWave(HomeRoutePath(level, "Siege"), bg, Name("공략"),
                        "산적들이 빼앗은 재물을 깊은 산채에 쌓아 두었다고 한다.\n먼 길이지만 산채까지 들어가 되찾아 온다.", "산채를 털고 빼앗긴 재물을 되찾았다!", sieges),
                },
            },
        };
        // 예전 길 (짧음 · 중간 · 김)의 파일 정리 (이 메뉴가 만들었던 것만)
        foreach (var old in OldRoutes) AssetDatabase.DeleteAsset(HomeRoutePath(level, old));
        if (boss == null) AssetDatabase.DeleteAsset(HomeRoutePath(level, "Boss")); // 3단계 두목전은 없어졌다 (이 메뉴가 만들었던 파일만 정리)
        if (boss == null) return stage; // 두목전이 비어 있으면 평정한 뒤로 본다 (CampaignProgress.IsHomeCalm)
        stage.bossRoute = new CampaignRoute
        {
            label = "두목", battleGold = 25, clearGold = 275, battleExp = 50, clearExp = 20, merit = 5,
            bossExtraTargets = level >= 2 ? 1 : 0,
            clearBooks = new[] { Book(ClassType.Infantry, 2), Book(ClassType.Archer, 1) },
            wave = HomeRouteWave(HomeRoutePath(level, "Boss"), bg, $"산적두목 토벌 {level}단계",
                level == 1 ? "잇따른 토벌에 화가 난 산적두목이 직접 부하를 이끌고 나섰다.\n두목을 쓰러뜨리러 간다."
                    : "달아났던 산적두목이 부하를 더 모아 돌아왔다.\n이번에야말로 끝을 낸다.",
                level == 1 ? "산적두목을 쓰러뜨렸다! 두목은 피를 흘리며 산속으로 달아났다…" : "산적두목을 완전히 물리쳤다! 신야에 평화가 돌아왔다.", new[] { boss }),
        };
        return stage;
    }

    private static readonly string[] OldRoutes = { "Short", "Mid", "Long" };

    private static RewardBook Book(ClassType c, int count) => new RewardBook { bookClass = c, count = count };

    private static WaveData HomeRouteWave(string path, Sprite bg, string name, string intro, string clear, WaveBattle[] battles) =>
        RouteWave(path, HomeRouteDataVersion, bg, name, intro, clear, battles);

    /// <summary>길 웨이브 하나. 버전이 최신이면 구성은 그대로 둔다.</summary>
    private static WaveData RouteWave(string path, int version, Sprite bg, string name, string intro, string clear, WaveBattle[] battles)
    {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, path);
        }
        if (create || wave.builderVersion < version)
        {
            wave.waveName = name;
            wave.introText = intro;
            wave.clearText = clear;
            wave.battles = battles;
            wave.builderVersion = version;
        }
        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
        return wave;
    }

    /// <summary>산적 토벌 한 단계. 잡병 전투마다 pools/mins/maxs, bossCount = 보스전 인원 (두목 포함).</summary>
    private static WaveData HomeWave(string path, Sprite bg, int level, UnitData chief,
        RandomUnitEntry[][] pools, int[] mins, int[] maxs, RandomUnitEntry[] poolBoss, int bossCount)
    {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, path);
        }
        if (create || wave.builderVersion < HomeDataVersion)
        {
            wave.waveName = $"영토 내 산적 토벌 {level}단계";
            wave.introText = level == 1
                ? "우리 영토 안 산골 마을에 산적 떼가 숨어들어 백성을 괴롭히고 있다는 소식이다.\n산적을 몰아내러 간다."
                : "쫓겨났던 산적들이 더 큰 무리를 지어 다시 영토 안으로 숨어들었다.\n산적을 몰아내러 간다.";
            wave.clearText = "산적두목을 쓰러뜨리고 영토 안의 산적을 몰아냈다!";
            var normals = HomeNormals();
            // 1단계 (PR 유비 편 5번째 전투)는 부하 고정 (12-24): 전열 탈영병 + 후열 은신처 척후병 2. 2 · 3단계는 무작위 부하
            var turban = level == 1 ? E(U("Unit_YellowTurban"), 0) : null;
            var scout = level == 1 ? E(U("Unit_HideoutScout"), 0) : null;
            wave.battles = new[]
            {
                Battle("전투 1", false, mins[0], maxs[0], pools[0], normals[0]),
                Battle("전투 2", false, mins[1], maxs[1], pools[1], normals[1]),
                Battle("전투 3", false, mins[2], maxs[2], pools[2], normals[2]),
                Battle("전투 4", false, mins[3], maxs[3], pools[3], normals[3]),
                Battle("보스: 산적두목", true, bossCount, bossCount, poolBoss,
                    F("산적두목 본대", "곰 같은 덩치의 산적두목이 부하들 뒤에 숨어 소리를 지른다!",
                        null, turban, null, scout, E(chief, 0), scout),
                    F("산채 앞 진지", "산적두목이 부하들을 앞세워 산채 앞을 막아선다!",
                        null, turban, null, scout, E(chief, 0), scout)),
            };
            wave.builderVersion = HomeDataVersion;
        }
        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
        return wave;
    }

    private static void BuildCampaign(Sprite bg)
    {
        var homes = BuildHomeWaves(bg);
        var pursuit = U("Unit_PursuitCavalry");
        var qingzhou = U("Unit_Qingzhou");
        var infantry = U("Unit_LightInfantry");
        var spear = U("Unit_ScoutCavalry");
        var bow = U("Unit_ShortBowman");
        var caoRen = U("Unit_CaoRen");
        var caoHong = U("Unit_CaoHong");
        var crossbow = U("Unit_Crossbow");
        var tiger = U("Unit_TigerCavalry");
        var xiahouDun = U("Unit_XiahouDun");
        var zhangLiao = U("Unit_ZhangLiao");
        if (zhangLiao == null || pursuit == null || qingzhou == null || caoRen == null || caoHong == null || crossbow == null || tiger == null || xiahouDun == null)
        {
            Debug.LogError("[URWaveDataBuilder] 조조군 유닛 데이터가 없습니다. 먼저 1. 유닛 데이터 만들기를 실행하세요.");
            return;
        }

        // 진형 칸: 0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래)
        var s1Boss = CampaignWave(CaoS1BossPath, bg, "조조군 선봉장",
            "조조군 선봉장이 직접 군을 이끌고 나왔다는 소식이다.\n이 싸움을 이기면 조조군 깊숙이 들어갈 수 있다.",
            "조조군의 선봉장을 물리쳤다!",
            Battle("보스: 조조군 선봉장", true, 6, 6, null,
                // 조인 '방패 뒤의 화살' (GDD 16.3): 고정 편성. 경보병 = 방패 막기, 궁노병 = 방패 뒤 엄호
                Boss(F("조인 부대", "조인: \"내 궁수들이 있는 한, 이 방진은 무너지지 않는다.\"",
                        EP(infantry, 0), EP(caoRen, 0, 1), EP(infantry, 0),
                        EP(crossbow, 0), null, EP(crossbow, 0)),
                    "조인(각성): \"호표기까지 내주셨다. 이번엔 한 발짝도 물러서지 않는다.\"",
                    EP(infantry, 0, 1).Elite(), EP(caoRen, 0, 1, 2), EP(infantry, 0, 1).Elite(),
                    EP(crossbow, 0), EP(tiger, 1), EP(crossbow, 0)),
                // 조홍 '기마 군단' (GDD 16.3): 고정 편성. 추격기병 = 보병 사냥, 궁노병 = 표적 지정만 · 기세 꺾기
                Boss(F("조홍 부대", "조홍: \"표식이 오르면 달려라! 한 놈도 놓치지 마라!\"",
                        EP(pursuit, 1), EP(caoHong, 0, 1), EP(pursuit, 1),
                        EP(pursuit, 1), EP(crossbow, 1).Only(1), null),
                    "조홍(각성): \"호표기가 뒤를 맡는다. 전군, 끝까지 쫓아라!\"",
                    EP(pursuit, 0, 1).Elite(), EP(caoHong, 0, 1, 2), EP(pursuit, 0, 1).Elite(),
                    EP(pursuit, 1), EP(crossbow, 1).Only(1), EP(tiger, 1))));

        // 본거지: 하후돈 · 장료 (12-17)
        var s2Boss = CampaignWave(CaoS2BossPath, bg, "허창 결전",
            "허창 성문 앞. 조조군 최후의 정예가 기다리고 있다.\n이기면 조조군은 무너진다.",
            "허창을 함락했다!",
            Battle("보스: 허창 수비대장", true, 6, 6, null,
                // 하후돈 '정면 돌파' (GDD 16.3): 고정 편성. 전열 청주병 = 분노, 후열 호표기 = 호위
                Boss(F("하후돈 부대", "하후돈: \"화살 따위로 이 하후돈을 멈출 수 있을 것 같으냐!\"",
                        EP(qingzhou, 1), EP(xiahouDun, 0, 1), EP(qingzhou, 1),
                        EP(tiger, 1), null, EP(tiger, 1)),
                    "하후돈(각성): \"눈 하나를 잃었어도 아직 하나가 남았다! 전군, 정면으로 밀어붙여라!\"",
                    EP(qingzhou, 1, 2).Elite().Enraged(15), EP(xiahouDun, 0, 1, 2), EP(qingzhou, 1, 2).Elite().Enraged(15),
                    EP(tiger, 1), EP(qingzhou, 1, 2).Elite().Enraged(15), EP(tiger, 1)),
                // 장료 '공포의 돌격대' (GDD 16.3): 고정 편성. 추격기병 = 빠르지만 약한 호위 (쓰러뜨리면 사기 +2), 궁노병 = 기세 꺾기
                Boss(F("장료 부대", "장료: \"요래! 요래! 장료가 왔다! 겁먹은 놈부터 베어라!\"",
                        EP(pursuit, 1), EP(zhangLiao, 0, 1), EP(pursuit, 1),
                        EP(crossbow, 1), EP(tiger, 1), null),
                    "장료(각성): \"이번에도 내 이름만 듣고 도망칠 테냐? 전군, 쉬지 말고 몰아쳐라!\"",
                    EP(pursuit, 0, 1).Elite(), EP(zhangLiao, 0, 1, 2), EP(pursuit, 0, 1).Elite(),
                    EP(crossbow, 1, 2).Elite(), EP(tiger, 1), EP(crossbow, 1, 2).Elite())));

        // ───────── 유장군 (12-19, GDD 16.4~16.6: 지연 + 회피, 유비 시작 기준 가장 쉬운 세력) ─────────
        var banshun = U("Unit_Banshun");
        var dongzhou = U("Unit_Dongzhou");
        var shadow = U("Unit_ShadowArcher");
        var mtAxe = U("Unit_MountainAxe");
        var zhangRen = U("Unit_ZhangRen");
        var yanYan = U("Unit_YanYan");
        var huangQuan = U("Unit_HuangQuan");
        var liuXun = U("Unit_LiuXun");
        if (liuXun == null || banshun == null || dongzhou == null || shadow == null || mtAxe == null || zhangRen == null || yanYan == null || huangQuan == null)
        {
            Debug.LogError("[URWaveDataBuilder] 유장군 유닛 데이터가 없습니다. 먼저 1. 유닛 데이터 만들기를 실행하세요.");
            return;
        }
        if (U("Unit_ChenYing") == null || U("Unit_NetHunter") == null || U("Unit_GuiyangCavalry") == null)
        {
            Debug.LogError("[URWaveDataBuilder] 형남 유닛 데이터가 없습니다. 먼저 1. 유닛 데이터 만들기를 실행하세요.");
            return;
        }
        var l1Boss = CampaignWave(LiuS1BossPath, bg, "유장군 장수",
            "유장군의 장수가 직접 군을 이끌고 나왔다.\n이 싸움을 이기면 성도로 가는 길이 열린다.",
            "유장군의 장수를 물리쳤다!",
            Battle("보스: 유장군 장수", true, 5, 6, null,
                // 장임 '낙봉파 매복' (GDD 16.4~16.6, 기믹 14.5): 그림자 사수를 먼저
                Boss(F("장임 부대", "장임: \"이 산길은 너희의 무덤이 될 것이다. 사수들, 자리를 지켜라.\"",
                        EP(banshun, 0), EP(zhangRen, 0, 1), EP(banshun, 0),
                        EP(shadow, 0), null, EP(shadow, 0)),
                    "장임(각성): \"이번엔 둘을 노린다. 화살을 아끼지 마라!\"",
                    EP(banshun, 0, 1).Elite(), EP(zhangRen, 0, 1, 2), EP(banshun, 0, 1).Elite(),
                    EP(shadow, 0), EP(shadow, 0, 1).Elite(), EP(shadow, 0)),
                // 엄안 '항복하는 장군은 없다': 빠른 노장, 예고 라운드 안에 무너뜨리기
                Boss(F("엄안 부대", "엄안: \"늙었다고 얕보지 마라. 파군은 이 엄안이 지킨다!\"",
                        EP(dongzhou, 0), EP(yanYan, 0, 1), EP(banshun, 0),
                        EP(shadow, 0), null, EP(shadow, 0)),
                    "엄안(각성): \"몇 번을 와도 같다. 이 늙은이는 물러서지 않는다!\"",
                    EP(dongzhou, 0, 2).Elite(), EP(yanYan, 0, 1, 2), EP(dongzhou, 0, 2).Elite(),
                    EP(shadow, 0), EP(shadow, 0, 1).Elite(), EP(shadow, 0))));

        // 본거지: 황권 또는 유순
        var l2Boss = CampaignWave(LiuS2BossPath, bg, "성도 결전",
            "성도 앞 마지막 관문. 유장군의 책사가 기다리고 있다.\n이기면 유장군은 무너진다.",
            "성도를 함락했다!",
            Battle("보스: 성도 수비", true, 5, 6, null,
                // 황권 '관문 역습': 전열이 있으면 버팀칸 피해 절반 → 관통 돌격 · 사기 붕괴
                Boss(F("황권 부대", "황권: \"이 관문은 쉽게 열리지 않는다. 열릴 때는 너희가 무너질 때다.\"",
                        EP(dongzhou, 0), EP(mtAxe, 0), EP(dongzhou, 0),
                        EP(shadow, 0), EP(huangQuan, 0, 1), null),
                    "황권(각성): \"계책은 이미 다 세워 두었다. 관문 위의 사수들도 함께 친다.\"",
                    EP(dongzhou, 0, 2).Elite(), EP(mtAxe, 0, 2).Elite(), EP(dongzhou, 0, 2).Elite(),
                    EP(shadow, 0), EP(huangQuan, 0, 1, 2), EP(shadow, 0)),
                // 유순 '성문을 열어라': 쓰러진 호위가 되살아나 곧바로 공격 → 예고 동안 유순을 무너뜨리기
                Boss(F("유순 부대", "유순: \"낙성은 1년을 버텼다. 너희가 몇 번을 쓰러뜨려도 우리는 다시 일어선다.\"",
                        EP(dongzhou, 0), EP(banshun, 0), EP(dongzhou, 0),
                        EP(shadow, 0), EP(liuXun, 0, 1), null),
                    "유순(각성): \"성문 안의 병사들이 모두 깨어 있다. 몇 번이든 다시 일어선다!\"",
                    EP(dongzhou, 0, 2), EP(mtAxe, 0, 2), EP(banshun, 0, 1).Elite(),
                    EP(shadow, 0), EP(liuXun, 0, 1, 2), EP(shadow, 0, 1).Elite())));

        var campaign = AssetDatabase.LoadAssetAtPath<CampaignData>(CampaignPath);
        bool create = campaign == null;
        if (create)
        {
            URBuildUtil.EnsureFolder(CampaignDir);
            campaign = ScriptableObject.CreateInstance<CampaignData>();
            AssetDatabase.CreateAsset(campaign, CampaignPath);
        }
        if (create || campaign.builderVersion < CampaignDataVersion)
        {
            campaign.playerRegionName = "신야";
            campaign.playerMapPosition = new Vector2(520f, 640f);
            campaign.clearText = "모든 적 세력을 멸망시켰다!\n천하가 우리 손에 들어왔다. (게임 클리어)";
            campaign.factions = new[]
            {
                new CampaignFaction
                {
                    factionName = "조조군", rulerName = "조조", regionName = "허창",
                    mapPosition = new Vector2(840f, 360f),
                },
                new CampaignFaction
                {
                    factionName = "유장군", rulerName = "유장", regionName = "성도",
                    mapPosition = new Vector2(220f, 380f),
                    bookClass = ClassType.Infantry,
                },
            };
            campaign.builderVersion = CampaignDataVersion;
        }
        else Debug.Log("[URWaveDataBuilder] 천하 지도 데이터가 이미 최신이라 그대로 둡니다.");
        // 천하 지도의 땅 (12-25): 아직 땅이 없으면 한 번만 채운다. 고치려면 데이터 파일에서 고치고 5번 메뉴
        if (campaign.playerLands == null || campaign.playerLands.Length == 0)
        {
            campaign.playerLands = new[] { "신야" };
            campaign.playerMapPosition = new Vector2(739f, 449f);
        }
        SetLands(campaign, "조조군", CaoCapital, "허창", "낙양", "업", "진양", "북평", "북해", "하비");
        SetLands(campaign, "유장군", new Vector2(364f, 515f), "성도", "강주", "건녕");
        // 신야 산적 (12-25): 길 웨이브 · 보상. 버전이 오르거나 빠진 것이 있을 때만 다시 채운다
        if (homes != null)
        {
            var stages = BuildHomeStages(bg, homes);
            if (campaign.homeStagesVersion < HomeRouteDataVersion || campaign.homeStages == null || campaign.homeStages.Length != stages.Length
                || campaign.homeStages.Where((x, i) => stages[i].bossRoute.wave != null && (x == null || x.bossRoute == null || x.bossRoute.wave == null)).Any()
                || campaign.homeStages.Any(x => x == null || x.routes == null || x.routes.Length == 0 || x.routes.Any(q => q == null || q.wave == null)))
            {
                campaign.homeStages = stages;
                campaign.homeStagesVersion = HomeRouteDataVersion;
            }
        }
        AddJingnan(campaign);
        AddDisplayFactions(campaign);
        RenameLands(campaign);
        FillLands(campaign, bg, s1Boss, s2Boss, l1Boss, l2Boss);
        FillAbsorbedLands(campaign, bg, s1Boss);
        FillCampaignRules(campaign);
        FillEvents(campaign);
        SetMapColors(campaign);
        // PR 이야기 (단계 순서만 연결하므로 늘 새로 넣는다)
        if (homes != null)
            campaign.prStories = new[] { BuildShuStory(bg, homes[0], l1Boss, l2Boss) };
        EditorUtility.SetDirty(campaign);
    }

    // ─────────────────────────────────────────────────────────────
    // 형남 4군 (12-25): 길 둘 → 진응. 편성은 PR 유비 편의 형남 4군과 같은 것을 쓴다
    // ─────────────────────────────────────────────────────────────

    /// <summary>형남 4군 길 웨이브만의 버전 (올리면 길 구성 · 보상을 다시 덮어쓴다)</summary>
    public const int JingnanDataVersion = 2;
    private const string JingnanName = "형남 4군";
    private static string JingnanPath(string route) => $"{WaveDir}/Wave_Jingnan_{route}.asset";

    // 남은 자리에는 산적도 섞인다 (12-23): 척후병 표식 + 사냥감 노리기, 산적 구간에서 놓친 유닛을 회유할 기회
    private static RandomUnitEntry[] JnPool() => new[]
    {
        R(U("Unit_NetHunter"), -1, 2), R(U("Unit_GuiyangCavalry"), -1, 2), R(U("Unit_LightInfantry"), -1, 2),
        R(U("Unit_YellowTurban"), -1, 1), R(U("Unit_HideoutScout"), -1, 1),
    };
    private static EnemyUnitEntry JnHunter() => E(U("Unit_NetHunter"), -1); // 일반 적: 패시브는 레벨로 열린다
    private static EnemyUnitEntry JnRider() => E(U("Unit_GuiyangCavalry"), -1);
    private static EnemyFormation JnNet() => F("그물 매복", "보병이 길을 막은 사이, 숲에서 그물 달린 화살이 날아온다!", E(U("Unit_LightInfantry"), -1), null, JnRider(), null, JnHunter());
    private static EnemyFormation JnDrive() => F("계양 몰이꾼", "계양 기병들이 밧줄을 휘두르며 양쪽에서 몰아온다!", JnRider(), null, JnRider(), null, JnHunter());
    private static EnemyFormation JnWood() => F("숲속 사냥꾼들", "나무 사이로 그물을 든 사냥꾼들이 이쪽을 노린다!", null, JnRider(), null, JnHunter(), null, JnHunter());

    /// <summary>진응 '그물줄' (GDD 14.5): 고정 편성. 사냥꾼과 기병이 묶으면 그물줄도 한 단계 조여든다</summary>
    private static WaveBattle JnBoss()
    {
        var hunter = U("Unit_NetHunter");
        var rider = U("Unit_GuiyangCavalry");
        var chenYing = U("Unit_ChenYing");
        return Battle("보스: 계양의 장수", true, 6, 6, JnPool(),
            Boss(F("진응 부대", "진응: \"조범 태수의 명이다. 이 비차로 네놈들을 사냥해 주마!\"",
                    EP(rider, 1), EP(chenYing, 0, 1), EP(rider, 1),
                    EP(hunter, 0), null, EP(hunter, 1)),
                "진응(각성): \"이번엔 셋을 한꺼번에 잡는다. 그물을 펼쳐라!\"",
                EP(rider, 0, 1).Elite(), EP(chenYing, 0, 1, 2), EP(rider, 0, 1).Elite(),
                EP(hunter, 0), EP(hunter, 0, 2).Elite(), EP(hunter, 1)));
    }

    /// <summary>천하 지도에 형남 4군을 넣는다 (없을 때만).</summary>
    private static void AddJingnan(CampaignData campaign)
    {
        if (campaign.factions.Any(f => f.factionName == JingnanName)) return;
        campaign.factions = campaign.factions.Append(new CampaignFaction
        {
            factionName = JingnanName, rulerName = "조범", regionName = "장사",
            mapPosition = new Vector2(724f, 640f),
            lands = new[] { "장사" },
            bookClass = ClassType.Cavalry,
        }).ToArray();
    }

    /// <summary>지도에 표시만 하는 세력 (12-26, 사용자): 유닛과 장수를 만들면 displayOnly를 끄고 싸움을 채운다. 얼굴은 임시로 다른 유닛의 그림을 빌린다. 없을 때만 넣는다.</summary>
    private static void AddDisplayFactions(CampaignData campaign)
    {
        void Add(string faction, string ruler, string face, Color color, Vector2 capital, params string[] lands)
        {
            if (campaign.factions.Any(f => f.factionName == faction)) return;
            campaign.factions = campaign.factions.Append(new CampaignFaction
            {
                factionName = faction, rulerName = ruler, regionName = lands[0], color = color, mapPosition = capital, lands = lands,
                displayOnly = true, rulerUnit = U(face),
            }).ToArray();
        }
        Add("마등군", "마등", "Unit_PursuitCavalry", new Color(0.5f, 0.33f, 0.2f), new Vector2(300f, 230f), "무위");
        Add("장로군", "장로", "Unit_NetHunter", new Color(0.2f, 0.6f, 0.62f), new Vector2(545f, 432f), "한중");
        Add("손권군", "손권", "Unit_ZhangLiao", new Color(0.78f, 0.2f, 0.2f), new Vector2(1080f, 490f), "건업", "시상", "회계");
        Add("사섭군", "사섭", "Unit_Medic", new Color(0.93f, 0.55f, 0.7f), new Vector2(745f, 800f), "교지");
    }

    /// <summary>형남의 길 둘 + 진응. ★ 임시 수치: 군자금 · 경험치는 신야보다 한 단계 위</summary>
    private static CampaignStage JingnanStage(Sprite bg)
    {
        WaveBattle Mob(int i, int count, params EnemyFormation[] list) => Battle($"전투 {i}", false, count, count, JnPool(), list);
        // 공략의 마지막 전투: 정예 2명이 이끄는 부대 (신야와 같은 방식)
        var lastSiege = Mob(5, 5, F("계양 창고 수비대", "군량 창고 앞을 계양의 정예들이 막아선다!", null, JnRider().Elite(), null, null, JnHunter().Elite(), null));
        foreach (var old in OldRoutes) AssetDatabase.DeleteAsset(JingnanPath(old)); // 예전 길의 파일 정리
        return new CampaignStage
        {
            enemyLevel = JingnanEnemyLevel,
            routes = new[]
            {
                new CampaignRoute
                {
                    label = "정찰", battleGold = 25, clearGold = 35, battleExp = 25, clearExp = 25,
                    wave = RouteWave(JingnanPath("Scout"), JingnanDataVersion, bg, "형남 4군 (정찰)",
                        "형남 4군의 정찰대가 우리 땅을 엿보고 있다.\n가볍게 부딪쳐 기세를 꺾고 돌아온다.", "형남 4군의 정찰대를 쫓아냈다!",
                        new[]
                        {
                            Mob(1, 3, F("국경 정찰조", "형남 4군의 정찰조가 숲 가장자리에서 튀어나온다!")),
                            Mob(2, 4, F("순찰 무리", "말발굽 소리와 함께 형남의 순찰 무리가 다가온다!")),
                            Mob(3, 4, F("정찰대 본대", "흩어졌던 정찰대가 다시 모여 길을 막는다!")),
                        }),
                },
                new CampaignRoute
                {
                    label = "공략", battleGold = 30, clearGold = 100, battleExp = 25, clearExp = 75, merit = 5,
                    betterLastReward = true, defenseDown = 2, levelRises = true,
                    clearBooks = new[] { Book(ClassType.Cavalry, 2), Book(ClassType.Archer, 1) },
                    wave = RouteWave(JingnanPath("Siege"), JingnanDataVersion, bg, "형남 4군 (공략)",
                        "계양 깊숙이 형남 4군의 군량 창고가 있다고 한다.\n먼 길이지만 성공하면 얻는 것이 크다.", "계양의 군량 창고를 빼앗았다!",
                        new[] { Mob(1, 4, JnNet(), JnDrive()), Mob(2, 4, JnDrive(), JnWood()), Mob(3, 5, JnNet(), JnWood()), Mob(4, 5, JnNet(), JnDrive(), JnWood()), lastSiege }),
                },
            },
            bossRoute = new CampaignRoute
            {
                label = "진응", battleGold = 30, clearGold = 370, battleExp = 70, clearExp = 30, merit = 10, bossStep = JingnanBossStep,
                clearBooks = new[] { Book(ClassType.Cavalry, 2), Book(ClassType.Infantry, 1), Book(ClassType.Archer, 1) },
                wave = RouteWave(JingnanPath("Boss"), JingnanDataVersion, bg, "계양 결전",
                    "거듭된 싸움에 계양의 장수 진응이 직접 비차를 들고 나섰다.\n이기면 형남 4군이 우리 땅이 된다.",
                    "진응을 쓰러뜨렸다! 형남 4군이 우리에게 문을 열었다.", new[] { JnBoss() }),
            },
        };
    }

    // ─────────────────────────────────────────────────────────────
    // 땅 20곳 (12-26, GDD 12.2): 붙은 땅 · 수비 · 출신 유닛 · 적 땅의 정찰 · 공략 · 장수전
    // ─────────────────────────────────────────────────────────────

    /// <summary>땅 데이터 버전 (올리면 땅 목록 · 적 땅의 보상을 다시 덮어쓴다)</summary>
    public const int LandsVersion = 2; // 2 = 땅 특성
    /// <summary>적 땅의 정찰 · 공략 웨이브 버전 (올리면 편성을 다시 덮어쓴다)</summary>
    public const int LandWaveVersion = 1;

    /// <summary>
    /// 땅마다 수비와 붙은 땅 (양쪽 중 한쪽에만 적어도 된다). 순서 = URCampaignMapArt.RegionNames.
    /// 지도 그림 (Map_RegionIndex)에서 실제로 맞닿은 곳. 아주 조금 닿는 신야-장안 · 강주-강하 · 강주-교지는 뺐다.
    /// </summary>
    private static readonly (string name, int defense, string neighbors)[] LandTable =
    {
        ("북평", 3, "진양 업"),
        ("진양", 3, "북평 업 낙양 장안 무위"),
        ("업", 4, "북평 진양 북해 허창 낙양"),
        ("북해", 3, "업 하비 허창"),
        ("하비", 3, "북해 허창 건업"),
        ("허창", 5, "업 북해 하비 낙양 신야 강하 건업"),
        ("낙양", 4, "진양 업 허창 장안 신야"),
        ("장안", 5, "진양 낙양 무위 한중"),
        ("무위", 3, "진양 장안 한중 성도"),
        ("한중", 4, "장안 무위 신야 성도 강주"),
        ("신야", 5, "허창 낙양 한중 강주 강하"),
        ("성도", 5, "무위 한중 강주 건녕"),
        ("강주", 4, "한중 신야 성도 건녕 장사"),
        ("건녕", 4, "성도 강주 교지"),
        ("강하", 3, "허창 신야 장사 건업 시상"),
        ("장사", 5, "강주 강하 시상 교지"),
        ("건업", 4, "하비 허창 강하 회계 시상"),
        ("회계", 3, "건업 시상 교지"),
        ("시상", 3, "강하 장사 건업 회계 교지"),
        ("교지", 3, "건녕 장사 회계 시상"),
    };

    /// <summary>땅마다 출신 유닛 (나머지는 나중에 채운다)</summary>
    private static UnitData[] OriginsOf(string land)
    {
        switch (land)
        {
            case "신야": return new[] { U("Unit_YellowTurban"), U("Unit_HideoutScout") };
            case "장사": return new[] { U("Unit_NetHunter"), U("Unit_GuiyangCavalry") };
            case "강주": return new[] { U("Unit_Banshun") };
            case "건녕": return new[] { U("Unit_MountainAxe"), U("Unit_ShadowArcher") };
            case "성도": return new[] { U("Unit_Dongzhou") };
            case "북해": return new[] { U("Unit_Qingzhou") };
            case "북평": return new[] { U("Unit_PursuitCavalry") };
            case "업": return new[] { U("Unit_Crossbow") };
            case "허창": return new[] { U("Unit_TigerCavalry") };
            default: return new UnitData[0];
        }
    }

    /// <summary>땅 특성 (★ 숫자는 임시). 본거지 · 신야 · 장사 · 빈 땅은 아직 없다.</summary>
    private static LandTrait TraitOf(string land)
    {
        switch (land)
        {
            case "낙양": return new LandTrait { traitName = "불탄 옛 도읍", effectText = "모든 유닛 회피 −20", evasion = -20 };
            case "진양": return new LandTrait { traitName = "험한 고원", effectText = "디버프 확률 +20%p", debuffChance = 20 };
            case "업": return new LandTrait { traitName = "높은 누대", effectText = "후열 공격 +20%", backAttackPercent = 20 };
            case "하비": return new LandTrait { traitName = "물에 잠긴 성", effectText = "기병 속도 −30%", cavalrySpeedPercent = -30 };
            case "북해": return new LandTrait { traitName = "바다 안개", effectText = "모든 유닛 명중 −20", accuracy = -20 };
            case "북평": return new LandTrait { traitName = "넓은 벌판", effectText = "기병 공격 +20%", cavalryAttackPercent = 20 };
            case "강주": return new LandTrait { traitName = "좁은 산길", effectText = "보병 방어 +20%", infantryDefensePercent = 20 };
            case "건녕": return new LandTrait { traitName = "깊은 밀림", effectText = "회복량 −50%", healPercent = -50 };
            default: return new LandTrait();
        }
    }

    private static void FillLands(CampaignData campaign, Sprite bg, WaveData caoGeneral, WaveData caoCapital, WaveData liuGeneral, WaveData liuCapital)
    {
        if (campaign.landsVersion >= LandsVersion && campaign.lands != null && campaign.lands.Length == LandTable.Length) return;
        campaign.lands = LandTable.Select(l => new CampaignLand
        {
            landName = l.name, defense = l.defense, neighbors = l.neighbors.Split(' '), originUnits = OriginsOf(l.name), trait = TraitOf(l.name),
        }).ToArray();
        CampaignLand Land(string name) => campaign.lands.First(l => l.landName == name);

        Land("장사").stage = JingnanStage(bg);

        // 유장군: 바깥 땅 둘 (장임 또는 엄안이 옮겨 다님) → 성도 (황권 또는 유순)
        var liuDuel = GeneralRoute("장수", liuGeneral, ClassType.Infantry, 2);
        Land("강주").stage = LandStage("Jiangzhou", bg, LiuLevel, LiuPay, liuDuel, "강주", "익주로 들어가는 험한 산길이다. 산비탈마다 판순병이 지키고 있다.",
            LiuPool("Unit_Banshun"), new[] { LiuDodge(), LiuMixed(), LiuWall() }, "Unit_Banshun", "Unit_ShadowArcher");
        Land("건녕").stage = LandStage("Jianning", bg, LiuLevel, LiuPay, liuDuel, "건녕", "나무가 하늘을 가린 남쪽 숲이다. 도끼병과 사수가 숨어 있다.",
            LiuPool("Unit_MountainAxe", "Unit_ShadowArcher"), new[] { LiuAxe(), LiuAmbush(), LiuMixed() }, "Unit_MountainAxe", "Unit_ShadowArcher");
        Land("성도").stage = new CampaignStage { enemyLevel = LiuCapitalLevel, bossRoute = GeneralRoute("본거지", liuCapital, ClassType.Infantry, 3) };

        // 조조군: 바깥 땅 여섯 (조인 또는 조홍이 옮겨 다님) → 허창 (하후돈 또는 장료)
        var caoDuel = GeneralRoute("장수", caoGeneral, ClassType.Cavalry, 2);
        void Cao(string name, string key, string intro, string[] often, EnemyFormation[] combos, string eliteFront, string eliteBack) =>
            Land(name).stage = LandStage(key, bg, CaoLevel, CaoPay, caoDuel, name, intro, CaoPool(often), combos, eliteFront, eliteBack);
        Cao("낙양", "Luoyang", "불타고 남은 옛 도읍이다. 조조군이 빈 거리를 지키고 있다.", new string[0], new[] { CaoQingzhou(), CaoHunt(), CaoShield() }, "Unit_Qingzhou", "Unit_Crossbow");
        Cao("업", "Ye", "높은 누대 위에 궁노병이 늘어서 있다.", new[] { "Unit_Crossbow" }, new[] { CaoShield(), CaoHunt() }, "Unit_LightInfantry", "Unit_Crossbow");
        Cao("진양", "Jinyang", "바람 부는 고원의 요새다. 조조군이 험한 길목을 막고 있다.", new string[0], new[] { CaoShield(), CaoRiders(), CaoQingzhou() }, "Unit_Qingzhou", "Unit_Crossbow");
        Cao("북평", "Beiping", "끝없이 펼쳐진 벌판이다. 멀리서 추격기병의 흙먼지가 다가온다.", new[] { "Unit_PursuitCavalry" }, new[] { CaoRiders(), CaoHunt() }, "Unit_PursuitCavalry", "Unit_Crossbow");
        Cao("북해", "Beihai", "안개 낀 바닷가다. 큰 칼을 든 청주병이 모여 있다.", new[] { "Unit_Qingzhou" }, new[] { CaoQingzhou(), CaoTide() }, "Unit_Qingzhou", "Unit_ShortBowman");
        Cao("하비", "Xiapi", "물에 둘러싸인 성이다. 조조군이 좁은 둑길을 지키고 있다.", new string[0], new[] { CaoShield(), CaoTide(), CaoHunt() }, "Unit_Qingzhou", "Unit_Crossbow");
        Land("허창").stage = new CampaignStage { enemyLevel = CaoCapitalLevel, bossRoute = GeneralRoute("본거지", caoCapital, ClassType.Cavalry, 3) };
        campaign.landsVersion = LandsVersion;
    }

    /// <summary>이벤트로 조조군이 차지할 수 있는 땅 (12-26): 조조군의 보통 편성으로 싸운다. 싸움이 비어 있을 때만 넣는다.</summary>
    private static void FillAbsorbedLands(CampaignData campaign, Sprite bg, WaveData caoGeneral)
    {
        void Cao(string name, string key, string intro, EnemyFormation[] combos)
        {
            var land = campaign.lands.First(l => l.landName == name);
            if (land.stage != null && land.stage.routes != null && land.stage.routes.Length > 0 && land.stage.routes.All(r => r != null && r.wave != null)) return;
            land.stage = LandStage(key, bg, CaoLevel, CaoPay, GeneralRoute("장수", caoGeneral, ClassType.Cavalry, 2), name, intro, CaoPool(), combos, "Unit_Qingzhou", "Unit_Crossbow");
        }
        Cao("장안", "Changan", "조조군이 새로 차지한 옛 서쪽 도읍이다. 높은 성벽 위에 푸른 깃발이 걸렸다.", new[] { CaoShield(), CaoQingzhou(), CaoTide() });
        Cao("무위", "Wuwei", "조조군이 밀고 들어온 서쪽 벌판이다. 말발굽 소리가 끊이지 않는다.", new[] { CaoRiders(), CaoHunt(), CaoTide() });
    }

    // ─────────────────────────────────────────────────────────────
    // 시나리오 이벤트 (12-26, GDD 12.21)
    // ─────────────────────────────────────────────────────────────

    /// <summary>이벤트 목록의 버전 (올리면 이벤트 · 순서별 적 레벨 · 본거지가 열리는 땅 수를 다시 덮어쓴다)</summary>
    public const int EventsVersion = 1;
    /// <summary>허창을 열려면 뺏어야 하는 조조군의 바깥 땅 수 (★ 임시. 이벤트로 땅이 늘어도 같다)</summary>
    private const int CaoOpenAfter = 5;

    private static void FillEvents(CampaignData campaign)
    {
        if (campaign.eventsVersion >= EventsVersion && campaign.events != null && campaign.events.Length > 0) return;
        LandAbsorb Eat(string land, string faction) => new LandAbsorb { land = land, faction = faction };
        campaign.events = new[]
        {
            new CampaignEvent { id = "bandits", flagPosition = new Vector2(739f, 560f), title = "산적 토벌", summary = "신야를 어지럽히는 산적을 몰아낸다", ready = true },
            new CampaignEvent
            {
                id = "changsha", flagPosition = new Vector2(850f, 672f), title = "장사 평정", summary = "강하를 지나 형남 4군의 장사로 향한다", ready = true,
                targetFaction = JingnanName, extraLands = new[] { "강하" }, after = new[] { "bandits" },
                companion = U("Unit_ZhaoYun"), companionUnits = new[] { U("Unit_ScoutCavalry"), U("Unit_ScoutCavalry") },
                companionLine = "상산의 조자룡, 말을 달려 왔습니다. 앞길은 제가 열겠습니다!",
            },
            new CampaignEvent { id = "hanzhong", flagPosition = new Vector2(420f, 372f), title = "한중 공격", summary = "장로가 지키는 한중으로 향한다", targetFaction = "장로군", after = new[] { "bandits" } },
            new CampaignEvent
            {
                id = "shu", flagPosition = new Vector2(395f, 628f), title = "입촉", summary = "유장이 다스리는 익주로 들어간다", ready = true,
                targetFaction = "유장군", after = new[] { "changsha" },
                // 손상향과 오나라 궁병을 만들 때까지의 임시 동료
                companion = U("Unit_MiZhu"), companionUnits = new[] { U("Unit_ShortBowman"), U("Unit_ShortBowman"), U("Unit_ShortBowman") },
                companionLine = "먼 길에 화살과 군량을 챙겨 왔습니다. 저도 함께 가겠습니다.",
                aftermath = new[] { Eat("교지", "손권군"), Eat("장안", "조조군") },
            },
            new CampaignEvent { id = "jiaozhi", flagPosition = new Vector2(930f, 868f), title = "사섭 정벌", summary = "사섭이 다스리는 남쪽 교지로 향한다", targetFaction = "사섭군", after = new[] { "changsha" } },
            new CampaignEvent { id = "zhanglu", flagPosition = new Vector2(420f, 372f), title = "장로 전투", summary = "익주의 북쪽 문, 한중을 친다", targetFaction = "장로군", after = new[] { "shu" } },
            new CampaignEvent { id = "cao", flagPosition = new Vector2(1010f, 236f), title = "조조 결전", summary = "천하를 걸고 조조와 맞붙는다", ready = true, targetFaction = "조조군", after = new[] { "shu" } },
        };
        // 몇 번째 이벤트인지에 따른 적 레벨 (★ 임시): 산적 · 두 번째 · 세 번째 …
        campaign.eventLevels = new[] { 1, JingnanEnemyLevel, LiuLevel, CaoLevel };
        campaign.eventCapitalLevels = new[] { 1, JingnanEnemyLevel + 2, LiuCapitalLevel, CaoCapitalLevel };
        foreach (var f in campaign.factions) if (f.factionName == "조조군") f.capitalOpenAfter = CaoOpenAfter;
        campaign.eventsVersion = EventsVersion;
    }

    /// <summary>적 땅 하나의 보상 (★ 임시): 전투마다 군자금 · 끝까지 이기면 군자금 · 전투마다 경험치 · 끝까지 이기면 경험치 (정찰, 공략)</summary>
    private struct LandPay
    {
        public int scoutBattle, scoutClear, scoutExp, scoutClearExp, siegeBattle, siegeClear, siegeExp, siegeClearExp, merit;
        public RewardBook[] books;
    }

    private static LandPay LiuPay => new LandPay
    {
        scoutBattle = 30, scoutClear = 40, scoutExp = 30, scoutClearExp = 30, siegeBattle = 35, siegeClear = 115, siegeExp = 30, siegeClearExp = 90, merit = 6,
        books = new[] { Book(ClassType.Infantry, 2), Book(ClassType.Archer, 1) },
    };
    private static LandPay CaoPay => new LandPay
    {
        scoutBattle = 35, scoutClear = 45, scoutExp = 35, scoutClearExp = 35, siegeBattle = 40, siegeClear = 130, siegeExp = 35, siegeClearExp = 105, merit = 8,
        books = new[] { Book(ClassType.Cavalry, 2), Book(ClassType.Infantry, 1) },
    };

    /// <summary>
    /// 적 땅 하나의 싸움: 정찰 (3전투, 조합 · 정예 없음) · 공략 (5전투, 조합, 마지막은 정예 2명) + 나와 있는 장수와의 단판.
    /// pool = 이 땅에 나오는 병과 (출신 유닛이 더 자주), combos = 공략에서 뽑히는 조합.
    /// </summary>
    private static CampaignStage LandStage(string key, Sprite bg, int level, LandPay pay, CampaignRoute duel, string land, string intro,
        RandomUnitEntry[] pool, EnemyFormation[] combos, string eliteFront, string eliteBack)
    {
        WaveBattle Mob(int i, int count, params EnemyFormation[] list) => Battle($"전투 {i}", false, count, count, pool, list);
        WaveBattle Combo(int i, int count) => Mob(i, count, combos.Select(Copy).ToArray());
        return new CampaignStage
        {
            enemyLevel = level,
            routes = new[]
            {
                new CampaignRoute
                {
                    label = "정찰", battleGold = pay.scoutBattle, clearGold = pay.scoutClear, battleExp = pay.scoutExp, clearExp = pay.scoutClearExp,
                    wave = RouteWave(LandWavePath(key, "Scout"), LandWaveVersion, bg, $"{land} (정찰)",
                        intro + "\n가장자리를 가볍게 치고 돌아온다.", $"{land}의 바깥 수비를 흩어 놓았다!",
                        new[]
                        {
                            Mob(1, 3, F("순찰대", $"{land}의 순찰대가 우리를 발견했다!")),
                            Mob(2, 4, F("초소 수비병", "초소에서 북소리가 울리더니 적이 몰려나온다!")),
                            Mob(3, 4, F("뒤쫓아 온 수비대", $"돌아가려는 길을 {land}의 수비대가 막아선다!")),
                        }),
                },
                new CampaignRoute
                {
                    label = "공략", battleGold = pay.siegeBattle, clearGold = pay.siegeClear, battleExp = pay.siegeExp, clearExp = pay.siegeClearExp, merit = pay.merit,
                    betterLastReward = true, defenseDown = 2, clearBooks = pay.books,
                    wave = RouteWave(LandWavePath(key, "Siege"), LandWaveVersion, bg, $"{land} (공략)",
                        intro + "\n요새 깊숙이 들어가 수비를 크게 무너뜨린다.", $"{land}의 요새를 무너뜨렸다!",
                        new[]
                        {
                            Combo(1, 4), Combo(2, 5), Combo(3, 5), Combo(4, 5),
                            Mob(5, 5, F("요새 수비대장", $"{land}의 요새 앞을 정예들이 막아선다!", null, E(U(eliteFront), -1).Elite(), null, null, E(U(eliteBack), -1).Elite(), null)),
                        }),
                },
            },
            bossRoute = duel,
        };
    }

    private static string LandWavePath(string key, string route) => $"{WaveDir}/Wave_Land_{key}_{route}.asset";

    /// <summary>전투마다 따로 저장되게 조합을 베낀다.</summary>
    private static EnemyFormation Copy(EnemyFormation f) => new EnemyFormation { name = f.name, appearText = f.appearText, slots = f.slots };

    /// <summary>큰 세력의 장수전 · 본거지전 (단판). 기술 단계 1 = 액티브 3개 · 패시브 2개 (BossGrowth)</summary>
    private static CampaignRoute GeneralRoute(string label, WaveData wave, ClassType book, int books) => new CampaignRoute
    {
        label = label, wave = wave, battleGold = 30, clearGold = 370, battleExp = 80, clearExp = 40, merit = 15, bossStep = 1,
        clearBooks = new[] { Book(book, books) },
    };

    // ── 유장군 · 조조군의 병과와 조합 (유장군 조합은 PR 유비 편과 같이 쓴다) ──

    /// <summary>often에 있는 유닛은 두 배로 자주 나온다 (그 땅 출신).</summary>
    private static RandomUnitEntry[] PoolOf(string[] often, params (string unit, int weight)[] list) =>
        list.Select(x => R(U(x.unit), -1, often.Contains(x.unit) ? x.weight * 2 + 2 : x.weight)).ToArray();

    private static RandomUnitEntry[] LiuPool(params string[] often) => PoolOf(often,
        ("Unit_Banshun", 2), ("Unit_Dongzhou", 2), ("Unit_ShadowArcher", 2), ("Unit_MountainAxe", 1), ("Unit_LightInfantry", 1), ("Unit_ShortBowman", 1));

    private static RandomUnitEntry[] CaoPool(params string[] often) => PoolOf(often,
        ("Unit_PursuitCavalry", 2), ("Unit_Qingzhou", 2), ("Unit_Crossbow", 2), ("Unit_LightInfantry", 2), ("Unit_ScoutCavalry", 1), ("Unit_ShortBowman", 1));

    /// <summary>일반 적: 패시브는 레벨로 열린다</summary>
    private static EnemyUnitEntry N(string unit) => E(U(unit), -1);

    private static EnemyFormation LiuWall() => F("동주병 창벽", "동주병이 창벽을 세우고, 어디선가 화살이 날아온다!", N("Unit_Dongzhou"), null, N("Unit_Dongzhou"), null, N("Unit_ShadowArcher"));
    private static EnemyFormation LiuDodge() => F("판순병 유격대", "판순병들이 바위 사이를 날듯이 뛰어 내려온다!", N("Unit_Banshun"), null, N("Unit_Banshun"), null, N("Unit_ShadowArcher"));
    private static EnemyFormation LiuAmbush() => F("숲속 사수대", "경보병 하나가 앞을 막고, 숲속에서 화살이 쏟아진다!", null, N("Unit_LightInfantry"), null, N("Unit_ShadowArcher"), null, N("Unit_ShadowArcher"));
    private static EnemyFormation LiuAxe() => F("산악 도끼부대", "큰 도끼를 멘 산사람들이 길을 막아섰다!", N("Unit_MountainAxe"), null, N("Unit_MountainAxe"), null, N("Unit_ShadowArcher"));
    private static EnemyFormation LiuMixed() => F("혼성 정예대", "도끼병과 판순병이 함께 밀려온다!", N("Unit_Banshun"), null, N("Unit_MountainAxe"), null, N("Unit_ShadowArcher"));

    // 청주병 = 아군이 쓰러질수록 분노, 궁노병 = 표식 (표적 지정) · 기세 꺾기, 추격기병 = 약해진 보병 사냥
    private static EnemyFormation CaoQingzhou() => F("청주병 돌격대", "청주병들이 큰 칼을 들고 한꺼번에 달려든다!", N("Unit_Qingzhou"), null, N("Unit_Qingzhou"), null, N("Unit_ShortBowman"));
    private static EnemyFormation CaoHunt() => F("표식 사냥대", "궁노병이 표적을 가리키자 추격기병이 말머리를 돌린다!", N("Unit_PursuitCavalry"), null, N("Unit_PursuitCavalry"), null, N("Unit_Crossbow").Only(1, 0));
    private static EnemyFormation CaoShield() => F("방패 뒤의 궁노대", "방패가 늘어서고, 그 뒤에서 쇠뇌가 일제히 겨눈다!", N("Unit_LightInfantry"), null, N("Unit_LightInfantry"), N("Unit_Crossbow"), null, N("Unit_Crossbow"));
    private static EnemyFormation CaoRiders() => F("추격기병 삼대", "추격기병 여러 부대가 한꺼번에 몰아친다!", N("Unit_PursuitCavalry"), N("Unit_PursuitCavalry"), N("Unit_PursuitCavalry"));
    private static EnemyFormation CaoTide() => F("청주 혼성대", "청주병 사이로 추격기병이 튀어나온다!", N("Unit_Qingzhou"), null, N("Unit_PursuitCavalry"), null, N("Unit_Crossbow"));

    // ─────────────────────────────────────────────────────────────
    // 적 레벨 · 대신 합류하는 장수 (12-25). 비어 있을 때만 채운다 (데이터 파일에서 고친 값은 그대로)
    // ─────────────────────────────────────────────────────────────

    /// <summary>산적 토벌 단계마다의 기본 적 레벨 (★ 임시). 장수전 = 이 값 + 4 (CampaignProgress.BossLevelUp)</summary>
    private static readonly int[] HomeEnemyLevels = { 1, 3, 4 };
    private const int JingnanEnemyLevel = 5, JingnanBossStep = 0;
    /// <summary>유장군 · 조조군 바깥 땅의 기본 적 레벨 (뺏은 땅마다 +1) · 본거지 (장수는 여기에 +4) (★ 임시)</summary>
    private const int LiuLevel = 7, LiuCapitalLevel = 9, CaoLevel = 10, CaoCapitalLevel = 13;

    private static void FillLevels(CampaignStage[] stages, int[] levels)
    {
        for (int i = 0; stages != null && i < stages.Length; i++)
            if (stages[i] != null && stages[i].enemyLevel <= 0) stages[i].enemyLevel = levels[Mathf.Min(i, levels.Length - 1)];
    }

    private static void FillCampaignRules(CampaignData campaign)
    {
        FillLevels(campaign.homeStages, HomeEnemyLevels);
        // 평정한 뒤의 산적에게서도 경험치 (12-25): 새로 합류한 장수의 부대를 키우는 곳. 그곳의 적 레벨 근처까지만 (CampaignProgress.ExpLevelCap)
        var home = campaign.homeStages;
        if (home != null && home.Length > 1 && home[home.Length - 1].routes.All(r => r.battleExp == 0))
            for (int i = 0; i < home[home.Length - 1].routes.Length && i < home[0].routes.Length; i++)
            {
                home[home.Length - 1].routes[i].battleExp = home[0].routes[i].battleExp;
                home[home.Length - 1].routes[i].clearExp = home[0].routes[i].clearExp;
            }
        if (campaign.spareJoinLeader == null) campaign.spareJoinLeader = U("Unit_GuoJun");
    }

    /// <summary>지도 땅 색만의 버전 (올리면 색을 다시 덮어쓴다. 같으면 데이터 파일에서 고친 색을 그대로 둔다)</summary>
    public const int MapColorVersion = 2;

    /// <summary>지도에서 소속 색 (12-25, 사용자): 유비 초록 · 조조 파랑 · 유장 보라 · 형남 주황</summary>
    private static void SetMapColors(CampaignData campaign)
    {
        if (campaign.mapColorVersion >= MapColorVersion) return;
        bool first = campaign.mapColorVersion < 1; // 버전 2는 조조 땅 색만 바꾼다
        if (first) campaign.playerColor = new Color(0.27f, 0.62f, 0.33f);
        foreach (var f in campaign.factions)
            if (first || f.factionName == "조조군") switch (f.factionName)
            {
                case "조조군": f.color = new Color(0.235f, 0.375f, 0.61f); break; // 땅이 넓어서 어둡고 차분하게
                case "유장군": f.color = new Color(0.58f, 0.38f, 0.78f); break;
                case JingnanName: f.color = new Color(0.92f, 0.5f, 0.18f); break; // 고른 땅의 금색 테두리와 헷갈리지 않게 진한 주황
            }
        campaign.mapColorVersion = MapColorVersion;
    }

    /// <summary>허창 성 자리: 성 · 이름 · 표시 묶음이 땅 가운데 오게 (12-25, 사용자)</summary>
    private static readonly Vector2 CaoCapital = new Vector2(914f, 376f);

    /// <summary>예전 땅 이름 (주 · 군 · 지방 이름이 섞여 있었다)을 거점 이름으로 (12-25, 사용자). 이미 바뀐 이름은 그대로 둔다.</summary>
    private static void RenameLands(CampaignData campaign)
    {
        string New(string old)
        {
            switch (old)
            {
                case "병주": return "진양";
                case "유주": return "북평";
                case "청주": return "북해";
                case "서주": return "하비";
                case "익주": return "성도";
                case "파군": return "강주";
                case "남중": return "건녕";
                case "형남": return "장사";
                case "서량": return "무위";
                case "예장": return "시상";
                case "교주": return "교지";
                default: return old;
            }
        }
        foreach (var f in campaign.factions)
        {
            f.regionName = New(f.regionName);
            if (f.lands != null) f.lands = f.lands.Select(New).ToArray();
            if (f.factionName == "조조군" && f.mapPosition == new Vector2(940f, 343f)) f.mapPosition = CaoCapital; // 예전 자리 (땅의 오른쪽 위)
        }
    }

    /// <summary>세력의 땅 이름 · 본거지 성 자리. 이미 채워져 있으면 그대로 둔다.</summary>
    private static void SetLands(CampaignData campaign, string factionName, Vector2 capital, params string[] lands)
    {
        var fa = campaign.factions.FirstOrDefault(f => f.factionName == factionName);
        if (fa == null || (fa.lands != null && fa.lands.Length > 0)) return;
        fa.lands = lands;
        fa.mapPosition = capital;
    }

    // ─────────────────────────────────────────────────────────────
    // PR 유비 편 (12-23, GDD 19장): 신야에서 쫓겨 익주로 들어가기까지 20전투
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// 한 단계 = 일반 전투 4번 + 보스 1번 (보스는 천하 지도 보스 웨이브의 것을 그대로).
    /// 일반 전투마다 그 세력다운 핵심 조합 (3~4명)이 꼭 나오고, 남은 자리는 pool에서 무작위. 뒤로 갈수록 인원이 는다.
    /// </summary>
    private static PrStory BuildShuStory(Sprite bg, WaveData bandit, WaveData liuBoss1, WaveData liuBoss2)
    {
        var infantry = U("Unit_LightInfantry");
        var spear = U("Unit_ScoutCavalry");
        var bow = U("Unit_ShortBowman");
        var banshun = U("Unit_Banshun");
        var dongzhou = U("Unit_Dongzhou");
        var shadow = U("Unit_ShadowArcher");
        var axe = U("Unit_MountainAxe");

        // 형남 4군 (12-23, GDD 16.7): 그물 사냥꾼이 묶고, 계양 기병이 몰아친다 (편성 = JnNet · JnDrive · JnWood, 캠페인과 같이 씀)
        var jnPool = JnPool();
        var jingnan = PrWave(PrShuPaths[1], bg,
            "조조의 대군이 신야로 밀려온다. 유비는 백성을 이끌고 남쪽으로 물러났다.\n양양성은 끝내 문을 열어 주지 않았다. 머물 땅을 찾아 형남 4군으로 향한다.",
            "형남 4군을 손에 넣었다!\n이제 서쪽, 익주로 향한다.", null,
            Battle("전투 1", false, 4, 4, jnPool, JnNet(), JnDrive()),
            Battle("전투 2", false, 4, 4, jnPool, JnDrive(), JnWood()),
            Battle("전투 3", false, 5, 5, jnPool, JnNet(), JnWood()),
            Battle("전투 4", false, 5, 5, jnPool, JnNet(), JnDrive(), JnWood()),
            JnBoss());

        var liuPool1 = new[] { R(banshun, -1, 2), R(dongzhou, -1, 2), R(shadow, -1, 2), R(infantry, -1, 1), R(spear, -1, 1), R(bow, -1, 1) };
        var liu1 = PrWave(PrShuPaths[2], bg,
            "익주로 들어가는 험한 산길.\n유장군이 길목마다 숨어 기다리고 있다.",
            "익주 입구의 산길을 뚫었다!\n성도가 멀리 보이기 시작한다.", liuBoss1,
            Battle("전투 1", false, 5, 5, liuPool1, LiuWall(), LiuDodge()),
            Battle("전투 2", false, 5, 5, liuPool1, LiuDodge(), LiuAmbush()),
            Battle("전투 3", false, 5, 5, liuPool1, LiuWall(), LiuAmbush()),
            Battle("전투 4", false, 5, 5, liuPool1, LiuWall(), LiuDodge(), LiuAmbush()));

        var liuPool2 = new[] { R(banshun, -1, 3), R(dongzhou, -1, 3), R(shadow, -1, 3), R(axe, -1, 2), R(bow, -1, 1) };
        EnemyFormation liuGuard() => F("성도 수비대", "창벽 뒤에 사수들이 줄지어 섰다. 성도의 정예다!", N("Unit_Dongzhou"), null, N("Unit_Dongzhou"), N("Unit_ShadowArcher"), null, N("Unit_ShadowArcher"));
        var liu2 = PrWave(PrShuPaths[3], bg,
            "성도가 가까워졌다.\n산을 아는 유장군 정예가 마지막 길목을 막는다.",
            "성도를 손에 넣었다!\n떠돌던 유비군이 마침내 자리를 잡았다.", liuBoss2,
            Battle("전투 1", false, 5, 5, liuPool2, LiuAxe(), liuGuard()),
            Battle("전투 2", false, 5, 5, liuPool2, LiuMixed(), LiuAxe()),
            Battle("전투 3", false, 6, 6, liuPool2, liuGuard(), LiuMixed()),
            Battle("전투 4", false, 6, 6, liuPool2, LiuAxe(), liuGuard(), LiuMixed()));

        var first = PrWave(PrShuPaths[0], bg,
            "유비가 머무는 신야. 산적 떼가 산골 마을을 괴롭히고 있다는 소식이다.\n산적을 몰아내러 간다.",
            "산적두목을 쓰러뜨리고 신야를 지켰다!\n그런데 북쪽에서 흙먼지가 피어오른다…", bandit, bandit.battles.Where(b => !b.isBoss).ToArray());
        return new PrStory
        {
            storyName = "유비 편", faction = Faction.Shu,
            stages = new[]
            {
                new PrStage { stageName = "산적 토벌", wave = first, allyCount = 4 },
                new PrStage { stageName = "형남 4군", wave = jingnan, allyCount = 5 },
                new PrStage { stageName = "유장군 1단계", wave = liu1, allyCount = 5 },
                new PrStage { stageName = "유장군 2단계", wave = liu2, allyCount = 6 },
            },
        };
    }

    /// <summary>PR 단계 웨이브 하나 = 일반 전투들 + bossSource의 보스 전투 (null이면 battles에 보스까지 들어 있음). 버전이 최신이면 구성은 그대로 둔다.</summary>
    private static WaveData PrWave(string path, Sprite bg, string intro, string clear, WaveData bossSource, params WaveBattle[] normals)
    {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, path);
        }
        if (create || wave.builderVersion < PrDataVersion)
        {
            wave.waveName = "PR 유비 편";
            wave.introText = intro;
            wave.clearText = clear;
            wave.battles = bossSource == null ? normals : normals.Concat(bossSource.battles.Where(b => b.isBoss).Take(1)).ToArray();
            wave.builderVersion = PrDataVersion;
        }
        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
        return wave;
    }

    /// <summary>천하 지도용 웨이브 하나. 이미 있고 버전이 최신이면 구성은 그대로 둔다.</summary>
    private static WaveData CampaignWave(string path, Sprite bg, string name, string intro, string clear, params WaveBattle[] battles)
    {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>(path);
        bool create = wave == null;
        if (create)
        {
            wave = ScriptableObject.CreateInstance<WaveData>();
            AssetDatabase.CreateAsset(wave, path);
        }
        if (create || wave.builderVersion < CampaignDataVersion)
        {
            wave.waveName = name;
            wave.introText = intro;
            wave.clearText = clear;
            wave.battles = battles;
            wave.builderVersion = CampaignDataVersion;
        }
        if (wave.background == null) wave.background = bg;
        EditorUtility.SetDirty(wave);
        return wave;
    }

    private static UnitData U(string file) =>
        AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{file}.asset");

    private static EnemyUnitEntry E(UnitData unit, int passiveIndex) =>
        new EnemyUnitEntry { unit = unit, activeIndex = 0, passiveIndex = passiveIndex };

    /// <summary>패시브 여러 개를 켠 적 (보스 · 정예). 액티브는 3개 모두.</summary>
    private static EnemyUnitEntry EP(UnitData unit, params int[] passives) =>
        new EnemyUnitEntry { unit = unit, activeIndex = 0, passiveIndex = passives.Length > 0 ? passives[0] : -1, passiveIndices = passives };

    /// <summary>보스전 고정 편성 + 각성 편성.</summary>
    private static EnemyFormation Boss(EnemyFormation f, string awakenedAppear, params EnemyUnitEntry[] awakenedSlots)
    {
        f.fixedSlots = true;
        f.awakenedAppearText = awakenedAppear;
        f.awakenedSlots = new EnemyUnitEntry[6];
        for (int i = 0; i < 6 && i < awakenedSlots.Length; i++) f.awakenedSlots[i] = awakenedSlots[i] ?? new EnemyUnitEntry();
        return f;
    }

    private static EnemyFormation F(string name, string appear, params EnemyUnitEntry[] slots)
    {
        var f = new EnemyFormation { name = name, appearText = appear, slots = new EnemyUnitEntry[6] };
        for (int i = 0; i < 6 && i < slots.Length; i++) f.slots[i] = slots[i] ?? new EnemyUnitEntry();
        return f;
    }

    private static WaveBattle Battle(string title, bool boss, int minUnits, int maxUnits, RandomUnitEntry[] pool, params EnemyFormation[] candidates) =>
        new WaveBattle { title = title, isBoss = boss, candidates = candidates, pool = pool, minUnits = minUnits, maxUnits = maxUnits };

    private static RandomUnitEntry R(UnitData unit, int passiveIndex, int weight) =>
        new RandomUnitEntry { unit = unit, activeIndex = 0, passiveIndex = passiveIndex, weight = weight };

    /// <summary>액티브 번호까지 정하는 무작위 병과.</summary>
    private static RandomUnitEntry RA(UnitData unit, int activeIndex, int passiveIndex, int weight) =>
        new RandomUnitEntry { unit = unit, activeIndex = activeIndex, passiveIndex = passiveIndex, weight = weight };

    /// <summary>배경 그림을 스프라이트로 설정 (높이가 화면 높이에 맞도록).</summary>
    public static Sprite PrepareBackground()
    {
        var imp = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning("[URWaveDataBuilder] 배경 그림이 없습니다: " + BackgroundPath);
            return null;
        }
        imp.GetSourceTextureWidthAndHeight(out int srcW, out int srcH);
        float ppu = srcH > 0 ? srcH / BackgroundWorldHeight : 100f;
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single
            || !Mathf.Approximately(imp.spritePixelsPerUnit, ppu) || imp.maxTextureSize < 4096)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 4096;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
    }
}
