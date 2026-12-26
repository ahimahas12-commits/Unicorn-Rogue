using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 천하 지도의 땅 그림. 5번 메뉴(URCampaignMapSceneBuilder)가 부른다.
///   · 원본 (Assets/Art/Map): Map_Base (바다 + 회색 땅), Map_Shade (땅 명암), Map_RegionIndex (칸마다 어느 땅인지), Map_Rivers, Map_Castle
///   · 만드는 것 (Assets/Art/Map/Generated): 땅마다 Land_N (땅 덩어리, 게임에서 주인 색을 입힘) · Select_N (테두리용), 그리고 Borders (땅 사이 경계선)
/// N = RegionNames의 순서. 주인은 게임 중에 바뀌므로 (12-26) 그림은 주인과 상관없이 땅마다 만든다.
/// </summary>
public static class URCampaignMapArt
{
    public const string Dir = "Assets/Art/Map";
    private const string GenDir = Dir + "/Generated";

    /// <summary>땅 이름 (12-25, 사용자: 주 이름과 섞지 않고 거점 이름으로 통일). 순서 = Map_RegionIndex 그림의 값 (첫 땅 10, 다음 20 …).</summary>
    public static readonly string[] RegionNames =
    {
        "북평", "진양", "업", "북해", "하비", "허창", "낙양", "장안", "무위", "한중",
        "신야", "성도", "강주", "건녕", "강하", "장사", "건업", "회계", "시상", "교지",
    };

    public class Result
    {
        public int width, height;
        public Sprite baseMap, rivers, borders, castle;
        /// <summary>땅마다 (RegionNames 순서)</summary>
        public Sprite[] lands, selects;
        /// <summary>땅마다 가운데 (0~1, 왼쪽 위 기준)</summary>
        public Vector2[] centers;
        /// <summary>칸마다 땅 번호, 없으면 -1 (그림 아래 줄부터)</summary>
        public int[] regionAt;
    }

    public static Result Build()
    {
        foreach (var f in new[] { "Map_Base", "Map_Shade", "Map_RegionIndex", "Map_Rivers", "Map_Castle" })
            if (!File.Exists($"{Dir}/{f}.png"))
            {
                Debug.LogError($"[URCampaignMapArt] 지도 원본 그림이 없습니다: {Dir}/{f}.png");
                return null;
            }

        var r = new Result();
        var index = Read("Map_RegionIndex", out r.width, out r.height);
        var shade = Read("Map_Shade", out int sw, out int sh);
        if (sw != r.width || sh != r.height)
        {
            Debug.LogError("[URCampaignMapArt] Map_Shade와 Map_RegionIndex의 크기가 다릅니다.");
            return null;
        }
        r.regionAt = new int[index.Length];
        for (int i = 0; i < index.Length; i++) r.regionAt[i] = index[i].r / 10 - 1;

        r.centers = Centers(r.regionAt, r.width, r.height);

        URBuildUtil.EnsureFolder(GenDir);
        r.baseMap = Import($"{Dir}/Map_Base.png", false);
        r.rivers = Import($"{Dir}/Map_Rivers.png", false);
        r.castle = Import($"{Dir}/Map_Castle.png", false);
        r.borders = Save("Borders", BorderPixels(r.regionAt, r.width, r.height), r.width, r.height, false);
        r.lands = new Sprite[RegionNames.Length];
        r.selects = new Sprite[RegionNames.Length];
        for (int k = 0; k < RegionNames.Length; k++)
        {
            r.lands[k] = Save("Land_" + k, LandPixels(r.regionAt, shade, k), r.width, r.height, true);
            r.selects[k] = Save("Select_" + k, SelectPixels(r.regionAt, r.width, r.height, k), r.width, r.height, false);
        }
        return r;
    }

    // ── 그림 계산 (모두 그림 아래 줄부터) ──

    public static Vector2[] Centers(int[] regionAt, int w, int h)
    {
        var sum = new Vector2[RegionNames.Length];
        var n = new int[RegionNames.Length];
        for (int i = 0; i < regionAt.Length; i++)
        {
            int k = regionAt[i];
            if (k < 0) continue;
            sum[k] += new Vector2(i % w + 0.5f, i / w + 0.5f);
            n[k]++;
        }
        for (int k = 0; k < sum.Length; k++)
            if (n[k] > 0) sum[k] = new Vector2(sum[k].x / n[k] / w, 1f - sum[k].y / n[k] / h);
        return sum;
    }

    /// <summary>땅 하나만 (회색 명암, 주인 색은 Image.color로 입힌다).</summary>
    public static Color32[] LandPixels(int[] regionAt, Color32[] shade, int land)
    {
        var px = new Color32[regionAt.Length];
        for (int i = 0; i < px.Length; i++)
            if (regionAt[i] == land) px[i] = new Color32(shade[i].r, shade[i].r, shade[i].r, 255);
        return px;
    }

    /// <summary>땅 전체 가장자리 (바다 · 바깥 땅과 만나는 곳)에서 바깥쪽으로 더 칠하는 칸 수. 안쪽 1칸과 합쳐 땅 사이 경계 (2칸)와 같은 굵기 (12-25, 사용자)</summary>
    private const int OuterEdge = 1;

    /// <summary>땅이 바뀌는 곳과 땅 전체 가장자리의 어두운 선. 바다 = -1.</summary>
    public static Color32[] BorderPixels(int[] regionAt, int w, int h)
    {
        var px = new Color32[regionAt.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int k = regionAt[y * w + x];
            bool on = k < 0 ? Touches(regionAt, w, h, x, y, OuterEdge, v => v >= 0) : Touches(regionAt, w, h, x, y, 1, v => v != k);
            if (on) px[y * w + x] = new Color32(38, 30, 28, 255);
        }
        return px;
    }

    /// <summary>땅 하나의 둘레 테두리 (안 1칸 + 밖 2칸, 흰색).</summary>
    public static Color32[] SelectPixels(int[] regionAt, int w, int h, int land)
    {
        var px = new Color32[regionAt.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            bool mine = regionAt[y * w + x] == land;
            bool on = mine ? Touches(regionAt, w, h, x, y, 1, v => v != land) : Touches(regionAt, w, h, x, y, 2, v => v == land);
            if (on) px[y * w + x] = new Color32(255, 255, 255, 255);
        }
        return px;
    }

    /// <summary>(x, y)에서 가로 · 세로 합쳐 range칸 안에 조건에 맞는 칸이 있는가.</summary>
    private static bool Touches(int[] at, int w, int h, int x, int y, int range, Func<int, bool> match)
    {
        for (int dy = -range; dy <= range; dy++)
        for (int dx = -range; dx <= range; dx++)
        {
            if (Mathf.Abs(dx) + Mathf.Abs(dy) > range) continue;
            int nx = x + dx, ny = y + dy;
            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
            if (match(at[ny * w + nx])) return true;
        }
        return false;
    }

    // ── 파일 ──

    private static Color32[] Read(string name, out int w, out int h)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes($"{Dir}/{name}.png"));
        w = tex.width;
        h = tex.height;
        var px = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);
        return px;
    }

    private static Sprite Save(string name, Color32[] px, int w, int h, bool readable)
    {
        string path = $"{GenDir}/{name}.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        return Import(path, readable);
    }

    /// <summary>도트 그림 스프라이트로 가져오기. readable = 모양대로 클릭되게 할 그림.</summary>
    public static Sprite Import(string path, bool readable)
    {
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = 100f;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.isReadable = readable;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
