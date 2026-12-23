using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 화면 위쪽 공격 순서 바 (가운데 정렬). 칸은 빌드 스크립트가 미리 만들어 두고 여기서는 그림 · 위치만 바꾼다.
    ///   · 새 라운드: 모든 카드가 가운데 한 자리에 겹쳐 나타나 양옆으로 펼쳐짐 → 다 펼쳐진 뒤 첫 유닛이 살짝 내려옴
    ///   · 차례인 유닛: 살짝 내려옴 → 행동이 끝나면 사라지고 나머지가 다시 가운데로 모여 정렬
    ///   · 라운드 중 속도가 바뀌어 순서가 바뀌면 그 자리로 미끄러져 이동, 쓰러진 유닛은 빠짐
    /// </summary>
    public class TurnOrderBar : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 (칸마다 같은 번호)")]
        public RectTransform[] cells;
        [Tooltip("칸 테두리 (아군 파랑 · 적 빨강)")]
        public Image[] frames;
        [Tooltip("유닛 그림 (칸 안에서 확대, 칸 밖은 잘림)")]
        public Image[] portraits;
        public CanvasGroup[] groups;
        [Tooltip("카드 아래 작은 글자: 뒤로 밀리면 '지연', 기절이면 '기절' (GDD 18.3)")]
        public Text[] tags;
        [Tooltip("카드 아래 해골: 예상 피해로 쓰러질 수 있는 유닛 (머리 위 해골과 같은 때, 12-23)")]
        public Image[] killMarks;
        [Tooltip("해골의 세로 위치: 카드 아래 글자가 없을 때 / 있을 때 (글자 밑으로)")]
        public float killMarkY = -4f, killMarkYUnderTag = -26f;
        public float delayTagSeconds = 1.6f;
        public Color delayColor = new Color(1f, 0.8f, 0.3f);
        public Color stunColor = new Color(0.75f, 0.75f, 0.75f);

        [Header("모양 · 움직임")]
        public float cellSpacing = 74f;
        [Tooltip("차례인 유닛이 내려오는 거리")]
        public float activeDrop = 16f;
        [Tooltip("칸이 옆으로 움직이는 속도 (초당 픽셀)")]
        public float moveSpeed = 1100f;
        [Tooltip("차례인 칸이 내려오고 올라가는 속도 (초당 픽셀)")]
        public float dropSpeed = 160f;
        [Tooltip("사라지는 속도 (초당 투명도)")]
        public float fadeSpeed = 5f;
        public Color allyColor = new Color(0.35f, 0.6f, 1f);
        public Color enemyColor = new Color(1f, 0.35f, 0.3f);

        private BattleUnit[] owner;
        private float[] target;      // 가로 위치 (바 가운데 = 0)
        private BattleUnit current;  // 지금 차례 (내려옴)
        private bool spreading;      // 새 라운드 카드가 펼쳐지는 중 (끝나야 첫 유닛이 내려옴)
        private float[] targetAlpha;
        private bool[] leaving;
        private float[] delayTimer;
        // 카드에 보이는 상태 = 행동 연출이 다 끝났을 때의 상태 (12-22: 전투 계산은 연출보다 먼저 끝나므로 바로 읽으면 결과가 미리 보인다)
        private bool[] shownStunned, shownBroken, shownDelayed;

        private Dictionary<BattleUnit, UnitSlotView> views; // 해골을 보여줄지는 전장의 유닛 그림을 따른다

        private void Awake() => Init();

        /// <summary>새 전투마다 연결 (IntentLines.Bind, 컨트롤러의 사전을 그대로 쓴다).</summary>
        public void BindViews(Dictionary<BattleUnit, UnitSlotView> slotViews) => views = slotViews;

        /// <summary>예상 피해 표시가 모두 정해진 뒤 (Update 다음)에 카드의 해골을 맞춘다.</summary>
        private void LateUpdate()
        {
            if (owner == null || killMarks == null) return;
            for (int i = 0; i < owner.Length && i < killMarks.Length; i++)
            {
                var mark = killMarks[i];
                if (mark == null) continue;
                bool on = owner[i] != null && !leaving[i] && views != null
                    && views.TryGetValue(owner[i], out var v) && v != null && v.ShowsKillMark;
                if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
                if (!on) continue;
                bool tagged = tags != null && i < tags.Length && tags[i] != null && tags[i].text.Length > 0;
                mark.rectTransform.anchoredPosition = new Vector2(0f, tagged ? killMarkYUnderTag : killMarkY);
                var c = mark.color;
                c.a = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 9f);
                mark.color = c;
            }
        }

        private void Init()
        {
            if (owner != null || cells == null) return;
            int n = cells.Length;
            owner = new BattleUnit[n];
            target = new float[n];
            targetAlpha = new float[n];
            leaving = new bool[n];
            delayTimer = new float[n];
            shownStunned = new bool[n];
            shownBroken = new bool[n];
            shownDelayed = new bool[n];
            for (int i = 0; i < n; i++) Hide(i);
        }

        /// <summary>모두 지운다 (전투 끝 · 리셋).</summary>
        public void Clear()
        {
            Init();
            if (owner == null) return;
            for (int i = 0; i < owner.Length; i++) Hide(i);
        }

        /// <summary>가운데 정렬: n장 중 k번째 칸의 가로 위치.</summary>
        private float SlotX(int k, int n) => (k - (n - 1) * 0.5f) * cellSpacing;

        /// <summary>새 라운드 순서: 남아 있던 칸은 지우고, 새 칸들이 가운데 한 자리에 겹쳐 나타나 양옆으로 펼쳐진다.</summary>
        public void ShowRound(List<BattleUnit> order)
        {
            // 이미 같은 순서가 떠 있으면 (전투 전 미리 보기 → 1라운드) 다시 펼치지 않는다
            if (SameAsShown(order)) { current = null; SyncTags(); return; }
            Clear();
            if (owner == null || order == null) return;
            int n = Mathf.Min(order.Count, cells.Length);
            for (int i = 0; i < n; i++)
            {
                Assign(i, order[i]);
                if (groups != null && i < groups.Length && groups[i] != null) groups[i].alpha = 0f; // 겹친 채로 서서히 나타남
                cells[i].anchoredPosition = Vector2.zero;
                cells[i].SetSiblingIndex(n - 1 - i); // 겹쳐 있을 때 첫 유닛이 맨 위
                target[i] = SlotX(i, n);
            }
            current = null;
            spreading = n > 0;
        }

        private bool SameAsShown(List<BattleUnit> order)
        {
            if (owner == null || order == null || order.Count == 0 || order.Count > owner.Length) return false;
            for (int i = 0; i < owner.Length; i++)
            {
                var want = i < order.Count ? order[i] : null;
                if (owner[i] != want || (want != null && leaving[i])) return false;
            }
            return true;
        }

        /// <summary>남은 순서로 다시 정렬. current = 지금 차례 (살짝 내려옴, 없으면 null). 순서에서 빠진 유닛은 사라진다.</summary>
        public void SetOrder(List<BattleUnit> order, BattleUnit current)
        {
            Init();
            if (owner == null || order == null) return;
            for (int i = 0; i < owner.Length; i++)
            {
                if (owner[i] == null || leaving[i] || order.Contains(owner[i])) continue;
                leaving[i] = true;
                targetAlpha[i] = 0f;
            }
            // 뒤로 밀림 (속도↓ · 지연): 남아 있는 유닛끼리의 앞뒤가 바뀌어 더 뒤로 간 카드에 '지연'
            for (int i = 0; i < owner.Length; i++)
            {
                if (owner[i] == null || leaving[i]) continue;
                int newRank = order.IndexOf(owner[i]);
                if (newRank < 0) continue;
                for (int j = 0; j < owner.Length; j++)
                {
                    if (j == i || owner[j] == null || leaving[j]) continue;
                    int other = order.IndexOf(owner[j]);
                    // 전에는 내가 앞이었는데 이제 뒤
                    if (other >= 0 && target[i] < target[j] && newRank > other) { delayTimer[i] = delayTagSeconds; break; }
                }
            }
            int n = order.Count;
            for (int k = 0; k < n; k++)
            {
                int c = CellOf(order[k]);
                if (c < 0)
                {
                    c = FreeCell();
                    if (c < 0) continue;
                    Assign(c, order[k]);
                    cells[c].anchoredPosition = new Vector2(SlotX(k, n), 0f);
                }
                target[c] = SlotX(k, n);
            }
            this.current = current;
            SyncTags();
        }

        /// <summary>연출이 끝난 뒤 부른다: 카드의 '기절' · '무너짐' · '지연'을 지금 상태로 맞춘다 (12-22).</summary>
        public void SyncTags()
        {
            if (owner == null) return;
            for (int i = 0; i < owner.Length; i++) SyncTag(i);
        }

        private void SyncTag(int i)
        {
            var u = owner[i];
            shownStunned[i] = u != null && u.stunned;
            shownBroken[i] = u != null && u.broken;
            shownDelayed[i] = u != null && u.delayed;
        }

        private int CellOf(BattleUnit u)
        {
            for (int i = 0; i < owner.Length; i++) if (owner[i] == u && !leaving[i]) return i;
            return -1;
        }

        private int FreeCell()
        {
            for (int i = 0; i < owner.Length; i++) if (owner[i] == null) return i;
            return -1;
        }

        private void Assign(int i, BattleUnit u)
        {
            owner[i] = u;
            leaving[i] = false;
            delayTimer[i] = 0f;
            targetAlpha[i] = 1f;
            SyncTag(i);
            cells[i].gameObject.SetActive(true);
            if (groups != null && i < groups.Length && groups[i] != null) groups[i].alpha = 1f;
            if (frames != null && i < frames.Length && frames[i] != null) frames[i].color = u.team == Team.Ally ? allyColor : enemyColor;
            if (portraits != null && i < portraits.Length && portraits[i] != null)
            {
                var f = u.data.idleFrames;
                portraits[i].sprite = f != null && f.Length > 0 ? f[0] : null;
                portraits[i].enabled = portraits[i].sprite != null;
                var s = portraits[i].rectTransform.localScale;
                s.x = u.team == Team.Enemy ? -Mathf.Abs(s.x) : Mathf.Abs(s.x); // 적은 왼쪽을 본다
                portraits[i].rectTransform.localScale = s;
            }
        }

        /// <summary>기절 = 회색 카드 + '기절', 막 뒤로 밀림 = '지연' (GDD 18.3).</summary>
        private void UpdateTag(int i, float dt)
        {
            bool stunned = shownStunned[i] || shownBroken[i];
            if (portraits != null && i < portraits.Length && portraits[i] != null)
                portraits[i].color = stunned ? new Color(0.45f, 0.45f, 0.45f, 1f) : Color.white;
            if (delayTimer[i] > 0f) delayTimer[i] -= dt;
            var tag = tags != null && i < tags.Length ? tags[i] : null;
            if (tag == null) return;
            string want = stunned ? (shownBroken[i] ? "무너짐" : "기절") : (delayTimer[i] > 0f || shownDelayed[i]) ? "지연" : "";
            if (tag.text != want) tag.text = want;
            tag.color = stunned ? stunColor : delayColor;
        }

        /// <summary>
        /// 마우스가 올라가 있는 카드의 적 (없으면 null, 12-20). IntentLines가 적에게 직접 올린 것처럼
        /// 빨간 선 · 예상 피해를 보여준다. screenPos = 마우스 화면 좌표.
        /// </summary>
        public BattleUnit HoveredEnemy(Vector2 screenPos)
        {
            if (owner == null || cells == null) return null;
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            BattleUnit found = null;
            int foundSibling = -1;
            for (int i = 0; i < owner.Length; i++)
            {
                var u = owner[i];
                if (u == null || leaving[i] || u.team != Team.Enemy || !u.IsAlive || cells[i] == null) continue;
                if (groups != null && i < groups.Length && groups[i] != null && groups[i].alpha < 0.5f) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(cells[i], screenPos, cam)) continue;
                // 겹쳐 있으면 위에 그려진 카드
                int sib = cells[i].GetSiblingIndex();
                if (sib > foundSibling) { found = u; foundSibling = sib; }
            }
            return found;
        }

        private Canvas canvas;

        private void Hide(int i)
        {
            owner[i] = null;
            leaving[i] = false;
            targetAlpha[i] = 0f;
            if (cells[i] != null) cells[i].gameObject.SetActive(false);
        }

        private void Update()
        {
            if (owner == null) return;
            float dt = Time.deltaTime;
            // 새 라운드: 모든 카드가 제자리에 닿아야 펼치기가 끝난다
            if (spreading)
            {
                bool done = true;
                for (int i = 0; i < owner.Length; i++)
                    if (owner[i] != null && !leaving[i] && Mathf.Abs(cells[i].anchoredPosition.x - target[i]) > 0.5f) { done = false; break; }
                if (done) spreading = false;
            }
            for (int i = 0; i < owner.Length; i++)
            {
                if (owner[i] == null) continue;
                var rt = cells[i];
                var pos = rt.anchoredPosition;
                pos.x = Mathf.MoveTowards(pos.x, target[i], moveSpeed * dt);
                float ty = !spreading && !leaving[i] && owner[i] == current ? -activeDrop : 0f;
                pos.y = Mathf.MoveTowards(pos.y, ty, dropSpeed * dt);
                rt.anchoredPosition = pos;
                var g = groups != null && i < groups.Length ? groups[i] : null;
                if (g != null) g.alpha = Mathf.MoveTowards(g.alpha, targetAlpha[i], fadeSpeed * dt);
                UpdateTag(i, dt);
                if (leaving[i] && (g == null || g.alpha <= 0.01f)) Hide(i);
            }
        }
    }
}
