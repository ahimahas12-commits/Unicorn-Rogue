using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnicornRogue;

/// <summary>
/// 버튼 색 규칙 (12-25, GDD 12.3): 같은 행동은 어디서나 같은 색. 버튼을 새로 만들 때는 여기서 고른다.
/// 버튼이 아닌 것 (보상 칸 등)의 바탕에는 이 색을 쓰지 않는다.
/// </summary>
public static class URButtonColor
{
    /// <summary>싸우러 나간다: 출진 준비 · 출진</summary>
    public static readonly Color Go = new Color(0.80f, 0.30f, 0.22f);
    /// <summary>한다 · 좋다: 확인</summary>
    public static readonly Color Confirm = new Color(0.27f, 0.56f, 0.36f);
    /// <summary>값을 내고 고른 것에게 한다: 해금 · 강화 · 부활 · 상처 치료 · 모병 ([확인] 바로 위라 헷갈리지 않게 보라)</summary>
    public static readonly Color Upgrade = new Color(0.50f, 0.32f, 0.70f);
    /// <summary>다른 창으로 들어간다: 회복소 · 모병소 · 편성 · 가기 · 시설 아이콘. 어두운 바탕 + 회색 테두리 (금색 테두리는 "다 키운 유닛"만)</summary>
    public static readonly Color Open = new Color(0.13f, 0.135f, 0.18f), OpenEdge = new Color(0.34f, 0.36f, 0.44f);
    /// <summary>되돌아간다 · 무른다: 뒤로 · 메인으로 · 빼기</summary>
    public static readonly Color Back = new Color(0.36f, 0.37f, 0.45f);
    /// <summary>여럿 중 하나 고르기: 고른 것 (노랑) · 안 고른 것</summary>
    public static readonly Color Selected = new Color(0.78f, 0.58f, 0.16f), Unselected = new Color(0.27f, 0.29f, 0.37f);
}

public static class URBuildUtil
{
    private const string SelectFramePath = "Assets/Art/UI/UR_SelectFrame.png";

    /// <summary>키보드 커서 테두리 그림: 가운데가 빈 흰 네모 (24×24, 두께 3, 9조각 늘리기).</summary>
    public static Sprite SelectFrameSprite()
    {
        if (!File.Exists(SelectFramePath))
        {
            const int N = 24, T = 3;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                px[y * N + x] = x < T || y < T || x >= N - T || y >= N - T ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply();
            EnsureFolder(Path.GetDirectoryName(SelectFramePath).Replace('\\', '/'));
            File.WriteAllBytes(SelectFramePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SelectFramePath);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(SelectFramePath);
        if (imp.textureType != TextureImporterType.Sprite || imp.spriteBorder != new Vector4(8, 8, 8, 8))
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.filterMode = FilterMode.Point;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spriteBorder = new Vector4(8, 8, 8, 8);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(SelectFramePath);
    }

    /// <summary>
    /// 키보드 커서 (얇은 흰 테두리)를 캔버스 맨 위에 만든다. 자기 캔버스(정렬 순서 2000)라 어떤 창보다도 위에 그려진다.
    /// 씬마다 하나. 어떤 화면 · 창에서 쓸지는 AddKeyboardScope로 정한다.
    /// </summary>
    public static KeyboardCursor BuildKeyboardCursor(RectTransform root)
    {
        var go = new GameObject("KeyboardCursor", typeof(RectTransform), typeof(Canvas));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var canvas = go.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2000;
        var cursor = go.AddComponent<KeyboardCursor>();

        var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        var frt = (RectTransform)frame.transform;
        frt.SetParent(rt, false);
        frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(100f, 100f);
        var img = frame.GetComponent<Image>();
        img.sprite = SelectFrameSprite();
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 1f, 1f, 0.95f);
        img.raycastTarget = false;
        frame.SetActive(false);
        cursor.frame = frt;
        go.transform.SetAsLastSibling();
        return cursor;
    }

    /// <summary>이 화면 · 창을 키보드 조작 범위로 (first = 처음 커서 자리, cancel = Esc · Backspace).</summary>
    public static KeyboardScope AddKeyboardScope(GameObject go, Selectable first, UnityAction cancel)
    {
        var scope = go.AddComponent<KeyboardScope>();
        scope.firstSelected = first;
        if (cancel != null) UnityEventTools.AddPersistentListener(scope.onCancel, cancel);
        return scope;
    }

    /// <summary>버튼이 아닌 칸(편성 칸 · 특성 · 스킬 칸)도 키보드 커서가 갈 수 있게. 색 변화 없음.</summary>
    public static Selectable MakeSelectable(GameObject go)
    {
        var s = go.GetComponent<Selectable>();
        if (s == null) s = go.AddComponent<Selectable>();
        s.transition = Selectable.Transition.None;
        s.targetGraphic = go.GetComponent<Graphic>();
        return s;
    }
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    /// <summary>단색 사각형 스프라이트 (1 유닛 크기). pivot으로 왼쪽 기준 등 지정.</summary>
    public static Sprite WhiteSprite(string path, Vector2 pivot)
    {
        if (!File.Exists(path))
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 4;
        imp.filterMode = FilterMode.Point;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
