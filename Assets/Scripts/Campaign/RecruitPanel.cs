using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 모병소 창 (GDD 12.8, 12-25에 다시 그림): 출진할 때마다 새로 오는 후보 3명 중 골라 군자금으로 데려온다.
    ///   · 처음에는 아무도 골라져 있지 않다. 후보 카드를 눌러 고르면 오른쪽 아래 [모병]이 켜진다 (12-26). 왼쪽은 [뒤로]
    ///   · 아래에는 유닛이 들어갈 부대의 칸이 보인다. 부대가 둘 이상이면 [부대 N]으로 바꾸고, 고른 부대로 들어간다
    ///   · 빈 출진 칸 → 빈 대기 칸 → 공용 대기 칸 순서로 들어가고, 모두 찼으면 데려올 수 없다
    ///   · 후보는 레벨 · 능력치 · 특성이 정해진 채로 나온다. 데려가지 않은 후보는 출진하고 돌아오면 떠난다 (쉬는 동안에는 기다린다)
    /// 오른쪽 정보 뷰에는 모병관의 그림 · 대사. 군자금은 지도의 위 막대에 보인다.
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class RecruitPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("모병관 (그림 · 대사)")]
        public KeeperView keeper;
        public RecruitCardView[] cards;
        [Tooltip("부대 칸 제목 (부대가 하나일 때만, 여럿이면 [부대 N] 버튼)")]
        public Text squadTitleText;
        [Tooltip("부대 인원 (꽉 찼으면 빨간 글)")]
        public Text squadText;
        [Tooltip("데려온 유닛이 들어갈 부대 고르기 (부대가 둘 이상일 때만 보인다)")]
        public SquadTabsView squadTabs;
        [Tooltip("그 부대의 칸: 전열 · 후열 · 대기")]
        public RecruitSquadSlot[] squadSlots;
        [Tooltip("[모병]: 고른 후보를 데려온다")]
        public Button hireButton;
        public Text hireText;
        [Tooltip("버튼 아랫줄: 값")]
        public Text hireNote;
        public Button closeButton;

        private CampaignProgress progress;
        private SquadState squad;
        private Action onClose, onChanged;
        private int selected = None;
        private const int None = -1;
        /// <summary>방금 데려온 유닛 (금색 테두리)</summary>
        private SquadMember hiredNow;

        /// <param name="changed">군자금 · 부대가 바뀌었을 때 (위 막대를 다시 그린다)</param>
        public void Open(CampaignProgress p, SquadState s, Action closed, Action changed)
        {
            progress = p;
            squad = s;
            onClose = closed;
            onChanged = changed;
            hiredNow = null;
            selected = None;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            squadTabs.gameObject.SetActive(progress.squads.Count > 1);
            squadTabs.Bind(OnSquadChanged);
            Refresh();
            keeper.Say(Greeting());
        }

        /// <summary>들어왔을 때 모병관의 말.</summary>
        private string Greeting()
        {
            int count = 0, cheapest = int.MaxValue;
            bool room = false;
            foreach (var m in progress.recruits)
            {
                if (m == null) continue;
                count++;
                cheapest = Mathf.Min(cheapest, CampaignProgress.RecruitCost(m.data));
                room |= progress.HasRoomFor(squad, m.data);
            }
            if (count == 0) return "오늘은 모두 떠났소. 싸움터에 다녀오면 새 지원자가 와 있을 거요.";
            if (!room) return "부대가 꽉 찼구려. 자리를 비우고 오시오.";
            if (progress.gold < cheapest) return "군자금이 모자라는구려. 싸움터에서 좀 벌어 오시오.";
            return $"어서 오시오! 이번에는 쓸 만한 이들이 {count}명 왔소. 누구를 데려가시겠소?";
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        public void OnClickCard(int i)
        {
            if (i < 0 || i >= progress.recruits.Length || progress.recruits[i] == null) return;
            selected = i;
            Refresh();
        }

        /// <summary>[모병]</summary>
        public void OnClickHire()
        {
            var m = selected >= 0 && selected < progress.recruits.Length ? progress.recruits[selected] : null;
            if (m == null || !progress.Hire(squad, selected)) return;
            CampaignSave.Save(); // 창을 연 채로 꺼도 남게
            hiredNow = m;
            selected = None;
            Refresh();
            keeper.Say(progress.SquadOf(m) != null ? $"좋은 선택이오! {m.data.unitName} 한 명, 잘 부탁하오." : $"{m.data.unitName}, 부대에 자리가 없어 공용 대기 칸으로 보냈소.");
            // 더 누를 수 없게 되었으면 키보드 커서를 옮긴다
            if (!hireButton.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }

        private void OnSquadChanged()
        {
            squad = RunState.Squad;
            Refresh();
        }

        private void Refresh()
        {
            onChanged?.Invoke();
            for (int i = 0; i < cards.Length; i++)
            {
                var m = i < progress.recruits.Length ? progress.recruits[i] : null;
                int cost = m != null ? CampaignProgress.RecruitCost(m.data) : 0;
                cards[i].Bind(m, cost, progress.gold >= cost, i == selected);
            }

            squadTitleText.text = progress.squads.Count > 1 ? "" : "내 부대";
            int max = SquadState.BattleSlots + squad.reserveOpen;
            squadText.text = !squad.IsFull ? $"인원 {squad.Count} / {max}"
                : progress.FreeBenchSlot >= 0 ? $"인원 {squad.Count} / {max} · 꽉 차서 공용 대기 칸으로 들어간다"
                : $"<color=#ff8a7a>인원 {squad.Count} / {max} · 꽉 차서 더 데려올 수 없다</color>";
            for (int i = 0; i < squadSlots.Length; i++)
            {
                var m = squad.IsEmpty(i) ? null : squad.slots[i];
                squadSlots[i].Bind(m, squad.IsOpen(i), m != null && m == hiredNow);
            }

            var pick = selected >= 0 && selected < progress.recruits.Length ? progress.recruits[selected] : null;
            hireButton.interactable = pick != null && progress.CanHire(squad, selected);
            int price = pick != null ? CampaignProgress.RecruitCost(pick.data) : 0;
            hireNote.text = pick == null ? (Array.Exists(progress.recruits, x => x != null) ? "후보를 고르세요" : "모두 데려왔다")
                : !progress.HasRoomFor(squad, pick.data) ? "빈 칸이 없다" : $"군자금 {price}{(progress.gold < price ? " (모자람)" : "")}";
        }
    }
}
