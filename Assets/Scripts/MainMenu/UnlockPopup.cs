using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 메인 화면 해금 알림 창 (GDD 21장): 새 유닛 · 새 장수 ("OO를 해금하였습니다" + 그림 + 빛), 새 기능 (문장만, 12-23)을 하나씩.
    /// [확인] · 스페이스 · 엔터 → 다음 알림. 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class UnlockPopup : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public UIFrameAnimator anim;
        [Tooltip("그림 뒤에서 도는 빛")]
        public RectTransform glow;
        public Image glowImage;
        public Text messageText;
        public Text countText;
        public Button okButton;

        [Header("빛")]
        public float glowSpinSpeed = 30f;
        public Color glowColor = new Color(1f, 0.85f, 0.35f, 0.55f);

        private readonly Queue<UnlockNotice> queue = new Queue<UnlockNotice>();
        private System.Func<string, UnitData> findUnit;
        private int total;
        private int shownFrame;
        private System.Action closed;

        /// <summary>알림을 하나씩 보여준다. 다 보면 창을 닫고 done.</summary>
        public void Show(List<UnlockNotice> notices, System.Func<string, UnitData> find, System.Action done)
        {
            queue.Clear();
            findUnit = find;
            foreach (var n in notices)
                if (n != null && (string.IsNullOrEmpty(n.unit) || find(n.unit) != null)) queue.Enqueue(n);
            total = queue.Count;
            closed = done;
            if (queue.Count == 0) { Finish(); return; }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ShowNext();
        }

        public void OnClickOk()
        {
            if (Time.frameCount <= shownFrame) return;
            ShowNext();
        }

        private void ShowNext()
        {
            if (queue.Count == 0) { Finish(); return; }
            var n = queue.Dequeue();
            var u = string.IsNullOrEmpty(n.unit) ? null : findUnit(n.unit);
            shownFrame = Time.frameCount;
            if (anim != null) { anim.SetFrames(u != null ? u.idleFrames : null, u != null ? u.frameRate : 10f); anim.SetPlaying(true); }
            if (titleText != null) titleText.text = n.title;
            if (messageText != null) messageText.text = u == null ? n.message : $"<color=#ffd27a>{u.unitName}</color>{Josa(u.unitName, "을", "를")} 해금하였습니다";
            if (countText != null) countText.text = total > 1 ? $"{total - queue.Count} / {total}" : "";
            if (okButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(okButton.gameObject);
        }

        private void Finish()
        {
            gameObject.SetActive(false);
            var c = closed;
            closed = null;
            c?.Invoke();
        }

        private void Update()
        {
            if (glow != null) glow.Rotate(0f, 0f, -glowSpinSpeed * Time.unscaledDeltaTime);
            if (glowImage != null)
            {
                var c = glowColor;
                c.a *= 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f);
                glowImage.color = c;
            }
            // 버튼이 선택되어 있지 않아도 스페이스 · 엔터로 넘긴다 (선택돼 있으면 버튼이 처리)
            var kb = Keyboard.current;
            bool selected = EventSystem.current != null && okButton != null && EventSystem.current.currentSelectedGameObject == okButton.gameObject;
            if (kb != null && !selected && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) OnClickOk();
        }

        /// <summary>받침이 있으면 a (이 · 을), 없으면 b (가 · 를).</summary>
        private static string Josa(string word, string a, string b)
        {
            if (string.IsNullOrEmpty(word)) return b;
            char c = word[word.Length - 1];
            if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28 != 0 ? a : b;
            return b;
        }
    }
}
