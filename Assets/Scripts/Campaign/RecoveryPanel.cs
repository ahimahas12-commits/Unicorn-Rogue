using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 회복소 창 (GDD 12.7, 12-25에 다시 그림: 다키스트 던전의 요양원을 참고).
    ///   · 왼쪽: 병상 2개 (부활 · 상처 치료 중인 유닛, 넣은 그 턴에는 [빼기]로 돈을 돌려받는다) · 치료비 표
    ///   · 가운데: 돌봐야 할 유닛 (쓰러짐 · 상처)이 늘 보인다. 급한 순서: 위독한 장수 → 위독 → 쓰러짐 → 상처
    ///   · 유닛을 고르면 오른쪽 [확인] 위의 보라 버튼 하나로 한다: 쓰러졌으면 [부활], 상처가 있으면 [상처 치료] (1개씩). 둘 다 병상에서 1턴
    ///   · 장수가 누워 있는 동안 그 부대는 출진할 수 없다
    /// 오른쪽 정보 뷰에는 의원의 그림 · 대사. 군자금은 지도의 위 막대에 보인다.
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class RecoveryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("의원 (그림 · 대사)")]
        public KeeperView keeper;
        [Tooltip("병상")]
        public RecoverySlotView[] beds;
        [Tooltip("돌봐야 할 유닛 수")]
        public Text countText;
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
        public Button closeButton;

        private CampaignProgress progress;
        private Action onClose, onChanged;
        private readonly List<SquadMember> patients = new List<SquadMember>();
        private SquadMember selected;
        private int page;

        /// <param name="changed">군자금 · 상처가 바뀌었을 때 (위 막대를 다시 그린다)</param>
        public void Open(CampaignProgress p, Action closed, Action changed)
        {
            progress = p;
            onClose = closed;
            onChanged = changed;
            selected = null;
            page = 0;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
            keeper.Say(Greeting());
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            onClose?.Invoke();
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
        public void OnClickRemove(int bed)
        {
            var m = progress.beds[bed];
            if (!progress.TakeFromBed(bed)) return;
            selected = m;
            Changed();
            keeper.Say("벌써 데려가시오? 약값은 돌려드리리다.");
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject); // 누른 버튼이 사라졌다
        }

        /// <summary>[부활] · [상처 치료]</summary>
        public void OnClickCare()
        {
            var m = selected;
            bool cure = CampaignProgress.CareFor(m) == RecoveryKind.Cure;
            if (!progress.PutInBed(m)) return;
            selected = null; // 다음 급한 유닛
            Changed();
            keeper.Say(!cure ? $"맡겨 두시오. {CampaignProgress.ReviveTurns}턴이면 제 발로 걸어 나갈 거요."
                : m.IsLeader ? $"{m.data.unitName} 장군은 {CampaignProgress.CureTurns}턴 동안 누워 있어야 하오. 그동안 그 부대는 싸우러 갈 수 없소."
                : $"상처를 하나 싸매리다. {CampaignProgress.CureTurns}턴은 쉬어야 하오.");
            if (!careButton.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }

        private void Changed()
        {
            CampaignSave.Save(); // 창을 연 채로 꺼도 남게
            Refresh();
        }

        private static bool IsFallen(SquadMember m) => CampaignProgress.CareFor(m) == RecoveryKind.Revive;

        /// <summary>급한 정도 (작을수록 먼저): 위독한 장수 · 위독 · 쓰러짐 · 상처 · 병상에 있는 상처 입은 유닛</summary>
        private static int Urgency(SquadMember m) => m.IsRecovering ? 4 : m.IsCritical ? (m.IsLeader ? 0 : 1) : m.IsDead ? 2 : 3;

        /// <summary>들어왔을 때 의원의 말: 급한 일부터.</summary>
        private string Greeting()
        {
            if (patients.Count > 0 && Urgency(patients[0]) <= 1) return AboutSelected();
            int dead = patients.FindAll(IsFallen).Count;
            if (dead > 0) return $"쓰러진 이가 {dead}명 있구려. 병상에 눕혀 주시오.";
            if (patients.Count > 0) return "상처를 고치려면 한 턴은 누워 있어야 하오. 누구부터 볼까?";
            foreach (var m in progress.beds) if (m != null) return "환자들은 잘 쉬고 있소. 걱정 말고 다녀오시오.";
            return "다친 사람이 없다니, 이보다 좋은 날이 없구려.";
        }

        /// <summary>고른 유닛을 두고 하는 말.</summary>
        private string AboutSelected()
        {
            var m = selected;
            if (m == null) return "";
            string name = m.data.unitName;
            if (m.IsRecovering) return $"{Korean.With(name, "은", "는")} 병상에서 쉬는 중이오. 조금만 기다리시오.";
            if (progress.FreeBed < 0) return "병상이 꽉 찼소. 다음 턴에 자리가 날 거요.";
            if (IsFallen(m))
            {
                if (progress.gold < CampaignProgress.ReviveCost) return $"약값이 모자라는구려. 군자금 {CampaignProgress.ReviveCost}은 있어야 하오.";
                return m.wounds > 0 ? $"{name}, 상처까지 있구려. 우선 일으켜 세우고, 상처는 그다음에 봅시다." : $"{name}, 푹 쉬면 일어날 거요.";
            }
            if (m.IsCritical) return m.IsLeader ? $"{name} 장군의 상처가 깊소. 한 번 더 쓰러지면 돌이킬 수 없소!" : $"{name}의 상처가 깊소. 한 번 더 쓰러지면 살릴 수 없소!";
            return $"{name}의 상처를 봅시다. 하나 고치는 데 {CampaignProgress.CureTurns}턴이 걸리오.";
        }

        // ── 화면 갱신 ──

        private void Refresh()
        {
            onChanged?.Invoke();

            var slots = progress.beds;
            for (int i = 0; i < beds.Length; i++)
            {
                var b = i < slots.Length ? slots[i] : null;
                beds[i].Bind(b, b == null ? "" : b.recovery == RecoveryKind.Cure ? $"{b.recoveryTurns}턴 뒤 상처 1개 회복" : $"{b.recoveryTurns}턴 뒤 HP 100%로 복귀", progress.CanTakeFromBed(i));
            }

            patients.Clear();
            foreach (var m in progress.AllMembers()) if (IsFallen(m) || m.wounds > 0) patients.Add(m);
            var order = new List<SquadMember>(patients); // 급한 정도가 같으면 부대 순서 그대로
            patients.Sort((a, b) => Urgency(a) != Urgency(b) ? Urgency(a).CompareTo(Urgency(b))
                : a.wounds != b.wounds ? b.wounds.CompareTo(a.wounds) : order.IndexOf(a).CompareTo(order.IndexOf(b)));
            if (selected == null || !patients.Contains(selected))
            {
                selected = patients.Count > 0 ? patients[0] : null;
                page = 0;
            }

            int pages = Mathf.Max(1, (patients.Count + rows.Length - 1) / rows.Length);
            page = (page + pages) % pages;
            pager.SetActive(pages > 1);
            pageText.text = $"{page + 1} / {pages}";
            countText.text = patients.Count > 0 ? $"{patients.Count}명" : "";
            emptyText.gameObject.SetActive(patients.Count == 0);
            for (int r = 0; r < rows.Length; r++)
            {
                int i = page * rows.Length + r;
                var m = i < patients.Count ? patients[i] : null;
                rows[r].Bind(m, m != null ? Place(m) : "", m != null && m == selected);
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
            var care = CampaignProgress.CareFor(m);
            int cost = CampaignProgress.CareCost(m);
            bool revive = care == RecoveryKind.Revive, bed = progress.FreeBed >= 0;
            careButton.interactable = care != RecoveryKind.None && bed && progress.gold >= cost;
            careText.text = m == null || revive ? "부활" : "상처 치료";
            careNote.text = m == null ? "돌볼 유닛이 없다" : care == RecoveryKind.None ? "병상에서 쉬는 중" : !bed ? "빈 병상이 없다"
                : $"군자금 {cost}{(progress.gold < cost ? " (모자람)" : "")} · 병상 {(revive ? CampaignProgress.ReviveTurns : CampaignProgress.CureTurns)}턴";
        }
    }
}
