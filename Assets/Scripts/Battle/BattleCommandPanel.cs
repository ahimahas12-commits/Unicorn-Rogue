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
    ///   배치 (12-18, 다키스트 던전처럼): 왼쪽 = 차례인 유닛 그림 · 이름 · HP · 상태, 가운데 = 스킬 [1] [2] [3],
    ///   오른쪽 절반 = 전리품 칸. 스킬 설명은 스킬 버튼 위에 뜨는 카드 (이름 · 자리 점 · 수치 · 예상 피해 · 효과 · 특징 한 줄).
    ///   1) 차례인 아군 발밑에 꺽쇠 → 스킬에 마우스를 올리거나 키보드 커서를 두면 설명 카드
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
        [Tooltip("연출 중에는 명령 칸 전체를 어둡게 하고 입력을 막는다 (GDD 18.1)")]
        public CanvasGroup group;
        [Tooltip("대상을 고를 때 예상: 명중 · 피해 · 치명 · 버팀칸 (GDD 18.2)")]
        public Text previewText;
        [Tooltip("연출 중 어둡게 할 때의 투명도")]
        public float idleAlpha = 0.4f;

        [Header("차례인 유닛 (왼쪽, 빌드 스크립트가 연결)")]
        public GameObject actorRoot;
        public Image actorPortrait;
        public Text actorName;
        public Text actorHpText;
        [Tooltip("HP 막대 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform actorHpFill;
        public Text actorStatusText;

        [Header("전리품 (오른쪽 절반, [전리품] 버튼을 눌렀을 때만 — 연출 중에도 보임)")]
        public GameObject lootRoot;
        public Text lootText;
        public Button lootButton;
        public Text lootButtonLabel;

        [Header("스킬 설명 (명령 칸 오른쪽 절반, 빌드 스크립트가 연결)")]
        public GameObject card;
        public Text cardName;
        [Tooltip("쓰는 자리 점: 0 = 후열, 1 = 전열 (화면 왼쪽부터)")]
        public Image[] useDots;
        [Tooltip("노리는 자리 점: 0 = 적 전열, 1 = 적 후열")]
        public Image[] targetDots;
        [Tooltip("효과 줄 (기절 · 표식 … 색 글자)")]
        public Text cardStats;
        [Tooltip("대상 (레이블 작게 회색 + 값 크게 색)")]
        public Text cardTargetValue;
        public Text cardDamage;
        public Text cardPower;
        public Text cardAccuracy;
        public Text cardCrit;
        [Tooltip("대상을 골랐을 때: 그 적에게 명중 · 피해 · 치명")]
        public Text cardTarget;
        public Text cardDesc;
        public Color useDotColor = new Color(1f, 0.85f, 0.3f, 1f);
        public Color targetDotColor = new Color(1f, 0.35f, 0.3f, 1f);
        public Color offDotColor = new Color(0.3f, 0.3f, 0.34f, 1f);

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

        public void OnClickSkill(int i) { lootOpen = false; pendingPick = i; }

        /// <summary>[전리품] 버튼: 오른쪽 절반을 전리품 ↔ 기술 설명으로 바꾼다.</summary>
        public void OnClickLoot()
        {
            lootOpen = !lootOpen;
            UpdateRight();
        }

        private bool lootOpen;

        /// <summary>오른쪽 절반: 고르는 중이면 기술 설명 (전리품 버튼을 눌렀으면 전리품), 연출 중이면 전리품.</summary>
        private void UpdateRight()
        {
            bool showCard = IsChoosing && !lootOpen && hasCard;
            if (card != null) card.SetActive(showCard);
            if (lootRoot != null) lootRoot.SetActive(!showCard);
            if (lootButton != null) lootButton.gameObject.SetActive(IsChoosing);
            if (lootButtonLabel != null) lootButtonLabel.text = lootOpen ? "기술" : "전리품";
        }

        private bool hasCard;
        public void OnClickBack() => backRequested = true;

        public void OnHoverSkill(int i)
        {
            hovered = i;
            if (lootOpen && IsChoosing) { lootOpen = false; UpdateRight(); }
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
            ClearPreviews();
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
            lootOpen = false;
            IsChoosing = true;
            gameObject.SetActive(true);
            SetLocked(false);
            if (previewText != null) previewText.text = "";

            skills.Clear();
            skills.AddRange(BattleSimulator.ManualSkills(actor));
            // 키보드 커서: 자동 모드였다면 골랐을 기술 (없으면 쓸 수 있는 첫 스킬)
            cursor = skills.IndexOf(sim.ChooseSkill(actor, false, out _));
            if (cursor < 0 || !BattleSimulator.CanUseNow(actor, skills[cursor])) cursor = FirstUsable();
            targetCursor = null;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            ShowSkillButtons();
            if (views.TryGetValue(actor, out var av)) av.SetTurnMarker(true);
            ShowActor(actor);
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
            ClearPreviews();
            if (views.TryGetValue(actor, out var av2)) av2.SetTurnMarker(false);
            IsChoosing = false;
            // 고른 뒤 연출이 끝날 때까지 어둡게 잠근다 (고른 스킬은 강조한 채로)
            int chosen = ChosenSkill != null ? skills.IndexOf(ChosenSkill) : -1;
            ShowIdleInner(actor, chosen);
        }

        // ── 연출 중 잠금 (GDD 18.1) ─────────────────────────

        private void SetLocked(bool locked)
        {
            if (group == null)
            {
                if (skillButtons != null) foreach (var b in skillButtons) if (b != null && locked) b.interactable = false;
                return;
            }
            group.alpha = locked ? idleAlpha : 1f;
            group.interactable = !locked;
            group.blocksRaycasts = !locked;
        }

        /// <summary>연출 중: 명령 칸을 어둡게 잠가 둔다. unit = 마지막으로 고른 아군 (없으면 빈 칸).</summary>
        public void ShowIdle(BattleUnit unit)
        {
            if (IsChoosing) return;
            ShowIdleInner(unit, -1);
        }

        private void ShowIdleInner(BattleUnit unit, int highlight)
        {
            gameObject.SetActive(true);
            SetLocked(true);
            actor = unit;
            skills.Clear();
            if (unit != null) skills.AddRange(BattleSimulator.ManualSkills(unit));
            selected = highlight;
            hovered = -1;
            cursor = -1;
            if (unit == null)
            {
                foreach (var b in skillButtons) if (b != null) b.gameObject.SetActive(false);
                if (backButton != null) backButton.gameObject.SetActive(false);
                if (titleText != null) titleText.text = "";
                if (descText != null) descText.text = "<color=#bbbbbb>진행 중…</color>";
                ShowActor(null);
            }
            else
            {
                ShowSkillButtons();
                if (backButton != null) backButton.gameObject.SetActive(false);
                RefreshDesc();
            }
            if (previewText != null) previewText.text = "";
            hasCard = false; // 연출 중에는 설명을 닫고 전리품을 보인다
            UpdateRight();
        }

        // ── 왼쪽: 차례인 유닛 · 오른쪽: 전리품 ──────────────────

        /// <summary>왼쪽 칸: 차례인 유닛 그림 · 이름 · HP · 걸린 상태 (null = 숨김).</summary>
        private void ShowActor(BattleUnit u)
        {
            if (actorRoot != null) actorRoot.SetActive(u != null);
            if (u == null) return;
            if (actorPortrait != null)
            {
                var f = u.data.idleFrames;
                actorPortrait.sprite = f != null && f.Length > 0 ? f[0] : null;
                actorPortrait.enabled = actorPortrait.sprite != null;
            }
            if (actorName != null) actorName.text = (u.IsLeader ? "★" : "") + u.data.unitName;
            if (actorHpText != null) actorHpText.text = $"HP {u.hp} / {u.maxHp}";
            if (actorHpFill != null) actorHpFill.localScale = new Vector3(Mathf.Clamp01(u.HpRatio), 1f, 1f);
            if (actorStatusText != null) actorStatusText.text = UnitSlotView.StatusShort(u);
        }

        /// <summary>오른쪽 전리품 칸 글 (컨트롤러가 전투를 시작할 때 넣는다).</summary>
        public void SetLoot(string text)
        {
            if (lootText != null) lootText.text = text;
        }

        /// <summary>명령 칸을 닫는다 (자동 모드 · 전투 끝).</summary>
        public void Hide()
        {
            if (IsChoosing) Abort();
            ClearPreviews();
            gameObject.SetActive(false);
        }

        // ── 예상 피해 (GDD 18.2) ─────────────────────────────

        private void ClearPreviews()
        {
            if (views == null) return;
            foreach (var v in views.Values) if (v != null) v.ClearPreview();
        }

        /// <summary>대상 커서가 있는 적 기준: 맞을 적마다 HP 바에 예상 피해 · 해골, 아래 줄에 명중 · 피해 · 치명 · 버팀칸.</summary>
        private void UpdatePreview(BattleUnit over, List<BattleUnit> hit)
        {
            ClearPreviews();
            if (over == null || selected < 0 || hit == null)
            {
                SetTargetLine("");
                return;
            }
            var skill = skills[selected];
            BattleSimulator.AttackPreview main = default;
            bool hasMain = false;
            foreach (var u in hit)
            {
                if (!u.IsAlive || !views.TryGetValue(u, out var v)) continue;
                var p = sim.PreviewAttack(actor, skill, u);
                v.ShowPreview(p.damage);
                if (u == over || !hasMain) { main = p; hasMain = true; }
            }
            if (!hasMain) { SetTargetLine(""); return; }
            string line = $"<color=#ffd27a>{over.data.unitName}에게</color>  명중 {main.hitChance}%";
            if (main.damage > 0) line += $" · 피해 <color=#ff8a7a>{main.damage}</color>";
            line += $" · 치명 {main.critChance}%";
            if (main.breakChip > 0) line += $"\n<color=#ffb347>버팀칸 −{main.breakChip} (약점)</color>";
            if (main.canKill) line += (main.breakChip > 0 ? " · " : "\n") + "<color=#ff6a5a>처치 가능</color>";
            SetTargetLine(line);
        }

        private void SetTargetLine(string line)
        {
            if (previewText != null) previewText.text = line;
            bool aim = !string.IsNullOrEmpty(line);
            if (cardTarget != null)
            {
                cardTarget.text = line;
                cardTarget.gameObject.SetActive(aim);
            }
            // 적을 겨눌 때는 그 적 기준 줄이 효과 · 설명 자리를 쓴다
            if (cardStats != null) cardStats.gameObject.SetActive(!aim);
            if (cardDesc != null) cardDesc.gameObject.SetActive(!aim);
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
            else { UpdatePreview(null, null); PreviewSkillTargets(); } // 스킬 고르기로 돌아오면 다시 미리 보기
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
                    skillLabels[i].text = $"[{i + 1}] {skills[i].skillName}{tag}";
                    skillLabels[i].color = usable ? Color.white : new Color(0.55f, 0.55f, 0.55f);
                }
            }
            if (backButton != null) backButton.gameObject.SetActive(selected >= 0);
        }

        private void RefreshDesc()
        {
            if (actor == null) return;
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive ? actor.tauntedBy : null;

            // 위: 스킬 이름 크게 · 아래: 설명 (차례 안내 줄은 없음 — 발밑 꺽쇠와 머리 위 ▼로 보여준다)
            int show = selected >= 0 ? selected : hovered >= 0 && hovered < skills.Count ? hovered : cursor >= 0 ? cursor : FirstUsable();
            if (show < 0 || show >= skills.Count)
            {
                if (titleText != null) titleText.text = "";
                if (descText != null) descText.text = "";
                hasCard = false;
                UpdateRight();
                return;
            }
            var s = skills[show];
            FillCard(s, taunter);
            string row = s.usableRow == RowRestriction.Any ? "" : $"  <size=24><color=#bbbbbb>[{RowText(s.usableRow)}]</color></size>";
            if (titleText != null) titleText.text = $"{s.skillName}{row}";
            if (descText == null) return;
            string desc = $"{s.description}\n<color=#9fd0ff>대상: {TargetHint(s)}</color>";
            if (taunter != null && !s.hitsWholeRow) desc += $"\n<color=#ff8a7a>도발당함 — {taunter.data.unitName}만 노릴 수 있다</color>";
            if (selected >= 0 && IsChoosing) desc += "\n<color=#ffd27a>적을 고르세요 (Esc: 뒤로)</color>";
            descText.text = desc;
        }

        // ── 스킬 설명 카드 (12-18) ─────────────────────────

        /// <summary>
        /// 카드: 이름 (노랑) · 자리 점 (쓰는 자리 노랑 / 노리는 자리 빨강) · 수치 (명중 · 위력 · 치명) · 예상 피해 범위
        /// · 효과 (색 글자 + 확률) · 맨 아래 회색 한 줄 (그 기술만의 특징). 고르는 중일 때만 보인다.
        /// </summary>
        private void FillCard(ActiveSkillData s, BattleUnit taunter)
        {
            hasCard = card != null && IsChoosing;
            UpdateRight();
            if (!hasCard) return;
            bool usable = BattleSimulator.CanUseNow(actor, s);
            if (cardName != null) cardName.text = s.skillName + (usable ? "" : $"  <size=20><color=#ff8a7a>({RowText(s.usableRow)})</color></size>");

            // 쓰는 자리 (후열 · 전열)
            if (useDots != null && useDots.Length >= 2)
            {
                useDots[0].color = s.usableRow != RowRestriction.FrontOnly ? useDotColor : offDotColor;
                useDots[1].color = s.usableRow != RowRestriction.BackOnly ? useDotColor : offDotColor;
            }
            // 노리는 자리 (적 전열 · 후열)
            if (targetDots != null && targetDots.Length >= 2)
            {
                bool tf, tb;
                if (s.hitsWholeRow) { tf = !s.wholeRowBackFirst; tb = s.wholeRowBackFirst; }
                else if (s.hitsLine || s.targetRule == TargetRule.HighestMaxHp || s.targetRule == TargetRule.StatusFirst
                         || s.targetRule == TargetRule.LowHpInfantryFirst) { tf = tb = true; }
                else if (s.targetRule == TargetRule.BackFirst) { tf = false; tb = true; }
                else { tf = true; tb = false; }
                targetDots[0].color = tf ? targetDotColor : offDotColor;
                targetDots[1].color = tb ? targetDotColor : offDotColor;
            }

            // 수치: 레이블은 작게 회색, 값은 크게 색 (한눈에 값만 보이게)
            SetText(cardTargetValue, Label("대상") + $"<color=#9fd0ff>{TargetHint(s)}</color>");
            bool attack = s.physicalPower > 0;
            string range = attack ? DamageRange(s) : "";
            SetText(cardDamage, range.Length > 0 ? Label("예상 피해") + $"<color=#ff8a7a>{range}</color>" : "");
            SetText(cardPower, attack ? Label("위력") + $"{s.physicalPower}%" + (s.hitCount > 1 ? $" <color=#ffd27a>×{s.hitCount}</color>" : "") : "");
            SetText(cardAccuracy, attack ? Label("명중") + $"{s.accuracyMultiplier}%" : "");
            SetText(cardCrit, s.critBonus != 0 ? Label("치명") + $"<color=#ffd27a>{(s.critBonus > 0 ? "+" : "")}{s.critBonus}%p</color>" : "");
            var sb = new System.Text.StringBuilder();
            // 효과 (색 글자)
            var fx = new List<string>();
            if (s.heavyBreak) fx.Add("<color=#ffb347>강타</color> 약점이면 버팀칸 −2");
            if (s.stunChance > 0) fx.Add($"<color=#f2cc33>기절</color> {s.stunChance}%");
            if (s.taunt) fx.Add($"<color=#e6504a>도발</color> {s.tauntChance}%");
            if (s.markChance > 0) fx.Add($"<color=#b366f2>표식</color> {s.markChance}%");
            if (s.attackDownOnHit > 0) fx.Add($"<color=#4d8cf2>공격↓</color> {s.attackDownOnHit}%");
            if (s.accuracyDownOnHit > 0) fx.Add($"<color=#4d8cf2>명중↓</color> {s.accuracyDownOnHit}");
            if (s.speedDownOnHit > 0) fx.Add($"<color=#4d8cf2>속도↓</color> {s.speedDownOnHit}%");
            if (s.defenseIgnorePercent > 0) fx.Add($"방어 무시 {s.defenseIgnorePercent}%");
            if (s.extendDebuffChance > 0) fx.Add($"디버프 연장 {s.extendDebuffChance}%");
            if (s.healOnKillPercent > 0) fx.Add($"<color=#66e080>처치 시 회복</color> {s.healOnKillPercent}%");
            bool timed = s.stunChance > 0 || s.taunt || s.markChance > 0 || s.attackDownOnHit > 0 || s.accuracyDownOnHit > 0 || s.speedDownOnHit > 0;
            if (fx.Count > 0) sb.Append(string.Join("   ", fx));
            if (timed) sb.Append("  <color=#aaaaaa>(걸리면 다음 행동까지)</color>");
            if (cardStats != null) cardStats.text = sb.ToString().TrimEnd('\n');

            if (cardDesc != null)
            {
                string d = s.description;
                if (taunter != null && !s.hitsWholeRow) d += $"\n<color=#ff8a7a>도발당함 — {taunter.data.unitName}만 노릴 수 있다</color>";
                if (selected >= 0) d += "\n<color=#ffd27a>적을 고르세요 (Esc: 뒤로)</color>";
                cardDesc.text = d;
            }
            if (selected < 0) SetTargetLine("");
        }

        /// <summary>작고 어두운 레이블 (뒤에 오는 값과 구분).</summary>
        private static string Label(string label) => $"<size=17><color=#8f93a0>{label}</color></size> ";

        private static void SetText(Text t, string value)
        {
            if (t == null) return;
            t.text = value;
            t.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }

        /// <summary>고를 수 있는 적들 기준 예상 피해 범위 ("30~45", 한 명이면 "34"). 없으면 "".</summary>
        private string DamageRange(ActiveSkillData s)
        {
            if (sim == null || actor == null || !BattleSimulator.CanUseNow(actor, s)) return "";
            int lo = int.MaxValue, hi = 0;
            foreach (var u in sim.SelectableTargets(actor, s))
            {
                if (!u.IsAlive) continue;
                int d = sim.PreviewAttack(actor, s, u).damage;
                lo = Mathf.Min(lo, d);
                hi = Mathf.Max(hi, d);
            }
            if (lo == int.MaxValue) return "";
            return lo == hi ? lo.ToString() : $"{lo}~{hi}";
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
                case TargetRule.StatusFirst:  t = "무너짐 · 기절 · 도발 걸린 적 우선"; break;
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
            UpdatePreview(over, hit);
        }

        private void ClearMarkers()
        {
            if (views == null) return;
            foreach (var v in views.Values) if (v != null) v.SetTargetMarker(0);
        }
    }
}
