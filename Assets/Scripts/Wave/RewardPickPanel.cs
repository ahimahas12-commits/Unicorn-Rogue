using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnicornRogue.Battle;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 전투 뒤 보상 고르기 (GDD 20장, 12-21): 3장 중 1장. 오브젝트는 빌드 스크립트가 만든다.
    ///   아래에 지금 가방 3칸. 가방이 꽉 차 못 받는 아이템을 고르면 "버릴 칸 고르기" (취소 가능).
    ///   12-23: 버릴 칸도 누르면 고르기만 → [받기] 또는 같은 칸 더블클릭으로 바꾼다.
    ///   [넘기기] = 아무것도 받지 않음.
    ///   [가방] (12-22): 가방 창을 위에 띄워 아이템을 쓴다. 닫으면 이 화면으로, 자리가 생겼으면 고른 보상을 바로 받을 수 있다.
    ///   12-27: 창 없이 어두운 전장 위에 큰 카드 3장 (기술 카드와 같은 틀). 자세한 설명은 마우스를 올린 카드 · 가방 칸만.
    ///   12-21: 카드를 누르면 고르기만 (색이 바뀜) → [받기]을 눌러야 받는다. 키보드는 카드에서 엔터 → 커서가 [받기]으로.
    /// </summary>
    public class RewardPickPanel : MonoBehaviour, IHoverPanel
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text messageText;
        public Button[] cards;
        [Tooltip("카드 · 가방 칸의 그림 · 글자 · 색 (cards · bagSlots와 같은 순서)")]
        public SkillCardView[] cardViews;
        public Button[] bagSlots;
        public SkillCardView[] bagViews;
        [Tooltip("가방 칸 위의 글: 평소 '가방', 칸에 마우스를 올리면 그 아이템 설명")]
        public Text bagLabel;
        [Tooltip("아이템 그림 (ItemInfo.PictureFiles 순서)")]
        public Sprite[] itemPictures;
        [Tooltip("가방을 여는 동안 이 화면을 감춘다")]
        public CanvasGroup group;
        [Tooltip("[받기] / [바꾸기]")]
        public Text confirmLabel;
        public Button skipButton;
        public Button cancelButton;
        [Tooltip("고른 카드를 받는 버튼 (12-21)")]
        public Button confirmButton;
        [Tooltip("가방 창을 열어 아이템을 쓰는 버튼 (12-22)")]
        public Button bagButton;
        [Tooltip("카드마다 투명도 (나타나는 연출, 12-21)")]
        public CanvasGroup[] cardGroups;
        [Tooltip("카드 하나가 아래에서 올라오며 나타나는 시간 (초)")]
        public float cardAppearSeconds = 0.3f;
        [Tooltip("다음 카드가 나오기까지 (초)")]
        public float cardAppearStagger = 0.15f;
        [Tooltip("올라오는 거리 (px)")]
        public float cardAppearRise = 40f;
        [Tooltip("이 시간 안에 같은 카드를 두 번 누르면 바로 받는다 (초)")]
        public float doubleClickSeconds = 0.35f;

        /// <summary>HoverRelay 번호: 카드 = 0부터, 가방 칸 = 여기부터</summary>
        public const int BagHover = 10;

        private RunItems runItems;
        private List<RewardOption> options;
        private RewardOption discarding; // 가방이 꽉 차 버릴 칸을 고르는 중인 보상
        private bool done;
        private int picked = -1;         // 고른 카드 (아직 받지 않음)
        private int mouseAt = -1, cursorAt = -1; // 마우스 · 키보드 커서가 있는 칸 (HoverRelay 번호)
        private int lastClickCard = -1;
        private float lastClickTime;
        private int pickedSlot = -1;     // 버리려고 고른 가방 칸 (아직 바꾸지 않음)
        private int lastClickSlot = -1;

        private string pickTitle = "";

        /// <summary>고른 결과 문장 (대화창용, 없으면 "")</summary>
        public string Result { get; private set; }

        /// <summary>받은 보상 ([넘기기]면 null)</summary>
        public RewardOption Taken { get; private set; }

        /// <summary>[가방]를 눌렀을 때 (컨트롤러가 가방 창을 띄우고, 닫히면 OnBagClosed를 부른다)</summary>
        public System.Action OpenBag { get; set; }

        public IEnumerator Run(RunItems run, List<RewardOption> list, string title)
        {
            runItems = run;
            options = list;
            discarding = null;
            done = false;
            picked = -1;
            pickedSlot = lastClickSlot = -1;
            mouseAt = cursorAt = -1;
            SetHidden(false);
            Result = "";
            Taken = null;
            pickTitle = title;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            lastClickCard = -1;
            Refresh();
            Select(cards != null && cards.Length > 0 ? cards[0] : null);
            StartCoroutine(AppearCards());
            while (!done) yield return null;
            StopAllCoroutines();
            SetCardsVisible();
            gameObject.SetActive(false);
        }

        /// <summary>카드가 왼쪽부터 하나씩, 살짝 아래에서 올라오며 흐릿하게 → 또렷하게 나타난다 (12-21).</summary>
        private IEnumerator AppearCards()
        {
            if (cards == null) yield break;
            for (int i = 0; i < cards.Length; i++) SetCard(i, 0f);
            float t = 0f;
            float total = cardAppearSeconds + cardAppearStagger * (cards.Length - 1);
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                for (int i = 0; i < cards.Length; i++)
                    SetCard(i, Mathf.Clamp01((t - cardAppearStagger * i) / Mathf.Max(0.01f, cardAppearSeconds)));
                yield return null;
            }
            SetCardsVisible();
        }

        private void SetCard(int i, float k)
        {
            if (cards[i] == null) return;
            float e = 1f - (1f - k) * (1f - k); // 끝에서 부드럽게 멈춤
            var rt = (RectTransform)cards[i].transform;
            var v = cardViews[i];
            rt.anchoredPosition = v.restPosition + new Vector2(0f, (i == picked ? v.lift : 0f) - cardAppearRise * (1f - e));
            if (cardGroups != null && i < cardGroups.Length && cardGroups[i] != null) cardGroups[i].alpha = e;
        }

        private void SetCardsVisible()
        {
            if (cards == null) return;
            for (int i = 0; i < cards.Length; i++) SetCard(i, 1f);
        }

        /// <summary>카드: 고르기만 한다 (받는 건 [받기]).</summary>
        public void OnClickCard(int i)
        {
            if (done || discarding != null || options == null || i < 0 || i >= options.Count) return;
            // 같은 카드를 빠르게 두 번 누르면 (더블클릭) 바로 받는다 (12-21)
            bool twice = lastClickCard == i && Time.unscaledTime - lastClickTime <= doubleClickSeconds;
            lastClickCard = i;
            lastClickTime = Time.unscaledTime;
            picked = i;
            if (twice) { lastClickCard = -1; OnClickConfirm(); return; }
            Refresh();
            Select(confirmButton);
        }

        /// <summary>[받기]: 고른 카드를 받는다. 가방이 꽉 찼으면 버릴 칸 고르기, 버릴 칸까지 골랐으면 바꾼다.</summary>
        public void OnClickConfirm()
        {
            if (done) return;
            if (discarding != null) { SwapPicked(); return; }
            if (options == null || picked < 0 || picked >= options.Count) return;
            var o = options[picked];
            if (runItems.TakeReward(o))
            {
                Taken = o;
                Finish($"「{o.Name}」 획득");
                return;
            }
            // 가방이 꽉 참: 버릴 칸 고르기
            discarding = o;
            pickedSlot = lastClickSlot = -1;
            Refresh();
            Select(bagSlots != null && bagSlots.Length > 0 ? bagSlots[0] : null);
        }

        /// <summary>버릴 칸: 고르기만 한다 (바꾸는 건 [받기] 또는 같은 칸 더블클릭, 12-23).</summary>
        public void OnClickBagSlot(int i)
        {
            if (done || discarding == null || i < 0 || i >= runItems.bag.items.Count) return;
            bool twice = lastClickSlot == i && Time.unscaledTime - lastClickTime <= doubleClickSeconds;
            lastClickSlot = i;
            lastClickTime = Time.unscaledTime;
            pickedSlot = i;
            if (twice) { SwapPicked(); return; }
            Refresh();
            Select(confirmButton);
        }

        /// <summary>고른 칸을 버리고 고른 보상을 받는다.</summary>
        private void SwapPicked()
        {
            if (discarding == null || pickedSlot < 0 || pickedSlot >= runItems.bag.items.Count) return;
            var old = runItems.bag.items[pickedSlot];
            string oldName = old.Name;
            if (!runItems.TakeReward(discarding, old)) return;
            Taken = discarding;
            Finish($"「{oldName}」을(를) 버리고 「{discarding.Name}」 획득");
        }

        /// <summary>[가방]: 아이템을 써서 자리를 만들 수 있다 (12-22).</summary>
        public void OnClickBag()
        {
            if (done || OpenBag == null) return;
            SetHidden(true); // 가방은 전장의 아군을 직접 누른다 (12-27)
            OpenBag();
        }

        private void SetHidden(bool on)
        {
            if (group == null) return;
            group.alpha = on ? 0f : 1f;
            group.blocksRaycasts = !on;
        }

        public void OnHover(int id, bool on, bool mouse)
        {
            if (mouse) { if (on) mouseAt = id; else if (mouseAt == id) mouseAt = -1; }
            else { if (on) cursorAt = id; else if (cursorAt == id) cursorAt = -1; }
            if (!done && options != null) Refresh();
        }

        /// <summary>가방 창이 닫힘: 버릴 칸을 고르던 중이었는데 자리가 생겼으면 고른 보상으로 돌아간다.</summary>
        public void OnBagClosed()
        {
            if (done || runItems == null) return;
            SetHidden(false);
            pickedSlot = lastClickSlot = -1; // 아이템을 써서 칸이 당겨졌을 수 있다
            if (discarding != null && runItems.bag.CanAdd(discarding.kind, discarding.bookClass))
            {
                discarding = null;
                Refresh();
                Select(confirmButton);
                return;
            }
            Refresh();
            Select(bagButton);
        }

        public void OnClickSkip()
        {
            if (done || discarding != null) return;
            Finish("보상을 받지 않았다.");
        }

        public void OnClickCancel()
        {
            if (done || discarding == null) return;
            discarding = null;
            pickedSlot = lastClickSlot = -1;
            Refresh();
            Select(picked >= 0 && cards != null && picked < cards.Length ? cards[picked] : cards != null && cards.Length > 0 ? cards[0] : null);
        }

        /// <summary>Esc · Backspace: 버릴 칸 고르기 중이면 취소</summary>
        public void OnCancelKey() => OnClickCancel();

        private void Finish(string result)
        {
            Result = result;
            done = true;
        }

        private void Refresh()
        {
            bool discard = discarding != null;
            int at = mouseAt >= 0 ? mouseAt : cursorAt;
            for (int i = 0; cards != null && i < cards.Length; i++)
            {
                var o = options != null && i < options.Count ? options[i] : null;
                if (cards[i] == null) continue;
                cards[i].gameObject.SetActive(o != null);
                if (o == null) continue;
                var v = cardViews[i];
                v.SetContent(ItemInfo.Picture(itemPictures, o.kind, o.bookClass), o.Name, ItemInfo.Word(o.kind, o.bookClass), 0);
                v.SetState(!discard || i == picked, i == picked, at == i); // 버릴 칸을 고르는 동안은 고른 카드만 밝게
                cards[i].interactable = !discard;
            }
            var items = runItems != null ? runItems.bag.items : null;
            for (int i = 0; bagSlots != null && i < bagSlots.Length; i++)
            {
                var it = items != null && i < items.Count ? items[i] : null;
                if (bagSlots[i] == null) continue;
                bagViews[i].Show(i < Bag.Capacity);
                bagViews[i].SetContent(it != null ? ItemInfo.Picture(itemPictures, it.kind, it.bookClass) : null, it != null && it.count > 1 ? $"×{it.count}" : "", "", 0);
                bagViews[i].SetState(true, discard && i == pickedSlot, it != null && (discard || at == BagHover + i));
                bagSlots[i].interactable = discard && it != null;
            }
            if (bagButton != null) bagButton.gameObject.SetActive(OpenBag != null);
            if (skipButton != null) skipButton.gameObject.SetActive(!discard);
            if (confirmButton != null) confirmButton.interactable = discard ? pickedSlot >= 0 : picked >= 0;
            if (confirmLabel != null) confirmLabel.text = discard ? "바꾸기" : "받기";
            if (cancelButton != null) cancelButton.gameObject.SetActive(discard);
            if (titleText != null) titleText.text = discard ? "가방이 꽉 찼다. 버릴 것을 고르세요" : pickTitle;

            // 자세한 설명: 마우스를 올렸거나 커서가 있는 것만
            int slot = at - BagHover;
            var hovered = slot >= 0 && items != null && slot < items.Count ? items[slot] : null;
            if (bagLabel != null) bagLabel.text = hovered != null ? $"{hovered.Name}  <color=#c8d2e6>{ItemInfo.Desc(hovered.kind, hovered.bookClass)}</color>" : "가방";
            if (messageText != null) messageText.text = at >= 0 && at < BagHover && options != null && at < options.Count ? options[at].Desc : "";
        }

        private static void Select(Selectable s)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s != null ? s.gameObject : null);
        }
    }
}
