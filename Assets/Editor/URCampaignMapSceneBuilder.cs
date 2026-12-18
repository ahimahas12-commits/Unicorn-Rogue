using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnicornRogue;
using UnicornRogue.Campaign;

/// <summary>
/// [Tools > Unicorn Rogue > 5. 천하 지도 씬 만들기]
///
/// Assets/Scenes/CampaignMap.unity 를 (다시) 만든다. 1920x1080 기준.
///   · 위: "천하 지도" + 턴 수
///   · 가운데 지도 (임시 단색): 내 지역 + 적 세력 지역 버튼 (CampaignData의 위치 · 색), 서로 잇는 선
///   · 오른쪽: 고른 세력 정보 (이름 · 단계 · 점령도 칸 · 다음 웨이브 · 보상)
///            + 등장 유닛 그림 · 시설 [회복소] [모병소] [상점] + [출진] [편성]  (메인으로는 클리어 창에만)
///   · 회복소 창 (부활 2칸 · 치료 2칸 · 넣을 유닛 목록 · 상처 치료), 편성 패널 (메인 화면과 같은 것), 클리어 창 (처음엔 꺼짐)
///   · 정세 보고 창 (웨이브를 끝내고 돌아왔을 때 한 번: 줄 최대 5개 + [가기] · [확인])
/// 먼저 2번(웨이브 · 천하 지도 데이터)을 실행해야 한다. 지역 위치 · 세력 수를 바꾸면 이 메뉴를 다시 실행.
/// 빌드 씬 목록에도 넣는다.
/// </summary>
public static class URCampaignMapSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/CampaignMap.unity";
    private const string FontSrc = "Assets/Art/Fonts/Galmuri11.ttf";

    private const float MapX = 24f, MapY = 96f, MapW = 1352f, MapH = 960f;
    private const float RegionW = 240f, RegionH = 130f;

    private static readonly Color ScreenBgColor = new Color(0.16f, 0.15f, 0.19f);
    private static readonly Color MapColor = new Color(0.47f, 0.42f, 0.31f);
    private static readonly Color PanelColor = new Color(0.20f, 0.21f, 0.27f);
    private static readonly Color InnerColor = new Color(0.13f, 0.14f, 0.18f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.45f);
    private static readonly Color SubText = new Color(0.8f, 0.8f, 0.85f);

    private static Font font;
    private static Sprite rounded;

    [MenuItem("Tools/Unicorn Rogue/5. 천하 지도 씬 만들기", priority = 6)]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        var campaign = AssetDatabase.LoadAssetAtPath<CampaignData>(URWaveDataBuilder.CampaignPath);
        if (campaign == null)
        {
            Debug.LogError("[URCampaignMapSceneBuilder] 천하 지도 데이터가 없습니다. 먼저 Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기를 실행하세요.");
            return;
        }

        // 기존 테스트 설정 보존
        UnitData[] oldSquad = null;
        int oldLevel = 15;
        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = Object.FindFirstObjectByType<CampaignMapController>();
            if (old != null) { oldSquad = old.testSquad; oldLevel = old.testLevel; }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = URBattleSceneBuilder.BuildCamera();
        cam.backgroundColor = ScreenBgColor;

        var c = new GameObject("CampaignMapController").AddComponent<CampaignMapController>();
        c.campaign = campaign;
        c.testLevel = 1; // 12-15: 레벨 1에서 시작
        c.testSquad = DefaultTestSquad(); // 12-15: 항상 곽준 테스트 부대로 (바꾸려면 DefaultTestSquad)

        var root = BuildCanvas(cam);
        BuildTop(root, c);
        BuildMap(root, c, campaign);
        BuildInfo(root, c, campaign);
        BuildButtons(root, c);
        c.recoveryPanel = BuildRecoveryPanel(root);
        c.formationView = URMainMenuSceneBuilder.BuildFormationPanel(root); // 지도 위에 덮이도록
        c.newsPanel = BuildNewsPanel(root); // 웨이브를 끝내고 돌아왔을 때 한 번
        BuildClearPanel(root, c); // 맨 위
        // 키보드: 지도 전체가 한 범위 (처음 커서 = 출진), 회복소 · 편성 · 클리어 창이 열리면 그 창으로
        URBuildUtil.AddKeyboardScope(root.gameObject, c.attackButton, null);
        URBuildUtil.BuildKeyboardCursor(root);
        URBattleSceneBuilder.EnsureEventSystem();

        URBuildUtil.EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();
        Selection.activeGameObject = c.gameObject;
        Debug.Log("[URCampaignMapSceneBuilder] 천하 지도 씬 저장 완료: " + ScenePath + " — 메인 화면에서 편성 → Start, 또는 이 씬을 바로 Play (테스트 부대).");
    }

    private static UnitData[] DefaultTestSquad()
    {
        UnitData U(string f) => AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{f}.asset");
        var s = new UnitData[SquadState.TotalSlots];
        // 12-15 테스트 부대: 전열 경보병 · 곽준 · 빈칸 / 후열 장궁병 · 장궁병 · 빈칸 / 대기 단창기병 2
        // 전열 0~2, 후열 3~5, 대기 6~9
        s[0] = U("Unit_LightInfantry");
        s[1] = U("Unit_GuoJun");
        s[3] = U("Unit_ShortBowman");
        s[4] = U("Unit_ShortBowman");
        s[6] = U("Unit_ScoutCavalry");
        s[7] = U("Unit_ScoutCavalry");
        return s;
    }

    private static void AddToBuildSettings()
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(x => x.path == ScenePath)) return;
        list.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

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

    // ─────────────────────────────────────────────────────────────
    // 위
    // ─────────────────────────────────────────────────────────────

    private static void BuildTop(RectTransform root, CampaignMapController c)
    {
        Box(root, "TopBar", 0, 0, 1920, 80, new Color(0f, 0f, 0f, 0.45f), false).GetComponent<Image>().raycastTarget = false;
        Label(root, "Title", "천하 지도", 40, TextAnchor.MiddleLeft, Gold, 32, 0, 600, 80);
        // 12-15: 테스트 편의용 [메인으로] (메인 화면에서 부대를 고치고 다시 시작)
        var mainBtn = MakeButton(root, "MainMenuButton", "메인으로", 230, 12, 170, 56, new Color(0.35f, 0.36f, 0.45f), 26, out _);
        UnityEventTools.AddPersistentListener(mainBtn.onClick, new UnityAction(c.OnClickMainMenu));
        c.woundText = Label(root, "WoundText", "", 30, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f), 420, 0, 400, 80);
        // 가진 병법서 (보병 · 궁병 · 기병) · 공적
        c.inventoryText = Label(root, "InventoryText", "", 26, TextAnchor.MiddleCenter, new Color(0.75f, 0.85f, 1f), 830, 0, 460, 80);
        c.goldText = Label(root, "GoldText", "군자금 0", 34, TextAnchor.MiddleRight, Gold, 1290, 0, 310, 80);
        c.turnText = Label(root, "TurnText", "1 턴", 36, TextAnchor.MiddleRight, Color.white, 1620, 0, 268, 80);
    }

    // ─────────────────────────────────────────────────────────────
    // 가운데 지도 (임시 단색 배경 + 지역 버튼)
    // ─────────────────────────────────────────────────────────────

    private static void BuildMap(RectTransform root, CampaignMapController c, CampaignData data)
    {
        var map = Box(root, "Map", MapX, MapY, MapW, MapH, MapColor, true);
        map.GetComponent<Image>().raycastTarget = false;
        Label(map, "TempNote", "(임시 지도)", 22, TextAnchor.LowerLeft, new Color(0f, 0f, 0f, 0.35f), 20, MapH - 50, 400, 36);

        int n = data.factions != null ? data.factions.Length : 0;

        // 내 지역과 각 세력을 잇는 선 (지역 버튼보다 뒤)
        for (int i = 0; i < n; i++)
            Line(map, "Road_" + i, data.playerMapPosition, data.factions[i].mapPosition);

        // 내 지역 (누르면 영토 내 산적 토벌)
        float px = data.playerMapPosition.x - RegionW / 2f, py = data.playerMapPosition.y - RegionH / 2f;
        var pFrame = Box(map, "PlayerRegion_Select", px - 8, py - 8, RegionW + 16, RegionH + 16, new Color(1f, 0.85f, 0.3f), true);
        var pFrameImg = pFrame.GetComponent<Image>();
        pFrameImg.raycastTarget = false;
        pFrameImg.enabled = false;
        c.playerSelectFrame = pFrameImg;

        var player = Box(map, "PlayerRegion", px, py, RegionW, RegionH, data.playerColor, true);
        var pBtn = player.gameObject.AddComponent<Button>();
        pBtn.targetGraphic = player.GetComponent<Image>();
        UnityEventTools.AddVoidPersistentListener(pBtn.onClick, c.OnClickHome);
        Label(player, "Name", data.playerRegionName, 34, TextAnchor.MiddleCenter, Color.white, 0, 8, RegionW, 44);
        Label(player, "Owner", "내 영토", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), 0, 50, RegionW, 32);
        Label(player, "Status", "산적 토벌", 22, TextAnchor.MiddleCenter, Gold, 0, 88, RegionW, 32);

        // 적 세력 지역
        c.regionImages = new Image[n];
        c.regionSelectFrames = new Image[n];
        c.regionStatusTexts = new Text[n];
        c.regionThreatTexts = new Text[n];
        for (int i = 0; i < n; i++)
        {
            var fa = data.factions[i];
            float x = fa.mapPosition.x - RegionW / 2f, y = fa.mapPosition.y - RegionH / 2f;

            var frame = Box(map, "Region_" + i + "_Select", x - 8, y - 8, RegionW + 16, RegionH + 16, new Color(1f, 0.85f, 0.3f), true);
            var frameImg = frame.GetComponent<Image>();
            frameImg.raycastTarget = false;
            frameImg.enabled = false;
            c.regionSelectFrames[i] = frameImg;

            var rt = Box(map, "Region_" + i + "_" + fa.regionName, x, y, RegionW, RegionH, fa.color, true);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rt.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(btn.onClick, c.OnClickRegion, i);
            c.regionImages[i] = rt.GetComponent<Image>();

            Label(rt, "Name", fa.regionName, 34, TextAnchor.MiddleCenter, Color.white, 0, 8, RegionW, 44);
            Label(rt, "Faction", fa.factionName, 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), 0, 50, RegionW, 32);
            c.regionStatusTexts[i] = Label(rt, "Status", "", 22, TextAnchor.MiddleCenter, Gold, 0, 88, RegionW, 32);
            // 지역 아래 위협도 (치지 않으면 턴마다 +1)
            var threat = Label(map, "Region_" + i + "_Threat", "", 22, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f), x, y + RegionH + 12, RegionW, 30);
            threat.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            c.regionThreatTexts[i] = threat;
        }
    }

    /// <summary>두 점(지도 안 좌표, y는 아래로)을 잇는 굵은 선.</summary>
    private static void Line(RectTransform parent, string name, Vector2 a, Vector2 b)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var mid = (a + b) / 2f;
        rt.anchoredPosition = new Vector2(mid.x, -mid.y);
        var d = b - a;
        rt.sizeDelta = new Vector2(d.magnitude, 8f);
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.3f, 0.25f, 0.18f, 0.8f);
        img.raycastTarget = false;
    }

    // ─────────────────────────────────────────────────────────────
    // 오른쪽 정보
    // ─────────────────────────────────────────────────────────────

    private static void BuildInfo(RectTransform root, CampaignMapController c, CampaignData data)
    {
        var panel = Box(root, "InfoPanel", 1400, MapY, 496, 580, PanelColor, true);
        panel.GetComponent<Image>().raycastTarget = false;
        var content = Box(panel, "Content", 0, 0, 496, 580, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        c.infoContent = content.gameObject;

        // 세력 이름 (왼쪽) · 단계 (오른쪽)
        c.factionNameText = Label(content, "FactionName", "", 34, TextAnchor.MiddleLeft, Color.white, 24, 14, 448, 52);
        c.stageText = Label(content, "Stage", "", 26, TextAnchor.MiddleRight, Gold, 24, 14, 448, 52);

        Label(content, "OccupationLabel", "점령도", 24, TextAnchor.MiddleLeft, SubText, 24, 72, 200, 36);
        c.occupationText = Label(content, "OccupationValue", "", 24, TextAnchor.MiddleRight, Color.white, 248, 72, 224, 36);
        int pips = 3;
        if (data.factions != null) foreach (var f in data.factions) pips = Mathf.Max(pips, f.occupationGoal);
        pips = Mathf.Min(pips, 8);
        float pipW = (448f - (pips - 1) * 12f) / pips;
        c.occupationPips = new Image[pips];
        for (int i = 0; i < pips; i++)
        {
            var pip = Box(content, "Pip_" + i, 24 + i * (pipW + 12f), 114, pipW, 30, InnerColor, true);
            var img = pip.GetComponent<Image>();
            img.raycastTarget = false;
            c.occupationPips[i] = img;
        }

        Box(content, "Divider", 24, 160, 448, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        Label(content, "NextWaveLabel", "다음 웨이브", 24, TextAnchor.MiddleLeft, SubText, 24, 170, 448, 36);
        c.nextWaveText = Label(content, "NextWave", "", 24, TextAnchor.UpperLeft, Color.white, 24, 210, 448, 76);
        c.nextWaveText.horizontalOverflow = HorizontalWrapMode.Wrap;
        c.nextWaveText.lineSpacing = 1.15f;

        // 등장 유닛: 그림 + 이름, 한 줄 7칸 × 2줄
        Label(content, "EnemyUnitsLabel", "등장 유닛", 24, TextAnchor.MiddleLeft, SubText, 24, 286, 448, 32);
        const int cols = 7, cells = 14;
        const float gap = 8f;
        float cell = (448f - (cols - 1) * gap) / cols;
        c.enemyCells = new GameObject[cells];
        c.enemyAnims = new UIFrameAnimator[cells];
        c.enemyNames = new Text[cells];
        for (int i = 0; i < cells; i++)
        {
            float x = 24 + (i % cols) * (cell + gap);
            float y = 320 + (i / cols) * (cell + 26);
            var rt = Box(content, "EnemyUnit_" + i, x, y, cell, cell, InnerColor, true);
            rt.GetComponent<Image>().raycastTarget = false;
            c.enemyAnims[i] = Portrait(rt, 0, 0, cell);
            c.enemyNames[i] = Label(rt, "Name", "", 15, TextAnchor.UpperCenter, Color.white, -4, cell + 2, cell + 8, 22);
            rt.gameObject.SetActive(false);
            c.enemyCells[i] = rt.gameObject;
        }

        // 보상: 네모 아이콘 칸 (임시 색 칸 + 글자, 아이콘 그림은 나중에)
        Box(content, "Divider2", 24, 484, 448, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        c.rewardText = Label(content, "RewardLabel", "", 20, TextAnchor.MiddleLeft, SubText, 24, 488, 448, 24);
        const int icons = 6;
        const float iconS = 64f, iconGap = 12f;
        c.rewardIcons = new GameObject[icons];
        c.rewardIconBgs = new Image[icons];
        c.rewardIconNames = new Text[icons];
        c.rewardIconCounts = new Text[icons];
        for (int i = 0; i < icons; i++)
        {
            var rt = Box(content, "RewardIcon_" + i, 24 + i * (iconS + iconGap), 512, iconS, iconS, InnerColor, true);
            var img = rt.GetComponent<Image>();
            img.raycastTarget = false;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.6f);
            o.effectDistance = new Vector2(2f, -2f);
            c.rewardIconBgs[i] = img;
            c.rewardIconNames[i] = Label(rt, "Name", "", 16, TextAnchor.MiddleCenter, Color.white, -4, 4, iconS + 8, 24);
            c.rewardIconNames[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            c.rewardIconCounts[i] = Label(rt, "Count", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 30, iconS, 30);
            c.rewardIconCounts[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            rt.gameObject.SetActive(false);
            c.rewardIcons[i] = rt.gameObject;
        }
    }

    private static void BuildButtons(RectTransform root, CampaignMapController c)
    {
        // 시설 (지도 복귀 후 할 일)
        var facilityColor = new Color(0.32f, 0.55f, 0.45f);
        c.recoveryButton = MakeButton(root, "RecoveryButton", "회복소", 1400, 692, 152, 104, facilityColor, 32, out _);
        UnityEventTools.AddPersistentListener(c.recoveryButton.onClick, new UnityAction(c.OnClickRecovery));
        var recruit = MakeButton(root, "RecruitButton", "모병소", 1572, 692, 152, 104, facilityColor, 32, out _);
        recruit.interactable = false; // 다음 순서에 만든다
        var shop = MakeButton(root, "ShopButton", "상점", 1744, 692, 152, 104, facilityColor, 32, out _);
        shop.interactable = false; // 다음 순서에 만든다

        c.attackButton = MakeButton(root, "AttackButton", "출진", 1400, 940, 496, 116, new Color(0.85f, 0.45f, 0.2f), 44, out c.attackLabel);
        UnityEventTools.AddPersistentListener(c.attackButton.onClick, new UnityAction(c.OnClickAttack));
        c.formationButton = MakeButton(root, "FormationButton", "편성", 1400, 812, 496, 112, new Color(0.3f, 0.45f, 0.75f), 40, out _);
        UnityEventTools.AddPersistentListener(c.formationButton.onClick, new UnityAction(c.OnClickFormation));

        // 방향키 이동을 직접 정한다: 시설 줄 ↓ = 편성, 편성 ↓ = 출진 (자동 이동은 회복소 ↓ 가 출진으로 감)
        // ← = 지도 (첫 세력 지역), 시설 줄 안에서는 ←→
        Selectable region = c.regionImages != null && c.regionImages.Length > 0 && c.regionImages[0] != null
            ? c.regionImages[0].GetComponent<Selectable>() : null;
        // 모병소 · 상점은 아직 못 누르는 버튼이라 커서가 가지 않게 둔다 (만들 때 → 연결)
        Nav(c.recoveryButton, null, c.formationButton, region, null);
        Nav(c.formationButton, c.recoveryButton, c.attackButton, region, null);
        Nav(c.attackButton, c.formationButton, null, region, null);
    }

    private static void Nav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (s == null) return;
        s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }

    // ─────────────────────────────────────────────────────────────
    // 회복소 창 (지도 위 전체 화면)
    //   왼쪽: 부활 2칸 · 리더 상처 치료, 오른쪽: 넣을 유닛 목록 (10줄), 오른쪽 아래 [닫기]
    // ─────────────────────────────────────────────────────────────

    private static RecoveryPanel BuildRecoveryPanel(RectTransform root)
    {
        var panelRt = Box(root, "RecoveryPanel", 0, 0, 1920, 1080, ScreenBgColor, false); // 뒤 클릭 막기
        var v = panelRt.gameObject.AddComponent<RecoveryPanel>();

        Label(panelRt, "Title", "회복소", 44, TextAnchor.MiddleLeft, Color.white, 40, 24, 400, 64);
        v.goldText = Label(panelRt, "Gold", "군자금 0", 36, TextAnchor.MiddleRight, Gold, 1296, 24, 584, 64);

        // 부활
        Label(panelRt, "ReviveHeader", "부활", 34, TextAnchor.MiddleLeft, Gold, 40, 104, 300, 44);
        Label(panelRt, "ReviveDesc", $"쓰러진 유닛을 되살린다. 비용 = 유닛 코스트 × {CampaignProgress.ReviveCostPerUnitCost}. 웨이브 {CampaignProgress.ReviveTurns}번 뒤 HP 100%로 복귀.",
            22, TextAnchor.MiddleLeft, SubText, 40, 148, 1020, 36);
        v.reviveSlots = new RecoverySlotView[CampaignProgress.ReviveSlotCount];
        for (int i = 0; i < v.reviveSlots.Length; i++)
            v.reviveSlots[i] = RecoverySlot(panelRt, v, "Revive_" + i, 40 + i * 300, 192, true, i);

        // 치료 칸은 없앴다 (12-15: 지도로 돌아오면 살아 있는 유닛은 모두 HP 100%)
        v.healSlots = new RecoverySlotView[0];

        // 리더 상처 치료
        v.woundText = Label(panelRt, "WoundText", "", 24, TextAnchor.MiddleLeft, new Color(1f, 0.55f, 0.45f), 40, 946, 760, 60);
        v.woundText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.woundButton = MakeButton(panelRt, "WoundButton", $"상처 치료 ({CampaignProgress.WoundCureCost})", 820, 940, 260, 72,
            new Color(0.75f, 0.35f, 0.3f), 26, out _);
        UnityEventTools.AddPersistentListener(v.woundButton.onClick, new UnityAction(v.OnClickCureWound));

        // 오른쪽: 넣을 유닛 목록
        var list = Box(panelRt, "CandidateList", 1100, 104, 796, 830, InnerColor, true);
        list.GetComponent<Image>().raycastTarget = false;
        v.listTitleText = Label(list, "ListTitle", "넣을 유닛", 30, TextAnchor.MiddleLeft, Gold, 24, 12, 748, 48);
        v.listHintText = Label(list, "ListHint", "", 26, TextAnchor.UpperLeft, SubText, 24, 90, 748, 120);
        v.listHintText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.rows = new RecoveryCandidateRow[SquadState.TotalSlots];
        for (int r = 0; r < v.rows.Length; r++)
            v.rows[r] = CandidateRow(list, v, r, 16, 72 + r * 74);

        var close = MakeButton(panelRt, "CloseButton", "닫기", 1700, 952, 196, 104, new Color(0.3f, 0.32f, 0.42f), 36, out _);
        UnityEventTools.AddPersistentListener(close.onClick, new UnityAction(v.OnClickClose));

        // 키보드 범위: 처음 커서 = 부활 첫 칸, Esc = 닫기
        var firstSlot = v.reviveSlots.Length > 0 && v.reviveSlots[0] != null ? v.reviveSlots[0].GetComponent<Button>() : null;
        URBuildUtil.AddKeyboardScope(panelRt.gameObject, firstSlot != null ? firstSlot : close, new UnityAction(v.OnClickClose));

        panelRt.gameObject.SetActive(false);
        return v;
    }

    private static RecoverySlotView RecoverySlot(RectTransform parent, RecoveryPanel v, string name, float x, float y, bool revive, int index)
    {
        const float w = 280f, h = 300f;
        var rt = Box(parent, name, x, y, w, h, new Color(0.36f, 0.37f, 0.46f), true);
        var slot = rt.gameObject.AddComponent<RecoverySlotView>();
        slot.frame = rt.GetComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = slot.frame;
        if (revive) UnityEventTools.AddIntPersistentListener(btn.onClick, v.OnClickReviveSlot, index);
        else UnityEventTools.AddIntPersistentListener(btn.onClick, v.OnClickHealSlot, index);

        Box(rt, "Inner", 4, 4, w - 8, h - 8, InnerColor, true).GetComponent<Image>().raycastTarget = false;
        slot.anim = Portrait(rt, 40, 12, 200);
        slot.emptyText = Label(rt, "Empty", "+ 비어 있음", 26, TextAnchor.MiddleCenter, SubText, 0, 110, w, 40);
        slot.nameText = Label(rt, "Name", "", 28, TextAnchor.MiddleCenter, Color.white, 0, 214, w, 36);
        slot.infoText = Label(rt, "Info", "", 22, TextAnchor.UpperCenter, Gold, 0, 250, w, 48);

        slot.removeButton = MakeButton(rt, "RemoveButton", "빼기", w - 100, 10, 90, 44, new Color(0.8f, 0.25f, 0.2f), 22, out _);
        if (revive) UnityEventTools.AddIntPersistentListener(slot.removeButton.onClick, v.OnClickRemoveRevive, index);
        else UnityEventTools.AddIntPersistentListener(slot.removeButton.onClick, v.OnClickRemoveHeal, index);
        slot.removeButton.gameObject.SetActive(false);
        return slot;
    }

    private static RecoveryCandidateRow CandidateRow(RectTransform parent, RecoveryPanel v, int index, float x, float y)
    {
        const float w = 764f, h = 68f;
        var rt = Box(parent, "Row_" + index, x, y, w, h, new Color(0.22f, 0.23f, 0.3f), true);
        var row = rt.gameObject.AddComponent<RecoveryCandidateRow>();
        row.button = rt.gameObject.AddComponent<Button>();
        row.button.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddIntPersistentListener(row.button.onClick, v.OnClickCandidate, index);
        row.anim = Portrait(rt, 6, 2, 64);
        row.nameText = Label(rt, "Name", "", 26, TextAnchor.MiddleLeft, Color.white, 84, 0, 300, h);
        row.hpText = Label(rt, "Hp", "", 22, TextAnchor.MiddleLeft, SubText, 390, 0, 220, h);
        row.costText = Label(rt, "Cost", "", 26, TextAnchor.MiddleRight, Gold, 600, 0, 148, h);
        rt.gameObject.SetActive(false);
        return row;
    }

    // 유닛 그림은 100x100 프레임 가운데에 작게(약 40%) 그려져 있다 → 확대하고 칸 밖은 잘라낸다 (메인 화면과 같은 값)
    private const float PortraitZoom = 2.4f;
    private const float PortraitCenterUp = 0.12f;

    private static UIFrameAnimator Portrait(RectTransform parent, float x, float y, float size)
    {
        var holder = Box(parent, "Portrait", x, y, size, size, Color.clear, false);
        holder.GetComponent<Image>().raycastTarget = false;
        holder.gameObject.AddComponent<RectMask2D>();
        float img = size * PortraitZoom;
        var rt = Box(holder, "Image", (size - img) / 2f, (size - img) / 2f + img * PortraitCenterUp, img, img, Color.white, false);
        var image = rt.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        var anim = rt.gameObject.AddComponent<UIFrameAnimator>();
        anim.target = image;
        return anim;
    }

    // ─────────────────────────────────────────────────────────────
    // 정세 보고 창 (지도 가운데, 뒤는 어둡게)
    //   제목 "정세 보고 — N턴" + 줄 5개 (왼쪽 색 띠 · 글 · 오른쪽 [가기]) + 아래 [확인]
    // ─────────────────────────────────────────────────────────────

    private static NewsPanel BuildNewsPanel(RectTransform root)
    {
        var dim = Box(root, "NewsPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.6f), false); // 뒤 클릭 막기
        var v = dim.gameObject.AddComponent<NewsPanel>();
        const float w = 1240f, rowH = 72f, rowGap = 10f, facH = 40f, facGap = 4f;
        const int facN = 4;
        int n = CampaignProgress.MaxNews;
        float facY = 130f;
        float newsY = facY + facN * (facH + facGap) + 24f;
        float h = newsY + n * (rowH + rowGap) + 130f;
        var box = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);

        // 제목: [N] 턴 정세 보고 — 숫자는 슬롯머신처럼 도는 창 안에 (위아래로 넘친 숫자는 가려짐)
        const float vpW = 150f, vpH = 88f;
        var vp = Box(box, "TurnViewport", 40, 22, vpW, vpH, new Color(0f, 0f, 0f, 0.35f), true);
        vp.GetComponent<Image>().raycastTarget = false;
        vp.gameObject.AddComponent<RectMask2D>();
        v.turnViewport = vp;
        Text TurnNumber(string name)
        {
            var t = Label(vp, name, "", 68, TextAnchor.MiddleCenter, Color.white, 0, 0, vpW, vpH);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }
        v.turnTextA = TurnNumber("TurnA");
        v.turnTextB = TurnNumber("TurnB");
        v.turnTextB.rectTransform.anchoredPosition = new Vector2(0f, -vpH);
        Label(box, "Title", "턴 정세 보고", 44, TextAnchor.MiddleLeft, Gold, 40 + vpW + 18, 22, 600, vpH);

        // 세력 줄 (단계 · 점령도 · 위협도)
        v.factionRows = new GameObject[facN];
        v.factionTexts = new Text[facN];
        for (int i = 0; i < facN; i++)
        {
            var row = Box(box, "Faction_" + i, 40, facY + i * (facH + facGap), w - 80, facH, new Color(1f, 1f, 1f, 0.05f), true);
            row.GetComponent<Image>().raycastTarget = false;
            v.factionTexts[i] = Label(row, "Text", "", 26, TextAnchor.MiddleLeft, Color.white, 20, 0, w - 120, facH);
            v.factionTexts[i].supportRichText = true;
            v.factionRows[i] = row.gameObject;
        }
        Label(box, "NewsLabel", "챙길 일", 22, TextAnchor.LowerLeft, new Color(0.7f, 0.72f, 0.78f), 44, newsY - 30, 300, 26);

        // 챙길 일 줄 (위험 · 기회 · 알림)
        v.rows = new GameObject[n];
        v.markers = new Image[n];
        v.rowTexts = new Text[n];
        v.goButtons = new Button[n];
        for (int i = 0; i < n; i++)
        {
            var row = Box(box, "Row_" + i, 40, newsY + i * (rowH + rowGap), w - 80, rowH, InnerColor, true);
            row.GetComponent<Image>().raycastTarget = false;
            v.markers[i] = Box(row, "Marker", 0, 0, 14, rowH, Color.white, false).GetComponent<Image>();
            v.markers[i].raycastTarget = false;
            v.rowTexts[i] = Label(row, "Text", "", 25, TextAnchor.MiddleLeft, Color.white, 36, 0, w - 80 - 36 - 190, rowH);
            v.rowTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            v.goButtons[i] = MakeButton(row, "GoButton", "가기", w - 80 - 170, 10, 150, rowH - 20, new Color(0.32f, 0.55f, 0.45f), 28, out _);
            UnityEventTools.AddIntPersistentListener(v.goButtons[i].onClick, new UnityAction<int>(v.OnClickGo), i);
            CenterPivot(row);
            v.rows[i] = row.gameObject;
        }
        v.emptyText = Label(box, "Empty", "특별히 챙길 일은 없다.", 26, TextAnchor.MiddleLeft, new Color(0.6f, 0.62f, 0.68f), 60, newsY, w - 120, rowH);

        var ok = MakeButton(box, "CloseButton", "확인", (w - 300) / 2f, h - 112, 300, 88, new Color(0.85f, 0.45f, 0.2f), 36, out _);
        UnityEventTools.AddPersistentListener(ok.onClick, new UnityAction(v.OnClickClose));
        v.closeButton = ok;
        // 키보드 범위: 처음 커서 = 확인, Esc = 닫기 (연출 중이면 건너뛰기)
        URBuildUtil.AddKeyboardScope(dim.gameObject, ok, new UnityAction(v.OnClickClose));
        dim.gameObject.SetActive(false);
        return v;
    }

    /// <summary>톡 튀는 연출용: 왼쪽 위 기준으로 놓은 칸의 기준점을 가운데로 옮긴다 (자리는 그대로).</summary>
    private static void CenterPivot(RectTransform rt)
    {
        var size = rt.sizeDelta;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(size.x / 2f, -size.y / 2f);
    }

    // ─────────────────────────────────────────────────────────────
    // 클리어 창 (모든 세력 멸망)
    // ─────────────────────────────────────────────────────────────

    private static void BuildClearPanel(RectTransform root, CampaignMapController c)
    {
        var dim = Box(root, "ClearPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.7f), false); // 뒤 클릭 막기
        const float w = 960f, h = 480f;
        var box = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        Label(box, "Title", "천하 통일!", 64, TextAnchor.MiddleCenter, Gold, 0, 40, w, 90);
        c.clearText = Label(box, "Text", "", 30, TextAnchor.UpperCenter, Color.white, 60, 160, w - 120, 150);
        c.clearText.horizontalOverflow = HorizontalWrapMode.Wrap;
        c.clearText.lineSpacing = 1.25f;
        var btn = MakeButton(box, "MainMenuButton", "메인으로", (w - 320) / 2f, h - 140, 320, 100, new Color(0.85f, 0.45f, 0.2f), 38, out _);
        UnityEventTools.AddPersistentListener(btn.onClick, new UnityAction(c.OnClickMainMenu));
        URBuildUtil.AddKeyboardScope(dim.gameObject, btn, null); // 클리어 창: 커서 = 메인으로
        dim.gameObject.SetActive(false);
        c.clearPanel = dim.gameObject;
    }

    // ─────────────────────────────────────────────────────────────
    // 공통 (메인 화면 빌더와 같은 방식: 부모 왼쪽 위 기준, y는 아래로)
    // ─────────────────────────────────────────────────────────────

    private static Button MakeButton(RectTransform parent, string name, string label, float x, float y, float w, float h, Color color, int size, out Text text)
    {
        var rt = Box(parent, name, x, y, w, h, color, true);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = rt.GetComponent<Image>();
        text = Label(rt, "Label", label, size, TextAnchor.MiddleCenter, Color.white, 0, 0, w, h);
        return btn;
    }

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
}
