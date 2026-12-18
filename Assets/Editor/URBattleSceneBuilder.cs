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
    private const string BracketPath = "Assets/Art/UI/UR_Bracket.png";
    private const string Bracket2Path = "Assets/Art/UI/UR_Bracket2.png";
    private const string FootGlowPath = "Assets/Art/UI/UR_FootGlow.png";
    private const string DownArrowPath = "Assets/Art/UI/UR_DownArrow.png";
    private const string SkullPath = "Assets/Art/UI/UR_Skull.png";
    private const string FlashShaderName = "UR/SpriteSilhouette";
    private const string FlashMatPath = "Assets/Art/Materials/UR_SpriteSilhouette.mat";
    /// <summary>유닛 그림을 칸 가운데보다 얼마나 내릴지 (HP 바에 발이 가깝게)</summary>
    private const float BodyDrop = 0.45f;
    /// <summary>수동 모드 발밑 꺽쇠의 높이 (칸 중심 기준)</summary>
    private const float MarkerY = -0.85f;

    // 진형 배치 (월드 좌표)
    private const float FrontX = 2.6f;
    private const float BackX  = 5.6f;
    private static readonly float[] SlotY = { 3.6f, 1.3f, -1.0f };

    internal static Font font;
    private static Sprite white, whiteLeft, arrowSprite, bracketSprite, glowSprite, downArrowSprite, skullSprite;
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

        BuildUI(controller);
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
        bracketSprite = Bracket2Sprite();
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

    /// <summary>
    /// 발밑 네모 꺽쇠 (네 모서리만 있는 흰 테두리, 40×14 픽셀, PPU 24 → 약 1.7 × 0.6).
    /// 수동 모드의 차례 표시(노랑) · 대상 표시(빨강)에 색을 입혀 쓴다.
    /// </summary>
    private static Sprite BracketSprite()
    {
        if (!File.Exists(BracketPath))
        {
            const int W = 40, H = 14, T = 2, ArmX = 9, ArmY = 5;
            var on = new Color32(255, 255, 255, 255);
            var clear = new Color32(0, 0, 0, 0);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool nearX = x < ArmX || x >= W - ArmX;
                bool nearY = y < ArmY || y >= H - ArmY;
                bool edgeX = x < T || x >= W - T;
                bool edgeY = y < T || y >= H - T;
                px[y * W + x] = (edgeY && nearX) || (edgeX && nearY) ? on : clear;
            }
            tex.SetPixels32(px);
            tex.Apply();
            URBuildUtil.EnsureFolder(Path.GetDirectoryName(BracketPath).Replace('\\', '/'));
            File.WriteAllBytes(BracketPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(BracketPath);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(BracketPath);
        if (imp.textureType != TextureImporterType.Sprite || !Mathf.Approximately(imp.spritePixelsPerUnit, 24f))
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 24f;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(BracketPath);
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
        if (imp.textureType != TextureImporterType.Sprite || !Mathf.Approximately(imp.spritePixelsPerUnit, ppu))
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>굵은 발밑 꺽쇠 (48×18, 두께 3 → 폭 2칸).</summary>
    private static Sprite Bracket2Sprite()
    {
        const int W = 48, H = 18, T = 3, ArmX = 13, ArmY = 7;
        return ProcSprite(Bracket2Path, W, H, 24f, false, (x, y) =>
        {
            bool nearX = x < ArmX || x >= W - ArmX;
            bool nearY = y < ArmY || y >= H - ArmY;
            bool edgeX = x < T || x >= W - T;
            bool edgeY = y < T || y >= H - T;
            return (edgeY && nearX) || (edgeX && nearY) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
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

        var body = NewSprite(root.transform, "Body", null, Color.white, order + 1);
        body.transform.localPosition = new Vector3(0f, -BodyDrop, 0f);
        view.body = body;

        if (flashMat != null)
        {
            var flash = NewSprite(root.transform, "HitFlash", null, Color.white, order + 2);
            flash.sharedMaterial = flashMat;
            flash.transform.localPosition = body.transform.localPosition;
            flash.enabled = false;
            view.flash = flash;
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

        // 수동 모드: 발밑 꺽쇠 (차례 = 노랑, 고를 수 있는 대상 = 빨강). 몸 그림 뒤에 그린다
        var turnMarker = NewSprite(root.transform, "TurnMarker", bracketSprite, view.turnMarkerColor, order);
        turnMarker.transform.localPosition = new Vector3(0f, MarkerY, 0f);
        turnMarker.gameObject.SetActive(false);
        view.turnMarker = turnMarker;
        var targetMarker = NewSprite(root.transform, "TargetMarker", bracketSprite, view.targetMarkerColor, order);
        targetMarker.transform.localPosition = new Vector3(0f, MarkerY, 0f);
        targetMarker.gameObject.SetActive(false);
        view.targetMarker = targetMarker;
        // 꺽쇠 밑 빛나는 타원 (꺽쇠의 자식이라 같이 켜지고 꺼진다)
        var turnGlow = NewSprite(turnMarker.transform, "Glow", glowSprite, view.turnMarkerColor, order);
        turnGlow.transform.localPosition = new Vector3(0f, 0f, 0f);
        turnGlow.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        view.turnGlow = turnGlow;
        var targetGlow = NewSprite(targetMarker.transform, "Glow", glowSprite, view.targetMarkerColor, order);
        targetGlow.transform.localPosition = new Vector3(0f, 0f, 0f);
        targetGlow.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        view.targetGlow = targetGlow;
        turnGlow.sortingOrder = targetGlow.sortingOrder = order - 1; // 빛은 꺽쇠 · 몸 그림 뒤
        // 차례인 유닛 머리 위 ▼
        var turnArrow = NewSprite(root.transform, "TurnArrow", downArrowSprite, view.turnMarkerColor, 250);
        turnArrow.transform.localPosition = new Vector3(0f, view.turnArrowY, 0f);
        turnArrow.gameObject.SetActive(false);
        view.turnArrow = turnArrow;
        // 겨누고 있는 적 머리 위 빨간 ▼
        var targetArrow = NewSprite(root.transform, "TargetArrow", downArrowSprite, view.targetMarkerColor, 250);
        targetArrow.transform.localPosition = new Vector3(0f, view.turnArrowY, 0f);
        targetArrow.gameObject.SetActive(false);
        view.targetArrow = targetArrow;

        var hpRoot = new GameObject("HpBar").transform;
        hpRoot.SetParent(root.transform, false);
        hpRoot.localPosition = new Vector3(0f, -1.0f, 0f);
        var back = NewSprite(hpRoot, "Back", white, new Color(0f, 0f, 0f, 0.7f), order + 3);
        back.transform.localScale = new Vector3(1.5f, 0.18f, 1f);
        view.hpRoot = hpRoot;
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
        // 쓰러질 수 있으면 머리 위 해골
        var skull = NewSprite(root.transform, "KillMark", skullSprite, Color.white, 255);
        skull.transform.localPosition = new Vector3(0f, view.turnArrowY + 0.45f, 0f);
        skull.gameObject.SetActive(false);
        view.killMark = skull;

        // 버팀칸 (HP 바 바로 아래, 최대 6칸 — 위치 · 개수는 UnitSlotView.SetBreak가 맞춘다)
        view.breakPips = new SpriteRenderer[MaxBreakPips];
        for (int i = 0; i < MaxBreakPips; i++)
        {
            var pip = NewSprite(hpRoot, "BreakPip" + i, white, new Color(1f, 0.85f, 0.3f), order + 4);
            pip.transform.localPosition = new Vector3(0f, -0.17f, 0f);
            pip.transform.localScale = new Vector3(0.2f, 0.09f, 1f);
            pip.gameObject.SetActive(false);
            view.breakPips[i] = pip;
        }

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
            new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(300f, 30f));
        // 약점: 평소엔 숨김, 적에게 마우스를 올리거나 Tab을 누를 때만 (IntentLines)
        view.weaknessText = NewText(crt, "Weakness", "", 22, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(300f, 28f));
        var wOutline = view.weaknessText.gameObject.AddComponent<Outline>();
        wOutline.effectColor = Color.black;
        wOutline.effectDistance = new Vector2(2f, -2f);
        view.weaknessText.gameObject.SetActive(false);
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
        const float chipSize = 24f, chipGap = 3f;
        view.statusChips = new GameObject[chipCount];
        view.statusChipImages = new Image[chipCount];
        view.statusChipTexts = new Text[chipCount];
        for (int i = 0; i < chipCount; i++)
        {
            var chip = NewImage(crt, "StatusChip" + i, Color.white);
            chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
            chip.pivot = new Vector2(0.5f, 0.5f);
            chip.sizeDelta = new Vector2(chipSize, chipSize);
            chip.anchoredPosition = new Vector2(-72f + chipSize / 2f + i * (chipSize + chipGap), -76f);
            var chipImg = chip.GetComponent<Image>();
            chipImg.raycastTarget = false;
            chip.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            var letter = NewText(chip, "Letter", "", 18, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(chipSize, chipSize));
            letter.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            chip.gameObject.SetActive(false);
            view.statusChips[i] = chip.gameObject;
            view.statusChipImages[i] = chipImg;
            view.statusChipTexts[i] = letter;
        }
        // 상태 설명 상자: 마우스를 올리면 이름 아래에. 다른 유닛 그림 · 글자 위에 그리도록 따로 정렬
        var tip = new GameObject("StatusTip", typeof(RectTransform), typeof(Canvas), typeof(Image),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        tip.SetParent(crt, false);
        tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 0.5f);
        tip.pivot = new Vector2(0.5f, 1f);
        tip.anchoredPosition = new Vector2(0f, -188f);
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

    private const int MaxBreakPips = 6;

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
        // 수동 모드 명령 칸 (전투 기록 자리에 번갈아 보임)
        c.commandPanel = BuildCommandPanel(panel, 12f);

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


    private static readonly Color DialogColor = new Color(0.08f, 0.09f, 0.13f, 0.92f);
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
        for (int i = 0; i < 2; i++) scroller.tiles[i] = NewSprite(bgRoot.transform, "Tile" + i, bgSprite, Color.white, -200);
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

        var root = BuildCanvas(cam);
        BuildClickCatcher(root, c);
        BuildTop(root, c);
        BuildDialog(root, c);
        BuildButtons(root, c);
        c.cutIn = BuildCutIn(root); // 전투 화면 위 (편성 창보다는 아래)
        c.resultPanel = BuildResultPanel(root); // 웨이브 결과 화면 (천하 지도에서 왔을 때)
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

    private static void BuildTop(RectTransform root, WaveController c)
    {
        var bar = NewImage(root, "TopBar", new Color(0f, 0f, 0f, 0.45f));
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.offsetMin = new Vector2(0f, -70f);
        bar.offsetMax = Vector2.zero;
        bar.GetComponent<Image>().raycastTarget = false;

        c.titleText = NewText(root, "TitleText", "", 32, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.55f),
            new Vector2(0f, 1f), new Vector2(530f, -35f), new Vector2(1000f, 60f));
        c.roundText = NewText(root, "RoundText", "", 32, TextAnchor.MiddleRight, Color.white,
            new Vector2(1f, 1f), new Vector2(-530f, -35f), new Vector2(1000f, 60f));
        // 공격 순서 바 (윗줄 바로 아래, 가운데 정렬)
        c.turnOrderBar = BuildTurnOrderBar(root, 80f);
        c.moraleBar = BuildMoraleBar(root, 22f); // 윗줄 가운데 (공격 순서 바 위)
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
        // 테두리 + 안쪽 (화면 아래, 오른쪽 버튼 자리 360 비움)
        var border = NewImage(root, "DialogBox", DialogBorder);
        border.anchorMin = new Vector2(0f, 0f);
        border.anchorMax = new Vector2(1f, 0f);
        border.pivot = new Vector2(0.5f, 0f);
        border.offsetMin = new Vector2(20f, 20f);
        border.offsetMax = new Vector2(-360f, 250f);
        Rounded(border.GetComponent<Image>());

        border.GetComponent<Image>().raycastTarget = false;

        var panel = NewImage(border, "Inner", DialogColor);
        Stretch(panel, 4f);
        Rounded(panel.GetComponent<Image>());
        // 대화창을 클릭해도 넘어가게
        var panelBtn = panel.gameObject.AddComponent<Button>();
        panelBtn.transition = Selectable.Transition.None;
        panelBtn.targetGraphic = panel.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(panelBtn.onClick, new UnityAction(c.OnClickDialog));

        // 대화 글
        var dialog = NewText(panel, "DialogText", "", 34, TextAnchor.UpperLeft, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var drt = dialog.rectTransform;
        Stretch(drt, 28f);
        dialog.horizontalOverflow = HorizontalWrapMode.Wrap;
        dialog.lineSpacing = 1.25f;
        dialog.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        c.dialogText = dialog;

        // 보스 대사 그림 (대화창 위 왼쪽에 얹힘, 평소엔 꺼 둠)
        var frame = NewImage(root, "SpeakerPortrait", DialogBorder);
        frame.anchorMin = frame.anchorMax = new Vector2(0f, 0f);
        frame.pivot = new Vector2(0f, 0f);
        frame.anchoredPosition = new Vector2(40f, 246f);
        frame.sizeDelta = new Vector2(230f, 230f);
        Rounded(frame.GetComponent<Image>());
        frame.GetComponent<Image>().raycastTarget = false;
        var inner = NewImage(frame, "Inner", new Color(0.16f, 0.12f, 0.12f, 1f));
        Stretch(inner, 5f);
        inner.GetComponent<Image>().raycastTarget = false;
        inner.gameObject.AddComponent<RectMask2D>();
        var pic = NewImage(inner, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
        pic.sizeDelta = new Vector2(520f, 520f); // 100px 프레임 중 캐릭터는 40% 정도 → 2.4배쯤 확대
        pic.anchoredPosition = new Vector2(0f, -20f);
        pic.GetComponent<Image>().preserveAspect = true;
        pic.GetComponent<Image>().raycastTarget = false;
        var pname = NewText(frame, "Name", "", 28, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.55f),
            new Vector2(0.5f, 1f), new Vector2(0f, 24f), new Vector2(300f, 40f));
        pname.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        var sp = frame.gameObject.AddComponent<SpeakerPortrait>();
        sp.picture = pic.GetComponent<Image>();
        sp.nameText = pname;
        frame.gameObject.SetActive(false);
        c.speakerPortrait = sp;

        // 다음 문장 표시 (오른쪽 아래, 반짝임)
        var arrow = NewText(panel, "NextArrow", "▼", 30, TextAnchor.MiddleCenter, DialogBorder,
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
        // 수동 모드 명령 칸 (전투 기록 자리에 번갈아 보임)
        c.commandPanel = BuildCommandPanel(panel, 16f);
    }

    private static void BuildButtons(RectTransform root, WaveController c)
    {
        // [전투] [편성] 묶음
        var choice = new GameObject("ChoiceButtons", typeof(RectTransform)).GetComponent<RectTransform>();
        choice.SetParent(root, false);
        choice.anchorMin = Vector2.zero;
        choice.anchorMax = Vector2.one;
        choice.offsetMin = choice.offsetMax = Vector2.zero;
        c.choiceButtons = choice.gameObject;

        c.battleButton = BigButton(choice, "BattleButton", "전투", new Vector2(-180f, 145f), new Color(0.85f, 0.35f, 0.2f));
        UnityEventTools.AddPersistentListener(c.battleButton.onClick, new UnityAction(c.OnClickBattle));
        c.battleCursor = AddCursor(c.battleButton.GetComponent<Image>());
        c.formationButton = BigButton(choice, "FormationButton", "편성", new Vector2(-180f, 30f), new Color(0.3f, 0.45f, 0.75f));
        UnityEventTools.AddPersistentListener(c.formationButton.onClick, new UnityAction(c.OnClickFormation));
        c.formationCursor = AddCursor(c.formationButton.GetComponent<Image>());
        // 진군 / 퇴각 (천하 지도에서 왔고 1번 이상 이긴 뒤에만 보임): [전투] 위에 [퇴각], 그 위에 [전리품]
        c.retreatButton = SmallButton(choice, "RetreatButton", "퇴각", 262f, out _);
        c.retreatButton.GetComponent<Image>().color = new Color(0.5f, 0.42f, 0.38f);
        UnityEventTools.AddPersistentListener(c.retreatButton.onClick, new UnityAction(c.OnClickRetreat));
        c.retreatCursor = AddCursor(c.retreatButton.GetComponent<Image>());
        c.lootButton = SmallButton(choice, "LootButton", "전리품", 344f, out _);
        c.lootButton.GetComponent<Image>().color = new Color(0.62f, 0.52f, 0.22f);
        UnityEventTools.AddPersistentListener(c.lootButton.onClick, new UnityAction(c.OnClickLoot));
        c.lootCursor = AddCursor(c.lootButton.GetComponent<Image>());
        c.retreatButton.gameObject.SetActive(false);
        c.lootButton.gameObject.SetActive(false);
        choice.gameObject.SetActive(false);

        c.mainMenuButton = BigButton(root, "MainMenuButton", "메인으로", new Vector2(-180f, 30f), new Color(0.45f, 0.45f, 0.5f));
        UnityEventTools.AddPersistentListener(c.mainMenuButton.onClick, new UnityAction(c.OnClickMainMenu));
        c.mainMenuButton.gameObject.SetActive(false);

        // 천하 지도에서 왔을 때 웨이브 클리어 뒤 [지도로] (메인으로와 같은 자리)
        c.mapButton = BigButton(root, "MapButton", "지도로", new Vector2(-180f, 30f), new Color(0.3f, 0.6f, 0.4f));
        UnityEventTools.AddPersistentListener(c.mapButton.onClick, new UnityAction(c.OnClickMap));
        c.mapButton.gameObject.SetActive(false);

        // 전투 중: 위에서부터 [자동] [계속] [배속]
        var battle = new GameObject("BattleButtons", typeof(RectTransform)).GetComponent<RectTransform>();
        battle.SetParent(root, false);
        battle.anchorMin = Vector2.zero;
        battle.anchorMax = Vector2.one;
        battle.offsetMin = battle.offsetMax = Vector2.zero;
        c.battleButtons = battle.gameObject;

        c.modeButton = SmallButton(battle, "ModeButton", BattleMode.Label, 274f, out c.modeLabel);
        c.modeButton.GetComponent<Image>().color = new Color(0.45f, 0.3f, 0.6f, 0.95f);
        UnityEventTools.AddPersistentListener(c.modeButton.onClick, new UnityAction(c.OnClickMode));
        c.autoButton = SmallButton(battle, "AutoButton", "연속 진행: 꺼짐", 196f, out c.autoLabel);
        UnityEventTools.AddPersistentListener(c.autoButton.onClick, new UnityAction(c.OnClickAuto));
        c.continueButton = SmallButton(battle, "ContinueButton", "계속", 118f, out _);
        c.continueButton.GetComponent<Image>().color = new Color(0.85f, 0.45f, 0.2f);
        UnityEventTools.AddPersistentListener(c.continueButton.onClick, new UnityAction(c.OnClickContinue));
        c.speedButton = SmallButton(battle, "SpeedButton", "배속 1x", 40f, out c.speedLabel);
        UnityEventTools.AddPersistentListener(c.speedButton.onClick, new UnityAction(c.OnClickSpeed));
        var fxBtn = SmallButton(battle, "FxButton", BattleFx.Label, 352f, out c.fxLabel);
        UnityEventTools.AddPersistentListener(fxBtn.onClick, new UnityAction(c.OnClickFx));
        battle.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────
    // 웨이브 결과 화면 (18.6): 가운데 창, 뒤는 어둡게
    //   제목 (승리 / 퇴각 / 전멸) · 웨이브 이름 · 유닛 카드 10장 (경험치 막대 · 레벨업) · 보상 아이콘 · 결과 글 · [지도로] / [메인으로]
    // ─────────────────────────────────────────────────────────────

    private const float ResultW = 1500f, ResultH = 1010f;
    private const float ResultPortraitZoom = 2.4f, ResultPortraitUp = 0.12f;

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
        var dim = NewImage(root, "WaveResultPanel", new Color(0f, 0f, 0f, 0.72f)); // 뒤 클릭 막기
        Stretch(dim, 0f);
        var v = dim.gameObject.AddComponent<WaveResultPanel>();

        var box = TopLeftRect(dim, "Window", new Color(0.16f, 0.17f, 0.22f, 0.98f), (1920f - ResultW) / 2f, (1080f - ResultH) / 2f, ResultW, ResultH);
        var boxImg = box.GetComponent<Image>();
        boxImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        boxImg.type = Image.Type.Sliced;
        var border = box.gameObject.AddComponent<Outline>();
        border.effectColor = DialogBorder;
        border.effectDistance = new Vector2(3f, -3f);

        v.titleText = TopLeftText(box, "Title", 72, TextAnchor.MiddleCenter, Color.white, 0f, 18f, ResultW, 92f);
        v.titleText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        CenterPivot(v.titleText.rectTransform);
        v.subtitleText = TopLeftText(box, "Subtitle", 28, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.9f), 0f, 110f, ResultW, 40f);

        // 유닛 카드 10장: 위 줄 = 부대 칸 0~4 (출진), 아래 줄 = 5~9
        int n = SquadState.TotalSlots;
        v.cards = new GameObject[n];
        v.portraits = new UIFrameAnimator[n];
        v.nameTexts = new Text[n];
        v.levelTexts = new Text[n];
        v.hpTexts = new Text[n];
        v.expFills = new RectTransform[n];
        v.expTexts = new Text[n];
        v.levelUpTexts = new Text[n];
        v.gainTexts = new Text[n];
        v.unlockTexts = new Text[n];
        const float cardW = 264f, cardH = 262f, gap = 20f, x0 = 50f, y0 = 166f;
        var dimText = new Color(0.8f, 0.82f, 0.86f);
        var gold = new Color(1f, 0.85f, 0.3f);
        for (int i = 0; i < n; i++)
        {
            int r = i / 5, col = i % 5;
            var card = TopLeftRect(box, "Card_" + i, new Color(0.1f, 0.11f, 0.15f, 0.95f), x0 + col * (cardW + gap), y0 + r * (cardH + gap), cardW, cardH);
            card.GetComponent<Image>().raycastTarget = false;

            // 그림 (100px 프레임 중 캐릭터는 40% 정도 → 확대해서 가운데)
            const float ps = 84f;
            var holder = TopLeftRect(card, "Portrait", new Color(0f, 0f, 0f, 0.35f), 10f, 10f, ps, ps);
            holder.GetComponent<Image>().raycastTarget = false;
            holder.gameObject.AddComponent<RectMask2D>();
            float img = ps * ResultPortraitZoom;
            var pic = TopLeftRect(holder, "Image", Color.white, (ps - img) / 2f, (ps - img) / 2f + img * ResultPortraitUp, img, img);
            var picImg = pic.GetComponent<Image>();
            picImg.preserveAspect = true;
            picImg.raycastTarget = false;
            picImg.enabled = false;
            var anim = pic.gameObject.AddComponent<UIFrameAnimator>();
            anim.target = picImg;
            v.portraits[i] = anim;

            v.nameTexts[i] = TopLeftText(card, "Name", 24, TextAnchor.MiddleLeft, Color.white, 104f, 10f, 154f, 30f);
            v.nameTexts[i].supportRichText = true;
            v.levelTexts[i] = TopLeftText(card, "Level", 26, TextAnchor.MiddleLeft, Color.white, 104f, 42f, 154f, 30f);
            CenterPivot(v.levelTexts[i].rectTransform);
            v.hpTexts[i] = TopLeftText(card, "Hp", 18, TextAnchor.MiddleLeft, dimText, 104f, 74f, 154f, 24f);

            // 경험치 막대
            var bg = TopLeftRect(card, "ExpBg", new Color(0.05f, 0.05f, 0.07f), 10f, 104f, cardW - 20f, 14f);
            bg.GetComponent<Image>().raycastTarget = false;
            var fill = TopLeftRect(bg, "Fill", new Color(0.45f, 0.7f, 1f), 0f, 0f, cardW - 20f, 14f);
            fill.GetComponent<Image>().raycastTarget = false;
            v.expFills[i] = fill;
            v.expTexts[i] = TopLeftText(card, "Exp", 18, TextAnchor.MiddleLeft, new Color(0.6f, 0.8f, 1f), 10f, 120f, cardW - 20f, 24f);

            v.levelUpTexts[i] = TopLeftText(card, "LevelUp", 26, TextAnchor.MiddleLeft, gold, 10f, 146f, cardW - 20f, 30f);
            v.levelUpTexts[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            v.gainTexts[i] = TopLeftText(card, "Gains", 16, TextAnchor.UpperLeft, new Color(0.55f, 0.95f, 0.6f), 10f, 178f, cardW - 20f, 40f);
            v.gainTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            v.unlockTexts[i] = TopLeftText(card, "Unlocks", 16, TextAnchor.UpperLeft, gold, 10f, 220f, cardW - 20f, 38f);
            v.unlockTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;

            CenterPivot(card);
            v.cards[i] = card.gameObject;
        }

        // 보상 아이콘 칸 (왼쪽 아래) · 결과 글 (오른쪽 아래)
        float ry = y0 + 2f * (cardH + gap) + 4f;
        TopLeftText(box, "RewardLabel", 22, TextAnchor.MiddleLeft, dimText, 50f, ry, 200f, 28f).text = "보상";
        const int rewardN = 6;
        const float rs = 96f, rgap = 14f;
        v.rewardSlots = new GameObject[rewardN];
        v.rewardBgs = new Image[rewardN];
        v.rewardNames = new Text[rewardN];
        v.rewardCounts = new Text[rewardN];
        for (int k = 0; k < rewardN; k++)
        {
            var slot = TopLeftRect(box, "Reward_" + k, new Color(0.3f, 0.3f, 0.35f), 50f + k * (rs + rgap), ry + 34f, rs, rs);
            var si = slot.GetComponent<Image>();
            si.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            si.type = Image.Type.Sliced;
            si.raycastTarget = false;
            var so = slot.gameObject.AddComponent<Outline>();
            so.effectColor = new Color(0f, 0f, 0f, 0.7f);
            so.effectDistance = new Vector2(2f, -2f);
            v.rewardBgs[k] = si;
            v.rewardNames[k] = TopLeftText(slot, "Name", 20, TextAnchor.MiddleCenter, Color.white, 0f, 8f, rs, 34f);
            v.rewardNames[k].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            v.rewardCounts[k] = TopLeftText(slot, "Count", 28, TextAnchor.MiddleCenter, Color.white, 0f, 50f, rs, 40f);
            v.rewardCounts[k].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            CenterPivot(slot);
            v.rewardSlots[k] = slot.gameObject;
        }
        v.rewardEmptyText = TopLeftText(box, "RewardEmpty", 24, TextAnchor.MiddleLeft, dimText, 50f, ry + 34f, 620f, rs);
        v.rewardEmptyText.horizontalOverflow = HorizontalWrapMode.Wrap;

        float lx = 50f + rewardN * (rs + rgap) + 30f;
        v.linesText = TopLeftText(box, "Lines", 24, TextAnchor.UpperLeft, Color.white, lx, ry, ResultW - lx - 50f, 140f);
        v.linesText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.linesText.lineSpacing = 1.15f;
        v.footText = TopLeftText(box, "Foot", 20, TextAnchor.MiddleLeft, new Color(0.7f, 0.72f, 0.78f), 50f, ResultH - 96f, ResultW - 480f, 60f);
        v.footText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // [지도로] / [메인으로] (같은 자리, 오른쪽 아래). 누를 때 할 일은 WaveController가 연결한다
        Button Btn(string name, string label, Color color)
        {
            var b = TopLeftRect(box, name, color, ResultW - 380f, ResultH - 112f, 330f, 86f);
            var bi = b.GetComponent<Image>();
            bi.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            bi.type = Image.Type.Sliced;
            var btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = bi;
            NewText(b, "Label", label, 38, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330f, 86f));
            CenterPivot(b);
            return btn;
        }
        v.mapButton = Btn("MapButton", "지도로", new Color(0.3f, 0.6f, 0.4f));
        v.mainMenuButton = Btn("MainMenuButton", "메인으로", new Color(0.45f, 0.45f, 0.5f));
        v.mapButton.gameObject.SetActive(false);
        v.mainMenuButton.gameObject.SetActive(false);

        // 키보드 범위: 커서 = 지도로 (게임 오버면 메인으로). 연출 중 건너뛰기는 WaveResultPanel이 직접 받는다
        URBuildUtil.AddKeyboardScope(dim.gameObject, v.mapButton, null);
        dim.gameObject.SetActive(false);
        return v;
    }

    private static Button SmallButton(RectTransform parent, string name, string label, float y, out Text text)
    {
        var btn = NewButton(parent, name, label, new Vector2(-180f, y), out text);
        btn.GetComponent<RectTransform>().sizeDelta = new Vector2(320f, 70f);
        text.rectTransform.sizeDelta = new Vector2(320f, 70f);
        return btn;
    }

    private static Button BigButton(RectTransform parent, string name, string label, Vector2 pos, Color color)
    {
        var btn = NewButton(parent, name, label, pos, out var text);
        var rt = btn.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(320f, 100f);
        btn.GetComponent<Image>().color = color;
        text.rectTransform.sizeDelta = new Vector2(320f, 100f);
        text.fontSize = 40;
        return btn;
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

        const float border = 3f;
        float inner = TurnCellSize - border * 2f;
        float img = inner * 2.4f; // 유닛 그림은 100×100 프레임에 작게(약 40%) 그려져 있어 확대 (메인 화면과 같은 배율)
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
            portrait.anchoredPosition = new Vector2(0f, -img * 0.12f); // 캐릭터 중심이 프레임 가운데보다 위라서 내린다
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

            bar.cells[i] = cell;
            bar.frames[i] = frame.GetComponent<Image>();
            bar.portraits[i] = pImg;
            bar.groups[i] = group;
            cell.gameObject.SetActive(false);
        }
        return bar;
    }

    private const float MoraleCellW = 32f;
    private const float MoraleCellH = 20f;
    private const float MoraleCellGap = 3f;

    /// <summary>
    /// 사기 막대 (GDD 14.3): 공격 순서 바 아래 가운데 (top = 위에서 떨어진 거리). 칸 10개, 왼쪽 아군 · 오른쪽 적군.
    /// 양옆에 '우세 · 압도' 글자, 아래에 '사기 붕괴!' 큰 글자 자리.
    /// </summary>
    private static MoraleBar BuildMoraleBar(RectTransform root, float top)
    {
        int count = BattleSimulator.MoraleMax * 2;
        // 가운데에 사기 차이 숫자 칸 (다키스트 던전 밝기 숫자처럼): 칸 5개 | 숫자 | 칸 5개
        const float badgeW = 92f, badgeH = 58f;
        float width = count * MoraleCellW + (count - 1) * MoraleCellGap + badgeW;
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
            var cell = NewImage(holder, "Cell" + i, Color.gray);
            cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f);
            cell.pivot = new Vector2(0f, 0.5f);
            float gapX = i >= count / 2 ? badgeW : 0f;
            cell.anchoredPosition = new Vector2(4f + i * (MoraleCellW + MoraleCellGap) + gapX, 0f);
            cell.sizeDelta = new Vector2(MoraleCellW, MoraleCellH);
            var img = cell.GetComponent<Image>();
            img.raycastTarget = false;
            bar.cells[i] = img;
        }
        // 가운데 숫자 칸: 사기 차이 (+2 / 0 / -3) + 상태 (균형 · 유리 · 우세 · 압도 / 불리 · 열세 · 위기)
        var badge = NewImage(holder, "CenterBadge", new Color(0.08f, 0.08f, 0.1f, 0.95f));
        badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);
        badge.pivot = new Vector2(0.5f, 0.5f);
        badge.anchoredPosition = Vector2.zero; // 왼쪽 5칸과 오른쪽 5칸 사이 정가운데
        badge.sizeDelta = new Vector2(badgeW - 8f, badgeH);
        var badgeImg = badge.GetComponent<Image>();
        badgeImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        badgeImg.type = Image.Type.Sliced;
        badgeImg.raycastTarget = false;
        bar.centerBadge = badgeImg;
        var bo = badge.gameObject.AddComponent<Outline>();
        bo.effectColor = new Color(1f, 0.9f, 0.5f, 0.9f);
        bo.effectDistance = new Vector2(2f, -2f);
        bar.centerValueText = NewText(badge, "Value", "0", 32, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(badgeW, 36f));
        bar.centerValueText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        bar.centerStateText = NewText(badge, "State", "균형", 16, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.9f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -17f), new Vector2(badgeW, 20f));

        float side = width / 2f + 60f;
        bar.allyLabel = NewText(holder, "AllyState", "", 24, TextAnchor.MiddleRight, new Color(0.55f, 0.75f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(-side, 0f), new Vector2(100f, 30f));
        bar.enemyLabel = NewText(holder, "EnemyState", "", 24, TextAnchor.MiddleLeft, new Color(1f, 0.55f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(side, 0f), new Vector2(100f, 30f));
        // 오른쪽: 지금 사기 효과 설명 (적군 '우세 · 압도' 글자 오른쪽)
        bar.effectText = NewText(holder, "EffectText", "", 22, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(side + 70f + 260f, 0f), new Vector2(520f, 28f));
        var eo = bar.effectText.gameObject.AddComponent<Outline>();
        eo.effectColor = new Color(0f, 0f, 0f, 0.9f);
        eo.effectDistance = new Vector2(2f, -2f);
        // 사기 붕괴! 큰 글자: 공격 순서 바 아래 (잠깐만 뜬다)
        bar.bigText = NewText(holder, "BigText", "", 44, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, -170f), new Vector2(700f, 56f));
        var outline = bar.bigText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
        return bar;
    }

    /// <summary>
    /// 수동 모드 명령 칸 (parent = 전투 기록이 있는 칸, 그 안을 pad만큼 띄우고 채움).
    /// 왼쪽: 차례인 유닛 · 가운데: 스킬 버튼 [1] [2] [3] · 오른쪽 절반: 전리품 · 스킬 위: 설명 카드 · 오른쪽 아래 [뒤로].
    /// </summary>
    private static BattleCommandPanel BuildCommandPanel(RectTransform parent, float pad)
    {
        // 배치 (12-18, 다키스트 던전처럼): 왼쪽 = 차례인 유닛, 가운데 = 스킬 버튼 3개,
        // 오른쪽 절반 = 기술 설명 (전장을 가리지 않게). 전리품은 [전리품] 버튼을 눌렀을 때 · 연출 중에 그 자리에.
        var rt = new GameObject("CommandPanel", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Stretch(rt, pad);
        var p = rt.gameObject.AddComponent<BattleCommandPanel>();
        p.group = rt.gameObject.AddComponent<CanvasGroup>(); // 연출 중 어둡게 잠금 (GDD 18.1)

        // ── 왼쪽: 차례인 유닛 ──
        const float actorW = 320f;
        var actor = TopLeftRect(rt, "Actor", new Color(0f, 0f, 0f, 0f), 0f, 0f, actorW, 186f);
        actor.GetComponent<Image>().raycastTarget = false;
        p.actorRoot = actor.gameObject;
        const float ps = 112f;
        var frame = TopLeftRect(actor, "PortraitFrame", DialogBorder, 0f, 0f, ps, ps);
        frame.GetComponent<Image>().raycastTarget = false;
        var pin = NewImage(frame, "Inner", new Color(0.14f, 0.13f, 0.16f, 1f));
        Stretch(pin, 3f);
        pin.GetComponent<Image>().raycastTarget = false;
        pin.gameObject.AddComponent<RectMask2D>();
        var pic = NewImage(pin, "Picture", Color.white);
        pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
        pic.sizeDelta = new Vector2(ps * 2.4f, ps * 2.4f); // 100px 프레임 중 캐릭터는 40% 정도 → 확대
        pic.anchoredPosition = new Vector2(0f, -ps * 0.12f);
        p.actorPortrait = pic.GetComponent<Image>();
        p.actorPortrait.preserveAspect = true;
        p.actorPortrait.raycastTarget = false;
        p.actorName = TopLeftText(actor, "Name", 26, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.55f), ps + 12f, 0f, actorW - ps - 12f, 36f);
        p.actorHpText = TopLeftText(actor, "Hp", 22, TextAnchor.MiddleLeft, Color.white, ps + 12f, 40f, actorW - ps - 12f, 30f);
        var hpBg = TopLeftRect(actor, "HpBg", new Color(0.05f, 0.05f, 0.07f), ps + 12f, 74f, 190f, 14f);
        hpBg.GetComponent<Image>().raycastTarget = false;
        var hpFill = TopLeftRect(hpBg, "Fill", new Color(0.35f, 0.85f, 0.4f), 0f, 0f, 190f, 14f);
        hpFill.GetComponent<Image>().raycastTarget = false;
        p.actorHpFill = hpFill;
        p.actorStatusText = TopLeftText(actor, "Status", 22, TextAnchor.UpperLeft, Color.white, 0f, ps + 8f, actorW, 60f);
        p.actorStatusText.supportRichText = true;
        p.actorStatusText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // ── 가운데: 스킬 버튼 ──
        const float skillX = actorW + 12f;
        const float btnW = 400f, btnH = 56f, gap = 8f;
        p.skillButtons = new Button[3];
        p.skillLabels = new Text[3];
        p.skillCursors = new Outline[3];
        for (int i = 0; i < 3; i++)
        {
            var b = NewImage(rt, "Skill" + (i + 1), p.normalColor);
            b.anchorMin = b.anchorMax = new Vector2(0f, 1f);
            b.pivot = new Vector2(0f, 1f);
            b.anchoredPosition = new Vector2(skillX, -i * (btnH + gap));
            b.sizeDelta = new Vector2(btnW, btnH);
            var img = b.GetComponent<Image>();
            Rounded(img);
            var btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            UnityEventTools.AddIntPersistentListener(btn.onClick, new UnityAction<int>(p.OnClickSkill), i);
            p.skillCursors[i] = AddCursor(img);
            var hover = b.gameObject.AddComponent<CommandSkillButton>();
            hover.panel = p;
            hover.index = i;
            var label = NewText(b, "Label", $"[{i + 1}] 스킬", 26, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(label.rectTransform, 0f);
            label.rectTransform.offsetMin = new Vector2(18f, 0f);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            p.skillButtons[i] = btn;
            p.skillLabels[i] = label;
        }

        // ── 오른쪽 절반: 기술 설명 (고르는 중) / 전리품 ([전리품] 버튼 · 연출 중) ──
        const float rightX = skillX + btnW + 40f;
        var line = NewImage(rt, "Divider", new Color(1f, 1f, 1f, 0.12f));
        line.anchorMin = new Vector2(0f, 0f);
        line.anchorMax = new Vector2(0f, 1f);
        line.pivot = new Vector2(0.5f, 0.5f);
        line.offsetMin = new Vector2(rightX - 20f, 4f);
        line.offsetMax = new Vector2(rightX - 18f, -4f);
        line.GetComponent<Image>().raycastTarget = false;

        RectTransform RightArea(string name)
        {
            var area = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(rt, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.pivot = new Vector2(0.5f, 0.5f);
            area.offsetMin = new Vector2(rightX, 0f);
            area.offsetMax = Vector2.zero;
            return area;
        }
        Text Stretched(RectTransform parent, string name, int size, Color color, float top, float height, float rightPad)
        {
            var t = NewText(parent, name, "", size, TextAnchor.UpperLeft, color, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            var r = t.rectTransform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.offsetMin = new Vector2(0f, -top - height);
            r.offsetMax = new Vector2(-rightPad, -top);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.supportRichText = true;
            return t;
        }

        // 전리품
        var loot = RightArea("Loot");
        p.lootRoot = loot.gameObject;
        TopLeftText(loot, "LootTitle", 26, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.55f), 0f, 0f, 300f, 34f).text = "전리품";
        p.lootText = Stretched(loot, "LootText", 22, Color.white, 42f, 150f, 190f);
        p.lootText.lineSpacing = 1.15f;

        // 기술 설명
        var card = RightArea("SkillCard");
        // 1줄: 이름 (노랑) + 자리 점 (쓰는 자리 노랑 → 노리는 자리 빨강)
        p.cardName = TopLeftText(card, "Name", 30, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.4f), 0f, 0f, 420f, 38f);
        p.cardName.supportRichText = true;
        var dots = new GameObject("Dots", typeof(RectTransform)).GetComponent<RectTransform>();
        dots.SetParent(card, false);
        dots.anchorMin = dots.anchorMax = new Vector2(1f, 1f);
        dots.pivot = new Vector2(1f, 1f);
        dots.anchoredPosition = new Vector2(-170f, 0f); // [전리품] 버튼 왼쪽
        dots.sizeDelta = new Vector2(124f, 38f);
        Image Dot(string name, float x)
        {
            var d = NewImage(dots, name, Color.white);
            d.anchorMin = d.anchorMax = new Vector2(0f, 0.5f);
            d.pivot = new Vector2(0f, 0.5f);
            d.anchoredPosition = new Vector2(x, 0f);
            d.sizeDelta = new Vector2(20f, 20f);
            var di = d.GetComponent<Image>();
            di.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            di.raycastTarget = false;
            return di;
        }
        p.useDots = new[] { Dot("UseBack", 0f), Dot("UseFront", 24f) };
        var arrow = NewText(dots, "Arrow", "→", 22, TextAnchor.MiddleCenter, new Color(0.75f, 0.75f, 0.8f),
            new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(30f, 30f));
        p.targetDots = new[] { Dot("TargetFront", 80f), Dot("TargetBack", 104f) };
        arrow.raycastTarget = false;

        // 2줄: 대상 · 예상 피해  /  3줄: 위력 · 명중 · 치명 (같은 폭 칸)
        var valueColor = Color.white;
        p.cardTargetValue = TopLeftText(card, "Target", 24, TextAnchor.MiddleLeft, valueColor, 0f, 44f, 420f, 32f);
        p.cardDamage = TopLeftText(card, "Damage", 24, TextAnchor.MiddleLeft, valueColor, 430f, 44f, 260f, 32f);
        p.cardPower = TopLeftText(card, "Power", 24, TextAnchor.MiddleLeft, valueColor, 0f, 80f, 200f, 32f);
        p.cardAccuracy = TopLeftText(card, "Accuracy", 24, TextAnchor.MiddleLeft, valueColor, 210f, 80f, 200f, 32f);
        p.cardCrit = TopLeftText(card, "Crit", 24, TextAnchor.MiddleLeft, valueColor, 430f, 80f, 220f, 32f);
        foreach (var t in new[] { p.cardTargetValue, p.cardDamage, p.cardPower, p.cardAccuracy, p.cardCrit }) t.supportRichText = true;

        // 4줄~: 효과 (색 글자) · 설명 (회색). 적을 겨누는 중에는 그 자리에 '그 적 기준' 줄
        p.cardStats = Stretched(card, "Effects", 21, Color.white, 118f, 28f, 0f);
        p.cardDesc = Stretched(card, "Desc", 19, new Color(0.7f, 0.72f, 0.78f), 148f, 56f, 190f);
        p.cardDesc.lineSpacing = 1.05f;
        p.cardTarget = Stretched(card, "TargetLine", 22, Color.white, 118f, 80f, 190f);
        p.cardTarget.gameObject.SetActive(false);
        card.gameObject.SetActive(false);
        p.card = card.gameObject;

        // [전리품] 버튼: 오른쪽 위 (누르면 전리품 ↔ 기술 설명)
        var lb = NewImage(rt, "LootButton", new Color(0.35f, 0.32f, 0.22f, 0.95f));
        lb.anchorMin = lb.anchorMax = new Vector2(1f, 1f);
        lb.pivot = new Vector2(1f, 1f);
        lb.anchoredPosition = Vector2.zero;
        lb.sizeDelta = new Vector2(150f, 44f);
        Rounded(lb.GetComponent<Image>());
        p.lootButton = lb.gameObject.AddComponent<Button>();
        p.lootButton.targetGraphic = lb.GetComponent<Image>();
        p.lootButton.navigation = new Navigation { mode = Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(p.lootButton.onClick, new UnityAction(p.OnClickLoot));
        p.lootButtonLabel = NewText(lb, "Label", "전리품", 22, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.55f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 44f));
        lb.gameObject.SetActive(false);

        var back = NewImage(rt, "BackButton", new Color(0.4f, 0.4f, 0.45f, 0.95f));
        back.anchorMin = back.anchorMax = new Vector2(1f, 0f);
        back.pivot = new Vector2(1f, 0f);
        back.anchoredPosition = Vector2.zero;
        back.sizeDelta = new Vector2(170f, 52f);
        Rounded(back.GetComponent<Image>());
        var backBtn = back.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = back.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(backBtn.onClick, new UnityAction(p.OnClickBack));
        NewText(back, "Label", "뒤로", 26, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 52f));
        p.backButton = backBtn;
        back.gameObject.SetActive(false);

        rt.gameObject.SetActive(false);
        return p;
    }

    private static void Rounded(Image img)
    {
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
    }
}
