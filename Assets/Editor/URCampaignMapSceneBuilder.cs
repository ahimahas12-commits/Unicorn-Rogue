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
///   · 가운데 지도: 중국 지도를 나눈 땅 덩어리 (땅마다 따로, 주인 색). 땅 위에 이름 · 남은 수비 · 나와 있는 장수. 땅 그림은 URCampaignMapArt가 만든다
///   · 오른쪽 정보 뷰: 평소 = 메뉴 [회복소] [모병소] [편성] · [쉬기] [출진 준비], 출진 준비 = 고른 땅의 정보 · 부대 · [뒤로] [출진] / [땅 얻기]
///   · 버튼 색은 URButtonColor (같은 행동 = 같은 색)
///   · 회복소 · 모병소 · 연구소 (왼쪽 아이콘 줄로 서로 넘어감, 지도 자리 + 정보 뷰 자리에 주인 · 대사 · [확인]), 편성 패널 (메인 화면과 같은 것), 클리어 창 (처음엔 꺼짐)
///   · 본거지 총공격 화면 (문 3개 · 부대 고르기 · 남은 적 · 보상 · 물러나기 확인 창 · 가방, 처음엔 꺼짐)
///   · 전황 일지 창 (턴이 지날 때마다: 소식 최대 5개 + [가기], 목표, 방금 싸운 땅, [확인])
/// 먼저 2번(웨이브 · 천하 지도 데이터)을 실행해야 한다. 땅 수 · 본거지 위치 · 세력 수를 바꾸면 이 메뉴를 다시 실행.
/// 빌드 씬 목록에도 넣는다.
/// </summary>
public static class URCampaignMapSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/CampaignMap.unity";
    private const string FontSrc = "Assets/Art/Fonts/Galmuri11.ttf";

    private const float MapX = 24f, MapY = 96f, MapW = 1352f, MapH = 960f;
    // 본거지 글 묶음의 크기
    private const float RegionW = 190f;

    private static readonly Color ScreenBgColor = new Color(0.16f, 0.15f, 0.19f);
    private static readonly Color SelectColor = new Color(1f, 0.85f, 0.3f);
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
        URMainMenuSceneBuilder.Prepare(); // 그 빌더의 부품 (버튼 글 · 아이템 카드)을 함께 쓴다

        var campaign = AssetDatabase.LoadAssetAtPath<CampaignData>(URWaveDataBuilder.CampaignPath);
        if (campaign == null)
        {
            Debug.LogError("[URCampaignMapSceneBuilder] 천하 지도 데이터가 없습니다. 먼저 Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기를 실행하세요.");
            return;
        }

        if (campaign.lands == null || campaign.lands.Length != URCampaignMapArt.RegionNames.Length)
        {
            Debug.LogError("[URCampaignMapSceneBuilder] 땅 데이터가 없습니다. 먼저 Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기를 다시 실행하세요.");
            return;
        }

        var art = URCampaignMapArt.Build(); // 땅 그림 (땅마다)
        if (art == null) return;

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
        BuildMap(root, c, campaign, art);
        BuildSide(root, c, campaign);
        c.recoveryPanel = BuildRecoveryPanel(root, c);
        c.recruitPanel = BuildRecruitPanel(root, c);
        c.recruitBasics = MetaProgress.BasicUnits
            .Select(n => AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{n}.asset")).Where(u => u != null).ToArray();
        c.formationView = URMainMenuSceneBuilder.BuildFormationPanel(root); // 지도 위에 덮이도록
        URMainMenuSceneBuilder.AddFormationDismiss(c.formationView); // [내보내기]
        AddFormationSquads(c.formationView); // [부대 N] · 공용 대기 칸
        URMainMenuSceneBuilder.AddFormationGear(c.formationView); // 아이템 보관함
        c.researchPanel = BuildResearchPanel(root, c); // 편성 창 다음 (숙련도 칸을 그 빌더의 글꼴 · 그림으로 만든다)
        c.newsPanel = BuildNewsPanel(root, campaign); // 턴이 지날 때마다
        c.eventPanel = BuildEventPanel(root, campaign, c);
        BuildRestPanel(root, c);
        c.assaultPanel = BuildAssaultPanel(root);
        BuildClearPanel(root, c); // 맨 위
        // 키보드: 지도 전체가 한 범위 (처음 커서 = 출진 준비, Esc = 출진 준비 화면에서 뒤로), 회복소 · 편성 · 클리어 창이 열리면 그 창으로
        c.keyboardScope = URBuildUtil.AddKeyboardScope(root.gameObject, c.prepareButton, new UnityAction(c.OnClickSortieBack));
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
        // 12-15 테스트 부대: 전열 경보병 · 곽준 · 빈칸 / 후열 의용궁병 · 의용궁병 · 빈칸 / 대기 단창기병 2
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
        var mainBtn = MakeButton(root, "MainMenuButton", "메인으로", 230, 12, 170, 56, URButtonColor.Back, 26, out _);
        UnityEventTools.AddPersistentListener(mainBtn.onClick, new UnityAction(c.OnClickMainMenu));
        // 가진 병법서 (보병 · 궁병 · 기병) · 공적
        c.inventoryText = Label(root, "InventoryText", "", 26, TextAnchor.MiddleCenter, new Color(0.75f, 0.85f, 1f), 730, 0, 460, 80);
        c.goldText = Label(root, "GoldText", "군자금 0", 34, TextAnchor.MiddleRight, Gold, 1290, 0, 310, 80);
        c.turnText = Label(root, "TurnText", "1 턴", 36, TextAnchor.MiddleRight, Color.white, 1620, 0, 268, 80);
    }

    // ─────────────────────────────────────────────────────────────
    // 가운데 지도 (땅마다 한 덩어리 = 주인 색, 위에 이름 · 수비 · 장수. 본거지는 성 그림도)
    //   아래부터: 바탕 (바다) → 땅 (모양대로 클릭) → 강 → 경계선 → 테두리 → 글
    // ─────────────────────────────────────────────────────────────

    private static void BuildMap(RectTransform root, CampaignMapController c, CampaignData data, URCampaignMapArt.Result art)
    {
        var map = Box(root, "Map", MapX, MapY, MapW, MapH, Color.white, false);
        var bg = map.GetComponent<Image>();
        bg.sprite = art.baseMap;
        bg.raycastTarget = false;

        // 본거지 (성 그림이 있는 땅)와 그 자리
        var capitals = new System.Collections.Generic.Dictionary<string, Vector2> { { data.playerRegionName, data.playerMapPosition } };
        foreach (var f in data.factions) capitals[f.regionName] = f.mapPosition;

        int n = data.lands.Length;
        c.landImages = new Image[n];
        c.landButtons = new Selectable[n];
        c.landFrames = new Image[n];
        c.landMarks = new MapLandMark[n];
        c.landSelectedColor = SelectColor;
        var centers = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            string name = data.lands[i].landName;
            centers[i] = capitals.TryGetValue(name, out var p) ? p : new Vector2(art.centers[i].x * MapW, art.centers[i].y * MapH);
            c.landImages[i] = Land(map, "Land_" + name, centers[i], art.lands[i], c, i, out var btn);
            c.landButtons[i] = btn;
            UnityEventTools.AddIntPersistentListener(btn.onClick, c.OnClickLand, i);
        }

        MapLayer(map, "Rivers", art.rivers, Color.white);
        MapLayer(map, "Borders", art.borders, Color.white);

        // 고른 땅 · 갈 수 있는 땅의 테두리 (고른 땅의 것을 맨 위로 올리므로 따로 묶는다)
        var frames = Box(map, "Frames", 0, 0, MapW, MapH, Color.clear, false);
        frames.GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < n; i++)
        {
            c.landFrames[i] = MapLayer(frames, data.lands[i].landName, art.selects[i], SelectColor);
            c.landFrames[i].enabled = false;
        }

        for (int i = 0; i < n; i++)
            c.landMarks[i] = Mark(map, data.lands[i].landName, centers[i], capitals.ContainsKey(data.lands[i].landName) ? art.castle : null);

        // 땅을 옮기는 장수: 땅 표시 위를 걸어간다 (12-26). 기준 = 땅의 가운데
        var walker = Box(map, "GeneralWalker", 0, 0, 0, 0, Color.clear, false);
        walker.GetComponent<Image>().raycastTarget = false;
        const float size = 150f;
        c.generalWalkerAnim = Portrait(walker, -size / 2f, -size / 2f - 24f, size, 3f, 0.02f);
        var walkImg = (RectTransform)c.generalWalkerAnim.transform; // 좌우로 뒤집어도 제자리에 있게 기준점을 가운데로
        walkImg.pivot = new Vector2(0.5f, 0.5f);
        walkImg.anchoredPosition += new Vector2(walkImg.sizeDelta.x / 2f, -walkImg.sizeDelta.y / 2f);
        c.generalWalkerName = MapLabel(walker, "Name", "", 28, Gold, 0, 62, 260, 40);
        c.generalWalker = walker;
        walker.gameObject.SetActive(false);
    }

    /// <summary>땅 하나. 버튼(키보드 커서 자리)은 이름 둘레, 그 안의 땅 그림은 지도 전체에 맞추고 모양대로만 눌린다.</summary>
    private static Image Land(RectTransform map, string name, Vector2 center, Sprite sprite, CampaignMapController c, int index, out Button btn)
    {
        const float w = 120f, h = 80f;
        float x = center.x - w / 2f, y = center.y - h / 2f;
        var area = Box(map, name, x, y, w, h, Color.clear, false);
        area.GetComponent<Image>().raycastTarget = false;
        var land = Box(area, "Land", -x, -y, MapW, MapH, Color.white, false).GetComponent<Image>();
        land.sprite = sprite;
        land.gameObject.AddComponent<AlphaHitImage>();
        btn = area.gameObject.AddComponent<Button>();
        btn.targetGraphic = land;
        btn.transition = Selectable.Transition.None; // 눌러도 색이 변하지 않는다 (고른 땅은 금색 테두리)
        var focus = area.gameObject.AddComponent<MapLand>();
        focus.owner = c;
        focus.land = index;
        return land;
    }

    /// <summary>지도 전체 크기의 그림 한 겹 (클릭 안 됨).</summary>
    private static Image MapLayer(RectTransform map, string name, Sprite sprite, Color color)
    {
        var img = Box(map, name, 0, 0, MapW, MapH, color, false).GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>땅 위 표시. castle이 있으면 본거지: 성 그림 · 큰 이름 · 주인 이름까지.</summary>
    private static MapLandMark Mark(RectTransform map, string name, Vector2 p, Sprite castle)
    {
        var rt = Box(map, "Mark_" + name, p.x, p.y, 0, 0, Color.clear, false);
        rt.GetComponent<Image>().raycastTarget = false;
        var m = rt.gameObject.AddComponent<MapLandMark>();
        float y = 0f; // 수비 칸 줄의 가운데
        if (castle != null)
        {
            var icon = Box(rt, "Castle", -26, -74, 52, 44, Color.white, false).GetComponent<Image>();
            icon.sprite = castle;
            icon.raycastTarget = false;
            m.nameText = MapLabel(rt, "Name", name, 34, Color.white, 0, -14, RegionW, 44);
            m.ownerText = MapLabel(rt, "Owner", "", 22, Color.white, 0, 16, RegionW, 32);
            y = 41f;
        }
        else
        {
            m.nameText = MapLabel(rt, "Name", name, 26, Color.white, 0, -10, 160, 34);
            y = 18f;
        }

        // 남은 수비 칸 (검은 테두리 안의 작은 네모, 최대 5칸)
        const float pipW = 18f, pipH = 12f, step = 21f;
        m.pips = new Image[5];
        for (int i = 0; i < m.pips.Length; i++)
        {
            var pip = Box(rt, "Pip_" + i, i * step - 2.5f * step, y - pipH / 2f, pipW, pipH, m.pipOnColor, false);
            m.pips[i] = pip.GetComponent<Image>();
            m.pips[i].raycastTarget = false;
            var o = pip.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.06f, 0.05f, 0.06f, 1f);
            o.effectDistance = new Vector2(2f, -2f);
        }
        m.noteText = MapLabel(rt, "Note", "", 20, Gold, 0, y, RegionW, 30);

        // 나와 있는 장수의 얼굴: 이름 왼쪽
        const float face = 54f;
        var box = Box(rt, "General", castle != null ? -104 : -100, castle != null ? -46 : -36, face, face, new Color(0.85f, 0.25f, 0.2f), true);
        box.GetComponent<Image>().raycastTarget = false;
        Box(box, "Inner", 3, 3, face - 6, face - 6, InnerColor, true).GetComponent<Image>().raycastTarget = false;
        m.generalAnim = Portrait(box, 4, 4, face - 8, 3f, 0.08f);
        m.generalBox = box.gameObject;
        box.gameObject.SetActive(false);
        return m;
    }

    /// <summary>지도 위 글 (가운데 좌표 기준, 어떤 땅 색 위에서도 읽히게 검은 외곽선).</summary>
    private static Text MapLabel(RectTransform map, string name, string value, int size, Color color, float cx, float cy, float w, float h)
    {
        var t = Label(map, name, value, size, TextAnchor.MiddleCenter, color, cx - w / 2f, cy - h / 2f, w, h);
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.06f, 0.05f, 0.06f, 1f);
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    // ─────────────────────────────────────────────────────────────
    // 오른쪽 정보 뷰: 평소 = 메뉴, 출진 준비 = 웨이브 정보 · 보상 · 출진 (둘 중 하나만 켠다). 시설의 주인은 시설 창이 따로 덮는다
    // ─────────────────────────────────────────────────────────────

    private const float SideX = 1400f, SideW = 496f, SideH = MapH;
    /// <summary>정보 뷰 안의 왼쪽 여백 · 안쪽 폭 · 맨 아래 큰 버튼 ([출진 준비] · [출진] · [확인]은 모두 같은 자리)</summary>
    private const float Pad = 24f, InW = SideW - Pad * 2f, BigY = SideH - 24f - BigH, BigH = 104f;

    private static void BuildSide(RectTransform root, CampaignMapController c, CampaignData data)
    {
        var side = Box(root, "SidePanel", SideX, MapY, SideW, SideH, PanelColor, true);
        side.GetComponent<Image>().raycastTarget = false;
        BuildMenu(View(side, "MenuView"), c);
        var sortie = View(side, "SortieView");
        c.menuView = side.Find("MenuView").gameObject;
        c.sortieView = sortie.gameObject;
        BuildInfo(sortie, c, data);
        BuildSquadBar(root, c);
        BuildSortieButtons(sortie, c);
        sortie.gameObject.SetActive(false);
    }

    private static RectTransform View(RectTransform parent, string name)
    {
        var v = Box(parent, name, 0, 0, SideW, SideH, Color.clear, false);
        v.GetComponent<Image>().raycastTarget = false;
        return v;
    }

    private static void BuildMenu(RectTransform view, CampaignMapController c)
    {
        Label(view, "Title", "무엇을 할까?", 30, TextAnchor.MiddleLeft, Gold, Pad, 18, InW, 48);
        // 시설이 늘면 (대장간 등) 여기에 한 줄 더 (그림은 CampaignMapController.RefreshMenuPictures)
        c.menuAnims = new UIFrameAnimator[5];
        c.eventButton = MenuButton(view, "EventButton", "이벤트", 0, new UnityAction(c.OnClickEvent), new Color(0.44f, 0.2f, 0.18f), out c.eventNote, out c.menuAnims[4]);
        // 골라야 할 이벤트가 있으면: 오른쪽 위 모서리의 빨간 느낌표
        var badge = Box((RectTransform)c.eventButton.transform, "Badge", InW - 26, -14, 40, 40, new Color(0.87f, 0.22f, 0.19f), true);
        badge.GetComponent<Image>().raycastTarget = false;
        Label(badge, "Mark", "!", 30, TextAnchor.MiddleCenter, Color.white, 0, 0, 40, 40);
        c.eventBadge = badge.gameObject;
        badge.gameObject.SetActive(false);
        c.recoveryButton = MenuButton(view, "RecoveryButton", "회복소", 1, new UnityAction(c.OnClickRecovery), new Color(0.20f, 0.36f, 0.30f), out c.recoveryNote, out c.menuAnims[0]);
        c.recruitButton = MenuButton(view, "RecruitButton", "모병소", 2, new UnityAction(c.OnClickRecruit), new Color(0.42f, 0.27f, 0.17f), out c.recruitNote, out c.menuAnims[1]);
        c.researchButton = MenuButton(view, "ResearchButton", "연구소", 3, new UnityAction(c.OnClickResearch), new Color(0.31f, 0.24f, 0.44f), out c.researchNote, out c.menuAnims[2]);
        c.formationButton = MenuButton(view, "FormationButton", "편성", 0, new UnityAction(c.OnClickFormation), new Color(0.24f, 0.31f, 0.42f), out c.formationNote, out c.menuAnims[3]);
        ((RectTransform)c.formationButton.transform).anchoredPosition = new Vector2(Pad, -(BigY - 16f - 96f)); // 시설과 떨어뜨려 [출진 준비] 바로 위에
        // [쉬기]는 작게: 턴을 넘기는 큰 일은 대개 출진이다
        const float restW = 132f, gap = 12f;
        c.restButton = MakeButton(view, "RestButton", "쉬기", Pad, BigY, restW, BigH, URButtonColor.Confirm, 34, out _);
        UnityEventTools.AddPersistentListener(c.restButton.onClick, new UnityAction(c.OnClickRest));
        c.prepareButton = MakeButton(view, "PrepareButton", "출진 준비", Pad + restW + gap, BigY, InW - restW - gap, BigH, URButtonColor.Go, 44, out _);
        UnityEventTools.AddPersistentListener(c.prepareButton.onClick, new UnityAction(c.OnClickPrepare));

        var list = new[] { c.eventButton, c.recoveryButton, c.recruitButton, c.researchButton, c.formationButton, c.prepareButton };
        for (int i = 0; i < list.Length; i++)
            Nav(list[i], i > 0 ? list[i - 1] : null, i + 1 < list.Length ? list[i + 1] : null, i == list.Length - 1 ? c.restButton : null, null);
        Nav(c.restButton, c.formationButton, null, null, c.prepareButton);
    }

    /// <summary>메뉴 한 줄: 왼쪽 = 색 바탕 (tint) 위의 주인 그림, 그 옆 이름, 짧은 안내는 오른쪽.</summary>
    private static Button MenuButton(RectTransform view, string name, string label, int row, UnityAction onClick, Color tint, out Text note, out UIFrameAnimator anim)
    {
        const float h = 96f, gap = 16f;
        var btn = OpenButton(view, name, "", Pad, 80 + row * (h + gap), InW, h, 36);
        var rt = (RectTransform)btn.transform;
        var tile = Box(rt, "Picture", 3, 3, 100, h - 6, tint, true);
        tile.GetComponent<Image>().raycastTarget = false;
        anim = Portrait(tile, 0, (h - 6 - 100f) / 2f, 100, label == "편성" ? 2.9f : 3.33f, 0.03f); // 장수는 무기까지 커서 조금 작게
        Label(rt, "Name", label, 36, TextAnchor.MiddleLeft, Color.white, 122, 0, 130, h);
        note = Label(rt, "Note", "", 24, TextAnchor.MiddleRight, SubText, 236, 30, InW - 258, h - 60);
        note.horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 안내 ("위독 2명 · 쓰러짐 3")는 글자를 줄여 한 줄에
        note.verticalOverflow = VerticalWrapMode.Truncate;
        note.resizeTextForBestFit = true;
        note.resizeTextMinSize = 16;
        note.resizeTextMaxSize = 24;
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        return btn;
    }

    /// <summary>수비 칸이 가장 많은 땅의 칸 수</summary>
    private static int MaxPips(CampaignData data) => data.lands.Max(l => l.defense);

    private static void BuildInfo(RectTransform view, CampaignMapController c, CampaignData data)
    {
        var content = Box(view, "Info", 0, 0, SideW, 730, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        c.infoContent = content.gameObject;

        // 땅 이름 · 주인 (왼쪽), 지키는 장수 · 토벌 단계 (오른쪽)
        c.factionNameText = Label(content, "FactionName", "", 34, TextAnchor.MiddleLeft, Color.white, 24, 14, 448, 52);
        c.stageText = Label(content, "Stage", "", 26, TextAnchor.MiddleRight, Gold, 24, 14, 448, 52);

        c.defenseLabel = Label(content, "DefenseLabel", "수비", 24, TextAnchor.MiddleLeft, SubText, 24, 66, 200, 36);
        c.defenseText = Label(content, "DefenseValue", "", 24, TextAnchor.MiddleRight, Color.white, 248, 66, 224, 36);
        int pips = MaxPips(data);
        float pipW = (448f - (pips - 1) * 12f) / pips;
        c.defensePips = new Image[pips];
        for (int i = 0; i < pips; i++)
        {
            var pip = Box(content, "Pip_" + i, 24 + i * (pipW + 12f), 106, pipW, 28, InnerColor, true);
            var img = pip.GetComponent<Image>();
            img.raycastTarget = false;
            c.defensePips[i] = img;
        }

        // 땅 특성: 이름만 작게, 올리면 효과가 수비 칸 위를 덮는다. 버튼이 아니라서 버튼 색을 쓰지 않는다
        var traitColor = new Color(0.62f, 0.85f, 1f);
        var chip = Box(content, "TraitChip", 84, 67, 190, 34, InnerColor, true); // 마우스 감지를 위해 raycastTarget 켜둠
        c.traitChip = chip.gameObject.AddComponent<LandTraitChip>();
        c.traitChip.label = Label(chip, "Label", "", 22, TextAnchor.MiddleCenter, traitColor, 0, 0, 190, 34);
        var tip = Box(content, "TraitTip", 24, 103, 448, 40, new Color(0.06f, 0.07f, 0.1f), true);
        tip.GetComponent<Image>().raycastTarget = false;
        c.traitChip.tip = tip.gameObject;
        c.traitChip.tipText = Label(tip, "Text", "", 22, TextAnchor.MiddleCenter, traitColor, 0, 0, 448, 40);
        c.traitChip.tipText.supportRichText = true;
        URBuildUtil.MakeSelectable(chip.gameObject); // 키보드 커서가 오면 효과
        tip.gameObject.SetActive(false);

        // 나와 있는 장수: 이름 + 얼굴 (지도 위의 장수 표시와 같은 빨간 테두리), 올리면 언제 싸우는지가 수비 줄을 덮는다
        const float genW = 190f, face = 52f;
        var gen = Box(content, "GeneralChip", 472 - genW, 12, genW, face, Color.clear, false); // 마우스 감지를 위해 raycastTarget 켜둠
        c.generalChip = gen.gameObject.AddComponent<GeneralChip>();
        c.generalChip.selectable = URBuildUtil.MakeSelectable(gen.gameObject);
        c.generalChip.nameText = Label(gen, "Name", "", 26, TextAnchor.MiddleRight, Gold, 0, 2, genW - face - 10f, face);
        var faceBox = Box(gen, "Face", genW - face, 0, face, face, new Color(0.85f, 0.25f, 0.2f), true);
        faceBox.GetComponent<Image>().raycastTarget = false;
        Box(faceBox, "Inner", 3, 3, face - 6, face - 6, InnerColor, true).GetComponent<Image>().raycastTarget = false;
        c.generalChip.anim = Portrait(faceBox, 4, 4, face - 8, 3f, 0.08f);
        var genTip = Box(gen, "Tip", genW - 330f, face + 4f, 330, 40, new Color(0.06f, 0.07f, 0.1f), true);
        genTip.GetComponent<Image>().raycastTarget = false;
        c.generalChip.tip = genTip.gameObject;
        c.generalChip.tipText = Label(genTip, "Text", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 330, 40);
        genTip.gameObject.SetActive(false);
        gen.gameObject.SetActive(false);

        Box(content, "Divider", 24, 222, 448, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        c.nextWaveLabel = Label(content, "NextWaveLabel", "", 24, TextAnchor.MiddleLeft, SubText, 24, 142, 448, 36);
        c.nextWaveText = Label(content, "NextWave", "", 24, TextAnchor.MiddleLeft, Color.white, 24, 180, 448, 34);
        c.nextWaveText.horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 안내는 글자를 줄여 한 줄에
        c.nextWaveText.verticalOverflow = VerticalWrapMode.Truncate;
        c.nextWaveText.resizeTextForBestFit = true;
        c.nextWaveText.resizeTextMinSize = 16;
        c.nextWaveText.resizeTextMaxSize = 24;

        // 등장 유닛: 그림만 (올리면 이름), 한 줄 6칸 × 2줄
        c.enemyLabel = Label(content, "EnemyUnitsLabel", "등장 유닛", 24, TextAnchor.MiddleLeft, SubText, 24, 236, 200, 32);
        c.enemyLevelText = Label(content, "EnemyLevel", "", 26, TextAnchor.MiddleRight, Gold, 248, 236, 224, 32);
        const int cols = CampaignMapController.EnemyCols, cells = 12;
        const float gap = 8f, cell = (448f - (cols - 1) * gap) / cols;
        c.enemyCells = new EnemyUnitCell[cells];
        for (int i = 0; i < cells; i++)
            c.enemyCells[i] = EnemyCell(content, i, 24 + i % cols * (cell + gap), 276 + i / cols * (cell + gap), cell);

        // 보상: 이번 턴에 걸린 아이템 한 줄, 그 아래 나머지 보상 칸 (어두운 칸 + 색 글자). 버튼이 아니므로 버튼 색을 바탕에 쓰지 않는다
        var line = Box(content, "Divider2", 24, 448, 448, 2, new Color(1f, 1f, 1f, 0.15f), false);
        line.GetComponent<Image>().raycastTarget = false;
        c.rewardDivider = line.gameObject;
        c.rewardText = Label(content, "RewardLabel", "", 24, TextAnchor.MiddleLeft, SubText, 24, 458, 448, 36);
        c.gearCard = URMainMenuSceneBuilder.GearCard(content, "GearReward", 24, 498, 448, 86, 26, 22);
        // 보이는 칸끼리 폭을 나눠 가진다 (보통 3 ~ 4칸, 가장 많으면 6칸)
        var row = Box(content, "RewardRow", 24, 598, 448, 94, Color.clear, false);
        row.GetComponent<Image>().raycastTarget = false;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        const int icons = 6;
        c.rewardIcons = new GameObject[icons];
        c.rewardIconNames = new Text[icons];
        c.rewardIconCounts = new Text[icons];
        for (int i = 0; i < icons; i++)
        {
            var rt = Box(row, "Reward_" + i, 0, 0, 68, 94, InnerColor, true);
            rt.GetComponent<Image>().raycastTarget = false;
            // 그림 (둥근 칸)이 스스로 폭을 요구하지 않게
            var size = rt.gameObject.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = 0f;
            size.flexibleWidth = 1f;
            c.rewardIconNames[i] = Label(rt, "Name", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 8, 68, 36);
            c.rewardIconCounts[i] = Label(rt, "Count", "", 28, TextAnchor.MiddleCenter, Color.white, 0, 46, 68, 38);
            foreach (var t in new[] { c.rewardIconNames[i], c.rewardIconCounts[i] })
            {
                StretchX(t.rectTransform);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; // 칸이 좁으면 (5 ~ 6칸) 글자를 줄여 한 줄에
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 14;
                t.resizeTextMaxSize = t.fontSize;
            }
            rt.gameObject.SetActive(false);
            c.rewardIcons[i] = rt.gameObject;
        }
    }

    /// <summary>부모 폭에 맞춰 늘어난다 (높이와 위아래 자리는 그대로).</summary>
    private static void StretchX(RectTransform rt)
    {
        rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
        rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
        rt.offsetMin = new Vector2(0f, rt.offsetMin.y);
        rt.offsetMax = new Vector2(0f, rt.offsetMax.y);
    }

    /// <summary>등장 유닛 한 칸: 그림 + 정예 표시, 올리면 칸 위에 이름.</summary>
    private static EnemyUnitCell EnemyCell(RectTransform content, int index, float x, float y, float size)
    {
        var rt = Box(content, "EnemyUnit_" + index, x, y, size, size, InnerColor, true); // 마우스 감지를 위해 raycastTarget 켜둠
        var cell = rt.gameObject.AddComponent<EnemyUnitCell>();
        cell.selectable = URBuildUtil.MakeSelectable(rt.gameObject);
        cell.anim = Portrait(rt, 0, 0, size);
        var elite = Label(rt, "Elite", UnicornRogue.Battle.BattleUnit.ElitePrefix.Trim(), 16, TextAnchor.LowerLeft, Gold, 4, size - 24, size - 8, 22);
        elite.gameObject.AddComponent<Outline>().effectColor = Color.black;
        cell.eliteMark = elite.gameObject;
        // 이름: 정보 뷰 밖으로 나가지 않게
        const float w = 214f, h = 36f;
        float tipX = Mathf.Clamp(x + size / 2f - w / 2f, 8f, SideW - 8f - w) - x;
        var tip = Box(rt, "Tip", tipX, -h - 4f, w, h, new Color(0.06f, 0.07f, 0.1f), true);
        tip.GetComponent<Image>().raycastTarget = false;
        cell.tipText = Label(tip, "Text", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, w, h);
        cell.tip = tip.gameObject;
        tip.gameObject.SetActive(false);
        rt.gameObject.SetActive(false);
        return cell;
    }

    /// <summary>
    /// 지도 맨 아래의 띠: 고르는 것은 모두 여기 한 줄에 (12-26). [정찰] [공략] | [부대 1] [부대 2] [부대 3], 다섯 칸이 같은 폭이고 오른쪽 끝이 [출진]으로 이어진다.
    /// 지금 칠 수 있는 땅을 골랐을 때만 보인다. 교지의 이름을 가리지 않는 높이 (124)로 둘 것.
    /// </summary>
    private static void BuildSquadBar(RectTransform root, CampaignMapController c)
    {
        const float w = MapW, h = 124f, pad = 12f, gap = 8f, split = 28f, top = 36f, bh = h - top - 10f;
        const int routes = 2; // 정찰 · 공략
        const int squads = CampaignProgress.MaxSquads;
        const float bw = (w - pad * 2f - split - gap * (routes + squads - 2)) / (routes + squads);
        const float routesW = bw * routes + gap * (routes - 1), squadX = pad + routesW + split;
        var bar = Box(root, "SquadBar", MapX, MapY + MapH - h, w, h, PanelColor, true); // 뒤의 땅이 눌리지 않게 raycastTarget 켜둠
        c.squadBar = bar.gameObject;
        Label(bar, "RouteLabel", "어떻게", 22, TextAnchor.MiddleLeft, SubText, pad, 3, 200, 32);
        Label(bar, "SquadLabel", "어느 부대가", 22, TextAnchor.MiddleLeft, SubText, squadX, 3, 200, 32);
        Box(bar, "Split", pad + routesW + split / 2f - 1f, 12, 2, h - 24f, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;

        // 장수와 단판 승부인 땅: 고를 길이 없으므로 같은 자리에 글만 (버튼이 아니라 어두운 칸)
        var duel = Box(bar, "DuelNote", pad, top, routesW, bh, InnerColor, true);
        duel.GetComponent<Image>().raycastTarget = false;
        c.duelNote = duel.gameObject;
        c.duelText = Label(duel, "Text", "", 28, TextAnchor.MiddleCenter, Gold, 0, 0, routesW, bh);
        duel.gameObject.SetActive(false);

        c.routeOnColor = URButtonColor.Selected;
        c.routeOffColor = URButtonColor.Unselected;
        c.routeButtons = new Button[routes];
        c.routeButtonTexts = new Text[routes];
        for (int i = 0; i < routes; i++)
        {
            c.routeButtons[i] = MakeButton(bar, "Route_" + i, "", pad + i * (bw + gap), top, bw, bh, c.routeOffColor, 32, out c.routeButtonTexts[i]);
            c.routeButtonTexts[i].supportRichText = true;
            UnityEventTools.AddIntPersistentListener(c.routeButtons[i].onClick, c.OnClickRoute, i);
            c.routeButtons[i].gameObject.SetActive(false);
        }
        c.squadTabs = BuildSquadTabs(bar, squadX, top, bw * squads + gap * (squads - 1), bh, true);
        bar.gameObject.SetActive(false);
    }

    private static void BuildSortieButtons(RectTransform view, CampaignMapController c)
    {
        // 아직 땅을 고르지 않았을 때: 빈 정보 자리 가운데에 한 줄
        c.pickLandHint = Label(view, "PickLandHint", "공격할 곳을 고르세요", 34, TextAnchor.MiddleCenter, SubText, Pad, 300, InW, 60).gameObject;
        // 또 쓰러지면 끝인 사람 (있을 때만): [뒤로] [출진] 바로 위
        c.criticalText = Label(view, "CriticalWarning", "", 24, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.38f), Pad, BigY - 50f, InW, 38);
        var back = BackButton(view, new UnityAction(c.OnClickSortieBack));
        c.attackButton = MakeButton(view, "AttackButton", "출진", ActX, BigY, ActW, BigH, URButtonColor.Go, 44, out c.attackLabel);
        FitOneLine(c.attackLabel);
        UnityEventTools.AddPersistentListener(c.attackButton.onClick, new UnityAction(c.OnClickAttack));
        // [땅 얻기]: 빈 땅을 골랐을 때 같은 자리에 (돈을 내는 버튼 = 보라)
        c.claimButton = MakeButton(view, "ClaimButton", "", ActX, BigY, ActW, BigH, URButtonColor.Upgrade, 40, out var blank);
        Object.DestroyImmediate(blank.gameObject);
        URMainMenuSceneBuilder.ActionLabels((RectTransform)c.claimButton.transform, ActW, BigH, 40, out var claimText, out c.claimNote);
        claimText.text = "땅 얻기";
        var claimColors = c.claimButton.colors;
        claimColors.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
        c.claimButton.colors = claimColors;
        UnityEventTools.AddPersistentListener(c.claimButton.onClick, new UnityAction(c.OnClickClaim));
        c.claimButton.gameObject.SetActive(false);

        // 방향키: 아래 띠 [정찰] [공략] [부대] → [뒤로] [출진] 이 한 줄, 띠의 ↑ = 지도 (지금 고른 땅). 띠의 좌우는 실행 중에 CampaignMapController가 맞춘다
        Selectable region = c.landButtons[0];
        var chip = c.traitChip.GetComponent<Selectable>();
        var routes = c.routeButtons;
        var tabs = c.squadTabs.buttons;
        var cells = c.enemyCells;
        for (int i = 0; i < routes.Length; i++)
            Nav(routes[i], region, null, i > 0 ? routes[i - 1] : region, i + 1 < routes.Length ? routes[i + 1] : tabs[0]);
        const int cols = CampaignMapController.EnemyCols;
        for (int i = 0; i < cells.Length; i++) // 아랫줄이 비어 있으면 첫 줄의 ↓는 CampaignMapController가 [출진]으로 맞춘다
            Nav(cells[i].selectable, i < cols ? chip : cells[i - cols].selectable,
                i + cols < cells.Length ? cells[i + cols].selectable : c.attackButton,
                i % cols > 0 ? cells[i - 1].selectable : region, i % cols < cols - 1 ? cells[i + 1].selectable : null);
        for (int i = 0; i < tabs.Length; i++)
            Nav(tabs[i], region, null, i > 0 ? tabs[i - 1] : routes[routes.Length - 1], i + 1 < tabs.Length ? tabs[i + 1] : back);
        Nav(chip, c.generalChip.selectable, cells[0].selectable, region, null);
        Nav(c.generalChip.selectable, null, cells[0].selectable, region, null);
        Nav(back, cells[0].selectable, null, region, c.attackButton); // → 는 켜져 있는 쪽 ([출진] · [땅 얻기])으로 CampaignMapController가 맞춘다
        Nav(c.attackButton, cells[0].selectable, null, back, null);
        Nav(c.claimButton, cells[0].selectable, null, back, null);
        c.sortieBack = back;
        c.leftToMap = new Selectable[] { chip, c.generalChip.selectable, cells[0].selectable, cells[cols].selectable };
    }

    /// <summary>[부대 1] [부대 2] [부대 3] 줄. twoLines = 장수 그림을 왼쪽에, 이름을 아랫줄에 (출진 준비).</summary>
    private static UnicornRogue.MainMenu.SquadTabsView BuildSquadTabs(RectTransform parent, float x, float y, float w, float h, bool twoLines)
    {
        var row = Box(parent, "SquadTabs", x, y, w, h, Color.clear, false);
        row.GetComponent<Image>().raycastTarget = false;
        var v = row.gameObject.AddComponent<UnicornRogue.MainMenu.SquadTabsView>();
        const float gap = 8f;
        int n = CampaignProgress.MaxSquads;
        float bw = (w - (n - 1) * gap) / n;
        v.buttons = new Button[n];
        v.labels = new Text[n];
        v.twoLines = twoLines;
        if (twoLines) v.portraits = new UIFrameAnimator[n];
        v.showMissing = twoLines;
        v.missingColor = InnerColor;
        v.onColor = URButtonColor.Selected;
        v.offColor = URButtonColor.Unselected;
        for (int i = 0; i < n; i++)
        {
            v.buttons[i] = MakeButton(row, "Squad_" + i, "", i * (bw + gap), 0, bw, h, v.offColor, 24, out v.labels[i]);
            v.labels[i].supportRichText = true;
            UnityEventTools.AddIntPersistentListener(v.buttons[i].onClick, v.OnClick, i);
            if (!twoLines) continue;
            var colors = v.buttons[i].colors;
            colors.disabledColor = Color.white; // 아직 없는 부대의 빈칸은 missingColor 그대로
            v.buttons[i].colors = colors;
            // 왼쪽 장수 그림, 오른쪽 두 줄 글
            const float edge = 6f;
            float pic = h - edge * 2f, textX = pic + edge * 3f;
            var tile = Box((RectTransform)v.buttons[i].transform, "Picture", edge, edge, pic, pic, InnerColor, true);
            tile.GetComponent<Image>().raycastTarget = false;
            v.portraits[i] = Portrait(tile, 0, 0, pic);
            var label = v.labels[i];
            label.alignment = TextAnchor.MiddleLeft;
            label.lineSpacing = 1.15f;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(textX, 0f);
            label.rectTransform.sizeDelta = new Vector2(bw - textX - edge, h);
        }
        return v;
    }

    /// <summary>
    /// 편성 창에 캠페인 전용 부분을 더한다 (지도에서만): 위 막대에 [부대 N], 대기 2칸 아래에 공용 대기 4칸 (잠긴 대기 2칸은 숨겨진다).
    /// </summary>
    private static void AddFormationSquads(UnicornRogue.MainMenu.FormationView v)
    {
        var panel = (RectTransform)v.transform;
        const float tabGap = 8f;
        v.squadTabs = BuildSquadTabs(panel, URMainMenuSceneBuilder.TabX, URMainMenuSceneBuilder.TabY,
            URMainMenuSceneBuilder.TabW * CampaignProgress.MaxSquads + tabGap * (CampaignProgress.MaxSquads - 1), URMainMenuSceneBuilder.TabH, false);

        const float benchY = 426f;
        var label = Label(panel, "BenchLabel", "공용 대기", 24, TextAnchor.MiddleLeft, new Color(0.875f, 0.886f, 0.925f), URMainMenuSceneBuilder.BenchPos(0, benchY).x, benchY - 42f, 300, 36);
        label.gameObject.AddComponent<Outline>().effectColor = Color.black;
        v.benchSlots = new UnicornRogue.MainMenu.FormationSlotView[CampaignProgress.MaxBench];
        for (int k = 0; k < v.benchSlots.Length; k++)
        {
            var p = URMainMenuSceneBuilder.BenchPos(k, benchY);
            v.benchSlots[k] = URMainMenuSceneBuilder.BenchSlot(panel, v, "Slot_Bench" + k, p.x, p.y, UnicornRogue.MainMenu.FormationView.BenchBase + k);
        }

        // 나중에 만든 칸이 앞에 그려지므로 기술 줄 (설명 상자가 들어 있다)과 드래그 그림을 다시 맨 앞으로
        v.skillContent.transform.SetAsLastSibling();
        v.dragGhost.transform.SetAsLastSibling();

        // 방향키: 대기 2칸 아래에 공용 대기 4칸 (두 칸씩), 맨 윗줄 ↑ = 부대 고르기, 공용 대기에서 → = 가까운 후열 칸
        Selectable S(int i) => v.slots[i].GetComponent<Selectable>();
        Selectable B(int k) => k < v.benchSlots.Length ? v.benchSlots[k].GetComponent<Selectable>() : null;
        var tabs = v.squadTabs.buttons;
        int r0 = SquadState.BattleSlots, back = SquadState.FrontSlots;
        Nav(S(r0), tabs[0], B(0), null, S(r0 + 1));
        Nav(S(r0 + 1), tabs[0], B(1), S(r0), S(back));
        for (int k = 0; k < v.benchSlots.Length; k++)
            Nav(B(k), k < 2 ? S(r0 + k) : B(k - 2), k + 2 < v.benchSlots.Length ? B(k + 2) : v.activeCards[0].button, k % 2 == 1 ? B(k - 1) : null, k % 2 == 0 ? B(k + 1) : S(back + 1 + k / 2));
        SetLeft(S(back + 1), B(1));
        SetLeft(S(back + 2), B(3));
        foreach (int top in new[] { 0, back })
        {
            var nav = S(top).navigation;
            nav.selectOnUp = tabs[0];
            S(top).navigation = nav;
        }
        for (int i = 0; i < tabs.Length; i++)
            Nav(tabs[i], null, S(i == 0 ? r0 : back), i > 0 ? tabs[i - 1] : null, i + 1 < tabs.Length ? tabs[i + 1] : null);
    }

    private static void SetLeft(Selectable s, Selectable left)
    {
        var nav = s.navigation;
        nav.selectOnLeft = left;
        s.navigation = nav;
    }

    private static void Nav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        if (s == null) return;
        s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }

    // ─────────────────────────────────────────────────────────────
    // 시설 창 공통: 위 막대 아래를 덮는다. 왼쪽 (지도 자리) = 시설 내용, 오른쪽 (정보 뷰 자리) = 주인 그림 · 대사 · [확인]
    // ─────────────────────────────────────────────────────────────

    private const float TopH = 80f;

    /// <summary>시설 창의 내용 칸: 지도 자리에서 왼쪽 아이콘 줄만큼 좁다</summary>
    private const float IconW = 104f, IconH = 116f, FacX = MapX + IconW + 16f, FacW = MapX + MapW - FacX;
    private static readonly string[] FacilityNames = { "회복소", "모병소", "연구소" };
    private static readonly string[] FacilityIcons = { "UR_IconRecovery", "UR_IconRecruit", "UR_IconResearch" };

    /// <summary>
    /// 시설 창 하나. 왼쪽 = 시설 아이콘 줄 (바로 다른 시설로, 지금 시설은 노랑), content = 그 오른쪽 내용 칸. 처음엔 꺼 둘 것.
    /// index = 0 회복소 · 1 모병소 · 2 연구소 (시설이 늘면 FacilityNames · FacilityIcons와 CampaignMapController.OnClickFacility에 더한다)
    /// </summary>
    private static RectTransform Facility(RectTransform root, CampaignMapController c, string name, int index, string desc, out RectTransform content)
    {
        var panel = Box(root, name, 0, TopH, 1920, 1080 - TopH, ScreenBgColor, false); // 뒤 클릭 막기
        for (int i = 0; i < FacilityNames.Length; i++)
        {
            float iconY = MapY - TopH + i * (IconH + 12f);
            var btn = i == index ? MakeButton(panel, "Facility_" + i, "", MapX, iconY, IconW, IconH, URButtonColor.Selected, 22, out _)
                : OpenButton(panel, "Facility_" + i, "", MapX, iconY, IconW, IconH, 22);
            var rt = (RectTransform)btn.transform;
            var icon = Box(rt, "Icon", (IconW - 48f) / 2f, 14, 48, 48, Color.white, false).GetComponent<Image>();
            icon.raycastTarget = false;
            string path = $"Assets/Art/UI/{FacilityIcons[i]}.png";
            if (File.Exists(path)) icon.sprite = URCampaignMapArt.Import(path, false);
            else Debug.LogWarning("[URCampaignMapSceneBuilder] 시설 아이콘 그림이 없습니다: " + path);
            Label(rt, "Name", FacilityNames[i], 22, TextAnchor.MiddleCenter, Color.white, 0, 70, IconW, 36);
            UnityEventTools.AddIntPersistentListener(btn.onClick, c.OnClickFacility, i);
        }
        content = Box(panel, "Content", FacX, MapY - TopH, FacW, MapH, FacilityColor, true);
        content.GetComponent<Image>().raycastTarget = false;
        URFacilityDecor.Build(content, index); // 양쪽 아래 장식 가구 (카드와 글 뒤)
        Label(content, "Title", FacilityNames[index], 44, TextAnchor.MiddleLeft, Color.white, 32, 14, 170, 64);
        Label(content, "Desc", desc, 22, TextAnchor.MiddleLeft, SubText, 210, 20, FacW - 242, 56);
        return panel;
    }

    /// <summary>구역 제목: 위아래 금색 가는 줄 사이의 글.</summary>
    private static Text SectionHead(RectTransform parent, string name, string label, float x, float y, float w, int size = 30)
    {
        var line = new Color(0.59f, 0.48f, 0.24f);
        Box(parent, name + "_LineTop", x, y, w, 2, line, false).GetComponent<Image>().raycastTarget = false;
        Box(parent, name + "_LineBottom", x, y + 52, w, 2, line, false).GetComponent<Image>().raycastTarget = false;
        return Label(parent, name, label, size, TextAnchor.MiddleLeft, Gold, x + 14, y, w - 28, 52);
    }

    /// <summary>
    /// 오른쪽 아래 두 버튼 (12-26, 사용자: 모든 메뉴에서 같게): [뒤로] = 언제나 이 화면에서 나가기 (회색, 좁게) + 고른 것을 실행 (하는 일의 이름, 넓게).
    /// [확인]은 소식을 읽기만 하는 화면 (전황 일지 · 동료 합류)에만 쓴다.
    /// </summary>
    private const float BackW = 130f, ActX = Pad + BackW + 12f, ActW = InW - BackW - 12f;

    private static Button BackButton(RectTransform side, UnityAction onClick)
    {
        var btn = MakeButton(side, "BackButton", "뒤로", Pad, BigY, BackW, BigH, URButtonColor.Back, 30, out _);
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        return btn;
    }

    /// <summary>[뒤로] 오른쪽의 보라 버튼 (고른 것에게 할 수 있는 일 하나). 고르기 전에는 꺼져 있다.</summary>
    private static Button ActionButton(KeeperView keeper, string name, UnityAction onClick, out Text text, out Text note)
    {
        var btn = MakeButton((RectTransform)keeper.transform, name, "", ActX, BigY, ActW, BigH, URButtonColor.Upgrade, 40, out var empty);
        Object.DestroyImmediate(empty.gameObject);
        URMainMenuSceneBuilder.ActionLabels((RectTransform)btn.transform, ActW, BigH, 40, out text, out note);
        DimWhenOff(btn);
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        return btn;
    }

    private static void DimWhenOff(Button btn)
    {
        var cb = btn.colors;
        cb.disabledColor = new Color(0.45f, 0.45f, 0.48f, 1f);
        btn.colors = cb;
    }

    private static readonly Color FacilityColor = new Color(0.18f, 0.18f, 0.23f);

    /// <summary>주인 (그림 · 이름 · 대사). 맨 아래 버튼은 창마다 단다. artUnit = 그림을 빌려 올 유닛 (전용 그림이 생기면 KeeperView.frames를 바꾼다).</summary>
    private static KeeperView Keeper(RectTransform panel, string keeperName, string artUnit)
    {
        var side = Box(panel, "Keeper", SideX, MapY - TopH, SideW, SideH, PanelColor, true);
        side.GetComponent<Image>().raycastTarget = false;
        var k = side.gameObject.AddComponent<KeeperView>();

        var pic = Box(side, "Picture", Pad, Pad, InW, 400, InnerColor, true);
        pic.GetComponent<Image>().raycastTarget = false;
        k.anim = Portrait(pic, (InW - 384) / 2f, 8, 384);
        var unit = AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/{artUnit}.asset");
        if (unit != null) k.frames = unit.idleFrames;
        else Debug.LogWarning($"[URCampaignMapSceneBuilder] {keeperName}의 그림을 빌릴 유닛이 없습니다: {artUnit}");

        var talk = Box(side, "Dialogue", Pad, 444, InW, 280, InnerColor, true);
        talk.GetComponent<Image>().raycastTarget = false;
        Label(talk, "Name", keeperName, 28, TextAnchor.MiddleLeft, Gold, 24, 16, 400, 44);
        k.lineText = Label(talk, "Line", "", 28, TextAnchor.UpperLeft, Color.white, 24, 72, InW - 48, 190);
        k.lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        k.lineText.lineSpacing = 1.3f;
        k.lineText.supportRichText = true;

        return k;
    }

    // ─────────────────────────────────────────────────────────────
    // 회복소 (12-26): 왼쪽 병상 → 가운데 누구를 눕힐까? → 오른쪽 의원과 [부활] / [상처 치료]
    // ─────────────────────────────────────────────────────────────

    private static RecoveryPanel BuildRecoveryPanel(RectTransform root, CampaignMapController c)
    {
        var frameRt = Facility(root, c, "RecoveryPanel", 0, $"쓰러지거나 다친 유닛을 빈 병상에 눕힌다. {CampaignProgress.CureTurns}턴 쉬면 돌아온다.", out var panelRt);
        var v = frameRt.gameObject.AddComponent<RecoveryPanel>();
        const float top = 100f, bedX = 32f, bedW = 400f, bedH = 204f, gap = 14f; // 아래에 침대와 의자가 놓일 자리를 비운다

        // 왼쪽: 병상
        v.beds = new RecoverySlotView[CampaignProgress.BedCount];
        for (int i = 0; i < v.beds.Length; i++) v.beds[i] = Bed(panelRt, v, i, bedX, top + i * (bedH + gap), bedW, bedH);

        // 가운데: 누구를 눕힐까? (빈 병상을 고른 동안만)
        const float listX = bedX + bedW + 40f, listW = FacW - listX - 32f, rowH = 92f, pitch = 104f, rowsY = 56f;
        const int rowCount = 5;
        var list = Box(panelRt, "List", listX, top, listW, 800, Color.clear, false);
        list.GetComponent<Image>().raycastTarget = false;
        v.listBox = list.gameObject;
        Label(list, "Head", "누구를 눕힐까?", 32, TextAnchor.MiddleLeft, Gold, 0, 0, listW, 44);
        v.emptyText = Label(list, "Empty", "쓰러지거나 다친 유닛이 없다.", 28, TextAnchor.MiddleLeft, SubText, 0, rowsY, listW, 60);
        v.rows = new RecoveryCandidateRow[rowCount];
        for (int r = 0; r < rowCount; r++) v.rows[r] = PatientRow(list, v, r, 0, rowsY + r * pitch, listW, rowH);
        var pager = Box(list, "Pager", 0, rowsY + rowCount * pitch + 6, listW, 52, Color.clear, false);
        pager.GetComponent<Image>().raycastTarget = false;
        v.pager = pager.gameObject;
        var prev = MakeButton(pager, "Prev", "◀", listW / 2f - 160, 0, 90, 52, URButtonColor.Unselected, 26, out _);
        UnityEventTools.AddPersistentListener(prev.onClick, new UnityAction(v.OnClickPrevPage));
        var next = MakeButton(pager, "Next", "▶", listW / 2f + 70, 0, 90, 52, URButtonColor.Unselected, 26, out _);
        UnityEventTools.AddPersistentListener(next.onClick, new UnityAction(v.OnClickNextPage));
        v.pageText = Label(pager, "Page", "", 24, TextAnchor.MiddleCenter, Color.white, listW / 2f - 70, 0, 140, 52);
        list.gameObject.SetActive(false);

        // 오른쪽: 의원, [뒤로] + [부활] / [상처 치료]
        v.keeper = Keeper(frameRt, "의원", "Unit_NetHunter"); // 임시 그림: 두건 쓴 사람 (Priest)
        v.closeButton = BackButton((RectTransform)v.keeper.transform, new UnityAction(v.OnClickClose));
        v.careButton = ActionButton(v.keeper, "CareButton", new UnityAction(v.OnClickCare), out v.careText, out v.careNote);

        // 키보드 범위: 처음 커서 = 첫 병상, Esc = 뒤로
        URBuildUtil.AddKeyboardScope(frameRt.gameObject, v.beds[0].button, new UnityAction(v.OnClickClose));
        frameRt.gameObject.SetActive(false);
        return v;
    }

    /// <summary>병상 하나: 침상 그림 위에 노란 + (비었을 때) 또는 누운 유닛. 카드 전체를 누른다.</summary>
    private static RecoverySlotView Bed(RectTransform parent, RecoveryPanel v, int index, float x, float y, float w, float h)
    {
        var rt = Box(parent, "Bed_" + index, x, y, w, h, Color.white, true);
        var bed = rt.gameObject.AddComponent<RecoverySlotView>();
        bed.frame = rt.GetComponent<Image>();
        bed.frame.color = bed.normalColor;
        bed.button = rt.gameObject.AddComponent<Button>();
        bed.button.targetGraphic = bed.frame;
        var cb = bed.button.colors;
        cb.disabledColor = Color.white; // 누운 병상은 눌리지 않을 뿐 흐려지지 않는다
        bed.button.colors = cb;
        UnityEventTools.AddIntPersistentListener(bed.button.onClick, v.OnClickBed, index);
        void Part(string name, float px, float py, float pw, float ph, Color color, bool round) =>
            Box(rt, name, px, py, pw, ph, color, round).GetComponent<Image>().raycastTarget = false;
        Part("Inner", 4, 4, w - 8, h - 8, InnerColor, true);

        // 침상
        const float bedW = 200f, floor = 104f;
        float left = (w - bedW) / 2f;
        var leg = new Color(0.35f, 0.25f, 0.17f);
        Part("LegLeft", left + 8, floor + 24, 12, 22, leg, false);
        Part("LegRight", left + bedW - 20, floor + 24, 12, 22, leg, false);
        Part("Frame", left, floor, bedW, 28, new Color(0.44f, 0.33f, 0.23f), true);
        Part("Sheet", left, floor - 14, bedW, 20, new Color(0.77f, 0.75f, 0.69f), true);
        Part("Pillow", left + 8, floor - 24, 46, 16, new Color(0.89f, 0.87f, 0.82f), true);

        var empty = Box(rt, "Empty", 0, 0, w, h, Color.clear, false);
        empty.GetComponent<Image>().raycastTarget = false;
        bed.emptyMark = empty.gameObject;
        Box(empty, "PlusV", w / 2f - 5, 16, 10, 50, Gold, false).GetComponent<Image>().raycastTarget = false;
        Box(empty, "PlusH", w / 2f - 25, 36, 50, 10, Gold, false).GetComponent<Image>().raycastTarget = false;
        Label(empty, "Label", "빈 병상", 28, TextAnchor.MiddleCenter, Color.white, 0, 154, w, 40);

        var content = Box(rt, "Content", 0, 0, w, h, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        bed.content = content.gameObject;
        bed.anim = Portrait(content, (w - 104f) / 2f, -4, 104, 3f, 0.03f);
        bed.nameText = Label(content, "Name", "", 26, TextAnchor.MiddleCenter, Color.white, 0, 146, w, 30);
        bed.infoText = Label(content, "Info", "", 20, TextAnchor.MiddleCenter, Gold, 0, 178, w, 22);
        bed.removeButton = MakeButton(content, "RemoveButton", "빼기", w - 102, 16, 86, 44, URButtonColor.Back, 22, out _);
        UnityEventTools.AddIntPersistentListener(bed.removeButton.onClick, v.OnClickRemove, index);
        content.gameObject.SetActive(false);
        return bed;
    }

    private static RecoveryCandidateRow PatientRow(RectTransform parent, RecoveryPanel v, int index, float x, float y, float w, float h)
    {
        var rt = Box(parent, "Patient_" + index, x, y, w, h, Color.white, true);
        var row = rt.gameObject.AddComponent<RecoveryCandidateRow>();
        row.frame = rt.GetComponent<Image>();
        row.button = rt.gameObject.AddComponent<Button>();
        row.button.targetGraphic = row.frame;
        UnityEventTools.AddIntPersistentListener(row.button.onClick, v.OnClickPatient, index);
        row.inner = Box(rt, "Inner", 4, 4, w - 8, h - 8, InnerColor, true).GetComponent<Image>();
        row.inner.raycastTarget = false;
        row.anim = Portrait(rt, 14, 4, 84, 3f, 0.03f);
        row.nameText = Label(rt, "Name", "", 30, TextAnchor.MiddleLeft, Color.white, 116, 10, 260, 42);
        row.placeText = Label(rt, "Place", "", 20, TextAnchor.MiddleLeft, SubText, 116, 52, 260, 28);
        var tag = Box(rt, "Tag", 400, (h - 38) / 2f, 110, 38, Color.white, true);
        row.tagBack = tag.GetComponent<Image>();
        row.tagBack.raycastTarget = false;
        row.tagText = Label(tag, "Label", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 0, 110, 38);
        row.costText = Label(rt, "Cost", "", 32, TextAnchor.MiddleRight, Gold, w - 188, 0, 160, h);
        rt.gameObject.SetActive(false);
        return row;
    }

    // ─────────────────────────────────────────────────────────────
    // 모병소: 위 = 후보 카드 3장, 아래 = 데려온 유닛이 들어갈 부대의 칸 ([부대 N]으로 바꿈), 오른쪽 아래 [뒤로] + [모병]
    // ─────────────────────────────────────────────────────────────

    private static RecruitPanel BuildRecruitPanel(RectTransform root, CampaignMapController c)
    {
        var frameRt = Facility(root, c, "RecruitPanel", 1, "찾아온 지원자. 출진하고 돌아오면 새로운 지원자로 바뀐다.", out var panelRt);
        var v = frameRt.gameObject.AddComponent<RecruitPanel>();

        // 마우스를 올린 특성 설명 (카드 아래 한 줄)
        const float cardY = 92f, cardH = 536f, gap = 16f, inW = FacW - 64f;
        var tip = Label(panelRt, "TraitTip", "", 21, TextAnchor.MiddleLeft, SubText, 32, cardY + cardH + 6, inW, 36);
        tip.resizeTextForBestFit = true;
        tip.resizeTextMinSize = 14;
        tip.resizeTextMaxSize = 21;
        tip.horizontalOverflow = HorizontalWrapMode.Wrap;

        int n = CampaignProgress.RecruitCount;
        float cardW = (inW - (n - 1) * gap) / n;
        v.cards = new RecruitCardView[n];
        for (int i = 0; i < n; i++)
            v.cards[i] = RecruitCard(panelRt, v, i, 32 + i * (cardW + gap), cardY, cardW, cardH, tip);

        // 부대: 제목 줄 (부대가 여럿이면 [부대 N]) + 칸 8개
        const float squadY = 676f;
        v.squadTitleText = SectionHead(panelRt, "SquadHead", "내 부대", 32, squadY, inW);
        v.squadTabs = BuildSquadTabs(panelRt, 32, squadY + 6, 600, 42, false);
        v.squadText = Label(panelRt, "SquadCount", "", 22, TextAnchor.MiddleRight, SubText, 32 + 610, squadY, inW - 624, 52);
        v.squadText.supportRichText = true;
        int slots = SquadState.BattleSlots + MetaProgress.BaseReserveSlots;
        const float slotGap = 8f, slotsX = 236f, slotsW = FacW - slotsX * 2f; // 양옆은 창 거치대와 북의 자리
        float slotW = (slotsW - (slots - 1) * slotGap) / slots;
        v.squadSlots = new RecruitSquadSlot[slots];
        for (int i = 0; i < slots; i++)
            v.squadSlots[i] = SquadSlot(panelRt, i, slotsX + i * (slotW + slotGap), squadY + 70, slotW, 190);

        v.keeper = Keeper(frameRt, "모병관", "Unit_LightInfantry"); // 임시 그림: 병사
        v.closeButton = BackButton((RectTransform)v.keeper.transform, new UnityAction(v.OnClickClose));
        v.hireButton = ActionButton(v.keeper, "HireButton", new UnityAction(v.OnClickHire), out v.hireText, out v.hireNote);
        v.hireText.text = "모병";
        // 키보드 범위: 처음 커서 = 첫 후보 (데려갔으면 쓸 수 있는 첫 버튼), Esc = 닫기
        URBuildUtil.AddKeyboardScope(frameRt.gameObject, v.cards[0].button, new UnityAction(v.OnClickClose));

        frameRt.gameObject.SetActive(false);
        return v;
    }

    /// <summary>모병소 아래쪽의 부대 칸 하나 (보기만).</summary>
    private static RecruitSquadSlot SquadSlot(RectTransform parent, int index, float x, float y, float w, float h)
    {
        var rt = Box(parent, "Squad_" + index, x, y, w, h, Color.white, true);
        var s = rt.gameObject.AddComponent<RecruitSquadSlot>();
        s.frame = rt.GetComponent<Image>();
        s.frame.raycastTarget = false;
        Box(rt, "Inner", 3, 3, w - 6, h - 6, InnerColor, true).GetComponent<Image>().raycastTarget = false;
        string where = index < SquadState.FrontSlots ? "전열" : index < SquadState.BattleSlots ? "후열" : "대기";
        Label(rt, "Where", where, 18, TextAnchor.MiddleCenter, SubText, 0, 6, w, 26);
        s.anim = Portrait(rt, (w - 96) / 2f, 32, 96);
        s.nameText = Label(rt, "Name", "", 19, TextAnchor.MiddleCenter, Color.white, 2, 130, w - 4, 28);
        s.nameText.horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 이름은 칸에 맞게 작게
        s.nameText.resizeTextForBestFit = true;
        s.nameText.resizeTextMinSize = 12;
        s.nameText.resizeTextMaxSize = 19;
        s.levelText = Label(rt, "Level", "", 18, TextAnchor.MiddleCenter, SubText, 0, 156, w, 26);
        s.emptyText = Label(rt, "Empty", "빈 칸", 20, TextAnchor.MiddleCenter, new Color(0.6f, 0.61f, 0.67f), 0, 30, w, h - 60);
        return s;
    }

    private static readonly string[] RecruitStatNames = { "HP", "공격", "방어", "명중", "회피", "치명", "속도" };

    private static RecruitCardView RecruitCard(RectTransform parent, RecruitPanel v, int index, float x, float y, float w, float h, Text tip)
    {
        const float ring = 4f, pad = 20f;
        var mark = Box(parent, "Selected_" + index, x - ring, y - ring, w + ring * 2f, h + ring * 2f, Color.white, true);
        mark.GetComponent<Image>().raycastTarget = false;
        var rt = Box(parent, "Card_" + index, x, y, w, h, new Color(0.36f, 0.37f, 0.46f), true);
        var card = rt.gameObject.AddComponent<RecruitCardView>();
        card.selectedMark = mark.gameObject;
        card.button = rt.gameObject.AddComponent<Button>();
        card.button.targetGraphic = rt.GetComponent<Image>();
        UnityEventTools.AddIntPersistentListener(card.button.onClick, v.OnClickCard, index);
        card.inner = Box(rt, "Inner", 3, 3, w - 6, h - 6, InnerColor, true).GetComponent<Image>();
        card.inner.raycastTarget = false;
        card.emptyText = Label(rt, "Empty", "모병 완료", 32, TextAnchor.MiddleCenter, SubText, 0, 0, w, h);

        var content = Box(rt, "Content", 0, 0, w, h, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        card.content = content.gameObject;
        card.anim = Portrait(content, (w - 176) / 2f, 14, 176);
        card.levelText = Label(content, "Level", "", 24, TextAnchor.MiddleLeft, Color.white, pad, 14, 90, 36);
        card.costText = Label(content, "Cost", "", 24, TextAnchor.MiddleRight, Gold, w - pad - 160, 14, 160, 36);
        card.nameText = Label(content, "Name", "", 32, TextAnchor.MiddleCenter, Color.white, 0, 190, w, 42);
        card.classText = Label(content, "Class", "", 20, TextAnchor.MiddleCenter, SubText, 0, 232, w, 30);

        // 고유 패시브
        var innate = Box(content, "Innate", 14, 270, w - 28, 100, new Color(0.09f, 0.1f, 0.13f), true);
        innate.GetComponent<Image>().raycastTarget = false;
        card.innateNameText = Label(innate, "Name", "", 22, TextAnchor.MiddleLeft, new Color(0.56f, 0.77f, 1f), 14, 4, w - 56, 34);
        card.innateText = Label(innate, "Text", "", 18, TextAnchor.UpperLeft, Color.white, 14, 40, w - 56, 56);
        card.innateText.horizontalOverflow = HorizontalWrapMode.Wrap;
        card.innateText.resizeTextForBestFit = true;
        card.innateText.resizeTextMinSize = 13;
        card.innateText.resizeTextMaxSize = 18;

        // 능력치 (4 + 3)
        int n = RecruitStatNames.Length;
        float cell = (w - pad * 2f) / 4f;
        card.statTexts = new Text[n];
        for (int i = 0; i < n; i++)
        {
            float sx = pad + i % 4 * cell, sy = 380 + i / 4 * 44;
            Label(content, "StatName_" + i, RecruitStatNames[i], 17, TextAnchor.MiddleLeft, SubText, sx, sy, 38, 40);
            card.statTexts[i] = Label(content, "Stat_" + i, "", 22, TextAnchor.MiddleLeft, Color.white, sx + 38, sy, cell - 38, 40);
        }

        // 특성 (Lv5 · 10 · 15부터): 마우스를 올리면 카드 아래 줄에 설명
        const float chipGap = 6f;
        float chipW = (w - 28f - (card.traitChips.Length - 1) * chipGap) / card.traitChips.Length;
        card.noTraitText = Label(content, "NoTrait", "특성 없음", 20, TextAnchor.MiddleLeft, new Color(0.6f, 0.61f, 0.67f), pad, 478, w - pad * 2f, 44);
        for (int i = 0; i < card.traitChips.Length; i++)
        {
            var chipRt = Box(content, "Trait_" + i, 14 + i * (chipW + chipGap), 478, chipW, 44, new Color(0.36f, 0.3f, 0.5f), true); // 마우스 감지를 위해 raycastTarget 켜둠
            var chip = chipRt.gameObject.AddComponent<UnicornRogue.MainMenu.TraitChipView>();
            URBuildUtil.MakeSelectable(chipRt.gameObject); // 키보드 커서가 오면 설명
            chip.tipText = tip;
            chip.label = Label(chipRt, "Label", "", 19, TextAnchor.MiddleCenter, Color.white, 0, 0, chipW, 44);
            card.traitChips[i] = chip;
        }
        return card;
    }

    // ─────────────────────────────────────────────────────────────
    // 연구소: 왼쪽 유닛 종류 목록 (2열 × 10), 오른쪽 고른 유닛의 고유 패시브 · 액티브 카드 3장. [해금] / [강화]는 정보 뷰의 [확인] 위
    // ─────────────────────────────────────────────────────────────

    private static ResearchPanel BuildResearchPanel(RectTransform root, CampaignMapController c)
    {
        var frameRt = Facility(root, c, "ResearchPanel", 2, "병법서로 기술을 해금하고 강화한다. 같은 종류의 유닛은 모두 함께 쓴다.", out var panelRt);
        var v = frameRt.gameObject.AddComponent<ResearchPanel>();

        const int cols = 2, rowCount = 10;
        const float cellW = 262f, cellH = 78f, gap = 8f, top = 92f;
        v.cells = new ResearchCellView[cols * rowCount];
        for (int i = 0; i < v.cells.Length; i++)
            v.cells[i] = ResearchCell(panelRt, v, i, 32 + i % cols * (cellW + gap), top + i / cols * (cellH + gap), cellW, cellH);

        const float boxX = 32f + cols * (cellW + gap) + 12f, boxW = FacW - boxX - 32f, boxH = 844f, lineX = 152f;
        Label(panelRt, "PickHint", "왼쪽에서 유닛을 고르면 기술이 나온다.", 26, TextAnchor.MiddleCenter, SubText, boxX, top, boxW, boxH); // 고르면 아래 칸이 덮는다
        var box = Box(panelRt, "Unit", boxX, top, boxW, boxH, PanelColor, true);
        box.GetComponent<Image>().raycastTarget = false;
        v.unitAnim = Portrait(box, 16, 16, 120);
        v.mastery = URMainMenuSceneBuilder.BuildResearchMastery(box, boxW, 160f);
        v.mastery.titleText = Label(box, "Title", "", 34, TextAnchor.MiddleLeft, Color.white, lineX, 12, boxW - lineX - 24, 48);
        v.mastery.titleText.supportRichText = true;
        v.innateText = Label(box, "Innate", "", 21, TextAnchor.UpperLeft, SubText, lineX, 66, boxW - lineX - 24, 80);
        v.innateText.supportRichText = true;
        v.innateText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.innateText.resizeTextForBestFit = true;
        v.innateText.resizeTextMinSize = 14;
        v.innateText.resizeTextMaxSize = 21;

        v.keeper = Keeper(frameRt, "책사", "Unit_HuangQuan"); // 임시 그림: 지팡이 든 사람 (Wizard)
        BackButton((RectTransform)v.keeper.transform, new UnityAction(v.OnClickClose));
        URMainMenuSceneBuilder.UpgradeButton((RectTransform)v.keeper.transform, v.mastery, ActX, BigY, ActW, BigH, 40);
        v.decor = panelRt.GetComponentInChildren<FacilityDecor>(true);
        // 키보드 범위: 처음 커서 = 목록 첫 칸, Esc = 닫기
        URBuildUtil.AddKeyboardScope(frameRt.gameObject, v.cells[0].button, new UnityAction(v.OnClickClose));

        frameRt.gameObject.SetActive(false);
        return v;
    }

    private static ResearchCellView ResearchCell(RectTransform parent, ResearchPanel v, int index, float x, float y, float w, float h)
    {
        var rt = Box(parent, "Cell_" + index, x, y, w, h, Color.white, true);
        var cell = rt.gameObject.AddComponent<ResearchCellView>();
        cell.frame = rt.GetComponent<Image>();
        cell.frame.color = cell.normalColor;
        cell.button = rt.gameObject.AddComponent<Button>();
        cell.button.targetGraphic = cell.frame;
        UnityEventTools.AddIntPersistentListener(cell.button.onClick, v.OnClickUnit, index);
        cell.inner = Box(rt, "Inner", 4, 4, w - 8, h - 8, InnerColor, true).GetComponent<Image>();
        cell.inner.raycastTarget = false;
        cell.anim = Portrait(rt, 8, 7, 64);
        cell.nameText = Label(rt, "Name", "", 22, TextAnchor.MiddleLeft, Color.white, 82, 8, w - 90, 32);
        cell.pipText = Label(rt, "Pips", "", 17, TextAnchor.MiddleLeft, Gold, 82, 40, 100, 28);
        cell.stateText = Label(rt, "State", "", 17, TextAnchor.MiddleRight, Color.white, 172, 40, w - 182, 28);
        return cell;
    }

    // 유닛 그림은 100x100 프레임 가운데에 작게(약 40%) 그려져 있다 → 확대하고 칸 밖은 잘라낸다 (메인 화면과 같은 값)
    private const float PortraitZoom = 2.4f;
    private const float PortraitCenterUp = 0.12f;

    private static UIFrameAnimator Portrait(RectTransform parent, float x, float y, float size, float zoom = PortraitZoom, float centerDown = PortraitCenterUp)
    {
        var holder = Box(parent, "Portrait", x, y, size, size, Color.clear, false);
        holder.GetComponent<Image>().raycastTarget = false;
        holder.gameObject.AddComponent<RectMask2D>();
        float img = size * zoom;
        var rt = Box(holder, "Image", (size - img) / 2f, (size - img) / 2f + img * centerDown, img, img, Color.white, false);
        var image = rt.GetComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        var anim = rt.gameObject.AddComponent<UIFrameAnimator>();
        anim.target = image;
        return anim;
    }

    // ─────────────────────────────────────────────────────────────
    // 전황 일지 창 (뒤는 어둡게)
    //   왼쪽 = 턴 숫자 + 소식 칸 5개 (색 띠 · 그림 · 제목 · 설명 · [가기]), 오른쪽 = 목표 · 방금 싸운 땅 · [확인]
    // ─────────────────────────────────────────────────────────────

    private static NewsPanel BuildNewsPanel(RectTransform root, CampaignData data)
    {
        var dim = Box(root, "NewsPanel", 0, 0, 1920, 1080, new Color(0.04f, 0.04f, 0.055f, 0.75f), false); // 뒤 클릭 막기
        var v = dim.gameObject.AddComponent<NewsPanel>();
        const float w = 1520f, h = 940f, pad = 36f, leftW = 820f;
        Box(dim, "Border", (1920 - w) / 2f - 4, (1080 - h) / 2f - 4, w + 8, h + 8, new Color(0.59f, 0.48f, 0.24f), true).GetComponent<Image>().raycastTarget = false;
        var box = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, new Color(0.12f, 0.12f, 0.16f), true);
        Label(box, "Title", "전황 일지", 40, TextAnchor.MiddleLeft, Gold, pad, 18, 400, 56);

        // 턴 현판: [N] 턴 — 숫자는 슬롯머신처럼 도는 창 안에 (위아래로 넘친 숫자는 가려짐)
        const float signW = 340f, signH = 84f, vpW = 150f;
        var sign = Box(box, "TurnSign", pad + (leftW - signW) / 2f, 84, signW, signH, new Color(0.26f, 0.17f, 0.38f), true);
        sign.GetComponent<Image>().raycastTarget = false;
        var vp = Box(sign, "TurnViewport", 40, 4, vpW, signH - 8, new Color(0f, 0f, 0f, 0.25f), true);
        vp.GetComponent<Image>().raycastTarget = false;
        vp.gameObject.AddComponent<RectMask2D>();
        v.turnViewport = vp;
        Text TurnNumber(string name)
        {
            var t = Label(vp, name, "", 60, TextAnchor.MiddleCenter, Color.white, 0, 0, vpW, signH - 8);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }
        v.turnTextA = TurnNumber("TurnA");
        v.turnTextB = TurnNumber("TurnB");
        v.turnTextB.rectTransform.anchoredPosition = new Vector2(0f, -(signH - 8));
        Label(sign, "Turn", "턴", 44, TextAnchor.MiddleLeft, Color.white, 40 + vpW + 20, 0, 100, signH);

        // 소식 칸
        const float rowY = 186f, rowH = 124f, rowGap = 12f, icon = 96f;
        int n = CampaignProgress.MaxNews;
        var rowColor = new Color(0.2f, 0.17f, 0.27f);
        v.rows = new GameObject[n];
        v.markers = new Image[n];
        v.anims = new UIFrameAnimator[n];
        v.titleTexts = new Text[n];
        v.detailTexts = new Text[n];
        v.goButtons = new Button[n];
        for (int i = 0; i < n; i++)
        {
            var row = Box(box, "Row_" + i, pad, rowY + i * (rowH + rowGap), leftW, rowH, rowColor, true);
            row.GetComponent<Image>().raycastTarget = false;
            v.markers[i] = Box(row, "Marker", 0, 6, 8, rowH - 12, Color.white, false).GetComponent<Image>();
            v.markers[i].raycastTarget = false;
            var pic = Box(row, "Picture", 20, 14, icon, icon, new Color(0.08f, 0.07f, 0.11f), true);
            pic.GetComponent<Image>().raycastTarget = false;
            v.anims[i] = Portrait(pic, 0, 0, icon);
            v.titleTexts[i] = Label(row, "Title", "", 28, TextAnchor.MiddleLeft, Color.white, 136, 16, leftW - 136 - 160, 42);
            v.titleTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            v.titleTexts[i].resizeTextForBestFit = true;
            v.titleTexts[i].resizeTextMinSize = 16;
            v.titleTexts[i].resizeTextMaxSize = 28;
            v.detailTexts[i] = Label(row, "Detail", "", 21, TextAnchor.UpperLeft, SubText, 136, 62, leftW - 136 - 160, 56);
            v.detailTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            v.goButtons[i] = OpenButton(row, "GoButton", "가기", leftW - 140, 32, 120, 60, 26);
            UnityEventTools.AddIntPersistentListener(v.goButtons[i].onClick, new UnityAction<int>(v.OnClickGo), i);
            CenterPivot(row);
            v.rows[i] = row.gameObject;
        }
        var none = Box(box, "EmptyRow", pad, rowY, leftW, rowH, rowColor, true);
        none.GetComponent<Image>().raycastTarget = false;
        Label(none, "Text", "별다른 소식이 없다.", 28, TextAnchor.MiddleCenter, new Color(0.7f, 0.71f, 0.77f), 0, 0, leftW, rowH);
        CenterPivot(none);
        v.emptyRow = none.gameObject;
        var scholar = AssetDatabase.LoadAssetAtPath<UnitData>($"{URUnitDataBuilder.UnitDir}/Unit_HuangQuan.asset"); // 임시 그림: 연구소 책사와 같다
        if (scholar != null) v.researchFrames = scholar.idleFrames;

        // 오른쪽: 목표
        const float rightX = pad + leftW + 44f, rightW = w - pad - rightX;
        SectionHead(box, "GoalHead", "천하 통일까지", rightX, 24, rightW, 28);
        const int goals = 7;
        const float goalH = 44f;
        v.goalRows = new GameObject[goals];
        v.goalChecks = new Image[goals];
        v.goalTexts = new Text[goals];
        for (int i = 0; i < goals; i++)
        {
            var row = Box(box, "Goal_" + i, rightX, 88 + i * goalH, rightW, goalH, Color.clear, false);
            row.GetComponent<Image>().raycastTarget = false;
            Box(row, "BoxLine", 10, 9, 26, 26, new Color(0.59f, 0.48f, 0.24f), false).GetComponent<Image>().raycastTarget = false;
            Box(row, "BoxInner", 12, 11, 22, 22, new Color(0.12f, 0.12f, 0.16f), false).GetComponent<Image>().raycastTarget = false;
            v.goalChecks[i] = Box(row, "Check", 16, 15, 14, 14, new Color(0.5f, 0.85f, 0.55f), false).GetComponent<Image>();
            v.goalChecks[i].raycastTarget = false;
            v.goalTexts[i] = Label(row, "Text", "", 24, TextAnchor.MiddleLeft, Color.white, 54, 0, rightW - 60, goalH);
            v.goalRows[i] = row.gameObject;
        }

        // 오른쪽: 방금 싸운 땅
        const float regionY = 414f, okH = 96f;
        var region = Box(box, "Region", rightX, regionY, rightW, h - regionY - okH - pad - 16f, Color.clear, false);
        region.GetComponent<Image>().raycastTarget = false;
        v.regionBox = region.gameObject;
        v.regionTitleText = SectionHead(region, "RegionTitle", "", 0, 0, rightW, 28);
        v.regionLevelText = Label(region, "Level", "", 22, TextAnchor.MiddleRight, SubText, 0, 0, rightW - 14, 52);
        v.regionLabel = Label(region, "GaugeLabel", "", 24, TextAnchor.MiddleLeft, SubText, 10, 64, 90, 40);
        int pips = MaxPips(data);
        const float pipW = 52f, pipGap = 6f;
        v.regionPips = new Image[pips];
        for (int i = 0; i < pips; i++)
        {
            v.regionPips[i] = Box(region, "Pip_" + i, 106 + i * (pipW + pipGap), 72, pipW, 24, Color.white, true).GetComponent<Image>();
            v.regionPips[i].raycastTarget = false;
        }
        v.regionNoteText = Label(region, "Note", "", 22, TextAnchor.MiddleLeft, SubText, 10, 108, rightW - 20, 36);
        v.bossAnim = Portrait(region, (rightW - 230f) / 2f, 146, 230);

        var ok = MakeButton(box, "CloseButton", "확인", rightX, h - pad - okH, rightW, okH, URButtonColor.Confirm, 38, out _);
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
    // 본거지 총공격 화면 (지도 위를 모두 덮는다)
    //   왼쪽 (지도 자리) = 위에 본성, 아래에 서문 · 동문, 맨 아래 보낼 부대. 오른쪽 (정보 뷰 자리) = 고른 문 · 보상 · 버튼
    // ─────────────────────────────────────────────────────────────

    private static AssaultPanel BuildAssaultPanel(RectTransform root)
    {
        var panel = Box(root, "AssaultPanel", 0, 0, 1920, 1080, ScreenBgColor, false); // 뒤 클릭 막기
        var v = panel.gameObject.AddComponent<AssaultPanel>();
        v.squadOnColor = URButtonColor.Selected;
        v.squadOffColor = URButtonColor.Unselected;

        Box(panel, "TopBar", 0, 0, 1920, 80, new Color(0f, 0f, 0f, 0.45f), false).GetComponent<Image>().raycastTarget = false;
        v.titleText = Label(panel, "Title", "", 40, TextAnchor.MiddleLeft, Gold, 32, 0, 500, 80);
        v.subText = Label(panel, "Sub", "", 26, TextAnchor.MiddleLeft, SubText, 420, 0, 800, 80);

        var field = Box(panel, "Field", MapX, MapY, MapW, MapH, new Color(0.23f, 0.17f, 0.29f), true);
        field.GetComponent<Image>().raycastTarget = false;

        // 문: 0 서문 · 1 동문 · 2 본성
        const int gates = 3;
        const float gateW = 400f, gateH = 330f, face = 150f, edge = 5f;
        var spots = new[] { new Vector2(116, 404), new Vector2(MapW - 116 - gateW, 404), new Vector2((MapW - gateW) / 2f, 34) };
        v.gateLinks = new[]
        {
            Line(field, "Link_West", new Vector2(spots[0].x + gateW - 6, spots[0].y + 100), new Vector2(spots[2].x + 100, spots[2].y + gateH - 4), 8f, v.linkColor),
            Line(field, "Link_East", new Vector2(spots[1].x + 6, spots[1].y + 100), new Vector2(spots[2].x + gateW - 100, spots[2].y + gateH - 4), 8f, v.linkColor),
        };
        v.gateButtons = new Button[gates];
        v.gateFrames = new Image[gates];
        v.gateNames = new Text[gates];
        v.gatePortraits = new UIFrameAnimator[gates];
        v.gateBosses = new Text[gates];
        v.gateStates = new Text[gates];
        for (int i = 0; i < gates; i++)
        {
            var btn = MakeButton(field, "Gate_" + i, "", spots[i].x, spots[i].y, gateW, gateH, v.frameColor, 30, out v.gateNames[i]);
            btn.transition = Selectable.Transition.None; // 고른 문은 테두리 색으로
            var rt = (RectTransform)btn.transform;
            v.gateButtons[i] = btn;
            v.gateFrames[i] = rt.GetComponent<Image>();
            var inner = Box(rt, "Face", edge, edge, gateW - edge * 2f, gateH - edge * 2f, new Color(0.12f, 0.105f, 0.16f), true);
            inner.GetComponent<Image>().raycastTarget = false;
            inner.SetAsFirstSibling();
            v.gateNames[i].rectTransform.anchoredPosition = new Vector2(0f, -14f);
            v.gateNames[i].rectTransform.sizeDelta = new Vector2(gateW, 40f);
            var tile = Box(rt, "Picture", (gateW - face) / 2f, 62, face, face, InnerColor, true);
            tile.GetComponent<Image>().raycastTarget = false;
            v.gatePortraits[i] = Portrait(tile, 0, 0, face);
            v.gateBosses[i] = Label(rt, "Boss", "", 28, TextAnchor.MiddleCenter, Gold, 0, 218, gateW, 40);
            v.gateStates[i] = Label(rt, "State", "", 24, TextAnchor.MiddleCenter, SubText, 0, 272, gateW, 36);
            UnityEventTools.AddIntPersistentListener(btn.onClick, v.OnClickGate, i);
        }

        // 보낼 부대: 장수 그림 · 이름 · 출진 칸 전체 HP · 상태
        int squads = CampaignProgress.MaxSquads;
        const float sx = 36f, sy = 806f, sh = 130f, sgap = 18f, pic = 114f, tx = pic + 22f;
        float sw = (MapW - sx * 2f - sgap * (squads - 1)) / squads;
        Label(field, "SquadLabel", "보낼 부대", 24, TextAnchor.MiddleLeft, SubText, sx, sy - 42, 300, 36);
        v.squadButtons = new Button[squads];
        v.squadPortraits = new UIFrameAnimator[squads];
        v.squadNames = new Text[squads];
        v.squadLeaders = new Text[squads];
        v.squadHpFills = new RectTransform[squads];
        v.squadStates = new Text[squads];
        for (int i = 0; i < squads; i++)
        {
            var btn = MakeButton(field, "Squad_" + i, "", sx + i * (sw + sgap), sy, sw, sh, v.squadOffColor, 26, out var blank);
            Object.DestroyImmediate(blank.gameObject);
            var rt = (RectTransform)btn.transform;
            v.squadButtons[i] = btn;
            var tile = Box(rt, "Picture", 8, 8, pic, pic, InnerColor, true);
            tile.GetComponent<Image>().raycastTarget = false;
            v.squadPortraits[i] = Portrait(tile, 0, 0, pic);
            v.squadNames[i] = Label(rt, "Name", "", 26, TextAnchor.MiddleLeft, Color.white, tx, 8, 120, 38);
            v.squadLeaders[i] = Label(rt, "Leader", "", 22, TextAnchor.MiddleRight, Color.white, tx + 100, 8, sw - tx - 114, 38);
            var bar = Box(rt, "HpBar", tx, 54, sw - tx - 14, 18, InnerColor, false);
            bar.GetComponent<Image>().raycastTarget = false;
            var fill = Box(bar, "Fill", 0, 0, sw - tx - 14, 18, v.okColor, false);
            fill.GetComponent<Image>().raycastTarget = false;
            v.squadHpFills[i] = fill;
            v.squadStates[i] = Label(rt, "State", "", 21, TextAnchor.MiddleLeft, Color.white, tx, 82, sw - tx - 14, 36);
            UnityEventTools.AddIntPersistentListener(btn.onClick, v.OnClickSquad, i);
        }

        // 고른 문
        var side = Box(panel, "Side", SideX, MapY - TopH, SideW, SideH, PanelColor, true);
        side.GetComponent<Image>().raycastTarget = false;
        void Divider(string name, float y) => Box(side, name, Pad, y, InW, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        v.gateTitle = Label(side, "GateTitle", "", 34, TextAnchor.MiddleLeft, Color.white, Pad, 14, 200, 52);
        v.gateLevel = Label(side, "GateLevel", "", 26, TextAnchor.MiddleRight, Gold, Pad, 14, InW, 52);
        v.duelText = Label(side, "Duel", "", 26, TextAnchor.MiddleLeft, v.badColor, Pad, 70, InW, 40);
        v.duelText.horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 글은 글자를 줄여 한 줄에
        v.duelText.verticalOverflow = VerticalWrapMode.Truncate;
        v.duelText.resizeTextForBestFit = true;
        v.duelText.resizeTextMinSize = 16;
        v.duelText.resizeTextMaxSize = 26;
        Divider("Divider1", 124);
        Label(side, "EnemyLabel", "남은 적", 24, TextAnchor.MiddleLeft, SubText, Pad, 134, 200, 36);
        int cells = SquadState.BattleSlots;
        const float cellGap = 8f;
        float cell = (InW - (cells - 1) * cellGap) / cells;
        v.enemyCells = new EnemyUnitCell[cells];
        v.enemyCrosses = new GameObject[cells];
        for (int i = 0; i < cells; i++)
        {
            v.enemyCells[i] = EnemyCell(side, i, Pad + i * (cell + cellGap), 176, cell);
            var rt = (RectTransform)v.enemyCells[i].transform;
            var cross = Box(rt, "Cross", 0, 0, cell, cell, Color.clear, false);
            cross.GetComponent<Image>().raycastTarget = false;
            Line(cross, "A", new Vector2(12, 12), new Vector2(cell - 12, cell - 12), 5f, v.badColor);
            Line(cross, "B", new Vector2(cell - 12, 12), new Vector2(12, cell - 12), 5f, v.badColor);
            v.enemyCells[i].tip.transform.SetAsLastSibling();
            v.enemyCrosses[i] = cross.gameObject;
            cross.gameObject.SetActive(false);
        }

        Divider("Divider2", 264);
        Label(side, "RewardLabel", "모두 뚫으면 받는 보상", 24, TextAnchor.MiddleLeft, SubText, Pad, 274, InW, 36);
        v.gearTexts = new Text[gates];
        v.gearBars = new Image[gates];
        for (int i = 0; i < gates; i++)
        {
            var row = Box(side, "Gear_" + i, Pad, 316 + i * 58, InW, 50, InnerColor, true);
            row.GetComponent<Image>().raycastTarget = false;
            v.gearBars[i] = Box(row, "Grade", 4, 6, 7, 38, Color.white, false).GetComponent<Image>();
            v.gearBars[i].raycastTarget = false;
            v.gearTexts[i] = Label(row, "Name", "", 24, TextAnchor.MiddleLeft, Color.white, 22, 0, InW - 30, 50);
        }
        const int icons = 4; // 금 · 병법서 · 공적 · 경험
        float iconW = (InW - (icons - 1) * 8f) / icons;
        v.rewardIcons = new GameObject[icons];
        v.rewardNames = new Text[icons];
        v.rewardCounts = new Text[icons];
        for (int i = 0; i < icons; i++)
        {
            var rt = Box(side, "Reward_" + i, Pad + i * (iconW + 8f), 498, iconW, 90, InnerColor, true);
            rt.GetComponent<Image>().raycastTarget = false;
            v.rewardIcons[i] = rt.gameObject;
            v.rewardNames[i] = Label(rt, "Name", "", 22, TextAnchor.MiddleCenter, Color.white, 0, 8, iconW, 34);
            v.rewardCounts[i] = Label(rt, "Count", "", 28, TextAnchor.MiddleCenter, Color.white, 0, 44, iconW, 38);
        }

        const float h = 72f;
        v.bagButton = OpenButton(side, "BagButton", "가방", Pad, BigY - 16f - h, InW, h, 32);
        UnityEventTools.AddPersistentListener(v.bagButton.onClick, new UnityAction(v.OnClickBag));
        v.retreatButton = BackButton(side, new UnityAction(v.OnClickRetreat));
        v.retreatLabel = v.retreatButton.GetComponentInChildren<Text>(); // 싸운 뒤에는 "물러나기"
        FitOneLine(v.retreatLabel);
        v.goButton = MakeButton(side, "GoButton", "출진", ActX, BigY, ActW, BigH, URButtonColor.Go, 40, out v.goLabel);
        FitOneLine(v.goLabel);
        UnityEventTools.AddPersistentListener(v.goButton.onClick, new UnityAction(v.OnClickGo));

        // 방향키: 본성 ↕ 서문 · 동문 ↕ 부대 → [출진], 동문 · 본성 → 남은 적 ↓ [가방] ↓ [뒤로] / [물러나기] [출진]
        var cellS = v.enemyCells.Select(x => x.selectable).ToArray();
        Nav(v.gateButtons[2], null, v.gateButtons[0], v.gateButtons[0], cellS[0]);
        Nav(v.gateButtons[0], v.gateButtons[2], v.squadButtons[0], null, v.gateButtons[1]);
        Nav(v.gateButtons[1], v.gateButtons[2], v.squadButtons[0], v.gateButtons[0], cellS[0]);
        for (int i = 0; i < squads; i++)
            Nav(v.squadButtons[i], i == 0 ? v.gateButtons[0] : v.gateButtons[1], v.goButton, i > 0 ? v.squadButtons[i - 1] : null, i + 1 < squads ? v.squadButtons[i + 1] : v.goButton);
        for (int i = 0; i < cells; i++)
            Nav(cellS[i], null, v.bagButton, i > 0 ? cellS[i - 1] : v.gateButtons[1], i + 1 < cells ? cellS[i + 1] : null);
        Nav(v.bagButton, cellS[0], v.goButton, v.gateButtons[1], null);
        Nav(v.retreatButton, v.bagButton, null, v.squadButtons[0], v.goButton);
        Nav(v.goButton, v.bagButton, null, v.retreatButton, null);

        // 가방 (전투 화면과 같은 창)
        URBattleSceneBuilder.InitShared();
        v.bagPanel = URBattleSceneBuilder.BuildBagPanel(panel);

        // 물러나기 확인 창: 처음 커서 = 계속 싸우기
        const float cw = 860f, ch = 400f, btnW = 300f, btnH = 88f, bgap = 24f;
        var dim = Box(panel, "RetreatConfirm", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.6f), false);
        var box = Box(dim, "Window", (1920 - cw) / 2f, (1080 - ch) / 2f, cw, ch, PanelColor, true);
        Label(box, "Title", "총공격을 그만두고 물러날까?", 40, TextAnchor.MiddleCenter, Gold, 0, 28, cw, 60);
        v.confirmText = Label(box, "Text", "", 26, TextAnchor.UpperCenter, Color.white, 40, 114, cw - 80, 150);
        v.confirmText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.confirmText.lineSpacing = 1.3f;
        float bx = (cw - btnW * 2f - bgap) / 2f, byy = ch - btnH - 28f;
        var stay = MakeButton(box, "KeepFightingButton", "계속 싸우기", bx, byy, btnW, btnH, URButtonColor.Confirm, 34, out _);
        UnityEventTools.AddPersistentListener(stay.onClick, new UnityAction(v.OnClickKeepFighting));
        var leave = MakeButton(box, "RetreatConfirmButton", "물러나기", bx + btnW + bgap, byy, btnW, btnH, URButtonColor.Back, 34, out _);
        UnityEventTools.AddPersistentListener(leave.onClick, new UnityAction(v.OnClickRetreatConfirm));
        Nav(stay, null, null, null, leave);
        Nav(leave, null, null, stay, null);
        URBuildUtil.AddKeyboardScope(dim.gameObject, stay, new UnityAction(v.OnClickKeepFighting));
        dim.gameObject.SetActive(false);
        v.confirmPanel = dim.gameObject;

        // 게임 오버 창 (물러나는 순간 장수가 세 번째 상처를 입었을 때)
        var over = Box(panel, "GameOver", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.75f), false);
        var win = Box(over, "Window", (1920 - cw) / 2f, (1080 - ch) / 2f, cw, ch, PanelColor, true);
        Label(win, "Title", "게임 오버", 48, TextAnchor.MiddleCenter, v.badColor, 0, 28, cw, 70);
        v.overText = Label(win, "Text", "", 26, TextAnchor.UpperCenter, Color.white, 40, 124, cw - 80, 130);
        v.overText.horizontalOverflow = HorizontalWrapMode.Wrap;
        var main = MakeButton(win, "MainMenuButton", "메인으로", (cw - btnW) / 2f, byy, btnW, btnH, URButtonColor.Back, 34, out _);
        UnityEventTools.AddPersistentListener(main.onClick, new UnityAction(v.OnClickMainMenu));
        URBuildUtil.AddKeyboardScope(over.gameObject, main, null);
        over.gameObject.SetActive(false);
        v.overPanel = over.gameObject;

        URBuildUtil.AddKeyboardScope(panel.gameObject, v.gateButtons[0], new UnityAction(v.OnClickRetreat)); // Esc = 뒤로 · 물러나기 (확인 창)
        panel.gameObject.SetActive(false);
        return v;
    }

    /// <summary>두 점 (부모 왼쪽 위 기준, y는 아래로)을 잇는 선.</summary>
    private static Image Line(RectTransform parent, string name, Vector2 a, Vector2 b, float thick, Color color)
    {
        var d = b - a;
        var rt = Box(parent, name, 0, 0, d.magnitude, thick, color, false);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2((a.x + b.x) / 2f, -(a.y + b.y) / 2f);
        rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        var img = rt.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    // ─────────────────────────────────────────────────────────────
    // 이벤트 화면 (GDD 12.21): 지도는 그대로 보이고, 그 위에 깃발 · 화살표. 오른쪽 정보 뷰 자리 = 설명 · 동료 · 버튼
    // ─────────────────────────────────────────────────────────────

    private static EventPanel BuildEventPanel(RectTransform root, CampaignData data, CampaignMapController c)
    {
        var panel = Box(root, "EventPanel", 0, TopH, 1920, 1080 - TopH, Color.clear, false); // 뒤 클릭 막기 (지도는 보인다)
        var v = panel.gameObject.AddComponent<EventPanel>();
        var field = Box(panel, "Field", MapX, MapY - TopH, MapW, MapH, Color.clear, false);
        field.GetComponent<Image>().raycastTarget = false;

        // 이벤트마다: 이웃 세력의 화살표 묶음 (깃발 아래)
        int n = data.events.Length;
        v.arrows = new GameObject[n];
        for (int i = 0; i < n; i++)
        {
            var group = Box(field, "Arrows_" + data.events[i].id, 0, 0, MapW, MapH, Color.clear, false);
            group.GetComponent<Image>().raycastTarget = false;
            foreach (var a in data.events[i].aftermath) Arrow(group, data, c, a);
            v.arrows[i] = group.gameObject;
            group.gameObject.SetActive(false);
        }

        v.flags = new Button[n];
        v.flagFrames = new Image[n];
        v.flagFaces = new Image[n];
        v.flagTexts = new Text[n];
        for (int i = 0; i < n; i++)
        {
            var ev = data.events[i];
            float w = 60f + ev.title.Length * 27f;
            const float h = 58f;
            var btn = MakeButton(field, "Flag_" + ev.id, ev.title, ev.flagPosition.x - w / 2f, ev.flagPosition.y - h / 2f, w, h, v.frameOffColor, 30, out v.flagTexts[i]);
            btn.transition = Selectable.Transition.None; // 고른 깃발은 테두리 색으로
            var face = Box((RectTransform)btn.transform, "Face", 4, 4, w - 8, h - 8, v.readyColor, true);
            face.GetComponent<Image>().raycastTarget = false;
            face.SetAsFirstSibling();
            v.flags[i] = btn;
            v.flagFrames[i] = btn.GetComponent<Image>();
            v.flagFaces[i] = face.GetComponent<Image>();
            UnityEventTools.AddIntPersistentListener(btn.onClick, v.OnClickEvent, i);
        }

        // 오른쪽
        var side = Box(panel, "Side", SideX, MapY - TopH, SideW, SideH, PanelColor, true);
        v.headText = Label(side, "Title", "다음 이벤트", 38, TextAnchor.MiddleLeft, Gold, Pad, 20, InW, 56);

        // 목록: 고른 카드가 펼쳐지면 아래 카드가 내려간다
        var list = Box(side, "List", Pad, 92, InW, BigY - 92 - 20, Color.clear, false);
        list.GetComponent<Image>().raycastTarget = false;
        Stack(list, 12f, 0);
        v.items = new EventItemView[n];
        for (int i = 0; i < n; i++)
        {
            v.items[i] = EventItem(list, "Event_" + data.events[i].id);
            UnityEventTools.AddIntPersistentListener(v.items[i].button.onClick, v.OnClickEvent, i);
        }

        v.closeButton = BackButton(side, new UnityAction(v.OnClickClose));
        v.startButton = MakeButton(side, "StartButton", "이벤트 시작", ActX, BigY, ActW, BigH, URButtonColor.Confirm, 40, out _);
        DimWhenOff(v.startButton);
        UnityEventTools.AddPersistentListener(v.startButton.onClick, new UnityAction(v.OnClickStart));
        v.scope = URBuildUtil.AddKeyboardScope(panel.gameObject, v.closeButton, new UnityAction(v.OnClickClose));

        BuildJoinView(panel, v);
        panel.gameObject.SetActive(false);
        return v;
    }

    /// <summary>위에서 아래로 쌓는다. 꺼진 칸은 자리를 차지하지 않는다.</summary>
    private static void Stack(RectTransform rt, float gap, int pad)
    {
        var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        g.padding = new RectOffset(pad, pad, pad, pad);
        g.spacing = gap;
        g.childAlignment = TextAnchor.UpperLeft;
        g.childControlWidth = g.childControlHeight = true;
        g.childForceExpandWidth = true;
        g.childForceExpandHeight = false;
    }

    /// <summary>쌓는 칸 하나 (높이 고정, 투명)</summary>
    private static RectTransform StackRow(RectTransform parent, string name, float w, float h)
    {
        var rt = Box(parent, name, 0, 0, w, h, Color.clear, false);
        rt.GetComponent<Image>().raycastTarget = false;
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
        return rt;
    }

    /// <summary>이벤트 목록의 카드: 머리 (이름 · 한 줄) + 고르면 펼쳐지는 동료 · 그 사이 천하는</summary>
    private static EventItemView EventItem(RectTransform list, string name)
    {
        const float edge = 4f, x = 20f, pic = 150f, unit = 74f, head = 104f, w = InW - edge * 2f;
        var rt = Box(list, name, 0, 0, InW, head + edge * 2f, Color.white, true);
        var v = rt.gameObject.AddComponent<EventItemView>();
        v.frame = rt.GetComponent<Image>();
        v.button = rt.gameObject.AddComponent<Button>();
        v.button.targetGraphic = v.frame;
        v.button.transition = Selectable.Transition.None; // 고른 카드는 테두리 색으로
        Stack(rt, 0f, (int)edge);
        v.inner = Box(rt, "Inner", edge, edge, w, head, Color.white, true).GetComponent<Image>();
        v.inner.raycastTarget = false;
        v.inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // 카드 크기를 따라 늘어난다
        var irt = (RectTransform)v.inner.transform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(edge, edge);
        irt.offsetMax = new Vector2(-edge, -edge);

        var top = StackRow(rt, "Head", w, head);
        v.titleText = Label(top, "Title", "", 34, TextAnchor.MiddleLeft, Color.white, x, 12, 280, 46);
        v.stateText = Label(top, "State", "", 22, TextAnchor.MiddleRight, SubText, w - x - 130, 12, 130, 46);
        v.summaryText = Label(top, "Summary", "", 22, TextAnchor.MiddleLeft, SubText, x, 58, w - x * 2f, 34);
        v.summaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.summaryText.verticalOverflow = VerticalWrapMode.Truncate;
        v.summaryText.resizeTextForBestFit = true;
        v.summaryText.resizeTextMinSize = 16;
        v.summaryText.resizeTextMaxSize = 22;

        // 함께할 동료
        var mate = StackRow(rt, "Companion", w, 36f + pic + 50f);
        v.companionBox = mate.gameObject;
        Label(mate, "Head", "함께할 동료", 22, TextAnchor.MiddleLeft, Gold, x, 0, 200, 30);
        var tile = Box(mate, "Leader", x, 36, pic, pic, InnerColor, true);
        tile.GetComponent<Image>().raycastTarget = false;
        v.companionAnim = Portrait(tile, 0, 0, pic, 3f, 0.03f);
        v.companionName = Label(mate, "LeaderName", "", 26, TextAnchor.MiddleCenter, Color.white, x, 36 + pic + 4, pic, 36);
        const int units = 3;
        v.unitBoxes = new GameObject[units];
        v.unitAnims = new UIFrameAnimator[units];
        float unitsX = x + pic + 14f;
        for (int i = 0; i < units; i++)
        {
            var box = Box(mate, "Unit_" + i, unitsX + i * (unit + 6f), 36 + pic - unit, unit, unit, InnerColor, true);
            box.GetComponent<Image>().raycastTarget = false;
            v.unitBoxes[i] = box.gameObject;
            v.unitAnims[i] = Portrait(box, 0, 0, unit, 3f, 0.03f);
        }
        v.unitsText = Label(mate, "UnitNames", "", 22, TextAnchor.MiddleLeft, Color.white, unitsX, 36 + pic + 4, w - unitsX - 8, 36);

        // 그 사이 천하는
        const int lines = 3;
        var world = StackRow(rt, "WorldHead", w, 40);
        v.worldHead = world.gameObject;
        Label(world, "Label", "그 사이 천하는", 22, TextAnchor.MiddleLeft, Gold, x, 0, 300, 34);
        v.worldRows = new GameObject[lines];
        v.worldDots = new Image[lines];
        v.worldTexts = new Text[lines];
        for (int i = 0; i < lines; i++)
        {
            var row = StackRow(rt, "World_" + i, w, 40);
            v.worldRows[i] = row.gameObject;
            v.worldDots[i] = Box(row, "Dot", x, 11, 18, 18, Color.white, true).GetComponent<Image>();
            v.worldDots[i].raycastTarget = false;
            v.worldTexts[i] = Label(row, "Line", "", 25, TextAnchor.MiddleLeft, Color.white, x + 32, 0, w - x * 2f - 32, 40);
        }
        v.foot = StackRow(rt, "Foot", w, 14).gameObject;
        v.companionBox.SetActive(false);
        v.worldHead.SetActive(false);
        v.foot.SetActive(false);
        foreach (var row in v.worldRows) row.SetActive(false);
        return v;
    }

    /// <summary>동료 합류 장면: 어두운 지도 위에 동료 (사용자: 조금 작게) · 데려온 병사 · 한마디, 오른쪽에 새 부대와 [확인].</summary>
    private static void BuildJoinView(RectTransform panel, EventPanel v)
    {
        var dim = Box(panel, "JoinView", 0, 0, 1920, 1080 - TopH, Color.clear, false); // 뒤 클릭 막기
        v.joinView = dim.gameObject;
        var stage = Box(dim, "Stage", MapX, MapY - TopH, MapW, MapH, new Color(0.05f, 0.05f, 0.08f, 0.72f), false);
        stage.GetComponent<Image>().raycastTarget = false;
        const float big = 440f, small = 250f, floor = 690f; // floor = 그림 칸의 아래 끝 (대사 칸 위)
        v.joinAnim = Portrait(stage, 170, floor - big, big);
        v.joinUnitAnims = new UIFrameAnimator[3];
        for (int i = 0; i < v.joinUnitAnims.Length; i++) v.joinUnitAnims[i] = Portrait(stage, 610 + i * 190, floor - small - 40f, small);
        var talk = Box(stage, "Dialogue", 44, 716, MapW - 88, 196, new Color(0.095f, 0.1f, 0.135f), true);
        talk.GetComponent<Image>().raycastTarget = false;
        v.joinName = Label(talk, "Name", "", 32, TextAnchor.MiddleLeft, Gold, 32, 18, 600, 48);
        v.joinLine = Label(talk, "Line", "", 32, TextAnchor.UpperLeft, Color.white, 32, 82, MapW - 152, 100);
        v.joinLine.horizontalOverflow = HorizontalWrapMode.Wrap;

        var side = Box(dim, "Side", SideX, MapY - TopH, SideW, SideH, PanelColor, true);
        side.GetComponent<Image>().raycastTarget = false;
        Label(side, "Title", "동료 합류!", 44, TextAnchor.MiddleLeft, Gold, Pad, 20, 260, 60);
        v.joinSquadText = Label(side, "Squad", "", 28, TextAnchor.MiddleRight, SubText, Pad + 260, 22, InW - 260, 56);
        v.joinMembers = new Text[4];
        for (int i = 0; i < v.joinMembers.Length; i++)
        {
            v.joinMembers[i] = Label(side, "Member_" + i, "", i == 0 ? 34 : 28, TextAnchor.MiddleLeft, Color.white, Pad, 108 + i * 54, InW, 50);
            v.joinMembers[i].supportRichText = true;
        }
        v.joinButton = MakeButton(side, "JoinButton", "확인", Pad, BigY, InW, BigH, URButtonColor.Confirm, 44, out _);
        UnityEventTools.AddPersistentListener(v.joinButton.onClick, new UnityAction(v.OnClickClose));
        URBuildUtil.AddKeyboardScope(dim.gameObject, v.joinButton, new UnityAction(v.OnClickClose));
        dim.gameObject.SetActive(false);
    }

    /// <summary>이웃 세력이 땅을 차지하는 화살표: 그 세력의 붙은 땅 중 가장 가까운 곳에서. 이름을 가리지 않게 짧게.</summary>
    private static void Arrow(RectTransform group, CampaignData data, CampaignMapController c, LandAbsorb a)
    {
        int to = System.Array.FindIndex(data.lands, l => l.landName == a.land);
        var fa = data.factions.FirstOrDefault(f => f.factionName == a.faction);
        if (to < 0 || fa == null) return;
        Vector2 Center(int i) { var p = ((RectTransform)c.landMarks[i].transform).anchoredPosition; return new Vector2(p.x, -p.y); }
        Vector2 end = Center(to), from = Vector2.zero;
        float best = float.MaxValue;
        foreach (string name in fa.lands)
        {
            int i = System.Array.FindIndex(data.lands, l => l.landName == name);
            if (i < 0 || !(data.lands[to].neighbors.Contains(name) || data.lands[i].neighbors.Contains(a.land))) continue;
            float d = (Center(i) - end).magnitude;
            if (d < best) { best = d; from = Center(i); }
        }
        if (best == float.MaxValue) return;
        var dir = (end - from).normalized;
        Vector2 tail = from + dir * best * 0.22f, tip = from + dir * best * 0.72f;
        var side = new Vector2(-dir.y, dir.x);
        const float head = 34f;
        void Draw(float thick, float extra, Color color)
        {
            Line(group, "Shaft", tail - dir * extra, tip + dir * extra, thick, color);
            foreach (float s in new[] { 1f, -1f })
            {
                var back = (side * s * 0.8f - dir).normalized;
                Line(group, "Head", tip - back * (thick / 2f), tip + back * (head + extra), thick, color);
            }
        }
        Draw(20f, 4f, new Color(0.06f, 0.05f, 0.06f));
        Draw(12f, 0f, Color.Lerp(fa.color, Color.white, 0.2f));
    }

    // ─────────────────────────────────────────────────────────────
    // [쉬기] 확인 창: 실수로 턴을 넘기지 않게 한 번 묻는다
    // ─────────────────────────────────────────────────────────────

    private static void BuildRestPanel(RectTransform root, CampaignMapController c)
    {
        var dim = Box(root, "RestPanel", 0, 0, 1920, 1080, new Color(0f, 0f, 0f, 0.6f), false); // 뒤 클릭 막기
        const float w = 860f, h = 360f, btnW = 300f, btnH = 88f, gap = 24f;
        var box = Box(dim, "Window", (1920 - w) / 2f, (1080 - h) / 2f, w, h, PanelColor, true);
        Label(box, "Title", "한 턴 쉴까?", 40, TextAnchor.MiddleCenter, Gold, 0, 28, w, 60);
        c.restText = Label(box, "Text", "", 26, TextAnchor.UpperCenter, Color.white, 50, 108, w - 100, 120);
        c.restText.horizontalOverflow = HorizontalWrapMode.Wrap;
        c.restText.lineSpacing = 1.25f;
        float y = h - btnH - 28f, x = (w - btnW * 2f - gap) / 2f;
        var back = MakeButton(box, "CancelButton", "뒤로", x, y, btnW, btnH, URButtonColor.Back, 34, out _);
        UnityEventTools.AddPersistentListener(back.onClick, new UnityAction(c.OnClickRestCancel));
        var ok = MakeButton(box, "RestConfirmButton", "쉬기", x + btnW + gap, y, btnW, btnH, URButtonColor.Confirm, 34, out _);
        UnityEventTools.AddPersistentListener(ok.onClick, new UnityAction(c.OnClickRestConfirm));
        Nav(back, null, null, null, ok);
        Nav(ok, null, null, back, null);
        URBuildUtil.AddKeyboardScope(dim.gameObject, ok, new UnityAction(c.OnClickRestCancel)); // 커서 = 쉬기, Esc = 뒤로
        dim.gameObject.SetActive(false);
        c.restPanel = dim.gameObject;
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
        var btn = MakeButton(box, "MainMenuButton", "메인으로", (w - 320) / 2f, h - 140, 320, 100, URButtonColor.Back, 38, out _);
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

    /// <summary>버튼 글이 길면 한 줄에 들어가게 줄인다.</summary>
    private static void FitOneLine(Text t)
    {
        var rt = (RectTransform)t.transform;
        float full = rt.sizeDelta.y, line = t.fontSize * 1.5f; // 두 줄로 접히지 않을 높이
        rt.anchoredPosition += new Vector2(6f, -(full - line) / 2f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x - 12f, line);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 18;
        t.resizeTextMaxSize = t.fontSize;
    }

    /// <summary>다른 창으로 들어가는 버튼: 어두운 바탕 + 얇은 회색 테두리.</summary>
    private static Button OpenButton(RectTransform parent, string name, string label, float x, float y, float w, float h, int size)
    {
        var btn = MakeButton(parent, name, label, x, y, w, h, URButtonColor.OpenEdge, size, out _);
        var face = Box((RectTransform)btn.transform, "Face", 3, 3, w - 6, h - 6, URButtonColor.Open, true);
        face.GetComponent<Image>().raycastTarget = false;
        face.SetAsFirstSibling();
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
