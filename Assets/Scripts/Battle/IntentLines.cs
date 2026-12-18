using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 적의 다음 수 (GDD 14.1): 적에서 노리는 아군까지 빨간 포물선.
    /// Tab을 누르고 있는 동안 전부, 적에게 마우스를 올리면 그 적의 선만. 평소에는 안 보인다.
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

        private BattleSimulator sim;
        private Dictionary<BattleUnit, UnitSlotView> views;
        private readonly List<(Vector3 from, Vector3 to)> pairs = new List<(Vector3, Vector3)>();
        // 선을 볼 때 노림당한 아군 HP 바에 예상 피해 (GDD 18.2)
        private readonly Dictionary<BattleUnit, int> incoming = new Dictionary<BattleUnit, int>();
        private readonly HashSet<UnitSlotView> previewed = new HashSet<UnitSlotView>();
        private readonly HashSet<UnitSlotView> keep = new HashSet<UnitSlotView>();

        /// <summary>새 전투마다 연결 (views는 컨트롤러의 사전을 그대로 쓴다).</summary>
        public void Bind(BattleSimulator sim, Dictionary<BattleUnit, UnitSlotView> views)
        {
            this.sim = sim;
            this.views = views;
            HideAll();
        }

        private void Update()
        {
            pairs.Clear();
            incoming.Clear();
            if (sim != null && views != null && !sim.IsOver)
            {
                bool all = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
                BattleUnit hover = all ? null : HoveredEnemy();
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
                            pairs.Add((kv.Value.transform.position, tv.transform.position));
                            int d = u.plannedSkill != null ? sim.PreviewAttack(u, u.plannedSkill, t).damage : 0;
                            incoming[t] = (incoming.TryGetValue(t, out int prev) ? prev : 0) + d;
                        }
                }
            }
            else HideWeaknesses();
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
