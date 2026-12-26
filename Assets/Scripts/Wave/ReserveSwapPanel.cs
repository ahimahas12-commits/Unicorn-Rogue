using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnicornRogue.Battle;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 회유 교체 창 (12-23, GDD 19장): 회유에 성공했는데 대기 칸이 꽉 찼을 때, 내보낼 대기 유닛을 고르거나 새 유닛을 돌려보낸다.
    ///   대기 칸을 누르면 고르기만 하고, [교체]를 눌러야 바뀐다. 돌려보내면 (PR에서는) 해금되지 않는다.
    /// 오브젝트는 빌드 스크립트 (4번 메뉴)가 만든다.
    /// </summary>
    public class ReserveSwapPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text incomingText;
        public UIFrameAnimator incomingAnim;
        [Tooltip("대기 칸 4개 (순서 = 대기 칸 순서)")]
        public Button[] slotButtons = new Button[SquadState.ReserveSlots];
        public UIFrameAnimator[] slotAnims = new UIFrameAnimator[SquadState.ReserveSlots];
        public Text[] slotTexts = new Text[SquadState.ReserveSlots];
        public Text messageText;
        public Button swapButton;
        public Button declineButton;
        public Color slotColor = new Color(0.24f, 0.26f, 0.33f, 1f);
        public Color pickedColor = new Color(0.75f, 0.55f, 0.2f, 1f);

        /// <summary>바꾸기로 한 칸 (SquadState 칸 번호, -1 = 돌려보냄)</summary>
        public int PickedSlot { get; private set; } = -1;

        private SquadState squad;
        private string incomingName;
        private int picked = -1;
        private bool done;
        private int openedFrame;

        public IEnumerator Choose(BattleUnit incoming, SquadState s)
        {
            squad = s;
            picked = -1;
            PickedSlot = -1;
            done = false;
            openedFrame = Time.frameCount;
            incomingName = incoming.data.unitName;
            if (incomingAnim != null) { incomingAnim.SetFrames(incoming.data.idleFrames, incoming.data.frameRate); incomingAnim.SetPlaying(true); }
            if (incomingText != null) incomingText.text = Describe(incomingName, Persuasion.LevelOf(incoming), Mathf.Max(1, Mathf.RoundToInt(incoming.maxHp * PrRun.RecruitHpRatio(incoming.HpRatio))), incoming.maxHp);
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            for (int i = 0; i < slotAnims.Length; i++)
            {
                var m = Member(i);
                if (slotAnims[i] != null) slotAnims[i].SetFrames(m != null ? m.data.idleFrames : null, m != null ? m.data.frameRate : 10f);
            }
            Refresh();
            while (!done) yield return null;
            gameObject.SetActive(false);
            yield return null; // 누른 키가 다음 창으로 넘어가지 않게
        }

        private SquadMember Member(int i)
        {
            int slot = SquadState.BattleSlots + i;
            return squad != null && !squad.IsEmpty(slot) ? squad.slots[slot] : null;
        }

        /// <summary>내보낼 수 있는 유닛 (리더 · 회복소에 있는 유닛은 안 됨)</summary>
        private static bool CanPick(SquadMember m) => m != null && !m.IsLeader && !m.IsRecovering;

        private static string Describe(string unitName, int level, int hp, int maxHp) =>
            $"{unitName}  <size=20><color=#cccccc>Lv{level}</color></size>\n<size=20>{(hp <= 0 ? "<color=#ff6a5a>쓰러짐</color>" : $"HP {hp} / {maxHp}")}</size>";

        private void Refresh()
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                var m = Member(i);
                if (slotButtons[i] == null) continue;
                slotButtons[i].interactable = CanPick(m);
                if (slotButtons[i].targetGraphic != null) slotButtons[i].targetGraphic.color = i == picked ? pickedColor : slotColor;
                if (slotTexts[i] != null) slotTexts[i].text = m != null ? Describe(m.data.unitName, m.level, m.CurrentHp, m.MaxHp)
                    : squad != null && !squad.IsOpen(SquadState.BattleSlots + i) ? "<color=#777777>잠긴 칸</color>" : "";
            }
            if (swapButton != null) swapButton.interactable = picked >= 0;
            if (messageText != null)
                messageText.text = picked >= 0
                    ? $"<color=#ffd27a>{Member(picked).data.unitName}</color> 자리에 <color=#7dff8a>{incomingName}</color> · 내보낸 유닛은 {(RunState.InPr ? "이번 PR에서 " : "")}돌아오지 않는다"
                    : "내보낼 유닛을 고르세요." + (RunState.InPr ? " 돌려보내면 해금되지 않는다." : "");
        }

        public void OnClickSlot(int i)
        {
            if (done || Time.frameCount <= openedFrame || !CanPick(Member(i))) return;
            picked = i;
            Refresh();
            if (EventSystem.current != null && swapButton != null) EventSystem.current.SetSelectedGameObject(swapButton.gameObject);
        }

        public void OnClickSwap()
        {
            if (done || picked < 0) return;
            PickedSlot = SquadState.BattleSlots + picked;
            done = true;
        }

        public void OnClickDecline()
        {
            if (done || Time.frameCount <= openedFrame) return;
            PickedSlot = -1;
            done = true;
        }
    }
}
