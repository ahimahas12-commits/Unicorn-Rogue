using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 적의 다음 수 (GDD 14.1): 적에서 노리는 아군까지 빨간 포물선.
    /// Tab을 누르고 있는 동안 전부, 적 (또는 공격 순서 바의 적 카드)에 마우스를 올리면 그 적의 선만. 평소에는 안 보인다.
    /// 선(LineRenderer)은 빌드 스크립트가 미리 만들어 둔다. 여기서는 점 위치만 바꾼다.
    /// </summary>
    public class IntentLines : MonoBehaviour
    {
        [Tooltip("빌드 스크립트가 만든 선들 (적 6명 × 열 전체 공격 3명까지)")]
        public LineRenderer[] lines;
        [Tooltip("선이 시작 · 끝나는 높이 (유닛 칸 중심에서 위로)")]
        public float anchorHeight = 0.35f;
        [Tooltip("포물선 꼭대기 높이 = 기본 + 거리 × 배율")]
        public float arcBase = 0.8f;
        public float arcPerDistance = 0.18f;
        [Tooltip("선 하나의 점 개수")]
        public int segments = 24;
        [Tooltip("공격 순서 바: 적 카드에 마우스를 올려도 그 적의 선 · 예상 피해 (12-20, 빌드 스크립트가 연결)")]
        public TurnOrderBar turnOrderBar;
        [Tooltip("마우스 올림 (선 · 약점)은 이 명령 칸에서 아군 기술을 고르는 중일 때만 (12-22, 빌드 스크립트가 연결). Tab은 언제나.")]
        public BattleCommandPanel commandPanel;

        private BattleSimulator sim;
        private Dictionary<BattleUnit, UnitSlotView> views;
        private readonly List<(Vector3 from, Vector3 to, bool gimmick)> pairs = new List<(Vector3, Vector3, bool)>();
        [Tooltip("보스 기믹 보라 선 (GDD 14.5): 예고 중에는 키를 안 눌러도 늘 보임")]
        public Color gimmickColor = new Color(0.78f, 0.35f, 1f, 1f);
        public float gimmickWidth = 2.2f;
        private Gradient normalGradient, gimmickGradient;
        // 선을 볼 때 노림당한 아군 HP 바에 예상 피해 (GDD 18.2)
        private readonly Dictionary<BattleUnit, int> incoming = new Dictionary<BattleUnit, int>();
        private readonly HashSet<UnitSlotView> previewed = new HashSet<UnitSlotView>();
        private readonly HashSet<UnitSlotView> keep = new HashSet<UnitSlotView>();

        /// <summary>새 전투마다 연결 (views는 컨트롤러의 사전을 그대로 쓴다).</summary>
        public void Bind(BattleSimulator sim, Dictionary<BattleUnit, UnitSlotView> views)
        {
            this.sim = sim;
            this.views = views;
            if (turnOrderBar != null) turnOrderBar.BindViews(views); // 순서 바 카드의 해골 (12-23)
            HideAll();
        }

        private void Update()
        {
            pairs.Clear();
            incoming.Clear();
            if (sim != null && views != null && !sim.IsOver)
            {
                bool all = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
                bool choosing = commandPanel != null && commandPanel.IsChoosing && !commandPanel.Paused && commandPanel.gameObject.activeInHierarchy;
                BattleUnit hover = all || !choosing ? null : HoveredEnemy();
                foreach (var kv in views)
                {
                    var u = kv.Key;
                    if (u == null || u.team != Team.Enemy) continue;
                    bool on = all || u == hover;
                    if (kv.Value != null) kv.Value.ShowWeakness(on); // 선을 볼 때 그 적의 약점도
                    if (!on) continue;
                    foreach (var t in sim.IntentTargets(u))
                        if (t != null && views.TryGetValue(t, out var tv) && tv != null)
                        {
                            pairs.Add((kv.Value.transform.position, tv.transform.position, false));
                            int d = u.plannedSkill != null ? sim.PreviewAttack(u, u.plannedSkill, t).damage : 0;
                            incoming[t] = (incoming.TryGetValue(t, out int prev) ? prev : 0) + d;
                        }
                }
            }
            else HideWeaknesses();
            // 보스 기믹 예고: 보스 → 노리는 아군 보라 선 (늘 보임)
            if (sim != null && views != null && !sim.IsOver && sim.GimmickWarned && sim.GimmickBoss != null
                && views.TryGetValue(sim.GimmickBoss, out var bv) && bv != null)
                foreach (var t in sim.GimmickLineTargets())
                    if (t != null && views.TryGetValue(t, out var gv) && gv != null)
                        pairs.Add((bv.transform.position, gv.transform.position, true));
            Draw();
            DrawPreviews();
        }

        private void DrawPreviews()
        {
            // 지난번에 보여준 아군 중 이번에 없는 것은 끈다
            keep.Clear();
            if (views != null)
                foreach (var kv in incoming)
                    if (views.TryGetValue(kv.Key, out var v) && v != null) { v.ShowPreview(kv.Value); keep.Add(v); }
            foreach (var v in previewed) if (v != null && !keep.Contains(v)) v.ClearPreview();
            previewed.Clear();
            foreach (var v in keep) previewed.Add(v);
        }

        private void HideWeaknesses()
        {
            if (views == null) return;
            foreach (var kv in views) if (kv.Value != null) kv.Value.ShowWeakness(false);
        }

        private BattleUnit HoveredEnemy()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return null;
            var sp = mouse.position.ReadValue();
            // 공격 순서 바의 적 카드
            if (turnOrderBar != null)
            {
                var onCard = turnOrderBar.HoveredEnemy(sp);
                if (onCard != null) return onCard;
            }
            var wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
            foreach (var kv in views)
                if (kv.Key != null && kv.Key.team == Team.Enemy && kv.Key.IsAlive && kv.Value != null && kv.Value.ContainsPoint(wp))
                    return kv.Key;
            return null;
        }

        private void Draw()
        {
            if (lines == null) return;
            for (int i = 0; i < lines.Length; i++)
            {
                var lr = lines[i];
                if (lr == null) continue;
                if (i >= pairs.Count) { if (lr.enabled) lr.enabled = false; continue; }
                lr.enabled = true;
                if (normalGradient == null)
                {
                    normalGradient = lr.colorGradient;
                    gimmickGradient = new Gradient();
                    gimmickGradient.SetKeys(
                        new[] { new GradientColorKey(gimmickColor, 0f), new GradientColorKey(gimmickColor, 1f) },
                        new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(1f, 1f) });
                }
                bool g = pairs[i].gimmick;
                lr.colorGradient = g ? gimmickGradient : normalGradient;
                lr.widthMultiplier = g ? gimmickWidth : 1f;
                var a = pairs[i].from + Vector3.up * anchorHeight;
                var b = pairs[i].to + Vector3.up * anchorHeight;
                float h = arcBase + Vector3.Distance(a, b) * arcPerDistance;
                int n = Mathf.Max(2, segments);
                lr.positionCount = n;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    var p = Vector3.Lerp(a, b, t);
                    p.y += 4f * h * t * (1f - t);
                    p.z = 0f;
                    lr.SetPosition(k, p);
                }
            }
        }

        public void HideAll()
        {
            pairs.Clear();
            foreach (var v in previewed) if (v != null) v.ClearPreview();
            previewed.Clear();
            if (lines == null) return;
            foreach (var lr in lines) if (lr != null) lr.enabled = false;
        }
    }
}
