using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 가방 창 (GDD 20장, 12-21): 전투 사이 [가방] 버튼으로 연다. 오브젝트는 빌드 스크립트가 만든다.
    ///   아이템 칸을 누르면: 회복 · 부활 = 쓸 아군 고르기 / 전고 · 탁주 = 바로 (다음 전투에 적용) / 병법서 = 여기서는 못 씀.
    ///   Esc · Backspace = 아군 고르기 취소 → 한 번 더 = 닫기.
    ///   12-21: 아군은 실제 진형처럼 (후열 · 전열 2줄 × 위 · 가운데 · 아래, 오른쪽에 대기 4칸) 늘 보이고, HP 게이지가 있다.
    ///   회복 · 부활을 쓰면 게이지가 차오르고 숫자가 올라간 뒤에 끝난다. 위에 공적.
    /// </summary>
    public class BagPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text messageText;
        public Button[] slots;
        public Image[] slotIcons;
        public Text[] slotIconTexts;
        public Text[] slotNames;
        public Text[] slotDescs;
        public GameObject targetRoot;
        public Text targetTitle;
        public Button[] targetButtons;
        public Text[] targetLabels;
        [Tooltip("아군 칸마다 HP 숫자")]
        public Text[] targetHpTexts;
        [Tooltip("아군 칸마다 HP 게이지 채움 (왼쪽 기준, 가로 크기로 비율)")]
        public RectTransform[] targetHpFills;
        public Image[] targetHpFillImages;
        [Tooltip("위: 공적 (PR) · 모은 전리품 (캠페인)")]
        public Text moneyText;
        public Button closeButton;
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

        private RunItems runItems;
        private SquadState squad;
        private BagItem selected;
        private Action closed;
        private bool animating; // 회복 연출 중에는 누르지 않는다

        public bool IsOpen => gameObject.activeSelf;

        public void Open(RunItems run, SquadState s, Action onClosed)
        {
            runItems = run;
            squad = s;
            closed = onClosed;
            selected = null;
            animating = false;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            var c = runItems as CampaignProgress;
            SetMessage(c != null && c.HealFactor != 1f ? $"쓸 아이템을 고르세요.  <color=#9fd8ff>땅 특성 「{c.AttackingTrait.traitName}」 {c.AttackingTrait.effectText}</color>"
                : "쓸 아이템을 고르세요. (회복 · 부활은 아군을 고른다 · 전고 · 탁주는 다음 전투에 적용)");
            Refresh();
            SelectFirstSlot();
        }

        public void OnClickSlot(int i)
        {
            if (animating) return;
            if (runItems == null || i < 0 || i >= runItems.bag.items.Count) return;
            var it = runItems.bag.items[i];
            if (ItemInfo.NeedsTarget(it.kind))
            {
                selected = it;
                SetMessage(it.kind == ItemKind.HealRow
                    ? $"「{it.Name}」을(를) 쓸 열의 아군을 고르세요. 그 열의 아군 모두 회복한다. (Esc = 취소)"
                    : $"「{it.Name}」을(를) 쓸 아군을 고르세요. (Esc = 취소)");
                Refresh();
                foreach (var b in targetButtons)
                    if (b != null && b.gameObject.activeSelf && b.interactable) { Select(b); break; }
                return;
            }
            selected = null;
            string result = runItems.UseItem(it, null, out string why);
            SetMessage(result ?? why);
            Refresh();
            // 12-22: 누른 칸에 커서를 그대로 (병법서처럼 지금 못 쓰는 물건을 눌러도 첫 칸으로 튀지 않게)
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
            foreach (var x in selected.kind == ItemKind.HealRow ? runItems.HealRowTargets(m) : new List<SquadMember> { m })
                healed.Add(new HealFrom { slot = squad.IndexOf(x), member = x, ratio = x.IsDead ? 0f : x.hpRatio, hp = x.CurrentHp });
            string result = runItems.UseItem(selected, m, out string why);
            if (result == null) { SetMessage(why); Refresh(); return; }
            selected = null;
            StartCoroutine(HealAnim(healed, result));
        }

        /// <summary>회복 연출용: 아군 칸과 쓰기 전 HP</summary>
        private struct HealFrom { public int slot; public SquadMember member; public float ratio; public int hp; }

        /// <summary>회복 연출: 게이지가 차오르고 HP 숫자가 올라간 뒤에 결과 문장 (12-21).</summary>
        private IEnumerator HealAnim(List<HealFrom> healed, string result)
        {
            animating = true;
            SetMessage("");
            Refresh();
            foreach (var h in healed) ShowHp(h.slot, h.member, h.ratio, h.hp); // 아이템 칸은 바로 줄고, 게이지는 쓰기 전 값에서 시작
            float t = 0f;
            while (t < healSeconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / healSeconds));
                foreach (var h in healed)
                    ShowHp(h.slot, h.member, Mathf.Lerp(h.ratio, h.member.hpRatio, k), Mathf.RoundToInt(Mathf.Lerp(h.hp, h.member.CurrentHp, k)));
                yield return null;
            }
            foreach (var h in healed) ShowHp(h.slot, h.member, h.member.hpRatio, h.member.CurrentHp);
            animating = false;
            SetMessage(result);
            Refresh();
            SelectFirstSlot();
        }

        public void OnClickClose()
        {
            if (animating) return;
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
                SetMessage("쓸 아이템을 고르세요.");
                Refresh();
                SelectFirstSlot();
                return;
            }
            OnClickClose();
        }

        private void Refresh()
        {
            var items = runItems != null ? runItems.bag.items : null;
            for (int i = 0; slots != null && i < slots.Length; i++)
            {
                var it = items != null && i < items.Count ? items[i] : null;
                if (slots[i] == null) continue;
                bool open = i < Bag.Capacity; // 상점에서 늘리기 전 칸은 '잠긴 칸'으로 보인다 (12-23)
                slots[i].interactable = it != null;
                if (i < slotIcons.Length && slotIcons[i] != null) slotIcons[i].color = it != null ? ItemInfo.ColorOf(it.kind) : emptySlotColor;
                if (i < slotIconTexts.Length && slotIconTexts[i] != null) slotIconTexts[i].text = it != null ? ItemInfo.Icon(it.kind, it.bookClass) : "";
                if (i < slotNames.Length && slotNames[i] != null)
                    slotNames[i].text = !open ? "<color=#666666>잠긴 칸</color>" : it == null ? "<color=#888888>빈 칸</color>"
                        : (it == selected ? "<color=#ffd27a>▶ </color>" : "") + it.Name + (it.count > 1 ? $" ×{it.count}" : "");
                if (i < slotDescs.Length && slotDescs[i] != null) slotDescs[i].text = it != null ? ItemInfo.Desc(it.kind, it.bookClass) : open ? "" : RunState.InCampaign ? "" : "<color=#666666>메인 화면 공적 상점에서 늘린다.</color>";
            }
            bool targeting = selected != null;
            // 아군은 늘 실제 진형처럼 보인다. 아이템을 고르면 쓸 수 있는 아군만 누를 수 있다 (12-21)
            if (targetRoot != null) targetRoot.SetActive(true);
            if (targetTitle != null) targetTitle.text = targeting ? $"<color=#ffd27a>「{selected.Name}」을(를) 쓸 아군을 고르세요</color>" : "부대";
            if (moneyText != null) moneyText.text = runItems != null ? runItems.MoneyText : "";
            for (int i = 0; targetButtons != null && i < targetButtons.Length; i++)
            {
                var b = targetButtons[i];
                if (b == null) continue;
                var m = squad != null && !squad.IsEmpty(i) ? squad.slots[i] : null;
                bool can = targeting && m != null && runItems.CanUseOn(selected.kind, m);
                b.interactable = can;
                var img = b.GetComponent<Image>();
                if (img != null) img.color = m == null ? emptySlotColor : !targeting || can ? targetColor : targetOffColor;
                if (i < targetLabels.Length && targetLabels[i] != null)
                    targetLabels[i].text = m == null ? (squad != null && !squad.IsOpen(i) ? "<color=#555555>잠긴 칸</color>" : "<color=#777777>빈 칸</color>") : $"{(m.IsLeader ? "★" : "")}{m.data.unitName} <size=17><color=#cccccc>Lv{m.level}</color></size>";
                if (m == null) { ShowHp(i, null, 0f, 0); continue; }
                if (!animating) ShowHp(i, m, m.IsDead ? 0f : m.hpRatio, m.CurrentHp);
            }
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

        private void SetMessage(string text)
        {
            if (messageText != null) messageText.text = text ?? "";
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
