using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 전투 뒤 보상 고르기 (GDD 20장, 12-21): 3장 중 1장. 오브젝트는 빌드 스크립트가 만든다.
    ///   아래에 지금 가방 3칸. 가방이 꽉 차 못 받는 아이템을 고르면 "버릴 칸 고르기" (취소 가능).
    ///   12-23: 버릴 칸도 누르면 고르기만 → [확인] 또는 같은 칸 더블클릭으로 바꾼다.
    ///   [넘기기] = 아무것도 받지 않음.
    ///   [가방 열기] (12-22): 가방 창을 위에 띄워 아이템을 쓴다. 닫으면 이 화면으로, 자리가 생겼으면 고른 보상을 바로 받을 수 있다.
    ///   12-21: 카드를 누르면 고르기만 (색이 바뀜) → [확인]을 눌러야 받는다. 키보드는 카드에서 엔터 → 커서가 [확인]으로.
    /// </summary>
    public class RewardPickPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text messageText;
        public Button[] cards;
        public Image[] cardIcons;
        public Text[] cardIconTexts;
        public Text[] cardNames;
        public Text[] cardDescs;
        public Button[] bagSlots;
        public Image[] bagIcons;
        public Text[] bagIconTexts;
        public Text[] bagNames;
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
        public Color cardColor = new Color(0.25f, 0.27f, 0.33f, 1f);
        public Color pickedCardColor = new Color(0.75f, 0.55f, 0.2f, 1f);
        [Tooltip("버리려고 고른 가방 칸 색 / 보통 색")]
        public Color pickedSlotColor = new Color(0.75f, 0.55f, 0.2f, 1f);
        public Color slotColor = new Color(0.25f, 0.27f, 0.33f, 1f);
        public Color emptySlotColor = new Color(0.22f, 0.23f, 0.28f, 1f);

        private RunItems runItems;
        private List<RewardOption> options;
        private RewardOption discarding; // 가방이 꽉 차 버릴 칸을 고르는 중인 보상
        private bool done;
        private int picked = -1;         // 고른 카드 (아직 받지 않음)
        private Vector2[] cardBasePos;   // 카드 제자리 (나타나는 연출용)
        private int lastClickCard = -1;
        private float lastClickTime;
        private int pickedSlot = -1;     // 버리려고 고른 가방 칸 (아직 바꾸지 않음)
        private int lastClickSlot = -1;

        /// <summary>고른 결과 문장 (대화창용, 없으면 "")</summary>
        public string Result { get; private set; }

        /// <summary>받은 보상 ([넘기기]면 null)</summary>
        public RewardOption Taken { get; private set; }

        /// <summary>[가방 열기]를 눌렀을 때 (컨트롤러가 가방 창을 띄우고, 닫히면 OnBagClosed를 부른다)</summary>
        public System.Action OpenBag { get; set; }

        public IEnumerator Run(RunItems run, List<RewardOption> list, string title)
        {
            runItems = run;
            options = list;
            discarding = null;
            done = false;
            picked = -1;
            pickedSlot = lastClickSlot = -1;
            Result = "";
            Taken = null;
            if (titleText != null) titleText.text = title;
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
            if (cardBasePos == null || cardBasePos.Length != cards.Length)
            {
                cardBasePos = new Vector2[cards.Length];
                for (int i = 0; i < cards.Length; i++)
                    if (cards[i] != null) cardBasePos[i] = ((RectTransform)cards[i].transform).anchoredPosition;
            }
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
            if (cardBasePos != null && i < cardBasePos.Length) rt.anchoredPosition = cardBasePos[i] + new Vector2(0f, -cardAppearRise * (1f - e));
            if (cardGroups != null && i < cardGroups.Length && cardGroups[i] != null) cardGroups[i].alpha = e;
        }

        private void SetCardsVisible()
        {
            if (cards == null) return;
            for (int i = 0; i < cards.Length; i++) SetCard(i, 1f);
        }

        /// <summary>카드: 고르기만 한다 (받는 건 [확인]).</summary>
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

        /// <summary>[확인]: 고른 카드를 받는다. 가방이 꽉 찼으면 버릴 칸 고르기, 버릴 칸까지 골랐으면 바꾼다.</summary>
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

        /// <summary>버릴 칸: 고르기만 한다 (바꾸는 건 [확인] 또는 같은 칸 더블클릭, 12-23).</summary>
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

        /// <summary>[가방 열기]: 아이템을 써서 자리를 만들 수 있다 (12-22).</summary>
        public void OnClickBag()
        {
            if (done || OpenBag == null) return;
            OpenBag();
        }

        /// <summary>가방 창이 닫힘: 버릴 칸을 고르던 중이었는데 자리가 생겼으면 고른 보상으로 돌아간다.</summary>
        public void OnBagClosed()
        {
            if (done || runItems == null) return;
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
            for (int i = 0; cards != null && i < cards.Length; i++)
            {
                var o = options != null && i < options.Count ? options[i] : null;
                if (cards[i] == null) continue;
                cards[i].gameObject.SetActive(o != null);
                if (o == null) continue;
                cards[i].interactable = !discard;
                var img = cards[i].targetGraphic as Image;
                if (img != null) img.color = i == picked ? pickedCardColor : cardColor;
                if (i < cardIcons.Length && cardIcons[i] != null) cardIcons[i].color = o.Color;
                if (i < cardIconTexts.Length && cardIconTexts[i] != null) cardIconTexts[i].text = o.Icon;
                if (i < cardNames.Length && cardNames[i] != null) cardNames[i].text = o.Name;
                if (i < cardDescs.Length && cardDescs[i] != null) cardDescs[i].text = o.Desc;
            }
            var items = runItems != null ? runItems.bag.items : null;
            for (int i = 0; bagSlots != null && i < bagSlots.Length; i++)
            {
                var it = items != null && i < items.Count ? items[i] : null;
                bool on = i < Bag.Capacity;
                if (bagSlots[i] == null) continue;
                bagSlots[i].interactable = discard && it != null;
                var slotImg = bagSlots[i].targetGraphic as Image;
                if (slotImg != null) slotImg.color = discard && i == pickedSlot ? pickedSlotColor : slotColor;
                if (i < bagIcons.Length && bagIcons[i] != null) bagIcons[i].color = it != null ? ItemInfo.ColorOf(it.kind) : emptySlotColor;
                if (i < bagIconTexts.Length && bagIconTexts[i] != null) bagIconTexts[i].text = it != null ? ItemInfo.Icon(it.kind, it.bookClass) : "";
                if (i < bagNames.Length && bagNames[i] != null)
                    bagNames[i].text = !on ? "<color=#666666>잠긴 칸</color>" : it == null ? "<color=#888888>빈 칸</color>" : it.Name + (it.count > 1 ? $" ×{it.count}" : "");
            }
            if (bagButton != null) bagButton.gameObject.SetActive(OpenBag != null);
            if (skipButton != null) skipButton.gameObject.SetActive(!discard);
            if (confirmButton != null)
            {
                confirmButton.interactable = discard ? pickedSlot >= 0 : picked >= 0;
            }
            if (cancelButton != null) cancelButton.gameObject.SetActive(discard);
            if (messageText != null)
                messageText.text = discard && pickedSlot >= 0 && items != null && pickedSlot < items.Count
                    ? $"「{items[pickedSlot].Name}」을(를) 버리고 「{discarding.Name}」을(를) 받으려면 [확인]"
                    : discard
                    ? $"가방이 꽉 찼다. 「{discarding.Name}」 대신 버릴 아이템을 고르거나, [가방 열기]로 먼저 써서 자리를 만드세요."
                    : picked >= 0 && options != null && picked < options.Count
                        ? $"「{options[picked].Name}」을(를) 받으려면 [확인]"
                        : $"가방: 서로 다른 아이템 {Bag.Capacity}종류까지 " + (RunState.InCampaign ? "(병법서는 가방에 넣지 않고 따로 챙긴다)" : $"(병법서는 같은 책 {Bag.BookStack}권까지)");
        }

        private static void Select(Selectable s)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s != null ? s.gameObject : null);
        }
    }
}
