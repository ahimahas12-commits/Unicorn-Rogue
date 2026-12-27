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
    /// 웨이브 결과 화면 (18.6, 12-18 연출, 12-26 새 배치). 천하 지도에서 온 웨이브가 끝나면 (승리 · 퇴각 · 전멸) 웨이브 씬 전체를 덮는다.
    ///   가운데 = 싸운 부대가 크게 서 있음 (이름 · 레벨 · 경험치 막대, 새 특성 · 상처는 밑에 네모), 오른쪽 = 대기 유닛 작게
    ///   아래 왼쪽 = 싸운 땅 (수비 칸이 깨지거나 "우리 땅이 되었다!"), 아래 가운데 = 보상 칸 (잃은 것은 어둡게), 아래 오른쪽 = [지도로]
    ///   제목 밑 = 큰 소식만 (이벤트 완료 · 세력 멸망 등). 오른 능력치 · 아이템 효과는 올렸을 때만.
    /// 차례: ① 제목 → ② 유닛 하나씩 → ③ 경험치가 차오르고 레벨업 → ④ 땅 → ⑤ 보상 하나씩 → ⑥ 큰 소식 · [지도로]
    /// 클릭 · 스페이스 · 엔터 = 바로 끝 장면으로.
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 4. 전투 씬 만들기)가 만들고, 여기서는 글 · 색 · 보이기 · 줄 가운데 맞추기만 한다.
    /// </summary>
    public class WaveResultPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("어두운 싸움터 배경 (그 웨이브의 배경 그림)")]
        public Image background;
        public Text titleText;
        public Text subtitleText;
        [Tooltip("제목 밑의 큰 소식")]
        public Text linesText;

        [Tooltip("유닛 자리 (부대 칸 0~9 순서: 앞 6개 = 싸운 유닛 크게, 뒤 4개 = 대기 작게)")]
        public GameObject[] cards;
        public UIFrameAnimator[] portraits;
        public Text[] nameTexts;
        public Text[] levelTexts;
        [Tooltip("경험치 막대: 이번에 얻은 만큼까지 (옅은 색, 가로 크기로 비율)")]
        public RectTransform[] expFills;
        [Tooltip("경험치 막대: 전부터 있던 만큼 (진한 색)")]
        public RectTransform[] expBaseFills;
        [Tooltip("머리 위 'Lv UP!'")]
        public Text[] levelUpTexts;
        [Tooltip("밑의 네모: 새 특성 · 쓰러짐 · 상처")]
        public Image[] tagBoxes;
        public Text[] tagTexts;
        [Tooltip("올리면 오른 능력치")]
        public ResultHover[] cardHovers;
        public GameObject reserveLabel;

        [Tooltip("싸운 땅")]
        public GameObject landBox;
        public Text landNameText;
        public Image[] landPips;
        public Text landCaptionText;

        [Tooltip("보상 칸 전체 (한 줄이면 가운데로 내린다)")]
        public RectTransform rewardRoot;
        [Tooltip("보상 칸 (윗줄 왼쪽부터, 그다음 아랫줄)")]
        public GameObject[] rewardSlots;
        public Image[] rewardFrames;
        public Text[] rewardNames;
        public Text[] rewardCounts;
        public ResultHover[] rewardHovers;
        public Text rewardEmptyText;

        [Tooltip("설명 창 하나를 같이 쓴다: 능력치 (왼쪽 이름 · 오른쪽 숫자) / 설명 글")]
        public RectTransform statTip;
        public Text statTipNames, statTipValues;
        public RectTransform textTip;
        public Text textTipText;

        public Button mapButton;
        public Button mainMenuButton;

        [Header("색")]
        public Color winColor = new Color(1f, 0.85f, 0.4f);
        public Color retreatColor = new Color(0.75f, 0.8f, 0.9f);
        public Color lostColor = new Color(1f, 0.45f, 0.4f);
        public Color deadColor = new Color(1f, 0.5f, 0.45f);
        public Color normalColor = Color.white;
        public Color levelUpColor = new Color(1f, 0.85f, 0.4f);
        public Color backgroundTint = new Color(0.27f, 0.28f, 0.33f);
        public Color fallenTint = new Color(0.35f, 0.35f, 0.38f);
        public Color traitTagColor = new Color(0.45f, 0.33f, 0.1f), woundTagColor = new Color(0.5f, 0.15f, 0.13f);
        public Color pipOnColor = new Color(0.86f, 0.35f, 0.27f), pipOffColor = new Color(0.14f, 0.145f, 0.19f), pipCutColor = new Color(1f, 0.6f, 0.62f);
        public Color rewardFrameColor = new Color(0.38f, 0.39f, 0.46f), lostFrameColor = new Color(0.2f, 0.2f, 0.24f), lostTextColor = new Color(0.5f, 0.5f, 0.55f);

        [Header("배치")]
        [Tooltip("싸운 유닛 줄의 가운데 (화면 가운데 기준) · 사이 간격 (6명이면 좁게)")]
        public float lineCenterX = -160f;
        public float lineStep = 290f, lineStepFull = 256f;
        [Tooltip("대기 유닛 세로 간격")]
        public float reserveStep = 124f;
        [Tooltip("보상이 한 줄일 때 내리는 거리")]
        public float rewardOneRowDrop = 65f;

        [Header("연출 시간 (초)")]
        public float cardInterval = 0.08f;
        [Tooltip("경험치 막대 한 칸(한 레벨)이 차는 시간")]
        public float expFillSeconds = 0.7f;
        public float levelUpPause = 0.35f;
        [Tooltip("수비 칸 하나가 깨지는 시간")]
        public float pipSeconds = 0.35f;
        public float rewardInterval = 0.3f;

        private WaveReport report;
        private SquadState squad;
        private float[] hpBefore;
        private Coroutine play;
        private bool finished;
        private int shownFrame;
        private Vector2[] cardHome;
        private Vector2 rewardHome;

        /// <summary>
        /// 결과를 띄우고 연출을 시작한다. hpBefore = 결과 반영 (지도 회복) 전 부대 칸별 HP 비율 (0 = 쓰러짐). scenery = 그 웨이브의 배경 그림.
        /// </summary>
        public void Show(WaveReport r, string waveName, int battleCount, SquadState squadState, float[] hpBeforeResult, Sprite scenery,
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
            // 몇 번 이겼는지는 끝까지 이기지 못했을 때만
            subtitleText.text = r.outcome == WaveOutcome.Won ? waveName : $"{waveName}  ·  {battleCount}전투 중 {r.battlesWon}번 승리";

            mapButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.RemoveAllListeners();
            if (onMap != null) mapButton.onClick.AddListener(onMap);
            if (onMainMenu != null) mainMenuButton.onClick.AddListener(onMainMenu);
            mapButton.gameObject.SetActive(false);
            mainMenuButton.gameObject.SetActive(false);

            // 처음엔 모두 숨김
            foreach (var c in cards) c.SetActive(false);
            foreach (var s in rewardSlots) s.SetActive(false);
            foreach (var h in cardHovers) h.Clear();
            foreach (var h in rewardHovers) h.Clear();
            reserveLabel.SetActive(false);
            rewardEmptyText.gameObject.SetActive(false);
            landBox.SetActive(false);
            linesText.text = "";
            subtitleText.gameObject.SetActive(false);
            HideTip();

            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            FitBackground(scenery);
            PlaceCards();
            shownFrame = Time.frameCount;
            play = StartCoroutine(Play());
        }

        /// <summary>배경 그림으로 화면을 빈틈없이 덮는다.</summary>
        private void FitBackground(Sprite scenery)
        {
            background.sprite = scenery;
            background.color = scenery != null ? backgroundTint : new Color(0.08f, 0.085f, 0.11f);
            if (scenery == null) return;
            var area = ((RectTransform)transform).rect.size;
            var art = scenery.rect.size;
            background.rectTransform.sizeDelta = art * Mathf.Max(area.x / art.x, area.y / art.y);
        }

        /// <summary>빈 칸을 빼고 싸운 유닛은 가운데로, 대기 유닛은 위에서부터 붙여 세운다.</summary>
        private void PlaceCards()
        {
            if (cardHome == null)
            {
                cardHome = new Vector2[cards.Length];
                for (int i = 0; i < cards.Length; i++) cardHome[i] = ((RectTransform)cards[i].transform).anchoredPosition;
                rewardHome = rewardRoot.anchoredPosition;
            }
            int count = 0;
            for (int i = 0; i < SquadState.BattleSlots; i++) if (MemberAt(i) != null) count++;
            float step = count >= SquadState.BattleSlots ? lineStepFull : lineStep;
            int at = 0, reserve = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                if (MemberAt(i) == null) continue;
                var rt = (RectTransform)cards[i].transform;
                if (i < SquadState.BattleSlots) rt.anchoredPosition = new Vector2(lineCenterX + (at++ - (count - 1) / 2f) * step, cardHome[i].y);
                else rt.anchoredPosition = new Vector2(cardHome[i].x, cardHome[SquadState.BattleSlots].y - reserveStep * reserve++);
            }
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

            // ② 유닛이 하나씩
            for (int i = 0; i < cards.Length; i++)
            {
                if (!SetupCard(i)) continue;
                StartCoroutine(Pop((RectTransform)cards[i].transform, 0.18f));
                yield return new WaitForSeconds(cardInterval);
            }
            yield return new WaitForSeconds(0.3f);

            // ③ 경험치 (모두 동시에)
            int running = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                var er = ExpOf(i);
                if (er == null || er.gained <= 0) continue;
                running++;
                StartCoroutine(FillExp(i, er, () => running--));
            }
            while (running > 0) yield return null;
            yield return new WaitForSeconds(0.2f);

            // ④ 땅 → ⑤ 보상
            yield return ShowLand(true);
            yield return ShowRewards(true);

            // ⑥ 큰 소식 · 버튼
            play = null;
            End();
        }

        /// <summary>건너뛰기: 모든 것을 끝 상태로.</summary>
        private void Finish()
        {
            if (play != null) { StopCoroutine(play); play = null; }
            StopAllCoroutines();
            titleText.rectTransform.localScale = Vector3.one;
            subtitleText.gameObject.SetActive(true);
            for (int i = 0; i < cards.Length; i++)
            {
                if (!SetupCard(i)) continue;
                cards[i].transform.localScale = Vector3.one;
                levelTexts[i].rectTransform.localScale = Vector3.one;
                levelUpTexts[i].rectTransform.localScale = Vector3.one;
                var er = ExpOf(i);
                var m = MemberAt(i);
                if (er == null) continue;
                SetExpBar(i, m.level, m.exp, er.levelUps.Count > 0 ? 0 : er.startExp);
                if (er.levelUps.Count > 0) ShowLevelUps(i, er, er.levelUps.Count);
            }
            StartCoroutine(ShowLand(false));
            StartCoroutine(ShowRewards(false));
            End();
        }

        /// <summary>끝 장면: 큰 소식 · 올리면 뜨는 설명 · 버튼.</summary>
        private void End()
        {
            finished = true;
            linesText.text = string.Join("\n", report.lines);
            for (int i = 0; i < cards.Length; i++) BindGains(i);
            for (int k = 0; k < rewardSlots.Length; k++) if (rewardSlots[k].activeSelf) rewardHovers[k].SetText(RewardAt(k).Desc);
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

        /// <summary>유닛을 처음 상태 (경험치 반영 전 레벨 · 막대)로 세운다. 빈 칸이면 false.</summary>
        private bool SetupCard(int i)
        {
            var m = MemberAt(i);
            cards[i].SetActive(m != null);
            if (m == null) return false;
            if (SquadState.IsReserve(i)) reserveLabel.SetActive(true);
            float hp = hpBefore != null && i < hpBefore.Length ? hpBefore[i] : m.hpRatio;
            bool dead = hp <= 0f;
            portraits[i].SetFrames(m.data.idleFrames, m.data.frameRate);
            portraits[i].SetPlaying(!dead);
            portraits[i].target.color = dead ? fallenTint : Color.white;
            nameTexts[i].text = (m.IsLeader ? "★" : "") + m.data.unitName;
            nameTexts[i].color = dead ? deadColor : normalColor;
            var er = ExpOf(i);
            SetExpBar(i, er != null ? er.startLevel : m.level, er != null ? er.startExp : m.exp, er != null ? er.startExp : m.exp);
            levelTexts[i].color = normalColor;
            levelUpTexts[i].text = "";
            // 이미 쓰러진 채 나갔던 유닛은 상처가 늘지 않아도 쓰러져 있다
            bool hurt = i < report.wounded.Length && report.wounded[i];
            string state = m.IsKilled && !m.IsLeader ? "전사" : hurt ? (dead ? $"쓰러짐 · 상처 {m.wounds}" : $"상처 {m.wounds}") : dead ? "쓰러짐" : "";
            SetTag(i, state, woundTagColor);
            return true;
        }

        private void SetTag(int i, string text, Color color)
        {
            tagBoxes[i].gameObject.SetActive(text != "");
            tagBoxes[i].color = color;
            tagTexts[i].text = text;
        }

        /// <param name="old">이번 웨이브 전부터 있던 경험치 (레벨이 오른 뒤에는 0)</param>
        private void SetExpBar(int i, int level, int exp, int old)
        {
            levelTexts[i].text = $"Lv {level}";
            bool max = level >= SquadMember.MaxLevel;
            float need = max ? 1f : SquadMember.ExpNeeded(level);
            expFills[i].localScale = new Vector3(max ? 1f : Mathf.Clamp01(exp / need), 1f, 1f);
            expBaseFills[i].localScale = new Vector3(max ? 1f : Mathf.Clamp01(old / need), 1f, 1f);
        }

        /// <summary>경험치 막대가 차오른다. 꽉 차면 레벨업 표시 후 0부터 다시 (넘친 경험치).</summary>
        private IEnumerator FillExp(int i, SquadMember.ExpResult er, System.Action done)
        {
            int level = er.startLevel, exp = er.startExp, old = er.startExp, left = er.gained, ups = 0;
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
                    SetExpBar(i, level, from + Mathf.RoundToInt(take * Mathf.Clamp01(t / secs)), old);
                    yield return null;
                }
                exp += take;
                left -= take;
                SetExpBar(i, level, exp, old);
                if (exp >= need)
                {
                    // 레벨업!
                    level++;
                    exp = old = 0;
                    ups++;
                    ShowLevelUps(i, er, ups);
                    StartCoroutine(Pop(levelTexts[i].rectTransform, 0.25f));
                    StartCoroutine(Pop(levelUpTexts[i].rectTransform, 0.25f));
                    SetExpBar(i, level, 0, 0);
                    yield return new WaitForSeconds(levelUpPause);
                }
            }
            done?.Invoke();
        }

        /// <summary>레벨업 count번까지: 머리 위 "Lv UP!", 새 특성은 밑의 네모에 (쓰러짐 · 상처가 있으면 그것이 먼저, 특성은 올렸을 때).</summary>
        private void ShowLevelUps(int i, SquadMember.ExpResult er, int count)
        {
            count = Mathf.Min(count, er.levelUps.Count);
            if (count <= 0) return;
            levelTexts[i].color = levelUpColor;
            levelUpTexts[i].text = count > 1 ? $"Lv UP! ×{count}" : "Lv UP!";
            var traits = NewTraits(er, count);
            if (traits.Count > 0 && (!tagBoxes[i].gameObject.activeSelf || tagBoxes[i].color == traitTagColor)) SetTag(i, "새 특성  " + string.Join(" · ", traits), traitTagColor);
        }

        private static List<string> NewTraits(SquadMember.ExpResult er, int count)
        {
            var list = new List<string>();
            for (int k = 0; k < count; k++) list.AddRange(er.levelUps[k].newTraits);
            return list;
        }

        /// <summary>올리면 뜨는 창: 이번에 오른 능력치를 모두 더해서.</summary>
        private void BindGains(int i)
        {
            var er = ExpOf(i);
            if (MemberAt(i) == null || er == null || er.levelUps.Count == 0) { cardHovers[i].Clear(); return; }
            var names = new List<string>();
            var values = new List<string>();
            for (int s = 0; s < SquadMember.StatNames.Length; s++)
            {
                float sum = 0f;
                foreach (var lu in er.levelUps) sum += lu.statDelta[s];
                int up = Mathf.RoundToInt(sum);
                if (up <= 0) continue;
                names.Add(SquadMember.StatNames[s]);
                values.Add($"+{up}" + (s == TraitTable.CRIT ? "%" : ""));
            }
            foreach (var trait in NewTraits(er, er.levelUps.Count)) { names.Add("새 특성"); values.Add(trait); }
            cardHovers[i].SetStats(string.Join("\n", names), string.Join("\n", values), names.Count);
        }

        // ── 땅 ──

        /// <summary>싸운 땅: 수비 칸이 하나씩 깨진다 (되살아났으면 다시 찬다). 손에 넣었으면 다 깨진 뒤 큰 글.</summary>
        private IEnumerator ShowLand(bool animate)
        {
            if (report.landName == "") yield break;
            landBox.SetActive(true);
            landNameText.text = report.landName;
            bool caption = report.landCaption != "";
            landCaptionText.text = report.landCaption;
            landCaptionText.color = report.landWon ? winColor : lostColor;
            for (int k = 0; k < landPips.Length; k++)
            {
                landPips[k].gameObject.SetActive(!caption && k < report.defenseMax);
                landPips[k].rectTransform.localScale = Vector3.one;
                landPips[k].color = k < (animate ? report.defenseBefore : report.defenseAfter) ? pipOnColor : pipOffColor;
            }
            if (!animate)
            {
                landCaptionText.rectTransform.localScale = Vector3.one;
                yield break;
            }
            if (caption)
            {
                yield return Pop(landCaptionText.rectTransform, 0.3f);
                yield return new WaitForSeconds(0.25f);
                yield break;
            }
            yield return new WaitForSeconds(0.2f);
            for (int k = report.defenseBefore - 1; k >= report.defenseAfter; k--) yield return BreakPip(landPips[k]);
            for (int k = report.defenseBefore; k < report.defenseAfter; k++)
            {
                landPips[k].color = pipOnColor;
                yield return Pop(landPips[k].rectTransform, 0.2f);
            }
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>칸이 번쩍이며 커졌다가 꺼진다.</summary>
        private IEnumerator BreakPip(Image pip)
        {
            float t = 0f;
            while (t < pipSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / pipSeconds), s = 1f + 0.35f * Mathf.Sin(k * Mathf.PI);
                pip.color = k < 0.5f ? pipCutColor : Color.Lerp(pipCutColor, pipOffColor, (k - 0.5f) * 2f);
                pip.rectTransform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            pip.color = pipOffColor;
            pip.rectTransform.localScale = Vector3.one;
        }

        // ── 보상 ──

        private int RewardCount => Mathf.Min(report.rewards.Count + report.lost.Count, rewardSlots.Length);
        /// <summary>얻은 것 다음에 잃은 것</summary>
        private RewardItem RewardAt(int k) => k < report.rewards.Count ? report.rewards[k] : report.lost[k - report.rewards.Count];

        private IEnumerator ShowRewards(bool animate)
        {
            int n = RewardCount;
            rewardRoot.anchoredPosition = rewardHome + (n > rewardSlots.Length / 2 ? Vector2.zero : Vector2.down * rewardOneRowDrop);
            rewardEmptyText.gameObject.SetActive(n == 0);
            for (int k = 0; k < n; k++)
            {
                var it = RewardAt(k);
                bool lost = k >= report.rewards.Count;
                rewardSlots[k].SetActive(true);
                rewardFrames[k].color = lost ? lostFrameColor : it.kind == RewardKind.Gear ? it.gear.Color : rewardFrameColor;
                rewardNames[k].text = it.ShortName;
                rewardNames[k].color = lost ? lostTextColor : Color.Lerp(it.IconColor, Color.white, 0.45f);
                rewardCounts[k].color = lost ? lostColor : Color.white;
                rewardCounts[k].text = lost ? $"−{it.amount}" : it.CountText;
                if (!animate) { rewardSlots[k].transform.localScale = Vector3.one; continue; }
                StartCoroutine(Pop((RectTransform)rewardSlots[k].transform, 0.2f));
                if (!lost && it.kind == RewardKind.Gold) StartCoroutine(CountUp(rewardCounts[k], it.amount, 0.5f));
                yield return new WaitForSeconds(rewardInterval);
            }
        }

        // ── 설명 창 (ResultHover가 부른다) ──

        /// <summary>능력치 창 / 글 창을 그 칸 바로 위에.</summary>
        public void ShowTip(ResultHover h)
        {
            HideTip();
            bool stats = h.right != "";
            var tip = stats ? statTip : textTip;
            if (stats)
            {
                statTipNames.text = h.left;
                statTipValues.text = h.right;
                tip.sizeDelta = new Vector2(tip.sizeDelta.x, 24f + 40f * h.rows);
            }
            else textTipText.text = h.left;
            tip.position = h.tipPoint.position;
            tip.gameObject.SetActive(true);
        }

        public void HideTip()
        {
            statTip.gameObject.SetActive(false);
            textTip.gameObject.SetActive(false);
        }

        private void ShowButtons()
        {
            bool over = report.gameOver;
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
