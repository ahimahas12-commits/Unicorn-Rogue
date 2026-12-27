using UnicornRogue.Wave;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnicornRogue;
using UnicornRogue.Battle;

/// <summary>
/// [Tools > Unicorn Rogue > 4. 전투 씬 만들기 (웨이브 + 테스트)]
///
/// 전투 화면이 있는 씬 2개를 한 번에 (다시) 만든다. 칸 · 유닛 연출은 같은 코드(BuildSlot)로 만들어서 두 씬이 항상 같다.
///   1) Assets/Scenes/WaveBattle.unity — 실제 게임 (웨이브 흐름, 대화창, 편성). 빌드 씬 목록에 넣는다.
///   2) Assets/Scenes/BattleTest.unity — 전투 한 판만 따로 확인하는 씬.
/// 먼저 1번(유닛 데이터) · 2번(웨이브 데이터)을 실행해야 한다.
///
/// BattleTest 씬:
///   · 진형 칸 12개 (아군 왼쪽 / 적군 오른쪽, 전열 3 + 후열 3) — 유닛 그림 · HP 바 · 이름 · 떠오르는 글자
///   · 화면 UI — 라운드 표시, 결과, 전투 기록, [다음 라운드] [자동] [배속] [리셋] 버튼
///   · BattleTestController — 진형 설정은 인스펙터에서. 씬을 다시 만들어도 진형 설정은 유지된다.
/// </summary>
public static class URBattleSceneBuilder
{
    public const string TestScenePath = "Assets/Scenes/BattleTest.unity";
    public const string WaveScenePath = "Assets/Scenes/WaveBattle.unity";
    private const string FontSrc   = "Assets/Art/Fonts/Galmuri11.ttf";
    private const string WhitePath = "Assets/Art/UI/UR_White.png";
    private const string WhiteLeftPath = "Assets/Art/UI/UR_WhiteLeft.png";
    private const string MatPath   = "Assets/Art/Materials/UR_SpriteUnlit.mat";
    private const string ArrowPath = "Assets/Art/UI/UR_Arrow.png";
    private const string FloorRingPath = "Assets/Art/UI/UR_FloorRing.png";
    private const string FloorShadowPath = "Assets/Art/UI/UR_FloorShadow.png";
    private const string AimHeadPath = "Assets/Art/UI/UR_AimHead.png";
    private const string CardShapePath = "Assets/Art/UI/UR_CardShape.png";
    private const string ShadeDownPath = "Assets/Art/UI/UR_ShadeDown.png";
    private const string OrbPath = "Assets/Art/UI/UR_Orb.png";
    private const string FootGlowPath = "Assets/Art/UI/UR_FootGlow.png";
    private const string DownArrowPath = "Assets/Art/UI/UR_DownArrow.png";
    private const string SkullPath = "Assets/Art/UI/UR_Skull.png";
    private const string FlashShaderName = "UR/SpriteSilhouette";
    private const string FlashMatPath = "Assets/Art/Materials/UR_SpriteSilhouette.mat";
    /// <summary>유닛 그림을 칸 가운데보다 얼마나 내릴지 (HP 바에 발이 가깝게)</summary>
    private const float BodyDrop = 0.45f;
    /// <summary>발이 닿는 높이 (칸 중심 기준): 바닥 그림자 · 차례 고리 · 대상 고리의 가운데</summary>
    private const float FootY = -0.89f;
    /// <summary>HP 바 높이 (칸 중심 기준)</summary>
    private const float HpY = -1.23f;

    // 진형 배치 (월드 좌표)
    private const float FrontX = 2.6f;
    private const float BackX  = 5.6f;
    private static readonly float[] SlotY = { 3.7f, 1.545f, -0.61f };

    internal static Font font;
    private static Sprite white, whiteLeft, arrowSprite, ringSprite, floorSprite, aimHeadSprite, cardSprite, shadeSprite, orbSprite, glowSprite, downArrowSprite, skullSprite;
    private static Material spriteMat, flashMat;
    private static Camera mainCam;

