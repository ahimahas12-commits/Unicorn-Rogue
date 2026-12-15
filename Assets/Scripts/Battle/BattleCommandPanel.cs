using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 수동 모드의 명령 칸 (전투 기록 자리에 대신 보인다). 오브젝트는 빌드 스크립트가 만든다.
    ///   1) 차례인 아군 발밑에 꺽쇠 → 왼쪽에 스킬 [1] [2] [3], 오른쪽에 스킬 설명 (마우스를 올린 스킬)
    ///   2) 스킬을 고르면 (클릭 또는 키보드 1 · 2 · 3) 고를 수 있는 적 발밑에 빨간 꺽쇠가 깜빡임
    ///   3) 적을 클릭하면 결정. 오른쪽 클릭 · Esc · Backspace · [뒤로] = 스킬 다시 고르기
    /// 키보드: 스킬 ↑↓ (얇은 테두리 = 커서) + 스페이스/엔터 → 대상 ↑↓(위·가운데·아래) ←→(전열·후열) + 스페이스/엔터
    /// </summary>
    public class BattleCommandPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button[] skillButtons;
        public Text[] skillLabels;
        public Text titleText;
        public Text descText;
        public Button backButton;
        [Tooltip("키보드 커서 (스킬 버튼마다 얇은 테두리, 꺼둔 상태로 둔다)")]
        public Outline[] skillCursors;

        [Header("색")]
        public Color normalColor = new Color(0.25f, 0.3f, 0.4f, 0.95f);
        public Color selectedColor = new Color(0.85f, 0.55f, 0.2f, 1f);
        public Color disabledColor = new Color(0.2f, 0.2f, 0.22f, 0.9f);

        /// <summary>고른 스킬 · 대상 (Choose가 끝난 뒤). Cancelled면 둘 다 무시하고 규칙대로.</summary>
        public ActiveSkillData ChosenSkill { get; private set; }
        public BattleUnit ChosenTarget { get; private set; }
        /// <summary>도중에 자동 모드로 바뀌는 등으로 고르지 않고 끝남.</summary>
        public bool Cancelled { get; private set; }

        private BattleSimulator sim;
        private BattleUnit actor;
        private IDictionary<BattleUnit, UnitSlotView> views;
        private readonly List<ActiveSkillData> skills = new List<ActiveSkillData>();
        private int selected = -1;  // 대상 고르는 중인 스킬 (-1 = 스킬 고르는 중)
        private int hovered = -1;   // 마우스를 올린 스킬 버튼
        private int pendingPick = -1;
        private bool backRequested;
        private bool abortRequested;
        private List<BattleUnit> candidates = new List<BattleUnit>();
        private int cursor = -1;            // 키보드 커서가 있는 스킬
        private BattleUnit targetCursor;    // 키보드 커서가 있는 대상
        private Vector2 lastMouse;          // 마우스가 움직였을 때만 마우스 쪽 대상으로 커서를 옮긴다

        /// <summary>지금 고르는 중인가.</summary>
        public bool IsChoosing { get; private set; }

        // ── 버튼 (빌드 스크립트가 연결) ──────────────────────

        public void OnClickSkill(int i) => pendingPick = i;
        public void OnClickBack() => backRequested = true;

        public void OnHoverSkill(int i)
        {
            hovered = i;
            // 마우스를 올린 스킬로 키보드 커서도 옮긴다 (못 쓰는 스킬은 설명만)
            if (IsChoosing && selected < 0 && i >= 0 && i < skills.Count && BattleSimulator.CanUseNow(actor, skills[i]))
            {
                cursor = i;
                ShowSkillButtons();
            }
            if (IsChoosing && selected < 0) { RefreshDesc(); PreviewSkillTargets(); }
        }

        /// <summary>
        /// 스킬을 고르기 전: 커서 (마우스를 올렸으면 그 스킬)가 있는 스킬로 공격할 수 있는 적을 미리 깜빡여 보여준다.
        /// </summary>
        private void PreviewSkillTargets()
        {
            if (sim == null || actor == null || selected >= 0) return;
            ClearMarkers();
            int i = hovered >= 0 && hovered < skills.Count ? hovered : cursor;
            if (i < 0 || i >= skills.Count || !BattleSimulator.CanUseNow(actor, skills[i])) return;
            foreach (var u in sim.SelectableTargets(actor, skills[i]))
                if (u.IsAlive && views.TryGetValue(u, out var v)) v.SetTargetMarker(1);
        }

        /// <summary>고르기를 그만둔다 (자동 모드로 바꿈 · 리셋). Choose는 다음 프레임에 Cancelled로 끝난다.</summary>
        public void Abort()
        {
            if (IsChoosing) abortRequested = true;
        }

        /// <summary>코루틴이 멈췄을 때(리셋) 표시를 바로 정리.</summary>
        public void ForceClear()
        {
            ClearMarkers();
            if (views != null && actor != null && views.TryGetValue(actor, out var v)) v.SetTurnMarker(false);
            IsChoosing = false;
            gameObject.SetActive(false);
        }

        // ── 고르기 ──────────────────────────────────────────

        /// <summary>이 아군의 스킬 · 대상을 플레이어가 고를 때까지 기다린다 (컨트롤러의 코루틴에서 yield return).</summary>
        public IEnumerator Choose(BattleSimulator simulator, BattleUnit unit, IDictionary<BattleUnit, UnitSlotView> slotViews)
        {
            sim = simulator;
            actor = unit;
            views = slotViews;
            ChosenSkill = null;
            ChosenTarget = null;
            Cancelled = false;
            abortRequested = false;
            backRequested = false;
            pendingPick = -1;
            hovered = -1;
            selected = -1;
            IsChoosing = true;
            gameObject.SetActive(true);

            skills.Clear();
            skills.AddRange(BattleSimulator.ManualSkills(actor));
            // 키보드 커서: 장착 스킬 (지금 열에서 못 쓰면 쓸 수 있는 첫 스킬)
            cursor = skills.IndexOf(actor.active);
            if (cursor < 0 || !BattleSimulator.CanUseNow(actor, skills[cursor])) cursor = FirstUsable();
            targetCursor = null;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            ShowSkillButtons();
            if (views.TryGetValue(actor, out var av)) av.SetTurnMarker(true);
            RefreshDesc();
            PreviewSkillTargets();

            while (true)
            {
                if (abortRequested || sim.IsOver || !actor.IsAlive)
                {
                    Cancelled = true;
                    break;
                }

                // 스페이스 · 엔터가 마지막에 클릭한 UI 버튼을 다시 누르지 않게
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                    EventSystem.current.SetSelectedGameObject(null);

                var kb = Keyboard.current;
                bool confirm = false;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) pendingPick = 0;
                    if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) pendingPick = 1;
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) pendingPick = 2;
                    if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) backRequested = true;
                    confirm = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                    if (selected < 0)
                    {
                        if (kb.upArrowKey.wasPressedThisFrame) MoveSkillCursor(-1);
                        if (kb.downArrowKey.wasPressedThisFrame) MoveSkillCursor(1);
                        if (confirm && cursor >= 0) pendingPick = cursor;
                    }
                    else
                    {
                        if (kb.upArrowKey.wasPressedThisFrame) MoveTargetCursor(0, -1);
                        if (kb.downArrowKey.wasPressedThisFrame) MoveTargetCursor(0, 1);
                        if (kb.leftArrowKey.wasPressedThisFrame) MoveTargetCursor(-1, 0);
                        if (kb.rightArrowKey.wasPressedThisFrame) MoveTargetCursor(1, 0);
                    }
                }
                var mouse = Mouse.current;
                if (mouse != null && mouse.rightButton.wasPressedThisFrame) backRequested = true;

                if (pendingPick >= 0)
                {
                    int p = pendingPick;
                    pendingPick = -1;
                    if (p < skills.Count && BattleSimulator.CanUseNow(actor, skills[p]))
                    {
                        cursor = p;
                        SelectSkill(p);
                        yield return null; // 버튼을 누른 클릭이 대상 클릭으로 읽히지 않게 한 프레임 쉰다
                        continue;
                    }
                }

                if (backRequested)
                {
                    backRequested = false;
                    if (selected >= 0) SelectSkill(-1);
                }

                if (selected >= 0)
                {
                    var over = UnitUnderMouse();
                    // 마우스를 움직여 대상 위에 올리면 커서도 그쪽으로
                    Vector2 mp = mouse != null ? mouse.position.ReadValue() : lastMouse;
                    if (over != null && (mp - lastMouse).sqrMagnitude > 4f) targetCursor = over;
                    lastMouse = mp;
                    if (targetCursor != null && !candidates.Contains(targetCursor)) targetCursor = null;
                    UpdateTargetMarkers(targetCursor);
                    if (over != null && mouse != null && mouse.leftButton.wasPressedThisFrame)
                    {
                        ChosenSkill = skills[selected];
                        ChosenTarget = over;
                        break;
                    }
                    if (confirm && targetCursor != null)
                    {
                        ChosenSkill = skills[selected];
                        ChosenTarget = targetCursor;
                        break;
                    }
                }
                yield return null;
            }

            ClearMarkers();
            if (views.TryGetValue(actor, out var av2)) av2.SetTurnMarker(false);
            IsChoosing = false;
            gameObject.SetActive(false);
        }

        private void SelectSkill(int i)
        {
            selected = i;
            ClearMarkers();
            candidates = i >= 0 ? sim.SelectableTargets(actor, skills[i]) : new List<BattleUnit>();
            // 대상 커서 처음 자리: 자동 모드였다면 노렸을 적
            targetCursor = null;
            if (i >= 0 && candidates.Count > 0)
            {
                var auto = sim.AutoTarget(actor, skills[i]);
                targetCursor = auto != null && candidates.Contains(auto) ? auto : candidates[0];
            }
            ShowSkillButtons();
            RefreshDesc();
            if (backButton != null) backButton.gameObject.SetActive(i >= 0);
            if (i >= 0) UpdateTargetMarkers(targetCursor);
            else PreviewSkillTargets(); // 스킬 고르기로 돌아오면 다시 미리 보기
        }

        /// <summary>스킬 커서를 위(-1) · 아래(+1)로. 못 쓰는 스킬은 건너뛰고, 끝에서는 반대쪽으로 돈다.</summary>
        private void MoveSkillCursor(int dir)
        {
            if (skills.Count == 0) return;
            int c = cursor < 0 ? 0 : cursor;
            for (int k = 0; k < skills.Count; k++)
            {
                c = (c + dir + skills.Count) % skills.Count;
                if (BattleSimulator.CanUseNow(actor, skills[c])) break;
            }
            if (!BattleSimulator.CanUseNow(actor, skills[c])) return;
            cursor = c;
            hovered = -1;
            ShowSkillButtons();
            RefreshDesc();
            PreviewSkillTargets();
        }

        /// <summary>
        /// 대상 커서 옮기기. dCol: ← -1 · → +1 (적 진형에서 왼쪽 = 전열, 오른쪽 = 후열), dLane: ↑ -1 · ↓ +1.
        /// 그 방향에 있는 고를 수 있는 적 중 가장 가까운 곳으로 (없으면 그대로).
        /// </summary>
        private void MoveTargetCursor(int dCol, int dLane)
        {
            if (candidates.Count == 0) return;
            if (targetCursor == null) { targetCursor = candidates[0]; return; }
            int col = ColOf(targetCursor), lane = targetCursor.slot;
            BattleUnit best = null;
            int bestMain = int.MaxValue, bestSide = int.MaxValue;
            foreach (var u in candidates)
            {
                if (u == targetCursor || !u.IsAlive) continue;
                int dc = ColOf(u) - col, dl = u.slot - lane;
                int main, side;
                if (dLane != 0)
                {
                    if (dl * dLane <= 0) continue;
                    main = Mathf.Abs(dl); side = Mathf.Abs(dc);
                }
                else
                {
                    if (dc * dCol <= 0) continue;
                    main = Mathf.Abs(dc); side = Mathf.Abs(dl);
                }
                if (main < bestMain || (main == bestMain && side < bestSide)) { best = u; bestMain = main; bestSide = side; }
            }
            if (best != null) targetCursor = best;
        }

        /// <summary>화면 기준 왼쪽에서 몇 번째 열인가 (적: 전열 0 · 후열 1, 아군은 반대).</summary>
        private static int ColOf(BattleUnit u)
        {
            bool front = u.row == Row.Front;
            return u.team == Team.Enemy ? (front ? 0 : 1) : (front ? 1 : 0);
        }

        private void ShowSkillButtons()
        {
            for (int i = 0; i < skillButtons.Length; i++)
            {
                var btn = skillButtons[i];
                if (btn == null) continue;
                bool has = i < skills.Count;
                btn.gameObject.SetActive(has);
                if (!has) continue;
                bool usable = BattleSimulator.CanUseNow(actor, skills[i]);
                btn.interactable = usable;
                var img = btn.GetComponent<Image>();
                if (img != null) img.color = !usable ? disabledColor : i == selected ? selectedColor : normalColor;
                if (skillCursors != null && i < skillCursors.Length && skillCursors[i] != null)
                    skillCursors[i].enabled = usable && i == (selected >= 0 ? selected : cursor);
                if (skillLabels != null && i < skillLabels.Length && skillLabels[i] != null)
                {
                    string tag = usable ? "" : $"  ({RowText(skills[i].usableRow)})";
                    bool equipped = skills[i] == actor.active;
                    skillLabels[i].text = $"[{i + 1}] {skills[i].skillName}{(equipped ? " ◆" : "")}{tag}";
                    skillLabels[i].color = usable ? Color.white : new Color(0.55f, 0.55f, 0.55f);
                }
            }
            if (backButton != null) backButton.gameObject.SetActive(selected >= 0);
        }

        private void RefreshDesc()
        {
            if (actor == null) return;
            string who = (actor.IsLeader ? "★" : "") + actor.data.unitName;
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive ? actor.tauntedBy : null;

            if (selected >= 0)
            {
                if (titleText != null)
                    titleText.text = $"{who} — 대상을 고르세요  (방향키 · 스페이스 / Esc: 뒤로)";
            }
            else if (titleText != null)
                titleText.text = $"{who}의 차례 — 스킬을 고르세요  (↑↓ · 스페이스)";

            int show = selected >= 0 ? selected : hovered >= 0 && hovered < skills.Count ? hovered : cursor >= 0 ? cursor : FirstUsable();
            if (descText == null) return;
            if (show < 0 || show >= skills.Count) { descText.text = ""; return; }
            var s = skills[show];
            string row = s.usableRow == RowRestriction.Any ? "" : $"  [{RowText(s.usableRow)}]";
            string desc = $"<color=#ffd27a>[{show + 1}] {s.skillName}</color>{row}\n{s.description}\n<color=#9fd0ff>대상: {TargetHint(s)}</color>";
            if (taunter != null && !s.hitsWholeRow) desc += $"\n<color=#ff8a7a>도발당함 — {taunter.data.unitName}만 노릴 수 있다</color>";
            descText.text = desc;
        }

        private int FirstUsable()
        {
            for (int i = 0; i < skills.Count; i++) if (BattleSimulator.CanUseNow(actor, skills[i])) return i;
            return skills.Count > 0 ? 0 : -1;
        }

        private static string RowText(RowRestriction r) =>
            r == RowRestriction.FrontOnly ? "전열 전용" : r == RowRestriction.BackOnly ? "후열 전용" : "어디서나";

        /// <summary>스킬의 대상 방식을 수동 모드 기준으로 한 줄로.</summary>
        public static string TargetHint(ActiveSkillData s)
        {
            string t;
            if (s.hitsWholeRow) t = s.wholeRowBackFirst ? "후열 전체" : "전열 전체";
            else if (s.hitsLine) t = "고른 적의 가로줄 (전열 + 후열)";
            else switch (s.targetRule)
            {
                case TargetRule.HighestMaxHp: t = "아무 적 1명"; break;
                case TargetRule.StatusFirst:  t = "기절 · 도발 걸린 적 우선"; break;
                case TargetRule.BackFirst:    t = "후열 적 1명"; break;
                default:                      t = "전열 적 1명"; break;
            }
            if (s.hitCount > 1) t += $" · {s.hitCount}번 공격";
            return t;
        }

        // ── 대상 표시 · 마우스 ─────────────────────────────

        private BattleUnit UnitUnderMouse()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return null;
            Vector2 sp = mouse.position.ReadValue();
            var wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
            foreach (var u in candidates)
                if (u.IsAlive && views.TryGetValue(u, out var v) && v.ContainsPoint(wp)) return u;
            return null;
        }

        private void UpdateTargetMarkers(BattleUnit over)
        {
            var hit = over != null && selected >= 0 ? sim.PreviewTargets(actor, skills[selected], over) : null;
            foreach (var u in candidates)
                if (views.TryGetValue(u, out var v)) v.SetTargetMarker(u.IsAlive ? 1 : 0);
            if (hit != null)
                foreach (var u in hit)
                    if (u.IsAlive && views.TryGetValue(u, out var v)) v.SetTargetMarker(2);
        }

        private void ClearMarkers()
        {
            if (views == null) return;
            foreach (var v in views.Values) if (v != null) v.SetTargetMarker(0);
        }
    }
}
