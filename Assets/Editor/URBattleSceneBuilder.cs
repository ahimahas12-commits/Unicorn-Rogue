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
    private static Sprite white, whiteLeft, arrowSprite, bracketSprite;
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
        bracketSprite = BracketSprite();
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

        // 수동 모드: 발밑 꺽쇠 (차례 = 노랑, 고를 수 있는 대상 = 빨강). 몸 그림 뒤에 그린다
        var turnMarker = NewSprite(root.transform, "TurnMarker", bracketSprite, view.turnMarkerColor, order);
        turnMarker.transform.localPosition = new Vector3(0f, MarkerY, 0f);
        turnMarker.gameObject.SetActive(false);
        view.turnMarker = turnMarker;
        var targetMarker = NewSprite(root.transform, "TargetMarker", bracketSprite, view.targetMarkerColor, order);
        targetMarker.transform.localPosition = new Vector3(0f, MarkerY, 0f);
        targetMarker.gameObject.SetActive(false);
        view.targetMarker = targetMarker;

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
        var fill = NewSprite(fillPivot, "Fill", whiteLeft, enemy ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.35f, 0.85f, 0.4f), order + 4);
        fill.transform.localScale = new Vector3(1.44f, 0.12f, 1f);
        view.hpFill = fillPivot;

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
            new Vector2(0.5f, 0.5f), new Vector2(0f, -135f), new Vector2(300f, 30f));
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
        c.roundText = NewText(root, "RoundText", "준비", 40, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(600f, 60f));
        c.resultText = NewText(root, "ResultText", "", 48, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f),
            new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1200f, 70f));
        // 공격 순서 바 (라벨 아래, 가운데 정렬)
        c.turnOrderBar = BuildTurnOrderBar(root, 78f);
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
        var resetBtn = NewButton(root, "ResetButton", "리셋", new Vector2(bx, 40f), out _);
        UnityEventTools.AddPersistentListener(resetBtn.onClick, new UnityAction(c.OnClickReset));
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

        var root = BuildCanvas(cam);
        BuildClickCatcher(root, c);
        BuildTop(root, c);
        BuildDialog(root, c);
        BuildButtons(root, c);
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
        battle.gameObject.SetActive(false);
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

            bar.cells[i] = cell;
            bar.frames[i] = frame.GetComponent<Image>();
            bar.portraits[i] = pImg;
            bar.groups[i] = group;
            cell.gameObject.SetActive(false);
        }
        return bar;
    }

    /// <summary>
    /// 수동 모드 명령 칸 (parent = 전투 기록이 있는 칸, 그 안을 pad만큼 띄우고 채움).
    /// 왼쪽: 스킬 버튼 [1] [2] [3] · 오른쪽: 안내 한 줄 + 스킬 설명 · 오른쪽 아래 [뒤로].
    /// </summary>
    private static BattleCommandPanel BuildCommandPanel(RectTransform parent, float pad)
    {
        var rt = new GameObject("CommandPanel", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Stretch(rt, pad);
        var p = rt.gameObject.AddComponent<BattleCommandPanel>();

        const float btnW = 420f, btnH = 60f, gap = 8f;
        p.skillButtons = new Button[3];
        p.skillLabels = new Text[3];
        p.skillCursors = new Outline[3];
        for (int i = 0; i < 3; i++)
        {
            var b = NewImage(rt, "Skill" + (i + 1), p.normalColor);
            b.anchorMin = b.anchorMax = new Vector2(0f, 1f);
            b.pivot = new Vector2(0f, 1f);
            b.anchoredPosition = new Vector2(0f, -i * (btnH + gap));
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

        float right = btnW + 24f;
        p.titleText = NewText(rt, "Title", "", 28, TextAnchor.UpperLeft, new Color(1f, 0.88f, 0.55f),
            new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        var trt = p.titleText.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(right, -40f);
        trt.offsetMax = new Vector2(0f, 0f);

        p.descText = NewText(rt, "Desc", "", 23, TextAnchor.UpperLeft, new Color(0.92f, 0.92f, 0.92f),
            new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        var drt = p.descText.rectTransform;
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = Vector2.one;
        drt.offsetMin = new Vector2(right, 0f);
        drt.offsetMax = new Vector2(-190f, -48f);
        p.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.descText.supportRichText = true;
        p.descText.lineSpacing = 1.15f;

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
