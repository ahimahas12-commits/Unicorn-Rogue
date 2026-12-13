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
///   · 오른쪽: 고른 세력 정보 (이름 · 단계 · 점령도 칸 · 다음 웨이브 · 보상) + [출진] [편성] [메인으로]
///   · 편성 패널 (메인 화면과 같은 것), 클리어 창 (처음엔 꺼짐)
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
        c.testLevel = oldLevel;
        c.testSquad = oldSquad != null && oldSquad.Length == SquadState.TotalSlots && oldSquad.Any(u => u != null)
            ? oldSquad : DefaultTestSquad();

        var root = BuildCanvas(cam);
        BuildTop(root, c);
        BuildMap(root, c, campaign);
        BuildInfo(root, c, campaign);
        BuildButtons(root, c);
        c.formationView = URMainMenuSceneBuilder.BuildFormationPanel(root); // 지도 위에 덮이도록
        BuildClearPanel(root, c); // 맨 위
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
        // 전열 0~2, 후열 3~5, 대기 6~9
        s[0] = U("Unit_LightInfantry");
        s[1] = U("Unit_ZhaoYun");
        s[2] = U("Unit_ScoutCavalry");
        s[3] = U("Unit_ShortBowman");
        s[4] = U("Unit_ShortBowman");
        s[6] = U("Unit_LightInfantry");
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
        c.turnText = Label(root, "TurnText", "1 턴", 36, TextAnchor.MiddleRight, Color.white, 1400, 0, 488, 80);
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

        // 내 지역
        var player = Box(map, "PlayerRegion", data.playerMapPosition.x - RegionW / 2f, data.playerMapPosition.y - RegionH / 2f,
            RegionW, RegionH, data.playerColor, true);
        player.GetComponent<Image>().raycastTarget = false;
        Label(player, "Name", data.playerRegionName, 36, TextAnchor.MiddleCenter, Color.white, 0, 14, RegionW, 50);
        Label(player, "Owner", "내 영토", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), 0, 70, RegionW, 40);

        // 적 세력 지역
        c.regionImages = new Image[n];
        c.regionSelectFrames = new Image[n];
        c.regionStatusTexts = new Text[n];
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
        var panel = Box(root, "InfoPanel", 1400, MapY, 496, 700, PanelColor, true);
        panel.GetComponent<Image>().raycastTarget = false;
        var content = Box(panel, "Content", 0, 0, 496, 700, Color.clear, false);
        content.GetComponent<Image>().raycastTarget = false;
        c.infoContent = content.gameObject;

        c.factionNameText = Label(content, "FactionName", "", 36, TextAnchor.MiddleLeft, Color.white, 24, 20, 448, 56);
        c.stageText = Label(content, "Stage", "", 28, TextAnchor.MiddleLeft, Gold, 24, 82, 448, 40);

        Label(content, "OccupationLabel", "점령도", 26, TextAnchor.MiddleLeft, SubText, 24, 140, 200, 40);
        c.occupationText = Label(content, "OccupationValue", "", 26, TextAnchor.MiddleRight, Color.white, 248, 140, 224, 40);
        int pips = 3;
        if (data.factions != null) foreach (var f in data.factions) pips = Mathf.Max(pips, f.occupationGoal);
        pips = Mathf.Min(pips, 8);
        float pipW = (448f - (pips - 1) * 12f) / pips;
        c.occupationPips = new Image[pips];
        for (int i = 0; i < pips; i++)
        {
            var pip = Box(content, "Pip_" + i, 24 + i * (pipW + 12f), 190, pipW, 36, InnerColor, true);
            var img = pip.GetComponent<Image>();
            img.raycastTarget = false;
            c.occupationPips[i] = img;
        }

        Box(content, "Divider", 24, 250, 448, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        Label(content, "NextWaveLabel", "다음 웨이브", 26, TextAnchor.MiddleLeft, SubText, 24, 268, 448, 40);
        c.nextWaveText = Label(content, "NextWave", "", 26, TextAnchor.UpperLeft, Color.white, 24, 316, 448, 200);
        c.nextWaveText.horizontalOverflow = HorizontalWrapMode.Wrap;
        c.nextWaveText.lineSpacing = 1.2f;

        Box(content, "Divider2", 24, 540, 448, 2, new Color(1f, 1f, 1f, 0.15f), false).GetComponent<Image>().raycastTarget = false;
        c.rewardText = Label(content, "Reward", "", 24, TextAnchor.UpperLeft, SubText, 24, 560, 448, 120);
        c.rewardText.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    private static void BuildButtons(RectTransform root, CampaignMapController c)
    {
        c.attackButton = MakeButton(root, "AttackButton", "출진", 1400, 812, 496, 112, new Color(0.85f, 0.45f, 0.2f), 44, out c.attackLabel);
        UnityEventTools.AddPersistentListener(c.attackButton.onClick, new UnityAction(c.OnClickAttack));
        c.formationButton = MakeButton(root, "FormationButton", "편성", 1400, 940, 240, 116, new Color(0.3f, 0.45f, 0.75f), 38, out _);
        UnityEventTools.AddPersistentListener(c.formationButton.onClick, new UnityAction(c.OnClickFormation));
        c.mainMenuButton = MakeButton(root, "MainMenuButton", "메인으로", 1656, 940, 240, 116, new Color(0.45f, 0.45f, 0.5f), 34, out _);
        UnityEventTools.AddPersistentListener(c.mainMenuButton.onClick, new UnityAction(c.OnClickMainMenu));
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
