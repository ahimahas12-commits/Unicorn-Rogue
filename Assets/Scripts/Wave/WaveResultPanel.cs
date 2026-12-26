using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 웨이브 결과 화면 (18.6, 12-18 연출). 천하 지도에서 온 웨이브가 끝나면 (승리 · 퇴각 · 전멸) 웨이브 씬 위에 뜬다.
    /// 차례대로 보여준다:
    ///   ① 제목 (승리 / 퇴각 / 전멸) → ② 유닛 카드가 하나씩 → ③ 경험치 게이지가 차오름
    ///      (꽉 차면 "Lv UP!" + 레벨 숫자 + 오른 능력치 · 새 기술 · 특성, 넘친 경험치는 다음 레벨로)
    ///   → ④ 보상 아이콘이 하나씩 (군자금은 숫자가 올라감) → ⑤ 결과 글 (수비 · 얻은 땅 · 상처) → ⑥ [지도로]
    /// 클릭 · 스페이스 · 엔터 = 바로 끝 장면으로.
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 4. 전투 씬 만들기)가 만들고, 여기서는 글 · 색 · 보이기만 바꾼다.
    /// </summary>
    public class WaveResultPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text subtitleText;

        [Tooltip("유닛 카드 (부대 칸 0~9 순서, 빈 칸은 숨김)")]
        public GameObject[] cards;
        public UIFrameAnimator[] portraits;
        public Text[] nameTexts;
        public Text[] levelTexts;
        public Text[] hpTexts;
        [Tooltip("경험치 막대 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform[] expFills;
        public Text[] expTexts;
        [Tooltip("레벨이 오를 때 번쩍이는 'Lv UP!'")]
        public Text[] levelUpTexts;
        [Tooltip("오른 능력치 (예: HP +3% · 공격 +2%)")]
        public Text[] gainTexts;
        [Tooltip("새 기술 · 패시브 · 특성")]
        public Text[] unlockTexts;

        [Tooltip("보상 아이콘 칸 (왼쪽부터)")]
        public GameObject[] rewardSlots;
        public Image[] rewardBgs;
        public Text[] rewardNames;
        public Text[] rewardCounts;
        public Text rewardEmptyText;

        public Text linesText;
        public Text footText;
        public Button mapButton;
        public Button mainMenuButton;

        [Header("색")]
        public Color winColor = new Color(1f, 0.85f, 0.4f);
        public Color retreatColor = new Color(0.75f, 0.8f, 0.9f);
        public Color lostColor = new Color(1f, 0.45f, 0.4f);
        public Color deadColor = new Color(1f, 0.4f, 0.35f);
        public Color normalColor = Color.white;
        public Color levelUpColor = new Color(1f, 0.85f, 0.3f);

        [Header("연출 시간 (초)")]
        public float cardInterval = 0.08f;
        [Tooltip("경험치 막대 한 칸(한 레벨)이 차는 시간")]
        public float expFillSeconds = 0.7f;
        public float levelUpPause = 0.35f;
        public float rewardInterval = 0.3f;

        private WaveReport report;
        private SquadState squad;
        private float[] hpBefore;
        private Coroutine play;
        private bool finished;
        private int shownFrame;

        /// <summary>
        /// 결과를 띄우고 연출을 시작한다. hpBefore = 결과 반영 (지도 회복) 전 부대 칸별 HP 비율 (0 = 쓰러짐).
        /// </summary>
        public void Show(WaveReport r, string waveName, int battleCount, SquadState squadState, float[] hpBeforeResult,
            UnityAction onMap, UnityAction onMainMenu)
        {
            report = r;
            squad = squadState;
            hpBefore = hpBeforeResult;
            finished = false;

            switch (r.outcome)
            {
                case WaveOutcome.Won: titleText.text = "승리"; titleText.color = winColor; break;
                case WaveOutcome.Retreat: titleText.text = "퇴각"; titleText.color = retreatColor; break;
                default: titleText.text = "전멸"; titleText.color = lostColor; break;
            }
            subtitleText.text = $"{waveName}  ·  전투 {r.battlesWon} / {battleCount} 승리";

            mapButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.RemoveAllListeners();
            if (onMap != null) mapButton.onClick.AddListener(onMap);
            if (onMainMenu != null) mainMenuButton.onClick.AddListener(onMainMenu);
            mapButton.gameObject.SetActive(false);
            mainMenuButton.gameObject.SetActive(false);

            // 처음엔 모두 숨김
            foreach (var c in cards) if (c != null) c.SetActive(false);
            foreach (var s in rewardSlots) if (s != null) s.SetActive(false);
            if (rewardEmptyText != null) rewardEmptyText.gameObject.SetActive(false);
            linesText.text = "";
            footText.text = "";
            subtitleText.gameObject.SetActive(false);

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            shownFrame = Time.frameCount;
            play = StartCoroutine(Play());
        }

        /// <summary>결과 반영 전 부대 칸별 HP 비율 (0 = 쓰러짐).</summary>
        public static float[] Snapshot(SquadState squad)
        {
            var hp = new float[SquadState.TotalSlots];
            for (int i = 0; i < hp.Length; i++)
                hp[i] = squad != null && !squad.IsEmpty(i) ? squad.slots[i].hpRatio : 0f;
            return hp;
        }

        /// <summary>연출 중 클릭 · 스페이스 · 엔터 · Esc = 건너뛰기 (끝 장면으로).</summary>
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

        // ─────────────────────────────────────────────────────
        // 연출
        // ─────────────────────────────────────────────────────

        private IEnumerator Play()
        {
            // ① 제목
            yield return Pop(titleText.rectTransform, 0.25f);
            subtitleText.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.25f);

            // ② 유닛 카드가 하나씩
            for (int i = 0; i < cards.Length; i++)
            {
                if (!SetupCard(i)) continue;
                StartCoroutine(Pop((RectTransform)cards[i].transform, 0.18f));
                yield return new WaitForSeconds(cardInterval);
            }
            yield return new WaitForSeconds(0.3f);

            // ③ 경험치 (모든 카드 동시에)
            int running = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                var er = ExpOf(i);
                if (er == null || er.gained <= 0) continue;
                running++;
                StartCoroutine(FillExp(i, er, () => running--));
            }
            while (running > 0) yield return null;
            yield return new WaitForSeconds(0.3f);

            // ④ 보상 아이콘 하나씩
            yield return ShowRewards(true);

            // ⑤ 결과 글 → ⑥ 버튼
            ShowLines();
            yield return new WaitForSeconds(0.3f);
            ShowButtons();
            finished = true;
            play = null;
        }

        /// <summary>건너뛰기: 모든 것을 끝 상태로.</summary>
        private void Finish()
        {
            if (play != null) { StopCoroutine(play); play = null; }
            StopAllCoroutines();
            finished = true;
            titleText.rectTransform.localScale = Vector3.one;
            subtitleText.gameObject.SetActive(true);
            for (int i = 0; i < cards.Length; i++)
            {
                if (!SetupCard(i)) continue;
                cards[i].transform.localScale = Vector3.one;
                var er = ExpOf(i);
                var m = MemberAt(i);
                SetExpBar(i, m.level, m.exp, er != null ? er.gained : 0);
                if (er != null && er.levelUps.Count > 0) ShowLevelUps(i, er, er.levelUps.Count);
            }
            StartCoroutine(ShowRewards(false));
            ShowLines();
            ShowButtons();
        }

        private SquadMember.ExpResult ExpOf(int i) =>
            report != null && report.exp != null && i < report.exp.Length ? report.exp[i] : null;

        /// <summary>이 칸의 유닛: 결과를 반영하기 직전의 부대 (전사한 유닛도 보인다)</summary>
        private SquadMember MemberAt(int i)
        {
            if (report != null && report.members != null) return i < report.members.Length ? report.members[i] : null;
            return squad != null && !squad.IsEmpty(i) ? squad.slots[i] : null;
        }

        /// <summary>카드를 처음 상태 (경험치 반영 전 레벨 · 게이지)로 채운다. 빈 칸이면 false.</summary>
        private bool SetupCard(int i)
        {
            if (cards[i] == null) return false;
            var m = MemberAt(i);
            cards[i].SetActive(m != null);
            if (m == null) return false;
            float hp = hpBefore != null && i < hpBefore.Length ? hpBefore[i] : m.hpRatio;
            bool dead = hp <= 0f;
            portraits[i].SetFrames(m.data.idleFrames, m.data.frameRate);
            portraits[i].SetPlaying(false);
            portraits[i].target.color = dead ? new Color(0.35f, 0.35f, 0.38f) : Color.white;
            nameTexts[i].text = (m.IsLeader ? "★" : "") + m.data.unitName + (SquadState.IsReserve(i) ? " <size=18><color=#aaaaaa>대기</color></size>" : "");
            nameTexts[i].color = dead ? deadColor : normalColor;
            int cur = dead ? 0 : Mathf.Max(1, Mathf.RoundToInt(m.MaxHp * hp));
            hpTexts[i].text = dead ? (m.IsKilled && !m.IsLeader ? "전사" : m.wounds > 0 ? $"쓰러짐 · 상처 {m.wounds}" : "쓰러짐") : $"HP {cur} / {m.MaxHp}";
            hpTexts[i].color = dead ? deadColor : new Color(0.8f, 0.82f, 0.86f);
            var er = ExpOf(i);
            int startLv = er != null ? er.startLevel : m.level;
            int startExp = er != null ? er.startExp : m.exp;
            SetExpBar(i, startLv, startExp, 0);
            levelUpTexts[i].text = "";
            gainTexts[i].text = "";
            unlockTexts[i].text = "";
            return true;
        }

        private void SetExpBar(int i, int level, int exp, int gainedShown)
        {
            levelTexts[i].text = $"Lv {level}";
            float ratio = level >= SquadMember.MaxLevel ? 1f : Mathf.Clamp01((float)exp / SquadMember.ExpNeeded(level));
            expFills[i].localScale = new Vector3(ratio, 1f, 1f);
            expTexts[i].text = gainedShown > 0 ? $"경험치 +{gainedShown}" : "";
        }

        /// <summary>경험치 게이지가 차오른다. 꽉 차면 레벨업 표시 후 0부터 다시 (넘친 경험치).</summary>
        private IEnumerator FillExp(int i, SquadMember.ExpResult er, System.Action done)
        {
            int level = er.startLevel, exp = er.startExp, left = er.gained, shown = 0, ups = 0;
            while (left > 0 && level < SquadMember.MaxLevel)
            {
                int need = SquadMember.ExpNeeded(level);
                int take = Mathf.Min(left, need - exp);
                float secs = expFillSeconds * take / need;
                float t = 0f;
                int from = exp;
                while (t < secs)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / secs);
                    int now = from + Mathf.RoundToInt(take * k);
                    SetExpBar(i, level, now, shown + (now - from));
                    yield return null;
                }
                exp += take;
                left -= take;
                shown += take;
                SetExpBar(i, level, exp, shown);
                if (exp >= need)
                {
                    // 레벨업!
                    level++;
                    exp = 0;
                    ups++;
                    ShowLevelUps(i, er, ups);
                    StartCoroutine(Pop(levelTexts[i].rectTransform, 0.25f));
                    SetExpBar(i, level, 0, shown);
                    yield return new WaitForSeconds(levelUpPause);
                }
            }
            done?.Invoke();
        }

        /// <summary>레벨업 count번까지의 결과 (오른 능력치 합 · 새 기술 · 특성)를 카드에 쓴다.</summary>
        private void ShowLevelUps(int i, SquadMember.ExpResult er, int count)
        {
            count = Mathf.Min(count, er.levelUps.Count);
            if (count <= 0) return;
            levelUpTexts[i].text = count > 1 ? $"Lv UP! ×{count}" : "Lv UP!";
            levelUpTexts[i].color = levelUpColor;
            var gains = new List<string>();
            var unlocks = new List<string>();
            for (int k = 0; k < count; k++)
            {
                var lu = er.levelUps[k];
                gains.Add(count > 1 ? $"Lv{lu.newLevel}: {lu.gains}" : lu.gains);
                unlocks.AddRange(lu.unlocks);
            }
            // 레벨이 많이 오르면 마지막 2개만 (자리가 좁다)
            if (gains.Count > 2) gains.RemoveRange(0, gains.Count - 2);
            gainTexts[i].text = string.Join("\n", gains);
            unlockTexts[i].text = string.Join("\n", unlocks);
        }

        private IEnumerator ShowRewards(bool animate)
        {
            var list = report != null ? report.rewards : null;
            int n = list != null ? Mathf.Min(list.Count, rewardSlots.Length) : 0;
            if (n == 0)
            {
                if (rewardEmptyText != null)
                {
                    rewardEmptyText.gameObject.SetActive(true);
                    rewardEmptyText.text = report != null && report.outcome == WaveOutcome.Lost && report.battlesWon > 0
                        ? "이번 웨이브에서 얻은 것을 잃었다" : "얻은 보상 없음";
                }
                yield break;
            }
            for (int k = 0; k < n; k++)
            {
                var it = list[k];
                rewardSlots[k].SetActive(true);
                rewardBgs[k].color = it.IconColor;
                rewardNames[k].text = it.ShortName;
                if (!animate) { rewardCounts[k].text = it.CountText; rewardSlots[k].transform.localScale = Vector3.one; continue; }
                StartCoroutine(Pop((RectTransform)rewardSlots[k].transform, 0.2f));
                if (it.kind == RewardKind.Gold) StartCoroutine(CountUp(rewardCounts[k], it.amount, 0.5f));
                else rewardCounts[k].text = it.CountText;
                yield return new WaitForSeconds(rewardInterval);
            }
        }

        private void ShowLines()
        {
            var lines = new List<string>();
            if (report != null)
            {
                lines.Add($"보유 군자금 {report.goldAfter}");
                lines.AddRange(report.lines);
            }
            linesText.text = lines.Count > 0 ? "· " + string.Join("\n· ", lines) : "";
            footText.text = report != null && report.gameOver ? "" : "지도로 돌아가면 살아 있는 유닛은 HP가 모두 회복된다. 쓰러진 유닛은 회복소에서 부활.";
        }

        private void ShowButtons()
        {
            bool over = report != null && report.gameOver;
            mapButton.gameObject.SetActive(!over);
            mainMenuButton.gameObject.SetActive(over);
            var b = over ? mainMenuButton : mapButton;
            StartCoroutine(SelectLater(b.gameObject)); // 키보드 커서 (건너뛴 그 키가 바로 누르지 않게 한 프레임 뒤)
            StartCoroutine(Pop((RectTransform)b.transform, 0.2f));
        }

        private static IEnumerator SelectLater(GameObject go)
        {
            yield return null;
            yield return null;
            if (EventSystem.current != null && go != null && go.activeInHierarchy) EventSystem.current.SetSelectedGameObject(go);
        }

        // ── 작은 효과 ──

        /// <summary>작게 시작해 살짝 커졌다가 제자리 (톡).</summary>
        private static IEnumerator Pop(RectTransform rt, float seconds)
        {
            if (rt == null) yield break;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float s = k < 0.7f ? Mathf.Lerp(0.3f, 1.12f, k / 0.7f) : Mathf.Lerp(1.12f, 1f, (k - 0.7f) / 0.3f);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        private static IEnumerator CountUp(Text text, int to, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                text.text = Mathf.RoundToInt(to * Mathf.Clamp01(t / seconds)).ToString();
                yield return null;
            }
            text.text = to.ToString();
        }
    }
}
