using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 수동 모드의 명령 칸 (12-27 카드 모양, GDD 12.22). 상자 없이 화면 아래에 뜬다. 오브젝트는 빌드 스크립트가 만든다.
    ///   왼쪽 = 차례인 아군의 큰 그림 · 이름 · 기력 구슬, 가운데 = 기술 카드 3장, 그 오른쪽 = [회유] (리더만) · [방어] 카드.
    ///   카드에 마우스를 잠깐 올려 두면 (또는 ←→로 옮기고 잠깐 두면) 카드 위에 자세한 설명.
    ///   전장: 지금 기술이 닿지 않는 적은 어둡게, 겨눈 적은 빛 + 화살 + 옆에 큰 예상 피해. 겨눈 적에게 잠깐 머물면 (또는 Tab) 자세한 수치.
    ///   1) 카드 고르기 (클릭 또는 키보드 1 · 2 · 3) → 2) 빨간 고리가 켜진 적 고르기. 오른쪽 클릭 · Esc · Backspace · [뒤로] = 다시 고르기
    /// 키보드: 스킬 ←→ (흰 테두리 = 커서) + 스페이스/엔터 → 대상 ↑↓(위·가운데·아래) ←→(전열·후열) + 스페이스/엔터
    /// 스킬 3개 오른쪽에 [회유] (PR 리더, 키 4) · [방어] (모든 유닛, 키 5, 늘 오른쪽 끝, 12-22). 가로 한 줄이라 ←→로 모두 오간다 (12-21).
    /// [방어]는 고른 뒤 스페이스/엔터 (또는 한 번 더 클릭)로 결정.
    /// 리더가 아닌 유닛은 [회유] 자리에 [교대] (키 R, 12-27): 누르면 기술 카드 자리에 대기 유닛 카드가 뜨고, 하나를 고르면 바로 교대.
    /// </summary>
    public class BattleCommandPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("기술 카드 3장 · [회유] · [방어] 카드")]
        public SkillCardView[] skillCards;
        public SkillCardView persuadeCard;
        public SkillCardView defendCard;
        public SkillCardView swapCard;
        [Tooltip("[교대]를 고르면 기술 카드 자리에 뜨는 대기 유닛 카드")]
        public BenchCardView[] benchCards;
        [Tooltip("[방어] 카드 자리: 회유 · 교대 카드가 없을 때 / 있을 때 (늘 맨 오른쪽)")]
        public Vector2 defendAlone;
        public Vector2 defendBeside;
        [Tooltip("기술 그림이 없을 때 쓰는 무기 그림 (WeaponType 순서: 검 · 창 · 활 · 도끼)")]
        public Sprite[] weaponIcons;
        public Button backButton;
        [Tooltip("연출 중에는 명령 칸 전체를 어둡게 하고 입력을 막는다 (GDD 18.1)")]
        public CanvasGroup group;
        [Tooltip("연출 중 어둡게 할 때의 투명도")]
        public float idleAlpha = 0.4f;
        [Tooltip("명령 칸이 보이는 동안 숨길 대화 · 기록 상자")]
        public GameObject hideWhileOpen;
        [Tooltip("차례인 유닛에서 겨눈 적까지 바닥 화살 (전장)")]
        public AimArrow aimArrow;

        [Header("차례인 유닛 (왼쪽 아래, 빌드 스크립트가 연결)")]
        public GameObject actorRoot;
        [Tooltip("큰 그림 (움직임). 말 탄 유닛은 키가 커서 더 내리고 조금 줄인다")]
        public UIFrameAnimator actorPicture;
        public Vector2 actorPicturePosition;
        public float actorPictureSize = 1200f;
        public Vector2 cavalryPicturePosition;
        public float cavalryPictureSize = 1100f;
        public Text actorName;
        [Tooltip("기력 구슬 3개 (왼쪽부터)")]
        public Image[] actorEnergyPips;
        [Tooltip("글자에 쓰는 기력 색 · 빈 구슬 색")]
        public Color energyColor = new Color(0.4f, 0.82f, 1f, 1f);
        public Color energyEmptyColor = new Color(0.25f, 0.27f, 0.32f, 1f);

        [Header("자세히 (마우스를 잠깐 올려 두면)")]
        [Tooltip("몇 초 머물면 뜨나")]
        public float detailDelay = 0.5f;
        [Tooltip("겨눈 적 자세히 창 (HP · 치명 · 디버프 확률 · 피해 이유). 세로 자리는 겨눈 적을 따라간다")]
        public RectTransform targetBox;
        public Text targetName;
        public Text targetDetail;
        [Tooltip("창 위 끝을 유닛 칸 중심에서 얼마나 아래에 둘까 (월드 단위)")]
        public float targetBoxDrop = 0.82f;
        [Tooltip("창 아래 끝이 화면 아래에서 이보다 내려가지 않는다 (카드 · 버튼을 가리지 않게)")]
        public float targetBoxFloor = 290f;

        [Header("전리품 (오른쪽 절반, [전리품] 버튼을 눌렀을 때만 — 연출 중에도 보임)")]
        public GameObject lootRoot;
        public Text lootText;
        public Button lootButton;
        public Text lootButtonLabel;

        [Header("기술 설명 창 (카드 위에 뜬다, 빌드 스크립트가 연결)")]
        public RectTransform card;
        [Tooltip("설명 창이 화면 밖으로 나가지 않는 가운데 자리의 범위 (왼쪽 · 오른쪽)")]
        public Vector2 cardRangeX;
        [Tooltip("쓰는 자리 점: 0 = 후열, 1 = 전열 (화면 왼쪽부터)")]
        public Image[] useDots;
        [Tooltip("노리는 자리 점: 0 = 적 전열, 1 = 적 후열")]
        public Image[] targetDots;
        [Tooltip("대상 (레이블 작게 회색 + 값 크게 색)")]
        public Text cardTargetValue;
        public Text cardDamage;
        public Text cardPower;
        public Text cardAccuracy;
        public Text cardCrit;
        public Text cardDesc;
        public Color useDotColor = new Color(1f, 0.85f, 0.3f, 1f);
        public Color targetDotColor = new Color(1f, 0.35f, 0.3f, 1f);
        public Color offDotColor = new Color(0.3f, 0.3f, 0.34f, 1f);

        [Header("회유 (GDD 19장)")]
        public Color persuadeAimColor = new Color(0.5f, 1f, 0.6f, 1f);
        public Color blockedTextColor = new Color(1f, 0.55f, 0.48f, 1f);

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

        /// <summary>교대로 들어올 수 있는 대기 유닛 (컨트롤러가 Choose 전에 정한다. null = 이번 차례에 [교대]를 보이지 않음: 리더 차례 등)</summary>
        public List<SquadMember> SwapBench { get; set; }
        /// <summary>[교대]로 고른 대기 유닛 (없으면 null). ChosenSkill · ChosenTarget = null.</summary>
        public SquadMember ChosenSwap { get; private set; }

        /// <summary>[회유]의 버튼 번호 (스킬 1~3 다음, 키보드 4, 12-22 순서 바꿈)</summary>
        public const int PersuadeIndex = 3;
        /// <summary>[방어]의 버튼 번호 (맨 오른쪽, 키보드 5)</summary>
        public const int DefendIndex = 4;
        /// <summary>[교대]의 버튼 번호 (키보드 R, 회유 자리)</summary>
        public const int SwapIndex = 5;

        private static bool IsPersuade(int i) => i == PersuadeIndex;
        private static bool IsDefend(int i) => i == DefendIndex;
        private static bool IsSwap(int i) => i == SwapIndex;
        /// <summary>적을 겨누지 않는 명령 (방어 · 교대)</summary>
        private static bool NoTarget(int i) => IsDefend(i) || IsSwap(i);

        /// <summary>지금 고를 수 있는 버튼인가 (스킬: 열이 맞음 · 방어: 늘 · 회유: 이번 차례에 허락됨)</summary>
        private bool Usable(int i) =>
            IsDefend(i) ? actor != null
            : IsSwap(i) ? SwapBench != null && SwapBlocked() == ""
            : IsPersuade(i) ? PersuadeAllowed : i >= 0 && i < skills.Count && BattleSimulator.CanUseNow(actor, skills[i]);

        /// <summary>마우스를 올린 버튼 번호가 실제 있는 버튼인가</summary>
        private bool ValidIndex(int i) => i >= 0 && (i < skills.Count || IsDefend(i) || (IsPersuade(i) && PersuadeAllowed) || (IsSwap(i) && SwapBench != null));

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

        /// <summary>[교대] 버튼</summary>
        public void OnClickSwap() { pendingPick = SwapIndex; }

        /// <summary>대기 유닛 카드를 눌렀다 = 바로 교대</summary>
        public void OnClickBench(int i) { benchPick = i; }

        /// <summary>대기 유닛 카드에 마우스를 올렸다: 커서를 옮긴다</summary>
        public void OnHoverBench(int i)
        {
            if (!IsChoosing || !IsSwap(selected) || !BenchUsable(i)) return;
            benchCursor = i;
            ShowCards();
        }

        /// <summary>[전리품] 버튼 (오른쪽 버튼 줄, 12-22): 그 위 작은 전리품 창을 켜고 끈다.</summary>
        public void OnClickLoot()
        {
            lootOpen = !lootOpen;
            UpdateLoot();
        }

        private bool lootOpen;

        /// <summary>전리품 창 = [전리품] 버튼으로 켜고 끈다 (12-22).</summary>
        private void UpdateLoot()
        {
            if (lootRoot != null) lootRoot.SetActive(lootOpen);
            if (lootButton != null) lootButton.gameObject.SetActive(true);
            if (lootButtonLabel != null) lootButtonLabel.text = lootOpen ? "전리품 닫기" : "전리품";
        }

        public void OnClickBack() => backRequested = true;

        public void OnHoverSkill(int i)
        {
            hovered = i;
            detailSince = Time.unscaledTime;
            browsing = false;
            // 마우스를 올린 스킬로 키보드 커서도 옮긴다 (못 쓰는 스킬은 설명만)
            if (!IsChoosing || selected >= 0) return;
            if (Usable(i))
            {
                cursor = i;
                ShowCards();
            }
            PreviewSkillTargets();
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
            if (NoTarget(i)) return; // 방어 · 교대: 노리는 적 없음
            if (IsPersuade(i)) { ShowPersuadeAll(); return; }
            foreach (var u in sim.SelectableTargets(actor, skills[i]))
                if (u.IsAlive && views.TryGetValue(u, out var v)) v.SetTargetMarker(1);
            ShowBlocked(skills[i]);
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
            HideDetails();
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
            ChosenSwap = null;
            benchPick = benchCursor = -1;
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
            HideDetails();
            browsing = false;

            skills.Clear();
            skills.AddRange(BattleSimulator.ManualSkills(actor));
            // 키보드 커서: 자동 모드였다면 골랐을 기술 (없으면 쓸 수 있는 첫 스킬)
            cursor = skills.IndexOf(sim.ChooseSkill(actor, false, out _));
            if (cursor < 0 || !BattleSimulator.CanUseNow(actor, skills[cursor])) cursor = FirstUsable();
            targetCursor = null;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            ShowCards();
            if (views.TryGetValue(actor, out var av)) av.SetTurnMarker(true);
            ShowActor(actor);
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
                    HideDetails();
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
                    int digit = -1;
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) digit = 0;
                    if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) digit = 1;
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) digit = 2;
                    if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) digit = PersuadeIndex;
                    if (digit >= 0) { if (IsSwap(selected)) benchPick = digit; else pendingPick = digit; } // 교대 중에는 1~4 = 대기 유닛
                    if (kb.rKey.wasPressedThisFrame) pendingPick = SwapIndex;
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
                    else if (IsSwap(selected))
                    {
                        if (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) MoveBenchCursor(-1);
                        if (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) MoveBenchCursor(1);
                        if (confirm) benchPick = benchCursor;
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

                if (benchPick >= 0)
                {
                    int b = benchPick;
                    benchPick = -1;
                    if (IsSwap(selected) && BenchUsable(b)) { ChosenSwap = SwapBench[b]; break; }
                }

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

                if (selected >= 0 && !NoTarget(selected))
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
                UpdateDetails();
                yield return null;
            }

            ClearMarkers();
            ClearPreviews();
            HideDetails();
            if (views.TryGetValue(actor, out var av2)) av2.SetTurnMarker(false);
            IsChoosing = false;
            // 고른 뒤 연출이 끝날 때까지 어둡게 잠근다 (고른 스킬은 강조한 채로)
            int chosen = ChosenDefend ? DefendIndex : ChosenSwap != null ? SwapIndex : ChosenPersuade ? PersuadeIndex : ChosenSkill != null ? skills.IndexOf(ChosenSkill) : -1;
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

        /// <summary>회유 대상 고르는 중: 커서가 있는 적 옆에 확률을 크게.</summary>
        private void UpdatePersuadeMarkers(BattleUnit over)
        {
            ShowPersuadeAll();
            if (over == null || !views.TryGetValue(over, out var v)) return;
            int c = Persuasion.Chance(actor, over);
            if (c >= 0) v.SetTargetMarker(2);
            if (c >= 0) v.ShowAim($"{c}%", persuadeAimColor, "회유");
            else v.ShowAim("", blockedTextColor, $"<color=#{ColorUtility.ToHtmlStringRGB(blockedTextColor)}>{Persuasion.Blocked(actor, over)}</color>");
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
            string desc = "리더가 달려가 적 하나를 설득한다. 적의 질문에 어떻게 답하느냐에 따라 확률이 ±25%p 바뀐다.\n"
                + "<color=#aaaaaa>HP가 적을수록 · 리더보다 레벨이 낮을수록 · 무너졌으면 잘 넘어온다. (Lv이 리더보다 높으면 1마다 −10%p)</color>";
            if (Persuasion.BossBattle) desc += "\n<color=#ff8a7a>보스전에서는 회유할 수 없다</color>";
            else if (!AnyPersuadable()) desc += "\n<color=#ff8a7a>지금 회유할 수 있는 적이 없다 (장수뿐)</color>";
            if (useDots != null) foreach (var d in useDots) if (d != null) d.color = useDotColor;
            if (targetDots != null) foreach (var d in targetDots) if (d != null) d.color = targetDotColor;
            SetText(cardTargetValue, Label("대상") + "<color=#9fd0ff>아무 적 1명 (장수 제외)</color>");
            SetText(cardDamage, "");
            SetText(cardPower, "");
            SetText(cardAccuracy, "");
            SetText(cardCrit, "");
            SetCardBody("<color=#7dff8a>성공</color> 그 적이 대기 칸으로 · 사기 +1   <color=#ff8a7a>실패</color> 사기 −1", desc);
        }

        /// <summary>[방어] 설명 카드 (12-21).</summary>
        private void FillDefendCard()
        {
            string desc = $"<color=#{ColorUtility.ToHtmlStringRGB(energyColor)}>기력 +1</color>\n이번 차례를 넘기고, 다음 자기 차례가 올 때까지 받는 피해 −{BattleSimulator.DefendDamageCutPercent}%.\n버팀칸을 {BattleSimulator.DefendBreakRecover}칸 회복하고, 방어하는 동안 공격받아도 버팀칸이 깎이지 않는다.\n"
                + "<color=#aaaaaa>리더 차례까지 기다려 회유하고 싶을 때 · 적의 큰 공격에 대비할 때.</color>";
            if (useDots != null) foreach (var d in useDots) if (d != null) d.color = useDotColor;
            if (targetDots != null) foreach (var d in targetDots) if (d != null) d.color = offDotColor;
            SetText(cardTargetValue, Label("대상") + "<color=#9fd0ff>자신</color>");
            SetText(cardDamage, "");
            SetText(cardPower, "");
            SetText(cardAccuracy, "");
            SetText(cardCrit, "");
            SetCardBody($"<color=#7dd87d>받는 피해 −{BattleSimulator.DefendDamageCutPercent}%</color> (다음 행동까지)", desc);
        }

        // ── 교대 (12-27, GDD 5.2.2) ─────────────────────────

        private int benchPick = -1;    // 이번 프레임에 고른 대기 유닛
        private int benchCursor = -1;  // 커서가 있는 대기 유닛

        private bool BenchUsable(int i) =>
            SwapBench != null && actor != null && i >= 0 && i < SwapBench.Count && BattleSimulator.FitsRow(SwapBench[i], actor.row);

        /// <summary>지금 교대할 수 없는 까닭 (할 수 있으면 "").</summary>
        private string SwapBlocked()
        {
            if (SwapBench == null || SwapBench.Count == 0) return "대기 없음";
            if (!BattleSimulator.CanLeave(actor)) return "묶임";
            for (int i = 0; i < SwapBench.Count; i++) if (BenchUsable(i)) return "";
            return RowName(actor.row) + " 불가";
        }

        private static string RowName(Row r) => r == Row.Front ? "전열" : "후열";

        private void MoveBenchCursor(int dir)
        {
            int n = SwapBench != null ? SwapBench.Count : 0;
            for (int k = 1; k <= n; k++)
            {
                int i = ((benchCursor + dir * k) % n + n) % n;
                if (!BenchUsable(i)) continue;
                benchCursor = i;
                ShowCards();
                return;
            }
        }

        /// <summary>대기 유닛 카드: [교대]를 고른 동안 기술 카드 자리에.</summary>
        private void ShowBench(bool on)
        {
            if (benchCards == null) return;
            for (int i = 0; i < benchCards.Length; i++)
            {
                var c = benchCards[i];
                if (c == null) continue;
                bool has = on && SwapBench != null && i < SwapBench.Count;
                c.Show(has);
                if (!has) continue;
                bool ok = BenchUsable(i);
                c.SetContent(SwapBench[i], ok ? "" : RowName(actor.row) + " 불가");
                c.SetState(ok, i == benchCursor);
            }
        }

        /// <summary>[교대] 설명 카드.</summary>
        private void FillSwapCard()
        {
            string blocked = SwapBlocked();
            string desc = "대기 유닛 하나와 자리를 바꾸고 차례를 마친다.\n새 유닛은 다음 라운드부터 움직이고, 이 칸을 노리던 적의 공격을 대신 받는다.\n"
                + "<color=#aaaaaa>물러난 유닛은 이번 전투에 다시 나올 수 없다.</color>";
            if (blocked == "묶임") desc += "\n<color=#ff8a7a>묶여 있어서 물러날 수 없다</color>";
            else if (blocked != "") desc += "\n<color=#ff8a7a>지금 이 자리에 들어올 수 있는 대기 유닛이 없다</color>";
            if (useDots != null) foreach (var d in useDots) if (d != null) d.color = useDotColor;
            if (targetDots != null) foreach (var d in targetDots) if (d != null) d.color = offDotColor;
            SetText(cardTargetValue, Label("대상") + "<color=#9fd0ff>대기 유닛</color>");
            SetText(cardDamage, "");
            SetText(cardPower, "");
            SetText(cardAccuracy, "");
            SetText(cardCrit, "");
            SetCardBody("", desc);
        }

        // ── 연출 중 잠금 (GDD 18.1) ─────────────────────────

        private void SetLocked(bool locked)
        {
            if (group == null) return;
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
            ShowCards();
            if (backButton != null) backButton.gameObject.SetActive(false);
            ShowActor(unit);
            UpdateLoot();
        }

        // ── 왼쪽 아래: 차례인 유닛 ──────────────────────────

        /// <summary>차례인 유닛의 큰 그림 · 이름 · 기력 구슬 (null = 숨김).</summary>
        private void ShowActor(BattleUnit u)
        {
            if (actorRoot != null) actorRoot.SetActive(u != null);
            if (u == null) return;
            if (actorPicture != null)
            {
                bool cavalry = (u.data.classTypes & ClassType.Cavalry) != 0;
                var rt = (RectTransform)actorPicture.transform;
                float size = cavalry ? cavalryPictureSize : actorPictureSize;
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = cavalry ? cavalryPicturePosition : actorPicturePosition;
                actorPicture.SetFrames(u.data.idleFrames, u.data.frameRate);
                actorPicture.SetPlaying(true);
            }
            int lv = u.member != null ? u.member.level : u.level;
            if (actorName != null) actorName.text = u.DisplayName + $" <size=22><color=#cccccc>Lv{lv}</color></size>";
            if (actorEnergyPips != null)
                for (int i = 0; i < actorEnergyPips.Length; i++)
                    if (actorEnergyPips[i] != null) actorEnergyPips[i].color = i < u.energy ? Color.white : energyEmptyColor;
        }

        // ── 자세히: 기술 설명 창 · 겨눈 적 창 (12-27, 잠깐 머물렀을 때만) ─────────

        private float detailSince;      // 지금 카드에 머물기 시작한 때
        private bool browsing;          // ←→로 카드를 넘겨 보는 중 (마우스 대신 커서가 있는 카드의 설명)
        private int shownCard = -1;     // 설명 창에 지금 적힌 카드
        private BattleUnit restTarget;  // 마우스가 머물고 있는 적
        private float restSince;
        private Canvas uiCanvas;

        private void HideDetails()
        {
            shownCard = -1;
            restTarget = null;
            if (card != null) card.gameObject.SetActive(false);
            if (targetBox != null) targetBox.gameObject.SetActive(false);
        }

        private void UpdateDetails()
        {
            // 기술 설명: 마우스를 올려 둔 카드 → 없으면 ←→로 넘겨 보는 카드
            int want = -1;
            if (Time.unscaledTime - detailSince >= detailDelay)
                want = ValidIndex(hovered) ? hovered : browsing && selected < 0 && ValidIndex(cursor) ? cursor : -1;
            if (want != shownCard)
            {
                shownCard = want;
                if (card != null)
                {
                    card.gameObject.SetActive(want >= 0);
                    if (want >= 0)
                    {
                        FillDetail(want);
                        float x = Mathf.Clamp(CardCenterX(want), cardRangeX.x, cardRangeX.y);
                        card.anchoredPosition = new Vector2(x, card.anchoredPosition.y);
                    }
                }
            }

            // 겨눈 적: 그 위에 마우스가 머물렀거나 Tab
            bool aiming = selected >= 0 && !NoTarget(selected) && !IsPersuade(selected) && !skills[selected].targetsAlly && targetCursor != null;
            var over = aiming ? UnitUnderMouse() : null;
            if (over != restTarget) { restTarget = over; restSince = Time.unscaledTime; }
            bool show = aiming && (Tab || (over == targetCursor && Time.unscaledTime - restSince >= detailDelay));
            if (targetBox == null) return;
            if (targetBox.gameObject.activeSelf != show) targetBox.gameObject.SetActive(show);
            if (!show) return;
            FillTargetBox(targetCursor);
            PlaceTargetBox(targetCursor);
        }

        private static bool Tab => Keyboard.current != null && Keyboard.current.tabKey.isPressed;

        private SkillCardView CardOf(int i) =>
            IsDefend(i) ? defendCard : IsSwap(i) ? swapCard : IsPersuade(i) ? persuadeCard : skillCards != null && i >= 0 && i < skillCards.Length ? skillCards[i] : null;

        private float CardCenterX(int i)
        {
            var c = CardOf(i);
            return c == null ? 0f : c.restPosition.x + ((RectTransform)c.transform).sizeDelta.x * 0.5f;
        }

        private void FillDetail(int i)
        {
            if (IsPersuade(i)) FillPersuadeCard();
            else if (IsDefend(i)) FillDefendCard();
            else if (IsSwap(i)) FillSwapCard();
            else FillCard(skills[i], actor.tauntedBy != null && actor.tauntedBy.IsAlive ? actor.tauntedBy : null);
        }

        private BattleUnit filledTarget;
        private int filledSkill = -1;

        /// <summary>겨눈 적 창: 이름 Lv · HP · 치명 · 걸린 상태 · 디버프 확률 · 피해가 늘거나 줄어든 이유.</summary>
        private void FillTargetBox(BattleUnit u)
        {
            if (filledTarget == u && filledSkill == selected && targetBox.gameObject.activeInHierarchy && targetDetail != null && targetDetail.text != "") return;
            filledTarget = u;
            filledSkill = selected;
            var skill = skills[selected];
            var p = sim.PreviewAttack(actor, skill, u);
            int lv = u.member != null ? u.member.level : u.level;
            if (targetName != null) targetName.text = u.DisplayName + $" <size=18><color=#cccccc>Lv{lv}</color></size>";
            var lines = new List<string> { $"HP {u.hp} / {u.maxHp}   {Label("치명")}{p.critChance}%" };
            string status = UnitSlotView.StatusShort(u);
            if (status != "") lines.Add(status);
            foreach (var c in sim.StatusChances(actor, skill, u)) lines.Add($"<color=#c9a0ff>{c.label}</color>  {c.chance}%");
            if (p.damage > 0 && p.notes != null)
                foreach (var n in p.notes)
                    lines.Add($"{n.label}  " + (n.amount > 0 ? $"<color=#ffd27a>+{n.amount}</color>" : $"<color=#8fb4ff>−{-n.amount}</color>"));
            if (targetDetail != null) targetDetail.text = string.Join("\n", lines);
        }

        /// <summary>창의 위 끝을 겨눈 적 발밑 높이에 맞춘다 (가로 자리는 빌드 스크립트 값 그대로).</summary>
        private void PlaceTargetBox(BattleUnit u)
        {
            if (views == null || !views.TryGetValue(u, out var v) || v == null) return;
            var cam = Camera.main;
            var parentRect = targetBox.parent as RectTransform;
            if (cam == null || parentRect == null) return;
            if (uiCanvas == null) uiCanvas = targetBox.GetComponentInParent<Canvas>();
            Camera uiCam = uiCanvas != null && uiCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? uiCanvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, v.transform.position + Vector3.down * targetBoxDrop);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screen, uiCam, out var local))
                targetBox.localPosition = new Vector3(targetBox.localPosition.x, Mathf.Max(local.y, parentRect.rect.yMin + targetBoxFloor + targetBox.rect.height), 0f);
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
            HideDetails();
            gameObject.SetActive(false);
        }

        // 카드가 떠 있는 동안에는 같은 자리의 대화 · 기록 상자를 숨긴다
        private void OnEnable()
        {
            if (hideWhileOpen != null) hideWhileOpen.SetActive(false);
        }

        private void OnDisable()
        {
            if (hideWhileOpen != null) hideWhileOpen.SetActive(true);
        }

        // ── 예상 피해 (GDD 18.2) ─────────────────────────────

        private void ClearPreviews()
        {
            if (views == null) return;
            foreach (var v in views.Values) if (v != null) v.ClearPreview();
        }

        /// <summary>대상 커서가 있는 유닛 기준: 맞을 적마다 HP 바에 예상 피해, 옆에 큰 피해 숫자 + 명중 · 해골, 차례인 유닛에서 겨눈 적까지 화살.</summary>
        private void UpdatePreview(BattleUnit over, List<BattleUnit> hit)
        {
            ClearPreviews();
            if (over == null || selected < 0 || hit == null || !views.TryGetValue(over, out var ov))
            {
                if (aimArrow != null) aimArrow.Hide();
                return;
            }
            var skill = skills[selected];
            if (skill.targetsAlly)
            {
                // 아군에게 쓰는 기술 (12-22): 예상 회복 · 풀릴 디버프
                if (aimArrow != null) aimArrow.Hide();
                int heal = Mathf.Min(Mathf.RoundToInt(actor.maxHp * skill.healTargetBySelfHpPercent / 100f * sim.Land.HealFactor), over.maxHp - over.hp);
                string aid = skill.cleanseCount > 0 && over.debuffOrder.Count > 0 ? $"{BattleUnit.DebuffName(over.debuffOrder[0])} 해제" : heal > 0 ? "" : "HP 가득";
                ov.ShowAim(heal > 0 ? $"+{heal}" : "", ov.healNumberColor, aid);
                return;
            }
            foreach (var u in hit)
            {
                if (!u.IsAlive || !views.TryGetValue(u, out var v)) continue;
                var p = sim.PreviewAttack(actor, skill, u);
                if (p.damage > 0) v.ShowPreview(p.damage, $"명중 {p.hitChance}%", p.breakChip);
                else v.ShowAim("", v.aimDamageColor, $"명중 {p.hitChance}%");
            }
            if (aimArrow != null && views.TryGetValue(actor, out var from)) aimArrow.Show(from.transform.position, ov.transform.position);
        }

        private void SelectSkill(int i)
        {
            selected = i;
            ClearMarkers();
            detailSince = float.MaxValue; // 고른 뒤에는 설명을 닫는다 (다시 올리면 뜬다)
            browsing = false;
            if (NoTarget(i))
            {
                // 방어: 노리는 적 없음 → 스페이스 · 엔터로 결정. 교대: 대기 유닛 카드에서 고른다
                if (IsSwap(i))
                {
                    benchCursor = -1;
                    MoveBenchCursor(1); // 들어올 수 있는 첫 유닛
                }
                candidates = new List<BattleUnit>();
                targetCursor = null;
                ShowCards();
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
            ShowCards();
            if (backButton != null) backButton.gameObject.SetActive(i >= 0);
            if (i >= 0)
            {
                if (!IsPersuade(i)) ShowBlocked(skills[i]);
                UpdateTargetMarkers(targetCursor);
            }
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
            browsing = true;
            detailSince = Time.unscaledTime;
            ShowCards();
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
            if (Usable(SwapIndex)) pos.Add(SwapIndex);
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

        private void ShowCards()
        {
            bool picking = IsChoosing && IsSwap(selected); // 대기 유닛을 고르는 동안 기술 카드는 비켜 준다
            ShowBench(picking);
            if (skillCards != null)
                for (int i = 0; i < skillCards.Length; i++)
                {
                    var c = skillCards[i];
                    if (c == null) continue;
                    bool has = actor != null && i < skills.Count && !picking;
                    c.Show(has);
                    if (!has) continue;
                    bool usable = BattleSimulator.CanUseNow(actor, skills[i]);
                    c.SetContent(IconOf(skills[i]), skills[i].skillName, usable ? CardWord(skills[i]) : WhyNot(skills[i]), skills[i].energyCost);
                    c.SetState(usable, i == selected, IsCursor(i));
                }
            bool persuade = PersuadeAllowed && actor != null && (IsChoosing || IsPersuade(selected));
            if (persuadeCard != null)
            {
                persuadeCard.Show(persuade);
                if (persuade)
                {
                    // 회유할 수 있는 적이 하나도 없으면 카드에 알려 준다 (12-21)
                    string word = AnyPersuadable() ? "" : Persuasion.BossBattle ? "보스전" : "대상 없음";
                    persuadeCard.SetContent(persuadeCard.icon != null ? persuadeCard.icon.sprite : null, "회유", word, 0);
                    persuadeCard.SetState(true, IsPersuade(selected), IsCursor(PersuadeIndex));
                }
            }
            bool swap = SwapBench != null && !persuade && actor != null && (IsChoosing || IsSwap(selected));
            if (swapCard != null)
            {
                swapCard.Show(swap);
                if (swap)
                {
                    string why = IsChoosing ? SwapBlocked() : "";
                    swapCard.SetContent(swapCard.icon != null ? swapCard.icon.sprite : null, "교대", why, 0);
                    swapCard.SetState(why == "", IsSwap(selected), IsCursor(SwapIndex));
                }
            }
            bool defend = actor != null && (IsChoosing || IsDefend(selected));
            if (defendCard != null)
            {
                defendCard.Show(defend);
                if (defend)
                {
                    defendCard.restPosition = persuade || swap ? defendBeside : defendAlone;
                    defendCard.SetContent(defendCard.icon != null ? defendCard.icon.sprite : null, "방어", IsChoosing && IsDefend(selected) ? "한 번 더" : "", 0);
                    defendCard.SetState(true, IsDefend(selected), IsCursor(DefendIndex));
                }
            }
            if (backButton != null) backButton.gameObject.SetActive(selected >= 0);
        }

        private bool IsCursor(int i) => i == (selected >= 0 ? selected : cursor);

        /// <summary>기술 그림 (없으면 무기 그림).</summary>
        private Sprite IconOf(ActiveSkillData s)
        {
            if (s.icon != null) return s.icon;
            int w = (int)actor.data.weaponType;
            return weaponIcons != null && w >= 0 && w < weaponIcons.Length ? weaponIcons[w] : null;
        }

        /// <summary>카드 맨 아래 한마디: 이 기술이 무엇이 다른지 한 가지만 (자세한 것은 설명 창).</summary>
        private static string CardWord(ActiveSkillData s)
        {
            string Chance(string word, int c) => c >= 100 ? word : $"{word} {c}%";
            if (s.targetsAlly) return s.allyNextAttackUp > 0 ? "회복 + 공격↑" : s.cleanseCount > 0 ? "회복 + 치료" : "아군 회복";
            if (s.powerPerTeamGuard > 0) return "가드할수록 강함";
            if (s.powerVsBrokenBonus > 0) return "무너진 적에 강함";
            if (s.powerVsBoundBonus > 0) return "묶인 적에 강함";
            if (s.powerVsOpenBackBonus > 0) return "열린 뒷열에 강함";
            if (s.powerVsDebuffedBonus > 0 || s.powerVsStatusBonus > 0) return "약해진 적에 강함";
            if (s.stunChance > 0) return Chance("기절", s.stunChance);
            if (s.taunt) return Chance("도발", s.tauntChance);
            if (s.bindChance > 0) return Chance("묶기", s.bindChance);
            if (s.delayChance > 0) return Chance("지연", s.delayChance);
            if (s.markChance > 0) return Chance("표식", s.markChance);
            if (s.guardBreakChance > 0) return Chance("가드 불가", s.guardBreakChance);
            if (s.hitsLine) return "앞뒤 모두 공격";
            if (s.hitsWholeRow) return s.wholeRowBackFirst ? "뒷열 모두 공격" : "앞열 모두 공격";
            if (s.hitCount > 1) return $"{s.hitCount}번 공격";
            if (s.healLowestBySelfHpPercent > 0) return "아군 회복";
            if (s.vsClass != ClassType.None && s.vsClassDamageMultiplier > 1f) return s.vsClass == ClassType.Cavalry ? "기병에 강함" : s.vsClass == ClassType.Archer ? "궁병에 강함" : "보병에 강함";
            if (s.defenseIgnorePercent > 0) return "방어 무시";
            if (s.critBonus > 0) return "치명타↑";
            if (s.defenseUpAfterAttack > 0) return "내 방어↑";
            if (s.evasionUpAfterAttack > 0) return "내 회피↑";
            if (s.accuracyDownOnHit > 0) return "명중↓";
            if (s.attackDownOnHit > 0) return "공격↓";
            if (s.speedDownOnHit > 0) return "속도↓";
            if (s.heavyBreak) return "버팀칸 −2";
            if (s.unguardable) return "가드 무효";
            if (s.accuracyMultiplier > 100) return "잘 맞음";
            return s.physicalPower >= 150 ? "강한 공격" : "공격";
        }

        /// <summary>지금 이 기술을 못 쓰는 까닭.</summary>
        private string WhyNot(ActiveSkillData s) =>
            BattleSimulator.TauntBlocks(actor, s) ? "도발당함"
            : !RowUtil.CanUse(s.usableRow, actor.row) ? RowText(s.usableRow)
            : "기력 부족";

        // ── 스킬 설명 카드 (12-18) ─────────────────────────

        /// <summary>
        /// 자리 점 (쓰는 자리 노랑 / 노리는 자리 빨강) · 수치 (명중 · 위력 · 치명) · 예상 피해 범위
        /// · 효과 (색 글자 + 확률) · 맨 아래 회색 한 줄 (그 기술만의 특징).
        /// </summary>
        private void FillCard(ActiveSkillData s, BattleUnit taunter)
        {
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
                else if (s.hitsLine) { tf = tb = true; }
                else
                {
                    // 지금 실제로 고를 수 있는 적이 있는 열 (12-27: 앞이 뚫리면 후열에도 불이 들어온다)
                    var can = sim.SelectableTargets(actor, s);
                    tf = can.Exists(u => u.row == Row.Front);
                    tb = can.Exists(u => u.row == Row.Back);
                }
                targetDots[0].color = tf ? targetDotColor : offDotColor;
                targetDots[1].color = tb ? targetDotColor : offDotColor;
            }

            // 수치: 레이블은 작게 회색, 값은 크게 색 (한눈에 값만 보이게)
            SetText(cardTargetValue, Label("대상") + $"<color=#9fd0ff>{TargetHint(s, actor)}</color>");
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

        /// <summary>카드 아래쪽: 효과 줄 + 설명을 한 칸에 (효과가 없을 때 빈 줄이 남지 않게).</summary>
        private void SetCardBody(string effects, string desc)
        {
            if (!string.IsNullOrEmpty(effects)) desc = $"<color=#ffffff>{effects}</color>\n{desc}";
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
        public static string TargetHint(ActiveSkillData s, BattleUnit user)
        {
            string t;
            bool bow = user.data.weaponType == WeaponType.Bow;
            if (s.targetsAlly) t = "아군 1명 (자신 포함)";
            else if (s.hitsWholeRow) t = s.wholeRowBackFirst ? "후열 전체" : "전열 전체";
            else if (s.hitsLine) t = "고른 적의 가로줄 (전열 + 후열)";
            else switch (s.targetRule)
            {
                case TargetRule.AnyRow when bow || s.thrown:
                case TargetRule.HighestMaxHp when bow:
                case TargetRule.StatusFirst when bow:
                case TargetRule.BrokenFirst when bow: t = "아무 적 1명"; break;
                case TargetRule.BackFirst when bow:   t = "후열 적 1명"; break;
                case TargetRule.BoundFirst when bow:  t = "전열 적 · 묶인 적 1명"; break;
                default:                              t = "전열 적 · 앞이 뚫린 후열 적 1명"; break;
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
            foreach (var v in views.Values)
            {
                if (v == null) continue;
                v.SetTargetMarker(0);
                v.SetBlocked(false, false);
            }
            if (aimArrow != null) aimArrow.Hide();
        }

        /// <summary>이 기술이 닿지 않는 적을 어둡게 (앞이 막힌 뒷열이면 방패도, 12-27).</summary>
        private void ShowBlocked(ActiveSkillData skill)
        {
            if (skill == null || skill.targetsAlly) return;
            var reach = new HashSet<BattleUnit>();
            foreach (var t in sim.SelectableTargets(actor, skill))
                foreach (var u in sim.PreviewTargets(actor, skill, t)) reach.Add(u);
            foreach (var u in sim.units)
            {
                if (u.team == actor.team || !u.IsAlive || reach.Contains(u) || !views.TryGetValue(u, out var v)) continue;
                v.SetBlocked(true, !sim.CanReach(actor, skill, u));
            }
        }
    }
}
