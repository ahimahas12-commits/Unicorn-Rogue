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
    ///   배치 (12-21): 안 왼쪽 = 차례인 아군 그림 · 이름 · HP, 안 오른쪽 끝 = 겨눈 적 그림 · 이름 · HP,
    ///   가운데 = 스킬 [1] [2] [3] 가로 + [회유] [방어], 그 아래 설명 (자리 점 · 수치 · 예상 피해 · 효과 · 특징) / 전리품.
    ///   바깥 위 왼쪽 = 아군 버프 · 디버프 네모, 바깥 위 오른쪽 = 겨눈 적의 네모.
    ///   명중 · 치명 · 예상 피해 = 전장의 겨눈 적 바로 아래 작은 창 (대상을 바꾸면 따라감).
    ///   1) 차례인 아군 발밑에 꺽쇠 → 스킬에 마우스를 올리거나 키보드 커서를 두면 설명 카드
    ///   2) 스킬을 고르면 (클릭 또는 키보드 1 · 2 · 3) 고를 수 있는 적 발밑에 빨간 꺽쇠가 깜빡임
    ///   3) 적을 클릭하면 결정. 오른쪽 클릭 · Esc · Backspace · [뒤로] = 스킬 다시 고르기
    /// 키보드: 스킬 ←→ (얇은 테두리 = 커서) + 스페이스/엔터 → 대상 ↑↓(위·가운데·아래) ←→(전열·후열) + 스페이스/엔터
    /// 스킬 3개 오른쪽에 [회유] (PR 리더, 키 4) · [방어] (모든 유닛, 키 5, 늘 오른쪽 끝, 12-22). 가로 한 줄이라 ←→로 모두 오간다 (12-21).
    /// [방어]는 고른 뒤 스페이스/엔터 (또는 한 번 더 클릭)로 결정.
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

        [Header("차례인 유닛 (명령 칸 바깥 왼쪽 위, 빌드 스크립트가 연결)")]
        public GameObject actorRoot;
        public Image actorPortrait;
        public Text actorName;
        public Text actorHpText;
        [Tooltip("HP 막대 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform actorHpFill;
        public Text actorStatusText;
        [Tooltip("걸린 상태 네모 (HP 바 위와 같은 한 글자 + 색, 12-20)")]
        public GameObject[] actorChips;
        public Image[] actorChipImages;
        public Text[] actorChipTexts;
        [Tooltip("아군 네모를 담은 칸 (명령 칸 바깥 왼쪽 위, 네모가 하나도 없으면 숨김)")]
        public GameObject actorChipRoot;

        [Header("겨눈 적 (명령 칸 바깥 오른쪽 위, 12-20). 명중 · 피해 줄(previewText)도 이 칸 안에")]
        public GameObject targetRoot;
        public Image targetPortrait;
        public Text targetName;
        public Text targetHpText;
        [Tooltip("HP 막대 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform targetHpFill;
        [Tooltip("HP 아래: 예상 피해 (12-24)")]
        public Text targetDamageText;
        [Tooltip("예상 피해 왼쪽: 실제 명중률 (12-25)")]
        public Text targetHitText;
        [Tooltip("명중률 아래: 맞았을 때 디버프가 걸릴 확률 (한 줄에 하나, 12-25)")]
        public Text targetStatusText;
        [Tooltip("그 아래: 피해가 늘거나 줄어든 이유 (한 줄에 하나)")]
        public Text targetDamageNotes;
        [Tooltip("겨눈 적이 없을 때 오른쪽 칸 안내 글")]
        public Text targetEmptyText;
        [Tooltip("겨눈 적의 걸린 상태 네모 (명령 칸 바깥 오른쪽 위, 12-21)")]
        public GameObject targetChipRoot;
        public GameObject[] targetChips;
        public Image[] targetChipImages;
        public Text[] targetChipTexts;
        [Tooltip("겨눈 적 바로 아래 작은 창 (명중 · 치명 · 예상 피해, previewText가 안에 있음)")]
        public RectTransform aimPopup;
        [Tooltip("작은 창 위 끝을 유닛 칸 중심에서 얼마나 아래에 둘까 (월드 단위)")]
        public float aimPopupDrop = 1.45f;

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
        [Tooltip("효과 줄 (기절 · 표식 … 색 글자). 비어 있으면 설명 칸 맨 위에 함께 적는다 (12-22)")]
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

        [Header("회유 (PR 모드, 리더 차례에만, GDD 19장 · 빌드 스크립트가 연결)")]
        public Button persuadeButton;
        public Text persuadeLabel;
        public Outline persuadeCursor;
        public Color persuadeColor = new Color(0.22f, 0.45f, 0.32f, 0.95f);

        [Header("방어 (모든 유닛의 기본 명령, 12-21 · 빌드 스크립트가 연결)")]
        public Button defendButton;
        public Text defendLabel;
        public Outline defendCursor;
        public Color defendColor = new Color(0.3f, 0.42f, 0.55f, 0.95f);

        [Header("색")]
        public Color normalColor = new Color(0.25f, 0.3f, 0.4f, 0.95f);
        public Color selectedColor = new Color(0.85f, 0.55f, 0.2f, 1f);
        public Color disabledColor = new Color(0.2f, 0.2f, 0.22f, 0.9f);

        /// <summary>고른 스킬 · 대상 (Choose가 끝난 뒤). Cancelled면 둘 다 무시하고 규칙대로.</summary>
        public ActiveSkillData ChosenSkill { get; private set; }
        public BattleUnit ChosenTarget { get; private set; }
        /// <summary>도중에 자동 모드로 바뀌는 등으로 고르지 않고 끝남.</summary>
        public bool Cancelled { get; private set; }
        /// <summary>[회유]를 골랐다 (ChosenTarget = 회유할 적, ChosenSkill = null).</summary>
        public bool ChosenPersuade { get; private set; }
        /// <summary>이번 차례에 [회유]를 보일까 (컨트롤러가 Choose 전에 정한다: PR 모드 · 리더 차례)</summary>
        public bool PersuadeAllowed { get; set; }
        /// <summary>[방어]를 골랐다 (차례를 넘기고 다음 행동까지 받는 피해 −50%, ChosenSkill · ChosenTarget = null).</summary>
        public bool ChosenDefend { get; private set; }

        /// <summary>[회유]의 버튼 번호 (스킬 1~3 다음, 키보드 4, 12-22 순서 바꿈)</summary>
        public const int PersuadeIndex = 3;
        /// <summary>[방어]의 버튼 번호 (맨 오른쪽, 키보드 5)</summary>
        public const int DefendIndex = 4;
        public const string DefendLabel = "방어 <size=16><color=#bbbbbb>[5]</color></size>";
        public const string PersuadeLabel = "회유 <size=16><color=#bbbbbb>[4]</color></size>";

        private static bool IsPersuade(int i) => i == PersuadeIndex;
        private static bool IsDefend(int i) => i == DefendIndex;
        /// <summary>스킬 오른쪽 세로 칸 (방어 · 회유)인가</summary>
        private static bool IsSide(int i) => IsDefend(i) || IsPersuade(i);

        /// <summary>지금 고를 수 있는 버튼인가 (스킬: 열이 맞음 · 방어: 늘 · 회유: 이번 차례에 허락됨)</summary>
        private bool Usable(int i) =>
            IsDefend(i) ? actor != null
            : IsPersuade(i) ? PersuadeAllowed : i >= 0 && i < skills.Count && BattleSimulator.CanUseNow(actor, skills[i]);

        /// <summary>마우스를 올린 버튼 번호가 실제 있는 버튼인가</summary>
        private bool ValidIndex(int i) => i >= 0 && (i < skills.Count || IsDefend(i) || (IsPersuade(i) && PersuadeAllowed));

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

        private static BattleCommandPanel choosingPanel;
        /// <summary>지금 화면에서 플레이어가 아군의 기술 · 대상을 고르는 중인가 (연출 중 · 다른 창이 떠 있으면 아님).</summary>
        public static bool PlayerChoosing =>
            choosingPanel != null && choosingPanel.IsChoosing && !choosingPanel.Paused && choosingPanel.gameObject.activeInHierarchy;

        private bool paused;
        private int resumeFrame = -1;
        /// <summary>고르는 중에 다른 창 (편성 보기)이 떠 있다: 그동안 키보드 · 마우스를 읽지 않는다 (12-22).</summary>
        public bool Paused
        {
            get => paused;
            set
            {
                if (paused && !value) resumeFrame = Time.frameCount; // 창을 닫은 그 키 · 클릭이 여기까지 읽히지 않게
                paused = value;
            }
        }

        // ── 버튼 (빌드 스크립트가 연결) ──────────────────────

        public void OnClickSkill(int i) { pendingPick = i; }

        /// <summary>[회유] 버튼</summary>
        public void OnClickPersuade() { pendingPick = PersuadeIndex; }

        /// <summary>[방어] 버튼 (한 번 = 고르기, 고른 상태에서 한 번 더 = 결정)</summary>
        public void OnClickDefend() { pendingPick = DefendIndex; }

        /// <summary>[전리품] 버튼 (오른쪽 버튼 줄, 12-22): 그 위 작은 전리품 창을 켜고 끈다.</summary>
        public void OnClickLoot()
        {
            lootOpen = !lootOpen;
            UpdateRight();
        }

        private bool lootOpen;

        /// <summary>기술 설명 = 고르는 중에만. 전리품 창 = [전리품] 버튼으로 따로 켜고 끈다 (12-22).</summary>
        private void UpdateRight()
        {
            if (card != null) card.SetActive(IsChoosing && hasCard);
            if (lootRoot != null) lootRoot.SetActive(lootOpen);
            if (lootButton != null) lootButton.gameObject.SetActive(true);
            if (lootButtonLabel != null) lootButtonLabel.text = lootOpen ? "전리품 닫기" : "전리품";
        }

        private bool hasCard;
        public void OnClickBack() => backRequested = true;

        public void OnHoverSkill(int i)
        {
            hovered = i;
            // 마우스를 올린 스킬로 키보드 커서도 옮긴다 (못 쓰는 스킬은 설명만)
            if (IsChoosing && selected < 0 && Usable(i))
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
            int i = ValidIndex(hovered) ? hovered : cursor;
            if (!Usable(i)) return;
            if (IsDefend(i)) return; // 방어: 노리는 적 없음
            if (IsPersuade(i)) { ShowPersuadeAll(); return; }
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
            ShowTarget(null);
            SetTargetLine("");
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
            ChosenPersuade = false;
            ChosenDefend = false;
            Cancelled = false;
            abortRequested = false;
            backRequested = false;
            pendingPick = -1;
            hovered = -1;
            selected = -1;
            IsChoosing = true;
            choosingPanel = this;
            Paused = false;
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
            ShowActor(actor, true);
            ShowTarget(null);
            RefreshDesc();
            PreviewSkillTargets();

            while (true)
            {
                if (abortRequested || sim.IsOver || !actor.IsAlive)
                {
                    Cancelled = true;
                    break;
                }

                // 편성 보기 창이 떠 있는 동안은 기다리기만
                if (Paused || Time.frameCount <= resumeFrame)
                {
                    pendingPick = -1;
                    backRequested = false;
                    yield return null;
                    continue;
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
                    if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) pendingPick = PersuadeIndex;
                    if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) pendingPick = DefendIndex;
                    if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) backRequested = true;
                    confirm = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                    if (selected < 0)
                    {
                        // 버튼이 가로 한 줄 (12-21): ←→ 로 스킬 → 회유 → 방어 (↑↓도 같게)
                        if (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) MoveSkillCursor(-1);
                        if (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) MoveSkillCursor(1);
                        if (confirm && cursor >= 0) pendingPick = cursor;
                    }
                    else if (IsDefend(selected))
                    {
                        // 방어를 고른 상태: 스페이스 · 엔터 = 결정
                        if (confirm) { ChosenDefend = true; break; }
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
                    // 방어를 고른 상태에서 한 번 더 (클릭 · 키 5) = 결정
                    if (IsDefend(p) && IsDefend(selected)) { ChosenDefend = true; break; }
                    if (Usable(p))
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

                if (selected >= 0 && !IsDefend(selected))
                {
                    var over = UnitUnderMouse();
                    // 마우스를 움직여 대상 위에 올리면 커서도 그쪽으로
                    Vector2 mp = mouse != null ? mouse.position.ReadValue() : lastMouse;
                    if (over != null && (mp - lastMouse).sqrMagnitude > 4f) targetCursor = over;
                    lastMouse = mp;
                    if (targetCursor != null && !candidates.Contains(targetCursor)) targetCursor = null;
                    UpdateTargetMarkers(targetCursor);
                    if (over != null && mouse != null && mouse.leftButton.wasPressedThisFrame && TryChoose(over)) break;
                    if (confirm && targetCursor != null && TryChoose(targetCursor)) break;
                }
                yield return null;
            }

            ClearMarkers();
            ClearPreviews();
            if (views.TryGetValue(actor, out var av2)) av2.SetTurnMarker(false);
            IsChoosing = false;
            // 고른 뒤 연출이 끝날 때까지 어둡게 잠근다 (고른 스킬은 강조한 채로)
            int chosen = ChosenDefend ? DefendIndex : ChosenPersuade ? PersuadeIndex : ChosenSkill != null ? skills.IndexOf(ChosenSkill) : -1;
            ShowIdleInner(actor, chosen);
        }

        /// <summary>대상을 골랐다: 스킬이면 그대로, 회유면 회유할 수 있는 적일 때만 (아니면 false = 계속 고르기).</summary>
        private bool TryChoose(BattleUnit t)
        {
            if (t == null) return false;
            if (IsPersuade(selected))
            {
                if (Persuasion.Chance(actor, t) < 0) return false;
                ChosenPersuade = true;
                ChosenSkill = null;
                ChosenTarget = t;
                return true;
            }
            if (selected < 0 || selected >= skills.Count) return false;
            ChosenSkill = skills[selected];
            ChosenTarget = t;
            if (t.team != actor.team) actor.lastManualTarget = t; // 다음 차례에 같은 적을 먼저 겨눈다 (12-21)
            return true;
        }

        // ── 회유 (GDD 19장) ─────────────────────────────────

        /// <summary>살아 있는 적 전부: 유닛 밑에 '회유 45%' / '회유 불가', 회유할 수 있는 적만 꺽쇠.</summary>
        private void ShowPersuadeAll()
        {
            ClearPreviews();
            if (sim == null || views == null) return;
            foreach (var u in sim.units)
            {
                if (u.team == actor.team || !u.IsAlive || !views.TryGetValue(u, out var v)) continue;
                int c = Persuasion.Chance(actor, u);
                v.ShowPersuade(c >= 0 ? $"회유 {c}%" : "회유 불가", c >= 0 ? new Color(0.5f, 1f, 0.6f) : new Color(0.65f, 0.65f, 0.68f));
                v.SetTargetMarker(c >= 0 ? 1 : 0);
            }
        }

        /// <summary>회유 대상 고르는 중: 커서가 있는 적 정보 칸 + 확률 줄.</summary>
        private void UpdatePersuadeMarkers(BattleUnit over)
        {
            ShowPersuadeAll();
            if (over == null) { SetTargetLine(""); ShowTarget(null); return; }
            int c = Persuasion.Chance(actor, over);
            if (c >= 0 && views.TryGetValue(over, out var v)) v.SetTargetMarker(2);
            ShowTarget(over);
            SetTargetLine(c >= 0
                ? $"회유 확률 <color=#7dff8a>{c}%</color>\n<size=17><color=#aaaaaa>대화의 답에 따라 ±25%p</color></size>"
                : $"<color=#ff8a7a>{Persuasion.Blocked(actor, over)}</color>");
        }

        /// <summary>지금 회유할 수 있는 적이 하나라도 있나.</summary>
        private bool AnyPersuadable()
        {
            if (sim == null || actor == null) return false;
            foreach (var u in sim.units)
                if (u.team != actor.team && u.IsAlive && Persuasion.Chance(actor, u) >= 0) return true;
            return false;
        }

        /// <summary>[회유] 설명 카드.</summary>
        private void FillPersuadeCard()
        {
            hasCard = card != null && IsChoosing;
            UpdateRight();
            string desc = "리더가 달려가 적 하나를 설득한다. 적의 질문에 답을 고르면 확률이 바뀐다.\n"
                + "<color=#aaaaaa>HP가 적을수록 · 리더보다 레벨이 낮을수록 · 무너졌으면 잘 넘어온다. (Lv이 리더보다 높으면 1마다 −10%p)</color>";
            if (Persuasion.BossBattle) desc += "\n<color=#ff8a7a>보스전에서는 회유할 수 없다</color>";
            else if (!AnyPersuadable()) desc += "\n<color=#ff8a7a>지금 회유할 수 있는 적이 없다 (장수뿐)</color>";
            if (titleText != null) titleText.text = "회유";
            if (descText != null) descText.text = desc;
            if (!hasCard) return;
            if (cardName != null) cardName.text = "회유  <size=20><color=#bbbbbb>[4]</color></size>";
            if (useDots != null) foreach (var d in useDots) if (d != null) d.color = useDotColor;
            if (targetDots != null) foreach (var d in targetDots) if (d != null) d.color = targetDotColor;
            SetText(cardTargetValue, Label("대상") + "<color=#9fd0ff>아무 적 1명 (장수 제외)</color>");
            SetText(cardDamage, "");
            SetText(cardPower, "");
            SetText(cardAccuracy, "");
            SetText(cardCrit, "");
            SetCardBody("<color=#7dff8a>성공</color> 그 적이 대기 칸으로 · 사기 +1   <color=#ff8a7a>실패</color> 사기 −1", desc);
            if (selected < 0) { SetTargetLine(""); ShowTarget(null); }
        }

        /// <summary>[방어] 설명 카드 (12-21).</summary>
        private void FillDefendCard()
        {
            hasCard = card != null && IsChoosing;
            UpdateRight();
            string desc = $"이번 차례를 넘기고, 다음 자기 차례가 올 때까지 받는 피해 −{BattleSimulator.DefendDamageCutPercent}%.\n버팀칸을 {BattleSimulator.DefendBreakRecover}칸 회복하고, 방어하는 동안 공격받아도 버팀칸이 깎이지 않는다.\n"
                + "<color=#aaaaaa>리더 차례까지 기다려 회유하고 싶을 때 · 적의 큰 공격에 대비할 때.</color>";
            if (IsDefend(selected) && IsChoosing) desc += "\n<color=#ffd27a>스페이스 · 엔터 (또는 한 번 더 클릭): 방어 (Esc: 뒤로)</color>";
            if (titleText != null) titleText.text = "방어";
            if (descText != null) descText.text = desc;
            if (!hasCard) return;
            if (cardName != null) cardName.text = "방어  <size=20><color=#bbbbbb>[5]</color></size>";
            if (useDots != null) foreach (var d in useDots) if (d != null) d.color = useDotColor;
            if (targetDots != null) foreach (var d in targetDots) if (d != null) d.color = offDotColor;
            SetText(cardTargetValue, Label("대상") + "<color=#9fd0ff>자신</color>");
            SetText(cardDamage, "");
            SetText(cardPower, "");
            SetText(cardAccuracy, "");
            SetText(cardCrit, "");
            SetCardBody($"<color=#7dd87d>받는 피해 −{BattleSimulator.DefendDamageCutPercent}%</color> (다음 행동까지)", desc);
            SetTargetLine("");
            ShowTarget(null);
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
                if (persuadeButton != null) persuadeButton.gameObject.SetActive(false);
                if (defendButton != null) defendButton.gameObject.SetActive(false);
                if (backButton != null) backButton.gameObject.SetActive(false);
                if (titleText != null) titleText.text = "";
                if (descText != null) descText.text = "<color=#bbbbbb>진행 중…</color>";
            }
            else
            {
                ShowSkillButtons();
                if (backButton != null) backButton.gameObject.SetActive(false);
                RefreshDesc();
            }
            SetTargetLine("");
            // 연출 중: 아군 칸은 (어둡게) 그 유닛을 보여주고, 바깥 위 네모 칸 · 겨눈 적은 숨긴다 (전장을 가리지 않게, 12-21)
            ShowActor(unit, false);
            ShowTarget(null);
            hasCard = false; // 연출 중에는 설명을 닫고 전리품을 보인다
            UpdateRight();
        }

        // ── 왼쪽: 차례인 유닛 · 오른쪽: 전리품 ──────────────────

        /// <summary>왼쪽 칸: 차례인 유닛 그림 · 이름 · HP (null = 숨김). chips = 바깥 위 버프 · 디버프 네모도 보일까.</summary>
        private void ShowActor(BattleUnit u, bool chips)
        {
            if (actorRoot != null) actorRoot.SetActive(u != null);
            if (u == null || !chips) { if (actorChipRoot != null) actorChipRoot.SetActive(false); }
            if (u == null) return;
            if (actorPortrait != null)
            {
                var f = u.data.idleFrames;
                actorPortrait.sprite = f != null && f.Length > 0 ? f[0] : null;
                actorPortrait.enabled = actorPortrait.sprite != null;
            }
            int alv = u.member != null ? u.member.level : u.level;
            if (actorName != null) actorName.text = u.DisplayName + $" <size=18><color=#cccccc>Lv{alv}</color></size>";
            if (actorHpText != null) actorHpText.text = $"HP {u.hp} / {u.maxHp}";
            if (actorHpFill != null) actorHpFill.localScale = new Vector3(Mathf.Clamp01(u.HpRatio), 1f, 1f);
            if (actorStatusText != null) actorStatusText.text = UnitSlotView.StatusShort(u);
            // 상태 네모: 그 유닛 HP 바 위 네모를 그대로 옮겨 온다 (명령 칸 바깥 왼쪽 위)
            if (chips) CopyChips(u, actorChipRoot, actorChips, actorChipImages, actorChipTexts);
        }

        /// <summary>유닛 HP 바 위 상태 네모를 명령 칸 바깥 네모 칸으로 옮긴다. 하나도 없으면 칸을 숨긴다.</summary>
        private void CopyChips(BattleUnit u, GameObject root, GameObject[] roots, Image[] images, Text[] texts)
        {
            bool any = false;
            if (roots != null)
            {
                if (u != null && views != null && views.TryGetValue(u, out var v) && v != null) v.CopyChipsTo(roots, images, texts);
                else foreach (var c in roots) if (c != null) c.SetActive(false);
                foreach (var c in roots) if (c != null && c.activeSelf) { any = true; break; }
            }
            if (root != null) root.SetActive(any);
        }

        /// <summary>오른쪽 끝 칸: 겨눈 적 그림 · 이름 · HP (null = 숨김) + 바깥 오른쪽 위 네모. 명중 · 피해 창은 SetTargetLine이 켠다.</summary>
        private void ShowTarget(BattleUnit u)
        {
            aimUnit = u;
            if (targetRoot != null) targetRoot.SetActive(u != null);
            if (targetEmptyText != null) targetEmptyText.gameObject.SetActive(u == null && IsChoosing);
            CopyChips(u, targetChipRoot, targetChips, targetChipImages, targetChipTexts);
            SetText(targetDamageText, "");
            SetText(targetDamageNotes, "");
            SetText(targetHitText, "");
            SetText(targetStatusText, "");
            if (u == null) return;
            if (targetPortrait != null)
            {
                var f = u.data.idleFrames;
                targetPortrait.sprite = f != null && f.Length > 0 ? f[0] : null;
                targetPortrait.enabled = targetPortrait.sprite != null;
                // 적은 왼쪽을 본다
                var sc = targetPortrait.rectTransform.localScale;
                sc.x = u.team == Team.Enemy ? -Mathf.Abs(sc.x) : Mathf.Abs(sc.x);
                targetPortrait.rectTransform.localScale = sc;
            }
            int lv = u.member != null ? u.member.level : u.level;
            if (targetName != null) targetName.text = u.DisplayName + $" <size=18><color=#cccccc>Lv{lv}</color></size>";
            if (targetHpText != null) targetHpText.text = $"HP {u.hp} / {u.maxHp}";
            if (targetHpFill != null) targetHpFill.localScale = new Vector3(Mathf.Clamp01(u.HpRatio), 1f, 1f);
        }

        /// <summary>겨눈 적 칸: 첫 줄 예상 피해, 그 아래 피해가 늘거나 줄어든 이유 ("가드 2회 +6").</summary>
        private void ShowTargetDamage(BattleSimulator.AttackPreview p)
        {
            if (p.damage <= 0) return;
            SetText(targetDamageText, Label("예상 피해") + $"<color=#ff8a7a>{p.damage}</color>");
            if (p.notes == null) return;
            var lines = new List<string>();
            foreach (var n in p.notes)
                lines.Add($"{n.label}  " + (n.amount > 0 ? $"<color=#ffd27a>+{n.amount}</color>" : $"<color=#8fb4ff>−{-n.amount}</color>"));
            SetText(targetDamageNotes, string.Join("\n", lines));
        }

        /// <summary>겨눈 적 칸 왼쪽: 실제 명중률, 그 아래 맞았을 때 디버프가 걸릴 확률 (12-25).</summary>
        private void ShowTargetHit(BattleSimulator.AttackPreview p, List<(string label, int chance)> chances)
        {
            SetText(targetHitText, Label("명중") + $"{p.hitChance}%");
            var lines = new List<string>();
            foreach (var c in chances) lines.Add($"<color=#c9a0ff>{c.label}</color>  {c.chance}%");
            SetText(targetStatusText, string.Join("\n", lines));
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
            SetTargetLine("");
            gameObject.SetActive(false);
        }

        // ── 겨눈 적 아래 작은 창 (12-21) ───────────────────────

        private BattleUnit aimUnit;
        private Canvas uiCanvas;

        private void LateUpdate() => PlaceAimPopup();

        /// <summary>작은 창을 전장의 겨눈 적 바로 아래로 옮긴다 (그 적의 월드 위치 → 화면 → 이 캔버스).</summary>
        private void PlaceAimPopup()
        {
            if (aimPopup == null || !aimPopup.gameObject.activeSelf || aimUnit == null || views == null) return;
            if (!views.TryGetValue(aimUnit, out var v) || v == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (uiCanvas == null) uiCanvas = aimPopup.GetComponentInParent<Canvas>();
            var parentRect = aimPopup.parent as RectTransform;
            if (parentRect == null) return;
            Camera uiCam = uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? uiCanvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, v.transform.position + Vector3.down * aimPopupDrop);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screen, uiCam, out var local))
                aimPopup.localPosition = new Vector3(local.x, local.y, 0f);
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
                ShowTarget(null);
                return;
            }
            var skill = skills[selected];
            if (skill.targetsAlly)
            {
                // 아군에게 쓰는 기술 (12-22): 예상 회복 · 풀릴 디버프
                ShowTarget(over);
                int heal = Mathf.Min(Mathf.RoundToInt(actor.maxHp * skill.healTargetBySelfHpPercent / 100f * sim.Land.HealFactor), over.maxHp - over.hp);
                string aid = heal > 0 ? $"회복 <color=#66e080>+{heal}</color>" : "<color=#aaaaaa>HP 가득</color>";
                if (skill.cleanseCount > 0 && over.debuffOrder.Count > 0)
                    aid += $"\n<color=#ffd27a>{BattleUnit.DebuffName(over.debuffOrder[0])} 해제</color>";
                SetTargetLine(aid);
                return;
            }
            BattleSimulator.AttackPreview main = default;
            bool hasMain = false;
            foreach (var u in hit)
            {
                if (!u.IsAlive || !views.TryGetValue(u, out var v)) continue;
                var p = sim.PreviewAttack(actor, skill, u);
                v.ShowPreview(p.damage);
                if (u == over || !hasMain) { main = p; hasMain = true; }
            }
            if (!hasMain) { SetTargetLine(""); ShowTarget(null); return; }
            ShowTarget(over);
            ShowTargetDamage(main);
            ShowTargetHit(main, sim.StatusChances(actor, skill, over));
            if (main.damage > 0) SetText(cardDamage, Label("예상 피해") + $"<color=#ff8a7a>{main.damage}</color>"); // 설명 칸도 겨눈 적 기준으로
            // 겨눈 적 아래 작은 창 (12-21): 1줄 명중 · 치명 / 2줄 버팀칸 · 처치 가능 (예상 피해는 오른쪽 적 칸, 12-24)
            string line = $"명중 {main.hitChance}%  ·  치명 {main.critChance}%";
            var extra = new List<string>();
            if (main.damage > 0 && targetDamageText == null) extra.Add($"피해 <color=#ff8a7a>{main.damage}</color>");
            if (main.breakChip > 0) extra.Add($"<color=#ffb347>버팀칸 −{main.breakChip}</color>");
            if (main.canKill) extra.Add("<color=#ff6a5a>처치 가능</color>");
            if (extra.Count > 0) line += "\n" + string.Join("  ·  ", extra);
            SetTargetLine(line);
        }

        private void SetTargetLine(string line)
        {
            if (previewText != null) previewText.text = line;
            bool aim = !string.IsNullOrEmpty(line);
            if (aimPopup != null)
            {
                aimPopup.gameObject.SetActive(aim && aimUnit != null);
                PlaceAimPopup();
            }
            if (cardTarget != null)
            {
                cardTarget.text = line;
                cardTarget.gameObject.SetActive(aim);
            }
            // 예전 배치 (카드 안 '그 적 기준' 줄)일 때만 효과 · 설명 자리를 빌린다. 12-20부터는 바깥 적 정보 칸에 있어 설명은 그대로
            bool inCard = cardTarget != null;
            if (cardStats != null) cardStats.gameObject.SetActive(!(aim && inCard));
            if (cardDesc != null) cardDesc.gameObject.SetActive(!(aim && inCard));
        }

        private void SelectSkill(int i)
        {
            selected = i;
            ClearMarkers();
            if (IsDefend(i))
            {
                // 방어: 노리는 적 없음 → 스페이스 · 엔터로 결정
                candidates = new List<BattleUnit>();
                targetCursor = null;
                ShowSkillButtons();
                RefreshDesc();
                if (backButton != null) backButton.gameObject.SetActive(true);
                UpdatePreview(null, null);
                return;
            }
            if (IsPersuade(i))
            {
                // 회유: 살아 있는 적 전부 (회유할 수 없는 적은 고를 수 없게 '회유 불가'만 보임)
                candidates = new List<BattleUnit>();
                foreach (var u in sim.units) if (u.team != actor.team && u.IsAlive) candidates.Add(u);
            }
            else candidates = i >= 0 ? sim.SelectableTargets(actor, skills[i]) : new List<BattleUnit>();
            // 대상 커서 처음 자리: 자동 모드였다면 노렸을 적 (회유는 회유할 수 있는 첫 적)
            targetCursor = null;
            if (IsPersuade(i))
            {
                // 회유: 확률이 가장 높은 적. 회유할 수 있는 적이 없어도 첫 적에 커서를 둬서 안 되는 이유를 보여준다 (12-21)
                int best = -1;
                foreach (var u in candidates)
                {
                    int c = Persuasion.Chance(actor, u);
                    if (c > best) { best = c; targetCursor = u; }
                }
                if (targetCursor == null && candidates.Count > 0) targetCursor = candidates[0];
            }
            else if (i >= 0 && candidates.Count > 0)
            {
                // 지난번에 고른 적이 아직 살아 있고 이 스킬로 노릴 수 있으면 그 적 (12-21), 아니면 자동 모드였다면 노렸을 적
                var last = actor.lastManualTarget;
                if (last != null && last.IsAlive && candidates.Contains(last)) targetCursor = last;
                else
                {
                    var auto = sim.AutoTarget(actor, skills[i]);
                    targetCursor = auto != null && candidates.Contains(auto) ? auto : candidates[0];
                }
            }
            ShowSkillButtons();
            RefreshDesc();
            if (backButton != null) backButton.gameObject.SetActive(i >= 0);
            if (i >= 0) UpdateTargetMarkers(targetCursor);
            else { UpdatePreview(null, null); PreviewSkillTargets(); } // 스킬 고르기로 돌아오면 다시 미리 보기
        }

        /// <summary>
        /// 스킬 커서를 위(-1) · 아래(+1)로. 지금 있는 칸 (왼쪽 스킬 칸 / 오른쪽 방어 · 회유 칸) 안에서만 움직인다.
        /// 못 쓰는 스킬은 건너뛰고, 끝에서는 반대쪽으로 돈다.
        /// </summary>
        private void MoveSkillCursor(int dir)
        {
            // 12-21: 가로 한 줄 전체 (쓸 수 있는 스킬 → 회유 → 방어)
            var pos = SkillColumn();
            pos.AddRange(SideColumn());
            if (pos.Count == 0) return;
            int k = pos.IndexOf(cursor);
            k = k < 0 ? 0 : (k + dir + pos.Count) % pos.Count;
            cursor = pos[k];
            hovered = -1;
            ShowSkillButtons();
            RefreshDesc();
            PreviewSkillTargets();
        }

        private List<int> SkillColumn()
        {
            var pos = new List<int>();
            for (int i = 0; i < skills.Count; i++) if (Usable(i)) pos.Add(i);
            return pos;
        }

        private List<int> SideColumn()
        {
            var pos = new List<int>();
            if (PersuadeAllowed) pos.Add(PersuadeIndex);
            pos.Add(DefendIndex);
            return pos;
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
                    string why = BattleSimulator.TauntBlocks(actor, skills[i]) ? "도발당함" : RowText(skills[i].usableRow);
                    string tag = usable ? "" : $"\n<size=16>({why})</size>";
                    skillLabels[i].text = $"<size=16><color=#bbbbbb>[{i + 1}]</color></size> {skills[i].skillName}{tag}";
                    skillLabels[i].color = usable ? Color.white : new Color(0.55f, 0.55f, 0.55f);
                }
            }
            if (defendButton != null)
            {
                bool show = actor != null && (IsChoosing || IsDefend(selected));
                defendButton.gameObject.SetActive(show);
                if (show)
                {
                    defendButton.interactable = true;
                    var dimg = defendButton.GetComponent<Image>();
                    if (dimg != null) dimg.color = IsDefend(selected) ? selectedColor : defendColor;
                    if (defendCursor != null) defendCursor.enabled = IsDefend(selected >= 0 ? selected : cursor);
                }
            }
            if (persuadeButton != null)
            {
                bool show = PersuadeAllowed && actor != null && (IsChoosing || IsPersuade(selected));
                persuadeButton.gameObject.SetActive(show);
                if (show)
                {
                    persuadeButton.interactable = true;
                    var pimg = persuadeButton.GetComponent<Image>();
                    if (pimg != null) pimg.color = IsPersuade(selected) ? selectedColor : persuadeColor;
                    if (persuadeCursor != null) persuadeCursor.enabled = IsPersuade(selected >= 0 ? selected : cursor);
                    // 회유할 수 있는 적이 하나도 없으면 버튼에 알려 준다 (12-21)
                    if (persuadeLabel != null) persuadeLabel.text = AnyPersuadable() ? PersuadeLabel : $"회유\n<size=15><color=#ffb0a0>{(Persuasion.BossBattle ? "보스전" : "대상 없음")}</color></size>";
                }
            }
            if (backButton != null) backButton.gameObject.SetActive(selected >= 0);
        }

        private void RefreshDesc()
        {
            if (actor == null) return;
            var taunter = actor.tauntedBy != null && actor.tauntedBy.IsAlive ? actor.tauntedBy : null;

            // 위: 스킬 이름 크게 · 아래: 설명 (차례 안내 줄은 없음 — 발밑 꺽쇠와 머리 위 ▼로 보여준다)
            int show = selected >= 0 ? selected : ValidIndex(hovered) ? hovered : cursor >= 0 ? cursor : FirstUsable();
            if (IsPersuade(show) && PersuadeAllowed) { FillPersuadeCard(); return; }
            if (IsDefend(show)) { FillDefendCard(); return; }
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
            if (taunter != null && !s.hitsWholeRow) desc += $"\n<color=#ff8a7a>도발당함 — {taunter.DisplayName}만 노릴 수 있다</color>";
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
            if (cardName != null) cardName.text = s.skillName + (usable ? "" : $"  <size=20><color=#ff8a7a>({(BattleSimulator.TauntBlocks(actor, s) ? "도발당함" : RowText(s.usableRow))})</color></size>");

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
                if (s.targetsAlly) { tf = tb = false; }
                else if (s.hitsWholeRow) { tf = !s.wholeRowBackFirst; tb = s.wholeRowBackFirst; }
                else if (s.hitsLine || s.targetRule == TargetRule.HighestMaxHp || s.targetRule == TargetRule.AnyRow || s.targetRule == TargetRule.StatusFirst
                         || s.targetRule == TargetRule.LowHpInfantryFirst) { tf = tb = true; }
                else if (s.targetRule == TargetRule.BackFirst) { tf = false; tb = true; }
                else { tf = true; tb = false; }
                targetDots[0].color = tf ? targetDotColor : offDotColor;
                targetDots[1].color = tb ? targetDotColor : offDotColor;
            }

            // 수치: 레이블은 작게 회색, 값은 크게 색 (한눈에 값만 보이게)
            SetText(cardTargetValue, Label("대상") + $"<color=#9fd0ff>{TargetHint(s)}</color>");
            bool attack = s.physicalPower > 0;
            string range = attack ? BestDamage(s) : "";
            SetText(cardDamage, range.Length > 0 ? Label("예상 피해") + $"<color=#ff8a7a>{range}</color>" : "");
            SetText(cardPower, attack ? Label("위력") + $"{s.physicalPower}{(s.targetDefenseDamagePercent > 0 && s.targetDefensePowerCap > 0 ? "~" + s.targetDefensePowerCap : "")}%" + (s.hitCount > 1 ? $" <color=#ffd27a>×{s.hitCount}</color>" : "") : "");
            SetText(cardAccuracy, attack ? Label("명중") + $"{s.accuracyMultiplier}%" : "");
            SetText(cardCrit, s.critBonus != 0 ? Label("치명") + $"<color=#ffd27a>{(s.critBonus > 0 ? "+" : "")}{s.critBonus}%p</color>" : "");
            var sb = new System.Text.StringBuilder();
            // 효과 (색 글자)
            var fx = new List<string>();
            if (s.heavyBreak) fx.Add("<color=#ffb347>강타</color> 약점이면 버팀칸 −2");
            if (s.stunChance > 0) fx.Add($"<color=#f2cc33>기절</color> {s.stunChance}%");
            if (s.taunt) fx.Add($"<color=#e6504a>도발</color> {s.tauntChance}%");
            if (s.markChance > 0) fx.Add($"<color=#b366f2>표식</color> {s.markChance}%");
            if (s.bindChance > 0) fx.Add($"<color=#e08a3c>묶임</color> {s.bindChance}%");
            if (s.delayChance > 0) fx.Add($"<color=#f2cc33>지연</color> {s.delayChance}%");
            if (s.attackDownOnHit > 0) fx.Add($"<color=#4d8cf2>공격↓</color> {s.attackDownOnHit}%");
            if (s.accuracyDownOnHit > 0) fx.Add($"<color=#4d8cf2>명중↓</color> {s.accuracyDownOnHit}%p" + (s.accuracyDownChance < 100 ? $" ({s.accuracyDownChance}% 확률)" : ""));
            if (s.speedDownOnHit > 0) fx.Add($"<color=#4d8cf2>속도↓</color> {s.speedDownOnHit}%");
            if (s.defenseIgnorePercent > 0) fx.Add(s.defenseIgnorePercent >= 100 ? "<color=#73d9ff>관통</color>" : $"방어 무시 {s.defenseIgnorePercent}%");
            if (s.targetDefenseDamagePercent > 0) fx.Add("적 방어가 높을수록 <color=#ff8a7a>위력↑</color>");
            if (s.unguardable) fx.Add("가드 무효");
            if (s.guardBreakChance > 0) fx.Add($"<color=#4d8cf2>가드 불가</color> {s.guardBreakChance}%");
            if (s.extendDebuffChance > 0) fx.Add($"디버프 연장 {s.extendDebuffChance}%");
            if (s.healTargetBySelfHpPercent > 0) fx.Add($"<color=#66e080>{HealTier.Describe(s.healTargetBySelfHpPercent)}</color>");
            if (s.cleanseCount > 0) fx.Add($"<color=#66e080>디버프 제거</color> {s.cleanseCount}개");
            if (s.healLowestBySelfHpPercent > 0) fx.Add($"<color=#66e080>아군 {HealTier.Describe(s.healLowestBySelfHpPercent)}</color>");
            if (s.healOnKillPercent > 0) fx.Add($"<color=#66e080>처치 시 회복</color> {s.healOnKillPercent}%");
            if (s.defenseUpAfterAttack > 0) fx.Add($"<color=#66e080>공격 후 자신 방어↑</color> {s.defenseUpAfterAttack}%");
            if (s.evasionUpAfterAttack > 0) fx.Add($"<color=#66e080>공격 후 자신 회피↑</color> +{s.evasionUpAfterAttack}");
            if (fx.Count > 0) sb.Append(string.Join("   ", fx));
            // 설명은 줄을 나누지 않고 이어 적는다 (칸이 낮아 줄 수를 아낀다, 12-22)
            string d = CardDescription(s);
            if (taunter != null && !s.hitsWholeRow) d += $"\n<color=#ff8a7a>도발당함 — {taunter.DisplayName}만 노릴 수 있다</color>";
            SetCardBody(sb.ToString().TrimEnd('\n'), d);
            if (selected < 0) { SetTargetLine(""); ShowTarget(null); }
        }

        /// <summary>카드용 설명: 위에 숫자 · 효과 글자로 이미 나오는 문장은 뺀다 (12-23 배율 · 강타, 12-24 효과 문장까지).</summary>
        private static string CardDescription(ActiveSkillData s)
        {
            var keep = new List<string>();
            foreach (var line in (s.description ?? "").Split('\n'))
                if (!line.StartsWith("공격 배율 ") && !line.StartsWith("명중 배율 ") && !line.StartsWith("강타: "))
                    foreach (var part in System.Text.RegularExpressions.Regex.Split(line, @"(?<=\.)\s+"))
                        if (part.Length > 0 && !ShownAsEffect(s, part)) keep.Add(part);
            return string.Join(" ", keep);
        }

        /// <summary>이 문장이 효과 줄 (기절 30%, 가드 무효 …)에 이미 나온 내용인가.</summary>
        private static bool ShownAsEffect(ActiveSkillData s, string t)
        {
            bool Has(bool on, params string[] words)
            {
                if (on) foreach (var w in words) if (t.Contains(w)) return true;
                return false;
            }
            return Has(s.stunChance > 0, "확률로 기절")
                || Has(s.taunt, "확률로 도발")
                || Has(s.markChance > 0, "표식을 건다")
                || Has(s.bindChance > 0, "확률로 묶")
                || Has(s.delayChance > 0, "지연된다", "반드시 지연")
                || Has(s.attackDownOnHit > 0, "공격 -")
                || Has(s.accuracyDownOnHit > 0, "명중률 -")
                || Has(s.speedDownOnHit > 0, "속도 -")
                || Has(s.defenseIgnorePercent > 0, "방어를")
                || Has(s.unguardable, "가드당하지", "가드를 무시")
                || Has(s.guardBreakChance > 0, "가드 불가")
                || Has(s.extendDebuffChance > 0, "디버프마다")
                || Has(s.healOnKillPercent > 0, "회복한다")
                || Has(s.defenseUpAfterAttack > 0, "동안 방어 +")
                || Has(s.evasionUpAfterAttack > 0, "동안 회피 +")
                || (s.critBonus != 0 && t.StartsWith("치명"));
        }

        /// <summary>카드 아래쪽: 효과 줄 + 설명. 효과 칸이 따로 없으면 설명 칸에 함께 적는다 (효과가 없을 때 빈 줄이 남지 않게).</summary>
        private void SetCardBody(string effects, string desc)
        {
            if (cardStats != null) cardStats.text = effects;
            else if (!string.IsNullOrEmpty(effects)) desc = $"<color=#ffffff>{effects}</color>\n{desc}";
            if (cardDesc != null) cardDesc.text = desc;
        }

        /// <summary>작고 어두운 레이블 (뒤에 오는 값과 구분).</summary>
        private static string Label(string label) => $"<size=17><color=#8f93a0>{label}</color></size> ";

        private static void SetText(Text t, string value)
        {
            if (t == null) return;
            t.text = value;
            t.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }

        /// <summary>고를 수 있는 적들 중 가장 큰 예상 피해 (12-24, 전에는 "1~31"처럼 범위). 없으면 "".</summary>
        private string BestDamage(ActiveSkillData s)
        {
            if (sim == null || actor == null || !BattleSimulator.CanUseNow(actor, s)) return "";
            int best = 0;
            foreach (var u in sim.SelectableTargets(actor, s))
            {
                if (!u.IsAlive) continue;
                best = Mathf.Max(best, sim.PreviewAttack(actor, s, u).damage);
            }
            return best > 0 ? best.ToString() : "";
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
            if (s.targetsAlly) t = "아군 1명 (자신 포함)";
            else if (s.hitsWholeRow) t = s.wholeRowBackFirst ? "후열 전체" : "전열 전체";
            else if (s.hitsLine) t = "고른 적의 가로줄 (전열 + 후열)";
            else switch (s.targetRule)
            {
                case TargetRule.HighestMaxHp: t = "아무 적 1명"; break;
                case TargetRule.StatusFirst:  t = "무너짐 · 기절 · 도발 걸린 적 우선"; break;
                case TargetRule.BackFirst:    t = "후열 적 1명"; break;
                case TargetRule.BoundFirst:   t = "전열 적 · 묶인 적 1명"; break;
                case TargetRule.AnyRow:       t = "아무 적 1명"; break;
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
            if (IsPersuade(selected)) { UpdatePersuadeMarkers(over); return; }
            if (IsDefend(selected)) { UpdatePreview(null, null); return; }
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
