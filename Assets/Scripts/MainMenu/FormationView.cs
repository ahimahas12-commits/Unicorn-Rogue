using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면 (메인 화면 · 전투 · 천하 지도가 같은 패널을 쓴다). 12-27 새 모양.
    ///   왼쪽 위 = 전장: 출진 6칸(사선) + 왼쪽에 대기 칸, 드래그로 자리 바꾸기
    ///   왼쪽 아래 = 고른 유닛의 기술 3줄 · 고유 / 아이템 / 리더 효과 줄 (마우스를 올리면 자세한 설명)
    ///   오른쪽 = 큰 그림 · 레벨 · 능력치 · 특성 · 버튼
    ///   전투 전 정비에서는 위 막대에 [아군] [적군] — 적군을 보면 적 부대를 읽기 전용으로 (좌우 반전, 대기 칸 없음)
    /// </summary>
    public class FormationView : MonoBehaviour
    {
        [Header("칸 (0~2 전열, 3~5 후열, 6~9 대기)")]
        public FormationSlotView[] slots = new FormationSlotView[SquadState.TotalSlots];
        public Image dragGhost;

        [Header("오른쪽 정보")]
        public GameObject infoContent;
        [Tooltip("고른 유닛의 큰 그림")]
        public UIFrameAnimator picture;
        public Text costText;
        public Text nameText;
        public Text levelText;
        public Image expFill;
        public Text expText;
        [Tooltip("클래스 · 무기")]
        public Text classText;
        [Tooltip("그림 아래쪽: 출신 땅 (캠페인만)")]
        public Text originText;
        [Tooltip("약점 무기 · 버팀칸")]
        public Text weaknessText;
        public Text[] statValues = new Text[8];

        [Header("특성 (능력치 아래, 고른 유닛)")]
        public TraitChipView[] traitChips = new TraitChipView[TraitTable.MaxTraits];
        [Tooltip("특성 칸에 마우스를 올리면 설명. 패시브가 3개인 보스는 리더 효과 줄 자리가 없어 여기에 보인다")]
        public Text traitDescText;

        [Header("왼쪽 아래: 기술 · 고유 · 아이템 · 리더 효과")]
        public GameObject skillContent;
        public FormationSkillCard[] activeCards = new FormationSkillCard[3];
        [Tooltip("고유 패시브는 첫 칸 하나만 보인다 (보스 장수를 볼 때는 3칸)")]
        public FormationSkillCard[] passiveCards = new FormationSkillCard[3];
        [Tooltip("리더 효과 (정예 적은 정예 효과). 없으면 줄이 없다")]
        public FormationSkillCard leaderCard;
        [Tooltip("오른쪽 줄들의 제목")]
        public Text rightTitle;
        [Tooltip("오른쪽 줄의 y (위에서부터 3줄)")]
        public float[] rowY = new float[3];
        [Tooltip("기술 그림이 없을 때의 무기 그림 (WeaponType 순서)")]
        public Sprite[] weaponIcons = new Sprite[0];
        [Tooltip("가드 패시브의 그림")]
        public Sprite guardIcon;
        [Tooltip("줄에 마우스를 올리면 그 줄 바로 위에 뜨는 자세한 설명")]
        public RectTransform skillTip;
        public Text skillTipTitle, skillTipText;
        public float skillTipGap = 6f;

        [Header("장착 아이템 (캠페인에서만 보인다, 고유 패시브 바로 아래 줄)")]
        [Tooltip("지도 편성에서는 칸을 눌러 보관함을 연다")]
        public GearSlotView gearCard;
        [Tooltip("보관함 (지도 편성에서만, 5번 메뉴가 만든다)")]
        public GearPanel gearPanel;

        [Header("내보내기 (캠페인 지도 편성에서만, 5번 메뉴가 만든다)")]
        [Tooltip("유닛 그림 오른쪽 위의 작은 [내보내기]: 확인 창을 연다. 장수에게는 안 보인다")]
        public Button dismissButton;
        [Tooltip("확인 창 (처음 커서는 [취소])")]
        public GameObject dismissWindow;
        public UIFrameAnimator dismissPicture;
        public Text dismissTitle;
        [Tooltip("아이템을 끼고 있을 때만 보이는 줄")]
        public GameObject dismissGearNote;

        [Header("부대 고르기 · 공용 대기 칸 (캠페인 지도 편성에서만, 5번 메뉴가 만든다)")]
        [Tooltip("[부대 1] [부대 2] [부대 3]")]
        public SquadTabsView squadTabs;
        [Tooltip("공용 대기 칸 (번호 = BenchBase부터). 부대끼리 유닛을 옮길 때도 여기를 거친다")]
        public FormationSlotView[] benchSlots = new FormationSlotView[0];
        /// <summary>공용 대기 첫 칸의 번호 (부대 칸 0~9 다음)</summary>
        public const int BenchBase = SquadState.TotalSlots;

        [Header("버튼")]
        public Button startButton;
        [Tooltip("[뒤로] (메인 화면 · 천하 지도)")]
        public Button backButton;
        [Tooltip("전투 전 정비 · 전투 중 보기의 [확인] (누르면 닫는다)")]
        public Button confirmButton;
        [Tooltip("전투 전 정비에서만 보이는 [아군] [적군]")]
        public Button allyButton;
        public Button enemyButton;
        public Color toggleOnColor = new Color(0.78f, 0.58f, 0.16f);
        public Color toggleOffColor = new Color(0.27f, 0.29f, 0.37f);

        [Header("적군 보기 (좌우 반전)")]
        public RectTransform frontRowLabel;
        public RectTransform backRowLabel;
        public GameObject reserveLabel;
        [Tooltip("반전 기준: 전열 맨 위 칸 중심 x + 후열 맨 아래 칸 중심 x (사선이 그대로 뒤집히는 값)")]
        public float mirrorSumX = 1720f;
        [Tooltip("시작할 수 없을 때 이유")]
        public Text hintText;

        private SquadState squad;
        /// <summary>천하 지도의 편성이면 캠페인 진행 (부대 고르기 · 공용 대기 칸을 쓴다), 아니면 null</summary>
        private CampaignProgress campaign;
        private SquadState enemySquad;
        private bool viewingEnemy;
        private Vector2[] slotHome, plateHome;
        private Navigation[] navHome; // 빌드 스크립트가 정한 방향키 이동 (아군 보기 기준)
        private Navigation[] navNow, benchNavHome; // 지금 보기(아군 · 적군)의 방향키 이동, 공용 대기 칸의 방향키 이동 (빈 칸을 건너뛰기 전)
        private Vector2 frontLabelHome, backLabelHome;
        private Action onClose;
        private Action onStart;
        private bool requireLeader;
        private bool readOnly; // 전투 중 보기: 아군도 바꿀 수 없음
        private int selected = -1;
        private int dragFrom = -1;
        private UnitData shownPicture; // 큰 그림에 지금 보이는 유닛 (같은 유닛이면 움직임을 처음부터 다시 하지 않는다)
        private int keyboardHeld = -1; // 키보드로 집은 칸 (-1 = 없음)

        /// <param name="closed">Back을 눌렀을 때</param>
        /// <param name="started">Start를 눌렀을 때 (null이면 Start 버튼 꺼짐)</param>
        /// <param name="needLeader">리더가 출진 칸에 있어야 시작 가능</param>
        /// <param name="enemy">전투 전 정비: 볼 수 있는 적 부대 (있으면 Back 대신 [아군] [적군])</param>
        /// <param name="viewOnly">보기만 (전투 중, 12-22): 자리를 바꿀 수 없다</param>
        public void Open(SquadState state, Action closed, Action started = null, bool needLeader = false, SquadState enemy = null, bool viewOnly = false)
        {
            readOnly = viewOnly;
            RememberLayout();
            squad = state;
            enemySquad = enemy;
            viewingEnemy = false;
            // Start도 적도 없으면 천하 지도의 편성 ([뒤로] 하나만)
            bool backOnly = started == null && enemy == null;
            if (backButton != null) backButton.gameObject.SetActive(enemy == null);
            if (startButton != null) startButton.gameObject.SetActive(started != null);
            if (confirmButton != null) confirmButton.gameObject.SetActive(started == null && enemy != null);
            if (allyButton != null) allyButton.gameObject.SetActive(enemy != null);
            if (enemyButton != null) enemyButton.gameObject.SetActive(enemy != null);
            onClose = closed;
            onStart = started;
            requireLeader = needLeader;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            dragGhost.gameObject.SetActive(false);
            dragFrom = -1;
            CloseDismiss();
            campaign = squadTabs != null && RunState.InCampaign && backOnly && !viewOnly ? RunState.Campaign : null;
            if (squadTabs != null) squadTabs.Bind(OnSquadChanged);
            if (gearPanel != null) gearPanel.Close();

            ApplyView();
        }

        /// <summary>[부대 N]을 눌러 다른 부대를 골랐다.</summary>
        private void OnSquadChanged()
        {
            EndDrag();
            DropKeyboardHold();
            squad = RunState.Squad;
            ApplyView();
        }

        // ── 칸 번호 → 유닛 (0~9 = 고른 부대, BenchBase부터 = 공용 대기 칸) ──

        private static bool IsBench(int slot) => slot >= BenchBase;

        private SquadMember MemberAt(SquadState s, int slot)
        {
            if (IsBench(slot)) return campaign != null && slot - BenchBase < campaign.bench.Length ? campaign.bench[slot - BenchBase] : null;
            return s == null || s.IsEmpty(slot) ? null : s.slots[slot];
        }

        private bool IsSlotOpen(int slot) => IsBench(slot) ? campaign != null && slot - BenchBase < campaign.BenchOpen : squad.IsOpen(slot);

        private bool IsLocked(int slot) { var m = MemberAt(squad, slot); return m != null && m.IsRecovering; }

        private FormationSlotView SlotView(int slot)
        {
            if (slot < 0) return null;
            return !IsBench(slot) ? slots[slot] : slot - BenchBase < benchSlots.Length ? benchSlots[slot - BenchBase] : null;
        }

        /// <summary>두 칸을 맞바꾼다. 장수는 자기 부대를 떠날 수 없다.</summary>
        private bool SwapSlots(int a, int b)
        {
            if (!IsBench(a) && !IsBench(b)) { squad.Swap(a, b); return true; }
            if (campaign == null) return false;
            if (IsBench(a) && IsBench(b))
            {
                var bench = campaign.bench;
                (bench[a - BenchBase], bench[b - BenchBase]) = (bench[b - BenchBase], bench[a - BenchBase]);
                return true;
            }
            return IsBench(a) ? campaign.SwapWithBench(squad, b, a - BenchBase) : campaign.SwapWithBench(squad, a, b - BenchBase);
        }

        /// <summary>from의 유닛을 to에 놓는다 (바꿀 수 없으면 이유를 안내 줄에).</summary>
        private void MoveTo(int from, int to)
        {
            bool moved = SwapSlots(from, to);
            selected = moved ? to : from;
            Refresh();
            if (!moved && hintText != null) hintText.text = "장수는 자기 부대를 떠날 수 없습니다";
        }

        // ── 아군 / 적군 보기 ──

        public void OnClickAlly() => SetEnemyView(false);
        public void OnClickEnemy() => SetEnemyView(true);

        private void SetEnemyView(bool enemy)
        {
            if (enemy && enemySquad == null) return;
            EndDrag();
            DropKeyboardHold();
            viewingEnemy = enemy;
            ApplyView();
        }

        /// <summary>지금 보고 있는 부대 (아군 / 적군).</summary>
        private SquadState Current => viewingEnemy && enemySquad != null ? enemySquad : squad;

        private void RememberLayout()
        {
            if (slotHome != null) return;
            slotHome = new Vector2[slots.Length];
            plateHome = new Vector2[slots.Length];
            navHome = new Navigation[slots.Length];
            navNow = new Navigation[slots.Length];
            benchNavHome = new Navigation[benchSlots != null ? benchSlots.Length : 0];
            for (int k = 0; k < benchNavHome.Length; k++) benchNavHome[k] = benchSlots[k].GetComponent<Selectable>().navigation;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                slotHome[i] = ((RectTransform)slots[i].transform).anchoredPosition;
                if (slots[i].plate != null) plateHome[i] = slots[i].plate.anchoredPosition;
                var sel = slots[i].GetComponent<Selectable>();
                if (sel != null) navHome[i] = navNow[i] = sel.navigation;
            }
            if (frontRowLabel != null) frontLabelHome = frontRowLabel.anchoredPosition;
            if (backRowLabel != null) backLabelHome = backRowLabel.anchoredPosition;
        }

        /// <summary>적군 보기 = 출진 칸 좌우 반전 + 왼쪽을 바라봄, 대기 칸 숨김.</summary>
        private void ApplyView()
        {
            // 전열에서 바깥쪽 = 오른쪽 아래의 큰 버튼 (지금 켜져 있는 것)
            Selectable action = startButton != null && startButton.gameObject.activeSelf ? startButton
                : confirmButton != null && confirmButton.gameObject.activeSelf ? confirmButton : backButton;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                var rt = (RectTransform)slots[i].transform;
                bool reserve = SquadState.IsReserve(i);
                slots[i].gameObject.SetActive(!(reserve && (viewingEnemy || (campaign != null && !squad.IsOpen(i))))); // 지도에서는 잠긴 대기 칸 자리에 공용 대기 칸
                if (reserve) continue;
                rt.anchoredPosition = viewingEnemy ? Mirror(slotHome[i], rt.sizeDelta.x) : slotHome[i];
                if (slots[i].plate != null) slots[i].plate.anchoredPosition = viewingEnemy ? Mirror(plateHome[i], slots[i].plate.sizeDelta.x) : plateHome[i];
                slots[i].SetFacingLeft(viewingEnemy);
                // 적군 보기는 좌우가 뒤집혀 있으니 ←→ 이동도 바꾼다
                var sel = slots[i].GetComponent<Selectable>();
                if (sel != null && navHome != null)
                {
                    var nav = navHome[i];
                    if (i < SquadState.FrontSlots) nav.selectOnRight = action;
                    if (viewingEnemy) { var l = nav.selectOnLeft; nav.selectOnLeft = nav.selectOnRight; nav.selectOnRight = l; }
                    navNow[i] = nav; // 실제로 끼우는 것은 RefreshNavigation
                }
            }
            if (frontRowLabel != null) frontRowLabel.anchoredPosition = viewingEnemy ? Mirror(frontLabelHome, frontRowLabel.sizeDelta.x) : frontLabelHome;
            if (backRowLabel != null) backRowLabel.anchoredPosition = viewingEnemy ? Mirror(backLabelHome, backRowLabel.sizeDelta.x) : backLabelHome;
            if (reserveLabel != null) reserveLabel.SetActive(!viewingEnemy);
            if (allyButton != null) allyButton.targetGraphic.color = viewingEnemy ? toggleOffColor : toggleOnColor;
            if (enemyButton != null) enemyButton.targetGraphic.color = viewingEnemy ? toggleOnColor : toggleOffColor;

            selected = -1;
            var cur = Current;
            for (int i = 0; i < SquadState.TotalSlots; i++)
                if (!cur.IsEmpty(i)) { selected = i; break; }
            // 키보드 커서가 처음 놓일 칸 = 처음 보여주는 유닛
            var scope = GetComponent<KeyboardScope>();
            if (scope != null && selected >= 0 && slots[selected] != null) scope.firstSelected = slots[selected].GetComponent<Selectable>();
            Refresh();
        }

        // ── 방향키: 빈 칸은 건너뛴다 (들고 있을 때는 빈 칸에도 간다) ──

        private Navigation BaseNavigation(int slot) => IsBench(slot) ? benchNavHome[slot - BenchBase] : navNow[slot];

        private void RefreshNavigation()
        {
            for (int i = 0; i < slots.Length; i++) SetNavigation(i);
            for (int k = 0; campaign != null && k < benchSlots.Length; k++) SetNavigation(BenchBase + k);
        }

        private void SetNavigation(int slot)
        {
            var view = SlotView(slot);
            var sel = view != null ? view.GetComponent<Selectable>() : null;
            if (sel == null) return;
            var nav = BaseNavigation(slot);
            if (keyboardHeld < 0)
            {
                nav.selectOnUp = SkipEmpty(slot, nav.selectOnUp, true, n => n.selectOnUp);
                nav.selectOnDown = SkipEmpty(slot, nav.selectOnDown, true, n => n.selectOnDown);
                nav.selectOnLeft = SkipEmpty(slot, nav.selectOnLeft, false, n => n.selectOnLeft);
                nav.selectOnRight = SkipEmpty(slot, nav.selectOnRight, false, n => n.selectOnRight);
            }
            sel.navigation = nav;
        }

        /// <summary>가려는 곳이 빈 칸이면 가까운 유닛 (↑↓ = 같은 줄의 다른 열, ←→ = 같은 열의 다른 줄), 그것도 없으면 같은 방향으로 더 간 곳.</summary>
        private Selectable SkipEmpty(int from, Selectable to, bool vertical, Func<Navigation, Selectable> next)
        {
            for (int guard = 0; guard < SquadState.TotalSlots && to != null; guard++)
            {
                if (!to.TryGetComponent<FormationSlotView>(out var view)) return to; // 버튼 · 기술 줄
                int at = view.slotIndex;
                if (MemberAt(Current, at) != null) return to;
                if (at < SquadState.BattleSlots)
                {
                    int lane = at % SquadState.FrontSlots, row = at - lane;
                    if (vertical)
                    {
                        int other = (row == 0 ? SquadState.FrontSlots : 0) + lane;
                        if (other != from && MemberAt(Current, other) != null) return slots[other].GetComponent<Selectable>();
                    }
                    else
                        for (int d = 1; d < SquadState.FrontSlots; d++)
                            foreach (int l in new[] { lane - d, lane + d })
                                if (l >= 0 && l < SquadState.FrontSlots && row + l != from && MemberAt(Current, row + l) != null)
                                    return slots[row + l].GetComponent<Selectable>();
                }
                to = next(BaseNavigation(at));
            }
            return to != null && to.TryGetComponent<FormationSlotView>(out _) ? null : to;
        }

        /// <summary>왼쪽 위 기준 위치를 좌우로 뒤집는다 (가운데가 mirrorSumX / 2 를 기준으로).</summary>
        private Vector2 Mirror(Vector2 pos, float width) => new Vector2(mirrorSumX - pos.x - width, pos.y);

        public void OnClickBack()
        {
            CloseDismiss();
            EndDrag();
            DropKeyboardHold();
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        public void OnClickStart()
        {
            if (StartBlockReason() != null) return;
            EndDrag();
            // 창은 여기서 닫지 않는다: 메인 화면은 창을 연 채로 전투 씬을 불러와야
            // 메인 화면이 잠깐 비치지 않는다. 닫아야 하면 onStart 쪽에서 Close()를 부른다.
            onStart?.Invoke();
        }

        /// <summary>창만 닫는다 (Back 알림 없이).</summary>
        public void Close()
        {
            EndDrag();
            DropKeyboardHold();
            gameObject.SetActive(false);
        }

        /// <summary>시작할 수 없는 이유 (가능하면 null).</summary>
        private string StartBlockReason()
        {
            if (onStart == null || squad == null) return "";
            if (squad.AliveBattleCount == 0) return "출진 칸에 유닛을 넣으세요";
            if (requireLeader && !squad.LeaderDeployed) return "리더를 출진 칸에 넣으세요";
            return null;
        }

        // ── 칸 ──

        /// <summary>칸을 고른다. 빈 칸은 골라지지 않고 보던 유닛이 그대로 남는다 (12-27). 키보드로 유닛을 들고 있을 때만 놓을 자리로 갈 수 있다.</summary>
        public void SelectSlot(int slot)
        {
            if (keyboardHeld < 0 && MemberAt(Current, slot) == null) return;
            selected = slot;
            Refresh();
        }

        public void BeginDrag(int slot, PointerEventData e)
        {
            if (viewingEnemy || readOnly) { dragFrom = -1; return; } // 적군 · 전투 중 보기는 읽기 전용
            if (MemberAt(squad, slot) == null || IsLocked(slot)) { dragFrom = -1; return; } // 회복소 유닛은 잠김
            dragFrom = slot;
            var frames = MemberAt(squad, slot).data.idleFrames;
            dragGhost.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            dragGhost.gameObject.SetActive(dragGhost.sprite != null);
            dragGhost.transform.SetAsLastSibling();
            Drag(e);
        }

        public void Drag(PointerEventData e)
        {
            if (dragFrom < 0) return;
            var parent = (RectTransform)dragGhost.rectTransform.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var local))
                dragGhost.rectTransform.localPosition = local;
        }

        public void DropOn(int slot)
        {
            if (viewingEnemy || readOnly || dragFrom < 0 || slot == dragFrom || !IsSlotOpen(slot)) return;
            if (IsLocked(slot)) return; // 회복소 유닛 자리에는 못 놓음
            MoveTo(dragFrom, slot);
        }

        public void EndDrag()
        {
            dragFrom = -1;
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);
        }

        // ── 키보드: 집기 · 놓기 ──

        /// <summary>칸에서 스페이스/엔터: 아무것도 안 들었으면 집고, 들고 있으면 그 칸과 자리를 바꾼다 (같은 칸 = 내려놓기).</summary>
        public void KeyboardSubmit(int slot)
        {
            if (viewingEnemy || readOnly || squad == null) return;
            if (keyboardHeld < 0)
            {
                if (MemberAt(squad, slot) == null || IsLocked(slot)) return; // 빈 칸 · 회복소 유닛은 못 집음
                keyboardHeld = slot;
                var frames = MemberAt(squad, slot).data.idleFrames;
                dragGhost.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                dragGhost.gameObject.SetActive(dragGhost.sprite != null);
                dragGhost.transform.SetAsLastSibling();
                selected = slot;
                Refresh();
                return;
            }
            if (!IsSlotOpen(slot)) return; // 아직 열지 않은 대기 칸
            int from = keyboardHeld;
            DropKeyboardHold();
            if (slot != from && !IsLocked(slot)) MoveTo(from, slot);
            else Refresh();
        }

        private void DropKeyboardHold()
        {
            if (keyboardHeld < 0) return;
            if (MemberAt(squad, selected) == null) selected = keyboardHeld; // 빈 칸 위에서 내려놓으면 들었던 유닛으로
            keyboardHeld = -1;
            if (dragGhost != null && dragFrom < 0) dragGhost.gameObject.SetActive(false);
        }

        /// <summary>키보드로 들고 있던 유닛을 제자리에 내려놓고 그 유닛을 고른다 (들고 있는 채로 [내보내기] · 아이템을 눌렀을 때).</summary>
        private void PutBackHeld()
        {
            if (keyboardHeld < 0) return;
            selected = keyboardHeld;
            DropKeyboardHold();
            Refresh();
        }

        /// <summary>Esc · Backspace: 들고 있으면 내려놓기만, 아니면 창 닫기 (Back).</summary>
        public void OnKeyboardCancel()
        {
            if (keyboardHeld >= 0) { DropKeyboardHold(); Refresh(); return; }
            OnClickBack();
        }

        private void LateUpdate()
        {
            // 커서가 빈 칸에 놓이면 (눌렀거나, 유닛을 끌어 옮긴 뒤) 고른 유닛의 칸으로 돌려놓는다
            if (keyboardHeld < 0 && dragFrom < 0 && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.TryGetComponent<FormationSlotView>(out var focused)
                && MemberAt(Current, focused.slotIndex) == null && MemberAt(Current, selected) != null)
                EventSystem.current.SetSelectedGameObject(SlotView(selected).gameObject);

            // 키보드로 집은 그림은 커서가 있는 칸 위에 떠 있다
            if (keyboardHeld < 0 || dragGhost == null || SlotView(selected) == null) return;
            var target = (RectTransform)SlotView(selected).transform;
            dragGhost.rectTransform.position = target.TransformPoint(target.rect.center) + target.TransformVector(new Vector3(0f, 60f, 0f));
        }

        // ── 내보내기 (캠페인 지도 편성, 12-25) ──

        private bool CanDismissNow(SquadMember m) => campaign != null && !viewingEnemy && !readOnly && CampaignProgress.CanDismiss(m);

        /// <summary>[내보내기]: 되돌릴 수 없으니 바로 하지 않고 확인 창을 연다. 리더 · 회복소에 있는 유닛은 안 된다 (버튼도 안 보인다).</summary>
        public void OnClickDismiss()
        {
            var m = SelectedMember;
            if (dismissWindow == null || !CanDismissNow(m)) return;
            EndDrag();
            PutBackHeld();
            dismissPicture.SetFrames(m.data.idleFrames, m.data.frameRate);
            dismissPicture.SetPlaying(true);
            dismissTitle.text = Korean.With(m.data.unitName, "을", "를") + " 내보낼까요?";
            dismissGearNote.SetActive(m.gear != null);
            dismissWindow.SetActive(true);
            dismissWindow.transform.SetAsLastSibling();
        }

        /// <summary>확인 창의 [취소] · Esc</summary>
        public void CloseDismiss()
        {
            if (dismissWindow != null) dismissWindow.SetActive(false);
        }

        /// <summary>확인 창의 [내보내기]: 그 유닛이 떠난다.</summary>
        public void OnClickDismissYes()
        {
            var m = SelectedMember;
            CloseDismiss();
            if (!CanDismissNow(m) || !campaign.Dismiss(m)) return;
            ApplyView(); // 첫 유닛을 고른 상태로 · 키보드 커서도 그 칸으로
            if (EventSystem.current != null && selected >= 0 && slots[selected] != null)
                EventSystem.current.SetSelectedGameObject(slots[selected].gameObject);
        }

        // ── 장착 아이템 (캠페인 지도 편성, 12-25) ──

        /// <summary>아이템 칸을 누름: 고른 유닛의 보관함을 연다.</summary>
        public void OnClickGear()
        {
            if (gearPanel == null || campaign == null || SelectedMember == null) return;
            EndDrag();
            PutBackHeld();
            gearPanel.Open(campaign, SelectedMember, Refresh);
        }

        /// <summary>아이템 줄이 보이나: 보스 장수를 볼 때는 패시브 3줄이 이 자리를 쓴다. PR에는 아이템이 없다</summary>
        private bool ShowsGear(SquadMember m) => RunState.InCampaign && m != null && m.GetPassive(1) == null && (!viewingEnemy || m.gear != null);

        private void RefreshGear(SquadMember m)
        {
            bool show = ShowsGear(m);
            if (gearCard != null) gearCard.gameObject.SetActive(show);
            if (gearCard != null && show) gearCard.Bind(m.gear, campaign != null, campaign != null ? campaign.storage.Count : 0);
            if (gearPanel == null || !gearPanel.IsOpen) return;
            if (m == null || campaign == null) gearPanel.Close();
            else gearPanel.Bind(m);
        }

        // ── 특성 설명 ──

        private string traitHint = "";

        public void ShowTraitTip(string text)
        {
            if (traitDescText != null) traitDescText.text = text;
        }

        public void HideTraitTip()
        {
            if (traitDescText != null) traitDescText.text = traitHint;
        }

        // ── 기술 · 아이템 줄의 자세한 설명 (마우스 · 키보드 커서) ──

        public void ShowSkillTip(RectTransform row, string title, string text)
        {
            if (skillTip == null || string.IsNullOrEmpty(text)) return;
            skillTipTitle.text = title;
            skillTipText.text = text;
            skillTip.anchoredPosition = row.anchoredPosition + new Vector2(0f, skillTip.sizeDelta.y + skillTipGap);
            skillTip.gameObject.SetActive(true);
        }

        public void HideSkillTip()
        {
            if (skillTip != null) skillTip.gameObject.SetActive(false);
        }

        // ── 화면 갱신 ──

        /// <summary>리더 효과 · 패시브로 오른 능력치 색 / 내린 능력치 색</summary>
        public const string BonusColorHex = "#6EE36E";
        public const string PenaltyColorHex = "#FF6B6B";
        private static string Colored(string text, float factor) =>
            $"<color={(factor > 1f ? BonusColorHex : PenaltyColorHex)}>{text}</color>";

        /// <summary>정보를 보여줄 유닛: 키보드로 들고 있으면 그 유닛, 아니면 고른 칸의 유닛</summary>
        private SquadMember SelectedMember => MemberAt(Current, keyboardHeld >= 0 ? keyboardHeld : selected);

        private void Refresh()
        {
            var cur = Current;
            for (int i = 0; i < slots.Length; i++)
                slots[i].Bind(cur.IsEmpty(i) ? null : cur.slots[i], i == selected, !cur.IsOpen(i));
            for (int k = 0; campaign != null && k < benchSlots.Length; k++)
                benchSlots[k].Bind(MemberAt(squad, BenchBase + k), BenchBase + k == selected, !IsSlotOpen(BenchBase + k));
            if (squadTabs != null) squadTabs.Refresh();
            RefreshNavigation();
            string block = StartBlockReason();
            if (startButton != null) startButton.interactable = block == null;
            if (hintText != null) hintText.text = readOnly ? "전투 중에는 보기만 할 수 있습니다" : block ?? "";
            RefreshInfo();
        }

        private Sprite WeaponIcon(UnitData d) => (int)d.weaponType < weaponIcons.Length ? weaponIcons[(int)d.weaponType] : null;

        /// <summary>잠긴 기술의 오른쪽 글: 여는 방법 (적은 열리는 레벨)</summary>
        private string LockTag(int i) =>
            viewingEnemy ? SkillSlotView.NeedShort(i, true) : RunState.InCampaign ? "연구소에서 해금" : SkillSlotView.NeedLong;

        private void RefreshInfo()
        {
            var m = SelectedMember;
            infoContent.SetActive(m != null);
            skillContent.SetActive(m != null);
            if (dismissButton != null) dismissButton.gameObject.SetActive(CanDismissNow(m));
            RefreshGear(m);
            if (m == null) return;

            var d = m.data;
            if (picture != null && shownPicture != d)
            {
                shownPicture = d;
                picture.SetFrames(d.idleFrames, d.frameRate);
                picture.SetPlaying(true);
            }
            costText.text = d.cost.ToString();
            nameText.text = (d.isLeader ? "★" : "") + (m.enemyElite ? Battle.BattleUnit.ElitePrefix : "") + d.unitName;
            levelText.text = $"Lv.{m.level}";
            expFill.transform.parent.gameObject.SetActive(!viewingEnemy); // 적은 경험치가 없다
            expFill.fillAmount = m.ExpRatio;
            expText.text = m.level >= SquadMember.MaxLevel ? "EXP MAX" : $"EXP {m.exp} / {m.ExpNeed}";
            classText.text = $"{UnitTextUtil.ToKorean(d.classTypes)} · {UnitTextUtil.ToKorean(d.weaponType)}";
            if (originText != null) originText.text = RunState.InCampaign ? RunState.Campaign.OriginLine(d) : "";
            if (weaknessText != null) weaknessText.text = UnitTextUtil.WeaknessShort(d);
            // 특성: 이름 칸 + 마우스를 올리면 설명
            for (int i = 0; i < traitChips.Length; i++)
                if (traitChips[i] != null) traitChips[i].Set(i < m.traits.Count ? TraitTable.Get(m.traits[i]) : null);
            // 리더 효과 (정예 적은 정예 효과): 고유 · 아이템 아래 줄. 패시브가 3개인 보스는 줄이 모자라 특성 설명 자리에
            var effect = m.enemyElite && d.eliteEffect != null ? d.eliteEffect : d.isLeader ? d.leaderEffect : null;
            bool gearRow = ShowsGear(m), threePassives = m.GetPassive(1) != null;
            leaderCard.gameObject.SetActive(effect != null && !threePassives);
            if (effect != null && !threePassives)
            {
                leaderCard.Set(null, effect.effectName, UnitTextUtil.OneLine(effect.description), effect.description, true, m.enemyElite ? "정예" : "리더");
                var rt = (RectTransform)leaderCard.transform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -rowY[gearRow ? 2 : 1]);
            }
            if (rightTitle != null)
                rightTitle.text = "고유" + (gearRow ? " · 아이템" : "") + (effect != null && !threePassives ? m.enemyElite ? " · 정예 효과" : " · 리더 효과" : "");
            traitHint = effect != null && threePassives ? $"<color=#FFD973>리더 효과 · {effect.effectName}</color>\n{effect.description}" : "";
            HideTraitTip();
            HideSkillTip();

            // 리더 효과 · 패시브의 자신 능력치 ±% · 특성을 합친 값 하나로 (오르면 초록, 내리면 빨강)
            // 레벨업으로 오른 만큼은 원래 능력치로 본다 → 색을 넣지 않는다 (12-22)
            // 공용 대기 유닛은 어느 부대에도 없으니 혼자 대기 칸에 있는 것으로 계산한다
            var sq = Current;
            int at = selected;
            if (IsBench(selected))
            {
                sq = new SquadState();
                at = SquadState.BattleSlots;
                sq.slots[at] = m;
            }
            var factors = sq.LeaderStatFactors(at);
            var onPassives = m.OnPassives;
            for (int i = 0; i < factors.Length; i++) factors[i] *= PassiveSkillData.SelfFactor(onPassives, i);
            factors[2] *= sq.RowClassDefenseFactor(at); // 대열 유지
            factors[2] *= sq.SwornBrotherDefenseFactor(at); // 의형제 (특성)
            for (int i = 0; i < statValues.Length; i++)
            {
                if (statValues[i] == null) continue;
                if (i == UnitDetailView.GuardStatIndex)
                {
                    // 가드 확률: 켜진 가드 패시브 + 자신 ± + 같은 열 아군 + (전투 규칙과 같게)
                    int g = sq.GuardChance(at, out int gBase);
                    statValues[i].text = g == gBase ? UnitDetailView.FormatValue(g, i)
                        : Colored(UnitDetailView.FormatValue(g, i), g > gBase ? 2f : 0f);
                    continue;
                }
                int fi = i < UnitDetailView.StatFactorIndex.Length ? UnitDetailView.StatFactorIndex[i] : -1;
                if (fi < 0 || fi >= factors.Length) { statValues[i].text = UnitDetailView.FormatStat(d, i); continue; }
                sq.TraitStat(at, fi, out int tPct, out int tFlat);
                sq.SquadTraitStat(at, fi, out int sPct, out int sFlat); // 후방 지휘 (다른 아군이 줌) · 외톨이 · 충성
                foreach (var p in onPassives) sFlat += fi == TraitTable.EVA ? p.selfEvasionFlat : fi == TraitTable.CRIT ? p.selfCritFlat : 0; // 짚 망토 · 맹수 이빨
                float factor = factors[fi] * Mathf.Max(0f, 1f + sPct / 100f);
                int baseV = UnitDetailView.BaseStat(d, i);
                // 공격 · 방어의 더하기 (레벨업)는 배율 전에 (전투 계산과 같게)
                bool preFlat = fi == TraitTable.ATK || fi == TraitTable.DEF;
                int v = preFlat ? Mathf.RoundToInt((baseV + tFlat) * factor * Mathf.Max(0f, 1f + tPct / 100f))
                    : Mathf.RoundToInt(baseV * factor * Mathf.Max(0f, 1f + tPct / 100f)) + tFlat + sFlat;
                if (fi == TraitTable.HP) v = Mathf.RoundToInt(m.MaxHp * factor); // 특성 · 레벨업 성장이 따로 곱해진 값 (12-24)
                int leveledV = Mathf.RoundToInt(baseV * (1f + m.growthPercent[fi] / 100f)) + m.growthFlat[fi]; // 레벨업만 더한 값
                string shown = UnitDetailView.FormatValue(v, i);
                statValues[i].text = v == leveledV ? shown : Colored(shown, v > leveledV ? 2f : 0f);
            }
            // 웨이브 중 다친 유닛은 HP를 "남은 / 최대"로
            if (statValues.Length > 0 && statValues[0] != null && (m.hpRatio < 1f || m.wounds > 0))
            {
                // MaxHp에는 상처 · 특성 HP가 이미 들어 있다 → 리더 효과 · 패시브 배율만 곱한다
                float total = factors[0] * m.TraitHpFactor / (1f + m.growthPercent[TraitTable.HP] / 100f); // 레벨업 몫은 색에서 뺀다
                bool hpUp = !Mathf.Approximately(total, 1f);
                int max = Mathf.Max(1, Mathf.RoundToInt(m.MaxHp * factors[0]));
                int cur = m.IsDead ? 0 : Mathf.Clamp(Mathf.RoundToInt(max * m.hpRatio), 1, max);
                string hp = m.IsDead ? "쓰러짐" : $"{cur}/{max}";
                statValues[0].text = hpUp && !m.IsDead ? Colored(hp, total) : hp;
            }

            for (int i = 0; i < activeCards.Length; i++)
            {
                var sk = m.GetActive(i);
                activeCards[i].gameObject.SetActive(sk != null);
                if (sk == null) continue;
                bool open = m.IsActiveLearned(i);
                string desc = UnitTextUtil.SkillDescWithTarget(sk), row = UnitDetailView.RowPrefix(sk.usableRow);
                activeCards[i].Set(sk.icon != null ? sk.icon : WeaponIcon(d), sk.skillName, row + UnitTextUtil.OneLine(desc), row + desc,
                    open, open ? "" : LockTag(i), viewingEnemy ? 0 : sk.energyCost); // 적은 기력을 쓰지 않는다 (GDD 14.6)
            }
            for (int i = 0; i < passiveCards.Length; i++)
            {
                var sk = m.GetPassive(i);
                passiveCards[i].gameObject.SetActive(sk != null);
                if (sk == null) continue;
                bool open = m.IsPassiveLearned(i);
                string row = UnitDetailView.RowPrefix(sk.usableRow);
                passiveCards[i].Set(sk.effect == PassiveEffect.Guard ? guardIcon : WeaponIcon(d), sk.skillName,
                    row + UnitTextUtil.OneLine(sk.description), row + sk.description, open, open ? "고유" : "잠김");
            }
        }
    }
}
