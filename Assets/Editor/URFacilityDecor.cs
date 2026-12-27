using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnicornRogue.Campaign;

/// <summary>
/// 시설 화면 (회복소 · 모병소 · 연구소) 양쪽 아래의 장식 가구와 마룻바닥 (12-27). URCampaignMapSceneBuilder (메뉴 5)가 부른다.
/// 시설을 늘리려면 Sets에 한 묶음을 더하고 그림을 Assets/Art/UI/Decor에 넣는다 (그림 1칸 = 화면 4).
/// </summary>
public static class URFacilityDecor
{
    private const string Dir = "Assets/Art/UI/Decor";
    private const float Pixel = 4f, FloorH = 92f, Edge = 4f;
    private static readonly Color Tint = new Color(0.86f, 0.86f, 0.86f); // 버튼과 카드보다 눈에 덜 띄게

    private class Item
    {
        public string file; // UR_Decor_{file}.png, 여러 장이면 UR_Decor_{file}_0.png …
        public bool left;
        public float x, bottom; // 왼쪽 끝 · 바닥에서 띄운 높이 (화면 크기)
        public int frames = 1;
        public float rate = 5f;
    }

    // 순서 = 그리는 순서 = 튀어나오는 순서. 시설 번호 (회복소 · 모병소 · 연구소)와 같은 순서
    private static readonly Item[][] Sets =
    {
        new[] // 회복소: 침대 · 의자 / 약탕기 · 약장
        {
            new Item { file = "Bed", left = true, x = 28, bottom = 24 },
            new Item { file = "Chair", left = true, x = 292, bottom = 24 },
            new Item { file = "Brazier", left = false, x = 882, bottom = 24, frames = 4, rate = 6 },
            new Item { file = "Cabinet", left = false, x = 1000, bottom = 24 },
        },
        new[] // 모병소: 창과 방패 / 깃발 · 북
        {
            new Item { file = "Rack", left = true, x = 24, bottom = 14 },
            new Item { file = "Banner", left = false, x = 1096, bottom = 14, frames = 4, rate = 5 },
            new Item { file = "Drum", left = false, x = 1024, bottom = 14 },
        },
        new[] // 연구소: 책장 · 죽간 / 탁자
        {
            new Item { file = "Shelf", left = true, x = 28, bottom = 24 },
            new Item { file = "Scrolls", left = true, x = 284, bottom = 24 },
            new Item { file = "Desk", left = false, x = 752, bottom = 24, frames = 2, rate = 4 },
        },
    };

    /// <summary>content 바탕 바로 위, 카드와 글 뒤에 놓는다.</summary>
    public static void Build(RectTransform content, int index)
    {
        if (index < 0 || index >= Sets.Length) return;
        var size = content.sizeDelta;
        // 아래쪽 밖에서 솟아오르므로 칸 밖은 잘라 낸다
        var root = new GameObject("Decor", typeof(RectTransform), typeof(RectMask2D), typeof(FacilityDecor));
        var rt = (RectTransform)root.transform;
        rt.SetParent(content, false);
        Place(rt, Edge, Edge, size.x - Edge * 2f, size.y - Edge * 2f, new Vector2(0f, 0f));

        Strip(rt, "Floor", 0, FloorH, size.x, new Color(0.205f, 0.19f, 0.215f));
        Strip(rt, "FloorEdge", FloorH - 4, 4, size.x, new Color(0.27f, 0.24f, 0.255f));
        Strip(rt, "FloorLine1", FloorH - 33, 3, size.x, new Color(0.185f, 0.172f, 0.197f));
        Strip(rt, "FloorLine2", FloorH - 63, 3, size.x, new Color(0.185f, 0.172f, 0.197f));

        var pieces = new List<FacilityDecor.Piece>();
        foreach (var item in Sets[index])
        {
            var frames = new List<Sprite>();
            for (int f = 0; f < item.frames; f++)
            {
                string path = $"{Dir}/UR_Decor_{item.file}{(item.frames > 1 ? "_" + f : "")}.png";
                if (File.Exists(path)) frames.Add(URCampaignMapArt.Import(path, false));
                else Debug.LogWarning("[URFacilityDecor] 장식 그림이 없습니다: " + path);
            }
            if (frames.Count == 0) continue;
            float w = frames[0].rect.width * Pixel, h = frames[0].rect.height * Pixel;
            var img = Picture(rt, item.file, item.x - Edge, item.bottom - Edge, w, h, Tint);
            img.sprite = frames[0];
            pieces.Add(new FacilityDecor.Piece
            {
                image = img, frames = frames.ToArray(), frameRate = item.rate, left = item.left, home = img.rectTransform.anchoredPosition
            });
        }
        root.GetComponent<FacilityDecor>().pieces = pieces.ToArray();
    }

    private static void Strip(RectTransform parent, string name, float bottom, float h, float w, Color color) =>
        Picture(parent, name, 0, bottom, w, h, color);

    /// <summary>누를 수 없는 그림 한 장. 기준점 = 맨 아래 가운데 (내려앉을 때 바닥에 붙은 채로 눌리게).</summary>
    private static Image Picture(RectTransform parent, string name, float x, float bottom, float w, float h, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Place(rt, x + w / 2f, bottom, w, h, new Vector2(0.5f, 0f));
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Place(RectTransform rt, float x, float bottom, float w, float h, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = pivot;
        rt.anchoredPosition = new Vector2(x, bottom);
        rt.sizeDelta = new Vector2(w, h);
    }
}
