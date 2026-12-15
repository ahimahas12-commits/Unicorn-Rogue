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

        private void Awake() => Init();

        private void Init()
        {
            if (owner != null || cells == null) return;
            int n = cells.Length;
            owner = new BattleUnit[n];
            target = new float[n];
            targetAlpha = new float[n];
            leaving = new bool[n];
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
            if (SameAsShown(order)) { current = null; return; }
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
            targetAlpha[i] = 1f;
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
                if (leaving[i] && (g == null || g.alpha <= 0.01f)) Hide(i);
            }
        }
    }
}
