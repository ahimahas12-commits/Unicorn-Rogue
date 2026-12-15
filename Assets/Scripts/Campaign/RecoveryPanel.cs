using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 회복소 창 (다키스트 던전 요양원처럼 칸에 유닛을 넣는다).
    ///   · 부활 칸: 쓰러진 유닛, 유닛 코스트 × 40, 웨이브 1번 뒤 HP 100%로 복귀 (12-15)
    ///   · (치료 칸은 12-15에 없앰: 지도로 돌아오면 살아 있는 유닛은 모두 HP 100%)
    ///   · 빈 칸을 누르면 오른쪽에 넣을 수 있는 유닛 목록 → 누르면 들어감 (돈을 내고 대기 칸에 잠김)
    ///   · 넣은 그 턴에는 [빼기]로 돈을 돌려받고 뺄 수 있다
    ///   · 리더 상처 치료 (250, 바로)
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class RecoveryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text goldText;
        public RecoverySlotView[] reviveSlots;
        public RecoverySlotView[] healSlots;
        public Text listTitleText;
        [Tooltip("목록이 비었을 때 / 칸을 고르기 전 안내")]
        public Text listHintText;
        [Tooltip("넣을 수 있는 유닛 목록 (부대 최대 10명)")]
        public RecoveryCandidateRow[] rows;
        public Text woundText;
        public Button woundButton;

        private CampaignProgress progress;
        private SquadState squad;
        private Action onClose;
        private bool selRevive;
        private int selSlot = -1;
        private readonly List<SquadMember> candidates = new List<SquadMember>();

        public void Open(CampaignProgress p, SquadState s, Action closed)
        {
            progress = p;
            squad = s;
            onClose = closed;
            selSlot = -1;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        public void OnClickReviveSlot(int i) => SelectSlot(true, i);
        public void OnClickHealSlot(int i) => SelectSlot(false, i);

        private void SelectSlot(bool revive, int i)
        {
            selRevive = revive;
            selSlot = i;
            Refresh();
        }

        public void OnClickRemoveRevive(int i) => Remove(true, i);
        public void OnClickRemoveHeal(int i) => Remove(false, i);

        private void Remove(bool revive, int i)
        {
            if (progress.RemoveFromRecovery(revive, i)) { selRevive = revive; selSlot = i; }
            Refresh();
        }

        public void OnClickCandidate(int row)
        {
            if (selSlot < 0 || row < 0 || row >= candidates.Count) return;
            progress.PutInRecovery(squad, candidates[row], selRevive, selSlot);
            selSlot = -1;
            Refresh();
        }

        public void OnClickCureWound()
        {
            progress.CureWound(Leader);
            Refresh();
        }

        private SquadMember Leader => squad != null && squad.LeaderSlot >= 0 ? squad.slots[squad.LeaderSlot] : null;

        // ── 화면 갱신 ──

        private void Refresh()
        {
            goldText.text = $"군자금  {progress.gold}";

            BindSlots(reviveSlots, true);
            BindSlots(healSlots, false);

            // 고른 칸이 차 있으면 목록 없음
            var slots = progress.RecoverySlots(selRevive);
            if (selSlot >= 0 && (selSlot >= slots.Length || slots[selSlot] != null)) selSlot = -1;

            candidates.Clear();
            if (selSlot >= 0)
                for (int i = 0; i < SquadState.TotalSlots; i++)
                    if (!squad.IsEmpty(i) && CampaignProgress.IsRecoveryCandidate(squad.slots[i], selRevive))
                        candidates.Add(squad.slots[i]);

            listTitleText.text = selSlot < 0 ? "넣을 유닛" : selRevive ? $"부활 칸 {selSlot + 1}에 넣을 유닛" : $"치료 칸 {selSlot + 1}에 넣을 유닛";
            listHintText.text = selSlot < 0 ? "왼쪽의 빈 칸을 누르면\n넣을 수 있는 유닛이 여기에 나온다."
                : candidates.Count == 0 ? (selRevive ? "쓰러진 유닛이 없다." : "다친 유닛이 없다.")
                : "";
            for (int r = 0; r < rows.Length; r++)
            {
                var m = r < candidates.Count ? candidates[r] : null;
                if (m == null) { rows[r].Bind(null, "", "", false); continue; }
                int cost = CampaignProgress.RecoveryCost(m, selRevive);
                string hp = m.IsDead ? "쓰러짐" : $"HP {m.CurrentHp} / {m.MaxHp}";
                rows[r].Bind(m, hp, cost > 0 ? $"{cost}" : "무료", progress.gold >= cost);
            }

            var leader = Leader;
            int w = leader != null ? leader.wounds : 0;
            string dots = "";
            for (int i = 0; i < SquadMember.MaxWounds; i++) dots += i < w ? "●" : "○";
            woundText.text = leader == null ? "리더 없음"
                : $"{leader.data.unitName} 상처 {dots}  (1개마다 최대 HP -{SquadMember.WoundHpPercent}%, 3개면 게임 오버)";
            woundButton.interactable = progress.CanCureWound(leader);
        }

        private void BindSlots(RecoverySlotView[] views, bool revive)
        {
            var slots = progress.RecoverySlots(revive);
            for (int i = 0; i < views.Length; i++)
            {
                var m = i < slots.Length ? slots[i] : null;
                bool canRemove = progress.CanRemoveFromRecovery(revive, i);
                string info = m == null ? ""
                    : canRemove ? $"{m.recoveryTurns}턴 뒤 복귀\n" + (m.recoveryPaid > 0 ? $"비용 {m.recoveryPaid}" : "무료")
                    : $"{m.recoveryTurns}턴 뒤 복귀";
                views[i].Bind(m, info, canRemove, selSlot == i && selRevive == revive);
            }
        }
    }
}
