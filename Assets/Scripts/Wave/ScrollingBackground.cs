using UnityEngine;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 오른쪽 → 왼쪽으로 흐르는 배경 (부대가 걷는 것처럼 보이게).
    /// 같은 그림 2장을 나란히 두고, 왼쪽으로 완전히 빠진 장을 오른쪽 끝으로 옮긴다.
    /// </summary>
    public class ScrollingBackground : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public SpriteRenderer[] tiles = new SpriteRenderer[2];

        [Tooltip("초당 흐르는 거리 (월드 단위)")]
        public float speed = 3f;
        public bool scrolling;

        private float width;

        private void Start() => Layout();

        public void SetSprite(Sprite sprite)
        {
            if (sprite == null) return;
            foreach (var t in tiles) if (t != null) t.sprite = sprite;
            Layout();
        }

        private void Layout()
        {
            if (tiles == null || tiles.Length == 0 || tiles[0] == null || tiles[0].sprite == null) { width = 0f; return; }
            width = tiles[0].sprite.bounds.size.x * tiles[0].transform.lossyScale.x;
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] != null) tiles[i].transform.localPosition = new Vector3(i * width, 0f, 0f);
        }

        private void Update()
        {
            if (!scrolling || width <= 0f) return;
            float total = width * tiles.Length;
            foreach (var t in tiles)
            {
                if (t == null) continue;
                var p = t.transform.localPosition;
                p.x -= speed * Time.deltaTime;
                if (p.x <= -width) p.x += total;
                t.transform.localPosition = p;
            }
        }
    }
}
