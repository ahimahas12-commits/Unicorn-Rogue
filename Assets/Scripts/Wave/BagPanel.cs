using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnicornRogue.Battle;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 가방 화면 (GDD 20장, 12-21): 전투 사이 [가방] 버튼으로 연다. 오브젝트는 빌드 스크립트가 만든다.
    ///   아이템 카드를 누르면: 회복 · 부활 = 쓸 아군 고르기 / 전고 · 탁주 = 바로 (다음 전투에 적용) / 병법서 = 여기서는 못 씀.
    ///   Esc · Backspace = 아군 고르기 취소 → 한 번 더 = 닫기.
    ///   12-27: 창 없이 아이템이 기술 카드 자리에 놓인다. 지금 못 쓰는 카드는 회색 + 까닭.
    ///   전투 화면: 전장에 서 있는 아군을 바로 누른다 (fieldSlots). 쓰러진 아군은 흐린 그림 + 해골, 대기 유닛은 왼쪽 얼굴 칸.
    ///   천하 지도 (총공격): 전장이 없어서 가운데에 진형대로 놓인 아군 칸을 누른다.
    /// </summary>
    public class BagPanel : MonoBehaviour, IHoverPanel
    {
        [Header("빌드 스크립트가 연결 — 아이템 카드")]
        public Text messageText;
        public Button[] slots;
        public SkillCardView[] slotViews;
        [Tooltip("아이템 그림 (ItemInfo.PictureFiles 순서)")]
        public Sprite[] itemPictures;
        [Tooltip("공적 (PR) · 모은 전리품 (캠페인)")]
        public Text moneyText;
        public Button closeButton;

        [Header("아군 칸 (출진 6 + 대기 4)")]
        public Button[] targetButtons;
        public Text[] targetLabels;
        [Tooltip("HP 숫자 (천하 지도에서만 늘 보인다)")]
        public Text[] targetHpTexts;
        [Tooltip("HP 게이지 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform[] targetHpFills;
        public Image[] targetHpFillImages;

        [Header("전투 화면에서만")]
        [Tooltip("전장의 아군 칸 6개 (비어 있으면 천하 지도의 가방)")]
        public UnitSlotView[] fieldSlots;
        [Tooltip("쓰러진 아군의 흐린 그림 · 대기 유닛 얼굴")]
        public UIFrameAnimator[] targetPictures;
        [Tooltip("고를 수 있을 때: 쓰러진 아군의 발밑 고리 · 대기 유닛 얼굴 칸의 테두리")]
        public Image[] targetMarks;
        public GameObject[] targetSkulls;
        [Tooltip("차오를 HP (+숫자)")]
        public Text[] targetGains;
        public GameObject reserveLabel;

        [Header("색 · 시간")]
        public Color emptySlotColor = new Color(0.22f, 0.23f, 0.28f, 1f);
        [Tooltip("HP 게이지 색 (전투 화면 아군 HP 바와 같음)")]
        public Color hpColor = new Color(0.35f, 0.85f, 0.4f);
        [Tooltip("HP가 적을 때 (lowHpRatio 이하) 게이지 색")]
        public Color hpLowColor = new Color(0.9f, 0.3f, 0.3f);
        public float lowHpRatio = 0.3f;
        [Tooltip("회복 연출 시간 (초)")]
        public float healSeconds = 0.8f;
        public Color targetColor = new Color(0.3f, 0.4f, 0.55f);
        public Color targetOffColor = new Color(0.22f, 0.24f, 0.3f);
        [Tooltip("고를 수 있는 아군 표시 · 가리킨 아군 · 평소 얼굴 칸 테두리")]
        public Color markColor = new Color(0.35f, 1f, 0.5f, 1f);
        public Color markHoverColor = Color.white;
        public Color frameColor = new Color(0.047f, 0.059f, 0.094f, 1f);
        public Color deadTint = new Color(0.3f, 0.3f, 0.36f, 0.8f);

        /// <summary>HoverRelay 번호: 아이템 카드 = 0부터, 아군 칸 = 여기부터</summary>
        public const int TargetHover = 10;

        private RunItems runItems;
        private SquadState squad;
        private BagItem selected;
        private Action closed;
        private bool animating; // 회복 연출 중에는 누르지 않는다
        private string message = "";
        private int mouseAt = -1, cursorAt = -1; // 마우스 · 키보드 커서가 있는 칸 (HoverRelay 번호)

        private bool OnField => fieldSlots != null && fieldSlots.Length > 0;

        public bool IsOpen => gameObject.activeSelf;

        public void Open(RunItems run, SquadState s, Action onClosed)
        {
            runItems = run;
            squad = s;
            closed = onClosed;
            selected = null;
            animating = false;
            mouseAt = cursorAt = -1;
            if (targetGains != null) foreach (var g in targetGains) if (g != null) g.text = "";
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            message = IdleMessage;
            Refresh();
            SelectFirstSlot();
        }

        /// <summary>아무것도 고르지 않았을 때의 글 (회복량이 달라지는 땅이면 그 특성도).</summary>
        private string IdleMessage
        {
            get
            {
                if (runItems.bag.items.Count == 0) return "가방이 비었다.";
                var c = runItems as CampaignProgress;
                return "쓸 아이템을 고르세요" + (c != null && c.HealFactor != 1f ? $"\n<color=#9fd8ff>{c.AttackingTrait.traitName}: {c.AttackingTrait.effectText}</color>" : "");
            }
        }

        public void OnClickSlot(int i)
        {
            if (animating) return;
            if (runItems == null || i < 0 || i >= runItems.bag.items.Count) return;
            var it = runItems.bag.items[i];
            if (ItemInfo.NeedsTarget(it.kind))
            {
                selected = it;
                message = it.kind == ItemKind.HealRow ? "회복할 줄의 아군을 고르세요" : "쓸 아군을 고르세요";
                Refresh();
                foreach (var b in targetButtons)
                    if (b != null && b.gameObject.activeSelf && b.interactable) { Select(b); break; }
                return;
            }
            selected = null;
            string result = runItems.UseItem(it, null, out string why);
            message = result ?? why;
            Refresh();
            // 12-22: 누른 칸에 커서를 그대로
            if (slots != null && i < slots.Length && slots[i] != null && slots[i].gameObject.activeSelf && slots[i].interactable) Select(slots[i]);
            else SelectFirstSlot();
        }

        public void OnClickTarget(int i)
        {
            if (animating) return;
            if (runItems == null || selected == null || squad == null || squad.IsEmpty(i)) return;
            var m = squad.slots[i];
            // HP가 바뀔 아군들 (주먹밥 = 그 열 모두, 나머지 = 고른 한 명)과 쓰기 전 값
            var healed = new List<HealFrom>();
            foreach (var x in Affected(m))
                healed.Add(new HealFrom { slot = squad.IndexOf(x), member = x, ratio = x.IsDead ? 0f : x.hpRatio, hp = x.CurrentHp });
            string result = runItems.UseItem(selected, m, out string why);
            if (result == null) { message = why; Refresh(); return; }
            selected = null;
            StartCoroutine(HealAnim(healed, result));
        }

        /// <summary>고른 아이템을 이 아군에게 쓰면 HP가 바뀌는 아군들</summary>
        private List<SquadMember> Affected(SquadMember m) =>
            selected.kind == ItemKind.HealRow ? runItems.HealRowTargets(m) : new List<SquadMember> { m };

        /// <summary>회복 연출용: 아군 칸과 쓰기 전 HP</summary>
        private struct HealFrom { public int slot; public SquadMember member; public float ratio; public int hp; }

        /// <summary>회복 연출: 게이지가 차오르고 HP 숫자가 올라간 뒤에 결과 문장 (12-21).</summary>
        private IEnumerator HealAnim(List<HealFrom> healed, string result)
        {
            animating = true;
            message = "";
            Refresh();
            foreach (var h in healed)
            {
                var v = LiveView(h.slot, h.member);
                if (v != null)
                {
                    // 전장에 서 있는 아군: 전투 중 회복과 같은 연출. 값도 맞춰 두어 가방을 닫을 때 다시 차오르지 않게
                    v.Unit.hp = Mathf.Clamp(Mathf.RoundToInt(v.Unit.maxHp * h.member.hpRatio), 1, v.Unit.maxHp);
                    v.StartCoroutine(v.PlayHeal(v.Unit.hp, v.Unit.maxHp, 1f));
                }
                else ShowHp(h.slot, h.member, h.ratio, h.hp); // 게이지는 쓰기 전 값에서 시작
                SetGain(h.slot, h.member.CurrentHp - h.hp);
            }
            float t = 0f;
            while (t < healSeconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / healSeconds));
                foreach (var h in healed)
                    if (LiveView(h.slot, h.member) == null)
                        ShowHp(h.slot, h.member, Mathf.Lerp(h.ratio, h.member.hpRatio, k), Mathf.RoundToInt(Mathf.Lerp(h.hp, h.member.CurrentHp, k)));
                yield return null;
            }
            animating = false;
            message = result;
            Refresh();
            SelectFirstSlot();
        }

        public void OnClickClose()
        {
            if (animating) return;
            if (OnField) foreach (var v in fieldSlots) if (v != null) v.SetTargetMarker(0);
            gameObject.SetActive(false);
            var c = closed;
            closed = null;
            c?.Invoke();
        }

        /// <summary>Esc · Backspace</summary>
        public void OnCancelKey()
        {
            if (animating) return;
            if (selected != null)
            {
                selected = null;
                message = IdleMessage;
                Refresh();
                SelectFirstSlot();
                return;
            }
            OnClickClose();
        }

        public void OnHover(int id, bool on, bool mouse)
        {
            if (mouse) { if (on) mouseAt = id; else if (mouseAt == id) mouseAt = -1; }
            else { if (on) cursorAt = id; else if (cursorAt == id) cursorAt = -1; }
            if (runItems != null && !animating) Refresh();
        }

        /// <summary>지금 못 쓰는 까닭 (카드 맨 아래 한마디 자리). 쓸 수 있으면 null.</summary>
        private string Blocked(BagItem it)
        {
            switch (it.kind)
            {
                case ItemKind.Book: return "전투에서 못 씀";
                case ItemKind.WarDrum: return runItems.pendingMorale > 0 ? "이미 썼다" : runItems.morale >= BattleSimulator.MoraleMax ? "사기가 가득" : null;
                case ItemKind.Wine: return runItems.pendingAttackPercent > 0 ? "이미 썼다" : null;
            }
            for (int i = 0; squad != null && i < SquadState.TotalSlots; i++)
                if (!squad.IsEmpty(i) && runItems.CanUseOn(it.kind, squad.slots[i])) return null;
            return it.kind == ItemKind.Revive ? "쓰러진 아군 없음" : "다친 아군 없음";
        }

        private void Refresh()
        {
            int at = mouseAt >= 0 ? mouseAt : cursorAt;
            var items = runItems != null ? runItems.bag.items : null;
            string desc = null;
            for (int i = 0; slots != null && i < slots.Length; i++)
            {
                var it = items != null && i < items.Count ? items[i] : null;
                var v = slotViews[i];
                v.Show(i < Bag.Capacity); // 상점에서 늘리기 전 칸은 보이지 않는다
                string why = it != null ? Blocked(it) : null;
                v.SetContent(it != null ? ItemInfo.Picture(itemPictures, it.kind, it.bookClass) : null,
                    it != null ? it.Name + (it.count > 1 ? $" ×{it.count}" : "") : "", it != null ? why ?? ItemInfo.Word(it.kind, it.bookClass) : "", 0);
                v.SetState(it != null && why == null, it != null && it == selected, at == i);
                if (it != null && at == i && it != selected) desc = ItemInfo.Desc(it.kind, it.bookClass);
            }
            if (messageText != null) messageText.text = desc ?? message;
            if (moneyText != null) moneyText.text = runItems != null ? runItems.MoneyText : "";

            // 가리킨 아군에게 쓰면 HP가 바뀌는 아군들 (주먹밥 = 한 줄 모두)
            int aim = at - TargetHover;
            List<SquadMember> aimed = null;
            if (selected != null && aim >= 0 && squad != null && !squad.IsEmpty(aim) && runItems.CanUseOn(selected.kind, squad.slots[aim])) aimed = Affected(squad.slots[aim]);

            bool anyReserve = false;
            for (int i = 0; targetButtons != null && i < targetButtons.Length; i++)
            {
                var b = targetButtons[i];
                if (b == null) continue;
                var m = squad != null && !squad.IsEmpty(i) ? squad.slots[i] : null;
                bool can = selected != null && m != null && runItems.CanUseOn(selected.kind, m);
                b.interactable = can;
                if (OnField)
                {
                    ShowFieldTarget(i, m, can, aimed != null && aimed.Contains(m), at == TargetHover + i);
                    anyReserve |= m != null && SquadState.IsReserve(i);
                }
                else ShowBoxTarget(i, m, can);
            }
            if (reserveLabel != null) reserveLabel.SetActive(anyReserve);
        }

        // ── 전투 화면: 전장의 아군 · 쓰러진 아군 · 대기 유닛 ──

        /// <summary>이 부대원이 살아서 서 있는 전장 칸 (없으면 null: 쓰러졌거나 대기 중)</summary>
        private UnitSlotView LiveView(int i, SquadMember m)
        {
            if (!OnField || i < 0 || i >= fieldSlots.Length) return null;
            var v = fieldSlots[i];
            return v != null && v.Unit != null && v.Unit.member == m && v.Unit.IsAlive ? v : null;
        }

        private void ShowFieldTarget(int i, SquadMember m, bool can, bool aimed, bool pointed)
        {
            targetButtons[i].gameObject.SetActive(m != null);
            if (m == null) return;
            var live = LiveView(i, m);
            if (live != null) live.SetTargetMarker(!can ? 0 : aimed ? 2 : 1);

            bool drawn = live == null; // 전장에 서 있지 않으면 여기서 그린다
            var pic = targetPictures[i];
            if (pic.gameObject.activeSelf != drawn) pic.gameObject.SetActive(drawn);
            if (drawn)
            {
                if (shownFrames[i] != m) { shownFrames[i] = m; pic.SetFrames(m.data.idleFrames, m.data.frameRate); }
                pic.SetPlaying(!m.IsDead && !m.IsRecovering);
                pic.target.color = m.IsDead || m.IsRecovering ? deadTint : Color.white;
            }
            targetSkulls[i].SetActive(drawn && m.IsDead);
            var mark = targetMarks[i];
            if (SquadState.IsReserve(i)) mark.color = !can ? frameColor : aimed ? markHoverColor : markColor;
            else
            {
                mark.enabled = drawn && can;
                mark.color = aimed ? markHoverColor : markColor;
            }
            // 전장의 아군은 이름이 저절로 뜬다. 나머지는 가리켰을 때만
            targetLabels[i].text = drawn && pointed ? $"{m.data.unitName}  Lv{m.level}" + (m.IsRecovering ? "\n회복소에서 쉬는 중" : "") : "";
            if (animating) return;
            ShowHp(i, drawn && !m.IsDead ? m : null, m.hpRatio, m.CurrentHp);
            SetGain(i, aimed ? Gain(m) : 0);
        }

        private readonly SquadMember[] shownFrames = new SquadMember[SquadState.TotalSlots];

        /// <summary>고른 아이템으로 차오를 HP</summary>
        private int Gain(SquadMember m)
        {
            float to = selected.kind == ItemKind.Revive ? ItemInfo.RevivePercent / 100f
                : Mathf.Min(1f, m.hpRatio + ItemInfo.HealRatio(selected.kind, m) * runItems.HealFactor);
            return Mathf.Max(1, Mathf.RoundToInt(m.MaxHp * to)) - m.CurrentHp;
        }

        private void SetGain(int i, int hp)
        {
            if (targetGains != null && i < targetGains.Length && targetGains[i] != null) targetGains[i].text = hp > 0 ? $"+{hp}" : "";
        }

        // ── 천하 지도: 진형대로 놓인 아군 칸 ──

        private void ShowBoxTarget(int i, SquadMember m, bool can)
        {
            // 아군은 늘 보인다. 아이템을 고르면 쓸 수 있는 아군만 누를 수 있다 (12-21)
            var img = targetButtons[i].GetComponent<Image>();
            if (img != null) img.color = m == null ? emptySlotColor : selected == null || can ? targetColor : targetOffColor;
            targetLabels[i].text = m == null ? (squad != null && !squad.IsOpen(i) ? "<color=#555555>잠긴 칸</color>" : "<color=#777777>빈 칸</color>") : $"{(m.IsLeader ? "★" : "")}{m.data.unitName} <size=17><color=#cccccc>Lv{m.level}</color></size>";
            if (m == null) ShowHp(i, null, 0f, 0);
            else if (!animating) ShowHp(i, m, m.IsDead ? 0f : m.hpRatio, m.CurrentHp);
        }

        /// <summary>아군 칸 HP 숫자 · 게이지 (m = null이면 숨김).</summary>
        private void ShowHp(int i, SquadMember m, float ratio, int hp)
        {
            var fill = targetHpFills != null && i < targetHpFills.Length ? targetHpFills[i] : null;
            var text = targetHpTexts != null && i < targetHpTexts.Length ? targetHpTexts[i] : null;
            if (fill != null)
            {
                var bg = fill.parent != null ? fill.parent.gameObject : fill.gameObject;
                bg.SetActive(m != null);
                fill.localScale = new Vector3(Mathf.Clamp01(ratio), 1f, 1f);
                var fi = targetHpFillImages != null && i < targetHpFillImages.Length ? targetHpFillImages[i] : null;
                if (fi != null) fi.color = ratio <= lowHpRatio ? hpLowColor : hpColor;
            }
            if (text != null)
            {
                text.gameObject.SetActive(m != null);
                if (m != null) text.text = m.IsDead && hp <= 0 ? "<color=#ff6a5a>쓰러짐</color>" : $"HP {hp} / {m.MaxHp}";
            }
        }

        private void SelectFirstSlot()
        {
            if (slots != null)
                foreach (var s in slots)
                    if (s != null && s.gameObject.activeSelf && s.interactable) { Select(s); return; }
            Select(closeButton);
        }

        private static void Select(Selectable s)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s != null ? s.gameObject : null);
        }
    }
}
