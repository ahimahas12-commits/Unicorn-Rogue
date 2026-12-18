using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 정세 보고 창 (18.6, 12-18 연출). 웨이브를 끝내고 지도로 돌아오면 (승리 · 퇴각 · 전멸) 매 턴 뜬다.
    /// 차례대로 보여준다:
    ///   ① 창이 뜨고 턴 숫자가 슬롯머신처럼 돌다가 새 턴 (N → N+1)에 멈춤
    ///   ② 세력 줄 (단계 · 점령도 · 위협도와 바뀐 양)이 하나씩
    ///   ③ 챙길 일 (최대 5줄: 위험 빨강 · 기회 노랑 · 알림 회색, 할 일이 있으면 [가기])이 하나씩
    ///   ④ [확인]
    /// 연출 중 클릭 · 스페이스 · 엔터 · Esc = 바로 끝 장면으로.
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만들고, 여기서는 글 · 색 · 보이기만 바꾼다.
    /// </summary>
    public class NewsPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("턴 숫자가 도는 창 (넘친 숫자는 가려짐)")]
        public RectTransform turnViewport;
        [Tooltip("지금 보이는 숫자")]
        public Text turnTextA;
        [Tooltip("아래에서 올라오는 다음 숫자")]
        public Text turnTextB;

        [Tooltip("세력 줄 (남는 줄은 숨김)")]
        public GameObject[] factionRows;
        public Text[] factionTexts;

        [Tooltip("챙길 일 줄 (최대 5개, 남는 줄은 숨김)")]
        public GameObject[] rows;
        [Tooltip("줄 왼쪽 색 띠")]
        public Image[] markers;
        public Text[] rowTexts;
        public Button[] goButtons;
        [Tooltip("챙길 일이 없을 때")]
        public Text emptyText;
        public Button closeButton;

        [Header("색")]
        public Color dangerColor = new Color(0.95f, 0.35f, 0.3f);
        public Color chanceColor = new Color(0.95f, 0.78f, 0.3f);
        public Color infoColor = new Color(0.6f, 0.62f, 0.68f);
        public Color turnColor = new Color(1f, 0.85f, 0.4f);

        [Header("연출 시간 (초)")]
        [Tooltip("숫자가 도는 칸 수 (마지막 칸 = 새 턴)")]
        public int spinSteps = 9;
        public float spinFastStep = 0.05f;
        public float spinSlowStep = 0.22f;
        public float rowInterval = 0.15f;

        private List<NewsItem> items = new List<NewsItem>();
        private List<string> factionLines = new List<string>();
        private Action<NewsItem> onGo;
        private int turn;
        private bool finished;
        private int shownFrame, finishedFrame;
        private Coroutine play;

        /// <summary>
        /// 정세 보고를 띄운다. prevTurn → turn으로 숫자가 돌고, factions = 세력 줄, news = 챙길 일.
        /// go = [가기]를 누른 줄 (창은 닫힌 뒤 불린다).
        /// </summary>
        public void Open(int prevTurn, int newTurn, List<string> factions, List<NewsItem> news, Action<NewsItem> go)
        {
            items = news ?? new List<NewsItem>();
            factionLines = factions ?? new List<string>();
            onGo = go;
            turn = newTurn;
            finished = false;

            SetTurnText(turnTextA, prevTurn);
            turnTextA.color = Color.white;
            turnTextA.rectTransform.anchoredPosition = Vector2.zero;
            turnTextB.text = "";
            foreach (var r in factionRows) r.SetActive(false);
            foreach (var r in rows) r.SetActive(false);
            emptyText.gameObject.SetActive(false);
            closeButton.gameObject.SetActive(false);

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            shownFrame = Time.frameCount;
            play = StartCoroutine(Play(prevTurn));
        }

        private void Update()
        {
            if (finished || Time.frameCount <= shownFrame) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool skip = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
                         || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                        || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (skip) Finish();
        }

        private IEnumerator Play(int prevTurn)
        {
            yield return new WaitForSeconds(0.35f);

            // ① 슬롯머신: 빠르게 돌다가 점점 느려지며 새 턴에 멈춘다
            int steps = Mathf.Max(1, spinSteps);
            int shown = prevTurn;
            for (int s = 0; s < steps; s++)
            {
                bool last = s == steps - 1;
                int next = last ? turn : RandomOther(shown);
                float k = steps > 1 ? (float)s / (steps - 1) : 1f;
                float dur = Mathf.Lerp(spinFastStep, spinSlowStep, k * k);
                yield return Roll(next, dur);
                shown = next;
            }
            turnTextA.color = turnColor;
            yield return Pop(turnTextA.rectTransform, 0.3f);
            yield return new WaitForSeconds(0.25f);

            // ② 세력 줄
            for (int i = 0; i < factionRows.Length && i < factionLines.Count; i++)
            {
                ShowFaction(i);
                yield return new WaitForSeconds(rowInterval);
            }
            yield return new WaitForSeconds(0.2f);

            // ③ 챙길 일
            if (items.Count == 0) emptyText.gameObject.SetActive(true);
            for (int i = 0; i < rows.Length && i < items.Count; i++)
            {
                ShowRow(i, false);
                StartCoroutine(Pop((RectTransform)rows[i].transform, 0.18f));
                yield return new WaitForSeconds(rowInterval);
            }

            // ④ 끝
            play = null;
            Finish();
        }

        /// <summary>끝 장면: 모두 보이고 [가기] · [확인]을 켠다.</summary>
        private void Finish()
        {
            if (finished) return;
            if (play != null) { StopCoroutine(play); play = null; }
            StopAllCoroutines();
            finished = true;
            finishedFrame = Time.frameCount;

            SetTurnText(turnTextA, turn);
            turnTextA.color = turnColor;
            turnTextA.rectTransform.anchoredPosition = Vector2.zero;
            turnTextA.rectTransform.localScale = Vector3.one;
            turnTextB.text = "";
            for (int i = 0; i < factionRows.Length; i++)
            {
                if (i < factionLines.Count) ShowFaction(i);
                else factionRows[i].SetActive(false);
            }
            for (int i = 0; i < rows.Length; i++)
            {
                if (i < items.Count) { ShowRow(i, true); rows[i].transform.localScale = Vector3.one; }
                else rows[i].SetActive(false);
            }
            emptyText.gameObject.SetActive(items.Count == 0);
            closeButton.gameObject.SetActive(true);
        }

        private void ShowFaction(int i)
        {
            factionRows[i].SetActive(true);
            factionTexts[i].text = factionLines[i];
        }

        private void ShowRow(int i, bool withButton)
        {
            var n = items[i];
            rows[i].SetActive(true);
            var col = n.kind == NewsKind.Danger ? dangerColor : n.kind == NewsKind.Chance ? chanceColor : infoColor;
            markers[i].color = col;
            rowTexts[i].text = n.text;
            rowTexts[i].color = n.kind == NewsKind.Info ? infoColor : Color.white;
            // [가기]는 연출이 끝난 뒤에만 (연출 중 누르는 키가 버튼을 누르지 않게)
            goButtons[i].gameObject.SetActive(withButton && n.action != NewsAction.None);
        }

        public void OnClickClose()
        {
            if (!finished) { Finish(); return; }          // 연출 중 Esc = 건너뛰기
            if (Time.frameCount == finishedFrame) return;  // 건너뛴 그 키로 바로 닫히지 않게
            gameObject.SetActive(false);
        }

        public void OnClickGo(int i)
        {
            if (!finished || Time.frameCount == finishedFrame) return;
            if (i < 0 || i >= items.Count) return;
            var n = items[i];
            gameObject.SetActive(false);
            onGo?.Invoke(n);
        }

        // ── 슬롯머신 ──

        private static void SetTurnText(Text t, int value) => t.text = value.ToString();

        private int RandomOther(int not)
        {
            int v;
            do v = UnityEngine.Random.Range(1, 100); while (v == not || v == turn);
            return v;
        }

        /// <summary>다음 숫자가 아래에서 올라오고 지금 숫자는 위로 사라진다.</summary>
        private IEnumerator Roll(int next, float seconds)
        {
            float h = turnViewport.rect.height;
            SetTurnText(turnTextB, next);
            turnTextB.color = Color.white;
            var a = turnTextA.rectTransform;
            var b = turnTextB.rectTransform;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                a.anchoredPosition = new Vector2(0f, h * k);
                b.anchoredPosition = new Vector2(0f, -h + h * k);
                yield return null;
            }
            // 자리 바꿈: A가 다시 가운데에서 새 숫자를 보인다
            SetTurnText(turnTextA, next);
            a.anchoredPosition = Vector2.zero;
            b.anchoredPosition = new Vector2(0f, -h);
            turnTextB.text = "";
        }

        private static IEnumerator Pop(RectTransform rt, float seconds)
        {
            if (rt == null) yield break;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float s = k < 0.6f ? Mathf.Lerp(0.6f, 1.3f, k / 0.6f) : Mathf.Lerp(1.3f, 1f, (k - 0.6f) / 0.4f);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }
    }
}
