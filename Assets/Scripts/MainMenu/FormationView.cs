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
        public Text leaderText;
        public Text[] statValues = new Text[7];

        [Header("오른쪽 스킬")]
        public GameObject skillContent;
        public FormationSkillCard[] activeCards = new FormationSkillCard[3];
        public FormationSkillCard[] passiveCards = new FormationSkillCard[3];

        [Header("버튼")]
        public Button startButton;
        public Button backButton;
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
        private Vector2 frontLabelHome, backLabelHome;
        private Action onClose;
        private Action onStart;
        private bool requireLeader;
        private int selected = -1;
        private int dragFrom = -1;

        /// <param name="closed">Back을 눌렀을 때</param>
        /// <param name="started">Start를 눌렀을 때 (null이면 Start 버튼 꺼짐)</param>
        /// <param name="needLeader">리더가 출진 칸에 있어야 시작 가능</param>
        /// <param name="enemy">전투 전 정비: 볼 수 있는 적 부대 (있으면 Back 대신 [아군] [적군])</param>
        public void Open(SquadState state, Action closed, Action started = null, bool needLeader = false, SquadState enemy = null)
        {
            RememberLayout();
            squad = state;
            enemySquad = enemy;
            viewingEnemy = false;
            if (backButton != null) backButton.gameObject.SetActive(enemy == null);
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
            viewingEnemy = enemy;
            ApplyView();
        }

        /// <summary>지금 보고 있는 부대 (아군 / 적군).</summary>
        private SquadState Current => viewingEnemy && enemySquad != null ? enemySquad : squad;

        private void RememberLayout()
        {
            if (slotHome != null) return;
            slotHome = new Vector2[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slotHome[i] = ((RectTransform)slots[i].transform).anchoredPosition;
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
            Refresh();
        }

        /// <summary>왼쪽 위 기준 위치를 좌우로 뒤집는다 (가운데가 mirrorSumX / 2 를 기준으로).</summary>
        private Vector2 Mirror(Vector2 pos, float width) => new Vector2(mirrorSumX - pos.x - width, pos.y);

        public void OnClickBack()
        {
            EndDrag();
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
            if (viewingEnemy) { dragFrom = -1; return; } // 적군은 읽기 전용
            if (squad == null || squad.IsEmpty(slot)) { dragFrom = -1; return; }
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
            if (viewingEnemy || dragFrom < 0 || slot == dragFrom) return;
            squad.Swap(dragFrom, slot);
            selected = slot;
            Refresh();
        }

        public void EndDrag()
        {
            dragFrom = -1;
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);
        }

        // ── 스킬 장착 ──

        public void OnClickActiveSkill(int index)
        {
            var m = SelectedMember;
            if (viewingEnemy || m == null || !m.IsActiveLearned(index) || m.GetActive(index) == null) return;
            m.equippedActive = index;
            RefreshInfo();
        }

        public void OnClickPassiveSkill(int index)
        {
            var m = SelectedMember;
            if (viewingEnemy || m == null || !m.IsPassiveLearned(index) || m.GetPassive(index) == null) return;
            m.equippedPassive = index;
            RefreshInfo();
        }

        // ── 화면 갱신 ──

        /// <summary>리더 효과로 오른 능력치 색</summary>
        public const string BonusColorHex = "#6EE36E";
        private static string Bonus(string text) => $"<color={BonusColorHex}>{text}</color>";

        private SquadMember SelectedMember => Current != null && !Current.IsEmpty(selected) ? Current.slots[selected] : null;

        private void Refresh()
        {
            var cur = Current;
            for (int i = 0; i < slots.Length; i++)
                slots[i].Bind(cur.IsEmpty(i) ? null : cur.slots[i], i == selected);
            string block = StartBlockReason();
            if (startButton != null) startButton.interactable = block == null;
            if (hintText != null) hintText.text = block ?? "";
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
            expText.text = $"{m.exp} / {SquadMember.ExpToNext}";
            classText.text = UnitTextUtil.ToKorean(d.classTypes);
            weaponText.text = UnitTextUtil.ToKorean(d.weaponType);
            if (leaderText != null) leaderText.text = UnitDetailView.LeaderEffectText(d);
            // 리더 효과가 켜진 능력치는 더한 값 하나를 초록색으로
            var factors = Current.LeaderStatFactors(selected);
            int[] baseValues = { d.stats.hp, d.stats.attack, d.stats.defense, d.stats.accuracy, d.stats.evasion, d.stats.critRate, d.stats.speed };
            for (int i = 0; i < statValues.Length; i++)
            {
                if (statValues[i] == null) continue;
                bool up = i < factors.Length && !Mathf.Approximately(factors[i], 1f);
                if (!up) { statValues[i].text = UnitDetailView.FormatStat(d.stats, i); continue; }
                int v = Mathf.RoundToInt(baseValues[i] * factors[i]);
                statValues[i].text = Bonus(i == 5 ? $"{v}%" : v.ToString());
            }
            // 웨이브 중 다친 유닛은 HP를 "남은 / 최대"로
            if (statValues.Length > 0 && statValues[0] != null && m.hpRatio < 1f)
            {
                bool hpUp = !Mathf.Approximately(factors[0], 1f);
                int max = hpUp ? Mathf.Max(1, Mathf.RoundToInt(m.MaxHp * factors[0])) : m.MaxHp;
                int cur = m.IsDead ? 0 : Mathf.Clamp(Mathf.RoundToInt(max * m.hpRatio), 1, max);
                string hp = m.IsDead ? "쓰러짐" : $"{cur}/{max}";
                statValues[0].text = hpUp && !m.IsDead ? Bonus(hp) : hp;
            }

            for (int i = 0; i < activeCards.Length; i++)
            {
                var sk = m.GetActive(i);
                activeCards[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? UnitDetailView.RowPrefix(sk.usableRow) + sk.description : null,
                    m.IsActiveLearned(i), UnitData.ActiveLearnLevels[i], m.equippedActive == i);
            }
            for (int i = 0; i < passiveCards.Length; i++)
            {
                var sk = m.GetPassive(i);
                passiveCards[i].Set(sk != null ? sk.skillName : null,
                    sk != null ? UnitDetailView.RowPrefix(sk.usableRow) + sk.description : null,
                    m.IsPassiveLearned(i), UnitData.PassiveLearnLevels[i], m.equippedPassive == i);
            }
        }
    }
}
