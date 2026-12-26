using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 연출 3단계 컷인 (GDD 17장): 화면이 어두워지고 위아래 검은 띠, 유닛 그림 확대 실루엣 + 큰 글자.
    /// 보스 기믹 · 보스 각성에 쓴다. 오브젝트는 빌드 스크립트(4. 전투 씬 만들기)가 만들어 두고 꺼 둔다.
    /// 저절로 넘어가고, 아무 키나 클릭하면 건너뛴다. 보스 기믹은 수동 모드에서 조금 더 오래 머문다 (12-24). 연출 '끄기'면 나오지 않는다.
    /// </summary>
    public class CutInView : MonoBehaviour
    {
        public Image dim;
        public RectTransform topBar;
        public RectTransform bottomBar;
        [Tooltip("실루엣 (검은색)")]
        public Image silhouette;
        [Tooltip("실루엣 뒤 색 테두리")]
        public Image glow;
        public Text title;
        public Text subtitle;

        /// <summary>보스 기믹 장면이 머무는 시간 (수동 모드, 초). 대사를 읽을 만큼 두고 저절로 넘어간다.</summary>
        public const float GimmickHoldSeconds = 1.8f;

        public float inSeconds = 0.25f;
        public float holdSeconds = 0.9f;
        public float outSeconds = 0.25f;
        public float barHeight = 150f;
        public float dimAlpha = 0.6f;
        [Tooltip("실루엣이 옆에서 미끄러져 들어오는 거리")]
        public float slideDistance = 500f;

        private Vector2 silHome, glowHome;
        private bool cached;

        private void Cache()
        {
            if (cached) return;
            cached = true;
            if (silhouette != null) silHome = silhouette.rectTransform.anchoredPosition;
            if (glow != null) glowHome = glow.rectTransform.anchoredPosition;
        }

        /// <param name="sprite">유닛 그림 (null이면 글자만)</param>
        /// <param name="fromLeft">왼쪽(아군 쪽)에서 들어오나</param>
        /// <param name="hold">머무는 시간 (초). 0이면 holdSeconds</param>
        public IEnumerator Play(Sprite sprite, bool fromLeft, string titleText, string subText, Color accent, float speed, float hold = 0f)
        {
            if (BattleFx.Current == BattleFx.Level.Off) yield break;
            Cache();
            float k = (BattleFx.Current == BattleFx.Level.Fast ? 0.5f : 1f) / Mathf.Max(0.1f, speed);
            float tin = inSeconds * k, thold = (hold > 0f ? hold : holdSeconds) * k, tout = outSeconds * k;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            bool hasSprite = sprite != null;
            foreach (var img in new[] { silhouette, glow })
            {
                if (img == null) continue;
                img.gameObject.SetActive(hasSprite);
                img.sprite = sprite;
                // 아군은 오른쪽을, 적은 왼쪽을 바라본다
                var s = img.rectTransform.localScale;
                s.x = Mathf.Abs(s.x) * (fromLeft ? 1f : -1f);
                img.rectTransform.localScale = s;
            }
            if (glow != null) { var g = accent; g.a = 0.9f; glow.color = g; }
            if (title != null) { title.text = titleText; title.color = accent; }
            if (subtitle != null) subtitle.text = subText;
            float side = fromLeft ? -1f : 1f;
            Vector2 silPos = new Vector2(silHome.x * (fromLeft ? 1f : -1f), silHome.y);
            Vector2 glowPos = new Vector2(glowHome.x * (fromLeft ? 1f : -1f), glowHome.y);

            // 들어옴
            float t = 0f;
            while (t < tin)
            {
                t += Time.unscaledDeltaTime;
                Set(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / tin)), side, silPos, glowPos);
                yield return null;
            }
            Set(1f, side, silPos, glowPos);

            // 머무름 (아무 키나 클릭하면 건너뜀)
            yield return null;
            t = 0f;
            while (t < thold && !SkipPressed())
            {
                t += Time.unscaledDeltaTime;
                // 실루엣이 아주 천천히 밀려 들어옴
                if (silhouette != null) silhouette.rectTransform.anchoredPosition = silPos + new Vector2(-side * 30f * Mathf.Clamp01(t / Mathf.Max(0.01f, thold)), 0f);
                yield return null;
            }

            // 나감
            t = 0f;
            while (t < tout)
            {
                t += Time.unscaledDeltaTime;
                Set(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / tout)), side, silPos, glowPos);
                yield return null;
            }
            Set(0f, side, silPos, glowPos);
            gameObject.SetActive(false);
        }

        private void Set(float a, float side, Vector2 silPos, Vector2 glowPos)
        {
            if (dim != null) { var c = dim.color; c.a = dimAlpha * a; dim.color = c; }
            if (topBar != null) topBar.sizeDelta = new Vector2(topBar.sizeDelta.x, barHeight * a);
            if (bottomBar != null) bottomBar.sizeDelta = new Vector2(bottomBar.sizeDelta.x, barHeight * a);
            Vector2 slide = new Vector2(side * slideDistance * (1f - a), 0f);
            if (silhouette != null)
            {
                silhouette.rectTransform.anchoredPosition = silPos + slide;
                var c = silhouette.color; c.a = a; silhouette.color = c;
            }
            if (glow != null)
            {
                glow.rectTransform.anchoredPosition = glowPos + slide;
                var c = glow.color; c.a = 0.9f * a; glow.color = c;
            }
            if (title != null)
            {
                var c = title.color; c.a = a; title.color = c;
                title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, a);
            }
            if (subtitle != null) { var c = subtitle.color; c.a = a; subtitle.color = c; }
        }

        private static bool SkipPressed()
        {
            var kb = Keyboard.current;
            var ms = Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame);
        }
    }
}
