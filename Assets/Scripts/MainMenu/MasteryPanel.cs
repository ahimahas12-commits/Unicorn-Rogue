using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 숙련도 창 (GDD 12.16 · 21장 ③): 유닛 종류마다 액티브 3개를 그 계열 병법서로 해금하고, 해금한 기술은 한 번씩 강화한다.
    ///   순서는 자유 (12-25: 1~5단계를 차례로 올리던 것을 기술마다 따로 하게 나눔). 첫 기술은 처음부터 해금되어 있다.
    ///   카드를 눌러 고르고 버튼 하나로 한다: 잠긴 기술이면 [해금], 해금한 기술이면 [강화] (연구소에서는 [확인] 위).
    ///   메인 화면 (PR)에서는 따로 뜨는 창, 천하 지도에서는 연구소 안의 한 칸 (ResearchPanel).
    /// 오브젝트는 빌드 스크립트 (3번 · 5번 메뉴)가 만든다.
    /// </summary>
    public class MasteryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public SkillUpgradeCardView[] cards = new SkillUpgradeCardView[3];
        public Text bookText;
        [Tooltip("따로 뜨는 창의 [닫기] (연구소 안에서는 없음)")]
        public Button closeButton;
        [Tooltip("[해금] · [강화]: 고른 카드에 할 수 있는 일")]
        public Button upgradeButton;
        public Text upgradeText;
        [Tooltip("버튼 아랫줄: 드는 병법서")]
        public Text upgradeCostText;

        private UnitData unit;
        private int selected;
        private System.Action closed;
        /// <summary>해금 · 강화했을 때 (기술 번호, 강화인가). 연구소: 저장 · 목록 갱신 · 책사의 말</summary>
        public System.Action<int, bool> upgraded;

        public void Open(UnitData data, System.Action onClosed)
        {
            unit = data;
            closed = onClosed;
            if (unit == null) return;
            gameObject.SetActive(true);
            if (closeButton != null) transform.SetAsLastSibling(); // 따로 뜨는 창일 때
            // 처음엔 지금 할 수 있는 기술, 없으면 아직 다 안 끝난 기술이 골라져 있다
            selected = 0;
            for (int i = cards.Length - 1; i >= 0; i--) if (MetaProgress.BaseActive(unit, i) != null && MetaProgress.SkillLevel(unit, i) < MetaProgress.MaxSkillLevel) selected = i;
            for (int i = cards.Length - 1; i >= 0; i--) if (MetaProgress.CanUpgrade(unit, i)) selected = i;
            Refresh();
        }

        public void OnClickCard(int index)
        {
            if (unit == null) return;
            selected = index;
            Refresh();
        }

        /// <summary>[해금] · [강화]</summary>
        public void OnClickUpgrade()
        {
            if (unit == null || !MetaProgress.UpgradeSkill(unit, selected)) return;
            Refresh();
            // 더 누를 수 없게 되었으면 키보드 커서는 고른 카드로
            if (!upgradeButton.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cards[selected].button.gameObject);
            upgraded?.Invoke(selected, MetaProgress.SkillLevel(unit, selected) >= MetaProgress.MaxSkillLevel);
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
            var cls = MetaProgress.BookClassOf(unit);
            string book = CampaignProgress.ClassShort(cls) + "병서";
            if (titleText != null) titleText.text = $"{unit.unitName}  <color=#ffd27a>숙련도 {MetaProgress.Mastery(unit)} / {MetaProgress.MaxMastery}</color>";
            for (int i = 0; i < cards.Length; i++) if (cards[i] != null) cards[i].Bind(unit, i, i == selected);
            if (bookText != null) bookText.text = $"가진 {book}: <color=#ffd27a>{MetaProgress.Books(cls)}권</color>";

            int level = MetaProgress.SkillLevel(unit, selected);
            upgradeButton.interactable = MetaProgress.CanUpgrade(unit, selected);
            bool none = MetaProgress.BaseActive(unit, selected) == null, done = level >= MetaProgress.MaxSkillLevel;
            upgradeText.text = none ? "준비 중" : done ? "강화 완료" : level == 0 ? "해금" : "강화";
            upgradeCostText.text = none ? "아직 만들고 있는 기술" : done ? "더 올릴 것이 없다" : $"{book} {MetaProgress.UpgradeCost(unit, selected)}권";
        }
    }
}
