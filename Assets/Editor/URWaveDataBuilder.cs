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
/// Assets/Data/Campaign/Campaign_Main.asset — 천하 지도 구성: 내 지역 신야 + 적 세력 조조군(허창) 1개.
///   내 지역을 누르면 '영토 내 산적 토벌' (Wave_Home_Bandit_1~3, 5전투, 탈영병 · 은신처 척후병 · 산적두목만, 반복 가능, 이길 때마다 단계 +1, 3단계 유지).
///   조조군 웨이브 4개 (Wave_Cao_*): 1단계 일반 3전투 · 1단계 보스 · 2단계 일반 3전투 · 2단계 보스.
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
    public const string CaoS1NormalPath = WaveDir + "/Wave_Cao_S1_Normal.asset";
    public const string CaoS1BossPath = WaveDir + "/Wave_Cao_S1_Boss.asset";
    public const string CaoS2NormalPath = WaveDir + "/Wave_Cao_S2_Normal.asset";
    public const string CaoS2BossPath = WaveDir + "/Wave_Cao_S2_Boss.asset";
    public const string LiuS1NormalPath = WaveDir + "/Wave_Liu_S1_Normal.asset";
    public const string LiuS1BossPath = WaveDir + "/Wave_Liu_S1_Boss.asset";
    public const string LiuS2NormalPath = WaveDir + "/Wave_Liu_S2_Normal.asset";
    public const string LiuS2BossPath = WaveDir + "/Wave_Liu_S2_Boss.asset";
    /// <summary>내 영토 산적 토벌 (지도에서 내 지역을 누르면 나오는 짧은 웨이브, 반복 가능)</summary>
    public static readonly string[] HomeBanditPaths =
    {
        WaveDir + "/Wave_Home_Bandit_1.asset", WaveDir + "/Wave_Home_Bandit_2.asset", WaveDir + "/Wave_Home_Bandit_3.asset",
    };
    /// <summary>PR 유비 편 4단계 웨이브 (12-23): 산적 → 형남 4군 → 유장군 1단계 → 유장군 2단계</summary>
    public static readonly string[] PrShuPaths =
    {
        WaveDir + "/Wave_PR_Shu_1.asset", WaveDir + "/Wave_PR_Shu_2.asset", WaveDir + "/Wave_PR_Shu_3.asset", WaveDir + "/Wave_PR_Shu_4.asset",
    };
    /// <summary>PR 이야기 웨이브 버전 (올리면 이 웨이브들만 다시 덮어쓴다)</summary>
    public const int PrDataVersion = 4; // 12-23: 형남 무작위 자리에 산적
    /// <summary>산적 토벌 웨이브 버전 (올리면 이 웨이브들만 다시 덮어쓴다)</summary>
    public const int HomeDataVersion = 4;
    /// <summary>천하 지도 · 조조군 웨이브 버전 (올리면 이것들만 다시 덮어쓴다)</summary>
    public const int CampaignDataVersion = 8;
    public const string BackgroundPath = "Assets/Art/Backgrounds/Plains_Loop.png";
    public const int DataVersion = 3;
    /// <summary>산적 은신처 소탕 웨이브만의 버전 (올리면 이 웨이브만 다시 덮어쓴다)</summary>
    public const int BanditDataVersion = 4;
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
            // 무작위 병과: 자리는 스킬에 맞춰 자동 (추격기병 = 전열, 장궁병 = 후열).
            // 추격기병 패시브 1 = 보병 사냥, 장궁병 2 = 연계 사격 (0 = 군수 보급, 1 = 방패 뒤 사격). 숫자 = 잘 나오는 정도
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
                // 보스는 전열 가운데, 나머지 칸은 무작위
                Battle("보스: 산적두목", true, 6, 6, pool34,
                    F("산적두목 본대", "곰 같은 덩치의 산적두목이 도끼를 들고 나타났다!",
                        null, E(chief, 0)),
                    F("산적두목 궁수대", "산적두목이 부하들을 거느리고 은신처 앞을 막아선다!",
                        null, E(chief, 0))),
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
    /// 뒤 전투일수록 · 단계가 오를수록 적이 많아지고 스킬이 섞인다 (보스전 두목 포함 3명 → 4명 → 6명).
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
        // 액티브 번호: 탈영병 0 몰려 베기 · 1 모래 뿌리기 / 척후병 0 표식 사격 · 1 발목 사격 · 2 연막 뿌리기
        // 패시브 번호: 탈영병 1 인해전술 · 0 모래 바람 / 척후병 0 숨어 쏘기 / 두목 0 광폭
        // 척후병 스킬은 후열 전용이라 자동으로 후열. 숫자 = 잘 나오는 정도
        var basic = new[] { RA(turban, 0, 1, 3), RA(scout, 0, 0, 2) };
        var mixed = new[] { RA(turban, 0, 1, 3), RA(turban, 1, 0, 1), RA(scout, 0, 0, 2), RA(scout, 1, 0, 1) };
        var full = new[] { RA(turban, 0, 1, 3), RA(turban, 1, 0, 2), RA(scout, 0, 0, 2), RA(scout, 1, 0, 1), RA(scout, 2, 0, 1) };
        return new[]
        {
            // 잡병 전투 1~4: { 최소, 최대 } 인원 + 풀
            HomeWave(HomeBanditPaths[0], bg, 1, chief,
                new[] { basic, basic, basic, mixed }, new[] { 2, 2, 3, 3 }, new[] { 2, 3, 3, 4 }, basic, 3),
            HomeWave(HomeBanditPaths[1], bg, 2, chief,
                new[] { basic, basic, mixed, mixed }, new[] { 2, 3, 3, 4 }, new[] { 3, 3, 4, 4 }, mixed, 4),
            HomeWave(HomeBanditPaths[2], bg, 3, chief,
                new[] { mixed, mixed, full, full }, new[] { 3, 4, 4, 5 }, new[] { 4, 4, 5, 5 }, full, 6),
        };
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
            var normals = new[]
            {
                new[] { F("산적 무리", "험상궂은 산적들이 마을 길목을 막아선다!"),
                        F("숲속 매복", "수풀 속에서 척후병이 활을 겨누고 있다!") },
                new[] { F("약탈 무리", "마을을 털던 산적들이 무기를 들고 달려든다!"),
                        F("고갯길 매복", "고갯길 바위 뒤에서 산적들이 튀어나온다!") },
                new[] { F("산길 초소", "산채로 가는 길목을 산적들이 지키고 있다!"),
                        F("계곡 매복", "계곡 위에서 화살이 쏟아진다!") },
                new[] { F("산채 외곽", "산채 울타리 앞에 산적들이 모여 있다!"),
                        F("산채 망루", "망루 위 척후병들이 활시위를 당긴다!") },
            };
            wave.battles = new[]
            {
                Battle("전투 1", false, mins[0], maxs[0], pools[0], normals[0]),
                Battle("전투 2", false, mins[1], maxs[1], pools[1], normals[1]),
                Battle("전투 3", false, mins[2], maxs[2], pools[2], normals[2]),
                Battle("전투 4", false, mins[3], maxs[3], pools[3], normals[3]),
                Battle("보스: 산적두목", true, bossCount, bossCount, poolBoss,
                    F("산적두목 본대", "곰 같은 덩치의 산적두목이 도끼를 들고 나타났다!",
                        null, E(chief, 0)),
                    F("산채 앞 진지", "산적두목이 부하들을 거느리고 산채 앞을 막아선다!",
                        E(chief, 0))),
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

        // 1단계: 신야 침공과 같은 병과. 2단계: 청주병 · 추격기병이 더 자주, 인원 많음
        var pool1a = new[] { R(pursuit, 1, 3), R(infantry, 0, 2), R(spear, 0, 2), R(bow, 2, 2) };
        var pool1b = new[] { R(pursuit, 1, 3), R(qingzhou, 0, 2), R(infantry, 0, 2), R(spear, 0, 2), R(bow, 2, 2) };
        var pool2 = new[] { R(pursuit, 1, 4), R(qingzhou, 0, 4), R(infantry, 0, 1), R(spear, 0, 2), R(bow, 2, 3) };

        // 진형 칸: 0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래)
        var s1Normal = CampaignWave(CaoS1NormalPath, bg, "조조군 토벌 · 1단계",
            "조조군의 영토로 진군한다.\n국경을 지키는 조조군이 앞을 막아선다.",
            "국경의 조조군을 몰아냈다!",
            Battle("전투 1", false, 3, 3, pool1a,
                F("국경 순찰대", "국경을 지키던 조조군 순찰대가 나타났다!"),
                F("기병 정찰대", "조조군의 기병 정찰대가 길을 막아섰다!")),
            Battle("전투 2", false, 3, 4, pool1b,
                F("청주병 돌격대", "청주병을 앞세운 조조군 돌격대가 나타났다!"),
                F("추격기병 선봉대", "조조군의 추격기병대가 흙먼지를 일으키며 나타났다!")),
            Battle("전투 3", false, 4, 4, pool1b,
                F("성채 수비대", "국경 성채를 지키는 조조군이 늘어섰다!"),
                F("혼성대", "청주병과 추격기병이 함께 밀려온다!")));

        var s1Boss = CampaignWave(CaoS1BossPath, bg, "조조군 선봉장",
            "조조군 선봉장이 직접 군을 이끌고 나왔다는 소식이다.\n이 싸움을 이기면 조조군 깊숙이 들어갈 수 있다.",
            "조조군의 선봉장을 물리쳤다!",
            Battle("보스: 조조군 선봉장", true, 6, 6, pool1b,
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

        var s2Normal = CampaignWave(CaoS2NormalPath, bg, "조조군 토벌 · 2단계",
            "조조군의 본거지 허창이 가까워졌다.\n정예병이 길목마다 버티고 있다.",
            "허창으로 가는 길목을 뚫었다!",
            Battle("전투 1", false, 4, 4, pool2,
                F("허창 외곽 수비대", "허창 외곽을 지키는 조조군 정예가 나타났다!"),
                F("기마 사수대", "말 위에서 창을 겨눈 조조군 기마대가 나타났다!")),
            Battle("전투 2", false, 4, 5, pool2,
                F("청주병 본대", "청주병 본대가 큰 칼을 들고 밀려온다!"),
                F("추격기병 삼대", "추격기병 여러 부대가 한꺼번에 몰아친다!")),
            Battle("전투 3", false, 5, 5, pool2,
                F("본대 전위", "조조군 본대가 가깝다! 적이 겹겹이 늘어섰다!"),
                F("혼성 기병 선봉", "단창기병과 추격기병이 섞인 조조군 선봉이 나타났다!")));

        // 2단계 보스: 하후돈 · 장료 (12-17)
        var s2Boss = CampaignWave(CaoS2BossPath, bg, "허창 결전",
            "허창 성문 앞. 조조군 최후의 정예가 기다리고 있다.\n이기면 조조군은 무너진다.",
            "허창을 함락했다!",
            Battle("보스: 허창 수비대장", true, 6, 6, pool2,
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
        // 1단계: 공용 병사 절반 + 판순병 · 동주병 · 그림자 사수 (도끼병 없음). 2단계: 유장군 위주 + 산악 도끼병
        var lpool1 = new[] { R(banshun, 0, 2), R(dongzhou, 0, 2), R(shadow, 0, 2), R(infantry, 0, 2), R(spear, 0, 1), R(bow, 2, 2) };
        var lpool2 = new[] { R(banshun, 0, 3), R(dongzhou, 0, 3), R(shadow, 0, 3), R(mtAxe, 0, 2), R(infantry, 0, 1), R(bow, 2, 1) };

        var l1Normal = CampaignWave(LiuS1NormalPath, bg, "유장군 토벌 · 1단계",
            "익주로 들어가는 험한 산길.\n유장군이 길목마다 숨어 기다리고 있다.",
            "익주 입구의 산길을 뚫었다!",
            Battle("전투 1", false, 3, 3, lpool1,
                F("산길 수비대", "산길을 지키던 유장군이 바위 뒤에서 나타났다!"),
                F("판순병 무리", "나무 방패를 든 판순병들이 산비탈을 뛰어 내려온다!")),
            Battle("전투 2", false, 3, 4, lpool1,
                F("동주병 방진", "창을 나란히 세운 동주병이 길을 막아섰다!"),
                F("숲속 사수대", "숲속 어딘가에서 화살이 날아온다!")),
            Battle("전투 3", false, 4, 4, lpool1,
                F("관문 앞 진지", "관문 앞에 유장군이 진을 치고 있다!"),
                F("혼성 매복대", "판순병과 사수들이 함께 매복해 있었다!")));

        var l1Boss = CampaignWave(LiuS1BossPath, bg, "유장군 장수",
            "유장군의 장수가 직접 군을 이끌고 나왔다.\n이 싸움을 이기면 성도로 가는 길이 열린다.",
            "유장군의 장수를 물리쳤다!",
            Battle("보스: 유장군 장수", true, 5, 6, lpool1,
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

        var l2Normal = CampaignWave(LiuS2NormalPath, bg, "유장군 토벌 · 2단계",
            "성도가 가까워졌다.\n산을 아는 유장군 정예가 길목을 막는다.",
            "성도로 가는 마지막 관문을 넘었다!",
            Battle("전투 1", false, 4, 4, lpool2,
                F("성도 외곽 수비대", "성도 외곽을 지키는 유장군 정예가 나타났다!"),
                F("산악 도끼부대", "큰 도끼를 멘 산사람들이 길을 막아섰다!")),
            Battle("전투 2", false, 4, 5, lpool2,
                F("동주병 본대", "동주병 본대가 창벽을 세웠다!"),
                F("그림자 사수대", "어디서 쏘는지도 모를 화살이 쏟아진다!")),
            Battle("전투 3", false, 5, 5, lpool2,
                F("관문 수비대", "관문 위아래로 유장군이 겹겹이 늘어섰다!"),
                F("혼성 정예대", "도끼병과 판순병이 함께 밀려온다!")));

        // 2단계 보스: 황권 또는 유순
        var l2Boss = CampaignWave(LiuS2BossPath, bg, "성도 결전",
            "성도 앞 마지막 관문. 유장군의 책사가 기다리고 있다.\n이기면 유장군은 무너진다.",
            "성도를 함락했다!",
            Battle("보스: 성도 수비", true, 5, 6, lpool2,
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
            campaign.playerColor = new Color(0.25f, 0.45f, 0.85f);
            campaign.playerMapPosition = new Vector2(520f, 640f);
            campaign.clearText = "모든 적 세력을 멸망시켰다!\n천하가 우리 손에 들어왔다. (게임 클리어)";
            campaign.factions = new[]
            {
                new CampaignFaction
                {
                    factionName = "조조군", rulerName = "조조", regionName = "허창",
                    color = new Color(0.78f, 0.25f, 0.2f),
                    mapPosition = new Vector2(840f, 360f),
                    occupationGoal = 3,
                    stages = new[]
                    {
                        new CampaignStage { normalWave = s1Normal, bossWave = s1Boss },
                        new CampaignStage { normalWave = s2Normal, bossWave = s2Boss },
                    },
                },
                new CampaignFaction
                {
                    factionName = "유장군", rulerName = "유장", regionName = "익주",
                    color = new Color(0.3f, 0.6f, 0.35f),
                    mapPosition = new Vector2(220f, 380f),
                    occupationGoal = 3,
                    bookClass = ClassType.Infantry,
                    stages = new[]
                    {
                        new CampaignStage { normalWave = l1Normal, bossWave = l1Boss },
                        new CampaignStage { normalWave = l2Normal, bossWave = l2Boss },
                    },
                },
            };
            campaign.builderVersion = CampaignDataVersion;
        }
        else Debug.Log("[URWaveDataBuilder] 천하 지도 데이터가 이미 최신이라 그대로 둡니다.");
        // 내 영토 산적 토벌 1~3단계
        if (homes != null && (campaign.homeWaves == null || campaign.homeWaves.Length != homes.Length || campaign.homeWaves.Any(w => w == null)))
            campaign.homeWaves = homes;
        // PR 이야기 (단계 순서만 연결하므로 늘 새로 넣는다)
        if (homes != null)
            campaign.prStories = new[] { BuildShuStory(bg, homes[0], l1Boss, l2Boss) };
        EditorUtility.SetDirty(campaign);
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
        var hunter = U("Unit_NetHunter");
        var rider = U("Unit_GuiyangCavalry");
        var chenYing = U("Unit_ChenYing");
        var infantry = U("Unit_LightInfantry");
        var spear = U("Unit_ScoutCavalry");
        var bow = U("Unit_ShortBowman");
        var grunt = U("Unit_YellowTurban");
        var scout = U("Unit_HideoutScout");
        var banshun = U("Unit_Banshun");
        var dongzhou = U("Unit_Dongzhou");
        var shadow = U("Unit_ShadowArcher");
        var axe = U("Unit_MountainAxe");
        EnemyUnitEntry N(UnitData u) => E(u, -1); // 일반 적: 패시브는 레벨로 열린다

        // 형남 4군 (12-23, GDD 16.7): 그물 사냥꾼이 묶고, 계양 기병이 몰아친다
        // 남은 자리에는 산적도 섞인다 (12-23): 척후병 표식 + 사냥감 노리기, 산적 구간에서 놓친 유닛을 회유할 기회
        var jnPool = new[] { R(hunter, -1, 2), R(rider, -1, 2), R(infantry, -1, 2), R(grunt, -1, 1), R(scout, -1, 1) };
        EnemyFormation jnNet() => F("그물 매복", "보병이 길을 막은 사이, 숲에서 그물 달린 화살이 날아온다!", N(infantry), null, N(infantry), null, N(hunter));
        EnemyFormation jnDrive() => F("계양 몰이꾼", "계양 기병들이 밧줄을 휘두르며 양쪽에서 몰아온다!", N(rider), null, N(rider), null, N(hunter));
        EnemyFormation jnWood() => F("숲속 사냥꾼들", "나무 사이로 그물을 든 사냥꾼들이 이쪽을 노린다!", null, N(rider), null, N(hunter), null, N(hunter));
        var jingnan = PrWave(PrShuPaths[1], bg,
            "조조의 대군이 신야로 밀려온다. 유비는 백성을 이끌고 남쪽으로 물러났다.\n양양성은 끝내 문을 열어 주지 않았다. 머물 땅을 찾아 형남 4군으로 향한다.",
            "형남 4군을 손에 넣었다!\n이제 서쪽, 익주로 향한다.", null,
            Battle("전투 1", false, 4, 4, jnPool, jnNet(), jnDrive()),
            Battle("전투 2", false, 4, 4, jnPool, jnDrive(), jnWood()),
            Battle("전투 3", false, 5, 5, jnPool, jnNet(), jnWood()),
            Battle("전투 4", false, 5, 5, jnPool, jnNet(), jnDrive(), jnWood()),
            Battle("보스: 계양의 장수", true, 6, 6, jnPool,
                // 진응 '사냥감 지목': 고정 편성. 사냥꾼이 묶고 기병과 진응이 몰아친다 → 후열 사냥꾼부터, 지목되면 [방어]
                Boss(F("진응 부대", "진응: \"조범 태수의 명이다. 이 비차로 네놈들을 사냥해 주마!\"",
                        EP(infantry, 0), EP(chenYing, 0, 1), EP(rider, 1),
                        EP(hunter, 0), null, EP(hunter, 1)),
                    "진응(각성): \"이번엔 둘을 한꺼번에 잡는다. 그물을 펼쳐라!\"",
                    EP(rider, 0, 1).Elite(), EP(chenYing, 0, 1, 2), EP(rider, 0, 1).Elite(),
                    EP(hunter, 0), EP(hunter, 0, 2).Elite(), EP(hunter, 1))));

        var liuPool1 = new[] { R(banshun, -1, 2), R(dongzhou, -1, 2), R(shadow, -1, 2), R(infantry, -1, 1), R(spear, -1, 1), R(bow, -1, 1) };
        EnemyFormation liuWall() => F("동주병 창벽", "동주병이 창벽을 세우고, 어디선가 화살이 날아온다!", N(dongzhou), null, N(dongzhou), null, N(shadow));
        EnemyFormation liuDodge() => F("판순병 유격대", "판순병들이 바위 사이를 날듯이 뛰어 내려온다!", N(banshun), null, N(banshun), null, N(shadow));
        EnemyFormation liuAmbush() => F("숲속 사수대", "경보병 하나가 앞을 막고, 숲속에서 화살이 쏟아진다!", null, N(infantry), null, N(shadow), null, N(shadow));
        var liu1 = PrWave(PrShuPaths[2], bg,
            "익주로 들어가는 험한 산길.\n유장군이 길목마다 숨어 기다리고 있다.",
            "익주 입구의 산길을 뚫었다!\n성도가 멀리 보이기 시작한다.", liuBoss1,
            Battle("전투 1", false, 5, 5, liuPool1, liuWall(), liuDodge()),
            Battle("전투 2", false, 5, 5, liuPool1, liuDodge(), liuAmbush()),
            Battle("전투 3", false, 5, 5, liuPool1, liuWall(), liuAmbush()),
            Battle("전투 4", false, 5, 5, liuPool1, liuWall(), liuDodge(), liuAmbush()));

        var liuPool2 = new[] { R(banshun, -1, 3), R(dongzhou, -1, 3), R(shadow, -1, 3), R(axe, -1, 2), R(bow, -1, 1) };
        EnemyFormation liuAxe() => F("산악 도끼부대", "큰 도끼를 멘 산사람들이 길을 막아섰다!", N(axe), null, N(axe), null, N(shadow));
        EnemyFormation liuGuard() => F("성도 수비대", "창벽 뒤에 사수들이 줄지어 섰다. 성도의 정예다!", N(dongzhou), null, N(dongzhou), N(shadow), null, N(shadow));
        EnemyFormation liuMixed() => F("혼성 정예대", "도끼병과 판순병이 함께 밀려온다!", N(banshun), null, N(axe), null, N(shadow));
        var liu2 = PrWave(PrShuPaths[3], bg,
            "성도가 가까워졌다.\n산을 아는 유장군 정예가 마지막 길목을 막는다.",
            "성도를 손에 넣었다!\n떠돌던 유비군이 마침내 자리를 잡았다.", liuBoss2,
            Battle("전투 1", false, 5, 5, liuPool2, liuAxe(), liuGuard()),
            Battle("전투 2", false, 5, 5, liuPool2, liuMixed(), liuAxe()),
            Battle("전투 3", false, 6, 6, liuPool2, liuGuard(), liuMixed()),
            Battle("전투 4", false, 6, 6, liuPool2, liuAxe(), liuGuard(), liuMixed()));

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
