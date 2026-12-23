using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면 (메인 화면 위에 켜지는 패널). 전투 사이 · 라운드 전에도 같은 패널을 쓸 예정.
    ///   왼쪽 = 출진 6칸(사선) + 대기 4칸, 드래그로 자리 바꾸기
    ///   오른쪽 = 고른 칸의 유닛 정보 · 능력치 · 스킬 (클릭해서 장착)
    ///   전투 전 정비에서는 Back 대신 [아군] [적군] 버튼 — 적군을 보면 적 부대를 읽기 전용으로 (좌우 반전, 대기 칸 없음)
    /// </summary>
    public class FormationView : MonoBehaviour
    {
        [Header("칸 (0~2 전열, 3~5 후열, 6~9 대기)")]
        public FormationSlotView[] slots = new FormationSlotView[SquadState.TotalSlots];
        public Image dragGhost;

        [Header("오른쪽 정보")]
        public GameObject infoContent;
        public Text costText;
        public Text nameText;
        public Text levelText;
        public Image expFill;
        public Text expText;
        public Text classText;
        public Text weaponText;
        [Tooltip("약점 무기 · 버팀칸")]
        public Text weaknessText;
        public Text leaderText;
        public Text[] statValues = new Text[8];

        [Header("특성 (왼쪽 위, 고른 유닛)")]
        public TraitChipView[] traitChips = new TraitChipView[TraitTable.MaxTraits];
        [Tooltip("특성 칸에 마우스를 올리면 설명, 아니면 안내")]
        public Text traitDescText;

        [Header("오른쪽 스킬")]
        public GameObject skillContent;
        public FormationSkillCard[] activeCards = new FormationSkillCard[3];
        public FormationSkillCard[] passiveCards = new FormationSkillCard[3];

        [Header("버튼")]
        public Button startButton;
        public Button backButton;
        [Tooltip("Start가 없을 때 (천하 지도 편성) Start 자리에 보이는 Back")]
        public Button backButtonRight;
        [Tooltip("전투 전 정비 (Start 없음 + [아군][적군])에서 Start 자리에 보이는 Confirm (누르면 닫고 전투 전 화면으로)")]
        public Button confirmButton;
        [Tooltip("전투 전 정비에서만 보이는 [아군] [적군]")]
        public Button allyButton;
        public Button enemyButton;
        public Color toggleOnColor = new Color(0.95f, 0.72f, 0.2f);
        public Color toggleOffColor = new Color(0.3f, 0.32f, 0.42f);

        [Header("적군 보기 (좌우 반전)")]
        public RectTransform frontRowLabel;
        public RectTransform backRowLabel;
        public GameObject reserveLabel;
        [Tooltip("반전 기준: 전열 맨 위 칸 중심 x + 후열 맨 아래 칸 중심 x (사선이 그대로 뒤집히는 값)")]
        public float mirrorSumX = 923f;
        [Tooltip("시작할 수 없을 때 이유")]
        public Text hintText;

        private SquadState squad;
        private SquadState enemySquad;
        private bool viewingEnemy;
        private Vector2[] slotHome;
        private Navigation[] navHome; // 빌드 스크립트가 정한 방향키 이동 (아군 보기 기준)
        private Vector2 frontLabelHome, backLabelHome;
        private Action onClose;
        private Action onStart;
        private bool requireLeader;
        private bool readOnly; // 전투 중 보기: 아군도 바꿀 수 없음
        private int selected = -1;
        private int dragFrom = -1;
        private int keyboardHeld = -1; // 키보드로 집은 칸 (-1 = 없음)

        /// <param name="closed">Back을 눌렀을 때</param>
        /// <param name="started">Start를 눌렀을 때 (null이면 Start 버튼 꺼짐)</param>
        /// <param name="needLeader">리더가 출진 칸에 있어야 시작 가능</param>
        /// <param name="enemy">전투 전 정비: 볼 수 있는 적 부대 (있으면 Back 대신 [아군] [적군])</param>
        /// <param name="viewOnly">보기만 (전투 중, 12-22): 자리 · 패시브를 바꿀 수 없다</param>
        public void Open(SquadState state, Action closed, Action started = null, bool needLeader = false, SquadState enemy = null, bool viewOnly = false)
        {
            readOnly = viewOnly;
            RememberLayout();
            squad = state;
            enemySquad = enemy;
            viewingEnemy = false;
            // Start가 없으면 (천하 지도) Back 하나만 오른쪽 끝 자리에
            bool backOnly = started == null && enemy == null && backButtonRight != null;
            if (backButton != null) backButton.gameObject.SetActive(enemy == null && !backOnly);
            if (backButtonRight != null) backButtonRight.gameObject.SetActive(backOnly);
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

            ApplyView();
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
            navHome = new Navigation[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                slotHome[i] = ((RectTransform)slots[i].transform).anchoredPosition;
                var sel = slots[i].GetComponent<Selectable>();
                if (sel != null) navHome[i] = sel.navigation;
            }
            if (frontRowLabel != null) frontLabelHome = frontRowLabel.anchoredPosition;
            if (backRowLabel != null) backLabelHome = backRowLabel.anchoredPosition;
        }

        /// <summary>적군 보기 = 출진 칸 좌우 반전 + 왼쪽을 바라봄, 대기 칸 숨김.</summary>
        private void ApplyView()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                var rt = (RectTransform)slots[i].transform;
                bool reserve = SquadState.IsReserve(i);
                slots[i].gameObject.SetActive(!(reserve && viewingEnemy));
                if (reserve) continue;
                rt.anchoredPosition = viewingEnemy ? Mirror(slotHome[i], rt.sizeDelta.x) : slotHome[i];
                slots[i].SetFacingLeft(viewingEnemy);
                // 적군 보기는 좌우가 뒤집혀 있으니 ←→ 이동도 바꾼다
                var sel = slots[i].GetComponent<Selectable>();
                if (sel != null && navHome != null)
                {
                    var nav = navHome[i];
                    if (viewingEnemy) { var l = nav.selectOnLeft; nav.selectOnLeft = nav.selectOnRight; nav.selectOnRight = l; }
                    sel.navigation = nav;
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

        /// <summary>왼쪽 위 기준 위치를 좌우로 뒤집는다 (가운데가 mirrorSumX / 2 를 기준으로).</summary>
        private Vector2 Mirror(Vector2 pos, float width) => new Vector2(mirrorSumX - pos.x - width, pos.y);

        public void OnClickBack()
        {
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

        public void SelectSlot(int slot)
        {
            selected = slot;
            Refresh();
        }

        public void BeginDrag(int slot, PointerEventData e)
        {
            if (viewingEnemy || readOnly) { dragFrom = -1; return; } // 적군 · 전투 중 보기는 읽기 전용
            if (squad == null || squad.IsEmpty(slot)) { dragFrom = -1; return; }
            if (squad.slots[slot].IsRecovering) { dragFrom = -1; return; } // 회복소 유닛은 잠김
            dragFrom = slot;
            var frames = squad.slots[slot].data.idleFrames;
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
            if (viewingEnemy || readOnly || dragFrom < 0 || slot == dragFrom || !squad.IsOpen(slot)) return;
            if (!squad.IsEmpty(slot) && squad.slots[slot].IsRecovering) return; // 회복소 유닛 자리에는 못 놓음
            squad.Swap(dragFrom, slot);
            selected = slot;
            Refresh();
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
                if (squad.IsEmpty(slot) || squad.slots[slot].IsRecovering) return; // 빈 칸 · 회복소 유닛은 못 집음
                keyboardHeld = slot;
                var frames = squad.slots[slot].data.idleFrames;
                dragGhost.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                dragGhost.gameObject.SetActive(dragGhost.sprite != null);
                dragGhost.transform.SetAsLastSibling();
                selected = slot;
                Refresh();
                return;
            }
            if (!squad.IsOpen(slot)) return; // 아직 열지 않은 대기 칸
            if (slot != keyboardHeld && !(!squad.IsEmpty(slot) && squad.slots[slot].IsRecovering))
            {
                squad.Swap(keyboardHeld, slot);
                selected = slot;
            }
            DropKeyboardHold();
            Refresh();
        }

        private void DropKeyboardHold()
        {
            if (keyboardHeld < 0) return;
            keyboardHeld = -1;
            if (dragGhost != null && dragFrom < 0) dragGhost.gameObject.SetActive(false);
        }

        /// <summary>Esc · Backspace: 들고 있으면 내려놓기만, 아니면 창 닫기 (Back).</summary>
        public void OnKeyboardCancel()
        {
            if (keyboardHeld >= 0) { DropKeyboardHold(); return; }
            OnClickBack();
        }

        private void LateUpdate()
        {
            // 키보드로 집은 그림은 커서가 있는 칸 위에 떠 있다
            if (keyboardHeld < 0 || dragGhost == null || selected < 0 || selected >= slots.Length || slots[selected] == null) return;
            var target = (RectTransform)slots[selected].transform;
            dragGhost.rectTransform.position = target.TransformPoint(target.rect.center) + target.TransformVector(new Vector3(0f, 60f, 0f));
        }

        // ── 스킬 장착 ──

        public void OnClickActiveSkill(int index)
        {
            // 액티브는 고르지 않는다 (배운 기술 모두 사용, 자동 · 적은 그중 가장 좋은 것) — 누르면 아무 일도 없음
        }

        public void OnClickPassiveSkill(int index)
        {
            var m = SelectedMember;
            if (viewingEnemy || readOnly || m == null || !m.IsPassiveLearned(index) || m.GetPassive(index) == null) return;
            m.TogglePassive(index); // 패시브는 각각 켜고 끈다
            RefreshInfo();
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

        // ── 화면 갱신 ──

        /// <summary>리더 효과 · 패시브로 오른 능력치 색 / 내린 능력치 색</summary>
        public const string BonusColorHex = "#6EE36E";
        public const string PenaltyColorHex = "#FF6B6B";
        private static string Colored(string text, float factor) =>
            $"<color={(factor > 1f ? BonusColorHex : PenaltyColorHex)}>{text}</color>";

        private SquadMember SelectedMember => Current != null && !Current.IsEmpty(selected) ? Current.slots[selected] : null;

        private void Refresh()
        {
            var cur = Current;
            for (int i = 0; i < slots.Length; i++)
                slots[i].Bind(cur.IsEmpty(i) ? null : cur.slots[i], i == selected, !cur.IsOpen(i));
            string block = StartBlockReason();
            if (startButton != null) startButton.interactable = block == null;
            if (hintText != null) hintText.text = readOnly ? "전투 중에는 보기만 할 수 있습니다" : block ?? "";
            RefreshInfo();
        }

        private void RefreshInfo()
        {
            var m = SelectedMember;
            infoContent.SetActive(m != null);
            skillContent.SetActive(m != null);
            if (m == null) return;

            var d = m.data;
            costText.text = d.cost.ToString();
            nameText.text = (d.isLeader ? "★" : "") + d.unitName;
            levelText.text = $"Lv.{m.level}";
            expFill.fillAmount = m.ExpRatio;
            expText.text = m.level >= SquadMember.MaxLevel ? "MAX" : $"{m.exp} / {m.ExpNeed}";
            classText.text = UnitTextUtil.ToKorean(d.classTypes);
            weaponText.text = UnitTextUtil.ToKorean(d.weaponType);
            if (weaknessText != null) weaknessText.text = UnitTextUtil.WeaknessLine(d);
            if (leaderText != null) leaderText.text = UnitDetailView.LeaderEffectText(d);
            // 특성: 이름 칸 + 마우스를 올리면 설명
            for (int i = 0; i < traitChips.Length; i++)
                if (traitChips[i] != null) traitChips[i].Set(i < m.traits.Count ? TraitTable.Get(m.traits[i]) : null);
            traitHint = m.traits.Count == 0 ? "특성 없음" : "특성에 마우스를 올리면 설명이 보입니다";
            HideTraitTip();

            // 리더 효과 · 켜진 패시브의 자신 능력치 ±% · 특성을 합친 값 하나로 (오르면 초록, 내리면 빨강)
            // 레벨업으로 오른 만큼은 원래 능력치로 본다 → 색을 넣지 않는다 (12-22)
            var factors = Current.LeaderStatFactors(selected);
            var onPassives = m.OnPassives;
            for (int i = 0; i < factors.Length; i++) factors[i] *= PassiveSkillData.SelfFactor(onPassives, i);
            factors[2] *= Current.RowClassDefenseFactor(selected); // 대열 유지
            factors[2] *= Current.SwornBrotherDefenseFactor(selected); // 의형제 (특성)
            for (int i = 0; i < statValues.Length; i++)
            {
                if (statValues[i] == null) continue;
                if (i == UnitDetailView.GuardStatIndex)
                {
                    // 가드 확률: 켜진 가드 패시브 + 자신 ± + 같은 열 아군 + (전투 규칙과 같게)
                    int g = Current.GuardChance(selected, out int gBase);
                    statValues[i].text = g == gBase ? UnitDetailView.FormatValue(g, i)
                        : Colored(UnitDetailView.FormatValue(g, i), g > gBase ? 2f : 0f);
                    continue;
                }
                int fi = i < UnitDetailView.StatFactorIndex.Length ? UnitDetailView.StatFactorIndex[i] : -1;
                if (fi < 0 || fi >= factors.Length) { statValues[i].text = UnitDetailView.FormatStat(d, i); continue; }
                Current.TraitStat(selected, fi, out int tPct, out int tFlat);
                Current.SquadTraitStat(selected, fi, out int sPct, out int sFlat); // 후방 지휘 (다른 아군이 줌) · 외톨이 · 충성
                float factor = factors[fi] * Mathf.Max(0f, 1f + sPct / 100f);
                int baseV = UnitDetailView.BaseStat(d, i);
                // 공격 · 방어의 더하기 (레벨업)는 배율 전에 (전투 계산과 같게)
                bool preFlat = fi == TraitTable.ATK || fi == TraitTable.DEF;
                int v = preFlat ? Mathf.RoundToInt((baseV + tFlat) * factor * Mathf.Max(0f, 1f + tPct / 100f))
                    : Mathf.RoundToInt(baseV * factor * Mathf.Max(0f, 1f + tPct / 100f)) + tFlat + sFlat;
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
                activeCards[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? UnitDetailView.RowPrefix(sk.usableRow) + UnitTextUtil.SkillDescWithTarget(sk) : null,
                    m.IsActiveLearned(i), SkillSlotView.NeedShort(true, i, viewingEnemy), true);
            }
            for (int i = 0; i < passiveCards.Length; i++)
            {
                var sk = m.GetPassive(i);
                passiveCards[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? UnitDetailView.RowPrefix(sk.usableRow) + sk.description : null,
                    m.IsPassiveLearned(i), SkillSlotView.NeedShort(false, i, viewingEnemy), m.IsPassiveOn(i));
            }
        }
    }
}