    [MenuItem("Tools/Unicorn Rogue/4. 전투 씬 만들기 (웨이브 + 테스트)", priority = 5)]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        InitShared();
        BuildTestScene();
        BuildWaveScene(); // 마지막에 만든 웨이브 씬이 열린 채로 끝난다
        Debug.Log("[URBattleSceneBuilder] 전투 씬 2개 완료: " + WaveScenePath + " · " + TestScenePath);
    }

    // ─────────────────────────────────────────────────────────────
    // BattleTest 씬: 인스펙터에서 진형을 넣고 전투 한 판만 확인
    // ─────────────────────────────────────────────────────────────

    private static void BuildTestScene()
    {
        // 기존 진형 설정 보존
        UnitData[] aF = null, aB = null, eF = null, eB = null;
        if (File.Exists(TestScenePath))
        {
            EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            var old = Object.FindFirstObjectByType<BattleTestController>();
            if (old != null) { aF = old.allyFront; aB = old.allyBack; eF = old.enemyFront; eB = old.enemyBack; }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildCamera();
        var controller = new GameObject("BattleTestController").AddComponent<BattleTestController>();

        var field = new GameObject("Battlefield").transform;
        BuildGround(field);
        for (int i = 0; i < 6; i++)
        {
            controller.allySlots[i]  = BuildSlot(field, "Ally",  i, false);
            controller.enemySlots[i] = BuildSlot(field, "Enemy", i, true);
        }
        controller.intentLines = BuildIntentLines(field);
        var aim = BuildAimArrow(field);

        BuildUI(controller);
        controller.commandPanel.aimArrow = aim;
        controller.intentLines.turnOrderBar = controller.turnOrderBar; // 순서 바 적 카드에 마우스 → 선 · 예상 피해
        controller.intentLines.commandPanel = controller.commandPanel; // 마우스 올림은 기술을 고를 때만 (12-22)
        EnsureEventSystem();

        controller.allyFront  = aF ?? DefaultSetup("Unit_LightInfantry", "Unit_LightInfantry", "Unit_ScoutCavalry");
        controller.allyBack   = aB ?? DefaultSetup(null, "Unit_ShortBowman", null);
        controller.enemyFront = eF ?? DefaultSetup("Unit_ScoutCavalry", "Unit_LightInfantry", "Unit_LightInfantry");
        controller.enemyBack  = eB ?? DefaultSetup("Unit_ShortBowman", null, "Unit_ShortBowman");

        URBuildUtil.EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, TestScenePath);
        Selection.activeGameObject = controller.gameObject;
        Debug.Log("[URBattleSceneBuilder] 전투 테스트 씬 저장 완료: " + TestScenePath + " — BattleTestController 인스펙터에서 진형을 고치고 Play.");
    }

    /// <summary>글꼴 · 흰 네모 · 스프라이트 재질 준비. 웨이브 씬 빌드에서도 쓴다.</summary>
    public static void InitShared()
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        white = URBuildUtil.WhiteSprite(WhitePath, new Vector2(0.5f, 0.5f));
        whiteLeft = URBuildUtil.WhiteSprite(WhiteLeftPath, new Vector2(0f, 0.5f));
        spriteMat = GetSpriteMaterial();
        arrowSprite = ArrowSprite();
        ringSprite = FloorRingSprite();
        floorSprite = FloorShadowSprite();
        aimHeadSprite = AimHeadSprite();
        cardSprite = CardShapeSprite();
        shadeSprite = ShadeDownSprite();
        orbSprite = OrbSprite();
        glowSprite = FootGlowSprite();
        downArrowSprite = DownArrowSprite();
        skullSprite = SkullSprite();
        flashMat = GetFlashMaterial();
    }

    /// <summary>피격 번쩍임 재질 (Assets/Art/Shaders/UR_SpriteSilhouette.shader — Ninetails TB_SpriteSilhouette 복사).</summary>
    private static Material GetFlashMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(FlashMatPath);
        if (mat != null) return mat;
        var shader = Shader.Find(FlashShaderName);
        if (shader == null)
        {
            Debug.LogWarning("[URBattleSceneBuilder] " + FlashShaderName + " 셰이더가 없어서 피격 번쩍임이 꺼집니다 (Assets/Art/Shaders 확인).");
            return null;
        }
        URBuildUtil.EnsureFolder("Assets/Art/Materials");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, FlashMatPath);
        return mat;
    }

    /// <summary>오른쪽을 향한 가는 화살 (16×3 픽셀, PPU 16 → 길이 1). Ninetails TBTest의 화살 모양.</summary>
    private static Sprite ArrowSprite()
    {
        if (!File.Exists(ArrowPath))
        {
            const int W = 16, H = 3;
            var shaft = new Color32(165, 120, 70, 255);
            var head = new Color32(225, 225, 235, 255);
            var feath = new Color32(245, 245, 245, 255);
            var clear = new Color32(0, 0, 0, 0);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color32 c;
                if (x >= 13) c = (y == 1 || x == 13) ? head : clear;   // 촉
                else if (x <= 2) c = y == 1 ? shaft : feath;         // 깃
                else c = y == 1 ? shaft : clear;                     // 대
                px[y * W + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            URBuildUtil.EnsureFolder(Path.GetDirectoryName(ArrowPath).Replace('\\', '/'));
            File.WriteAllBytes(ArrowPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ArrowPath);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(ArrowPath);
        if (imp.textureType != TextureImporterType.Sprite || !Mathf.Approximately(imp.spritePixelsPerUnit, 16f))
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 16f;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(ArrowPath);
    }

    /// <summary>그림을 코드로 그려 PNG로 저장하고 스프라이트로 불러온다 (이미 있으면 불러오기만).</summary>
    private static Sprite ProcSprite(string path, int w, int h, float ppu, bool smooth, System.Func<int, int, Color32> pixel)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            tex.SetPixels32(px);
            tex.Apply();
            URBuildUtil.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var filter = smooth ? FilterMode.Bilinear : FilterMode.Point;
        // 2D 프로젝트는 새 그림을 처음부터 스프라이트 (여러 장 모드 · 흐림)로 가져온다. 종류만 보고 넘어가면 9조각 늘리기가 깨져서 모두 확인한다 (12-27)
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.filterMode != filter
            || imp.textureCompression != TextureImporterCompression.Uncompressed || !Mathf.Approximately(imp.spritePixelsPerUnit, ppu))
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = filter;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private const int FloorW = 68, FloorH = 24;
    private const float FloorPpu = 36f;

    /// <summary>바닥 타원 (FloorW × FloorH)의 가장자리에서 안쪽으로 몇 픽셀인가 (밖이면 음수).</summary>
    private static float FloorDepth(int x, int y)
    {
        float a = FloorW / 2f, b = FloorH / 2f;
        float dx = (x + 0.5f - a) / a, dy = (y + 0.5f - b) / b;
        float rad = Mathf.Sqrt(dx * dx + dy * dy);
        float slope = Mathf.Sqrt(dx * dx / (a * a) + dy * dy / (b * b)) / Mathf.Max(0.001f, rad);
        return (1f - rad) / Mathf.Max(0.001f, slope);
    }

    /// <summary>발밑 고리 (흰색: 차례 = 노랑, 고를 수 있는 대상 = 빨강을 입혀 쓴다).</summary>
    public static Sprite FloorRingSprite() => ProcSprite(FloorRingPath, FloorW, FloorH, FloorPpu, false, (x, y) =>
    {
        float d = FloorDepth(x, y);
        return new Color32(255, 255, 255, (byte)(d >= 0f && d < 2.2f ? 255 : 0));
    });

    /// <summary>칸마다 깔리는 어두운 바닥 타원 (가장자리는 옅은 흰 줄).</summary>
    public static Sprite FloorShadowSprite() => ProcSprite(FloorShadowPath, FloorW, FloorH, FloorPpu, false, (x, y) =>
    {
        float d = FloorDepth(x, y);
        return d < 0f ? new Color32(0, 0, 0, 0) : d < 1f ? new Color32(255, 255, 255, 20) : new Color32(0, 0, 0, (byte)(d > 4f ? 150 : 110));
    });

    /// <summary>겨눔 화살의 촉 (오른쪽을 향한 세모, 0.4 × 0.56).</summary>
    private static Sprite AimHeadSprite()
    {
        const int W = 20, H = 28;
        return ProcSprite(AimHeadPath, W, H, 50f, false, (x, y) =>
            Mathf.Abs(y + 0.5f - H / 2f) <= (W - x) * (H / 2f) / W ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0));
    }

    /// <summary>카드 · 대화 상자 · 전투 버튼의 모양: 네 귀퉁이가 네모나게 파인 흰 판 (9조각 늘리기).</summary>
    public static Sprite CardShapeSprite()
    {
        const int N = 24, Cut = 6;
        var sp = ProcSprite(CardShapePath, N, N, 100f, false, (x, y) =>
            (x < Cut || x >= N - Cut) && (y < Cut || y >= N - Cut) ? new Color32(0, 0, 0, 0) : new Color32(255, 255, 255, 255));
        var imp = (TextureImporter)AssetImporter.GetAtPath(CardShapePath);
        var border = new Vector4(8, 8, 8, 8);
        if (imp.spriteBorder != border)
        {
            imp.spriteBorder = border;
            imp.SaveAndReimport();
            sp = AssetDatabase.LoadAssetAtPath<Sprite>(CardShapePath);
        }
        return sp;
    }

    /// <summary>위는 투명하고 아래로 갈수록 진해지는 흰 그늘 (색을 입혀 쓴다).</summary>
    private static Sprite ShadeDownSprite()
    {
        const int H = 64;
        return ProcSprite(ShadeDownPath, 4, H, 100f, true, (x, y) => new Color32(255, 255, 255, (byte)(255 * (H - 1 - y) / (H - 1))));
    }

    /// <summary>기력 구슬 (하늘색, 어두운 테두리, 왼쪽 위 반짝임).</summary>
    public static Sprite OrbSprite()
    {
        const int N = 64;
        return ProcSprite(OrbPath, N, N, 100f, true, (x, y) =>
        {
            float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
            float rad = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01((1f - rad) * N / 2f);
            if (rad > 0.88f) return new Color32(11, 26, 44, (byte)(a * 255));
            float hx = dx + 0.3f, hy = dy - 0.4f;
            float h = Mathf.Sqrt(hx * hx + hy * hy);
            var c = h < 0.2f ? new Color(0.9f, 0.97f, 1f) : h < 0.45f ? Color.Lerp(new Color(0.9f, 0.97f, 1f), new Color(0.4f, 0.82f, 1f), (h - 0.2f) / 0.25f)
                : Color.Lerp(new Color(0.4f, 0.82f, 1f), new Color(0.12f, 0.5f, 0.77f), (h - 0.45f) / 0.95f);
            return c;
        });
    }

    /// <summary>발밑에 깔리는 부드러운 빛 타원 (가운데 진하고 가장자리로 갈수록 투명).</summary>
    private static Sprite FootGlowSprite()
    {
        const int W = 64, H = 24;
        return ProcSprite(FootGlowPath, W, H, 32f, true, (x, y) =>
        {
            float dx = (x + 0.5f - W / 2f) / (W / 2f), dy = (y + 0.5f - H / 2f) / (H / 2f);
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - r);
            a = a * a;
            return new Color32(255, 255, 255, (byte)(a * 255));
        });
    }

    /// <summary>머리 위 ▼ (16×12, 검은 테두리).</summary>
    private static Sprite DownArrowSprite()
    {
        const int W = 16, H = 12;
        return ProcSprite(DownArrowPath, W, H, 24f, false, (x, y) =>
        {
            float half = (y + 1) * (W / 2f) / H; // 아래(y=0)가 뾰족
            float cx = W / 2f - 0.5f;
            float d = Mathf.Abs(x - cx);
            if (d > half) return new Color32(0, 0, 0, 0);
            bool edge = d > half - 1.5f || y >= H - 2 || y == 0;
            return edge ? new Color32(30, 20, 10, 255) : new Color32(255, 255, 255, 255);
        });
    }

    /// <summary>예상 피해로 쓰러질 수 있을 때 머리 위 해골 (12×12 픽셀, 검은 테두리, GDD 18.2).</summary>
    private static Sprite SkullSprite()
    {
        string[] rows =
        {
            "...######...",
            "..#WWWWWW#..",
            ".#WWWWWWWW#.",
            "#WWWWWWWWWW#",
            "#W##WWWW##W#",
            "#W##WWWW##W#",
            "#WWWW##WWWW#",
            ".#WWWWWWWW#.",
            "..#W#WW#W#..",
            "..#WWWWWW#..",
            "...#W##W#...",
            "....####....",
        };
        const int N = 12;
        return ProcSprite(SkullPath, N, N, 20f, false, (x, y) =>
        {
            char c = rows[N - 1 - y][x]; // 그림은 위에서부터, 텍스처는 아래에서부터
            if (c == 'W') return new Color32(255, 255, 255, 255);
            if (c == '#') return new Color32(25, 10, 10, 255);
            return new Color32(0, 0, 0, 0);
        });
    }

    private static UnitData[] DefaultSetup(string a, string b, string c)
    {
        return new[] { LoadUnit(a), LoadUnit(b), LoadUnit(c) };
    }

    private static UnitData LoadUnit(string file)
    {
        return string.IsNullOrEmpty(file) ? null
            : AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{file}.asset");
    }

    private static Material GetSpriteMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat != null) return mat;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) return null;
        URBuildUtil.EnsureFolder("Assets/Art/Materials");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, MatPath);
        return mat;
    }

    // ─────────────────────────────────────────────────────────────
    // 월드
    // ─────────────────────────────────────────────────────────────

    internal static Camera BuildCamera()
    {
        // 16:9가 아닌 화면에서 남는 부분을 검게 칠하는 배경 카메라 (아무것도 그리지 않음)
        var bgGo = new GameObject("LetterboxCamera");
        var bg = bgGo.AddComponent<Camera>();
        bg.orthographic = true;
        bg.depth = -100f;
        bg.cullingMask = 0;
        bg.clearFlags = CameraClearFlags.SolidColor;
        bg.backgroundColor = Color.black;
        bgGo.transform.position = new Vector3(0f, 0f, -10f);

        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.depth = 0f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.13f, 0.15f, 0.18f);
        go.transform.position = new Vector3(0f, 0f, -10f);
        go.AddComponent<AudioListener>();
        var keeper = go.AddComponent<AspectRatioKeeper>();
        keeper.targetWidth = URProjectSettingsBuilder.Width;
        keeper.targetHeight = URProjectSettingsBuilder.Height;
        go.AddComponent<BattleFx>(); // 전투 연출 (멈춤 · 흔들림 · 줌, GDD 17장)
        mainCam = cam;
        return cam;
    }

    private static void BuildGround(Transform parent)
    {
        var g = NewSprite(parent, "Ground", white, new Color(0.22f, 0.26f, 0.2f), -100);
        g.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        g.transform.localScale = new Vector3(16f, 7.6f, 1f);

        var line = NewSprite(parent, "CenterLine", white, new Color(1f, 1f, 1f, 0.12f), -99);
        line.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        line.transform.localScale = new Vector3(0.05f, 7.6f, 1f);
    }

    /// <param name="index">0~2 전열(위→아래), 3~5 후열(위→아래)</param>
    internal static UnitSlotView BuildSlot(Transform parent, string side, int index, bool enemy)
    {
        bool front = index < 3;
        int lane = index % 3;
        float x = (front ? FrontX : BackX) * (enemy ? 1f : -1f);
        string rowName = front ? "Front" : "Back";

        var root = new GameObject($"{side}_{rowName}{lane}");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(x, SlotY[lane], 0f);
        var view = root.AddComponent<UnitSlotView>();
        view.faceLeft = enemy;

        int order = lane * 10; // 아래 줄이 앞에 보이게

        var marker = NewSprite(root.transform, "EmptyMarker", white, new Color(1f, 1f, 1f, 0.08f), order);
        marker.transform.localPosition = new Vector3(0f, -0.6f, 0f);
        marker.transform.localScale = new Vector3(1.6f, 0.4f, 1f);
        view.emptyMarker = marker;

        var floor = NewSprite(root.transform, "FloorShadow", floorSprite, Color.white, order - 3);
        floor.transform.localPosition = new Vector3(0f, FootY, 0f);
        view.floorShadow = floor;

        var body = NewSprite(root.transform, "Body", null, Color.white, order + 1);
        body.transform.localPosition = new Vector3(0f, -BodyDrop, 0f);
        view.body = body;

        // 보스 버프 '부하 뒤에 숨기' (산적두목): 몸 뒤 금빛 (평소엔 숨김)
        var guardAura = NewSprite(root.transform, "GuardAura", glowSprite, view.followerGuardColor, order);
        guardAura.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        guardAura.transform.localScale = new Vector3(1.4f, 4.2f, 1f);
        guardAura.gameObject.SetActive(false);
        view.guardAura = guardAura;

        if (flashMat != null)
        {
            var flash = NewSprite(root.transform, "HitFlash", null, Color.white, order + 2);
            flash.sharedMaterial = flashMat;
            flash.transform.localPosition = body.transform.localPosition;
            flash.enabled = false;
            view.flash = flash;

            // 정예 금색 테두리 (12-25): 몸 그림을 사방으로 1픽셀씩 밀어 한 색으로 칠한 4장. 몸 바로 뒤, 평소엔 꺼둠
            const float pixel = 1f / 16f; // 유닛 그림 1픽셀 (URUnitDataBuilder.PixelsPerUnit)
            var dirs = new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
            view.eliteOutline = new SpriteRenderer[dirs.Length];
            for (int i = 0; i < dirs.Length; i++)
            {
                var o = NewSprite(body.transform, "EliteOutline_" + i, null, view.eliteColor, order);
                o.sharedMaterial = flashMat;
                o.transform.localPosition = dirs[i] * pixel;
                o.enabled = false;
                view.eliteOutline[i] = o;
            }

            // 몸 가장자리 빛 (12-27): 차례 = 노랑, 겨눈 적 = 주황. 정예 테두리보다 한 픽셀 더 바깥, 몸 뒤
            view.glowOutline = new SpriteRenderer[8];
            for (int i = 0; i < view.glowOutline.Length; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var o = NewSprite(body.transform, "Glow_" + i, null, view.turnMarkerColor, order - 1);
                o.sharedMaterial = flashMat;
                o.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (pixel * 1.6f);
                o.enabled = false;
                view.glowOutline[i] = o;
            }
        }

        var arrow = NewSprite(root.transform, "Arrow", arrowSprite, Color.white, 200);
        arrow.gameObject.SetActive(false);
        view.arrow = arrow;
        view.volleyArrows = new SpriteRenderer[3];
        view.volleyArrows[0] = arrow;
        for (int i = 1; i < view.volleyArrows.Length; i++)
        {
            var va = NewSprite(root.transform, "Arrow" + (i + 1), arrowSprite, Color.white, 200);
            va.gameObject.SetActive(false);
            view.volleyArrows[i] = va;
        }

        // 수동 모드: 발밑 고리 (차례 = 노랑, 고를 수 있는 대상 = 빨강). 몸 그림 뒤에 그린다
        var turnMarker = NewSprite(root.transform, "TurnMarker", ringSprite, view.turnMarkerColor, order);
        turnMarker.transform.localPosition = new Vector3(0f, FootY, 0f);
        turnMarker.gameObject.SetActive(false);
        view.turnMarker = turnMarker;
        var targetMarker = NewSprite(root.transform, "TargetMarker", ringSprite, view.targetMarkerColor, order);
        targetMarker.transform.localPosition = new Vector3(0f, FootY, 0f);
        targetMarker.gameObject.SetActive(false);
        view.targetMarker = targetMarker;
        // 고리 밑 빛나는 타원 (고리의 자식이라 같이 켜지고 꺼진다)
        var turnGlow = NewSprite(turnMarker.transform, "Glow", glowSprite, view.turnMarkerColor, order);
        turnGlow.transform.localPosition = new Vector3(0f, 0f, 0f);
        turnGlow.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        view.turnGlow = turnGlow;
        var targetGlow = NewSprite(targetMarker.transform, "Glow", glowSprite, view.targetMarkerColor, order);
        targetGlow.transform.localPosition = new Vector3(0f, 0f, 0f);
        targetGlow.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        view.targetGlow = targetGlow;
        turnGlow.sortingOrder = targetGlow.sortingOrder = order - 1; // 빛은 고리 · 몸 그림 뒤
        // 지금 기술이 닿지 않는 뒷열: 머리 위 방패
        var blockedMark = NewSprite(root.transform, "BlockedMark", URUnitDataBuilder.LoadSkillIcon("Defend"), Color.white, order + 6);
        blockedMark.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        blockedMark.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
        blockedMark.gameObject.SetActive(false);
        view.blockedMark = blockedMark;

        var hpRoot = new GameObject("HpBar").transform;
        hpRoot.SetParent(root.transform, false);
        hpRoot.localPosition = new Vector3(0f, HpY, 0f);
        var back = NewSprite(hpRoot, "Back", white, new Color(0f, 0f, 0f, 0.7f), order + 3);
        back.transform.localScale = new Vector3(1.5f, 0.18f, 1f);
        view.hpRoot = hpRoot;
        // 닿지 않는 적의 HP 바 · 버팀칸을 덮는 그늘
        var blockedShade = NewSprite(hpRoot, "BlockedShade", white, new Color(0f, 0f, 0f, 0.7f), order + 7);
        blockedShade.transform.localPosition = new Vector3(0f, -0.07f, 0f);
        blockedShade.transform.localScale = new Vector3(1.5f, 0.32f, 1f);
        blockedShade.gameObject.SetActive(false);
        view.blockedShade = blockedShade;
        // 채우기 비율은 FillPivot의 scale.x(0~1)로 조절한다
        var fillPivot = new GameObject("FillPivot").transform;
        fillPivot.SetParent(hpRoot, false);
        fillPivot.localPosition = new Vector3(-0.72f, 0f, 0f);
        // 흰 잔상 (맞으면 남았다가 천천히 줄어듦, GDD 18.1) — 채우기 뒤에 그린다
        var ghostPivot = new GameObject("GhostPivot").transform;
        ghostPivot.SetParent(hpRoot, false);
        ghostPivot.localPosition = new Vector3(-0.72f, 0f, 0f);
        var ghost = NewSprite(ghostPivot, "Ghost", whiteLeft, new Color(1f, 1f, 1f, 0.9f), order + 4);
        ghost.transform.localScale = new Vector3(1.44f, 0.12f, 1f);
        view.hpGhost = ghostPivot;
        var fill = NewSprite(fillPivot, "Fill", whiteLeft, enemy ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.35f, 0.85f, 0.4f), order + 5);
        fill.transform.localScale = new Vector3(1.44f, 0.12f, 1f);
        fillPivot.SetAsLastSibling();
        view.hpFill = fillPivot;
        view.hpBarLeft = -0.72f;
        view.hpBarWidth = 1.44f;
        // 예상 피해 칸 (깜빡임, GDD 18.2) — 위치 · 폭은 UnitSlotView.ShowPreview가 정한다
        var previewPivot = new GameObject("PreviewPivot").transform;
        previewPivot.SetParent(hpRoot, false);
        previewPivot.localPosition = new Vector3(-0.72f, 0f, 0f);
        var preview = NewSprite(previewPivot, "Preview", whiteLeft, view.previewColor, order + 6);
        preview.transform.localScale = new Vector3(1.44f, 0.14f, 1f);
        previewPivot.gameObject.SetActive(false);
        view.hpPreview = previewPivot;
        view.hpPreviewSprite = preview;
        // 쓰러질 수 있으면 예상 피해 위 해골
        var skull = NewSprite(root.transform, "KillMark", skullSprite, Color.white, 255);
        skull.transform.localPosition = view.killMarkPosition;
        skull.gameObject.SetActive(false);
        view.killMark = skull;

        // 버팀칸 (HP 바 바로 아래, 최대 8칸 — 위치 · 폭 · 개수는 UnitSlotView.SetBreak가 맞춘다)
        view.breakPips = new SpriteRenderer[MaxBreakPips];
        for (int i = 0; i < MaxBreakPips; i++)
        {
            var pip = NewSprite(hpRoot, "BreakPip" + i, white, new Color(1f, 0.85f, 0.3f), order + 4);
            pip.transform.localPosition = new Vector3(0f, -0.17f, 0f);
            pip.transform.localScale = new Vector3(0.2f, 0.09f, 1f);
            pip.gameObject.SetActive(false);
            view.breakPips[i] = pip;
        }

        // 기력 (12-27, 아군만): 버팀칸 바로 아래 하늘색 마름모 3개. 마우스를 올리거나 Tab을 누를 때만 (차례인 유닛은 왼쪽 아래 구슬)
        if (!enemy)
        {
            view.energyPips = new SpriteRenderer[BattleUnit.MaxEnergy];
            for (int i = 0; i < view.energyPips.Length; i++)
            {
                var ep = NewSprite(hpRoot, "EnergyPip" + i, white, view.energyColor, order + 4);
                ep.transform.localPosition = new Vector3((i - (view.energyPips.Length - 1) / 2f) * 0.24f, -0.31f, 0f);
                ep.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                ep.transform.localScale = new Vector3(0.11f, 0.11f, 1f);
                ep.gameObject.SetActive(false);
                view.energyPips[i] = ep;
            }
        }

        // PR 모드: 전투 뒤 경험치 막대 (버팀칸 자리, 평소엔 숨김) · 레벨업 화살표 (머리 위 ▲)
        var expRoot = new GameObject("ExpBar").transform;
        expRoot.SetParent(hpRoot, false);
        expRoot.localPosition = new Vector3(0f, -0.17f, 0f);
        var expBack = NewSprite(expRoot, "Back", white, new Color(0f, 0f, 0f, 0.75f), order + 3);
        expBack.transform.localScale = new Vector3(1.5f, 0.1f, 1f);
        var expPivot = new GameObject("FillPivot").transform;
        expPivot.SetParent(expRoot, false);
        expPivot.localPosition = new Vector3(-0.72f, 0f, 0f);
        var expFill = NewSprite(expPivot, "Fill", whiteLeft, new Color(0.35f, 0.7f, 1f), order + 5);
        expFill.transform.localScale = new Vector3(1.44f, 0.06f, 1f);
        expRoot.gameObject.SetActive(false);
        view.expRoot = expRoot;
        view.expFill = expPivot;
        var lvArrow = NewSprite(root.transform, "LevelUpArrow", downArrowSprite, new Color(0.45f, 1f, 0.45f), 252);
        lvArrow.transform.localPosition = new Vector3(0f, view.levelUpArrowY, 0f);
        lvArrow.transform.localRotation = Quaternion.Euler(0f, 0f, 180f); // ▼ 를 뒤집어 ▲
        lvArrow.transform.localScale = new Vector3(1.3f, 1.3f, 1f);
        lvArrow.gameObject.SetActive(false);
        view.levelUpArrow = lvArrow;

        // 글자용 월드 캔버스
        var canvasGo = new GameObject("Labels", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100 + order;
        var crt = (RectTransform)canvasGo.transform;
        crt.sizeDelta = new Vector2(300f, 300f);
        crt.localScale = Vector3.one * 0.01f;

        view.nameText = NewText(crt, "Name", "", 22, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, enemy ? -178f : -190f), new Vector2(300f, 56f)); // 아군은 기력 아래로
        view.nameText.supportRichText = true;
        var nOutline = view.nameText.gameObject.AddComponent<Outline>();
        nOutline.effectColor = Color.black;
        nOutline.effectDistance = new Vector2(2f, -2f);
        view.nameText.gameObject.SetActive(false); // 이름 · HP 숫자는 마우스를 올리거나 Tab을 누를 때만 (12-27)
        // 겨눈 유닛 오른쪽: 큰 예상 피해 + 그 아래 명중 (12-27)
        Text Aim(string name, int size, float y, float h)
        {
            var t = NewText(crt, name, "", size, TextAnchor.MiddleLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(202f, y), new Vector2(220f, h));
            t.supportRichText = true;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(3f, -3f);
            t.gameObject.SetActive(false);
            return t;
        }
        view.aimText = Aim("AimDamage", 66, 7f, 74f);
        view.aimSubText = Aim("AimHit", 27, -55f, 34f);
        // 약점: 평소엔 숨김, 적에게 마우스를 올리거나 Tab을 누를 때만 (IntentLines)
        view.weaknessText = NewText(crt, "Weakness", "", 22, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -218f), new Vector2(300f, 28f));
        var wOutline = view.weaknessText.gameObject.AddComponent<Outline>();
        wOutline.effectColor = Color.black;
        wOutline.effectDistance = new Vector2(2f, -2f);
        view.weaknessText.gameObject.SetActive(false);
        // 회유 대상 고르기: 발밑 바로 아래 '회유 45%' / '회유 불가' (GDD 19장)
        view.persuadeText = NewText(crt, "Persuade", "", 24, TextAnchor.MiddleCenter, new Color(0.5f, 1f, 0.6f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -122f), new Vector2(300f, 30f)); // 12-21: 발밑 바로 아래 (아랫줄도 명령 칸에 안 가리게)
        var pOutline = view.persuadeText.gameObject.AddComponent<Outline>();
        pOutline.effectColor = Color.black;
        pOutline.effectDistance = new Vector2(2f, -2f);
        view.persuadeText.gameObject.SetActive(false);
        view.brokenText = NewText(crt, "Broken", "무너짐", 26, TextAnchor.MiddleCenter, new Color(1f, 0.5f, 0.2f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 125f), new Vector2(200f, 34f));
        var bOutline = view.brokenText.gameObject.AddComponent<Outline>();
        bOutline.effectColor = Color.black;
        bOutline.effectDistance = new Vector2(2f, -2f);
        view.brokenText.gameObject.SetActive(false);
        view.floatText = NewText(crt, "Float", "", 30, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(300f, 50f));
        view.floatText.rectTransform.anchoredPosition = Vector2.zero;
        var outline = view.floatText.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2f, -2f);
        // 떠오르는 글자는 유닛 머리 위에서 시작
        var floatHolder = new GameObject("FloatHolder", typeof(RectTransform)).GetComponent<RectTransform>();
        floatHolder.SetParent(crt, false);
        floatHolder.anchoredPosition = new Vector2(0f, 90f);
        floatHolder.sizeDelta = new Vector2(300f, 50f);
        view.floatText.rectTransform.SetParent(floatHolder, false);
        view.floatText.rectTransform.anchoredPosition = Vector2.zero;
        // 겹쳐 뜨는 글자용 (floatText 포함 4개)
        view.floatPool = new Text[4];
        view.floatPool[0] = view.floatText;
        for (int i = 1; i < view.floatPool.Length; i++)
        {
            var ft = NewText(floatHolder, "Float" + (i + 1), "", 30, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 50f));
            var fo = ft.gameObject.AddComponent<Outline>();
            fo.effectColor = Color.black;
            fo.effectDistance = new Vector2(2f, -2f);
            view.floatPool[i] = ft;
        }

        // 상태 칸 (12-18): HP 바 바로 위 왼쪽부터 색 네모 + 한 글자 (기절 · 도발 · 표식 · 공방명속↓)
        const int chipCount = 6;
        const float chipSize = 30f, chipGap = 3f; // 12-24: 24 → 30 (잘 안 보여서)
        view.statusChips = new GameObject[chipCount];
        view.statusChipImages = new Image[chipCount];
        view.statusChipTexts = new Text[chipCount];
        for (int i = 0; i < chipCount; i++)
        {
            var chip = NewImage(crt, "StatusChip" + i, Color.white);
            chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
            chip.pivot = new Vector2(0.5f, 0.5f);
            chip.sizeDelta = new Vector2(chipSize, chipSize);
            chip.anchoredPosition = new Vector2(-72f + chipSize / 2f + i * (chipSize + chipGap), -111f + chipSize / 2f);
            var chipImg = chip.GetComponent<Image>();
            chipImg.raycastTarget = false;
            chip.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            var letter = NewText(chip, "Letter", "", 22, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(chipSize, chipSize));
            letter.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            chip.gameObject.SetActive(false);
            view.statusChips[i] = chip.gameObject;
            view.statusChipImages[i] = chipImg;
            view.statusChipTexts[i] = letter;
        }
        // 상태 설명 상자: 상태 네모에 마우스를 올리면 네모 바로 위에 (12-24, 전에는 이름 아래). 다른 유닛 그림 · 글자 위에 그리도록 따로 정렬
        var tip = new GameObject("StatusTip", typeof(RectTransform), typeof(Canvas), typeof(Image),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        tip.SetParent(crt, false);
        tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 0.5f);
        tip.pivot = new Vector2(0.5f, 0f);
        tip.anchoredPosition = new Vector2(0f, -111f + chipSize + 6f);
        tip.sizeDelta = new Vector2(440f, 40f);
        var tipCanvas = tip.GetComponent<Canvas>();
        tipCanvas.overrideSorting = true;
        tipCanvas.sortingOrder = 400;
        var tipImg = tip.GetComponent<Image>();
        tipImg.color = new Color(0.06f, 0.06f, 0.09f, 0.92f);
        tipImg.raycastTarget = false;
        var tipLayout = tip.GetComponent<VerticalLayoutGroup>();
        tipLayout.padding = new RectOffset(12, 12, 8, 8);
        tipLayout.childControlWidth = true;
        tipLayout.childControlHeight = true;
        tipLayout.childForceExpandWidth = true;
        tipLayout.childForceExpandHeight = false;
        var tipFit = tip.GetComponent<ContentSizeFitter>();
        tipFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tipFit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        view.statusTipText = NewText(tip, "Text", "", 20, TextAnchor.UpperLeft, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(416f, 30f));
        view.statusTipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        view.statusTipText.supportRichText = true;
        view.statusTipText.lineSpacing = 1.1f;
        view.statusTip = tip.gameObject;
        tip.gameObject.SetActive(false);

        // 데미지 숫자 (유닛 몸 위, 크게)
        var dmgHolder = new GameObject("DamageHolder", typeof(RectTransform)).GetComponent<RectTransform>();
        dmgHolder.SetParent(crt, false);
        dmgHolder.anchoredPosition = new Vector2(0f, 30f);
        dmgHolder.sizeDelta = new Vector2(300f, 70f);
        view.damageText = NewText(dmgHolder, "Damage", "", 46, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f));
        var dOutline = view.damageText.gameObject.AddComponent<Outline>();
        dOutline.effectColor = Color.black;
        dOutline.effectDistance = new Vector2(3f, -3f);
        view.damageText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -4f);

        return view;
    }

    private const int MaxBreakPips = 8; // 보스 8칸

    /// <summary>적의 다음 수 빨간 포물선: 선 18개를 미리 만들어 꺼 둔다 (적 6명 × 열 전체 공격 3명).</summary>
    private static IntentLines BuildIntentLines(Transform parent)
    {
        var go = new GameObject("IntentLines");
        go.transform.SetParent(parent, false);
        var il = go.AddComponent<IntentLines>();
        il.lines = new LineRenderer[18];
        var width = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.85f, 0.08f), new Keyframe(1f, 0.02f));
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.25f, 0.2f), 0f), new GradientColorKey(new Color(1f, 0.15f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(0.35f, 0f), new GradientAlphaKey(0.95f, 0.8f), new GradientAlphaKey(1f, 1f) });
        for (int i = 0; i < il.lines.Length; i++)
        {
            var lgo = new GameObject("Line" + i);
            lgo.transform.SetParent(go.transform, false);
            var lr = lgo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthCurve = width;
            lr.widthMultiplier = 1f;
            lr.colorGradient = grad;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            if (spriteMat != null) lr.sharedMaterial = spriteMat;
            lr.sortingOrder = 300; // 유닛 · 글자보다 위
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            il.lines[i] = lr;
        }
        return il;
    }

    /// <summary>차례인 유닛에서 겨눈 적까지 바닥 화살 (12-27): 점점 진해지는 선 + 촉. 유닛 그림보다 뒤에 그린다.</summary>
    private static AimArrow BuildAimArrow(Transform parent)
    {
        var go = new GameObject("AimArrow");
        go.transform.SetParent(parent, false);
        var aim = go.AddComponent<AimArrow>();
        var lgo = new GameObject("Line");
        lgo.transform.SetParent(go.transform, false);
        var lr = lgo.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthCurve = AnimationCurve.Linear(0f, 0.1f, 1f, 0.27f);
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.69f, 0.25f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.25f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.93f, 1f) });
        lr.colorGradient = grad;
        if (spriteMat != null) lr.sharedMaterial = spriteMat;
        lr.sortingOrder = -5;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        aim.line = lr;
        aim.head = NewSprite(go.transform, "Head", aimHeadSprite, new Color(1f, 0.42f, 0.25f, 0.93f), -5).transform;
        go.SetActive(false);
        return aim;
    }

    internal static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (spriteMat != null) sr.sharedMaterial = spriteMat;
        return sr;
    }

    // ─────────────────────────────────────────────────────────────
    // 화면 UI
    // ─────────────────────────────────────────────────────────────

    private static void BuildUI(BattleTestController c)
    {
        var canvasGo = new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        // 카메라 기준 UI → 검은 여백 안쪽(16:9 영역)에만 그려진다
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = mainCam;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGo.transform;

        BuildShades(root);
        // 위: 라운드 / 결과 / 진영 이름
        // 라운드 글자는 오른쪽 위 (가운데 위는 사기 막대 자리)
        c.roundText = NewText(root, "RoundText", "준비", 34, TextAnchor.MiddleRight, Color.white,
            new Vector2(1f, 1f), new Vector2(-210f, -45f), new Vector2(360f, 60f));
        c.resultText = NewText(root, "ResultText", "", 48, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f),
            new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1200f, 70f));
        // 공격 순서 바 (라벨 아래, 가운데 정렬)
        c.turnOrderBar = BuildTurnOrderBar(root, 78f);
        c.moraleBar = BuildMoraleBar(root, 22f); // 화면 맨 위 가운데 (공격 순서 바 위)
        NewText(root, "AllyLabel", "아군  (후열 · 전열)", 28, TextAnchor.MiddleCenter, new Color(0.6f, 1f, 0.6f),
            new Vector2(0.25f, 1f), new Vector2(0f, -45f), new Vector2(500f, 50f));
        NewText(root, "EnemyLabel", "(전열 · 후열)  적군", 28, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.6f),
            new Vector2(0.75f, 1f), new Vector2(0f, -45f), new Vector2(500f, 50f));

        // 아래: 전투 기록
        var panel = NewImage(root, "LogPanel", new Color(0f, 0f, 0f, 0.65f));
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(1f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.offsetMin = new Vector2(20f, 20f);
        panel.offsetMax = new Vector2(-340f, 300f);

        var scrollGo = new GameObject("LogScroll", typeof(RectTransform), typeof(ScrollRect));
        var srt = (RectTransform)scrollGo.transform;
        srt.SetParent(panel, false);
        Stretch(srt, 12f);
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(srt, false);
        Stretch(viewport, 0f);
        var content = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var log = content.gameObject.AddComponent<Text>();
        log.font = font;
        log.fontSize = 22;
        log.color = new Color(0.92f, 0.92f, 0.92f);
        log.alignment = TextAnchor.UpperLeft;
        log.horizontalOverflow = HorizontalWrapMode.Wrap;
        log.verticalOverflow = VerticalWrapMode.Overflow;
        log.lineSpacing = 1.1f;
        log.raycastTarget = false;
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        c.logText = log;
        c.logScroll = scroll;
        // 수동 모드 명령 칸 (떠 있는 동안 전투 기록은 숨김)
        c.commandPanel = BuildCommandPanel(root, panel.gameObject);

        // 오른쪽 아래: 버튼
        float bx = -170f;
        var modeBtn = NewButton(root, "ModeButton", BattleMode.Label, new Vector2(bx, 320f), out c.modeButtonLabel);
        modeBtn.GetComponent<Image>().color = new Color(0.45f, 0.3f, 0.6f, 0.95f);
        UnityEventTools.AddPersistentListener(modeBtn.onClick, new UnityAction(c.OnClickMode));
        c.nextRoundButton = NewButton(root, "NextRoundButton", "다음 라운드", new Vector2(bx, 250f), out _);
        UnityEventTools.AddPersistentListener(c.nextRoundButton.onClick, new UnityAction(c.OnClickNextRound));
        var autoBtn = NewButton(root, "AutoButton", "연속 진행: 꺼짐", new Vector2(bx, 180f), out c.autoButtonLabel);
        UnityEventTools.AddPersistentListener(autoBtn.onClick, new UnityAction(c.OnClickAuto));
        var speedBtn = NewButton(root, "SpeedButton", "배속 1x", new Vector2(bx, 110f), out c.speedButtonLabel);
        UnityEventTools.AddPersistentListener(speedBtn.onClick, new UnityAction(c.OnClickSpeed));
        var fxBtn = NewButton(root, "FxButton", BattleFx.Label, new Vector2(bx, 390f), out c.fxButtonLabel);
        UnityEventTools.AddPersistentListener(fxBtn.onClick, new UnityAction(c.OnClickFx));
        var resetBtn = NewButton(root, "ResetButton", "리셋", new Vector2(bx, 40f), out _);
        UnityEventTools.AddPersistentListener(resetBtn.onClick, new UnityAction(c.OnClickReset));
        var testLootBtn = NewButton(root, "BattleLootButton", "전리품", new Vector2(bx, 460f), out var testLootLabel);
        testLootBtn.GetComponent<Image>().color = new Color(0.62f, 0.52f, 0.22f, 0.95f);
        BuildLootPopup(root, c.commandPanel, testLootBtn, testLootLabel, new Vector2(bx, 530f));

        c.gimmickBanner = BuildGimmickBanner(root); // 보스 기믹 예고 띠 (오른쪽 위)
        c.cutIn = BuildCutIn(root); // 맨 위에 덮이도록 마지막에
    }

    internal static Button NewButton(RectTransform parent, string name, string label, Vector2 pos, out Text text)
    {
        var rt = NewImage(parent, name, new Color(0.25f, 0.3f, 0.4f, 0.95f));
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(280f, 60f);
        var img = rt.GetComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        text = NewText(rt, "Label", label, 28, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280f, 60f));
        return btn;
    }

    internal static RectTransform NewImage(RectTransform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return rt;
    }

    internal static Text NewText(RectTransform parent, string name, string value, int size, TextAnchor align, Color color,
        Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.text = value;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    internal static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }

    internal static void EnsureEventSystem()
    {
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.transform.SetAsLastSibling();
    }


    private static readonly Color DialogBorder = new Color(0.85f, 0.75f, 0.5f);

    // ─────────────────────────────────────────────────────────────
    // WaveBattle 씬 (실제 게임)
    //   · 흐르는 배경 + 아군 6칸 / 적군 6칸 (BattleTest와 같은 자리)
    //   · 위: 웨이브 이름 · 전투 번호 / 라운드
    //   · 아래: 대화창 + 오른쪽 버튼 [전투] [편성] · [메인으로] / [지도로] · 전투 중 [자동] [계속] [배속]
    //   · 화면 아무 곳 클릭 = 대화 넘기기, 편성 패널 (메인 화면과 같은 것)
    //   이 씬을 바로 Play 하면 WaveController의 테스트 부대로 진행.
    // ─────────────────────────────────────────────────────────────

    private static void BuildWaveScene()
    {

        // 기존 테스트 설정 보존
        WaveData oldWave = null;
        UnitData[] oldSquad = null;
        int oldLevel = 15;
        if (File.Exists(WaveScenePath))
        {
            EditorSceneManager.OpenScene(WaveScenePath, OpenSceneMode.Single);
            var old = Object.FindFirstObjectByType<WaveController>();
            if (old != null) { oldWave = old.testWave; oldSquad = old.testSquad; oldLevel = old.testLevel; }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = BuildCamera();
        var c = new GameObject("WaveController").AddComponent<WaveController>();

        // 배경
        var bgSprite = URWaveDataBuilder.PrepareBackground();
        var bgRoot = new GameObject("Background");
        var scroller = bgRoot.AddComponent<ScrollingBackground>();
        scroller.tiles = new SpriteRenderer[2];
        for (int i = 0; i < 2; i++) scroller.tiles[i] = NewSprite(bgRoot.transform, "Tile" + i, bgSprite, new Color(0.88f, 0.88f, 0.9f), -200);
        c.background = scroller;

        // 진형 칸 (BattleTest와 같은 자리)
        var field = new GameObject("Battlefield").transform;
        for (int i = 0; i < 6; i++)
        {
            c.allySlots[i] = BuildSlot(field, "Ally", i, false);
            c.enemySlots[i] = BuildSlot(field, "Enemy", i, true);
            c.allySlots[i].showEmptyMarker = false;
            c.enemySlots[i].showEmptyMarker = false;
            c.allySlots[i].emptyMarker.gameObject.SetActive(false);
            c.enemySlots[i].emptyMarker.gameObject.SetActive(false);
        }
        c.intentLines = BuildIntentLines(field);
        var aim = BuildAimArrow(field);

        var root = BuildCanvas(cam);
        BuildClickCatcher(root, c);
        BuildTop(root, c);
        c.intentLines.turnOrderBar = c.turnOrderBar; // 순서 바 적 카드에 마우스 → 선 · 예상 피해
        BuildDialog(root, c);
        BuildButtons(root, c);
        c.commandPanel.aimArrow = aim;
        c.intentLines.commandPanel = c.commandPanel; // 마우스 올림은 기술을 고를 때만 (12-22)
        c.gimmickBanner = BuildGimmickBanner(root); // 보스 기믹 예고 띠 (오른쪽 위)
        c.cutIn = BuildCutIn(root); // 전투 화면 위 (편성 창보다는 아래)
        c.resultPanel = BuildResultPanel(root); // 웨이브 결과 화면 (천하 지도에서 왔을 때)
        BuildSwapPanel(root, c);     // PR 모드: 회유 교체 (대기 칸이 꽉 찼을 때, 12-23)
        BuildMaxPointPanel(root, c); // PR 모드: Lv20 포인트 나누기 (12-23)
        BuildRewardPanel(root, c); // PR 모드: 전투 뒤 보상 3장 중 1장 (GDD 20장)
        c.bagPanel = BuildBagPanel(root, c.allySlots); // PR 모드: 가방 (전투 사이 아이템 쓰기)
        BuildTalkPanel(root, c);   // PR 모드: 회유 대화 (GDD 19장)
        c.persuadeTalk = AssetDatabase.LoadAssetAtPath<PersuadeTalkData>(URUnitDataBuilder.PersuadeTalkPath);
        if (c.persuadeTalk == null) Debug.LogWarning("[URBattleSceneBuilder] 회유 대화 데이터가 없습니다. 1번 메뉴(유닛 데이터)를 먼저 실행하세요.");
        c.formationView = URMainMenuSceneBuilder.BuildFormationPanel(root); // 맨 위에 덮이도록 마지막에
        URBuildUtil.BuildKeyboardCursor(root); // 편성 창 키보드 커서 (전투 · 대화는 WaveController가 직접)
        EnsureEventSystem();

        c.testWave = oldWave != null ? oldWave : AssetDatabase.LoadAssetAtPath<WaveData>(URWaveDataBuilder.Wave01Path);
        c.testLevel = 1; // 12-15: 레벨 1에서 시작
        c.testSquad = oldSquad != null && oldSquad.Length == SquadState.TotalSlots && oldSquad.Any(u => u != null)
            ? oldSquad : DefaultTestSquad();
        if (c.testWave == null) Debug.LogWarning("[URBattleSceneBuilder] 웨이브 데이터가 없습니다. 2번 메뉴(웨이브 데이터)를 먼저 실행하세요.");

        URBuildUtil.EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, WaveScenePath);
        AddToBuildSettings();
        Selection.activeGameObject = c.gameObject;
        Debug.Log("[URBattleSceneBuilder] 웨이브 전투 씬 저장 완료: " + WaveScenePath + " — 메인 화면에서 편성 → Start, 또는 이 씬을 바로 Play (테스트 부대).");
    }

    private static UnitData[] DefaultTestSquad()
    {
        UnitData U(string f) => AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{f}.asset");
        var s = new UnitData[SquadState.TotalSlots];
        // 전열 0~2, 후열 3~5, 대기 6~9
        s[0] = U("Unit_LightInfantry");
        s[1] = U("Unit_LightInfantry");
        s[2] = U("Unit_ScoutCavalry");
        s[3] = U("Unit_ShortBowman");
        s[4] = U("Unit_MiZhu");
        s[5] = U("Unit_ShortBowman");
        s[6] = U("Unit_LightInfantry");
        s[7] = U("Unit_ScoutCavalry");
        return s;
    }

    private static void AddToBuildSettings()
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(x => x.path == WaveScenePath)) return;
        list.Add(new EditorBuildSettingsScene(WaveScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ─────────────────────────────────────────────────────────────
    // 화면 UI
    // ─────────────────────────────────────────────────────────────

    private static RectTransform BuildCanvas(Camera cam)
    {
        var canvasGo = new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)canvasGo.transform;
    }

    /// <summary>화면 아무 곳이나 클릭 = 대화 넘기기. 맨 뒤에 깔아서 버튼들이 먼저 눌리게 한다.</summary>
    private static void BuildClickCatcher(RectTransform root, WaveController c)
    {
        var rt = NewImage(root, "ClickCatcher", new Color(0f, 0f, 0f, 0f));
        Stretch(rt, 0f);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(btn.onClick, new UnityAction(c.OnClickDialog));
    }

    /// <summary>글자가 잘 보이게 화면 위 · 아래를 서서히 어둡게 (12-27, 전에는 위에 검은 띠).</summary>
    private static void BuildShades(RectTransform root)
    {
        RectTransform Shade(string name, bool top, float h, float alpha)
        {
            var rt = NewImage(root, name, new Color(0.04f, 0.06f, 0.1f, alpha));
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, top ? -h / 2f : h / 2f);
            rt.sizeDelta = new Vector2(0f, h);
            if (top) rt.localScale = new Vector3(1f, -1f, 1f); // 위가 진하게 뒤집는다
            var img = rt.GetComponent<Image>();
            img.sprite = shadeSprite;
            img.raycastTarget = false;
            return rt;
        }
        Shade("TopShade", true, 184f, 0.86f);
        Shade("BottomShade", false, 324f, 0.93f);
    }

    private static void BuildTop(RectTransform root, WaveController c)
    {
        BuildShades(root);

        c.titleText = NewText(root, "TitleText", "", 32, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.55f),
            new Vector2(0f, 1f), new Vector2(530f, -35f), new Vector2(1000f, 60f));
        c.roundText = NewText(root, "RoundText", "", 32, TextAnchor.MiddleRight, Color.white,
            new Vector2(1f, 1f), new Vector2(-530f, -35f), new Vector2(1000f, 60f));
        foreach (var t in new[] { c.titleText, c.roundText })
        {
            var to = t.gameObject.AddComponent<Outline>();
            to.effectColor = Color.black;
            to.effectDistance = new Vector2(2f, -2f);
        }
        c.landChip = BuildLandChip(root);
        // 공격 순서 바 (윗줄 바로 아래, 가운데 정렬)
        c.turnOrderBar = BuildTurnOrderBar(root, 80f);
        c.moraleBar = BuildMoraleBar(root, 22f); // 윗줄 가운데 (공격 순서 바 위)
    }

    private const string LandIconDir = "Assets/Art/Icons/Lands";
    private const string ItemIconDir = "Assets/Art/Icons/Items";
    /// <summary>땅 특성 그림 (땅 이름 → UR_Land_*.png, 24 × 24)</summary>
    private static readonly (string land, string file)[] LandIcons =
    {
        ("낙양", "Ruin"), ("진양", "Plateau"), ("업", "Tower"), ("하비", "Flood"),
        ("북해", "Fog"), ("북평", "Plain"), ("강주", "Pass"), ("건녕", "Jungle"),
    };

    /// <summary>지형 (12-27, GDD 12.20): 전투 이름 바로 아래에 판 없이 그림 + 이름. 효과는 마우스를 올릴 때 이름 옆에.</summary>
    private static BattleLandChip BuildLandChip(RectTransform root)
    {
        var holder = NewImage(root, "LandChip", Color.clear); // 마우스 감지를 위해 raycastTarget 켜둠
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0f, 1f);
        holder.anchoredPosition = new Vector2(30f, -64f);
        holder.sizeDelta = new Vector2(240f, 44f);

        var chip = holder.gameObject.AddComponent<BattleLandChip>();
        chip.icon = TopLeftRect(holder, "Icon", Color.white, 0f, 0f, 44f, 44f).GetComponent<Image>();
        chip.icon.raycastTarget = false;
        Text Line(string name, Color color, float w)
        {
            var t = TopLeftText(holder, name, 26, TextAnchor.MiddleLeft, color, 0f, 0f, w, 44f);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }
        chip.nameText = Line("Name", Color.white, 190f);
        chip.effectText = Line("Effect", new Color(0.62f, 0.85f, 1f), 400f);
        chip.effectText.gameObject.SetActive(false);
        chip.landNames = LandIcons.Select(l => l.land).ToArray();
        chip.landIcons = LandIcons.Select(l => LoadLandIcon(l.file)).ToArray();
        holder.gameObject.SetActive(false);
        return chip;
    }

    private static Sprite LoadLandIcon(string file)
    {
        return LoadPixelIcon($"{LandIconDir}/UR_Land_{file}.png");
    }

    /// <summary>아이템 그림 (ItemInfo.PictureFiles 순서, 24 × 24)</summary>
    private static Sprite[] LoadItemPictures() =>
        ItemInfo.PictureFiles.Select(f => LoadPixelIcon($"{ItemIconDir}/UR_Item_{f}.png")).ToArray();

    /// <summary>그려 둔 픽셀 그림을 스프라이트로 (한 장 · 흐림 없음 · 압축 없음).</summary>
    private static Sprite LoadPixelIcon(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning("[URBattleSceneBuilder] 그림이 없습니다: " + path);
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

    /// <summary>보스 기믹 예고 띠 (GDD 14.5): 오른쪽 위, 공격 순서 바 옆. 기믹 이름 + 막는 방법. 꺼 둔 채로 만든다.</summary>
    private static BossGimmickBanner BuildGimmickBanner(RectTransform root)
    {
        var holder = new GameObject("GimmickBanner", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(root, false);
        Stretch(holder, 0f);
        var banner = holder.gameObject.AddComponent<BossGimmickBanner>();

        var panel = NewImage(holder, "Panel", new Color(0.5f, 0.1f, 0.15f, 0.92f));
        panel.anchorMin = panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = new Vector2(-20f, -80f);
        panel.sizeDelta = new Vector2(480f, 108f);
        panel.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        var bg = panel.GetComponent<Image>();
        bg.raycastTarget = false;
        Rounded(bg);
        var edge = panel.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(1f, 0.75f, 0.4f, 0.9f);
        edge.effectDistance = new Vector2(3f, -3f);

        banner.panel = panel;
        banner.background = bg;
        banner.title = NewText(panel, "Title", "", 36, TextAnchor.MiddleLeft, new Color(1f, 0.92f, 0.7f),
            new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(440f, 50f));
        banner.title.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        banner.hint = NewText(panel, "Hint", "", 24, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(440f, 36f));
        holder.gameObject.SetActive(false);
        return banner;
    }

    /// <summary>연출 3단계 컷인: 어둡게 + 위아래 검은 띠 + 확대 실루엣 + 큰 글자. 꺼 둔 채로 만든다.</summary>
    private static CutInView BuildCutIn(RectTransform root)
    {
        var rt = new GameObject("CutIn", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(root, false);
        Stretch(rt, 0f);
        var view = rt.gameObject.AddComponent<CutInView>();

        var dim = NewImage(rt, "Dim", new Color(0f, 0f, 0f, 0f));
        Stretch(dim, 0f);
        view.dim = dim.GetComponent<Image>(); // 클릭이 뒤로 새지 않게 raycastTarget 켜 둠 (클릭 = 건너뛰기)

        // 확대 실루엣 (그림 프레임 100px 중 캐릭터는 40% 정도 → 크게). 뒤에 색 테두리 한 장
        RectTransform Sil(string name, Vector2 pos, Color col)
        {
            var s = NewImage(rt, name, col);
            s.anchorMin = s.anchorMax = new Vector2(0.5f, 0.5f);
            s.sizeDelta = new Vector2(1300f, 1300f);
            s.anchoredPosition = pos;
            var img = s.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return s;
        }
        view.glow = Sil("Glow", new Vector2(-470f, -60f), new Color(1f, 1f, 1f, 0f)).GetComponent<Image>();
        view.glow.rectTransform.localScale = new Vector3(1.04f, 1.04f, 1f);
        view.silhouette = Sil("Silhouette", new Vector2(-455f, -60f), new Color(0.03f, 0.03f, 0.06f, 0f)).GetComponent<Image>();

        RectTransform Bar(string name, bool top)
        {
            var b = NewImage(rt, name, Color.black);
            b.anchorMin = new Vector2(0f, top ? 1f : 0f);
            b.anchorMax = new Vector2(1f, top ? 1f : 0f);
            b.pivot = new Vector2(0.5f, top ? 1f : 0f);
            b.anchoredPosition = Vector2.zero;
            b.sizeDelta = new Vector2(0f, 0f);
            b.GetComponent<Image>().raycastTarget = false;
            return b;
        }
        view.topBar = Bar("TopBar", true);
        view.bottomBar = Bar("BottomBar", false);

        view.title = NewText(rt, "Title", "", 96, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(160f, 40f), new Vector2(1400f, 140f));
        var o = view.title.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.9f);
        o.effectDistance = new Vector2(4f, -4f);
        view.subtitle = NewText(rt, "Subtitle", "", 40, TextAnchor.MiddleCenter, new Color(0.95f, 0.95f, 0.95f),
            new Vector2(0.5f, 0.5f), new Vector2(160f, -60f), new Vector2(1400f, 70f));
        view.subtitle.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        rt.gameObject.SetActive(false);
        return view;
    }

    private static void BuildDialog(RectTransform root, WaveController c)
    {
        // 말하는 사람 (보스 등장 대사, GDD 17장): 상자 왼쪽 바깥에 큰 그림. 상자보다 먼저 만들어 뒤에 깔린다. 평소엔 꺼 둠
        var speaker = new GameObject("SpeakerPortrait", typeof(RectTransform)).GetComponent<RectTransform>();
        speaker.SetParent(root, false);
        Stretch(speaker, 0f);
        BigPicture(speaker, out var speakerPicture);
        speakerPicture.rectTransform.sizeDelta = new Vector2(1800f, 1800f);
        var sp = speaker.gameObject.AddComponent<SpeakerPortrait>();
        sp.picture = speakerPicture;
        sp.normalPosition = new Vector2(200f, 115f);
        sp.tallPosition = new Vector2(190f, -40f);
        speakerPicture.rectTransform.anchoredPosition = sp.normalPosition;

        // 대화 상자 (12-27): 기술 카드와 같은 틀 · 같은 높이. 오른쪽 끝은 늘 버튼 앞까지. 나레이션 = 화면 왼쪽 끝부터, 보스 대사 = 왼쪽 그림 옆부터 (SpeakerPortrait)
        var border = CardFrame(root, "DialogBox", 30f, 804f, 1560f, CardH, CardBlueTop, CardBlueBottom, out _, out _, out _);
        var panel = NewImage(border, "Inner", CardDark);
        Stretch(panel, 16f);
        CardShape(panel.GetComponent<Image>());
        panel.GetComponent<Image>().raycastTarget = false;
        // 대화창을 클릭해도 넘어가게
        var panelBtn = border.gameObject.AddComponent<Button>();
        panelBtn.transition = Selectable.Transition.None;
        panelBtn.targetGraphic = border.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(panelBtn.onClick, new UnityAction(c.OnClickDialog));

        sp.box = border;
        sp.inner = panel;
        sp.nameText = TopLeftText(border, "SpeakerName", 32, TextAnchor.MiddleLeft, new Color(1f, 0.69f, 0.63f), 34f, 12f, 1000f, 46f);
        sp.nameText.gameObject.SetActive(false);
        speaker.gameObject.SetActive(false);
        c.speakerPortrait = sp;

        // 대화 글 (12-22): 보이는 칸(가림) 안에서 글이 길어지면 위로 밀려 올라가 새 줄이 늘 보인다 (WaveController.FitDialog)
        var dview = new GameObject("DialogView", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        dview.SetParent(panel, false);
        dview.anchorMin = Vector2.zero;
        dview.anchorMax = Vector2.one;
        dview.offsetMin = new Vector2(30f, 8f);
        dview.offsetMax = new Vector2(-28f, -12f);
        var dialog = NewText(dview, "DialogText", "", 36, TextAnchor.UpperLeft, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var drt = dialog.rectTransform;
        drt.anchorMin = new Vector2(0f, 1f);
        drt.anchorMax = new Vector2(1f, 1f);
        drt.pivot = new Vector2(0.5f, 1f);
        drt.anchoredPosition = Vector2.zero;
        drt.sizeDelta = new Vector2(0f, 180f);
        dialog.horizontalOverflow = HorizontalWrapMode.Wrap;
        dialog.verticalOverflow = VerticalWrapMode.Overflow;
        dialog.lineSpacing = 1.15f;
        dialog.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        c.dialogText = dialog;

        // 다음 문장 표시 (오른쪽 아래, 반짝임)
        var arrow = NewText(panel, "NextArrow", "▼", 30, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.55f),
            new Vector2(1f, 0f), new Vector2(-34f, 30f), new Vector2(40f, 40f));
        arrow.gameObject.SetActive(false);
        c.nextArrow = arrow;

        // 전투 기록 (전투 중에만)
        var scrollGo = new GameObject("LogScroll", typeof(RectTransform), typeof(ScrollRect));
        var srt = (RectTransform)scrollGo.transform;
        srt.SetParent(panel, false);
        Stretch(srt, 16f);
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(srt, false);
        Stretch(viewport, 0f);
        var content = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var log = content.gameObject.AddComponent<Text>();
        log.font = font;
        log.fontSize = 22;
        log.color = new Color(0.92f, 0.92f, 0.92f);
        log.alignment = TextAnchor.UpperLeft;
        log.horizontalOverflow = HorizontalWrapMode.Wrap;
        log.verticalOverflow = VerticalWrapMode.Overflow;
        log.lineSpacing = 1.1f;
        log.raycastTarget = false;
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        c.logText = log;
        c.logScroll = scroll;
        c.logRoot = scrollGo;
        scrollGo.SetActive(false);
        // 수동 모드 명령 칸 (떠 있는 동안 대화 상자는 숨김)
        c.commandPanel = BuildCommandPanel(root, border.gameObject);
    }

    private static void BuildButtons(RectTransform root, WaveController c)
    {
        // [편성] [전투] 묶음 (12-24: 편성이 위, 전투가 아래). 12-27: 대화 상자 오른쪽에 상자와 같은 높이로 [퇴각][가방] / [편성] / [전투]. 시험용 [성공] [전리품]은 그 위
        var choice = new GameObject("ChoiceButtons", typeof(RectTransform)).GetComponent<RectTransform>();
        choice.SetParent(root, false);
        choice.anchorMin = Vector2.zero;
        choice.anchorMax = Vector2.one;
        choice.offsetMin = choice.offsetMax = Vector2.zero;
        c.choiceButtons = choice.gameObject;

        c.battleButton = CardButton(choice, "BattleButton", "전투", 14f, 116f, 42, CardWarmTop, CardWarmBottom);
        UnityEventTools.AddPersistentListener(c.battleButton.onClick, new UnityAction(c.OnClickBattle));
        c.battleCursor = AddCursor(c.battleButton.GetComponent<Image>());
        c.formationButton = CardButton(choice, "FormationButton", "편성 [F]", 142f, 68f, 32, CardBlueTop, CardBlueBottom);
        UnityEventTools.AddPersistentListener(c.formationButton.onClick, new UnityAction(c.OnClickFormation));
        c.formationCursor = AddCursor(c.formationButton.GetComponent<Image>());
        // 진군 / 퇴각 (천하 지도에서 왔고 1번 이상 이긴 뒤에만 보임): [편성] 위에 [퇴각] [가방] 나란히 (12-27), 그 위에 [성공] (테스트용) · [전리품]
        c.retreatButton = CardButton(choice, "RetreatButton", "퇴각", 222f, 54f, 28, CardGreyTop, CardGreyBottom, out _, 135f);
        ((RectTransform)c.retreatButton.transform).anchoredPosition += new Vector2(-147f, 0f);
        UnityEventTools.AddPersistentListener(c.retreatButton.onClick, new UnityAction(c.OnClickRetreat));
        c.retreatCursor = AddCursor(c.retreatButton.GetComponent<Image>());
        c.testWinButton = CardButton(choice, "TestWinButton", "성공 (테스트)", 288f, 56f, 28, CardGreenTop, CardGreenBottom);
        UnityEventTools.AddPersistentListener(c.testWinButton.onClick, new UnityAction(c.OnClickTestWin));
        c.testWinCursor = AddCursor(c.testWinButton.GetComponent<Image>());
        c.lootButton = CardButton(choice, "LootButton", "전리품", 356f, 56f, 28, CardBlueTop, CardBlueBottom);
        UnityEventTools.AddPersistentListener(c.lootButton.onClick, new UnityAction(c.OnClickLoot));
        c.lootCursor = AddCursor(c.lootButton.GetComponent<Image>());
        c.retreatButton.gameObject.SetActive(false);
        c.lootButton.gameObject.SetActive(false);
        c.testWinButton.gameObject.SetActive(false);
        // [가방] (PR · 캠페인): [편성] 바로 위 오른쪽
        c.bagButton = CardButton(choice, "BagButton", "가방", 222f, 54f, 28, CardBlueTop, CardBlueBottom, out _, 135f);
        UnityEventTools.AddPersistentListener(c.bagButton.onClick, new UnityAction(c.OnClickBag));
        c.bagCursor = AddCursor(c.bagButton.GetComponent<Image>());
        c.bagButton.gameObject.SetActive(false);
        choice.gameObject.SetActive(false);

        c.mainMenuButton = CardButton(root, "MainMenuButton", "메인으로", 14f, 116f, 42, CardGreyTop, CardGreyBottom);
        UnityEventTools.AddPersistentListener(c.mainMenuButton.onClick, new UnityAction(c.OnClickMainMenu));
        c.mainMenuButton.gameObject.SetActive(false);

        // 천하 지도에서 왔을 때 웨이브 클리어 뒤 [지도로] (메인으로와 같은 자리)
        c.mapButton = CardButton(root, "MapButton", "지도로", 14f, 116f, 42, CardGreenTop, CardGreenBottom);
        UnityEventTools.AddPersistentListener(c.mapButton.onClick, new UnityAction(c.OnClickMap));
        c.mapButton.gameObject.SetActive(false);

        // 전투 중: 오른쪽 아래에 [편성 보기] [배속] [테스트] 3개만. 나머지 시험용 버튼은 [테스트] 창 안에 (12-24)
        var battle = new GameObject("BattleButtons", typeof(RectTransform)).GetComponent<RectTransform>();
        battle.SetParent(root, false);
        battle.anchorMin = Vector2.zero;
        battle.anchorMax = Vector2.one;
        battle.offsetMin = battle.offsetMax = Vector2.zero;
        c.battleButtons = battle.gameObject;

        // [편성 보기]: 아군 기술을 고르는 동안만 누를 수 있음, 보기 전용 (12-22)
        c.battleFormationButton = CardButton(battle, "BattleFormationButton", "편성 보기", 138f, 54f, 24, CardBlueTop, CardBlueBottom, out _, 200f);
        UnityEventTools.AddPersistentListener(c.battleFormationButton.onClick, new UnityAction(c.OnClickBattleFormation));
        c.speedButton = CardButton(battle, "SpeedButton", "배속 1x", 76f, 54f, 24, CardBlueTop, CardBlueBottom, out c.speedLabel, 200f);
        UnityEventTools.AddPersistentListener(c.speedButton.onClick, new UnityAction(c.OnClickSpeed));
        var testBtn = CardButton(battle, "BattleTestButton", "테스트", 14f, 54f, 24, CardGreyTop, CardGreyBottom, out c.battleTestLabel, 200f);
        UnityEventTools.AddPersistentListener(testBtn.onClick, new UnityAction(c.OnClickBattleTest));

        // [테스트] 창: 버튼 3개 바로 위. 숨은 버튼 (수동 모드의 연속 진행 · 계속)이 있으면 창도 그만큼 줄어든다
        var test = NewImage(battle, "BattleTestPanel", new Color(0.05f, 0.05f, 0.08f, 0.92f));
        test.anchorMin = test.anchorMax = new Vector2(1f, 0f);
        test.pivot = new Vector2(0.5f, 0f);
        test.anchoredPosition = new Vector2(-192f, 204f);
        test.sizeDelta = new Vector2(344f, 100f);
        Rounded(test.GetComponent<Image>());
        var layout = test.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        test.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        c.battleTestPanel = test.gameObject;

        // [전리품]: 누르면 [테스트] 창 왼쪽에 작은 전리품 창
        var battleLootBtn = SmallButton(test, "BattleLootButton", "전리품", 0f, out var battleLootLabel);
        battleLootBtn.GetComponent<Image>().color = new Color(0.62f, 0.52f, 0.22f, 0.95f);
        var fxBtn = SmallButton(test, "FxButton", BattleFx.Label, 0f, out c.fxLabel);
        UnityEventTools.AddPersistentListener(fxBtn.onClick, new UnityAction(c.OnClickFx));
        // [콤보 보기]: 지금 유닛들로 콤보 연출만 본다 (누를 때마다 다음 종류)
        c.comboPreviewButton = SmallButton(test, "ComboPreviewButton", "콤보 보기", 0f, out c.comboPreviewLabel);
        UnityEventTools.AddPersistentListener(c.comboPreviewButton.onClick, new UnityAction(c.OnClickComboPreview));
        c.modeButton = SmallButton(test, "ModeButton", BattleMode.Label, 0f, out c.modeLabel);
        c.modeButton.GetComponent<Image>().color = new Color(0.45f, 0.3f, 0.6f, 0.95f);
        UnityEventTools.AddPersistentListener(c.modeButton.onClick, new UnityAction(c.OnClickMode));
        c.autoButton = SmallButton(test, "AutoButton", "연속 진행: 꺼짐", 0f, out c.autoLabel);
        UnityEventTools.AddPersistentListener(c.autoButton.onClick, new UnityAction(c.OnClickAuto));
        c.continueButton = SmallButton(test, "ContinueButton", "계속", 0f, out _);
        c.continueButton.GetComponent<Image>().color = new Color(0.85f, 0.45f, 0.2f);
        UnityEventTools.AddPersistentListener(c.continueButton.onClick, new UnityAction(c.OnClickContinue));
        BuildLootPopup(test, c.commandPanel, battleLootBtn, battleLootLabel, new Vector2(-520f, 0f));
        c.commandPanel.lootRoot.AddComponent<LayoutElement>().ignoreLayout = true; // 버튼 줄에 끼지 않게
        test.gameObject.SetActive(false);
        battle.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────
    // 웨이브 결과 화면 (18.6, 12-26 새 배치): 창 없이 화면 전체. 어두운 싸움터 위에
    //   제목 · 큰 소식 / 싸운 유닛 6 크게 + 대기 4 작게 (오른쪽) / 아래 띠: 싸운 땅 · 보상 칸 5 × 2줄 · [지도로] ([메인으로])
    // ─────────────────────────────────────────────────────────────

    /// <summary>유닛 그림 칸(PanelPortrait)의 확대 배율 · 올림</summary>
    private const float ResultPortraitZoom = 2.4f, ResultPortraitUp = 0.12f;
    /// <summary>프레임 그림 (100px)에서 발이 닿는 높이: 위에서부터의 비율</summary>
    private const float SpriteFoot = 0.575f;

    /// <summary>부모 왼쪽 위 기준 칸 (y는 아래로).</summary>
    private static RectTransform TopLeftRect(RectTransform parent, string name, Color color, float x, float y, float w, float h)
    {
        var rt = NewImage(parent, name, color);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    private static Text TopLeftText(RectTransform parent, string name, int size, TextAnchor align, Color color, float x, float y, float w, float h)
    {
        var t = NewText(parent, name, "", size, align, color, new Vector2(0f, 1f), Vector2.zero, new Vector2(w, h));
        var rt = t.rectTransform;
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        return t;
    }

    /// <summary>톡 튀는 연출용: 왼쪽 위 기준으로 놓은 칸의 기준점을 가운데로 옮긴다 (자리는 그대로).</summary>
    private static void CenterPivot(RectTransform rt)
    {
        var size = rt.sizeDelta;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(size.x / 2f, -size.y / 2f);
    }

    private static WaveResultPanel BuildResultPanel(RectTransform root)
    {
        var full = NewImage(root, "WaveResultPanel", new Color(0.05f, 0.055f, 0.075f)); // 뒤 전투 화면을 모두 가린다
        Stretch(full, 0f);
        full.gameObject.AddComponent<RectMask2D>();
        var v = full.gameObject.AddComponent<WaveResultPanel>();
        var scenery = NewImage(full, "Background", v.backgroundTint);
        scenery.anchorMin = scenery.anchorMax = new Vector2(0.5f, 0.5f);
        scenery.sizeDelta = new Vector2(1920f, 1080f);
        v.background = scenery.GetComponent<Image>();
        v.background.raycastTarget = false;

        // 1920 × 1080 기준판 (화면 가운데)
        var box = NewImage(full, "Stage", Color.clear);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(1920f, 1080f);
        box.GetComponent<Image>().raycastTarget = false;

        var sliced = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        RectTransform Rect(RectTransform parent, string name, Color color, float x, float y, float w, float h, bool round = false)
        {
            var rt = TopLeftRect(parent, name, color, x, y, w, h);
            var img = rt.GetComponent<Image>();
            img.raycastTarget = false;
            if (round) { img.sprite = sliced; img.type = Image.Type.Sliced; }
            return rt;
        }
        // 싸움터 그림 위에서도 읽히게 검은 외곽선
        Text Lined(RectTransform parent, string name, int size, TextAnchor align, Color color, float x, float y, float w, float h)
        {
            var t = TopLeftText(parent, name, size, align, color, x, y, w, h);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        var sub = new Color(0.8f, 0.82f, 0.86f);
        v.titleText = Lined(box, "Title", 100, TextAnchor.MiddleCenter, Color.white, 0f, 30f, 1920f, 124f);
        CenterPivot(v.titleText.rectTransform);
        v.subtitleText = Lined(box, "Subtitle", 34, TextAnchor.MiddleCenter, sub, 0f, 150f, 1920f, 44f);
        v.linesText = Lined(box, "Lines", 28, TextAnchor.UpperCenter, Color.white, 260f, 204f, 1400f, 150f);
        v.linesText.supportRichText = true;
        v.linesText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.linesText.verticalOverflow = VerticalWrapMode.Truncate; // 소식이 많으면 (총공격) 글자를 줄인다
        v.linesText.resizeTextForBestFit = true;
        v.linesText.resizeTextMinSize = 16;
        v.linesText.resizeTextMaxSize = 28;

        // ── 유닛: 앞 6칸 = 싸운 유닛, 뒤 4칸 = 대기 ──
        int n = SquadState.TotalSlots;
        v.cards = new GameObject[n];
        v.portraits = new UIFrameAnimator[n];
        v.nameTexts = new Text[n];
        v.levelTexts = new Text[n];
        v.expFills = new RectTransform[n];
        v.expBaseFills = new RectTransform[n];
        v.levelUpTexts = new Text[n];
        v.tagBoxes = new Image[n];
        v.tagTexts = new Text[n];
        v.cardHovers = new ResultHover[n];
        var shade = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        for (int i = 0; i < n; i++)
        {
            bool reserve = SquadState.IsReserve(i);
            // 칸: 싸운 유닛 250 × 400 (발 = 위에서 264), 대기 300 × 112 (발 = 66)
            float w = reserve ? 300f : 250f, h = reserve ? 112f : 400f, foot = reserve ? 66f : 264f, cx = reserve ? 60f : w / 2f, size = reserve ? 360f : 900f;
            var card = Rect(box, "Unit_" + i, Color.clear, reserve ? 1580f : 675f, reserve ? 340f : 396f, w, h);
            card.GetComponent<Image>().raycastTarget = true; // 올리면 오른 능력치
            var shadow = Rect(card, "Shadow", new Color(0f, 0f, 0f, 0.5f), cx - size * 0.11f, foot - size * 0.022f, size * 0.22f, size * 0.045f);
            shadow.GetComponent<Image>().sprite = shade;

            var pic = Rect(card, "Image", Color.white, cx - size / 2f, foot - size * SpriteFoot, size, size);
            var picImg = pic.GetComponent<Image>();
            picImg.preserveAspect = true;
            picImg.enabled = false; // 실행 중에 유닛 그림이 들어간다
            var anim = pic.gameObject.AddComponent<UIFrameAnimator>();
            anim.target = picImg;
            v.portraits[i] = anim;

            float barX = reserve ? 122f : 96f, barY = reserve ? 56f : 338f, barW = 150f, barH = reserve ? 14f : 20f;
            v.nameTexts[i] = Lined(card, "Name", reserve ? 20 : 28, reserve ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, Color.white, reserve ? barX : 0f, reserve ? 0f : 290f, reserve ? 178f : w, reserve ? 26f : 36f);
            v.levelTexts[i] = Lined(card, "Level", reserve ? 22 : 30, TextAnchor.MiddleLeft, Color.white, reserve ? barX : 4f, reserve ? 26f : 330f, 92f, reserve ? 28f : 36f);
            CenterPivot(v.levelTexts[i].rectTransform);
            v.levelUpTexts[i] = Lined(card, "LevelUp", reserve ? 20 : 40, TextAnchor.MiddleCenter, v.levelUpColor, reserve ? barX + 84f : 0f, reserve ? 26f : 6f, reserve ? 94f : w, reserve ? 28f : 50f);
            CenterPivot(v.levelUpTexts[i].rectTransform);

            var bar = Rect(card, "ExpBar", new Color(0.04f, 0.04f, 0.06f), barX, barY, barW, barH);
            v.expFills[i] = Rect(bar, "Gained", new Color(0.78f, 0.88f, 1f), 2f, 2f, barW - 4f, barH - 4f);
            v.expBaseFills[i] = Rect(bar, "Before", new Color(0.4f, 0.65f, 1f), 2f, 2f, barW - 4f, barH - 4f);

            var tag = Rect(card, "Tag", v.woundTagColor, reserve ? barX : 0f, reserve ? 76f : 368f, reserve ? 178f : w, reserve ? 28f : 36f, true);
            v.tagBoxes[i] = tag.GetComponent<Image>();
            v.tagTexts[i] = TopLeftText(tag, "Text", reserve ? 18 : 22, TextAnchor.MiddleCenter, Color.white, 6f, 0f, (reserve ? 178f : w) - 12f, reserve ? 28f : 36f);
            FitOneLine(v.tagTexts[i], 14);
            tag.gameObject.SetActive(false);

            v.cardHovers[i] = Hover(card, v, w / 2f, reserve ? -6f : 0f);
            CenterPivot(card);
            // 가로 자리는 유닛 수에 맞춰 WaveResultPanel이 정한다 (화면 가운데 기준)
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 1f);
            card.anchoredPosition -= new Vector2(960f, 0f);
            v.cards[i] = card.gameObject;
        }
        v.reserveLabel = Lined(box, "ReserveLabel", 24, TextAnchor.MiddleCenter, sub, 1580f, 292f, 300f, 32f).gameObject;
        v.reserveLabel.GetComponent<Text>().text = "대기";

        // ── 아래 띠 ──
        const float stripY = 812f;
        Rect(box, "Strip", new Color(0.06f, 0.065f, 0.095f, 0.88f), -1000f, stripY, 3920f, 1200f);
        Rect(box, "StripLine", new Color(0.35f, 0.37f, 0.44f), -1000f, stripY, 3920f, 3f);

        // 싸운 땅: 이름 + 수비 칸 (또는 큰 글)
        var land = Rect(box, "Land", Color.clear, 60f, stripY, 540f, 268f);
        v.landBox = land.gameObject;
        v.landNameText = Lined(land, "Name", 56, TextAnchor.MiddleLeft, Color.white, 0f, 38f, 540f, 72f);
        v.landCaptionText = Lined(land, "Caption", 44, TextAnchor.MiddleLeft, v.winColor, 0f, 126f, 540f, 80f);
        CenterPivot(v.landCaptionText.rectTransform);
        v.landPips = new Image[5];
        for (int k = 0; k < v.landPips.Length; k++)
        {
            var pip = Rect(land, "Pip_" + k, v.pipOnColor, k * 90f, 130f, 74f, 74f);
            var o = pip.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.42f, 0.43f, 0.5f);
            o.effectDistance = new Vector2(2f, -2f);
            CenterPivot(pip);
            v.landPips[k] = pip.GetComponent<Image>();
        }

        // 보상 칸: 어두운 바탕 + 테두리 (아이템은 등급 색), 이름과 개수. 설명은 올렸을 때
        const int cols = 5, rows = 2;
        const float rs = 118f, rgap = 12f;
        v.rewardRoot = Rect(box, "Rewards", Color.clear, 690f, stripY + 10f, cols * rs + (cols - 1) * rgap, rows * rs + rgap);
        v.rewardSlots = new GameObject[cols * rows];
        v.rewardFrames = new Image[cols * rows];
        v.rewardNames = new Text[cols * rows];
        v.rewardCounts = new Text[cols * rows];
        v.rewardHovers = new ResultHover[cols * rows];
        for (int k = 0; k < cols * rows; k++)
        {
            var slot = Rect(v.rewardRoot, "Reward_" + k, v.rewardFrameColor, k % cols * (rs + rgap), k / cols * (rs + rgap), rs, rs, true);
            v.rewardFrames[k] = slot.GetComponent<Image>();
            v.rewardFrames[k].raycastTarget = true;
            Rect(slot, "Inner", new Color(0.12f, 0.125f, 0.165f), 4f, 4f, rs - 8f, rs - 8f, true);
            v.rewardNames[k] = TopLeftText(slot, "Name", 24, TextAnchor.MiddleCenter, Color.white, 8f, 10f, rs - 16f, 58f);
            v.rewardNames[k].horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 아이템 이름은 두 줄, 그래도 길면 작게
            v.rewardNames[k].verticalOverflow = VerticalWrapMode.Truncate;
            v.rewardNames[k].resizeTextForBestFit = true;
            v.rewardNames[k].resizeTextMinSize = 14;
            v.rewardNames[k].resizeTextMaxSize = 24;
            v.rewardCounts[k] = TopLeftText(slot, "Count", 32, TextAnchor.MiddleCenter, Color.white, 0f, 66f, rs, 44f);
            v.rewardHovers[k] = Hover(slot, v, rs / 2f, -10f);
            CenterPivot(slot);
            v.rewardSlots[k] = slot.gameObject;
        }
        v.rewardEmptyText = TopLeftText(box, "RewardEmpty", 28, TextAnchor.MiddleLeft, sub, 690f, stripY, 640f, 268f);
        v.rewardEmptyText.text = "얻은 보상 없음";

        // [지도로] / [메인으로] (같은 자리, 오른쪽 아래). 누를 때 할 일은 WaveController가 연결한다
        Button Btn(string name, string label, Color color)
        {
            var b = Rect(box, name, color, 1530f, stripY + 78f, 330f, 112f, true);
            var bi = b.GetComponent<Image>();
            bi.raycastTarget = true;
            var btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = bi;
            NewText(b, "Label", label, 46, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330f, 112f));
            CenterPivot(b);
            return btn;
        }
        v.mapButton = Btn("MapButton", "지도로", URButtonColor.Confirm);
        v.mainMenuButton = Btn("MainMenuButton", "메인으로", URButtonColor.Back);
        v.mapButton.gameObject.SetActive(false);
        v.mainMenuButton.gameObject.SetActive(false);

        // 설명 창 (맨 위): 능력치 / 글. 아래 가운데가 기준
        RectTransform Tip(string name, float w, float h)
        {
            var edge = Rect(box, name, new Color(0.55f, 0.57f, 0.64f), 0f, 0f, w, h, true);
            edge.pivot = new Vector2(0.5f, 0f);
            var inner = NewImage(edge, "Inner", new Color(0.07f, 0.075f, 0.105f));
            Stretch(inner, 3f);
            inner.GetComponent<Image>().raycastTarget = false;
            return edge;
        }
        v.statTip = Tip("StatTip", 300f, 200f);
        Text StatColumn(string name, TextAnchor align, Color color)
        {
            var t = NewText(v.statTip, name, "", 28, align, color, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(t.rectTransform, 12f);
            t.rectTransform.offsetMin = new Vector2(22f, 12f);
            t.rectTransform.offsetMax = new Vector2(-22f, -12f);
            t.lineSpacing = 1.2f;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
        v.statTipNames = StatColumn("Names", TextAnchor.MiddleLeft, sub);
        v.statTipValues = StatColumn("Values", TextAnchor.MiddleRight, Color.white);
        v.textTip = Tip("TextTip", 560f, 124f);
        v.textTipText = TopLeftText(v.textTip, "Text", 24, TextAnchor.MiddleCenter, Color.white, 18f, 8f, 524f, 108f);
        v.textTipText.supportRichText = true;
        v.textTipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.textTipText.verticalOverflow = VerticalWrapMode.Truncate;
        v.textTipText.resizeTextForBestFit = true;
        v.textTipText.resizeTextMinSize = 16;
        v.textTipText.resizeTextMaxSize = 24;
        v.statTip.gameObject.SetActive(false);
        v.textTip.gameObject.SetActive(false);

        // 키보드 범위: 커서 = 지도로 (게임 오버면 메인으로). 연출 중 건너뛰기는 WaveResultPanel이 직접 받는다
        URBuildUtil.AddKeyboardScope(full.gameObject, v.mapButton, null);
        full.gameObject.SetActive(false);
        return v;
    }

    /// <summary>결과 화면 칸에 "올리면 설명"을 붙인다. (x, y) = 설명 창의 아래 가운데가 올 자리 (칸 왼쪽 위 기준).</summary>
    private static ResultHover Hover(RectTransform cell, WaveResultPanel panel, float x, float y)
    {
        var h = cell.gameObject.AddComponent<ResultHover>();
        h.panel = panel;
        h.selectable = URBuildUtil.MakeSelectable(cell.gameObject);
        h.tipPoint = TopLeftRect(cell, "TipPoint", Color.clear, x, y, 0f, 0f);
        h.tipPoint.GetComponent<Image>().raycastTarget = false;
        return h;
    }

    private static void FitOneLine(Text t, int min)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = t.fontSize;
    }

    // ─────────────────────────────────────────────────────────────
    // PR 모드 세력 고르기 (12-19): 가운데 창, 세력 버튼이 가로로 (보이는 버튼만 가운데 정렬)
    // ─────────────────────────────────────────────────────────────

    /// <summary>창 안의 유닛 그림 칸 (어두운 네모 안에 확대한 그림, 칸 밖은 잘림).</summary>
    private static UIFrameAnimator PanelPortrait(RectTransform parent, float x, float y, float size, bool faceLeft)
    {
        var box = TopLeftRect(parent, "Portrait", new Color(0.14f, 0.13f, 0.16f, 1f), x, y, size, size);
        box.GetComponent<Image>().raycastTarget = false;
        box.gameObject.AddComponent<RectMask2D>();
        var pic = NewImage(box, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
        pic.sizeDelta = new Vector2(size * ResultPortraitZoom, size * ResultPortraitZoom);
        pic.anchoredPosition = new Vector2(0f, -size * ResultPortraitUp);
        if (faceLeft) pic.localScale = new Vector3(-1f, 1f, 1f);
        var img = pic.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = false; // 실행 중에 유닛 그림이 들어간다
        var anim = pic.gameObject.AddComponent<UIFrameAnimator>();
        anim.target = img;
        return anim;
    }

    /// <summary>회유 교체 창 (12-23, GDD 19장): 위 = 새로 온 유닛, 가운데 = 대기 유닛 4칸, 아래 = [교체] [돌려보내기].</summary>
    private static void BuildSwapPanel(RectTransform root, WaveController c)
    {
        const float w = 1200f, h = 600f, cw = 260f, ch = 230f, gap = 24f;
        var dim = NewImage(root, "ReserveSwapPanel", new Color(0f, 0f, 0f, 0.6f)); // 뒤 클릭 막기
        Stretch(dim, 0f);
        var box = TopLeftRect(dim, "Window", PanelBoxColor, (1920f - w) / 2f, (1080f - h) / 2f, w, h);
        Rounded(box.GetComponent<Image>());
        var p = dim.gameObject.AddComponent<ReserveSwapPanel>();
        p.titleText = TopLeftText(box, "Title", 34, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f), 0f, 18f, w, 50f);
        p.titleText.text = "대기 칸이 꽉 찼다. 누구와 바꿀까?";

        p.incomingAnim = PanelPortrait(box, w / 2f - 190f, 82f, 110f, false);
        p.incomingText = TopLeftText(box, "Incoming", 28, TextAnchor.MiddleLeft, new Color(0.6f, 1f, 0.7f), w / 2f - 64f, 82f, 420f, 110f);
        p.incomingText.supportRichText = true;

        float x0 = (w - (cw * 4f + gap * 3f)) / 2f;
        for (int i = 0; i < SquadState.ReserveSlots; i++)
        {
            var b = BoxButton(box, "Slot" + i, x0 + i * (cw + gap), 214f, cw, ch, SlotColor);
            var rt = (RectTransform)b.transform;
            p.slotAnims[i] = PanelPortrait(rt, (cw - 120f) / 2f, 16f, 120f, false);
            p.slotTexts[i] = TopLeftText(rt, "Text", 24, TextAnchor.MiddleCenter, Color.white, 0f, 144f, cw, 76f);
            p.slotTexts[i].supportRichText = true;
            UnityEventTools.AddIntPersistentListener(b.onClick, p.OnClickSlot, i);
            p.slotButtons[i] = b;
        }
        p.slotColor = SlotColor;
        p.messageText = TopLeftText(box, "Message", 22, TextAnchor.MiddleCenter, new Color(0.8f, 0.82f, 0.88f), 0f, 458f, w, 40f);
        p.messageText.supportRichText = true;
        p.swapButton = PanelTextButton(box, "SwapButton", "교체", w / 2f - 240f, h - 80f, 220f, new Color(0.3f, 0.55f, 0.35f), p.OnClickSwap);
        p.declineButton = PanelTextButton(box, "DeclineButton", "돌려보내기", w / 2f + 20f, h - 80f, 220f, new Color(0.4f, 0.4f, 0.45f), p.OnClickDecline);

        URBuildUtil.AddKeyboardScope(dim.gameObject, p.slotButtons[0], null);
        c.swapPanel = p;
        dim.gameObject.SetActive(false);
    }

    /// <summary>만렙 포인트 창 (12-23, GDD 19장): 유닛 그림 + 능력치 버튼 6개 (3 × 2) + [다시] [확인].</summary>
    private static void BuildMaxPointPanel(RectTransform root, WaveController c)
    {
        const float w = 1000f, h = 600f, bw = 290f, bh = 92f, gap = 20f;
        var dim = NewImage(root, "MaxPointPanel", new Color(0f, 0f, 0f, 0.6f)); // 뒤 클릭 막기
        Stretch(dim, 0f);
        var box = TopLeftRect(dim, "Window", PanelBoxColor, (1920f - w) / 2f, (1080f - h) / 2f, w, h);
        Rounded(box.GetComponent<Image>());
        var p = dim.gameObject.AddComponent<MaxPointPanel>();
        p.titleText = TopLeftText(box, "Title", 36, TextAnchor.MiddleCenter, Color.white, 0f, 20f, w, 54f);
        p.titleText.supportRichText = true;
        p.anim = PanelPortrait(box, (w - 130f) / 2f, 84f, 130f, false);
        p.remainText = TopLeftText(box, "Remain", 24, TextAnchor.MiddleCenter, new Color(0.85f, 0.87f, 0.92f), 0f, 224f, w, 40f);
        p.remainText.supportRichText = true;

        int n = SquadMember.PointStats.Length;
        p.statButtons = new Button[n];
        p.statTexts = new Text[n];
        float x0 = (w - (bw * 3f + gap * 2f)) / 2f;
        for (int i = 0; i < n; i++)
        {
            var b = BoxButton(box, "Stat" + i, x0 + (i % 3) * (bw + gap), 280f + (i / 3) * (bh + gap), bw, bh, SlotColor);
            p.statTexts[i] = TopLeftText((RectTransform)b.transform, "Text", 26, TextAnchor.MiddleCenter, Color.white, 0f, 0f, bw, bh);
            p.statTexts[i].supportRichText = true;
            UnityEventTools.AddIntPersistentListener(b.onClick, p.OnClickStat, i);
            p.statButtons[i] = b;
        }
        p.resetButton = PanelTextButton(box, "ResetButton", "다시", w / 2f - 240f, h - 80f, 220f, new Color(0.4f, 0.4f, 0.45f), p.OnClickReset);
        p.okButton = PanelTextButton(box, "OkButton", "확인", w / 2f + 20f, h - 80f, 220f, new Color(0.3f, 0.55f, 0.35f), p.OnClickOk);

        URBuildUtil.AddKeyboardScope(dim.gameObject, p.statButtons[0], null);
        c.maxPointPanel = p;
        dim.gameObject.SetActive(false);
    }

    // ── 보상 고르기 · 가방 (GDD 20장, 12-21) ──

    private static readonly Color PanelBoxColor = new Color(0.16f, 0.17f, 0.22f, 0.98f);
    private static readonly Color SlotColor = new Color(0.24f, 0.26f, 0.33f, 1f);

    /// <summary>둥근 버튼 칸 (왼쪽 위 기준 자리). 색 바뀜은 버튼 기본 (꺼지면 어둡게).</summary>
    private static Button BoxButton(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var rt = TopLeftRect(parent, name, color, x, y, w, h);
        var img = rt.GetComponent<Image>();
        Rounded(img);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.disabledColor = new Color(0.55f, 0.55f, 0.58f, 1f);
        btn.colors = cb;
        return btn;
    }

    /// <summary>아이템 카드 한 장 (기술 카드와 같은 틀): 그림 칸 · 이름 · 한마디. x · y = 화면 왼쪽 위 기준.</summary>
    private static SkillCardView ItemCard(RectTransform parent, string name, float x, float y, float w, float h, float panelY, float iconSize, MonoBehaviour panel, int hoverId)
    {
        var rt = CardFrame(parent, name, x, y, w, h, CardBlueTop, CardBlueBottom, out var frame, out var fillTop, out var fillBottom);
        var v = rt.gameObject.AddComponent<SkillCardView>();
        v.frame = frame;
        v.fillTop = fillTop;
        v.fillBottom = fillBottom;
        v.restPosition = rt.anchoredPosition;
        v.button = rt.gameObject.AddComponent<Button>();
        v.button.transition = Selectable.Transition.None; // 색은 SkillCardView가 정한다
        v.button.targetGraphic = frame;
        Relay(rt, panel, hoverId);
        float ph = iconSize + 16f;
        var dark = TopLeftRect(rt, "IconPanel", CardDark, 16f, panelY, w - 32f, ph);
        v.iconPanel = dark.GetComponent<Image>();
        CardShape(v.iconPanel);
        v.iconPanel.raycastTarget = false;
        v.icon = TopLeftRect(rt, "Icon", Color.white, (w - iconSize) / 2f, panelY + 8f, iconSize, iconSize).GetComponent<Image>();
        v.icon.preserveAspect = true;
        v.icon.raycastTarget = false;
        return v;
    }

    /// <summary>카드 안 가운데 한 줄 (길면 작아진다).</summary>
    private static Text CardLine(SkillCardView v, string name, int size, float y, float h)
    {
        var rt = (RectTransform)v.transform;
        var t = TopLeftText(rt, name, size, TextAnchor.MiddleCenter, Color.white, 10f, y, rt.sizeDelta.x - 20f, h);
        FitOneLine(t, 14);
        return t;
    }

    private static void Relay(RectTransform rt, MonoBehaviour panel, int id)
    {
        var r = rt.gameObject.AddComponent<HoverRelay>();
        r.panel = panel;
        r.id = id;
    }

    /// <summary>전장 위에 바로 놓는 글: 검은 테두리.</summary>
    private static Text FieldText(RectTransform parent, string name, int size, TextAnchor align, Color color, float x, float y, float w, float h)
    {
        var t = TopLeftText(parent, name, size, align, color, x, y, w, h);
        t.supportRichText = true;
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = Color.black;
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    private static Button PanelTextButton(RectTransform parent, string name, string label, float x, float y, float w, Color color, UnityAction onClick)
    {
        var b = BoxButton(parent, name, x, y, w, 56f, color);
        NewText((RectTransform)b.transform, "Label", label, 26, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 56f));
        UnityEventTools.AddPersistentListener(b.onClick, onClick);
        return b;
    }

    /// <summary>보상 고르기 (12-27): 창 없이 어두운 전장 위 큰 카드 3장, 왼쪽 아래 지금 가방, 오른쪽 아래 [넘기기][가방] / [받기].</summary>
    private static void BuildRewardPanel(RectTransform root, WaveController c)
    {
        const float cw = 300f, ch = 350f, gap = 36f;
        var dim = NewImage(root, "RewardPanel", new Color(0.027f, 0.04f, 0.07f, 0.82f)); // 뒤 클릭 막기
        Stretch(dim, 0f);
        var p = dim.gameObject.AddComponent<RewardPickPanel>();
        p.group = dim.gameObject.AddComponent<CanvasGroup>();
        p.itemPictures = LoadItemPictures();
        p.titleText = FieldText(dim, "Title", 44, TextAnchor.MiddleCenter, Color.white, 260f, 160f, 1400f, 64f);

        // 보상 카드 3장
        p.cards = new Button[3];
        p.cardViews = new SkillCardView[3];
        p.cardGroups = new CanvasGroup[3];
        float x0 = (1920f - (cw * 3f + gap * 2f)) / 2f;
        for (int i = 0; i < 3; i++)
        {
            var v = ItemCard(dim, "Card" + i, x0 + i * (cw + gap), 290f, cw, ch, 18f, 192f, p, i);
            v.nameText = CardLine(v, "Name", 38, 236f, 50f);
            v.wordText = CardLine(v, "Word", 28, 290f, 40f);
            UnityEventTools.AddIntPersistentListener(v.button.onClick, p.OnClickCard, i);
            p.cardViews[i] = v;
            p.cards[i] = v.button;
            p.cardGroups[i] = v.gameObject.AddComponent<CanvasGroup>(); // 나타나는 연출 (12-21)
        }
        // 마우스를 올린 카드의 설명
        p.messageText = FieldText(dim, "Message", 28, TextAnchor.MiddleCenter, new Color(0.78f, 0.82f, 0.9f), 260f, 664f, 1400f, 80f);
        p.messageText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 지금 가방 (꽉 찼을 때 버릴 칸 고르기). 상점에서 늘릴 수 있는 만큼 모두 만들어 둔다 (12-23)
        const int bagN = Bag.MaxCapacity;
        p.bagLabel = FieldText(dim, "BagLabel", 28, TextAnchor.MiddleLeft, Color.white, 40f, 880f, 1500f, 40f);
        p.bagSlots = new Button[bagN];
        p.bagViews = new SkillCardView[bagN];
        for (int i = 0; i < bagN; i++)
        {
            var v = ItemCard(dim, "BagSlot" + i, 40f + i * 132f, 934f, 120f, 120f, 12f, 80f, p, RewardPickPanel.BagHover + i);
            // 작은 칸은 그림 칸이 꽉 차게
            v.iconPanel.rectTransform.anchoredPosition = new Vector2(12f, -12f);
            v.iconPanel.rectTransform.sizeDelta = new Vector2(96f, 96f);
            v.lift = 10f;
            v.nameText = TopLeftText((RectTransform)v.transform, "Count", 22, TextAnchor.LowerRight, Color.white, 12f, 76f, 92f, 32f);
            v.nameText.gameObject.AddComponent<Outline>().effectColor = Color.black;
            UnityEventTools.AddIntPersistentListener(v.button.onClick, p.OnClickBagSlot, i);
            p.bagViews[i] = v;
            p.bagSlots[i] = v.button;
        }

        // [받기]는 전투 버튼 자리에 크게, 그 위에 [넘기기] (버릴 칸을 고르는 동안은 [취소]) · [가방]
        p.confirmButton = CardButton(dim, "ConfirmButton", "받기", 14f, 195f, 46, CardGreenTop, CardGreenBottom, out p.confirmLabel, 282f);
        UnityEventTools.AddPersistentListener(p.confirmButton.onClick, new UnityAction(p.OnClickConfirm));
        Button Left(string name, string label, UnityAction onClick)
        {
            var b = CardButton(dim, name, label, 222f, 54f, 28, CardGreyTop, CardGreyBottom, out _, 135f);
            ((RectTransform)b.transform).anchoredPosition += new Vector2(-147f, 0f);
            UnityEventTools.AddPersistentListener(b.onClick, onClick);
            return b;
        }
        p.skipButton = Left("SkipButton", "넘기기", p.OnClickSkip);
        p.cancelButton = Left("CancelButton", "취소", p.OnClickCancel);
        p.cancelButton.gameObject.SetActive(false);
        p.bagButton = CardButton(dim, "OpenBagButton", "가방", 222f, 54f, 28, CardBlueTop, CardBlueBottom, out _, 135f);
        UnityEventTools.AddPersistentListener(p.bagButton.onClick, new UnityAction(p.OnClickBag));

        URBuildUtil.AddKeyboardScope(dim.gameObject, p.cards[0], p.OnCancelKey);
        c.rewardPanel = p;
        dim.gameObject.SetActive(false);
    }

    /// <summary>
    /// 회유 대화 창 (GDD 19장): 화면 아래 (대화창 · 명령 칸 자리를 덮음). 왼쪽 = 적 그림 · 이름,
    /// 오른쪽 = 질문 (또는 반응 · 대사) · 회유 확률 줄 · 답 버튼 3개 · [계속].
    /// </summary>
    private static void BuildTalkPanel(RectTransform root, WaveController c)
    {
        const float w = 1540f, h = 420f, ps = 200f;
        var win = NewImage(root, "PersuadeTalkPanel", DialogBorder);
        win.anchorMin = win.anchorMax = new Vector2(0f, 0f);
        win.pivot = new Vector2(0f, 0f);
        win.anchoredPosition = new Vector2(20f, 20f);
        win.sizeDelta = new Vector2(w, h);
        Rounded(win.GetComponent<Image>());
        var inner = NewImage(win, "Inner", PanelBoxColor);
        Stretch(inner, 4f);
        Rounded(inner.GetComponent<Image>());
        var p = win.gameObject.AddComponent<PersuadeTalkPanel>();

        // 왼쪽: 적 그림 (칸 안에 확대) · 이름
        var frame = TopLeftRect(inner, "PortraitFrame", DialogBorder, 24f, 24f, ps, ps);
        frame.GetComponent<Image>().raycastTarget = false;
        var pin = NewImage(frame, "Inner", new Color(0.14f, 0.13f, 0.16f, 1f));
        Stretch(pin, 4f);
        pin.GetComponent<Image>().raycastTarget = false;
        pin.gameObject.AddComponent<RectMask2D>();
        var pic = NewImage(pin, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
        pic.sizeDelta = new Vector2(ps * 2.4f, ps * 2.4f);
        pic.anchoredPosition = new Vector2(0f, -ps * 0.12f);
        p.portrait = pic.GetComponent<Image>();
        p.portrait.preserveAspect = true;
        p.portrait.raycastTarget = false;
        p.nameText = TopLeftText(inner, "Name", 26, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.55f), 4f, 234f, ps + 40f, 36f);
        p.nameText.supportRichText = true;

        // 오른쪽: 대사 · 확률 · 답
        const float tx = 270f, tw = w - tx - 40f;
        p.lineText = TopLeftText(inner, "Line", 30, TextAnchor.UpperLeft, Color.white, tx, 22f, tw, 96f);
        p.lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.lineText.supportRichText = true;
        p.lineText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        p.chanceText = TopLeftText(inner, "Chance", 24, TextAnchor.MiddleLeft, new Color(0.6f, 1f, 0.7f), tx, 120f, tw, 34f);
        p.chanceText.supportRichText = true;
        p.answerButtons = new Button[3];
        p.answerLabels = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            var b = BoxButton(inner, "Answer" + i, tx, 168f + i * 68f, tw - 260f, 58f, SlotColor);
            p.answerLabels[i] = TopLeftText((RectTransform)b.transform, "Label", 26, TextAnchor.MiddleLeft, Color.white, 20f, 0f, tw - 290f, 58f);
            p.answerLabels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            AddCursor(b.GetComponent<Image>()).enabled = false;
            UnityEventTools.AddIntPersistentListener(b.onClick, p.OnClickAnswer, i);
            p.answerButtons[i] = b;
        }
        p.nextButton = PanelTextButton(inner, "NextButton", "계속 ▶", w - 268f, h - 84f, 220f, new Color(0.35f, 0.5f, 0.7f), p.OnClickNext);
        // 화살표 ↑↓는 답 3개 사이만 오간다 (자동 길찾기는 화면 다른 버튼으로 새어 2 → 3이 안 됐음, 12-21)
        for (int i = 0; i < 3; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = p.answerButtons[(i + 2) % 3];
            nav.selectOnDown = p.answerButtons[(i + 1) % 3];
            p.answerButtons[i].navigation = nav;
        }
        p.nextButton.navigation = new Navigation { mode = Navigation.Mode.None };

        URBuildUtil.AddKeyboardScope(win.gameObject, p.answerButtons[0], null);
        c.talkPanel = p;
        win.gameObject.SetActive(false);
    }

    /// <summary>
    /// 가방 화면 (12-27): 아이템이 기술 카드 자리에 놓인다. field = 전투 화면의 아군 칸 (전장의 아군을 바로 누른다).
    /// 천하 지도 (총공격 화면)에서는 field 없이, 가운데에 진형대로 놓인 아군 칸이 뜬다: 먼저 InitShared를 부를 것.
    /// </summary>
    public static BagPanel BuildBagPanel(RectTransform root, UnitSlotView[] field = null)
    {
        const int bagN = Bag.MaxCapacity;
        // 뒤 클릭 막기. 전장에서는 투명하게
        var dim = NewImage(root, "BagPanel", field != null ? Color.clear : new Color(0.027f, 0.04f, 0.07f, 0.9f));
        Stretch(dim, 0f);
        var p = dim.gameObject.AddComponent<BagPanel>();
        p.itemPictures = LoadItemPictures();
        p.targetButtons = new Button[SquadState.TotalSlots];
        p.targetLabels = new Text[SquadState.TotalSlots];
        p.targetHpFills = new RectTransform[SquadState.TotalSlots];
        p.targetHpFillImages = new Image[SquadState.TotalSlots];
        if (field != null) BuildFieldTargets(dim, p, field);
        else BuildBoxTargets(dim, p);

        // 왼쪽 아래: 제목 · 할 일 (아이템에 마우스를 올리면 그 설명)
        FieldText(dim, "Title", 44, TextAnchor.MiddleLeft, Color.white, 40f, 812f, 370f, 60f).text = "가방";
        p.messageText = FieldText(dim, "Message", 26, TextAnchor.UpperLeft, new Color(1f, 0.88f, 0.55f), 40f, 884f, 370f, 180f);
        p.messageText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 아이템 카드 (상점에서 늘리기 전 칸은 숨는다)
        p.slots = new Button[bagN];
        p.slotViews = new SkillCardView[bagN];
        for (int i = 0; i < bagN; i++)
        {
            var v = ItemCard(dim, "Slot" + i, 430f + i * (CardW + CardGap), 804f, CardW, CardH, 44f, 96f, p, i);
            v.nameText = CardLine(v, "Name", 30, 163f, 42f);
            v.wordText = CardLine(v, "Word", 24, 208f, 36f);
            UnityEventTools.AddIntPersistentListener(v.button.onClick, p.OnClickSlot, i);
            p.slotViews[i] = v;
            p.slots[i] = v.button;
        }

        // 오른쪽 아래: [뒤로], 그 위에 공적 · 모은 전리품 (12-21)
        p.closeButton = CardButton(dim, "CloseButton", "뒤로 (Esc)", 14f, 116f, 38, CardGreyTop, CardGreyBottom);
        UnityEventTools.AddPersistentListener(p.closeButton.onClick, new UnityAction(p.OnClickClose));
        p.moneyText = FieldText(dim, "Money", 24, TextAnchor.LowerRight, Color.white, 1608f, 804f, 282f, 134f);
        p.moneyText.horizontalOverflow = HorizontalWrapMode.Wrap;

        URBuildUtil.AddKeyboardScope(dim.gameObject, p.slots[0], p.OnCancelKey);
        dim.gameObject.SetActive(false);
        return p;
    }

    /// <summary>전장 위: 아군마다 보이지 않는 누르는 칸 + 쓰러졌을 때 보일 흐린 그림 · 해골 · 고리, 왼쪽 끝에 대기 유닛 얼굴 4칸.</summary>
    private static void BuildFieldTargets(RectTransform dim, BagPanel p, UnitSlotView[] field)
    {
        const float unit = 90f;                     // 월드 1 = 화면 90 (카메라 높이 12)
        const float w = 180f, h = 210f, footIn = 160f; // 누르는 칸과 그 안에서 발이 닿는 높이
        const float face = 104f, faceX = 58f, faceY = 200f, faceStep = 146f;
        p.fieldSlots = field;
        p.targetPictures = new UIFrameAnimator[SquadState.TotalSlots];
        p.targetMarks = new Image[SquadState.TotalSlots];
        p.targetSkulls = new GameObject[SquadState.TotalSlots];
        p.targetGains = new Text[SquadState.TotalSlots];
        var gainColor = new Color(0.49f, 1f, 0.58f);

        Image Skull(RectTransform parent, float x, float y, float size)
        {
            var img = TopLeftRect(parent, "Skull", Color.white, x, y, size, size).GetComponent<Image>();
            img.sprite = skullSprite;
            img.raycastTarget = false;
            return img;
        }

        var label = FieldText(dim, "ReserveLabel", 26, TextAnchor.MiddleCenter, Color.white, faceX - 20f, faceY - 42f, face + 40f, 36f);
        label.text = "대기";
        p.reserveLabel = label.gameObject;

        for (int i = 0; i < SquadState.TotalSlots; i++)
        {
            bool reserve = SquadState.IsReserve(i);
            RectTransform rt;
            float barX, barY, barW, barH;
            if (!reserve)
            {
                float cx = 960f - (SquadState.IsFront(i) ? FrontX : BackX) * unit;
                float slotY = 540f - SlotY[i % SquadState.FrontSlots] * unit;
                float top = slotY - FootY * unit - footIn;
                rt = TopLeftRect(dim, "Target" + i, Color.clear, cx - w / 2f, top, w, h);

                var ring = TopLeftRect(rt, "Ring", p.markColor, w / 2f - 85f, footIn - 30f, 170f, 60f).GetComponent<Image>();
                ring.sprite = ringSprite;
                ring.raycastTarget = false;
                p.targetMarks[i] = ring;
                // 전장의 유닛과 같은 크기 (그림 100픽셀, 1픽셀 = 월드 1/16)
                const float size = 100f / 16f * unit;
                var pic = TopLeftRect(rt, "Picture", Color.white, (w - size) / 2f, slotY + BodyDrop * unit - size / 2f - top, size, size).GetComponent<Image>();
                pic.preserveAspect = true;
                pic.raycastTarget = false;
                pic.enabled = false;
                p.targetPictures[i] = pic.gameObject.AddComponent<UIFrameAnimator>();
                p.targetPictures[i].target = pic;
                p.targetSkulls[i] = Skull(rt, w / 2f - 30f, footIn - 136f, 60f).gameObject;
                barW = 130f; barH = 14f; barX = (w - barW) / 2f; barY = slotY - HpY * unit - top - barH / 2f;
                p.targetGains[i] = FieldText(rt, "Gain", 60, TextAnchor.MiddleLeft, gainColor, w - 10f, footIn - 80f, 160f, 80f);
                p.targetLabels[i] = FieldText(rt, "Name", 22, TextAnchor.UpperCenter, Color.white, -60f, barY + barH + 4f, w + 120f, 60f);
            }
            else
            {
                int r = i - SquadState.BattleSlots;
                rt = TopLeftRect(dim, "Target" + i, p.frameColor, faceX, faceY + r * faceStep, face, face);
                p.targetMarks[i] = rt.GetComponent<Image>();
                p.targetPictures[i] = PanelPortrait(rt, 4f, 4f, face - 8f, false);
                p.targetSkulls[i] = Skull(rt, face / 2f - 24f, face / 2f - 24f, 48f).gameObject;
                barW = face; barH = 14f; barX = 0f; barY = face + 6f;
                p.targetGains[i] = FieldText(rt, "Gain", 44, TextAnchor.MiddleLeft, gainColor, face + 14f, 40f, 160f, 60f);
                p.targetLabels[i] = FieldText(rt, "Name", 22, TextAnchor.UpperLeft, Color.white, face + 14f, 4f, 230f, 60f);
            }
            var bg = TopLeftRect(rt, "HpBg", new Color(0.02f, 0.02f, 0.03f), barX, barY, barW, barH);
            bg.GetComponent<Image>().raycastTarget = false;
            var fill = TopLeftRect(bg, "Fill", p.hpColor, 2f, 2f, barW - 4f, barH - 4f);
            fill.GetComponent<Image>().raycastTarget = false;
            p.targetHpFills[i] = fill;
            p.targetHpFillImages[i] = fill.GetComponent<Image>();

            var b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None; // 표시는 BagPanel이 한다 (발밑 고리 · 얼굴 칸 테두리)
            b.targetGraphic = rt.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(b.onClick, p.OnClickTarget, i);
            Relay(rt, p, BagPanel.TargetHover + i);
            p.targetButtons[i] = b;
        }
    }

    /// <summary>천하 지도: 실제 진형처럼 (12-21) 왼쪽 출진 6칸 (후열 · 전열 2줄 × 위 · 가운데 · 아래), 오른쪽 대기 4칸 (2 × 2).</summary>
    private static void BuildBoxTargets(RectTransform dim, BagPanel p)
    {
        var targets = new GameObject("Targets", typeof(RectTransform)).GetComponent<RectTransform>();
        targets.SetParent(dim, false);
        targets.anchorMin = targets.anchorMax = new Vector2(0f, 1f);
        targets.pivot = new Vector2(0f, 1f);
        targets.anchoredPosition = new Vector2(0f, -200f);
        targets.sizeDelta = new Vector2(1920f, 460f);
        const float tw = 250f, th = 104f, tg = 12f, blockGap = 90f, labelH = 30f, gridTop = 60f;
        float blockW = tw * 2f + tg;
        float tx0 = (1920f - (blockW * 2f + blockGap)) / 2f;
        float rx0 = tx0 + blockW + blockGap;
        var labelColor = new Color(0.7f, 0.72f, 0.78f);
        TopLeftText(targets, "BackLabel", 22, TextAnchor.MiddleCenter, labelColor, tx0, gridTop, tw, labelH).text = "후열";
        TopLeftText(targets, "FrontLabel", 22, TextAnchor.MiddleCenter, labelColor, tx0 + tw + tg, gridTop, tw, labelH).text = "전열";
        TopLeftText(targets, "ReserveLabel", 22, TextAnchor.MiddleCenter, labelColor, rx0, gridTop, blockW, labelH).text = "대기";
        var sepLine = TopLeftRect(targets, "Divider", new Color(1f, 1f, 1f, 0.15f), tx0 + blockW + blockGap / 2f - 1f, gridTop, 2f, labelH + 3f * th + 2f * tg);
        sepLine.GetComponent<Image>().raycastTarget = false;
        p.targetHpTexts = new Text[SquadState.TotalSlots];
        for (int i = 0; i < SquadState.TotalSlots; i++)
        {
            float x, y;
            if (i < SquadState.BattleSlots)
            {
                // 출진: 0~2 = 전열 (위 · 가운데 · 아래), 3~5 = 후열 — 화면 왼쪽이 후열 (전투 화면 아군과 같음)
                bool front = SquadState.IsFront(i);
                int lane = i % SquadState.FrontSlots;
                x = tx0 + (front ? tw + tg : 0f);
                y = gridTop + labelH + lane * (th + tg);
            }
            else
            {
                int r = i - SquadState.BattleSlots;
                x = rx0 + (r % 2) * (tw + tg);
                y = gridTop + labelH + (r / 2) * (th + tg);
            }
            var b = BoxButton(targets, "Target" + i, x, y, tw, th, p.targetColor);
            var tcb = b.colors;
            tcb.disabledColor = Color.white; // 색은 BagPanel이 직접 정한다 (못 고르는 칸 = 어두운 색)
            b.colors = tcb;
            var brt = (RectTransform)b.transform;
            p.targetLabels[i] = TopLeftText(brt, "Name", 22, TextAnchor.MiddleLeft, Color.white, 14f, 8f, tw - 28f, 32f);
            p.targetLabels[i].supportRichText = true;
            p.targetHpTexts[i] = TopLeftText(brt, "Hp", 20, TextAnchor.MiddleLeft, Color.white, 14f, 42f, tw - 28f, 26f);
            p.targetHpTexts[i].supportRichText = true;
            var hpBg = TopLeftRect(brt, "HpBg", new Color(0.02f, 0.02f, 0.03f), 14f, 74f, tw - 28f, 14f);
            hpBg.GetComponent<Image>().raycastTarget = false;
            var hpFill = TopLeftRect(hpBg, "Fill", p.hpColor, 0f, 0f, tw - 28f, 14f);
            hpFill.GetComponent<Image>().raycastTarget = false;
            p.targetHpFills[i] = hpFill;
            p.targetHpFillImages[i] = hpFill.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(b.onClick, p.OnClickTarget, i);
            p.targetButtons[i] = b;
        }
    }

    /// <summary>[전리품] 버튼 위 작은 창 (켜고 끄기는 BattleCommandPanel.OnClickLoot).</summary>
    private static void BuildLootPopup(RectTransform parent, BattleCommandPanel p, Button button, Text label, Vector2 bottomCenter)
    {
        UnityEventTools.AddPersistentListener(button.onClick, new UnityAction(p.OnClickLoot));
        p.lootButtonLabel = label;
        var box = NewImage(parent, "LootPopup", new Color(0.05f, 0.05f, 0.08f, 0.92f));
        box.anchorMin = box.anchorMax = new Vector2(1f, 0f);
        box.pivot = new Vector2(0.5f, 0f);
        box.anchoredPosition = bottomCenter;
        box.sizeDelta = new Vector2(320f, 200f);
        Rounded(box.GetComponent<Image>());
        box.GetComponent<Image>().raycastTarget = false;
        box.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.85f, 0.45f, 0.8f);
        p.lootText = NewText(box, "LootText", "", 20, TextAnchor.UpperLeft, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(p.lootText.rectTransform, 14f);
        p.lootText.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.lootText.supportRichText = true;
        p.lootText.lineSpacing = 1.1f;
        p.lootRoot = box.gameObject;
        box.gameObject.SetActive(false);
    }

    private static Button SmallButton(RectTransform parent, string name, string label, float y, out Text text)
    {
        var btn = NewButton(parent, name, label, new Vector2(-180f, y), out text);
        btn.GetComponent<RectTransform>().sizeDelta = new Vector2(320f, 70f);
        text.rectTransform.sizeDelta = new Vector2(320f, 70f);
        return btn;
    }

    // ── 카드 틀 (12-27): 기술 카드 · 대화 상자 · 전투 화면 버튼이 모두 같은 모양 ──

    private const float CardW = 214f, CardH = 262f, CardGap = 18f;
    private static readonly Color CardEdge = new Color(0.047f, 0.059f, 0.094f), CardDark = new Color(0.055f, 0.071f, 0.125f);
    private static readonly Color CardBlueTop = new Color(0.235f, 0.298f, 0.455f), CardBlueBottom = new Color(0.133f, 0.169f, 0.271f);
    private static readonly Color CardWarmTop = new Color(0.722f, 0.337f, 0.173f), CardWarmBottom = new Color(0.427f, 0.165f, 0.11f);
    private static readonly Color CardGreyTop = new Color(0.29f, 0.298f, 0.333f), CardGreyBottom = new Color(0.165f, 0.173f, 0.2f);
    private static readonly Color CardGreenTop = new Color(0.27f, 0.5f, 0.36f), CardGreenBottom = new Color(0.14f, 0.28f, 0.2f);

    private static void CardShape(Image img)
    {
        img.sprite = cardSprite;
        img.type = Image.Type.Sliced;
    }

    /// <summary>카드 모양 판: 어두운 테두리 + 위에서 아래로 진해지는 바탕. x · y = 화면 왼쪽 위 기준 자리 (1920 × 1080).</summary>
    private static RectTransform CardFrame(RectTransform parent, string name, float x, float y, float w, float h, Color top, Color bottom,
        out Image frame, out Image fillTop, out Image fillBottom)
    {
        var rt = NewImage(parent, name, CardEdge);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, 1080f - y - h);
        rt.sizeDelta = new Vector2(w, h);
        frame = rt.GetComponent<Image>();
        CardShape(frame);
        var fill = NewImage(rt, "Fill", top);
        Stretch(fill, 5f);
        fillTop = fill.GetComponent<Image>();
        CardShape(fillTop);
        fillTop.raycastTarget = false;
        fill.gameObject.AddComponent<Mask>(); // 그늘도 파인 귀퉁이 모양대로 잘린다
        var shade = NewImage(fill, "Shade", bottom);
        Stretch(shade, 0f);
        fillBottom = shade.GetComponent<Image>();
        fillBottom.sprite = shadeSprite;
        fillBottom.raycastTarget = false;
        return rt;
    }

    private static Button CardButton(RectTransform parent, string name, string label, float bottomY, float h, int size, Color top, Color bottom) =>
        CardButton(parent, name, label, bottomY, h, size, top, bottom, out _, 282f);

    /// <summary>화면 오른쪽 끝 버튼 (카드와 같은 틀). bottomY = 화면 아래에서 떨어진 높이.</summary>
    private static Button CardButton(RectTransform parent, string name, string label, float bottomY, float h, int size, Color top, Color bottom, out Text text, float w)
    {
        var rt = CardFrame(parent, name, 1890f - w, 1080f - bottomY - h, w, h, top, bottom, out var frame, out _, out _);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = frame;
        text = NewText(rt, "Label", label, size, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
        // 못 누를 때는 버튼 전체가 흐려진다 (Button은 테두리 색만 바꾼다)
        var fade = rt.gameObject.AddComponent<ButtonFade>();
        fade.button = btn;
        fade.group = rt.gameObject.AddComponent<CanvasGroup>();
        return btn;
    }

    /// <summary>화면 왼쪽 아래의 큰 유닛 그림: 어두운 빛 위에, 발은 화면 밖 (기술 고르기 · 보스 대사).</summary>
    private static void BigPicture(RectTransform parent, out Image picture)
    {
        var dark = NewImage(parent, "Dark", new Color(0.055f, 0.086f, 0.15f, 1f));
        dark.anchorMin = dark.anchorMax = Vector2.zero;
        dark.pivot = new Vector2(0.5f, 0.5f);
        dark.anchoredPosition = new Vector2(130f, 0f);
        dark.sizeDelta = new Vector2(1500f, 980f);
        var darkImg = dark.GetComponent<Image>();
        darkImg.sprite = glowSprite;
        darkImg.raycastTarget = false;
        var pic = NewImage(parent, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = Vector2.zero;
        pic.pivot = new Vector2(0.5f, 0.5f);
        picture = pic.GetComponent<Image>();
        picture.preserveAspect = true;
        picture.raycastTarget = false;
    }

    // ─────────────────────────────────────────────────────────────
    // 수동 모드 UI (두 씬 공통)
    // ─────────────────────────────────────────────────────────────

    private const int TurnCells = 12;          // 최대 12명 (아군 6 + 적 6)
    private const float TurnCellSize = 64f;
    private const float TurnCellSpacing = 74f;

    /// <summary>키보드 커서: 버튼 그림에 붙이는 얇은 흰 테두리 (꺼둔 상태).</summary>
    private static Outline AddCursor(Image img)
    {
        var o = img.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(1f, 1f, 1f, 0.95f);
        o.effectDistance = new Vector2(3f, -3f);
        o.useGraphicAlpha = false;
        o.enabled = false;
        return o;
    }

    /// <summary>공격 순서 바: 화면 위 가운데 (top = 위에서 떨어진 거리)에 칸 12개를 미리 만들어 둔다. 카드는 가운데 정렬.</summary>
    private static TurnOrderBar BuildTurnOrderBar(RectTransform root, float top)
    {
        var holder = new GameObject("TurnOrderBar", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(root, false);
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
        holder.pivot = new Vector2(0.5f, 1f);
        holder.anchoredPosition = new Vector2(0f, -top);
        holder.sizeDelta = new Vector2(TurnCells * TurnCellSpacing, TurnCellSize);
        var bar = holder.gameObject.AddComponent<TurnOrderBar>();
        bar.cellSpacing = TurnCellSpacing;
        bar.cells = new RectTransform[TurnCells];
        bar.frames = new Image[TurnCells];
        bar.portraits = new Image[TurnCells];
        bar.groups = new CanvasGroup[TurnCells];
        bar.tags = new Text[TurnCells];
        bar.killMarks = new Image[TurnCells];

        const float border = 3f;
        float inner = TurnCellSize - border * 2f;
        float img = inner * 3.7f; // 유닛 그림은 100×100 프레임에 작게 (약 20%) 그려져 있어 얼굴이 보일 만큼 확대 (12-27: 2.4 → 3.7)
        for (int i = 0; i < TurnCells; i++)
        {
            var cell = new GameObject("Cell" + i, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            cell.SetParent(holder, false);
            cell.anchorMin = cell.anchorMax = new Vector2(0.5f, 1f); // 바 가운데 기준 (TurnOrderBar가 가운데 정렬)
            cell.pivot = new Vector2(0.5f, 1f);
            cell.anchoredPosition = Vector2.zero;
            cell.sizeDelta = new Vector2(TurnCellSize, TurnCellSize);
            var group = cell.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var frame = NewImage(cell, "Frame", Color.white);
            Stretch(frame, 0f);
            frame.GetComponent<Image>().raycastTarget = false;

            var bg = NewImage(cell, "Inner", new Color(0.1f, 0.11f, 0.15f, 0.95f));
            Stretch(bg, border);
            bg.GetComponent<Image>().raycastTarget = false;
            bg.gameObject.AddComponent<RectMask2D>();

            var portrait = NewImage(bg, "Portrait", Color.white);
            portrait.anchorMin = portrait.anchorMax = new Vector2(0.5f, 0.5f);
            portrait.pivot = new Vector2(0.5f, 0.5f);
            portrait.sizeDelta = new Vector2(img, img);
            portrait.anchoredPosition = new Vector2(0f, -img * 0.05f); // 머리가 칸 가운데쯤 오게
            var pImg = portrait.GetComponent<Image>();
            pImg.preserveAspect = true;
            pImg.raycastTarget = false;
            pImg.enabled = false;

            // 카드 아래 '지연' · '기절' 글자 (GDD 18.3)
            var tag = NewText(cell, "Tag", "", 18, TextAnchor.UpperCenter, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(TurnCellSize + 20f, 24f));
            tag.rectTransform.pivot = new Vector2(0.5f, 1f);
            tag.raycastTarget = false;
            var tagOutline = tag.gameObject.AddComponent<Outline>();
            tagOutline.effectColor = Color.black;
            tagOutline.effectDistance = new Vector2(1.5f, -1.5f);
            bar.tags[i] = tag;

            // 카드 아래 해골: 예상 피해로 쓰러질 수 있는 유닛 (12-23, 머리 위 해골과 같은 그림)
            var kill = NewImage(cell, "KillMark", Color.white);
            kill.anchorMin = kill.anchorMax = new Vector2(0.5f, 0f);
            kill.pivot = new Vector2(0.5f, 1f);
            kill.anchoredPosition = new Vector2(0f, bar.killMarkY);
            kill.sizeDelta = new Vector2(30f, 30f);
            var killImg = kill.GetComponent<Image>();
            killImg.sprite = skullSprite;
            killImg.preserveAspect = true;
            killImg.raycastTarget = false;
            kill.gameObject.SetActive(false);
            bar.killMarks[i] = killImg;

            bar.cells[i] = cell;
            bar.frames[i] = frame.GetComponent<Image>();
            bar.portraits[i] = pImg;
            bar.groups[i] = group;
            cell.gameObject.SetActive(false);
        }
        return bar;
    }

    private const float MoraleCellW = 34f;
    private const float MoraleCellH = 20f;
    private const float MoraleCellGap = 3f;

    /// <summary>
    /// 우리 사기 막대 (GDD 14.3, 12-24): 화면 맨 위 가운데 (top = 위에서 떨어진 거리). 왼쪽 글자 + 칸 10개,
    /// 오른쪽에 낮은 사기의 벌칙, 아래에 '사기 −1' 큰 글자 자리.
    /// </summary>
    private static MoraleBar BuildMoraleBar(RectTransform root, float top)
    {
        int count = BattleSimulator.MoraleMax;
        float width = count * MoraleCellW + (count - 1) * MoraleCellGap;
        var holder = NewImage(root, "MoraleBar", new Color(0f, 0f, 0f, 0.6f));
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
        holder.pivot = new Vector2(0.5f, 1f);
        holder.anchoredPosition = new Vector2(0f, -top);
        holder.sizeDelta = new Vector2(width + 8f, MoraleCellH + 8f);
        holder.GetComponent<Image>().raycastTarget = false;
        var bar = holder.gameObject.AddComponent<MoraleBar>();
        bar.cells = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var cell = NewImage(holder, "Cell" + i, bar.normalColor);
            cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f);
            cell.pivot = new Vector2(0f, 0.5f);
            cell.anchoredPosition = new Vector2(4f + i * (MoraleCellW + MoraleCellGap), 0f);
            cell.sizeDelta = new Vector2(MoraleCellW, MoraleCellH);
            var img = cell.GetComponent<Image>();
            img.raycastTarget = false;
            bar.cells[i] = img;
        }
        // 왼쪽: 상태 글자 (사기 · 동요 · 공포). 숫자 칸은 뺐다 (12-27, 칸 수로 보인다)
        bar.stateText = NewText(holder, "State", "사기", 26, TextAnchor.MiddleRight, Color.white,
            new Vector2(0f, 0.5f), new Vector2(-62f, 0f), new Vector2(100f, 34f));
        var so = bar.stateText.gameObject.AddComponent<Outline>();
        so.effectColor = new Color(0f, 0f, 0f, 0.9f);
        so.effectDistance = new Vector2(2f, -2f);

        // 오른쪽: 낮은 사기의 벌칙 (평소에는 비어 있음)
        bar.effectText = NewText(holder, "EffectText", "", 20, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(width / 2f + 24f + 220f, 0f), new Vector2(440f, 28f));
        var eo = bar.effectText.gameObject.AddComponent<Outline>();
        eo.effectColor = new Color(0f, 0f, 0f, 0.9f);
        eo.effectDistance = new Vector2(2f, -2f);
        // '사기 −1' 큰 글자: 공격 순서 바 아래 (잠깐만 뜬다)
        bar.bigText = NewText(holder, "BigText", "", 44, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, -170f), new Vector2(700f, 56f));
        var outline = bar.bigText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
        return bar;
    }

    /// <summary>
    /// 수동 모드 명령 칸 (12-27 카드 모양, GDD 12.22). 상자 없이 화면 아래에: 왼쪽 큰 그림 + 기력 구슬 · 기술 카드 3장 · [회유] · [방어].
    /// hideWhileOpen = 이 칸이 떠 있는 동안 숨길 대화 · 기록 상자. 자리는 모두 화면 왼쪽 위 기준 (1920 × 1080).
    /// </summary>
    private static BattleCommandPanel BuildCommandPanel(RectTransform root, GameObject hideWhileOpen)
    {
        var rt = new GameObject("CommandPanel", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(root, false);
        Stretch(rt, 0f);
        var p = rt.gameObject.AddComponent<BattleCommandPanel>();
        p.group = rt.gameObject.AddComponent<CanvasGroup>(); // 연출 중 어둡게 잠금 (GDD 18.1)
        p.hideWhileOpen = hideWhileOpen;

        // ── 왼쪽 아래: 차례인 유닛 (큰 그림 · 이름 · 기력 구슬) ──
        var actor = new GameObject("Actor", typeof(RectTransform)).GetComponent<RectTransform>();
        actor.SetParent(rt, false);
        Stretch(actor, 0f);
        p.actorRoot = actor.gameObject;
        BigPicture(actor, out var picture);
        p.actorPicture = picture.gameObject.AddComponent<UIFrameAnimator>();
        p.actorPicture.target = picture;
        p.actorPicturePosition = new Vector2(150f, 60f);
        p.cavalryPicturePosition = new Vector2(150f, -43f);
        p.actorName = TopLeftText(actor, "Name", 36, TextAnchor.MiddleLeft, Color.white, 372f, 872f, 215f, 48f);
        p.actorName.supportRichText = true;
        p.actorName.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.actorName.verticalOverflow = VerticalWrapMode.Truncate;
        p.actorName.resizeTextForBestFit = true; // 이름이 길면 첫 카드를 가리지 않게 작아진다
        p.actorName.resizeTextMinSize = 18;
        p.actorName.resizeTextMaxSize = 36;
        p.actorEnergyPips = new Image[BattleUnit.MaxEnergy];
        for (int i = 0; i < p.actorEnergyPips.Length; i++)
            p.actorEnergyPips[i] = Orb(actor, "Energy" + (i + 1), 372f + i * 52f, 934f, 44f);
        var energyLabel = TopLeftText(actor, "EnergyLabel", 24, TextAnchor.MiddleLeft, new Color(0.56f, 0.86f, 1f), 372f, 988f, 120f, 32f);
        energyLabel.text = "기력";
        foreach (var t in new[] { p.actorName, energyLabel })
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(2f, -2f);
        }
        actor.gameObject.SetActive(false);

        // ── 기술 카드 3장 ──
        const float firstX = 590f, cardY = 804f;
        p.skillCards = new SkillCardView[3];
        for (int i = 0; i < p.skillCards.Length; i++)
        {
            var c = BuildCard(p, "Skill" + (i + 1), i, (i + 1).ToString(), firstX + i * (CardW + CardGap), cardY, CardW, CardH);
            UnityEventTools.AddIntPersistentListener(c.button.onClick, new UnityAction<int>(p.OnClickSkill), i);
            p.skillCards[i] = c;
        }

        // ── [회유] (리더 차례에만, 키 4) · [방어] (늘 맨 오른쪽, 키 5): 조금 작은 카드 ──
        const float sideW = 150f, sideH = 190f, sideY = 876f;
        float sideX = firstX + 3f * (CardW + CardGap) + 10f;
        p.persuadeCard = BuildCard(p, "Persuade", BattleCommandPanel.PersuadeIndex, "4", sideX, sideY, sideW, sideH);
        p.persuadeCard.topColor = CardGreenTop;
        p.persuadeCard.bottomColor = CardGreenBottom;
        p.persuadeCard.icon.sprite = URUnitDataBuilder.LoadSkillIcon("Persuade");
        p.persuadeCard.wordColor = p.persuadeCard.disabledWordColor; // 한마디 = 안 되는 까닭뿐
        UnityEventTools.AddPersistentListener(p.persuadeCard.button.onClick, new UnityAction(p.OnClickPersuade));
        // [교대] (리더가 아닌 유닛, 키 R): 회유와 같은 자리
        p.swapCard = BuildCard(p, "Swap", BattleCommandPanel.SwapIndex, "R", sideX, sideY, sideW, sideH);
        p.swapCard.topColor = CardWarmTop;
        p.swapCard.bottomColor = CardWarmBottom;
        p.swapCard.icon.sprite = URUnitDataBuilder.LoadSkillIcon("Swap");
        p.swapCard.wordColor = p.swapCard.disabledWordColor; // 한마디 = 안 되는 까닭뿐
        UnityEventTools.AddPersistentListener(p.swapCard.button.onClick, new UnityAction(p.OnClickSwap));
        // 대기 유닛 카드: [교대]를 고른 동안 기술 카드 자리에 나란히
        const float benchGap = 14f, benchW = (3f * CardW + 2f * CardGap - 3f * benchGap) / 4f;
        p.benchCards = new BenchCardView[SquadState.ReserveSlots];
        for (int i = 0; i < p.benchCards.Length; i++)
            p.benchCards[i] = BuildBenchCard(p, i, firstX + i * (benchW + benchGap), cardY, benchW, CardH);
        p.defendCard = BuildCard(p, "Defend", BattleCommandPanel.DefendIndex, "5", sideX, sideY, sideW, sideH);
        p.defendCard.topColor = new Color(0.29f, 0.42f, 0.55f);
        p.defendCard.bottomColor = new Color(0.169f, 0.251f, 0.345f);
        p.defendCard.icon.sprite = URUnitDataBuilder.LoadSkillIcon("Defend");
        UnityEventTools.AddPersistentListener(p.defendCard.button.onClick, new UnityAction(p.OnClickDefend));
        p.defendAlone = p.defendCard.restPosition;
        p.defendBeside = p.defendAlone + new Vector2(sideW + 10f, 0f);
        // 방어 카드 맨 아래 '+구슬' (기력 +1)
        var gain = new GameObject("Gain", typeof(RectTransform)).GetComponent<RectTransform>();
        gain.SetParent(p.defendCard.transform, false);
        Stretch(gain, 0f);
        TopLeftText(gain, "Plus", 24, TextAnchor.MiddleRight, new Color(0.56f, 0.86f, 1f), 40f, 146f, 26f, 30f).text = "+";
        Orb(gain, "Orb", 72f, 149f, 26f);
        p.defendCard.gainOrb = gain.gameObject;
        foreach (var c in new[] { p.skillCards[0], p.skillCards[1], p.skillCards[2], p.persuadeCard, p.swapCard, p.defendCard }) c.gameObject.SetActive(false);

        // 기술 그림이 없을 때 쓰는 무기 그림 (WeaponType 순서)
        p.weaponIcons = System.Enum.GetNames(typeof(WeaponType)).Select(w => URUnitDataBuilder.LoadSkillIcon("Weapon_" + w)).ToArray();

        // [뒤로]: 작은 카드 위, 대상을 고르는 동안만
        var back = CardFrame(rt, "BackButton", sideX, 812f, sideW, 50f, CardGreyTop, CardGreyBottom, out var backFrame, out _, out _);
        p.backButton = back.gameObject.AddComponent<Button>();
        p.backButton.targetGraphic = backFrame;
        UnityEventTools.AddPersistentListener(p.backButton.onClick, new UnityAction(p.OnClickBack));
        NewText(back, "Label", "뒤로 (Esc)", 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sideW, 50f));
        back.gameObject.SetActive(false);

        // 전리품은 [테스트] 창 안 [전리품] 버튼의 작은 창 (BuildLootPopup)

        BuildSkillDetail(rt, p);
        BuildTargetDetail(rt, p);

        rt.gameObject.SetActive(false);
        return p;
    }

    private static Image Orb(RectTransform parent, string name, float x, float y, float size)
    {
        var orb = TopLeftRect(parent, name, Color.white, x, y, size, size).GetComponent<Image>();
        orb.sprite = orbSprite;
        orb.raycastTarget = false;
        return orb;
    }

    /// <summary>카드 한 장: 왼쪽 위 키 숫자 · 오른쪽 위 드는 기력 · 가운데 그림 · 이름 · 한마디. 작은 카드 (회유 · 방어)는 기력 칸과 그림 뒤 어두운 칸이 없다.</summary>
    private static SkillCardView BuildCard(BattleCommandPanel p, string name, int index, string key, float x, float y, float w, float h)
    {
        bool big = w >= CardW;
        var rt = CardFrame((RectTransform)p.transform, name, x, y, w, h, CardBlueTop, CardBlueBottom, out var frame, out var fillTop, out var fillBottom);
        var c = rt.gameObject.AddComponent<SkillCardView>();
        c.frame = frame;
        c.fillTop = fillTop;
        c.fillBottom = fillBottom;
        c.restPosition = rt.anchoredPosition;
        c.button = rt.gameObject.AddComponent<Button>();
        c.button.transition = Selectable.Transition.None; // 색은 SkillCardView가 정한다
        c.button.targetGraphic = frame;
        var hover = rt.gameObject.AddComponent<CommandSkillButton>();
        hover.panel = p;
        hover.index = index;

        float iconSize = big ? 108f : 72f, iconY = big ? 46f : 20f;
        if (big)
        {
            var dark = TopLeftRect(rt, "IconPanel", CardDark, 16f, 44f, w - 32f, 112f);
            c.iconPanel = dark.GetComponent<Image>();
            CardShape(c.iconPanel);
            c.iconPanel.raycastTarget = false;
            // 드는 기력: 오른쪽 끝부터 최대 3개
            c.costOrbs = new Image[BattleUnit.MaxEnergy];
            for (int i = 0; i < c.costOrbs.Length; i++) c.costOrbs[i] = Orb(rt, "Cost" + (i + 1), w - 40f - i * 30f, 11f, 26f);
        }
        c.icon = TopLeftRect(rt, "Icon", Color.white, (w - iconSize) / 2f, iconY, iconSize, iconSize).GetComponent<Image>();
        c.icon.preserveAspect = true;
        c.icon.raycastTarget = false;
        c.keyText = TopLeftText(rt, "Key", big ? 24 : 20, TextAnchor.UpperLeft, Color.white, 18f, 12f, 40f, 30f);
        c.keyText.text = key;

        Text Line(string n, int size, int min, float top, float lineH)
        {
            var t = TopLeftText(rt, n, size, TextAnchor.MiddleCenter, Color.white, 10f, top, w - 20f, lineH);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; // 긴 이름은 카드 안에서 작아진다
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = size;
            return t;
        }
        c.nameText = Line("Name", 30, 18, big ? 163f : 98f, 42f);
        c.wordText = Line("Word", big ? 24 : 22, 14, big ? 208f : 144f, 36f);
        return c;
    }

    /// <summary>대기 유닛 카드 (교대): 왼쪽 위 키 숫자 · 그림 (움직임) · 이름 · Lv · HP 막대와 숫자 (못 들어오면 그 자리에 까닭).</summary>
    private static BenchCardView BuildBenchCard(BattleCommandPanel p, int index, float x, float y, float w, float h)
    {
        var rt = CardFrame((RectTransform)p.transform, "Bench" + (index + 1), x, y, w, h, CardBlueTop, CardBlueBottom, out var frame, out var fillTop, out var fillBottom);
        var c = rt.gameObject.AddComponent<BenchCardView>();
        c.panel = p;
        c.index = index;
        c.frame = frame;
        c.fillTop = fillTop;
        c.fillBottom = fillBottom;
        c.button = rt.gameObject.AddComponent<Button>();
        c.button.transition = Selectable.Transition.None; // 색은 BenchCardView가 정한다
        c.button.targetGraphic = frame;
        UnityEventTools.AddIntPersistentListener(c.button.onClick, new UnityAction<int>(p.OnClickBench), index);

        // 그림: 칸 밖은 잘린다 (유닛은 100px 그림의 가운데 아래에 작게 있어서 크게 키운다)
        var window = TopLeftRect(rt, "Window", CardDark, 14f, 14f, w - 28f, 118f);
        window.GetComponent<Image>().raycastTarget = false;
        window.gameObject.AddComponent<RectMask2D>();
        var pic = NewImage(window, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = pic.pivot = new Vector2(0.5f, 0.5f);
        pic.anchoredPosition = new Vector2(0f, -4f);
        pic.sizeDelta = new Vector2(400f, 400f);
        c.picture = pic.GetComponent<Image>();
        c.picture.preserveAspect = true;
        c.picture.raycastTarget = false;
        c.animator = pic.gameObject.AddComponent<UIFrameAnimator>();
        c.animator.target = c.picture;
        c.keyText = TopLeftText(rt, "Key", 20, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.7f), 22f, 20f, 40f, 30f);
        c.keyText.text = (index + 1).ToString();

        Text Line(string n, int size, int min, float top, float lineH)
        {
            var t = TopLeftText(rt, n, size, TextAnchor.MiddleCenter, Color.white, 8f, top, w - 16f, lineH);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = size;
            return t;
        }
        c.nameText = Line("Name", 26, 16, 138f, 36f);
        c.levelText = Line("Level", 20, 16, 172f, 26f);
        c.levelText.color = new Color(0.8f, 0.8f, 0.8f);
        var bar = TopLeftRect(rt, "HpBar", CardDark, 18f, 206f, w - 36f, 12f);
        bar.GetComponent<Image>().raycastTarget = false;
        c.hpBar = bar.gameObject;
        c.hpFill = NewImage(bar, "Fill", new Color(0.4f, 0.85f, 0.4f));
        c.hpFill.anchorMin = Vector2.zero;
        c.hpFill.anchorMax = Vector2.one;
        c.hpFill.offsetMin = c.hpFill.offsetMax = Vector2.zero;
        c.hpFill.GetComponent<Image>().raycastTarget = false;
        c.hpText = Line("Hp", 20, 14, 220f, 28f);
        rt.gameObject.SetActive(false);
        return c;
    }

    /// <summary>기술 설명 창 (카드에 마우스를 잠깐 올려 두면 카드 위에): 대상 · 예상 피해 · 자리 점 / 위력 · 명중 · 치명 / 효과 + 설명.</summary>
    private static void BuildSkillDetail(RectTransform rt, BattleCommandPanel p)
    {
        const float w = 600f, h = 236f, pad = 22f;
        var card = CardFrame(rt, "SkillDetail", 0f, 1080f - 318f - h, w, h, CardDark, CardDark, out var frame, out _, out _);
        frame.raycastTarget = false;
        card.pivot = new Vector2(0.5f, 0f);
        p.card = card;
        p.cardRangeX = new Vector2(w / 2f + 20f, 1900f - w / 2f);
        Text Cell(string n, float x, float y, float cw)
        {
            var t = TopLeftText(card, n, 22, TextAnchor.MiddleLeft, Color.white, pad + x, y, cw, 28f);
            t.supportRichText = true;
            return t;
        }
        p.cardTargetValue = Cell("Target", 0f, 18f, 300f);
        p.cardPower = Cell("Power", 0f, 52f, 190f);
        p.cardAccuracy = Cell("Accuracy", 195f, 52f, 170f);
        p.cardCrit = Cell("Crit", 370f, 52f, 180f);
        p.cardDamage = Cell("Damage", 370f, 86f, 180f);
        var dots = TopLeftRect(card, "Dots", Color.clear, w - pad - 124f, 19f, 124f, 26f);
        dots.GetComponent<Image>().raycastTarget = false;
        Image Dot(string n, float x)
        {
            var d = TopLeftRect(dots, n, Color.white, x, 4f, 18f, 18f).GetComponent<Image>();
            d.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            d.raycastTarget = false;
            return d;
        }
        p.useDots = new[] { Dot("UseBack", 0f), Dot("UseFront", 22f) };
        NewText(dots, "Arrow", "→", 20, TextAnchor.MiddleCenter, new Color(0.75f, 0.75f, 0.8f),
            new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(30f, 28f));
        p.targetDots = new[] { Dot("TargetFront", 76f), Dot("TargetBack", 98f) };
        p.cardDesc = TopLeftText(card, "Desc", 22, TextAnchor.UpperLeft, new Color(0.7f, 0.72f, 0.78f), pad, 122f, w - pad * 2f, h - 122f - 16f);
        p.cardDesc.supportRichText = true;
        p.cardDesc.lineSpacing = 1.2f;
        p.cardDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.cardDesc.verticalOverflow = VerticalWrapMode.Truncate;
        p.cardDesc.resizeTextForBestFit = true; // 길면 칸 안에 들어올 만큼만 작아진다
        p.cardDesc.resizeTextMinSize = 14;
        p.cardDesc.resizeTextMaxSize = 22;
        card.gameObject.SetActive(false);
    }

    /// <summary>겨눈 적 자세히 창 (그 적에게 마우스가 잠깐 머물거나 Tab): 적 진형 오른쪽. 세로 자리는 BattleCommandPanel이 맞춘다.</summary>
    private static void BuildTargetDetail(RectTransform rt, BattleCommandPanel p)
    {
        const float w = 330f, h = 200f;
        var box = CardFrame(rt, "TargetDetail", 1572f, 500f, w, h, CardDark, CardDark, out var frame, out _, out _);
        frame.raycastTarget = false;
        box.pivot = new Vector2(0f, 1f);
        p.targetBox = box;
        p.targetName = TopLeftText(box, "Name", 24, TextAnchor.MiddleLeft, new Color(1f, 0.69f, 0.63f), 18f, 12f, w - 36f, 32f);
        p.targetName.supportRichText = true;
        p.targetName.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.targetName.verticalOverflow = VerticalWrapMode.Truncate;
        p.targetName.resizeTextForBestFit = true;
        p.targetName.resizeTextMinSize = 14;
        p.targetName.resizeTextMaxSize = 24;
        p.targetDetail = TopLeftText(box, "Detail", 20, TextAnchor.UpperLeft, Color.white, 18f, 48f, w - 36f, h - 60f);
        p.targetDetail.supportRichText = true;
        p.targetDetail.lineSpacing = 1.15f;
        p.targetDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.targetDetail.verticalOverflow = VerticalWrapMode.Truncate;
        p.targetDetail.resizeTextForBestFit = true; // 줄이 많으면 작아진다
        p.targetDetail.resizeTextMinSize = 12;
        p.targetDetail.resizeTextMaxSize = 20;
        box.gameObject.SetActive(false);
    }

    private static void Rounded(Image img)
    {
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
    }
}
