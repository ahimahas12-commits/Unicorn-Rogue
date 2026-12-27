using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 회복소 창 (GDD 12.14, 12-26에 누르는 순서를 다시 짬: 왼쪽 → 가운데 → 오른쪽).
    ///   1) 왼쪽: 처음에는 병상 2개만 보인다. 빈 병상을 누른다 (금색 테두리)
    ///   2) 가운데: 누구를 눕힐까? 급한 순서: 위독한 장수 → 위독 → 쓰러짐 → 상처. 처음에는 아무도 골라져 있지 않다
    ///   3) 오른쪽: 의원 (그림 · 대사는 늘 보인다)이 고른 유닛을 두고 한마디, 그 아래 [부활] / [상처 치료]가 켜진다. 둘 다 병상에서 1턴
    ///   · 오른쪽 아래는 늘 [뒤로] (지도로) + 할 일 버튼. 고른 병상을 한 번 더 누르면 놓는다
    ///   · 넣은 그 턴에는 병상의 [빼기]로 돈을 돌려받는다. 장수가 누워 있는 동안 그 부대는 출진할 수 없다
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class RecoveryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("의원 (그림 · 대사)")]
        public KeeperView keeper;
        [Tooltip("병상")]
        public RecoverySlotView[] beds;
        [Tooltip("누구를 눕힐까? (빈 병상을 고른 동안만)")]
        public GameObject listBox;
        [Tooltip("돌볼 유닛이 없을 때")]
        public Text emptyText;
        public RecoveryCandidateRow[] rows;
        [Tooltip("유닛이 줄보다 많을 때만 보이는 쪽 넘기기")]
        public GameObject pager;
        public Text pageText;
        [Tooltip("[부활] · [상처 치료]: 고른 유닛에게 할 수 있는 일")]
        public Button careButton;
        public Text careText;
        [Tooltip("버튼 아랫줄: 값")]
        public Text careNote;
        [Tooltip("[뒤로]: 지도로")]
        public Button closeButton;

        private CampaignProgress progress;
        private Action onClose, onChanged;
        private readonly List<SquadMember> patients = new List<SquadMember>();
        private SquadMember selected;
        private int page;
        /// <summary>고른 빈 병상 (NoBed = 아직 고르지 않음)</summary>
        private int bed = NoBed;
        private const int NoBed = -1;

        /// <param name="changed">군자금 · 상처가 바뀌었을 때 (위 막대를 다시 그린다)</param>
        public void Open(CampaignProgress p, Action closed, Action changed)
        {
            progress = p;
            onClose = closed;
            onChanged = changed;
            bed = NoBed;
            selected = null;
            page = 0;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
            keeper.Say(Greeting());
        }

        /// <summary>[뒤로] · Esc</summary>
        public void OnClickClose()
        {
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        /// <summary>빈 병상: 고른다. 고른 병상을 한 번 더 누르면 놓는다</summary>
        public void OnClickBed(int i)
        {
            if (i < 0 || i >= progress.beds.Length || progress.beds[i] != null) return;
            if (bed == i)
            {
                Release();
                Refresh();
                keeper.Say(Greeting());
                return;
            }
            if (bed == NoBed) page = 0;
            bed = i;
            Refresh();
            if (selected == null) keeper.Say(patients.Count > 0 ? "누구부터 볼까?" : "눕힐 사람이 없소. 다행한 일이오.");
        }

        private void Release()
        {
            bed = NoBed;
            selected = null;
        }

        /// <summary>누른 버튼이 사라졌을 때 키보드 커서를 옮긴다</summary>
        private static void Focus(Selectable s)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        public void OnClickPatient(int row)
        {
            int i = page * rows.Length + row;
            if (i < 0 || i >= patients.Count) return;
            selected = patients[i];
            Refresh();
            keeper.Say(AboutSelected());
        }

        public void OnClickPrevPage() => Turn(-1);
        public void OnClickNextPage() => Turn(1);

        private void Turn(int step)
        {
            page += step;
            Refresh();
        }

        /// <summary>[빼기]</summary>
        public void OnClickRemove(int index)
        {
            if (!progress.TakeFromBed(index)) return;
            Release();
            Changed();
            keeper.Say("벌써 데려가시오? 약값은 돌려드리리다.");
            Focus(closeButton);
        }

        /// <summary>[부활] · [상처 치료]</summary>
        public void OnClickCare()
        {
            var m = selected;
            bool cure = CampaignProgress.CareFor(m) == RecoveryKind.Cure;
            if (m == null || bed == NoBed || !progress.PutInBed(m, bed)) return;
            Release();
            Changed();
            keeper.Say(!cure ? $"맡겨 두시오. {CampaignProgress.ReviveTurns}턴이면 제 발로 걸어 나갈 거요."
                : m.IsLeader ? $"{m.data.unitName} 장군은 {CampaignProgress.CureTurns}턴 동안 누워 있어야 하오. 그동안 그 부대는 싸우러 갈 수 없소."
                : $"상처를 하나 싸매리다. {CampaignProgress.CureTurns}턴은 쉬어야 하오.");
            Focus(closeButton);
        }

        private void Changed()
        {
            CampaignSave.Save(); // 창을 연 채로 꺼도 남게
            Refresh();
        }

        private static bool IsFallen(SquadMember m) => CampaignProgress.CareFor(m) == RecoveryKind.Revive;

        /// <summary>급한 정도 (작을수록 먼저): 위독한 장수 · 위독 · 쓰러짐 · 상처</summary>
        private static int Urgency(SquadMember m) => m.IsCritical ? (m.IsLeader ? 0 : 1) : m.IsDead ? 2 : 3;

        /// <summary>들어왔을 때 의원의 말: 급한 일부터, 끝은 누를 곳.</summary>
        private string Greeting()
        {
            if (patients.Count == 0)
            {
                foreach (var m in progress.beds) if (m != null) return "환자들은 잘 쉬고 있소. 걱정 말고 다녀오시오.";
                return "다친 사람이 없다니, 이보다 좋은 날이 없구려.";
            }
            if (progress.FreeBed < 0) return "병상이 꽉 찼소. 다음 턴에 자리가 날 거요.";
            const string press = "빈 병상을 눌러 주시오.";
            if (Urgency(patients[0]) <= 1) return $"{patients[0].data.unitName}의 상처가 깊소. 한 번 더 쓰러지면 끝이오! {press}";
            int dead = patients.FindAll(IsFallen).Count, hurt = patients.Count - dead;
            string who = dead > 0 && hurt > 0 ? $"쓰러진 이가 {dead}명, 다친 이가 {hurt}명" : dead > 0 ? $"쓰러진 이가 {dead}명" : $"다친 이가 {hurt}명";
            return $"{who} 있구려. {press}";
        }

        /// <summary>고른 유닛을 두고 하는 말.</summary>
        private string AboutSelected()
        {
            var m = selected;
            if (m == null) return "";
            string name = m.data.unitName;
            int cost = CampaignProgress.CareCost(m);
            if (progress.gold < cost) return $"약값이 모자라는구려. 군자금 {cost}은 있어야 하오.";
            if (IsFallen(m))
                return m.wounds > 0 ? $"{name}, 상처까지 있구려. 우선 일으켜 세우고, 상처는 그다음에 봅시다." : $"{name}, 푹 쉬면 일어날 거요.";
            if (m.IsLeader) return $"{name} 장군이 누우면 {CampaignProgress.CureTurns}턴 동안 그 부대는 싸우러 갈 수 없소. 괜찮겠소?";
            if (m.IsCritical) return $"{name}의 상처가 깊소. 한 번 더 쓰러지면 살릴 수 없소!";
            return $"{name}의 상처를 봅시다. 하나 고치는 데 {CampaignProgress.CureTurns}턴이 걸리오.";
        }

        // ── 화면 갱신 ──

        private void Refresh()
        {
            onChanged?.Invoke();

            patients.Clear();
            foreach (var m in progress.AllMembers()) if (!m.IsRecovering && (IsFallen(m) || m.wounds > 0)) patients.Add(m);
            var order = new List<SquadMember>(patients); // 급한 정도가 같으면 부대 순서 그대로
            patients.Sort((a, b) => Urgency(a) != Urgency(b) ? Urgency(a).CompareTo(Urgency(b))
                : a.wounds != b.wounds ? b.wounds.CompareTo(a.wounds) : order.IndexOf(a).CompareTo(order.IndexOf(b)));
            if (selected != null && !patients.Contains(selected)) selected = null;

            var slots = progress.beds;
            for (int i = 0; i < beds.Length; i++)
            {
                var b = i < slots.Length ? slots[i] : null;
                bool preview = i == bed && selected != null;
                if (preview) beds[i].Bind(selected, "여기에 눕힌다", false, true, true);
                else beds[i].Bind(b, b == null ? "" : b.recovery == RecoveryKind.Cure ? $"{b.recoveryTurns}턴 뒤 상처 1개 회복" : $"{b.recoveryTurns}턴 뒤 HP 100%로 복귀", progress.CanTakeFromBed(i), i == bed, false);
            }

            listBox.SetActive(bed != NoBed);
            int pages = Mathf.Max(1, (patients.Count + rows.Length - 1) / rows.Length);
            page = (page + pages) % pages;
            pager.SetActive(pages > 1);
            pageText.text = $"{page + 1} / {pages}";
            emptyText.gameObject.SetActive(patients.Count == 0);
            for (int r = 0; r < rows.Length; r++)
            {
                int i = page * rows.Length + r;
                var m = i < patients.Count ? patients[i] : null;
                int cost = CampaignProgress.CareCost(m);
                rows[r].Bind(m, m != null ? Place(m) : "", cost, progress.gold >= cost, m != null && m == selected);
            }
            RefreshCare();
        }

        private string Place(SquadMember m)
        {
            var squad = progress.SquadOf(m);
            if (squad == null) return progress.PlaceName(m);
            int i = squad.IndexOf(m);
            return $"{progress.PlaceName(m)} · {(i < SquadState.FrontSlots ? "전열" : i < SquadState.BattleSlots ? "후열" : "대기")}";
        }

        private void RefreshCare()
        {
            var m = selected;
            int cost = CampaignProgress.CareCost(m);
            careButton.interactable = m != null && progress.gold >= cost;
            // 아직 고르지 않았으면 가장 급한 유닛에게 할 일의 이름
            careText.text = (m != null ? IsFallen(m) : patients.Count == 0 || IsFallen(patients[0])) ? "부활" : "상처 치료";
            careNote.text = patients.Count == 0 ? "돌볼 유닛이 없다" : progress.FreeBed < 0 ? "빈 병상이 없다" : bed == NoBed ? "병상을 고르세요" : m == null ? "유닛을 고르세요" : $"군자금 {cost}{(progress.gold < cost ? " (모자람)" : "")}";
        }
    }
}
