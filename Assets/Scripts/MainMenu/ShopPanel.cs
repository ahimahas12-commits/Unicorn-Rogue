using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 공적 상점 창 (12-23, GDD 21장): 공적으로 병법서 (계열별)를 사고 시작 인원 · 대기 칸 · 가방 칸을 늘린다. 산적두목을 처음 쓰러뜨리면 열린다.
    /// 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        public static readonly ClassType[] BookClasses = { ClassType.Infantry, ClassType.Archer, ClassType.Cavalry };

        public const int RowCount = 6;
        /// <summary>테스트 버튼이 주는 공적</summary>
        public const int TestMerit = 50;
        /// <summary>테스트 버튼이 주는 병법서 (계열마다)</summary>
        public const int TestBooks = 5;
        private const int StartRow = 3, ReserveRow = 4, BagRow = 5;

        [Header("빌드 스크립트가 연결")]
        public Text meritText;
        [Tooltip("0~2 = 병법서 (보 · 궁 · 기), 3 = 시작 인원, 4 = 대기 칸, 5 = 가방 칸")]
        public Text[] nameTexts = new Text[RowCount];
        public Text[] priceTexts = new Text[RowCount];
        public Button[] buyButtons = new Button[RowCount];
        public Text messageText;
        public Button closeButton;

        private System.Action closed;

        public void Open(System.Action onClosed)
        {
            closed = onClosed;
            if (messageText != null) messageText.text = "";
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
        }

        /// <summary>[사기]: 0~2 = 병법서, 3 = 시작 인원, 4 = 대기 칸, 5 = 가방 칸.</summary>
        public void OnClickBuy(int i)
        {
            bool ok;
            string done;
            switch (i)
            {
                case StartRow: ok = MetaProgress.BuyStartUnit(); done = $"이제 {MetaProgress.StartUnits}명으로 시작할 수 있다!"; break;
                case ReserveRow: ok = MetaProgress.BuyReserveSlot(); done = $"대기 칸이 {MetaProgress.ReserveSlots}칸으로 늘었다!"; break;
                case BagRow: ok = MetaProgress.BuyBagSlot(); done = $"가방이 {Bag.Capacity}칸으로 늘었다!"; break;
                default: ok = MetaProgress.BuyBook(BookClasses[i]); done = $"{ItemInfo.Name(ItemKind.Book, BookClasses[i])}를 1권 샀다."; break;
            }
            if (messageText != null) messageText.text = ok ? $"<color=#7dff8a>{done}</color>" : "<color=#ff8a7a>공적이 모자라다.</color>";
            Refresh();
        }

        /// <summary>[테스트: 공적 +50] (12-24, 시험용).</summary>
        public void OnClickTestMerit()
        {
            MetaProgress.AddMerit(TestMerit);
            if (messageText != null) messageText.text = "";
            Refresh();
        }

        /// <summary>[테스트: 병법서 +5] (12-24, 시험용): 보 · 궁 · 기 모두.</summary>
        public void OnClickTestBooks()
        {
            foreach (var c in BookClasses) MetaProgress.AddBooks(c, TestBooks);
            if (messageText != null) messageText.text = "";
            Refresh();
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            var c = closed;
            closed = null;
            c?.Invoke();
        }

        private void Refresh()
        {
            if (meritText != null) meritText.text = $"가진 공적  <color=#ffd27a>{MetaProgress.Merit}</color>";
            for (int i = 0; i < BookClasses.Length; i++)
                SetRow(i, $"{ItemInfo.Name(ItemKind.Book, BookClasses[i])}  <size=22><color=#aab0bd>가진 것 {MetaProgress.Books(BookClasses[i])}권</color></size>", MetaProgress.BookPrice);
            SetRow(StartRow, $"시작 인원 늘리기  <size=22><color=#aab0bd>지금 {MetaProgress.StartUnits}명</color></size>", MetaProgress.NextStartPrice);
            SetRow(ReserveRow, $"대기 칸 늘리기  <size=22><color=#aab0bd>지금 {MetaProgress.ReserveSlots}칸</color></size>", MetaProgress.NextReservePrice);
            SetRow(BagRow, $"가방 칸 늘리기  <size=22><color=#aab0bd>지금 {Bag.Capacity}칸</color></size>", MetaProgress.NextBagPrice);
        }

        /// <summary>price 0 = 더 살 수 없음</summary>
        private void SetRow(int i, string label, int price)
        {
            if (nameTexts[i] != null) nameTexts[i].text = label;
            if (priceTexts[i] != null) priceTexts[i].text = price > 0 ? $"공적 {price}" : "완료";
            if (buyButtons[i] != null) buyButtons[i].interactable = price > 0 && MetaProgress.Merit >= price;
        }
    }
}
