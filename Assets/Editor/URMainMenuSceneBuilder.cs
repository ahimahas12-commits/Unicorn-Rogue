using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnicornRogue;
using UnicornRogue.MainMenu;

/// <summary>
/// [Tools > Unicorn Rogue > 3. 메인 화면 씬 만들기]
///
/// Assets/Scenes/MainMenu.unity 를 (다시) 만든다. 1920x1080 기준.
///   · 왼쪽 1/3  : 유닛 상세 (코스트 · 이름 · Lv · 경험치 / 그림 · 능력치 / 스킬 · 상세 탭 / 스킬 설명창)
///   · 가운데 1/2: 유닛 목록 — 리더 (잠긴 장수는 실루엣 + 조건) / 일반 유닛(이 세력에서 쓸 수 있는 것) / 테스트 유닛(나머지) 세 묶음, 위아래 스크롤. 클릭하면 애니메이션 + "추가" 버튼 (리더를 먼저 골라야 일반 유닛 추가 가능)
///   · 오른쪽 1/6: 고른 유닛 (출진 6 + 대기 4), 클릭하면 "해제" 버튼 + [캠페인] [PR] 버튼
///   · 편성 패널 (처음엔 꺼짐, 전투 씬 · 지도 씬도 같은 것을 쓴다): 전장 위 출진 6칸 · 대기 4칸, 기술 한 줄 목록, 유닛 정보
/// 유닛 목록 칸은 씬을 만들 때 정해진다 → 유닛을 추가하면 이 메뉴를 다시 실행.
/// 능력치 아이콘: Assets/Art/Icons/Stats (없는 능력치는 보라색 네모).
/// 먼저 1번(유닛 데이터) · 2번(웨이브 데이터)을 실행해 두면 유닛과 웨이브가 채워진다.
/// </summary>
public static class URMainMenuSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string FontSrc   = "Assets/Art/Fonts/Galmuri11.ttf";
    private const string WhitePath = "Assets/Art/UI/UR_White.png";
    private const string IconDir   = "Assets/Art/Icons/Stats";
    private const string LockPath  = "Assets/Art/UI/UR_Lock.png";

    // UnitDetailView.StatOrder 순서와 같아야 한다. null = 아이콘 없음(보라색 네모)
    private static readonly string[] StatIconFiles =
    {
        "NSWM_Mono_HP", "NSWM_Mono_Attack", "NSWM_Mono_Defense", "NSWM_Mono_Accuracy",
        "NSWM_Mono_Evasion", "NSWM_Mono_Critical", null /* 가드: 아이콘 없음 */, "NSWM_Mono_AttackSpeed",
    };

    private static readonly Color PanelColor   = new Color(0.20f, 0.21f, 0.27f);
    private static readonly Color InnerColor   = new Color(0.13f, 0.14f, 0.18f);
    private static readonly Color ActiveColor  = new Color(0.85f, 0.27f, 0.15f);
    private static readonly Color PassiveColor = new Color(0.30f, 0.60f, 0.95f);
    private static readonly Color NoIconColor  = new Color(0.6f, 0.3f, 0.85f);

    /// <summary>테스트용: 적 전용 유닛(조조군 등)까지 메인 화면 목록에 모두 보인다. 끄면 playable 유닛만.</summary>
    public const bool ShowAllUnits = true;

    private static Font font;
    private static Sprite white, rounded, lockSprite;
    private static Camera mainCam;

    [MenuItem("Tools/Unicorn Rogue/3. 메인 화면 씬 만들기", priority = 4)]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Prepare();

        // 기존 테스트 설정 보존
        UnitData[] oldUnits = null;
        int oldLevel = 15;
        float oldExp = 0.6f;
        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = Object.FindFirstObjectByType<MainMenuController>();
            if (old != null) { oldUnits = old.units; oldLevel = old.previewLevel; oldExp = old.previewExp; }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildCamera();

        var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
        // 예전 목록 순서는 지키고, 새로 생긴 유닛은 뒤에 붙인다 (ShowAllUnits가 꺼져 있으면 적 전용 유닛은 빼고)
        var all = LoadAllUnits();
        var kept = (oldUnits ?? new UnitData[0]).Where(u => u != null && (ShowAllUnits || u.playable)).ToList();
        // 플레이할 수 있는 장수는 열리는 순서대로 맨 앞 (곽준 → 미축 → 조운, 12-23)
        int LeaderOrder(UnitData u)
        {
            int i = System.Array.FindIndex(MetaProgress.Leaders, l => l.leader == u.name);
            return i >= 0 ? i : int.MaxValue;
        }
        controller.units = kept.Concat(all.Where(u => !kept.Contains(u))).OrderBy(LeaderOrder).ToArray();
        controller.campaign = AssetDatabase.LoadAssetAtPath<CampaignData>(URWaveDataBuilder.CampaignPath);
        if (controller.campaign == null) Debug.LogWarning("[URMainMenuSceneBuilder] 천하 지도 데이터가 없습니다. 2번 메뉴를 먼저 실행하면 Start가 동작합니다.");
        // 테스트 시작 부대 (12-19): 전열 경보병 · 곽준, 후열 의용궁병 2
        UnitData U(string f) => AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{f}.asset");
        controller.startSquad = new UnitData[SquadState.TotalSlots];
        controller.startSquad[0] = U("Unit_LightInfantry");
        controller.startSquad[1] = U("Unit_GuoJun");
        controller.startSquad[3] = U("Unit_ShortBowman");
        controller.startSquad[4] = U("Unit_ShortBowman");
        controller.previewLevel = 1; // 12-15: 모든 유닛은 레벨 1 · 경험치 0에서 시작
        controller.previewExp = 0f;

        var root = BuildCanvas();
        controller.detailView = BuildDetail(root);
        BuildMasteryButton((RectTransform)controller.detailView.transform, controller); // 상세 탭 줄 오른쪽 [숙련도 N/5]
        BuildUnitList(root, controller);
        BuildSquadList(root, controller);
        controller.formationView = BuildFormation(root); // 맨 위에 덮이도록 마지막에
        controller.masteryPanel = BuildMasteryPanel(root); // 숙련도 창
        controller.unlockPopup = BuildUnlockPopup(root); // 해금 알림 (편성 창보다도 위)
        controller.shopPanel = BuildShopPanel(root); // 공적 상점 (12-23)
        controller.stagePanel = BuildStagePanel(root); // [PR] 구간 고르기 (12-23)
        controller.campaignPanel = BuildCampaignPanel(root); // [캠페인] 이어하기 · 새로 시작 (12-25)
        BuildTestPanel(root, controller); // 테스트 스위치 창 (12-23)
        controller.runSummaryPanel = BuildRunSummaryPanel(root); // 지난 한 판 요약 (12-21, 해금 알림보다 먼저 뜸)
        // 키보드: 메인 화면 전체가 한 범위 (처음 커서 = 목록 첫 유닛), 편성 창이 열리면 그 창으로
        var firstCell = controller.listCells != null && controller.listCells.Length > 0 && controller.listCells[0] != null
            ? controller.listCells[0].GetComponent<Button>() : null;
        URBuildUtil.AddKeyboardScope(root.gameObject, firstCell, null);
        URBuildUtil.BuildKeyboardCursor(root);
        EnsureEventSystem();

        URBuildUtil.EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Selection.activeGameObject = controller.gameObject;
        Debug.Log("[URMainMenuSceneBuilder] 메인 화면 씬 저장 완료: " + ScenePath);
    }

    /// <summary>글꼴 · 그림 준비. 다른 빌더가 이 빌더의 부품 (GearCard · ActionLabels 등)을 쓰려면 먼저 부른다 (안 부르면 글자가 안 보인다).</summary>
    public static void Prepare()
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        white = URBuildUtil.WhiteSprite(WhitePath, new Vector2(0.5f, 0.5f));
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        PrepareIcons();
    }

    /// <summary>
    /// 다른 씬(웨이브 전투)에서도 같은 편성 패널을 만들 때 쓴다. root = 1920x1080 기준 캔버스.
    /// </summary>
    public static FormationView BuildFormationPanel(RectTransform root)
    {
        Prepare();
        return BuildFormation(root);
    }

    private static UnitData[] LoadAllUnits()
    {
        return AssetDatabase.FindAssets("t:UnitData", new[] { URUnitDataBuilder.UnitDir })
            .Select(g => AssetDatabase.LoadAssetAtPath<UnitData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(u => u != null && (ShowAllUnits || u.playable))
            .OrderBy(u => u.faction).ThenBy(u => u.cost).ThenBy(u => u.unitName)
            .ToArray();
    }

    private static void PrepareIcons()
    {
        if (!AssetDatabase.IsValidFolder(IconDir)) return;
        foreach (var path in Directory.GetFiles(IconDir, "*.png"))
        {
            var imp = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
            if (imp == null || (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single)) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        lockSprite = LockSprite();
    }

    private static Sprite LoadIcon(string file)
    {
        return string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/{file}.png");
    }

    // ─────────────────────────────────────────────────────────────
    // 카메라 · 캔버스
    // ─────────────────────────────────────────────────────────────

    private static void BuildCamera()
    {
        // 16:9가 아닌 화면에서 남는 부분을 검게 칠하는 배경 카메라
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
        cam.backgroundColor = new Color(0.27f, 0.25f, 0.32f);
        go.transform.position = new Vector3(0f, 0f, -10f);
        go.AddComponent<AudioListener>();
        var keeper = go.AddComponent<AspectRatioKeeper>();
        keeper.targetWidth = URProjectSettingsBuilder.Width;
        keeper.targetHeight = URProjectSettingsBuilder.Height;
        mainCam = cam;
    }

    private static RectTransform BuildCanvas()
    {
        var canvasGo = new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = mainCam;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)canvasGo.transform;
    }

    // ─────────────────────────────────────────────────────────────
    // 왼쪽: 유닛 상세 (화면 x 0~640)
    // ─────────────────────────────────────────────────────────────

    private static UnitDetailView BuildDetail(RectTransform root)
    {
        // 패널 600 x 1032 (왼쪽 위 24, 24)
        var panel = Box(root, "UnitDetail", 24, 24, 592, 1032, PanelColor, true);
        var v = panel.gameObject.AddComponent<UnitDetailView>();

        // ── 위쪽: 코스트 · 이름 · Lv · 경험치 ──
        var cost = Box(panel, "CostBadge", 16, 16, 72, 60, new Color(0.93f, 0.42f, 0.32f), true);
        v.costText = Label(cost, "Cost", "0", 40, TextAnchor.MiddleCenter, Color.black, 0, 0, 72, 60);
        v.nameText = Label(panel, "Name", "이름", 40, TextAnchor.MiddleLeft, Color.white, 104, 16, 210, 60);
        v.levelText = Label(panel, "Level", "Lv.1", 28, TextAnchor.MiddleLeft, Color.white, 318, 16, 110, 60);
        Label(panel, "ExpLabel", "EXP", 20, TextAnchor.MiddleRight, new Color(0.8f, 0.8f, 0.8f), 424, 16, 50, 60);
        var expBack = Box(panel, "ExpBar", 482, 36, 94, 20, InnerColor, true);
        var fillRt = Box(expBack, "Fill", 0, 0, 94, 20, new Color(0.45f, 0.85f, 0.35f), false);
        var fill = fillRt.GetComponent<Image>();
        fill.sprite = white;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.5f;
        v.expFill = fill;

        // ── 가운데: 그림 (왼쪽) · 능력치 (오른쪽) ──
        var portraitBox = Box(panel, "PortraitBox", 16, 92, 290, 420, InnerColor, false);
        portraitBox.gameObject.AddComponent<RectMask2D>();
        const float bigFrame = 700f; // 캐릭터 키 약 270
        var portraitRt = Box(portraitBox, "Portrait", (290 - bigFrame) / 2f, (420 - bigFrame) / 2f + bigFrame * PortraitCenterUp,
            bigFrame, bigFrame, Color.white, false);
        var portrait = portraitRt.GetComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        portrait.enabled = false; // Play 하면 유닛 그림이 들어간다
        v.portrait = portrait;

        var statBox = Box(panel, "Stats", 318, 92, 258, 420, InnerColor, false);
        v.statValues = new Text[UnitDetailView.StatOrder.Length];
        for (int i = 0; i < UnitDetailView.StatOrder.Length; i++)
        {
            float y = 10 + i * 50;
            var row = Box(statBox, "Stat_" + i, 8, y, 242, 44, new Color(1f, 1f, 1f, 0.05f), false);
            var icon = LoadIcon(StatIconFiles[i]);
            var iconRt = Box(row, "Icon", 8, 4, 36, 36, icon != null ? Color.white : NoIconColor, false);
            var iconImg = iconRt.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = icon != null;
            iconImg.raycastTarget = false;
            Label(row, "Name", UnitDetailView.StatShortNames[i], 24, TextAnchor.MiddleLeft, StatNameColor, 64, 0, 70, 44);
            v.statValues[i] = Label(row, "Value", "0", 30, TextAnchor.MiddleRight, Color.white, 130, 0, 100, 44);
        }

        // ── 탭: 스킬 / 상세 ──
        var skillTab = TabButton(panel, "SkillTabButton", "스킬", 16, 530, out v.skillTabImage);
        UnityEventTools.AddPersistentListener(skillTab.onClick, new UnityAction(v.ShowSkillTab));
        var detailTab = TabButton(panel, "DetailTabButton", "상세", 166, 530, out v.detailTabImage);
        UnityEventTools.AddPersistentListener(detailTab.onClick, new UnityAction(v.ShowDetailTab));

        // ── 스킬 탭: 액티브 3 (왼쪽) · 고유 패시브 (오른쪽 첫 칸, 보스 장수는 3칸) ──
        var skillPanel = Box(panel, "SkillPanel", 16, 596, 560, 236, Color.clear, false);
        skillPanel.GetComponent<Image>().raycastTarget = false;
        v.skillPanel = skillPanel.gameObject;
        v.activeSlots = new SkillSlotView[3];
        v.passiveSlots = new SkillSlotView[3];
        for (int i = 0; i < 3; i++)
        {
            v.activeSlots[i]  = SkillSlot(skillPanel, v, "Active_" + i,  0,   i * 80, ActiveColor);
            v.passiveSlots[i] = SkillSlot(skillPanel, v, "Passive_" + i, 288, i * 80, PassiveColor);
        }

        // ── 상세 탭: 클래스 타입 · 무기 타입 · 유닛 정보 ──
        var detailPanel = Box(panel, "DetailPanel", 16, 596, 560, 420, Color.clear, false);
        detailPanel.GetComponent<Image>().raycastTarget = false;
        v.detailPanel = detailPanel.gameObject;
        var labelColor = new Color(0.75f, 0.75f, 0.8f);
        Label(detailPanel, "ClassLabel", "클래스 타입", 26, TextAnchor.UpperLeft, labelColor, 0, 0, 170, 40);
        v.classText = Label(detailPanel, "ClassValue", "-", 26, TextAnchor.UpperLeft, Color.white, 180, 0, 380, 40);
        Label(detailPanel, "WeaponLabel", "무기 타입", 26, TextAnchor.UpperLeft, labelColor, 0, 56, 170, 40);
        v.weaponText = Label(detailPanel, "WeaponValue", "-", 26, TextAnchor.UpperLeft, Color.white, 180, 56, 380, 40);
        Label(detailPanel, "WeaknessLabel", "약점", 26, TextAnchor.UpperLeft, labelColor, 0, 112, 170, 40);
        v.weaknessText = Label(detailPanel, "WeaknessValue", "-", 26, TextAnchor.UpperLeft, Color.white, 180, 112, 380, 40);
        Label(detailPanel, "LeaderLabel", "리더 효과", 26, TextAnchor.UpperLeft, labelColor, 0, 168, 170, 40);
        v.leaderText = Label(detailPanel, "LeaderValue", "-", 22, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.45f), 180, 168, 380, 104);
        v.leaderText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.leaderText.lineSpacing = 1.15f;
        Label(detailPanel, "InfoLabel", "유닛 정보", 26, TextAnchor.UpperLeft, labelColor, 0, 280, 170, 40);
        v.infoText = Label(detailPanel, "InfoValue", "-", 22, TextAnchor.UpperLeft, Color.white, 180, 280, 380, 140);
        v.infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.infoText.lineSpacing = 1.2f;

        // ── 스킬 설명창 (스킬 칸에 마우스를 올리면 보임) ──
        var tip = Box(panel, "SkillTooltip", 16, 848, 560, 168, new Color(0.05f, 0.05f, 0.08f, 0.95f), true);
        tip.GetComponent<Image>().raycastTarget = false;
        v.tooltip = tip.gameObject;
        v.tooltipText = Label(tip, "Text", "", 22, TextAnchor.UpperLeft, Color.white, 16, 14, 528, 140);
        v.tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.tooltipText.lineSpacing = 1.2f;
        tip.gameObject.SetActive(false);

        // ── 잠긴 장수: 탭 · 스킬 자리를 덮는 칸 (자물쇠 + 여는 조건, 12-23) ──
        var cover = Box(panel, "LockedCover", 16, 524, 560, 492, InnerColor, true);
        v.lockedRoot = cover.gameObject;
        LockMark(cover, 230, 130, 100, 84, 24, out _).SetActive(true);
        v.lockedText = Label(cover, "Text", "", 30, TextAnchor.MiddleCenter, Color.white, 20, 250, 520, 60);
        v.lockedText.supportRichText = true;
        cover.gameObject.SetActive(false);

        detailPanel.gameObject.SetActive(false);
        v.skillTabImage.color = v.tabOnColor;
        v.detailTabImage.color = v.tabOffColor;
        return v;
    }

    private static Button TabButton(RectTransform parent, string name, string label, float x, float y, out Image img)
    {
        var rt = Box(parent, name, x, y, 140, 50, Color.white, true);
        img = rt.GetComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        Label(rt, "Label", label, 26, TextAnchor.MiddleCenter, Color.black, 0, 0, 140, 50);
        return btn;
    }

    private static SkillSlotView SkillSlot(RectTransform parent, UnitDetailView owner, string name, float x, float y, Color color)
    {
        var rt = Box(parent, name, x, y, 272, 68, color, true);
        var slot = rt.gameObject.AddComponent<SkillSlotView>();
        URBuildUtil.MakeSelectable(rt.gameObject); // 키보드 커서가 오면 설명
        slot.owner = owner;
        slot.background = rt.GetComponent<Image>(); // 마우스 감지를 위해 raycastTarget 켜둠
        slot.learnedColor = color;
        slot.label = Label(rt, "Label", "-", 26, TextAnchor.MiddleCenter, Color.white, 0, 0, 272, 68);
        // 잠긴 기술 (12-22): 이름은 어둡게 왼쪽 · 오른쪽에 자물쇠 + "잠김"
        slot.lockedLabel = Label(rt, "LockedLabel", "-", 24, TextAnchor.MiddleCenter, new Color(0.58f, 0.58f, 0.62f), 6, 0, 204, 68);
        slot.lockedLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        slot.lockedLabel.resizeTextForBestFit = true;
        slot.lockedLabel.resizeTextMinSize = 16;
        slot.lockedLabel.resizeTextMaxSize = 24;
        slot.lockedLabel.gameObject.SetActive(false);
        slot.lockRoot = LockMark(rt, 212, 9, 52, 26, 16, out slot.lockText);
        return slot;
    }

    // ─────────────────────────────────────────────────────────────
    // 가운데: 유닛 목록 (화면 x 640~1600) — 세력별 제목 + 그림 칸
    // ─────────────────────────────────────────────────────────────

    private const int ListColumns = 7;
    private const float CellSize = 112f;
    private const float CellStepX = 124f;
    private const float CellStepY = 164f;

    private const float ListViewHeight = 952f;
    /// <summary>목록 위 재화 줄 높이 (스크롤 목록은 이 아래부터)</summary>
    private const float ListTop = 60f;

    /// <summary>
    /// 가운데 유닛 목록: 위아래로 스크롤되는 세 묶음 (리더 / 일반 유닛 / 테스트 유닛) + 아래 [공적 상점] [테스트] 버튼.
    /// 유닛마다 칸을 두 개 만든다: 리더·일반 칸(listCells)과 테스트 칸(testCells).
    /// 게임 중에는 해금 여부에 따라 둘 중 하나만 보이고, 격자가 빈칸을 알아서 당긴다.
    /// </summary>
    private static void BuildUnitList(RectTransform root, MainMenuController c)
    {
        var panel = Box(root, "UnitList", 640, 24, 936, 1032, InnerColor, true);
        int count = c.units != null ? c.units.Length : 0;
        c.listCells = new UnitListCell[count];
        c.testCells = new UnitListCell[count];

        // 스크롤 영역
        // 맨 위: 가진 재화 한 줄 (12-21) → 그 아래부터 스크롤 목록
        var cur = Box(panel, "CurrencyBar", 16, 10, 904, 44, new Color(0f, 0f, 0f, 0.35f), true);
        cur.GetComponent<Image>().raycastTarget = false;
        c.currencyText = Label(cur, "Text", "", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, 904, 44);
        c.currencyText.supportRichText = true;
        c.currencyText.raycastTarget = false;
        var viewport = Box(panel, "ListViewport", 0, ListTop, 908, ListViewHeight - ListTop, new Color(0f, 0f, 0f, 0f), false);
        viewport.gameObject.AddComponent<RectMask2D>();
        var contentGo = new GameObject("Content", typeof(RectTransform));
        var content = (RectTransform)contentGo.transform;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 0, 16, 24);
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = false;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 스크롤 막대 (오른쪽)
        var bar = Box(panel, "Scrollbar", 912, ListTop + 12, 12, ListViewHeight - ListTop - 24, new Color(1f, 1f, 1f, 0.08f), true);
        var slide = Box(bar, "SlidingArea", 0, 0, 12, ListViewHeight - ListTop - 24, Color.clear, false);
        slide.GetComponent<Image>().raycastTarget = false;
        slide.anchorMin = Vector2.zero; slide.anchorMax = Vector2.one; slide.offsetMin = slide.offsetMax = Vector2.zero;
        var handle = Box(slide, "Handle", 0, 0, 12, 60, new Color(1f, 1f, 1f, 0.35f), true);
        handle.anchorMin = Vector2.zero; handle.anchorMax = Vector2.one; handle.offsetMin = handle.offsetMax = Vector2.zero;
        var sb = bar.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle;
        sb.targetGraphic = handle.GetComponent<Image>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        var sbNav = sb.navigation; sbNav.mode = Navigation.Mode.None; sb.navigation = sbNav; // 키보드 커서가 막대로 가지 않게

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.verticalScrollbar = sb;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        viewport.gameObject.AddComponent<ScrollFollowSelected>().scroll = scroll;

        // 세 묶음: 리더 → 일반 유닛 → 테스트 유닛 (테스트 묶음 안에서는 리더 먼저). 각 묶음 안에서는 세력 · 목록 순
        var leaders = Enumerable.Range(0, count).Where(i => c.units[i] != null && c.units[i].isLeader)
            .OrderBy(i => c.units[i].faction).ThenBy(i => i).ToList();
        var normals = Enumerable.Range(0, count).Where(i => c.units[i] != null && !c.units[i].isLeader)
            .OrderBy(i => c.units[i].faction).ThenBy(i => i).ToList();

        var leaderGrid = Section(content, "Leaders", "리더  (먼저 1명 선택)", null);
        foreach (int i in leaders) c.listCells[i] = GridCell(leaderGrid, c, i, "");

        var unitGrid = Section(content, "Units", "일반 유닛", c);
        foreach (int i in normals) c.listCells[i] = GridCell(unitGrid, c, i, "");

        var testGrid = Section(content, "Tests", "테스트 유닛  (아직 해금 안 함 · 시험용)", null);
        foreach (int i in leaders.Concat(normals)) c.testCells[i] = GridCell(testGrid, c, i, "Test_");

        // 목록 아래: [공적 상점] (열린 뒤에만 보임) · [테스트] (스위치 창, 12-23)
        c.shopButton = TextButton(panel, "ShopButton", "공적 상점", 24, 966, 260, 52, MasteryButtonColor, c.OnClickShop, out _);
        TextButton(panel, "TestButton", "테스트", 752, 966, 160, 52, new Color(0.32f, 0.33f, 0.4f), c.OnClickTestOpen, out _);
    }

    /// <summary>글자 버튼 하나 (왼쪽 위 기준 자리).</summary>
    private static Button TextButton(RectTransform parent, string name, string label, float x, float y, float w, float h, Color color,
        UnityAction onClick, out Text text)
    {
        var rt = Box(parent, name, x, y, w, h, color, true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        var cb = btn.colors;
        cb.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
        btn.colors = cb;
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        text = Label(rt, "Label", label, 24, TextAnchor.MiddleCenter, Color.white, 0, 0, w, h);
        return btn;
    }

    /// <summary>테스트 창 (12-23): 메인 화면에 있던 테스트 스위치를 모은 곳. 실제 게임에는 없는 기능만.</summary>
    private static void BuildTestPanel(RectTransform root, MainMenuController c)
    {
        var dim = Box(root, "TestPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.65f), false); // 뒤 클릭 막기
        const float w = 960f, h = 560f, bw = 420f, bh = 64f, x0 = 40f, x1 = 500f, y0 = 110f, step = 84f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        Label(win, "Title", "테스트", 36, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 24, w, 54);
        var off = new Color(0.32f, 0.33f, 0.4f);
        c.skillTestButton = TextButton(win, "SkillTestButton", "스킬 전부 열림", x0, y0, bw, bh, off, c.OnClickSkillTest, out c.skillTestText);
        c.traitTestButton = TextButton(win, "TraitTestButton", "특성 전부 열림", x1, y0, bw, bh, off, c.OnClickTraitTest, out c.traitTestText);
        c.bossTestButton = TextButton(win, "BossTestButton", "보스 각성", x0, y0 + step, bw, bh, off, c.OnClickBossTest, out c.bossTestText);
        TextButton(win, "GiveTestButton", "공적 +50 · 병법서 5권씩", x1, y0 + step, bw, bh, off, c.OnClickTestGive, out _);
        c.clearTestButton = TextButton(win, "ClearTestButton", "클리어한 것으로", x0, y0 + step * 2f, bw, bh, off, c.OnClickTestClear, out c.clearTestText);
        c.bossStepTestButton = TextButton(win, "BossStepTestButton", "보스 이긴 횟수", x1, y0 + step * 2f, bw, bh, off, c.OnClickBossStepTest, out c.bossStepTestText);
        c.resetTestButton = TextButton(win, "ResetTestButton", "모두 초기화", x0, y0 + step * 3f, bw, bh, off, c.OnClickResetTest, out c.resetTestText);
        TextButton(win, "CloseButton", "닫기", (w - 220f) / 2f, h - 92f, 220f, 60f, new Color(0.4f, 0.4f, 0.45f), c.OnClickTestClose, out _);
        URBuildUtil.AddKeyboardScope(dim.gameObject, c.skillTestButton, c.OnClickTestClose);
        c.testPanel = dim.gameObject;
        dim.gameObject.SetActive(false);
    }

    /// <summary>[캠페인] 창: 이어하기 (저장 요약) · 새로 시작 (두 번 눌러야 함) · 닫기.</summary>
    private static CampaignMenuPanel BuildCampaignPanel(RectTransform root)
    {
        var dim = Box(root, "CampaignMenuPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.65f), false); // 뒤 클릭 막기
        var p = dim.gameObject.AddComponent<CampaignMenuPanel>();
        const float w = 860f, h = 520f, rowW = w - 80f, rowH = 136f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        Label(win, "Title", "캠페인", 36, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 24, w, 54);

        Button Row(string name, string label, float y, Color color, UnityAction onClick, out Text nameText, out Text infoText)
        {
            var row = Box(win, name, 40, y, rowW, rowH, color, true);
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = row.GetComponent<Image>();
            var cb = btn.colors;
            cb.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
            btn.colors = cb;
            UnityEventTools.AddPersistentListener(btn.onClick, onClick);
            nameText = Label(row, "Name", label, 32, TextAnchor.MiddleLeft, Color.white, 24, 10, rowW - 48f, 46);
            infoText = Label(row, "Info", "", 24, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.45f), 24, 58, rowW - 48f, 70);
            infoText.supportRichText = true;
            return btn;
        }

        p.continueButton = Row("ContinueButton", "이어하기", 104, new Color(0.25f, 0.42f, 0.35f), p.OnClickContinue, out _, out p.continueInfoText);
        p.newButton = Row("NewButton", "새로 시작", 104 + rowH + 16f, new Color(0.3f, 0.32f, 0.45f), p.OnClickNew, out p.newNameText, out p.newInfoText);
        p.closeButton = TextButton(win, "CloseButton", "닫기", (w - 220f) / 2f, h - 92f, 220f, 60f, new Color(0.4f, 0.4f, 0.45f), p.OnClickClose, out _);
        URBuildUtil.AddKeyboardScope(dim.gameObject, p.continueButton, p.OnClickClose);
        dim.gameObject.SetActive(false);
        return p;
    }

    /// <summary>[PR] 구간 고르기 창 (12-23, GDD 19장): 단계 버튼 4개 + 보스만 테스트 줄 (12-24) + [닫기].</summary>
    private static StagePickPanel BuildStagePanel(RectTransform root)
    {
        var dim = Box(root, "StagePickPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.65f), false); // 뒤 클릭 막기
        var p = dim.gameObject.AddComponent<StagePickPanel>();
        const float w = 860f, h = 740f, rowW = w - 80f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        p.titleText = Label(win, "Title", "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 24, w, 54);
        p.titleText.supportRichText = true;
        for (int i = 0; i < StagePickPanel.MaxStages; i++)
        {
            var row = Box(win, "Stage" + i, 40, 104 + i * 94, rowW, 80, new Color(0.3f, 0.32f, 0.45f), true);
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = row.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(btn.onClick, new UnityAction<int>(p.OnClickStage), i);
            p.stageButtons[i] = btn;
            p.nameTexts[i] = Label(row, "Name", "", 28, TextAnchor.MiddleLeft, Color.white, 24, 0, 420, 80);
            p.nameTexts[i].supportRichText = true;
            p.infoTexts[i] = Label(row, "Info", "", 24, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.45f), 440, 0, rowW - 464f, 80);
        }
        // 보스만 테스트 (12-24, 시험용): 한 줄에 4개까지
        p.bossInfoText = Label(win, "BossTestInfo", "", 26, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.45f), 48, 492, rowW, 40);
        p.bossInfoText.supportRichText = true;
        p.bossButtons = new Button[StagePickPanel.BossTestNames.Length];
        for (int i = 0; i < p.bossButtons.Length; i++)
        {
            var box = Box(win, "BossTest" + i, 40 + i * 197, 540, 189, 72, new Color(0.5f, 0.27f, 0.27f), true);
            var btn = box.gameObject.AddComponent<Button>();
            btn.targetGraphic = box.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(btn.onClick, new UnityAction<int>(p.OnClickBoss), i);
            Label(box, "Label", StagePickPanel.BossTestNames[i], 26, TextAnchor.MiddleCenter, Color.white, 0, 0, 189, 72);
            p.bossButtons[i] = btn;
        }
        p.closeButton = TextButton(win, "CloseButton", "닫기", (w - 220f) / 2f, h - 92f, 220f, 60f, new Color(0.4f, 0.4f, 0.45f), p.OnClickClose, out _);
        URBuildUtil.AddKeyboardScope(dim.gameObject, p.stageButtons[0], p.OnClickClose);
        dim.gameObject.SetActive(false);
        return p;
    }

    /// <summary>공적 상점 창 (12-23, GDD 21장): 병법서 3종 · 시작 인원 · 대기 칸 · 가방 칸 줄 + [사기], [닫기].</summary>
    private static ShopPanel BuildShopPanel(RectTransform root)
    {
        var dim = Box(root, "ShopPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.65f), false); // 뒤 클릭 막기
        var p = dim.gameObject.AddComponent<ShopPanel>();
        const float w = 960f, h = 810f, rowW = w - 80f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        Label(win, "Title", "공적 상점", 36, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 20, w, 54);
        p.meritText = Label(win, "Merit", "", 26, TextAnchor.MiddleCenter, Color.white, 0, 76, w, 36);
        p.meritText.supportRichText = true;
        for (int i = 0; i < p.buyButtons.Length; i++)
        {
            var row = Box(win, "Row" + i, 40, 130 + i * 88, rowW, 76, InnerColor, true);
            row.GetComponent<Image>().raycastTarget = false;
            p.nameTexts[i] = Label(row, "Name", "", 26, TextAnchor.MiddleLeft, Color.white, 24, 0, 500, 76);
            p.nameTexts[i].supportRichText = true;
            p.priceTexts[i] = Label(row, "Price", "", 26, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.45f), 520, 0, 180, 76);
            var b = Box(row, "BuyButton", rowW - 156f, 12, 140, 52, new Color(0.3f, 0.6f, 0.35f), true);
            var btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = b.GetComponent<Image>();
            var cb = btn.colors;
            cb.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
            btn.colors = cb;
            UnityEventTools.AddIntPersistentListener(btn.onClick, new UnityAction<int>(p.OnClickBuy), i);
            Label(b, "Label", "사기", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, 140, 52);
            p.buyButtons[i] = btn;
        }
        p.messageText = Label(win, "Message", "", 24, TextAnchor.MiddleCenter, Color.white, 0, 662, w, 40);
        p.messageText.supportRichText = true;
        p.closeButton = TextButton(win, "CloseButton", "닫기", (w - 220f) / 2f, h - 92f, 220f, 60f, new Color(0.4f, 0.4f, 0.45f), p.OnClickClose, out _);
        TextButton(win, "TestMeritButton", $"테스트: 공적 +{ShopPanel.TestMerit}", 40, h - 92f, 260f, 60f, new Color(0.32f, 0.33f, 0.4f), p.OnClickTestMerit, out _); // 시험용 (12-24)
        TextButton(win, "TestBooksButton", $"테스트: 병법서 +{ShopPanel.TestBooks}", w - 300f, h - 92f, 260f, 60f, new Color(0.32f, 0.33f, 0.4f), p.OnClickTestBooks, out _); // 시험용 (12-24)
        URBuildUtil.AddKeyboardScope(dim.gameObject, p.buyButtons[0], p.OnClickClose);
        dim.gameObject.SetActive(false);
        return p;
    }

    /// <summary>목록의 한 묶음: 제목 줄 + 7칸 격자. 격자를 돌려준다. hintFor != null 이면 제목 오른쪽에 "리더를 먼저 고르세요".</summary>
    private static RectTransform Section(RectTransform content, string key, string title, MainMenuController hintFor)
    {
        var head = new GameObject("Header_" + key, typeof(RectTransform), typeof(LayoutElement));
        var headRt = (RectTransform)head.transform;
        headRt.SetParent(content, false);
        headRt.anchorMin = headRt.anchorMax = new Vector2(0f, 1f);
        headRt.pivot = new Vector2(0f, 1f);
        headRt.sizeDelta = new Vector2(856, 46);
        head.GetComponent<LayoutElement>().preferredHeight = 46;
        Label(headRt, "Title", title, 30, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.45f), 0, 0, 600, 40);
        if (hintFor != null)
            hintFor.unitHintText = Label(headRt, "UnitHint", "리더를 먼저 고르세요", 24, TextAnchor.MiddleRight,
                new Color(1f, 0.55f, 0.45f), 356, 0, 500, 40);
        Box(headRt, "Line", 0, 44, 856, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;

        var grid = new GameObject("Grid_" + key, typeof(RectTransform), typeof(GridLayoutGroup));
        var gridRt = (RectTransform)grid.transform;
        gridRt.SetParent(content, false);
        gridRt.anchorMin = gridRt.anchorMax = new Vector2(0f, 1f);
        gridRt.pivot = new Vector2(0f, 1f);
        gridRt.sizeDelta = new Vector2(856, CellStepY);
        var g = grid.GetComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CellSize, CellStepY);
        g.spacing = new Vector2(CellStepX - CellSize, 0f);
        g.startCorner = GridLayoutGroup.Corner.UpperLeft;
        g.startAxis = GridLayoutGroup.Axis.Horizontal;
        g.childAlignment = TextAnchor.UpperLeft;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = ListColumns;
        return gridRt;
    }

    /// <summary>격자 한 칸 (격자가 위치를 잡는 빈 칸) 안에 유닛 칸을 만든다.</summary>
    private static UnitListCell GridCell(RectTransform grid, MainMenuController c, int index, string prefix)
    {
        var slot = new GameObject("Slot_" + prefix + index, typeof(RectTransform));
        var slotRt = (RectTransform)slot.transform;
        slotRt.SetParent(grid, false);
        var cell = ListCell(slotRt, c, index, 0, 0, prefix.Length > 0);
        cell.slotRoot = slot;
        return cell;
    }

    /// <summary>[숙련도 N/5] · 목록 칸 [수련] 버튼 색</summary>
    private static readonly Color MasteryButtonColor = new Color(0.55f, 0.42f, 0.2f);

    /// <summary>유닛 상세 탭 줄 오른쪽: [숙련도 N/5] (누르면 숙련도 창)</summary>
    private static void BuildMasteryButton(RectTransform detail, MainMenuController c)
    {
        var rt = Box(detail, "MasteryButton", 376, 530, 200, 50, MasteryButtonColor, true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(btn.onClick, new UnityAction(c.OnClickMastery));
        c.masteryButtonText = Label(rt, "Label", "숙련도 0/5", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, 200, 50);
        c.masteryButton = btn;
    }

    /// <summary>
    /// 천하 지도 편성의 [내보내기] (12-27, 사용자: 위험한 버튼이라 [뒤로]에서 멀리): 유닛 그림 오른쪽 위의 작은 회색 버튼 + 확인 창.
    /// 확인 창의 처음 커서는 [취소].
    /// </summary>
    public static void AddFormationDismiss(FormationView v)
    {
        var info = (RectTransform)v.infoContent.transform;
        v.dismissButton = PanelButton(info, "DismissButton", "내보내기", 1752, 132, 108, 40, new Color(0.227f, 0.239f, 0.29f), 19, new UnityAction(v.OnClickDismiss));
        v.dismissButton.GetComponentInChildren<Text>().color = SoftTextColor;

        const float w = 680f, h = 360f;
        var shade = Box((RectTransform)v.transform, "DismissWindow", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.75f), false); // 뒤를 못 누르게
        var edge = PixelBox(shade, "Edge", (1920 - w) / 2f, (1080 - h) / 2f, w, h, new Color(0.54f, 0.35f, 0.31f));
        var win = PixelBox(edge, "Window", 4, 4, w - 8, h - 8, RowFillColor);
        v.dismissPicture = CroppedPicture(win, "Picture", 36, 36, 150, 150, 500f, 118f);
        v.dismissTitle = Label(win, "Title", "", 32, TextAnchor.MiddleLeft, Color.white, 212, 50, 440, 50);
        Label(win, "Warning", "다시 돌아오지 않고, 돈도 돌려받지 못해요.", 21, TextAnchor.MiddleLeft, new Color(1f, 0.6f, 0.525f), 212, 112, 440, 32);
        v.dismissGearNote = Label(win, "GearNote", "낀 아이템은 보관함으로 돌아와요.", 21, TextAnchor.MiddleLeft, SoftTextColor, 212, 148, 440, 32).gameObject;
        var cancel = PanelButton(win, "CancelButton", "취소", 36, 232, 290, 88, URButtonColor.Back, 30, new UnityAction(v.CloseDismiss));
        PanelButton(win, "YesButton", "내보내기", 346, 232, 290, 88, new Color(0.70f, 0.235f, 0.19f), 30, new UnityAction(v.OnClickDismissYes));
        URBuildUtil.AddKeyboardScope(shade.gameObject, cancel, new UnityAction(v.CloseDismiss));
        shade.gameObject.SetActive(false);
        v.dismissWindow = shade.gameObject;
    }

    /// <summary>연구소의 가운데 칸 (12-25): 숙련도 창과 같은 내용을 창 없이 칸 안에 놓는다. 켜고 끄는 것은 ResearchPanel이 한다.</summary>
    public static MasteryPanel BuildResearchMastery(RectTransform box, float w, float y)
    {
        var p = box.gameObject.AddComponent<MasteryPanel>();
        MasteryBody(box, p, w, 24f, y);
        return p;
    }

    /// <summary>숙련도 창 (GDD 21장 ③): 액티브 카드 3장 · 가진 병법서 · [해금] / [강화] · [닫기].</summary>
    private static MasteryPanel BuildMasteryPanel(RectTransform root)
    {
        var dim = Box(root, "MasteryPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.65f), false); // 뒤 클릭 막기
        var p = dim.gameObject.AddComponent<MasteryPanel>();
        const float w = 980f, h = 900f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        p.titleText = Label(win, "Title", "숙련도", 36, TextAnchor.MiddleCenter, Color.white, 0, 20, w, 54);
        p.titleText.supportRichText = true;
        Label(win, "Help", "병법서로 기술을 해금하고, 해금한 기술은 한 번씩 강화한다.", 22, TextAnchor.MiddleCenter,
            new Color(0.75f, 0.77f, 0.82f), 0, 76, w, 30);
        MasteryBody(win, p, w, 40f, 124f);

        UpgradeButton(win, p, w - 580f, h - 104f, 340f, 80f, 30);
        var b = Box(win, "CloseButton", w - 220f, h - 104f, 180f, 80f, new Color(0.4f, 0.4f, 0.45f), true);
        p.closeButton = b.gameObject.AddComponent<Button>();
        p.closeButton.targetGraphic = b.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(p.closeButton.onClick, new UnityAction(p.OnClickClose));
        Label(b, "Label", "닫기", 26, TextAnchor.MiddleCenter, Color.white, 0, 0, 180f, 80f);

        URBuildUtil.AddKeyboardScope(dim.gameObject, p.cards[0].button, p.OnClickClose);
        dim.gameObject.SetActive(false);
        return p;
    }

    /// <summary>액티브 카드 3장 · 가진 병법서 (높이 656). pad = 왼쪽 · 오른쪽 여백, y = 첫 카드 위치.</summary>
    private static void MasteryBody(RectTransform win, MasteryPanel p, float w, float pad, float y)
    {
        const float cardH = 196f, gap = 10f;
        p.cards = new SkillUpgradeCardView[3];
        for (int i = 0; i < p.cards.Length; i++)
            p.cards[i] = UpgradeCard(win, p, i, pad, y + i * (cardH + gap), w - pad * 2f, cardH);
        p.bookText = Label(win, "Books", "", 26, TextAnchor.MiddleLeft, Color.white, pad, y + 3 * (cardH + gap), 400, 40);
        p.bookText.supportRichText = true;
    }

    /// <summary>액티브 카드 하나 (눌러서 고른다): 편성의 스킬 카드처럼 빨간 이름 띠 + 설명. 띠 오른쪽 = 상태, 잠기면 큰 자물쇠.</summary>
    private static SkillUpgradeCardView UpgradeCard(RectTransform parent, MasteryPanel p, int index, float x, float y, float w, float h)
    {
        const float nameH = 44f, ring = 4f, gold = 3f, pad = 14f, stateW = 130f, lockW = 84f;
        var mark = Box(parent, "Selected_" + index, x - ring, y - ring, w + ring * 2f, h + ring * 2f, Color.white, true);
        mark.GetComponent<Image>().raycastTarget = false;
        var rt = Box(parent, "Skill_" + index, x, y, w, h, Color.clear, false);
        var card = rt.gameObject.AddComponent<SkillUpgradeCardView>();
        card.selectedMark = mark.gameObject;
        card.button = rt.gameObject.AddComponent<Button>();
        card.button.targetGraphic = rt.GetComponent<Image>();
        card.button.transition = Selectable.Transition.None;
        UnityEventTools.AddIntPersistentListener(card.button.onClick, p.OnClickCard, index);

        // 강화 완료의 황금 테두리: 카드 바탕에 깔고, 띠 · 설명 칸은 그만큼 안쪽에
        var done = Box(rt, "Done", 0, 0, w, h, card.doneColor, true);
        done.GetComponent<Image>().raycastTarget = false;
        card.doneMark = done.gameObject;
        float iw = w - gold * 2f, dh = h - nameH - gold * 2f;
        var nb = Box(rt, "NameBg", gold, gold, iw, nameH, ActiveColor, true);
        card.nameBg = nb.GetComponent<Image>();
        card.nameBg.raycastTarget = false;
        card.nameColor = ActiveColor;
        card.nameText = Label(nb, "Name", "", 26, TextAnchor.MiddleCenter, Color.white, stateW, 0, iw - stateW * 2f, nameH);
        card.nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
        card.energyText = Label(nb, "Energy", "", 20, TextAnchor.MiddleLeft, Color.white, pad, 0, stateW, nameH);
        card.stateText = Label(nb, "State", "", 20, TextAnchor.MiddleRight, Color.white, iw - stateW - pad, 0, stateW, nameH);
        var db = Box(rt, "DescBg", gold, gold + nameH, iw, dh, InnerColor, true);
        card.descBg = db.GetComponent<Image>();
        card.descBg.raycastTarget = false;
        card.descColor = InnerColor;
        card.descText = Label(db, "Desc", "", 20, TextAnchor.UpperLeft, Color.white, pad, 10, iw - pad * 2f - lockW, dh - 50); // 오른쪽은 자물쇠 자리
        card.descText.supportRichText = true;
        card.descText.lineSpacing = 1.15f;
        card.enhanceText = Label(db, "Enhance", "", 19, TextAnchor.MiddleLeft, Color.white, pad, dh - 38, iw - pad * 2f, 32);
        foreach (var t in new[] { card.descText, card.enhanceText }) // 긴 설명은 글자를 조금 줄여 칸 안에
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = t.fontSize;
        }
        card.lockIcon = LockMark(rt, w - gold - pad - 76f, nameH + (h - nameH - 76f) / 2f, 76, 76, 14, out _);
        return card;
    }

    /// <summary>[해금] · [강화] 버튼 (보라): 고른 카드에 할 수 있는 일 + 드는 병법서.</summary>
    public static void UpgradeButton(RectTransform parent, MasteryPanel p, float x, float y, float w, float h, int size)
    {
        var b = Box(parent, "UpgradeButton", x, y, w, h, URButtonColor.Upgrade, true);
        p.upgradeButton = b.gameObject.AddComponent<Button>();
        p.upgradeButton.targetGraphic = b.GetComponent<Image>();
        var cb = p.upgradeButton.colors;
        cb.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
        p.upgradeButton.colors = cb;
        UnityEventTools.AddPersistentListener(p.upgradeButton.onClick, new UnityAction(p.OnClickUpgrade));
        ActionLabels(b, w, h, size, out p.upgradeText, out p.upgradeCostText);
    }

    /// <summary>큰 버튼의 글 두 줄: 하는 일 (크게) + 값 (작게). 줄마다 자리가 정해져 있어 버튼을 벗어나지 않는다.</summary>
    public static void ActionLabels(RectTransform button, float w, float h, int size, out Text title, out Text note)
    {
        title = Label(button, "Label", "", size, TextAnchor.MiddleCenter, Color.white, 0, h * 0.13f, w, h * 0.44f);
        note = Label(button, "Note", "", Mathf.RoundToInt(size * 0.6f), TextAnchor.MiddleCenter, Color.white, 0, h * 0.58f, w, h * 0.28f);
    }

    /// <summary>해금 알림 창 (GDD 21장): 화면을 어둡게 + 가운데 창 (돌아가는 빛 · 유닛 그림 · "OO를 해금하였습니다" · [확인]).</summary>
    private static UnlockPopup BuildUnlockPopup(RectTransform root)
    {
        var dim = Box(root, "UnlockPopup", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.7f), false); // 뒤 클릭 막기
        var popup = dim.gameObject.AddComponent<UnlockPopup>();
        const float w = 720f, h = 640f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        popup.titleText = Label(win, "Title", "새 유닛 해금!", 40, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 24, w, 56);

        // 돌아가는 빛 (가운데 기준으로 돈다)
        var glowGo = new GameObject("Glow", typeof(RectTransform));
        var glow = (RectTransform)glowGo.transform;
        glow.SetParent(win, false);
        glow.anchorMin = glow.anchorMax = new Vector2(0f, 1f);
        glow.pivot = new Vector2(0.5f, 0.5f);
        glow.anchoredPosition = new Vector2(w / 2f, -250f);
        glow.sizeDelta = new Vector2(420f, 420f);
        for (int k = 0; k < 4; k++)
        {
            var ray = new GameObject("Ray" + k, typeof(RectTransform), typeof(Image));
            var rr = (RectTransform)ray.transform;
            rr.SetParent(glow, false);
            rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f);
            rr.sizeDelta = new Vector2(440f, 34f);
            rr.localRotation = Quaternion.Euler(0f, 0f, k * 45f);
            var ri = ray.GetComponent<Image>();
            ri.color = new Color(1f, 0.85f, 0.35f, 0.28f);
            ri.raycastTarget = false;
        }
        var disk = new GameObject("Disk", typeof(RectTransform), typeof(Image));
        var dr = (RectTransform)disk.transform;
        dr.SetParent(win, false);
        dr.anchorMin = dr.anchorMax = new Vector2(0f, 1f);
        dr.pivot = new Vector2(0.5f, 0.5f);
        dr.anchoredPosition = new Vector2(w / 2f, -250f);
        dr.sizeDelta = new Vector2(260f, 260f);
        var di = disk.GetComponent<Image>();
        di.sprite = rounded;
        di.type = Image.Type.Sliced;
        di.raycastTarget = false;
        popup.glow = glow;
        popup.glowImage = di;

        // 유닛 그림 (칸 안에 확대)
        const float ps = 240f;
        popup.anim = Portrait(win, (w - ps) / 2f, 250f - ps / 2f, ps, null);

        popup.messageText = Label(win, "Message", "", 34, TextAnchor.MiddleCenter, Color.white, 0, 410, w, 80);
        popup.messageText.supportRichText = true;
        popup.countText = Label(win, "Count", "", 22, TextAnchor.MiddleCenter, new Color(0.7f, 0.72f, 0.78f), 0, 494, w, 30);

        var ok = Box(win, "OkButton", (w - 240f) / 2f, h - 100f, 240, 64, new Color(0.3f, 0.6f, 0.35f), true);
        var okBtn = ok.gameObject.AddComponent<Button>();
        okBtn.targetGraphic = ok.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(okBtn.onClick, new UnityAction(popup.OnClickOk));
        Label(ok, "Label", "확인", 28, TextAnchor.MiddleCenter, Color.white, 0, 0, 240, 64);
        popup.okButton = okBtn;

        URBuildUtil.AddKeyboardScope(dim.gameObject, okBtn, null);
        dim.gameObject.SetActive(false);
        return popup;
    }

    /// <summary>지난 한 판 요약 창 (12-21): 화면을 어둡게 + 가운데 창 (제목 · 결과 한 줄 · 얻은 것 · [확인]).</summary>
    private static RunSummaryPanel BuildRunSummaryPanel(RectTransform root)
    {
        var dim = Box(root, "RunSummaryPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.7f), false); // 뒤 클릭 막기
        var p = dim.gameObject.AddComponent<RunSummaryPanel>();
        const float w = 900f, h = 560f;
        var win = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        p.titleText = Label(win, "Title", "지난 출정 결과", 40, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 0, 24, w, 56);
        p.resultText = Label(win, "Result", "", 30, TextAnchor.MiddleCenter, Color.white, 0, 96, w, 44);
        p.resultText.supportRichText = true;
        p.bodyText = Label(win, "Body", "", 28, TextAnchor.UpperLeft, Color.white, 80, 170, w - 160, 260);
        p.bodyText.supportRichText = true;
        p.bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        p.bodyText.lineSpacing = 1.3f;

        var ok = Box(win, "OkButton", (w - 240f) / 2f, h - 100f, 240, 64, new Color(0.3f, 0.6f, 0.35f), true);
        var okBtn = ok.gameObject.AddComponent<Button>();
        okBtn.targetGraphic = ok.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(okBtn.onClick, new UnityAction(p.OnClickOk));
        Label(ok, "Label", "확인", 28, TextAnchor.MiddleCenter, Color.white, 0, 0, 240, 64);
        p.okButton = okBtn;
        // 12-22: 메인 화면이 먼저 보이고 잠깐 뒤에 창이 튀어나온다 (그동안 뒤 버튼은 막힘)
        p.dim = dim.GetComponent<Image>();
        win.pivot = new Vector2(0.5f, 0.5f); // 가운데 기준으로 커지게
        win.anchoredPosition += new Vector2(w / 2f, -h / 2f);
        p.window = win;
        p.windowGroup = win.gameObject.AddComponent<CanvasGroup>();

        URBuildUtil.AddKeyboardScope(dim.gameObject, okBtn, null);
        dim.gameObject.SetActive(false);
        return p;
    }

    private static UnitListCell ListCell(RectTransform parent, MainMenuController c, int index, float x, float y, bool test)
    {
        var data = c.units[index];
        var rt = Box(parent, "Unit_" + index + "_" + data.unitName, x, y, CellSize, CellSize, new Color(0.22f, 0.23f, 0.3f), true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddIntPersistentListener(btn.onClick, test ? new UnityAction<int>(c.OnClickTestUnit) : c.OnClickListUnit, index);

        var cell = rt.gameObject.AddComponent<UnitListCell>();
        var sel = Box(rt, "SelectFrame", -4, -4, CellSize + 8, CellSize + 8, new Color(1f, 0.85f, 0.3f), true);
        sel.SetAsFirstSibling();
        // 선택 테두리가 칸 뒤에 보이도록 칸 안쪽을 한 번 더 덮는다
        var inner = Box(rt, "Inner", 3, 3, CellSize - 6, CellSize - 6, new Color(0.22f, 0.23f, 0.3f), true);
        inner.GetComponent<Image>().raycastTarget = false;
        var selImg = sel.GetComponent<Image>();
        selImg.raycastTarget = false;
        selImg.enabled = false;
        cell.selectFrame = selImg;

        cell.anim = Portrait(rt, 6, 6, CellSize - 12, data);

        // [추가] · [수련] (숙련도 창, 숙련도 버튼과 같은 색) 같은 폭 = 칸 폭의 2/3, 두 버튼을 칸 가운데에 맞춤 (12-21).
        // 고른 칸에만 보이고, 양옆 이웃 칸 아래 빈자리로 조금씩 넘어간다 (목록 왼쪽 여백 28이라 잘리지 않음)
        const float addW = CellSize * 2f / 3f, btnGap = 4f;
        const float masteryW = addW;
        const float pairX = (CellSize - (addW + btnGap + masteryW)) / 2f;
        var add = Box(rt, "AddButton", pairX, CellSize + 6, addW, 38, new Color(0.3f, 0.7f, 0.35f), true);
        var addBtn = add.gameObject.AddComponent<Button>();
        addBtn.targetGraphic = add.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(addBtn.onClick, new UnityAction(c.OnClickAdd));
        Label(add, "Label", "추가", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, addW, 38);
        add.gameObject.SetActive(false);
        cell.addButton = addBtn;
        var mas = Box(rt, "MasteryButton", pairX + addW + btnGap, CellSize + 6, masteryW, 38, MasteryButtonColor, true);
        var masBtn = mas.gameObject.AddComponent<Button>();
        masBtn.targetGraphic = mas.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(masBtn.onClick, new UnityAction(c.OnClickListMastery));
        Label(mas, "Label", "수련", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, masteryW, 38);
        mas.gameObject.SetActive(false);
        cell.masteryButton = masBtn;
        // 잠긴 장수: 칸 아래 여는 조건 (12-23)
        if (!test && data.isLeader)
        {
            cell.lockText = Label(rt, "LockText", "", 17, TextAnchor.UpperCenter, new Color(1f, 0.82f, 0.45f), (CellSize - CellStepX) / 2f, CellSize + 8, CellStepX, 30);
            cell.lockText.gameObject.SetActive(false);
        }
        return cell;
    }

    // 유닛 그림은 100x100 프레임 가운데에 작게(약 40%) 그려져 있다 → 확대하고 칸 밖은 잘라낸다
    private const float PortraitZoom = 2.4f;
    /// <summary>프레임에서 캐릭터 중심이 가운데보다 위에 있는 정도 (프레임 크기 비율)</summary>
    private const float PortraitCenterUp = 0.12f;
    /// <summary>프레임에서 발 위치 (위에서부터, 프레임 크기 비율)</summary>
    private const float PortraitFeet = 0.57f;

    /// <summary>
    /// 유닛 그림 Image + 애니메이터. size x size 칸 안에 확대해서 넣고 칸 밖은 잘라낸다.
    /// 첫 프레임을 미리 넣어둔다.
    /// </summary>
    private static UIFrameAnimator Portrait(RectTransform parent, float x, float y, float size, UnitData data)
    {
        var holder = Box(parent, "Portrait", x, y, size, size, Color.clear, false);
        holder.GetComponent<Image>().raycastTarget = false;
        holder.gameObject.AddComponent<RectMask2D>();
        float img = size * PortraitZoom;
        return PortraitImage(holder, (size - img) / 2f, (size - img) / 2f + img * PortraitCenterUp, img, data);
    }

    /// <summary>자르지 않는 유닛 그림. (x, y) = 그림 왼쪽 위, frameSize = 프레임 한 장 크기.</summary>
    private static UIFrameAnimator PortraitImage(RectTransform parent, float x, float y, float frameSize, UnitData data)
    {
        var rt = Box(parent, "Image", x, y, frameSize, frameSize, Color.white, false);
        var img = rt.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        var frames = data != null ? data.idleFrames : null;
        img.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
        img.enabled = img.sprite != null;
        var anim = rt.gameObject.AddComponent<UIFrameAnimator>();
        anim.target = img;
        return anim;
    }

    // ─────────────────────────────────────────────────────────────
    // 오른쪽: 고른 유닛 (출진 6 + 대기 4) + [캠페인] [PR] 버튼 (화면 x 1600~1920)
    // ─────────────────────────────────────────────────────────────

    private static void BuildSquadList(RectTransform root, MainMenuController c)
    {
        var panel = Box(root, "SquadList", 1600, 24, 296, 900, InnerColor, true);
        var titleColor = new Color(1f, 0.85f, 0.45f);
        c.battleCountText = Label(panel, "BattleTitle", "시작 부대  0 / 4", 24, TextAnchor.MiddleLeft, titleColor, 12, 8, 272, 32);
        c.reserveCountText = Label(panel, "ReserveTitle", "대기 2칸", 24, TextAnchor.MiddleLeft, titleColor, 12, 532, 272, 32);
        c.reserveCountText.supportRichText = true;
        Box(panel, "Divider", 8, 524, 280, 2, new Color(1f, 1f, 1f, 0.2f), false).GetComponent<Image>().raycastTarget = false;

        c.squadRows = new SquadRowView[SquadState.TotalSlots];
        for (int r = 0; r < SquadState.TotalSlots; r++)
        {
            float y = r < SquadState.BattleSlots ? 44 + r * 80 : 568 + (r - SquadState.BattleSlots) * 80;
            c.squadRows[r] = SquadRow(panel, c, r, 8, y);
        }

        // [캠페인] (천하 지도, 12-25: 처음부터 열림) · [PR] (이야기 전투) — 예전 [편성] 자리를 반씩
        Button ModeButton(string name, string label, float x, Color color, int size, UnityAction call, out Text text)
        {
            var rt = Box(root, name, x, 936, 140, 120, color, true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = rt.GetComponent<Image>();
            b.interactable = false;
            UnityEventTools.AddPersistentListener(b.onClick, call);
            text = Label(rt, "Label", label, size, TextAnchor.MiddleCenter, Color.white, 0, 0, 140, 120);
            text.supportRichText = true;
            return b;
        }
        c.campaignButton = ModeButton("CampaignButton", "캠페인", 1600, new Color(0.85f, 0.45f, 0.2f), 32, c.OnClickCampaign, out c.campaignButtonText);
        c.prButton = ModeButton("PrButton", "PR", 1756, new Color(0.55f, 0.3f, 0.7f), 44, c.OnClickPr, out _);
    }

    private static SquadRowView SquadRow(RectTransform parent, MainMenuController c, int row, float x, float y)
    {
        var rowColor = new Color(0.2f, 0.21f, 0.28f);
        var rt = Box(parent, "Row_" + row, x, y, 280, 76, rowColor, true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddIntPersistentListener(btn.onClick, c.OnClickSquadRow, row);
        var view = rt.gameObject.AddComponent<SquadRowView>();

        var sel = Box(rt, "SelectFrame", 0, 0, 280, 76, new Color(1f, 0.85f, 0.3f), true);
        var selImg = sel.GetComponent<Image>();
        selImg.raycastTarget = false;
        selImg.enabled = false;
        view.selectFrame = selImg;
        Box(rt, "Inner", 3, 3, 274, 70, rowColor, true).GetComponent<Image>().raycastTarget = false;

        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(rt, false);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = content.offsetMax = Vector2.zero;
        view.content = content.gameObject;

        view.anim = Portrait(content, 6, 4, 68, null);
        view.nameText = Label(content, "Name", "", 24, TextAnchor.MiddleLeft, Color.white, 80, 6, 120, 34);
        view.levelText = Label(content, "Level", "", 20, TextAnchor.MiddleLeft, new Color(0.8f, 0.8f, 0.85f), 80, 40, 120, 28);

        var remove = Box(content, "RemoveButton", 196, 14, 76, 48, new Color(0.8f, 0.25f, 0.2f), true);
        var rbtn = remove.gameObject.AddComponent<Button>();
        rbtn.targetGraphic = remove.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(rbtn.onClick, new UnityAction(c.OnClickRemove));
        Label(remove, "Label", "해제", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 76, 48);
        remove.gameObject.SetActive(false);
        view.removeButton = remove.gameObject;

        content.gameObject.SetActive(false);
        view.lockedText = Label(rt, "Locked", "잠긴 칸", 20, TextAnchor.MiddleCenter, new Color(0.45f, 0.46f, 0.52f), 0, 0, 280, 76);
        view.lockedText.raycastTarget = false;
        view.lockedText.gameObject.SetActive(false);
        return view;
    }

    // ─────────────────────────────────────────────────────────────
    // 편성 화면 (메인 화면 위에 켜지는 패널, 처음엔 꺼져 있음)
    // ─────────────────────────────────────────────────────────────

    // 출진 칸: 유닛 발 자리 (화면 좌표, y는 아래로). 0~2 = 전열(오른쪽 줄), 3~5 = 후열(왼쪽 줄)
    private static readonly Vector2[] BattleSlotFeet =
    {
        new Vector2(1110, 290), new Vector2(1030, 465), new Vector2(950, 640), // 전열 B, D, F
        new Vector2(770, 290), new Vector2(690, 465), new Vector2(610, 640),   // 후열 A, C, E
    };
    // 위쪽 줄부터 그려야 아래 줄 유닛이 앞에 보인다
    private static readonly int[] BattleSlotDrawOrder = { 3, 0, 4, 1, 5, 2 };

    /// <summary>대기 칸 한 변 · 칸 사이 (왼쪽 위 x = BenchX)</summary>
    private const float BenchSize = 132f, BenchStep = 144f, BenchX = 52f;
    /// <summary>대기 칸 k번째의 자리 (두 칸씩 한 줄, y = 첫 줄)</summary>
    public static Vector2 BenchPos(int k, float y) => new Vector2(BenchX + k % 2 * BenchStep, y + k / 2 * BenchStep);

    // 편성 화면 색 (12-27: 전투 화면 · 시설 화면과 같은 모양)
    private static readonly Color ScreenBgColor = new Color(0.16f, 0.15f, 0.19f);
    private static readonly Color TopBarColor = new Color(0.11f, 0.106f, 0.14f);
    private static readonly Color SideColor = new Color(0.2f, 0.21f, 0.26f);
    private static readonly Color RowFillColor = new Color(0.114f, 0.122f, 0.157f);
    private static readonly Color RowEdgeColor = new Color(0.27f, 0.28f, 0.34f);
    private static readonly Color BorderColor = new Color(0.35f, 0.37f, 0.44f);
    private static readonly Color TitleColor = new Color(1f, 0.85f, 0.45f);
    private static readonly Color SoftTextColor = new Color(0.71f, 0.74f, 0.8f);
    private static readonly Color SkillTileColor = new Color(0.17f, 0.227f, 0.376f), InnateTileColor = new Color(0.14f, 0.337f, 0.314f),
        GearTileColor = new Color(0.29f, 0.216f, 0.41f), LeaderTileColor = new Color(0.353f, 0.29f, 0.125f);
    /// <summary>편성 화면 능력치 칸 자리 (열, 줄). StatOrder 순서: HP, 공격, 방어, 명중, 회피, 치명, 가드, 속도.</summary>
    private static readonly Vector2Int[] FormationStatCells =
    {
        new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), // HP 공격 방어
        new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(0, 3), // 명중 회피 치명
        new Vector2Int(1, 3), new Vector2Int(1, 1),                       // 가드 속도
    };
    private static readonly Color StatNameColor = new Color(0.8f, 0.8f, 0.85f);
    private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.12f);

    private const string FieldPath = "Assets/Art/UI/UR_FormationField.png";
    private const string DashedRowPath = "Assets/Art/UI/UR_DashedRow.png";
    private const string DashedCellPath = "Assets/Art/UI/UR_DashedCell.png";
    private const string LeaderIconPath = "Assets/Art/UI/UR_IconRecruit.png";

    /// <summary>아이템 줄의 그림 (GearKind 순서, 첫 칸 = 없음): 효과를 알아볼 수 있는 그림을 빌려 쓴다. 아이템마다 그림을 그리면 여기만 바꾼다.</summary>
    private static readonly string[] GearPictures =
    {
        null,
        "Skills/UR_Skill_Defend", "Stats/NSWM_Mono_Defense", "Stats/NSWM_Mono_Attack", "Stats/NSWM_Mono_AttackSpeed", "Stats/NSWM_Mono_Accuracy", // 방패 갑옷 숫돌 가죽신 매의 깃
        "Stats/NSWM_Mono_Evasion", "Stats/NSWM_Mono_Critical", "Items/UR_Item_Herb", "Items/UR_Item_Rice", "Skills/UR_Skill_Weapon_Axe",            // 짚 망토 맹수 이빨 약주머니 군량 자루 쇠망치
        "Items/UR_Item_Drum", "Stats/NSWM_Mono_HP",                                                                                               // 대열 깃발 배수진 부적
        "Skills/UR_Skill_Weapon_Axe", "Skills/UR_Skill_Weapon_Spear", "Skills/UR_Skill_Weapon_Bow", "Stats/NSWM_Mono_Defense",                    // 두목의 도끼 진응의 비차 장임의 강궁 엄안의 투구
        "Skills/UR_Skill_Defend", "Stats/NSWM_Mono_HP", "Skills/UR_Skill_Defend", "Stats/NSWM_Mono_AttackSpeed",                                  // 관문 방책 낙성의 인장 철벽 방패 조홍의 백마
        "Stats/NSWM_Mono_Accuracy", "Stats/NSWM_Mono_AttackSpeed",                                                                                // 외눈 안대 질풍 안장
    };

    /// <summary>편성 칸의 HP 바 (검은 바탕 + 초록 채움, 채움은 왼쪽 기준으로 가로 크기 조절).</summary>
    private static void FormationHpBar(RectTransform parent, FormationSlotView slot, float x, float y, float w, float h)
    {
        var back = Box(parent, "HpBar", x, y, w, h, new Color(0f, 0f, 0f, 0.75f), false);
        back.GetComponent<Image>().raycastTarget = false;
        var fill = Box(back, "Fill", 2, 2, w - 4, h - 4, new Color(0.35f, 0.85f, 0.35f), false);
        fill.GetComponent<Image>().raycastTarget = false;
        slot.hpRoot = back.gameObject;
        slot.hpFill = fill;
        back.gameObject.SetActive(false);
    }

    /// <summary>편성 칸 상태 글 (회복소 남은 턴 등). 처음엔 비어 있다.</summary>
    private static Text SlotStatus(RectTransform parent, float x, float y, float w, float h)
    {
        var t = Label(parent, "Status", "", 20, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.45f), x, y, w, h);
        t.gameObject.AddComponent<Outline>().effectColor = Color.black;
        return t;
    }

    // ── 편성 화면의 모양: 네 귀퉁이가 파인 판 (전투 화면의 카드와 같은 그림) ──

    private static Sprite cardShape, orbSprite, ringSprite, floorShadow;

    private static void PrepareFormationSprites()
    {
        cardShape = URBattleSceneBuilder.CardShapeSprite();
        orbSprite = URBattleSceneBuilder.OrbSprite();
        ringSprite = URBattleSceneBuilder.FloorRingSprite();
        floorShadow = URBattleSceneBuilder.FloorShadowSprite();
    }

    private static RectTransform PixelBox(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var rt = Box(parent, name, x, y, w, h, color, false);
        var img = rt.GetComponent<Image>();
        img.sprite = cardShape;
        img.type = Image.Type.Sliced;
        return rt;
    }

    /// <summary>글자 버튼. 모서리는 지도 · 시설의 버튼과 같은 둥근 모양 (12-27, 사용자).</summary>
    private static Button PanelButton(RectTransform parent, string name, string label, float x, float y, float w, float h, Color color, int size, UnityAction onClick)
    {
        var rt = Box(parent, name, x, y, w, h, color, true);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(b.onClick, onClick);
        Label(rt, "Label", label, size, TextAnchor.MiddleCenter, Color.white, 0, 0, w, h);
        return b;
    }

    /// <summary>그림만 있는 칸 (누를 수 없음).</summary>
    private static Image Picture(RectTransform parent, string name, Sprite sprite, float x, float y, float w, float h, Color color)
    {
        var img = Box(parent, name, x, y, w, h, color, false).GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>칸 밖은 잘리는 유닛 그림. frame = 프레임 한 장 크기, feetY = 칸 안에서 발이 닿는 높이.</summary>
    private static UIFrameAnimator CroppedPicture(RectTransform parent, string name, float x, float y, float w, float h, float frame, float feetY)
    {
        var mask = Box(parent, name, x, y, w, h, Color.clear, false);
        mask.GetComponent<Image>().raycastTarget = false;
        mask.gameObject.AddComponent<RectMask2D>();
        // 발 위치에 놓은 빈 부모: 말 탄 유닛은 이걸 줄여서 머리가 잘리지 않게 한다
        var zoom = Box(mask, "Zoom", w / 2f, feetY, 0, 0, Color.clear, false);
        zoom.GetComponent<Image>().raycastTarget = false;
        var anim = PortraitImage(zoom, -frame / 2f, -frame * PortraitFeet, frame, null);
        anim.zoom = zoom;
        anim.tallArt = TallArtPaths.Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).Where(t => t != null).ToArray();
        return anim;
    }

    /// <summary>다른 유닛보다 키가 훨씬 큰 그림 (말 탄 유닛). 네모 칸 안에서는 줄여서 보여 준다.</summary>
    private static readonly string[] TallArtPaths = { "Assets/Art/Units/Lancer-Idle.png", "Assets/Art/Units/Orc rider-Idle.png" };

    private static Text OutlinedLabel(RectTransform parent, string name, string value, int size, TextAnchor align, Color color, float x, float y, float w, float h)
    {
        var t = Label(parent, name, value, size, align, color, x, y, w, h);
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = Color.black;
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    /// <summary>글이 길면 두 줄로 줄여 칸 안에 맞춘다.</summary>
    private static void Fit(Text t, int min)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = t.fontSize;
    }

    // 화면 자리 (1920 × 1080): 위 막대 80 / 왼쪽 위 전장 / 왼쪽 아래 두 줄로 3칸씩 / 오른쪽 정보
    private const float FieldX = 24f, FieldY = 96f, FieldW = 1352f, FieldH = 636f;
    private const float RowW = 670f, RowH = 92f, LeftRowX = 24f, RightRowX = 706f;
    private static readonly float[] RowY = { 764f, 862f, 960f };
    /// <summary>오른쪽 정보 판 · 그 안쪽 여백까지 뺀 자리</summary>
    private const float SideX = 1400f, SideY = 96f, SideW = 496f, SideH = 960f, InX = 1424f, InW = 448f;
    /// <summary>위 막대의 [부대 N] · [아군] [적군] 자리</summary>
    public const float TabX = 170f, TabY = 14f, TabW = 224f, TabH = 52f;

    private static FormationView BuildFormation(RectTransform root)
    {
        PrepareFormationSprites();
        var panelRt = Box(root, "FormationPanel", 0, 0, 1920, 1080, ScreenBgColor, false);
        var v = panelRt.gameObject.AddComponent<FormationView>();

        Box(panelRt, "TopBar", 0, 0, 1920, 80, TopBarColor, false).GetComponent<Image>().raycastTarget = false;
        Label(panelRt, "Title", "편성", 40, TextAnchor.MiddleLeft, TitleColor, 30, 10, 130, 60);
        // 전투 전 정비 · 전투 중 보기에서만: [아군] [적군] (지도에서는 이 자리에 [부대 N])
        v.toggleOnColor = URButtonColor.Selected;
        v.toggleOffColor = URButtonColor.Unselected;
        v.allyButton = PanelButton(panelRt, "AllyButton", "아군", TabX, TabY, TabW, TabH, v.toggleOnColor, 26, new UnityAction(v.OnClickAlly));
        v.enemyButton = PanelButton(panelRt, "EnemyButton", "적군", TabX + TabW + 12f, TabY, TabW, TabH, v.toggleOffColor, 26, new UnityAction(v.OnClickEnemy));
        v.allyButton.gameObject.SetActive(false); // FormationView.Open이 켠다
        v.enemyButton.gameObject.SetActive(false);

        BuildFormationField(panelRt, v);
        BuildFormationSkills(panelRt, v);

        Box(panelRt, "Side", SideX, SideY, SideW, SideH, SideColor, true).GetComponent<Image>().raycastTarget = false;
        BuildFormationInfo(panelRt, v);
        BuildFormationTraits((RectTransform)v.infoContent.transform, v);

        // 버튼: [뒤로]는 늘 오른쪽 판의 왼쪽 아래 (12-27 규칙), 큰 버튼은 그 오른쪽. 어느 것이 보일지는 FormationView.Open이 정한다
        const float by = 928f, bh = 104f, backW = 130f;
        v.hintText = Label(panelRt, "Hint", "", 20, TextAnchor.MiddleLeft, new Color(1f, 0.6f, 0.5f), InX, by - 34f, InW, 28);
        v.backButton = PanelButton(panelRt, "BackButton", "뒤로", InX, by, backW, bh, URButtonColor.Back, 30, new UnityAction(v.OnClickBack));
        v.startButton = PanelButton(panelRt, "StartButton", "시작", InX + backW + 14f, by, InW - backW - 14f, bh, URButtonColor.Go, 36, new UnityAction(v.OnClickStart));
        v.startButton.interactable = false; // 열 때 FormationView가 정한다
        v.confirmButton = PanelButton(panelRt, "ConfirmButton", "확인", InX, by, InW, bh, URButtonColor.Confirm, 36, new UnityAction(v.OnClickBack));
        v.confirmButton.gameObject.SetActive(false);

        // 드래그 중 손에 들린 그림
        var ghost = Box(panelRt, "DragGhost", 0, 0, 480, 480, new Color(1f, 1f, 1f, 0.8f), false);
        ghost.pivot = new Vector2(0.5f, 0.5f);
        var gImg = ghost.GetComponent<Image>();
        gImg.preserveAspect = true;
        gImg.raycastTarget = false;
        ghost.gameObject.SetActive(false);
        v.dragGhost = gImg;

        SetFormationNavigation(v);

        // 키보드 범위: 처음 커서 = 처음 보여주는 유닛 칸 (FormationView가 열 때 정함), Esc = 내려놓기 / 닫기
        URBuildUtil.AddKeyboardScope(panelRt.gameObject, null, new UnityAction(v.OnKeyboardCancel));

        panelRt.gameObject.SetActive(false);
        return v;
    }

    /// <summary>왼쪽 위: 어둡게 깐 전장 그림 위에 출진 6칸 (발밑 타원) · 왼쪽에 대기 칸.</summary>
    private static void BuildFormationField(RectTransform panel, FormationView v)
    {
        // 전장 그림: 평원 배경을 어둡게 하고 왼쪽 (대기 칸 자리)을 더 어둡게 한 1352 × 636 한 장
        Picture(panel, "Field", URCampaignMapArt.Import(FieldPath, false), FieldX, FieldY, FieldW, FieldH, Color.white);

        var soft = new Color(0.875f, 0.886f, 0.925f);
        v.backRowLabel = OutlinedLabel(panel, "BackRowLabel", "후열", 26, TextAnchor.MiddleCenter, soft, 790, 112, 120, 40).rectTransform;
        v.frontRowLabel = OutlinedLabel(panel, "FrontRowLabel", "전열", 26, TextAnchor.MiddleCenter, soft, 1130, 112, 120, 40).rectTransform;
        v.mirrorSumX = BattleSlotFeet[0].x + BattleSlotFeet[5].x; // 좌우 반전 기준: 사선이 그대로 뒤집힌다

        v.slots = new FormationSlotView[SquadState.TotalSlots];
        const float slotW = 220f, above = 150f, slotH = 212f, frame = 540f; // 그림 5.4배
        foreach (int i in BattleSlotDrawOrder)
        {
            var c = BattleSlotFeet[i];
            var rt = Box(panel, "Slot_" + (i < 3 ? "Front" : "Back") + (i % 3), c.x - slotW / 2f, c.y - above, slotW, slotH, Color.clear, false);
            var slot = rt.gameObject.AddComponent<FormationSlotView>();
            URBuildUtil.MakeSelectable(rt.gameObject); // 키보드: 커서 = 정보 보기, 스페이스 = 집기 · 놓기
            slot.owner = v;
            slot.slotIndex = i;
            Picture(rt, "Floor", floorShadow, (slotW - 184f) / 2f, above - 32f, 184, 64, Color.white);
            slot.frame = Picture(rt, "Ring", ringSprite, (slotW - 184f) / 2f, above - 32f, 184, 64, Color.clear);
            slot.normalColor = Color.clear;
            slot.anim = PortraitImage(rt, (slotW - frame) / 2f, above - frame * PortraitFeet, frame, null);
            v.slots[i] = slot;
        }
        // 이름표는 모든 유닛 그림 위에: 이름 · 레벨 / HP 바 (다쳤을 때만) / 상태 (상처 · 쓰러짐 · 회복소)
        foreach (int i in BattleSlotDrawOrder)
        {
            var c = BattleSlotFeet[i];
            var slot = v.slots[i];
            slot.plate = Box(panel, "Plate_" + i, c.x - 130, c.y + 32, 260, 60, Color.clear, false);
            slot.plate.GetComponent<Image>().raycastTarget = false;
            slot.showLevel = true;
            slot.nameText = OutlinedLabel(slot.plate, "Name", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 260, 28);
            slot.nameText.supportRichText = true;
            FormationHpBar(slot.plate, slot, 70, 29, 120, 9);
            slot.statusText = SlotStatus(slot.plate, 190, 24, 110, 24); // HP 바 오른쪽 (아래로 내리면 다음 줄 유닛 머리를 가린다)
        }

        // 대기 칸: 두 칸씩 (지도에서는 앞 두 칸만 열려 있고, 아래 자리에 공용 대기 칸이 들어온다)
        v.reserveLabel = OutlinedLabel(panel, "ReserveLabel", "대기", 24, TextAnchor.MiddleLeft, soft, BenchX, 114, 200, 36).gameObject;
        for (int k = 0; k < SquadState.ReserveSlots; k++)
        {
            int i = SquadState.BattleSlots + k;
            var p = BenchPos(k, 156f);
            v.slots[i] = BenchSlot(panel, v, "Slot_Reserve" + k, p.x, p.y, i);
        }
    }

    /// <summary>네모난 대기 칸 하나 (부대의 대기 칸, 지도 편성의 공용 대기 칸). 이름은 칸 안 아래.</summary>
    public static FormationSlotView BenchSlot(RectTransform panel, FormationView v, string name, float x, float y, int index)
    {
        const float s = BenchSize;
        var rt = Box(panel, name, x, y, s, s, Color.clear, false);
        var slot = rt.gameObject.AddComponent<FormationSlotView>();
        URBuildUtil.MakeSelectable(rt.gameObject);
        slot.owner = v;
        slot.slotIndex = index;
        slot.frame = PixelBox(rt, "Border", 0, 0, s, s, BorderColor).GetComponent<Image>();
        slot.frame.raycastTarget = false;
        slot.normalColor = BorderColor;
        PixelBox(rt, "Inner", 4, 4, s - 8, s - 8, new Color(0.1f, 0.11f, 0.145f)).GetComponent<Image>().raycastTarget = false;
        slot.anim = CroppedPicture(rt, "Portrait", 6, 6, s - 12, 92, 360f, 84f);
        FormationHpBar(rt, slot, 14, 94, s - 28, 8);
        slot.nameText = Label(rt, "Name", "", 19, TextAnchor.MiddleCenter, Color.white, 6, 101, s - 12, 24);
        Fit(slot.nameText, 14);
        slot.statusText = SlotStatus(rt, 0, 8, s, s - 16); // 칸 위쪽: 회복소 · 쓰러짐 · 상처, 잠긴 칸은 가운데
        return slot;
    }

    /// <summary>
    /// 편성 칸의 방향키 이동을 직접 정한다 (칸이 사선으로 놓여 있어 자동 이동이 어긋남). 아군 보기 기준.
    ///   출진: ↑↓ = 같은 열의 위·아래 칸, ← = 후열 / → = 전열 (전열에서 → = 오른쪽 아래 큰 버튼, FormationView가 정함)
    ///   맨 윗줄에서 ↑ = [아군] (지도는 [부대 1]), 맨 아랫줄에서 ↓ = 기술 줄, 후열에서 ← = 대기 칸
    /// 적군 보기(좌우 반전)에서는 FormationView가 ←→를 바꿔 끼운다. 기술 줄 · 버튼은 유니티의 자동 이동을 쓴다.
    /// </summary>
    private static void SetFormationNavigation(FormationView v)
    {
        Selectable S(int i) => v.slots[i].GetComponent<Selectable>();
        Selectable top = v.allyButton, left = v.activeCards[0].button, right = v.passiveCards[0].button;
        int rb = SquadState.BattleSlots; // 대기 첫 칸 번호

        for (int lane = 0; lane < 3; lane++)
        {
            int f = lane, b = 3 + lane;
            Explicit(S(f), lane > 0 ? S(f - 1) : top, lane < 2 ? S(f + 1) : right, S(b), null);
            Explicit(S(b), lane > 0 ? S(b - 1) : top, lane < 2 ? S(b + 1) : left, S(lane == 0 ? rb + 1 : rb + 3), S(f));
        }
        for (int k = 0; k < SquadState.ReserveSlots; k++)
            Explicit(S(rb + k), k < 2 ? top : S(rb + k - 2), k < 2 ? S(rb + k + 2) : left, k % 2 == 1 ? S(rb + k - 1) : null, k % 2 == 0 ? S(rb + k + 1) : S(k == 1 ? 3 : 4));
    }

    private static void Explicit(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (s == null) return;
        var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        s.navigation = nav;
    }

    /// <summary>능력치 아래: 고른 유닛의 특성 3칸 + 설명 (마우스를 올렸을 때).</summary>
    private static void BuildFormationTraits(RectTransform content, FormationView v)
    {
        v.traitChips = new TraitChipView[TraitTable.MaxTraits];
        const float gap = 8f;
        float w = (InW - gap * (v.traitChips.Length - 1)) / v.traitChips.Length;
        for (int i = 0; i < v.traitChips.Length; i++)
        {
            var rt = PixelBox(content, "Trait_" + i, InX + i * (w + gap), 770, w, 44, new Color(0.36f, 0.3f, 0.5f)); // 마우스 감지를 위해 raycastTarget 켜둠
            var chip = rt.gameObject.AddComponent<TraitChipView>();
            URBuildUtil.MakeSelectable(rt.gameObject); // 키보드 커서가 오면 설명
            chip.owner = v;
            chip.label = Label(rt, "Label", "-", 21, TextAnchor.MiddleCenter, Color.white, 6, 0, w - 12, 44);
            Fit(chip.label, 14);
            v.traitChips[i] = chip;
        }
        v.traitDescText = Label(content, "TraitDesc", "", 19, TextAnchor.UpperLeft, SoftTextColor, InX, 822, InW, 72);
        v.traitDescText.supportRichText = true;
        Fit(v.traitDescText, 14);
    }

    /// <summary>오른쪽: 큰 그림 · 이름 · 레벨 · 경험치 · 약점 · 능력치 (자리는 화면 좌표 그대로).</summary>
    private static void BuildFormationInfo(RectTransform panel, FormationView v)
    {
        var content = Box(panel, "Info", 0, 0, 1920, 1080, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        v.infoContent = content.gameObject;

        PixelBox(content, "PictureBox", InX, 120, InW, 270, new Color(0.13f, 0.137f, 0.173f)).GetComponent<Image>().raycastTarget = false;
        v.picture = CroppedPicture(content, "Picture", InX + 4, 124, InW - 8, 262, 1000f, 236f);
        var cost = PixelBox(content, "CostBadge", 1440, 134, 56, 50, new Color(0.937f, 0.416f, 0.298f));
        cost.GetComponent<Image>().raycastTarget = false;
        v.costText = Label(cost, "Cost", "0", 32, TextAnchor.MiddleCenter, new Color(0.1f, 0.06f, 0.06f), 0, 0, 56, 50);
        v.originText = OutlinedLabel(content, "Origin", "", 18, TextAnchor.MiddleLeft, SoftTextColor, InX + 16, 354, InW - 32, 26);

        v.nameText = Label(content, "Name", "", 38, TextAnchor.MiddleLeft, Color.white, InX, 402, 340, 54);
        Fit(v.nameText, 24);
        v.levelText = Label(content, "Level", "", 30, TextAnchor.MiddleRight, Color.white, InX + InW - 110, 404, 110, 54);

        var expBack = Box(content, "ExpBar", InX, 462, InW, 20, new Color(0.08f, 0.082f, 0.106f), false);
        expBack.GetComponent<Image>().raycastTarget = false;
        var fill = Box(expBack, "Fill", 3, 3, InW - 6, 14, new Color(0.435f, 0.84f, 0.353f), false).GetComponent<Image>();
        fill.sprite = white;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.raycastTarget = false;
        v.expFill = fill;
        v.expText = OutlinedLabel(expBack, "Text", "0 / 100", 16, TextAnchor.MiddleCenter, Color.white, 0, 0, InW, 20);

        v.classText = Label(content, "Class", "-", 22, TextAnchor.MiddleLeft, new Color(0.875f, 0.886f, 0.925f), InX, 492, 128, 40);
        Fit(v.classText, 14); // 병과가 둘이고 약점도 둘이면 자리가 좁다
        v.weaknessText = Label(content, "Weakness", "-", 22, TextAnchor.MiddleRight, SoftTextColor, InX + 130, 492, InW - 130, 40);
        v.weaknessText.supportRichText = true;

        Picture(content, "Divider1", null, InX, 542, InW, 2, DividerColor);
        v.statValues = new Text[UnitDetailView.StatOrder.Length];
        for (int i = 0; i < UnitDetailView.StatOrder.Length; i++)
        {
            var cell = FormationStatCells[i];
            float x = InX + cell.x * 236f, y = 556 + cell.y * 46f;
            var icon = i == UnitDetailView.GuardStatIndex ? URUnitDataBuilder.LoadSkillIcon("Defend") : LoadIcon(StatIconFiles[i]);
            Picture(content, "StatIcon_" + i, icon, x, y + 4, 30, 30, icon != null ? Color.white : NoIconColor).preserveAspect = icon != null;
            Label(content, "StatName_" + i, UnitDetailView.StatShortNames[i], 21, TextAnchor.MiddleLeft, new Color(0.66f, 0.69f, 0.75f), x + 42, y, 70, 38);
            v.statValues[i] = Label(content, "StatValue_" + i, "0", 26, TextAnchor.MiddleRight, Color.white, x + 92, y, 120, 38);
        }
        Picture(content, "Divider2", null, InX, 752, InW, 2, DividerColor);
    }

    /// <summary>왼쪽 아래: 기술 3줄, 그 오른쪽에 고유 · 아이템 · 리더 효과. 자세한 설명은 마우스를 올린 줄 바로 위에.</summary>
    private static void BuildFormationSkills(RectTransform panel, FormationView v)
    {
        var content = Box(panel, "Skills", 0, 0, 1920, 1080, Color.clear, false); // 자리는 화면 좌표 그대로
        content.GetComponent<Image>().raycastTarget = false;
        v.skillContent = content.gameObject;

        Label(content, "SkillTitle", "기술", 22, TextAnchor.MiddleLeft, TitleColor, LeftRowX + 6, 733, 300, 30);
        v.rightTitle = Label(content, "RightTitle", "고유 · 아이템", 22, TextAnchor.MiddleLeft, TitleColor, RightRowX + 6, 733, 500, 30);
        v.rowY = RowY;
        v.guardIcon = URUnitDataBuilder.LoadSkillIcon("Defend");
        v.weaponIcons = System.Enum.GetNames(typeof(WeaponType)).Select(n => URUnitDataBuilder.LoadSkillIcon("Weapon_" + n)).ToArray();

        v.activeCards = new FormationSkillCard[3];
        v.passiveCards = new FormationSkillCard[3];
        for (int i = 0; i < 3; i++)
        {
            v.activeCards[i] = SkillRow(content, v, "Active_" + i, LeftRowX, RowY[i], SkillTileColor, RowEdgeColor, Color.white, 3);
            v.passiveCards[i] = SkillRow(content, v, "Passive_" + i, RightRowX, RowY[i], InnateTileColor, RowEdgeColor, new Color(0.5f, 0.815f, 0.77f), 0);
        }
        v.gearCard = GearRow(content, v, RightRowX, RowY[1]);
        v.gearCard.gameObject.SetActive(false); // FormationView가 켠다
        v.leaderCard = SkillRow(content, v, "Leader", RightRowX, RowY[2], LeaderTileColor, new Color(0.54f, 0.455f, 0.204f), TitleColor, 0);
        v.leaderCard.icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LeaderIconPath);
        v.leaderCard.gameObject.SetActive(false);

        const float tipH = 150f;
        var tip = PixelBox(content, "SkillTip", LeftRowX, RowY[0] - tipH - 6f, RowW, tipH, Color.white);
        tip.GetComponent<Image>().raycastTarget = false;
        PixelBox(tip, "Fill", 3, 3, RowW - 6, tipH - 6, new Color(0.075f, 0.08f, 0.11f)).GetComponent<Image>().raycastTarget = false;
        v.skillTipTitle = Label(tip, "Title", "", 24, TextAnchor.MiddleLeft, TitleColor, 20, 12, RowW - 40, 32);
        v.skillTipText = Label(tip, "Text", "", 20, TextAnchor.UpperLeft, new Color(0.9f, 0.91f, 0.95f), 20, 50, RowW - 40, tipH - 60);
        Fit(v.skillTipText, 14);
        tip.gameObject.SetActive(false);
        v.skillTip = tip;
    }

    /// <summary>한 줄의 바탕: 테두리 + 어두운 안쪽 + 왼쪽 그림 칸.</summary>
    private static void RowBack(RectTransform row, Color edge, Color tileColor, out Image frame, out Image tile, out Image icon)
    {
        frame = PixelBox(row, "Frame", 0, 0, RowW, RowH, edge).GetComponent<Image>();
        frame.raycastTarget = false;
        PixelBox(row, "Fill", 3, 3, RowW - 6, RowH - 6, RowFillColor).GetComponent<Image>().raycastTarget = false;
        tile = Picture(row, "Tile", null, 3, 3, 78, RowH - 6, tileColor);
        icon = Picture(row, "Icon", null, 6, 10, 72, 72, Color.white);
        icon.preserveAspect = true;
    }

    /// <summary>글 세 칸: 이름 · 오른쪽 위 꼬리표 · 효과 (짧으면 한 줄, 길면 두 줄).</summary>
    private static void RowTexts(RectTransform row, out Text name, out Text tag, out Text desc)
    {
        name = Label(row, "Name", "", 25, TextAnchor.MiddleLeft, Color.white, 98, 4, 380, 32);
        tag = Label(row, "Tag", "", 18, TextAnchor.MiddleRight, Color.white, RowW - 178, 5, 160, 32);
        desc = Label(row, "Desc", "", 18, TextAnchor.MiddleLeft, SoftTextColor, 98, 36, RowW - 98 - 16, 50); // 두 줄이어도 줄지 않고 이름과 떨어지는 높이
        Fit(desc, 16);
    }

    private static Button RowButton(RectTransform row)
    {
        var b = row.gameObject.AddComponent<Button>();
        b.targetGraphic = row.GetComponent<Image>();
        b.transition = Selectable.Transition.None; // 커서가 온 줄은 테두리가 밝아진다
        return b;
    }

    private static FormationSkillCard SkillRow(RectTransform parent, FormationView v, string name, float x, float y, Color tileColor, Color edge, Color tagColor, int orbs)
    {
        var rt = Box(parent, name, x, y, RowW, RowH, Color.clear, false);
        var card = rt.gameObject.AddComponent<FormationSkillCard>();
        card.owner = v;
        card.button = RowButton(rt);
        RowBack(rt, edge, tileColor, out card.frame, out card.tile, out card.icon);
        RowTexts(rt, out card.nameText, out card.tagText, out card.descText);
        card.frameColor = edge;
        card.tileColor = tileColor;
        card.tagColor = tagColor;
        card.descColor = SoftTextColor;
        card.orbs = new Image[orbs];
        for (int i = 0; i < orbs; i++)
        {
            card.orbs[i] = Picture(rt, "Orb_" + i, orbSprite, RowW - 40 - i * 26, 10, 22, 22, Color.white);
            card.orbs[i].gameObject.SetActive(false);
        }
        var lockImg = Picture(rt, "Lock", lockSprite, 26, 26, 34, 41, new Color(0.9f, 0.9f, 0.94f));
        lockImg.gameObject.SetActive(false);
        card.lockRoot = lockImg.gameObject;
        return card;
    }

    /// <summary>편성의 장착 아이템 줄. 비어 있으면 점선 + 더하기. 지도의 편성에서는 누르면 보관함이 열린다.</summary>
    private static GearSlotView GearRow(RectTransform parent, FormationView v, float x, float y)
    {
        var rt = Box(parent, "GearCard", x, y, RowW, RowH, Color.clear, false);
        var s = rt.gameObject.AddComponent<GearSlotView>();
        s.owner = v;
        s.button = RowButton(rt);
        UnityEventTools.AddPersistentListener(s.button.onClick, new UnityAction(v.OnClickGear));

        var filled = Box(rt, "Filled", 0, 0, RowW, RowH, Color.clear, false);
        filled.GetComponent<Image>().raycastTarget = false;
        RowBack(filled, RowEdgeColor, GearTileColor, out s.frame, out _, out s.icon);
        s.filledRoot = filled.gameObject;

        var empty = Box(rt, "Empty", 0, 0, RowW, RowH, Color.clear, false);
        empty.GetComponent<Image>().raycastTarget = false;
        s.emptyFrame = Picture(empty, "Dashes", URCampaignMapArt.Import(DashedRowPath, false), 0, 0, RowW, RowH, RowEdgeColor);
        var plus = new Color(0.45f, 0.47f, 0.54f);
        Picture(empty, "PlusH", null, 30, 43, 28, 6, plus);
        Picture(empty, "PlusV", null, 41, 32, 6, 28, plus);
        s.emptyRoot = empty.gameObject;

        RowTexts(rt, out s.nameText, out s.gradeText, out s.descText);
        s.frameColor = RowEdgeColor;
        s.pictures = GearPictures.Select(GearPicture).ToArray();
        return s;
    }

    private static Sprite GearPicture(string file)
    {
        if (file == null) return null;
        string path = $"Assets/Art/Icons/{file}.png";
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        return sp != null ? sp : File.Exists(path) ? URCampaignMapArt.Import(path, false) : null;
    }

    /// <summary>장착 아이템 한 칸: 왼쪽 등급 색 띠 · 이름 · 등급 · 효과. 버튼이 아니면 누를 수 없다.</summary>
    public static GearCardView GearCard(RectTransform parent, string name, float x, float y, float w, float h, int nameSize, int descSize)
    {
        var rt = Box(parent, name, x, y, w, h, new Color(0.25f, 0.26f, 0.32f), true);
        var card = rt.gameObject.AddComponent<GearCardView>();
        card.frame = rt.GetComponent<Image>();
        card.frame.raycastTarget = false;
        card.frameColor = card.frame.color;
        card.frameSelectedColor = URButtonColor.Selected;
        Box(rt, "Inner", 3, 3, w - 6, h - 6, InnerColor, true).GetComponent<Image>().raycastTarget = false;
        card.gradeBar = Box(rt, "GradeBar", 3, 3, 8, h - 6, Color.white, false).GetComponent<Image>();
        card.gradeBar.raycastTarget = false;
        float nameH = nameSize + 8f;
        card.nameText = Label(rt, "Name", "", nameSize, TextAnchor.MiddleLeft, Color.white, 20, 5, w - 30, nameH);
        card.gradeText = Label(rt, "Grade", "", nameSize - 5, TextAnchor.MiddleRight, Color.white, 20, 5, w - 32, nameH);
        card.descText = Label(rt, "Desc", "", descSize, TextAnchor.UpperLeft, Color.white, 20, 6 + nameH, w - 30, h - nameH - 9);
        card.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        card.descText.resizeTextForBestFit = true;
        card.descText.resizeTextMinSize = 11;
        card.descText.resizeTextMaxSize = descSize;
        return card;
    }

    /// <summary>천하 지도 편성 (12-25, 12-27 자리 옮김): 아이템 줄을 누르면 나오는 보관함. 오른쪽 정보 판을 덮어서, 연 채로 왼쪽의 다른 유닛을 고를 수 있다.</summary>
    public static void AddFormationGear(FormationView v)
    {
        const float pad = InX - SideX, w = InW;
        var win = Box((RectTransform)v.transform, "GearPanel", SideX, SideY, SideW, SideH, SideColor, true);
        var p = win.gameObject.AddComponent<GearPanel>();
        v.gearPanel = p;
        p.titleText = Label(win, "Title", "", 26, TextAnchor.MiddleLeft, TitleColor, pad, 12, w, 40);
        p.currentText = Label(win, "Current", "", 19, TextAnchor.UpperLeft, Color.white, pad, 54, w, 48);
        p.currentText.supportRichText = true;
        Fit(p.currentText, 14);
        const int rows = 8;
        const float top = 108f, ch = 76f, gap = 6f;
        // 첫 칸 = [빼기] (12-27, 사용자): 아이템 칸과 같은 크기, 점선 테두리. 아이템은 그 아래 7칸
        var un = Box(win, "UnequipButton", pad, top, w, ch, Color.clear, false);
        Picture(un, "Dashes", URCampaignMapArt.Import(DashedCellPath, false), 0, 0, w, ch, new Color(0.62f, 0.64f, 0.72f));
        p.unequipTitle = Label(un, "Title", "빼기", 22, TextAnchor.MiddleLeft, Color.white, 20, 6, w - 40, 30);
        p.unequipText = Label(un, "Desc", "", 17, TextAnchor.MiddleLeft, SoftTextColor, 20, 38, w - 40, 28);
        Fit(p.unequipText, 13);
        p.unequipButton = RowButton(un);
        UnityEventTools.AddPersistentListener(p.unequipButton.onClick, new UnityAction(p.OnClickUnequip));

        p.cards = new GearCardView[rows - 1];
        for (int i = 0; i < p.cards.Length; i++)
        {
            var c = GearCard(win, "Item_" + i, pad, top + (i + 1) * (ch + gap), w, ch, 22, 17);
            c.frame.raycastTarget = true;
            c.button = c.gameObject.AddComponent<Button>();
            c.button.targetGraphic = c.frame;
            c.button.transition = Selectable.Transition.None;
            UnityEventTools.AddIntPersistentListener(c.button.onClick, p.OnClickCard, i);
            p.cards[i] = c;
        }
        p.emptyText = Label(win, "Empty", "보관함이 비어 있다.\n\n웨이브를 끝까지 이기면\n출진 준비에 보이는 아이템을 얻는다.", 22, TextAnchor.MiddleCenter,
            SoftTextColor, pad, top + ch, w, 640 - ch);
        const float py = 772f, ph = 48f, pageX = pad + (w - 190f) / 2f;
        p.prevButton = PanelButton(win, "PrevButton", "◀", pageX, py, 56, ph, URButtonColor.Unselected, 22, new UnityAction(p.OnClickPrev));
        p.pageText = Label(win, "Page", "", 21, TextAnchor.MiddleCenter, Color.white, pageX + 58, py, 74, ph);
        p.nextButton = PanelButton(win, "NextButton", "▶", pageX + 134, py, 56, ph, URButtonColor.Unselected, 22, new UnityAction(p.OnClickNext));
        const float by = 928f - SideY, bh = 104f, backW = 130f; // 아래 버튼은 편성의 [뒤로]와 같은 자리
        PanelButton(win, "CloseButton", "닫기", pad, by, backW, bh, URButtonColor.Back, 30, new UnityAction(p.Close));
        p.equipButton = PanelButton(win, "EquipButton", "장착", pad + backW + 14f, by, w - backW - 14f, bh, URButtonColor.Confirm, 34, new UnityAction(p.OnClickEquip));
        p.equipLabel = p.equipButton.GetComponentInChildren<Text>();
        URBuildUtil.AddKeyboardScope(win.gameObject, p.cards[0].button, new UnityAction(p.Close));
        win.gameObject.SetActive(false);
    }

    /// <summary>잠긴 기술의 자물쇠 (10×12 픽셀, 없으면 만든다). 흰색 몸통 · 어두운 테두리, Image 색으로 칠한다.</summary>
    private static Sprite LockSprite()
    {
        if (!File.Exists(LockPath))
        {
            string[] rows =
            {
                "...SSSS...",
                "..S....S..",
                "..S....S..",
                "..S....S..",
                "##########",
                "#WWWWWWWW#",
                "#WWW##WWW#",
                "#WWW##WWW#",
                "#WWWW#WWW#",
                "#WWWWWWWW#",
                "#WWWWWWWW#",
                "##########",
            };
            const int W = 10, H = 12;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                char c = rows[H - 1 - y][x]; // 그림은 위에서부터, 텍스처는 아래에서부터
                px[y * W + x] = c == 'W' || c == 'S' ? new Color32(255, 255, 255, 255)
                    : c == '#' ? new Color32(40, 40, 46, 255) : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply();
            URBuildUtil.EnsureFolder(Path.GetDirectoryName(LockPath).Replace('\\', '/'));
            File.WriteAllBytes(LockPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(LockPath);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(LockPath);
        if (imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(LockPath);
    }

    /// <summary>자물쇠 + 그 밑 작은 조건 글 (잠긴 기술 칸 · 카드 오른쪽).</summary>
    private static GameObject LockMark(RectTransform parent, float x, float y, float w, float iconH, int textSize, out Text text)
    {
        var root = Box(parent, "Lock", x, y, w, iconH + textSize + 4, Color.clear, false);
        root.GetComponent<Image>().raycastTarget = false;
        float iconW = iconH * 10f / 12f;
        var icon = Box(root, "Icon", (w - iconW) / 2f, 0, iconW, iconH, new Color(0.75f, 0.75f, 0.8f), false);
        var img = icon.GetComponent<Image>();
        img.sprite = lockSprite;
        img.raycastTarget = false;
        text = Label(root, "Need", "", textSize, TextAnchor.UpperCenter, new Color(0.75f, 0.75f, 0.8f), -10, iconH + 2, w + 20, textSize + 4);
        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // ─────────────────────────────────────────────────────────────
    // 공통
    // ─────────────────────────────────────────────────────────────

    /// <summary>부모의 왼쪽 위 기준 (x, y) 위치에 w x h 크기 이미지. y는 아래로 갈수록 커진다.</summary>
    private static RectTransform Box(RectTransform parent, string name, float x, float y, float w, float h, Color color, bool round)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        var img = go.GetComponent<Image>();
        img.color = color;
        if (round)
        {
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
        }
        return rt;
    }

    private static Text Label(RectTransform parent, string name, string value, int size, TextAnchor align, Color color,
        float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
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

    private static void EnsureEventSystem()
    {
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.transform.SetAsLastSibling();
    }
}
