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
///   · 가운데 1/2: 유닛 목록 — 리더 / 일반 유닛으로 나눈 그림 칸. 클릭하면 애니메이션 + "추가" 버튼 (리더를 먼저 골라야 일반 유닛 추가 가능)
///   · 오른쪽 1/6: 고른 유닛 (출진 6 + 대기 4), 클릭하면 "해제" 버튼 + "편성" 버튼
///   · 편성 패널 (처음엔 꺼짐): 출진 6칸(사선 + 마름모 바닥) · 대기 4칸, 드래그로 자리 바꾸기, 정보 · 스킬 장착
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
    private const string FloorPath = "Assets/Art/UI/UR_FloorTile.png";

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
    private static Sprite white, rounded;
    private static Camera mainCam;

    [MenuItem("Tools/Unicorn Rogue/3. 메인 화면 씬 만들기", priority = 4)]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        white = URBuildUtil.WhiteSprite(WhitePath, new Vector2(0.5f, 0.5f));
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        PrepareIcons();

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
        controller.units = kept.Concat(all.Where(u => !kept.Contains(u))).ToArray();
        controller.campaign = AssetDatabase.LoadAssetAtPath<CampaignData>(URWaveDataBuilder.CampaignPath);
        if (controller.campaign == null) Debug.LogWarning("[URMainMenuSceneBuilder] 천하 지도 데이터가 없습니다. 2번 메뉴를 먼저 실행하면 Start가 동작합니다.");
        controller.previewLevel = 1; // 12-15: 모든 유닛은 레벨 1 · 경험치 0에서 시작
        controller.previewExp = 0f;

        var root = BuildCanvas();
        controller.detailView = BuildDetail(root);
        BuildUnitList(root, controller);
        BuildSquadList(root, controller);
        controller.formationView = BuildFormation(root); // 맨 위에 덮이도록 마지막에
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

    /// <summary>
    /// 다른 씬(웨이브 전투)에서도 같은 편성 패널을 만들 때 쓴다. root = 1920x1080 기준 캔버스.
    /// </summary>
    public static FormationView BuildFormationPanel(RectTransform root)
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        white = URBuildUtil.WhiteSprite(WhitePath, new Vector2(0.5f, 0.5f));
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        PrepareIcons();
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

        // ── 스킬 탭: 액티브 3 (왼쪽) · 패시브 3 (오른쪽) ──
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
        return slot;
    }

    // ─────────────────────────────────────────────────────────────
    // 가운데: 유닛 목록 (화면 x 640~1600) — 세력별 제목 + 그림 칸
    // ─────────────────────────────────────────────────────────────

    private const int ListColumns = 7;
    private const float CellSize = 112f;
    private const float CellStepX = 124f;
    private const float CellStepY = 164f;

    private static void BuildUnitList(RectTransform root, MainMenuController c)
    {
        var panel = Box(root, "UnitList", 640, 24, 936, 1032, InnerColor, true);
        int count = c.units != null ? c.units.Length : 0;
        c.listCells = new UnitListCell[count];

        // 리더 → 일반 유닛 순서. 각 묶음 안에서는 세력 · 코스트 순
        float y = 16;
        for (int section = 0; section < 2; section++)
        {
            bool leaders = section == 0;
            var indices = Enumerable.Range(0, count).Where(i => c.units[i] != null && c.units[i].isLeader == leaders)
                .OrderBy(i => c.units[i].faction).ThenBy(i => i).ToList();
            string key = leaders ? "Leaders" : "Units";

            Label(panel, "Header_" + key, leaders ? "리더  (먼저 1명 선택)" : "일반 유닛", 30, TextAnchor.MiddleLeft,
                new Color(1f, 0.85f, 0.45f), 28, y, 500, 40);
            if (!leaders)
                c.unitHintText = Label(panel, "UnitHint", "리더를 먼저 고르세요", 24, TextAnchor.MiddleRight,
                    new Color(1f, 0.55f, 0.45f), 400, y, 508, 40);
            Box(panel, "HeaderLine_" + key, 28, y + 44, 880, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
            y += 58;

            for (int k = 0; k < indices.Count; k++)
            {
                int i = indices[k];
                float x = 28 + (k % ListColumns) * CellStepX;
                float cy = y + (k / ListColumns) * CellStepY;
                c.listCells[i] = ListCell(panel, c, i, x, cy);
            }
            int rows = indices.Count == 0 ? 1 : (indices.Count - 1) / ListColumns + 1;
            y += rows * CellStepY + 12;
        }

        // 테스트 스위치 (오른쪽 아래): 모든 스킬 열기
        var test = Box(panel, "SkillTestButton", 596, 964, 320, 52, new Color(0.25f, 0.55f, 0.3f), true);
        var testBtn = test.gameObject.AddComponent<Button>();
        testBtn.targetGraphic = test.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(testBtn.onClick, new UnityAction(c.OnClickSkillTest));
        c.skillTestText = Label(test, "Label", "테스트: 스킬 전부 열림  ON", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 320, 52);
        c.skillTestButton = testBtn;

        // 테스트 스위치 (스킬 스위치 바로 위): 한 판을 시작할 때 특성 3개 모두
        var traitTest = Box(panel, "TraitTestButton", 596, 904, 320, 52, new Color(0.25f, 0.55f, 0.3f), true);
        var traitBtn = traitTest.gameObject.AddComponent<Button>();
        traitBtn.targetGraphic = traitTest.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(traitBtn.onClick, new UnityAction(c.OnClickTraitTest));
        c.traitTestText = Label(traitTest, "Label", "테스트: 특성 전부 열림  ON", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 320, 52);
        c.traitTestButton = traitBtn;

        // 테스트 스위치 (특성 스위치 바로 위): 보스전을 각성 편성으로
        var bossTest = Box(panel, "BossTestButton", 596, 844, 320, 52, new Color(0.32f, 0.33f, 0.4f), true);
        var bossBtn = bossTest.gameObject.AddComponent<Button>();
        bossBtn.targetGraphic = bossTest.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(bossBtn.onClick, new UnityAction(c.OnClickBossTest));
        c.bossTestText = Label(bossTest, "Label", "테스트: 보스 각성  OFF", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 320, 52);
        c.bossTestButton = bossBtn;
    }

    private static UnitListCell ListCell(RectTransform parent, MainMenuController c, int index, float x, float y)
    {
        var data = c.units[index];
        var rt = Box(parent, "Unit_" + index + "_" + data.unitName, x, y, CellSize, CellSize, new Color(0.22f, 0.23f, 0.3f), true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddIntPersistentListener(btn.onClick, c.OnClickListUnit, index);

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

        var add = Box(rt, "AddButton", 0, CellSize + 6, CellSize, 38, new Color(0.3f, 0.7f, 0.35f), true);
        var addBtn = add.gameObject.AddComponent<Button>();
        addBtn.targetGraphic = add.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(addBtn.onClick, new UnityAction(c.OnClickAdd));
        Label(add, "Label", "추가", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, CellSize, 38);
        add.gameObject.SetActive(false);
        cell.addButton = addBtn;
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
    // 오른쪽: 고른 유닛 (출진 6 + 대기 4) + 편성 버튼 (화면 x 1600~1920)
    // ─────────────────────────────────────────────────────────────

    private static void BuildSquadList(RectTransform root, MainMenuController c)
    {
        var panel = Box(root, "SquadList", 1600, 24, 296, 900, InnerColor, true);
        var titleColor = new Color(1f, 0.85f, 0.45f);
        c.battleCountText = Label(panel, "BattleTitle", "출진  0 / 6", 24, TextAnchor.MiddleLeft, titleColor, 12, 8, 272, 32);
        c.reserveCountText = Label(panel, "ReserveTitle", "대기  0 / 4", 24, TextAnchor.MiddleLeft, titleColor, 12, 532, 272, 32);
        Box(panel, "Divider", 8, 524, 280, 2, new Color(1f, 1f, 1f, 0.2f), false).GetComponent<Image>().raycastTarget = false;

        c.squadRows = new SquadRowView[SquadState.TotalSlots];
        for (int r = 0; r < SquadState.TotalSlots; r++)
        {
            float y = r < SquadState.BattleSlots ? 44 + r * 80 : 568 + (r - SquadState.BattleSlots) * 80;
            c.squadRows[r] = SquadRow(panel, c, r, 8, y);
        }

        var formation = Box(root, "FormationButton", 1600, 936, 296, 120, new Color(0.85f, 0.45f, 0.2f), true);
        var btn = formation.gameObject.AddComponent<Button>();
        btn.targetGraphic = formation.GetComponent<Image>();
        btn.interactable = false;
        UnityEventTools.AddPersistentListener(btn.onClick, new UnityAction(c.OnClickFormation));
        Label(formation, "Label", "편성", 44, TextAnchor.MiddleCenter, Color.white, 0, 0, 296, 120);
        c.formationButton = btn;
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
        return view;
    }

    // ─────────────────────────────────────────────────────────────
    // 편성 화면 (메인 화면 위에 켜지는 패널, 처음엔 꺼져 있음)
    // ─────────────────────────────────────────────────────────────

    // 출진 칸 중심 (화면 좌표, y는 아래로). 0~2 = 전열(오른쪽 줄), 3~5 = 후열(왼쪽 줄)
    private static readonly Vector2[] BattleSlotCenters =
    {
        new Vector2(710, 380), new Vector2(609, 560), new Vector2(496, 740), // 전열 B, D, F
        new Vector2(427, 380), new Vector2(325, 560), new Vector2(213, 740), // 후열 A, C, E
    };
    // 위쪽 줄부터 그려야 아래 줄 유닛이 앞에 보인다
    private static readonly int[] BattleSlotDrawOrder = { 3, 0, 4, 1, 5, 2 };

    // 메인 화면과 같은 색감
    private static readonly Color ScreenBgColor = new Color(0.27f, 0.25f, 0.32f);
    private static readonly Color FloorColor = new Color(0.46f, 0.44f, 0.56f);
    private static readonly Color BorderColor = new Color(0.36f, 0.37f, 0.46f);
    /// <summary>편성 화면 능력치 칸 자리 (열, 줄). StatOrder 순서: HP, 공격, 방어, 명중, 회피, 치명, 가드, 속도.</summary>
    private static readonly Vector2Int[] FormationStatCells =
    {
        new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), // HP 공격 방어
        new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(1, 2), // 명중 회피 치명
        new Vector2Int(0, 3), new Vector2Int(1, 3),                       // 가드 속도
    };
    private static readonly Color StatNameColor = new Color(0.8f, 0.8f, 0.85f);
    private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.15f);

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
    private static Text SlotStatus(RectTransform parent, float x, float y, float w)
    {
        var t = Label(parent, "Status", "", 22, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), x, y, w, 28);
        t.gameObject.AddComponent<Outline>().effectColor = Color.black;
        return t;
    }

    private static Button FormationToggle(RectTransform parent, string name, string label, float x, UnityAction onClick)
    {
        var box = Box(parent, name, x, 952, 196, 104, new Color(0.3f, 0.32f, 0.42f), true);
        var btn = box.gameObject.AddComponent<Button>();
        btn.targetGraphic = box.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        Label(box, "Label", label, 36, TextAnchor.MiddleCenter, Color.white, 0, 0, 196, 104);
        box.gameObject.SetActive(false); // FormationView.Open이 켠다
        return btn;
    }

    private static FormationView BuildFormation(RectTransform root)
    {
        var panelRt = Box(root, "FormationPanel", 0, 0, 1920, 1080, ScreenBgColor, false);
        var v = panelRt.gameObject.AddComponent<FormationView>();

        Label(panelRt, "Title", "편성", 44, TextAnchor.MiddleLeft, Color.white, 40, 24, 300, 60);
        v.backRowLabel = Label(panelRt, "BackRowLabel", "후열", 28, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f), 367, 196, 120, 40).rectTransform;
        v.frontRowLabel = Label(panelRt, "FrontRowLabel", "전열", 28, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f), 650, 196, 120, 40).rectTransform;
        v.mirrorSumX = 923f; // 좌우 반전 기준 (slot 가운데 x 합: 710+213 = 923)

        // 출진 6칸
        var floor = FloorSprite();
        v.slots = new FormationSlotView[SquadState.TotalSlots];
        foreach (int i in BattleSlotDrawOrder)
        {
            var c = BattleSlotCenters[i];
            var rt = Box(panelRt, "Slot_" + (i < 3 ? "Front" : "Back") + (i % 3), c.x - 110, c.y - 150, 220, 210, Color.clear, false);
            var slot = rt.gameObject.AddComponent<FormationSlotView>();
            URBuildUtil.MakeSelectable(rt.gameObject); // 키보드: 커서 = 정보 보기, 스페이스 = 집기 · 놓기
            slot.owner = v;
            slot.slotIndex = i;
            var fl = Box(rt, "Floor", 10, 110, 200, 100, Color.white, false);
            var flImg = fl.GetComponent<Image>();
            flImg.sprite = floor;
            flImg.raycastTarget = false;
            slot.frame = flImg;
            slot.normalColor = FloorColor;
            flImg.color = FloorColor;
            const float slotFrame = 300f; // 3배
            slot.anim = PortraitImage(rt, 110 - slotFrame / 2f, 165 - slotFrame * PortraitFeet, slotFrame, null);
            FormationHpBar(rt, slot, 50, 186, 120, 12); // 발밑
            slot.statusText = SlotStatus(rt, 0, 202, 220); // HP 바 아래: 회복소 · 쓰러짐 · 상처
            v.slots[i] = slot;
        }

        // 대기 4칸
        v.reserveLabel = Label(panelRt, "ReserveLabel", "대기", 28, TextAnchor.MiddleLeft, new Color(0.8f, 0.8f, 0.85f), 60, 852, 200, 40).gameObject;
        for (int k = 0; k < SquadState.ReserveSlots; k++)
        {
            int i = SquadState.BattleSlots + k;
            var rt = Box(panelRt, "Slot_Reserve" + k, 60 + k * 170, 900, 140, 140, Color.clear, false);
            var slot = rt.gameObject.AddComponent<FormationSlotView>();
            URBuildUtil.MakeSelectable(rt.gameObject);
            slot.owner = v;
            slot.slotIndex = i;
            var border = Box(rt, "Border", 0, 0, 140, 140, BorderColor, true);
            var bImg = border.GetComponent<Image>();
            bImg.raycastTarget = false;
            slot.frame = bImg;
            slot.normalColor = BorderColor;
            Box(rt, "Inner", 4, 4, 132, 132, InnerColor, true).GetComponent<Image>().raycastTarget = false;
            slot.anim = Portrait(rt, 10, 10, 120, null);
            FormationHpBar(rt, slot, 14, 120, 112, 10); // 칸 아래쪽
            slot.statusText = SlotStatus(rt, 0, 8, 140); // 칸 위쪽: 회복소 · 쓰러짐 · 상처
            v.slots[i] = slot;
        }

        BuildFormationTraits(panelRt, v);
        BuildFormationInfo(panelRt, v);
        BuildFormationSkills(panelRt, v);

        // 버튼
        var back = Box(panelRt, "BackButton", 1480, 952, 196, 104, new Color(0.3f, 0.32f, 0.42f), true);
        var backBtn = back.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = back.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(backBtn.onClick, new UnityAction(v.OnClickBack));
        Label(back, "Label", "Back", 36, TextAnchor.MiddleCenter, Color.white, 0, 0, 196, 104);
        v.backButton = backBtn;

        // Start가 없는 편성 (천하 지도)에서만 보이는 Confirm (누르면 Back과 같이 닫힘) — Start 자리
        var backR = Box(panelRt, "BackButtonRight", 1480, 952, 416, 104, new Color(0.3f, 0.65f, 0.35f), true); // 초록, Back + Start 자리 넓이
        var backRBtn = backR.gameObject.AddComponent<Button>();
        backRBtn.targetGraphic = backR.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(backRBtn.onClick, new UnityAction(v.OnClickBack));
        Label(backR, "Label", "Confirm", 36, TextAnchor.MiddleCenter, Color.white, 0, 0, 416, 104); // Start 없는 편성: 닫기 = 확인
        backR.gameObject.SetActive(false); // FormationView.Open이 켠다
        v.backButtonRight = backRBtn;

        // 전투 전 정비 편성: Start 자리에 Confirm (누르면 닫고 전투 전 화면으로)
        var confirm = Box(panelRt, "ConfirmButton", 1700, 952, 196, 104, new Color(0.3f, 0.65f, 0.35f), true);
        var confirmBtn = confirm.gameObject.AddComponent<Button>();
        confirmBtn.targetGraphic = confirm.GetComponent<Image>();
        UnityEventTools.AddPersistentListener(confirmBtn.onClick, new UnityAction(v.OnClickBack));
        Label(confirm, "Label", "Confirm", 32, TextAnchor.MiddleCenter, Color.white, 0, 0, 196, 104);
        confirm.gameObject.SetActive(false); // FormationView.Open이 켠다
        v.confirmButton = confirmBtn;

        // 전투 전 편성에서만 보이는 [아군] [적군] 토글 (Back 자리에 놓임)
        v.allyButton = FormationToggle(panelRt, "AllyButton", "아군", 1260, new UnityAction(v.OnClickAlly));
        v.enemyButton = FormationToggle(panelRt, "EnemyButton", "적군", 1480, new UnityAction(v.OnClickEnemy));

        var start = Box(panelRt, "StartButton", 1700, 952, 196, 104, new Color(0.85f, 0.45f, 0.2f), true);
        var startBtn = start.gameObject.AddComponent<Button>();
        startBtn.targetGraphic = start.GetComponent<Image>();
        startBtn.interactable = false; // 열 때 FormationView가 정한다
        UnityEventTools.AddPersistentListener(startBtn.onClick, new UnityAction(v.OnClickStart));
        Label(start, "Label", "Start", 36, TextAnchor.MiddleCenter, Color.white, 0, 0, 196, 104);
        v.startButton = startBtn;
        v.hintText = Label(panelRt, "StartHint", "", 24, TextAnchor.MiddleRight, new Color(1f, 0.55f, 0.45f), 740, 984, 500, 40);

        // 드래그 중 손에 들린 그림
        var ghost = Box(panelRt, "DragGhost", 0, 0, 300, 300, new Color(1f, 1f, 1f, 0.8f), false);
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

    /// <summary>
    /// 편성 칸의 방향키 이동을 직접 정한다 (칸이 사선으로 놓여 있어 자동 이동이 어긋남). 아군 보기 기준.
    ///   출진: ↑↓ = 같은 열의 위·아래 칸, ← = 후열 / → = 전열 (전열에서 → = 오른쪽 첫 액티브 카드)
    ///   맨 아래 줄에서 ↓ = 대기 칸, 대기 칸: ←→ = 옆 대기 칸, ↑ = 출진 맨 아래 줄. 맨 위 줄에서 ↑ = 특성
    /// 적군 보기(좌우 반전)에서는 FormationView가 ←→를 바꿔 끼운다.
    /// </summary>
    private static void SetFormationNavigation(FormationView v)
    {
        Selectable S(int i) => i >= 0 && i < v.slots.Length && v.slots[i] != null ? v.slots[i].GetComponent<Selectable>() : null;
        Selectable trait = v.traitChips != null && v.traitChips.Length > 0 && v.traitChips[0] != null ? v.traitChips[0].GetComponent<Selectable>() : null;
        Selectable card = v.activeCards != null && v.activeCards.Length > 0 && v.activeCards[0] != null ? v.activeCards[0].button : null;
        int rb = SquadState.BattleSlots; // 대기 첫 칸 번호

        for (int lane = 0; lane < 3; lane++)
        {
            int f = lane, b = 3 + lane;
            // 맨 아래 줄 ↓ = 대기 칸 (후열 → 대기 1번째, 전열 → 대기 2번째: 화면에서 가까운 칸)
            Explicit(S(f), lane > 0 ? S(f - 1) : trait, lane < 2 ? S(f + 1) : S(rb + 1), S(b), card);
            Explicit(S(b), lane > 0 ? S(b - 1) : trait, lane < 2 ? S(b + 1) : S(rb), null, S(f));
        }
        for (int k = 0; k < SquadState.ReserveSlots; k++)
        {
            int i = rb + k;
            Explicit(S(i), k == 0 ? S(5) : S(2), null, k > 0 ? S(i - 1) : null, k < SquadState.ReserveSlots - 1 ? S(i + 1) : null);
        }
    }

    private static void Explicit(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (s == null) return;
        var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        s.navigation = nav;
    }

    /// <summary>왼쪽 위 (제목 옆): 고른 유닛의 특성 3칸 + 설명 한 줄.</summary>
    private static void BuildFormationTraits(RectTransform panel, FormationView v)
    {
        Label(panel, "TraitTitle", "특성", 28, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.45f), 200, 28, 80, 52);
        v.traitChips = new TraitChipView[TraitTable.MaxTraits];
        for (int i = 0; i < v.traitChips.Length; i++)
        {
            var rt = Box(panel, "Trait_" + i, 290 + i * 210, 28, 196, 52, new Color(0.36f, 0.3f, 0.5f), true); // 마우스 감지를 위해 raycastTarget 켜둠
            var chip = rt.gameObject.AddComponent<TraitChipView>();
            URBuildUtil.MakeSelectable(rt.gameObject); // 키보드 커서가 오면 설명
            chip.owner = v;
            chip.label = Label(rt, "Label", "-", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, 196, 52);
            v.traitChips[i] = chip;
        }
        v.traitDescText = Label(panel, "TraitDesc", "", 22, TextAnchor.MiddleLeft, new Color(0.85f, 0.85f, 0.9f), 200, 92, 740, 40);
        v.traitDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    private static void BuildFormationInfo(RectTransform panel, FormationView v)
    {
        var box = BorderBox(panel, "InfoBox", 960, 24, 936, 380);
        var content = Box(box, "Content", 0, 0, 936, 380, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        v.infoContent = content.gameObject;

        var cost = Box(content, "CostBadge", 24, 24, 72, 60, new Color(0.93f, 0.42f, 0.32f), true);
        v.costText = Label(cost, "Cost", "0", 40, TextAnchor.MiddleCenter, Color.black, 0, 0, 72, 60);
        v.nameText = Label(content, "Name", "", 40, TextAnchor.MiddleLeft, Color.white, 112, 24, 230, 60);
        v.levelText = Label(content, "Level", "", 32, TextAnchor.MiddleRight, Color.white, 340, 24, 110, 60);

        var labelColor = new Color(0.8f, 0.8f, 0.85f);
        Label(content, "ExpLabel", "경험치", 26, TextAnchor.MiddleLeft, labelColor, 24, 112, 140, 40);
        var expBack = Box(content, "ExpBar", 190, 114, 260, 36, InnerColor, true);
        var fillRt = Box(expBack, "Fill", 0, 0, 260, 36, new Color(0.45f, 0.85f, 0.35f), false);
        var fill = fillRt.GetComponent<Image>();
        fill.sprite = white;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.raycastTarget = false;
        v.expFill = fill;
        v.expText = Label(expBack, "Text", "0 / 100", 24, TextAnchor.MiddleCenter, Color.white, 0, 0, 260, 36);
        v.expText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        Label(content, "ClassLabel", "클래스 타입", 26, TextAnchor.MiddleLeft, labelColor, 24, 164, 160, 40);
        v.classText = Label(content, "ClassValue", "-", 26, TextAnchor.MiddleLeft, Color.white, 190, 164, 270, 40);
        Label(content, "WeaponLabel", "무기 타입", 26, TextAnchor.MiddleLeft, labelColor, 24, 208, 160, 40);
        v.weaponText = Label(content, "WeaponValue", "-", 26, TextAnchor.MiddleLeft, Color.white, 190, 208, 270, 40);
        Label(content, "WeaknessLabel", "약점", 26, TextAnchor.MiddleLeft, labelColor, 24, 252, 160, 40);
        v.weaknessText = Label(content, "WeaknessValue", "-", 26, TextAnchor.MiddleLeft, Color.white, 190, 252, 270, 40);
        v.leaderText = Label(content, "LeaderValue", "", 20, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.45f), 24, 300, 436, 70);
        v.leaderText.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 능력치 2줄 (왼쪽 HP·공격·방어·가드, 오른쪽 명중·회피·치명·속도)
        Box(box, "Divider", 476, 16, 2, 348, DividerColor, false).GetComponent<Image>().raycastTarget = false;
        v.statValues = new Text[UnitDetailView.StatOrder.Length];
        for (int i = 0; i < UnitDetailView.StatOrder.Length; i++)
        {
            var cell = FormationStatCells[i];
            float x = 500 + cell.x * 214;
            float y = 30 + cell.y * 82;
            var row = Box(content, "Stat_" + i, x, y, 200, 64, new Color(1f, 1f, 1f, 0.05f), false);
            row.GetComponent<Image>().raycastTarget = false;
            var icon = LoadIcon(StatIconFiles[i]);
            var iconRt = Box(row, "Icon", 8, 12, 40, 40, icon != null ? Color.white : NoIconColor, false);
            var iconImg = iconRt.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = icon != null;
            iconImg.raycastTarget = false;
            Label(row, "Name", UnitDetailView.StatShortNames[i], 24, TextAnchor.MiddleLeft, StatNameColor, 66, 0, 60, 64);
            v.statValues[i] = Label(row, "Value", "0", 30, TextAnchor.MiddleRight, Color.white, 110, 0, 82, 64);
        }
    }

    private static void BuildFormationSkills(RectTransform panel, FormationView v)
    {
        var box = BorderBox(panel, "SkillBox", 960, 416, 936, 520);
        var content = Box(box, "Content", 0, 0, 936, 520, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        v.skillContent = content.gameObject;

        // 제목: 액티브는 하나만 고르고, 패시브는 각각 켜고 끈다
        var titleColor = new Color(1f, 0.85f, 0.45f);
        Label(content, "ActiveTitle", "액티브 · 배운 기술 모두 사용", 24, TextAnchor.MiddleLeft, titleColor, 28, 8, 428, 32);
        Label(content, "PassiveTitle", "패시브 · 켜고 끄기 (여러 개 가능)", 24, TextAnchor.MiddleLeft, titleColor, 480, 8, 428, 32);

        v.activeCards = new FormationSkillCard[3];
        v.passiveCards = new FormationSkillCard[3];
        for (int i = 0; i < 3; i++)
        {
            v.activeCards[i] = SkillCard(content, "Active_" + i, 28, 50 + i * 156, ActiveColor,
                InnerColor, v.OnClickActiveSkill, i, false);
            v.passiveCards[i] = SkillCard(content, "Passive_" + i, 480, 50 + i * 156, PassiveColor,
                InnerColor, v.OnClickPassiveSkill, i, true);
        }
    }

    private static FormationSkillCard SkillCard(RectTransform parent, string name, float x, float y, Color nameColor, Color descColor,
        UnityAction<int> onClick, int index, bool passive)
    {
        const float w = 428f, nameH = 44f, descH = 100f;
        var rt = Box(parent, name, x, y, w, nameH + descH, Color.clear, false);
        var card = rt.gameObject.AddComponent<FormationSkillCard>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        btn.transition = Selectable.Transition.None;
        UnityEventTools.AddIntPersistentListener(btn.onClick, onClick, index);
        card.button = btn;

        var hl = Box(rt, "Highlight", -6, -6, w + 12, nameH + descH + 12, new Color(1f, 0.85f, 0.2f), true);
        var hlImg = hl.GetComponent<Image>();
        hlImg.raycastTarget = false;
        hlImg.enabled = false;
        card.highlight = hlImg;

        var nb = Box(rt, "NameBg", 0, 0, w, nameH, nameColor, true);
        nb.GetComponent<Image>().raycastTarget = false;
        card.nameBg = nb.GetComponent<Image>();
        card.nameColor = nameColor;
        card.nameText = Label(nb, "Name", "", 26, TextAnchor.MiddleCenter, Color.white, 0, 0, w, nameH);
        card.isPassive = passive;

        // 액티브는 고르지 않는다 (배운 기술 모두 사용) → 라디오 버튼 없음
        if (passive)
        {
            // ON / OFF 표시 (색은 FormationSkillCard가 바꾼다)
            var badge = Box(nb, "Toggle", w - 84, 8, 72, 28, new Color(0.3f, 0.75f, 0.35f), true);
            var badgeImg = badge.GetComponent<Image>();
            badgeImg.raycastTarget = false;
            card.toggleBadge = badgeImg;
            card.toggleText = Label(badge, "Text", "ON", 20, TextAnchor.MiddleCenter, Color.white, 0, 0, 72, 28);
        }

        var db = Box(rt, "DescBg", 0, nameH, w, descH, descColor, true);
        db.GetComponent<Image>().raycastTarget = false;
        card.descBg = db.GetComponent<Image>();
        card.descColor = descColor;
        card.descText = Label(db, "Desc", "", 20, TextAnchor.UpperLeft, Color.white, 14, 10, w - 28, descH - 16);
        card.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
        card.descText.lineSpacing = 1.15f;
        // 설명이 길면 (자동 대상 줄 포함) 글자를 조금 줄여 칸 안에 맞춘다
        card.descText.resizeTextForBestFit = true;
        card.descText.resizeTextMinSize = 14;
        card.descText.resizeTextMaxSize = 20;
        return card;
    }

    /// <summary>메인 화면 유닛 상세와 같은 색의 둥근 상자.</summary>
    private static RectTransform BorderBox(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var outer = Box(parent, name, x, y, w, h, PanelColor, true);
        outer.GetComponent<Image>().raycastTarget = false;
        return outer;
    }

    /// <summary>마름모 바닥 그림 (없으면 만든다). 흰색이라 Image 색으로 칠한다.</summary>
    private static Sprite FloorSprite()
    {
        if (!File.Exists(FloorPath))
        {
            const int W = 128, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = Mathf.Abs(x - (W - 1) / 2f) / (W / 2f) + Mathf.Abs(y - (H - 1) / 2f) / (H / 2f);
                byte v = d > 1f ? (byte)0 : d > 0.88f ? (byte)255 : (byte)200;
                px[y * W + x] = d > 1f ? new Color32(0, 0, 0, 0) : new Color32(v, v, v, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            URBuildUtil.EnsureFolder(Path.GetDirectoryName(FloorPath).Replace('\\', '/'));
            File.WriteAllBytes(FloorPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(FloorPath);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(FloorPath);
        if (imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(FloorPath);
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
