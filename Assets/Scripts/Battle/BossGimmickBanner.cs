using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 보스 기믹 예고 띠 (GDD 14.5): 화면 오른쪽 위에 기믹 이름 + 막는 방법.
    /// 예고하면 오른쪽에서 밀려 들어와 붉게 깜빡이고, 취소되면 깨지듯 커지며 사라지고, 발동하면 그냥 사라진다.
    /// </summary>
    public class BossGimmickBanner : MonoBehaviour
    {
        public RectTransform panel;
        public Image background;
        public Text title;
        public Text hint;
        public Color pulseA = new Color(0.45f, 0.08f, 0.12f, 0.92f);
        public Color pulseB = new Color(0.75f, 0.15f, 0.2f, 0.95f);
        public float slideDistance = 600f;

        private enum Mode { Hidden, In, Shown, Break, Out }
        private Mode mode = Mode.Hidden;
        private float t;
        private Vector2 home;
        private bool cached;

        private void Cache()
        {
            if (cached || panel == null) return;
            home = panel.anchoredPosition;
            cached = true;
        }

        public void Show(string name, string cancelHint)
        {
            Cache();
            if (title != null) title.text = "◆ " + name;
            if (hint != null) hint.text = cancelHint;
            gameObject.SetActive(true);
            mode = Mode.In;
            t = 0f;
            Apply(0f, 1f, 1f);
        }

        /// <summary>취소: 깨지듯 커지며 사라짐</summary>
        public void Break() { if (mode == Mode.Hidden) return; mode = Mode.Break; t = 0f; }

        /// <summary>발동 · 끝: 오른쪽으로 빠짐</summary>
        public void Hide(bool instant = false)
        {
            if (instant || mode == Mode.Hidden) { mode = Mode.Hidden; if (cached) Apply(1f, 1f, 1f); gameObject.SetActive(false); return; }
            mode = Mode.Out;
            t = 0f;
        }

        private void Update()
        {
            if (panel == null) return;
            float dt = Time.unscaledDeltaTime;
            t += dt;
            switch (mode)
            {
                case Mode.In:
                {
                    float k = Mathf.Clamp01(t / 0.3f);
                    Apply(1f - (1f - k) * (1f - k), 1f, 1f);
                    if (k >= 1f) { mode = Mode.Shown; t = 0f; }
                    break;
                }
                case Mode.Shown:
                    if (background != null) background.color = Color.Lerp(pulseA, pulseB, 0.5f + 0.5f * Mathf.Sin(t * 5f));
                    break;
                case Mode.Break:
                {
                    float k = Mathf.Clamp01(t / 0.45f);
                    Apply(1f, 1f + 0.35f * k, 1f - k);
                    if (k >= 1f) Hide(true);
                    break;
                }
                case Mode.Out:
                {
                    float k = Mathf.Clamp01(t / 0.3f);
                    Apply(1f - k * k, 1f, 1f - k);
                    if (k >= 1f) Hide(true);
                    break;
                }
            }
        }

        /// <summary>in = 0 (화면 밖) ~ 1 (제자리), scale, alpha</summary>
        private void Apply(float into, float scale, float alpha)
        {
            Cache();
            panel.anchoredPosition = home + new Vector2((1f - into) * slideDistance, 0f);
            panel.localScale = new Vector3(scale, scale, 1f);
            var g = panel.GetComponent<CanvasGroup>();
            if (g != null) g.alpha = alpha;
        }
    }
}
