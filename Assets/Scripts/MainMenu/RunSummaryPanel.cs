using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 지난 한 판 요약 창 (12-21): PR이 끝나고 메인 화면으로 돌아오면 한 번 뜬다.
    ///   결과 (완료 / 전멸) · 몇 번째 전투까지 · 얻은 공적 · 병법서 · 새로 해금한 유닛 · 회유한 유닛.
    ///   [확인] · 스페이스 · 엔터로 닫으면 해금 알림 창으로 이어진다. 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class RunSummaryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text resultText;
        public Text bodyText;
        public Button okButton;
        [Header("등장 연출 (12-22): 메인 화면이 먼저 보이고 delay 뒤에 창이 튀어나온다. 그동안 뒤는 투명하게 막힌다")]
        public Image dim;
        public RectTransform window;
        public CanvasGroup windowGroup;
        public float delay = 0.5f;
        public float popSeconds = 0.25f;
        [Range(0f, 1f)] public float dimAlpha = 0.7f;

        private System.Action closed;
        private int shownFrame;
        private bool ready;

        public void Show(RunSummary s, System.Action done)
        {
            closed = done;
            if (s == null) { Finish(); return; }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            shownFrame = Time.frameCount;
            ready = false;
            StopAllCoroutines();
            StartCoroutine(Appear());
            if (titleText != null) titleText.text = "지난 출정 결과";
            if (resultText != null)
                resultText.text = s.cleared
                    ? $"<color=#ffd27a>{s.storyName} 완료!</color>  전투 {s.totalBattles}번을 모두 돌파"
                    : $"{s.storyName}  <color=#ff8a7a>전멸</color>  전투 {s.battleReached} / {s.totalBattles}에서 쓰러짐";
            if (bodyText != null) bodyText.text = Body(s);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private System.Collections.IEnumerator Appear()
        {
            SetLook(0f);
            yield return new WaitForSeconds(delay);
            for (float t = 0f; t < popSeconds; t += Time.deltaTime)
            {
                SetLook(t / popSeconds);
                yield return null;
            }
            SetLook(1f);
            ready = true;
            shownFrame = Time.frameCount;
            if (okButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(okButton.gameObject);
        }

        /// <summary>0 = 안 보임 (뒤는 막힘) · 1 = 다 보임. 창은 살짝 커지며 나타난다.</summary>
        private void SetLook(float k)
        {
            if (dim != null) { var c = dim.color; c.a = dimAlpha * k; dim.color = c; }
            if (windowGroup != null) { windowGroup.alpha = k; windowGroup.interactable = k >= 1f; }
            if (window != null)
            {
                float e = 1f - (1f - k) * (1f - k); // 감속
                float sc = Mathf.Lerp(0.85f, 1f, e);
                window.localScale = new Vector3(sc, sc, 1f);
            }
        }

        private static string Body(RunSummary s)
        {
            var sb = new System.Text.StringBuilder();
            if (s.startStage.Length > 0) sb.Append($"<color=#9fa3b0>시작한 구간</color>   {s.startStage} <color=#777777>(장수 클리어는 아님)</color>\n");
            sb.Append($"<color=#9fa3b0>이긴 전투</color>   {s.battlesWon}번\n");
            sb.Append($"<color=#9fa3b0>얻은 공적</color>   <color=#9fd0ff>+{s.merit}</color>\n");
            sb.Append("<color=#9fa3b0>병법서</color>   ");
            sb.Append(s.books.Count > 0 ? string.Join(" · ", s.books) : "<color=#777777>없음</color>");
            sb.Append("\n<color=#9fa3b0>새로 해금</color>   ");
            sb.Append(s.newUnits.Count > 0 ? $"<color=#7dff8a>{string.Join(", ", s.newUnits)}</color>" : "<color=#777777>없음</color>");
            if (s.recruited.Count > 0) sb.Append($"\n<color=#9fa3b0>회유한 유닛</color>   {string.Join(", ", s.recruited)}");
            return sb.ToString();
        }

        public void OnClickOk()
        {
            if (!ready || Time.frameCount <= shownFrame) return;
            Finish();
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
            // 버튼이 선택되어 있지 않아도 스페이스 · 엔터로 닫는다 (선택돼 있으면 버튼이 처리)
            var kb = Keyboard.current;
            bool selected = EventSystem.current != null && okButton != null && EventSystem.current.currentSelectedGameObject == okButton.gameObject;
            if (kb != null && !selected && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) OnClickOk();
        }
    }
}
