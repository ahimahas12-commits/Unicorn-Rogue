using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 전황 일지 창 (GDD 12.3, 12-25: 다키스트 던전의 일지를 참고). 턴이 지나면 (출진하고 돌아오거나, 쉬거나, 빈 땅을 얻으면) 매번 뜬다.
    ///   왼쪽: 턴 숫자가 슬롯머신처럼 돌다가 새 턴에 멈추고, 그 아래 소식 칸 (최대 5개: 위험 빨강 · 기회 노랑 · 소식 회색, 할 일이 있으면 [가기])이
    ///         위에서부터 하나씩 나타난다. 소식이 없으면 "별다른 소식이 없다" 한 칸
    ///   오른쪽: 천하 통일까지의 목표 · 방금 싸운 땅 (얻었으면 다음 목표) · [확인]
    /// 연출 중 클릭 · 스페이스 · 엔터 · Esc = 바로 끝 장면으로.
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만들고, 여기서는 글 · 색 · 보이기만 바꾼다.
    /// </summary>
    public class NewsPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 왼쪽")]
        [Tooltip("턴 숫자가 도는 창 (넘친 숫자는 가려짐)")]
        public RectTransform turnViewport;
        [Tooltip("지금 보이는 숫자")]
        public Text turnTextA;
        [Tooltip("아래에서 올라오는 다음 숫자")]
        public Text turnTextB;

        [Tooltip("소식 칸 (최대 5개, 남는 칸은 숨김)")]
        public GameObject[] rows;
        [Tooltip("칸 왼쪽 색 띠")]
        public Image[] markers;
        public UIFrameAnimator[] anims;
        public Text[] titleTexts;
        public Text[] detailTexts;
        public Button[] goButtons;
        [Tooltip("소식이 없을 때의 칸")]
        public GameObject emptyRow;
        [Tooltip("유닛이 없는 소식 (연구)의 그림: 책사")]
        public Sprite[] researchFrames;
        public float researchFrameRate = 6f;

        [Header("빌드 스크립트가 연결 — 오른쪽")]
        [Tooltip("천하 통일까지의 목표 줄 (남는 줄은 숨김)")]
        public GameObject[] goalRows;
        [Tooltip("끝낸 목표의 표시")]
        public Image[] goalChecks;
        public Text[] goalTexts;
        public GameObject regionBox;
        public Text regionTitleText, regionLevelText;
        [Tooltip("'수비'")]
        public Text regionLabel;
        [Tooltip("남은 수비 칸 (그 땅의 수비보다 많은 칸은 숨김)")]
        public Image[] regionPips;
        public Text regionNoteText;
        [Tooltip("그 땅의 장수 (싸울 차례가 아니면 그림자, 없으면 비어 있음)")]
        public UIFrameAnimator bossAnim;
        public Button closeButton;

        [Header("색")]
        public Color dangerColor = new Color(1f, 0.42f, 0.37f);
        public Color chanceColor = new Color(1f, 0.85f, 0.3f);
        public Color infoColor = new Color(0.6f, 0.62f, 0.68f);
        public Color turnColor = new Color(1f, 0.85f, 0.4f);
        public Color goalDoneColor = new Color(0.5f, 0.78f, 0.55f), goalNowColor = Color.white, goalLaterColor = new Color(0.6f, 0.61f, 0.67f);
        public Color pipOnColor = new Color(0.86f, 0.35f, 0.27f), pipOffColor = new Color(0.25f, 0.26f, 0.32f);
        public Color bossShadowColor = new Color(0.04f, 0.04f, 0.06f);

        [Header("연출 시간 (초)")]
        [Tooltip("숫자가 도는 칸 수 (마지막 칸 = 새 턴)")]
        public int spinSteps = 9;
        public float spinFastStep = 0.05f;
        public float spinSlowStep = 0.22f;
        [Tooltip("소식 칸이 하나씩 나타나는 간격")]
        public float rowInterval = 0.45f;

        private List<NewsItem> items = new List<NewsItem>();
        private Action<NewsItem> onGo;
        private Action onClosed;
        private int turn;
        private bool finished;
        private int shownFrame, finishedFrame;
        private Coroutine play;

        /// <summary>
        /// 전황 일지를 띄운다. 턴 숫자는 지난 턴에서 지금 턴으로 돈다. news = 소식.
        /// go = [가기]를 누른 소식 (창은 닫힌 뒤 불린다). closed = [확인]으로 닫은 뒤.
        /// </summary>
        public void Open(CampaignProgress progress, List<NewsItem> news, Action<NewsItem> go, Action closed)
        {
            items = news ?? new List<NewsItem>();
            onGo = go;
            onClosed = closed;
            turn = progress.turn;
            int prevTurn = Mathf.Max(1, turn - 1);
            finished = false;

            SetTurnText(turnTextA, prevTurn);
            turnTextA.color = Color.white;
            turnTextA.rectTransform.anchoredPosition = Vector2.zero;
            turnTextB.text = "";
            foreach (var r in rows) r.SetActive(false);
            emptyRow.SetActive(false);
            closeButton.gameObject.SetActive(false);

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            BindGoals(progress);
            BindRegion(progress);
            shownFrame = Time.frameCount;
            play = StartCoroutine(Play(prevTurn));
        }

        private void BindGoals(CampaignProgress p)
        {
            var goals = p.Goals();
            for (int i = 0; i < goalRows.Length; i++)
            {
                goalRows[i].SetActive(i < goals.Count);
                if (i >= goals.Count) continue;
                goalTexts[i].text = goals[i].text;
                goalTexts[i].color = goals[i].done ? goalDoneColor : goals[i].current ? goalNowColor : goalLaterColor;
                goalChecks[i].enabled = goals[i].done;
            }
        }

        /// <summary>방금 싸운 땅 (얻었으면 다음 목표): 이름 · 적 레벨 · 남은 수비 · 장수.</summary>
        private void BindRegion(CampaignProgress p)
        {
            int t = p.FocusLand();
            regionBox.SetActive(t != CampaignProgress.NoLand);
            if (t == CampaignProgress.NoLand) return;
            bool home = t == p.HomeLand, bossNext = p.BossNext(t), capital = p.IsCapital(t);
            string name = home ? $"{p.LandName(t)} 산적" : $"{p.LandName(t)} ({p.OwnerFaction(t).factionName})";
            regionTitleText.text = (t == p.lastLand ? "지금 " : "다음 목표: ") + name;
            regionLevelText.text = $"적 레벨 {p.EnemyLevel(t, p.NextRoute(t, 0))}";
            var unit = p.BossUnit(t);
            string boss = home ? "두목" : unit != null ? unit.unitName : "";
            regionLabel.text = capital ? "" : "수비";
            for (int i = 0; i < regionPips.Length; i++)
            {
                regionPips[i].gameObject.SetActive(!capital && i < p.MaxDefense(t));
                regionPips[i].color = i < p.Defense(t) ? pipOnColor : pipOffColor;
            }
            regionNoteText.text = bossNext ? $"{Korean.With(boss, "이", "가")} 기다리고 있다"
                : unit != null ? $"수비가 0이 되면 {Korean.With(boss, "이", "가")} 나온다" : "수비가 0이 되면 우리 땅이 된다";
            regionNoteText.color = bossNext ? dangerColor : goalLaterColor;
            bossAnim.SetFrames(unit != null ? unit.idleFrames : null, unit != null ? unit.frameRate : 10f);
            bossAnim.SetPlaying(bossNext);
            bossAnim.target.color = bossNext || !home ? Color.white : bossShadowColor;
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

            // ② 소식: 위에서부터 하나씩
            if (items.Count == 0)
            {
                emptyRow.SetActive(true);
                yield return Pop((RectTransform)emptyRow.transform, 0.18f);
            }
            for (int i = 0; i < rows.Length && i < items.Count; i++)
            {
                ShowRow(i, false);
                StartCoroutine(Pop((RectTransform)rows[i].transform, 0.18f));
                yield return new WaitForSeconds(rowInterval);
            }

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
            for (int i = 0; i < rows.Length; i++)
            {
                if (i < items.Count) { ShowRow(i, true); rows[i].transform.localScale = Vector3.one; }
                else rows[i].SetActive(false);
            }
            emptyRow.SetActive(items.Count == 0);
            emptyRow.transform.localScale = Vector3.one;
            closeButton.gameObject.SetActive(true);
        }

        private void ShowRow(int i, bool withButton)
        {
            var n = items[i];
            rows[i].SetActive(true);
            var col = n.kind == NewsKind.Danger ? dangerColor : n.kind == NewsKind.Chance ? chanceColor : infoColor;
            markers[i].color = col;
            titleTexts[i].text = n.title;
            titleTexts[i].color = n.kind == NewsKind.Info ? Color.white : col;
            detailTexts[i].text = n.detail;
            anims[i].SetFrames(n.unit != null ? n.unit.idleFrames : researchFrames, n.unit != null ? n.unit.frameRate : researchFrameRate);
            anims[i].SetPlaying(false);
            // [가기]는 연출이 끝난 뒤에만 (연출 중 누르는 키가 버튼을 누르지 않게)
            goButtons[i].gameObject.SetActive(withButton && n.action != NewsAction.None);
        }

        public void OnClickClose()
        {
            if (!finished) { Finish(); return; }          // 연출 중 Esc = 건너뛰기
            if (Time.frameCount == finishedFrame) return;  // 건너뛴 그 키로 바로 닫히지 않게
            gameObject.SetActive(false);
            onClosed?.Invoke();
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
