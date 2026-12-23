using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 만렙 포인트 창 (12-23, GDD 19장): Lv20이 된 유닛에게 포인트 3개를 나눠 준다. 같은 능력치에 겹쳐도 된다.
    ///   능력치를 누르면 +1, [다시]로 처음부터, 3개를 다 쓰면 [확인].
    /// 오브젝트는 빌드 스크립트 (4번 메뉴)가 만든다.
    /// </summary>
    public class MaxPointPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Text remainText;
        public UIFrameAnimator anim;
        [Tooltip("능력치 버튼 (SquadMember.PointStats 순서)")]
        public Button[] statButtons;
        public Text[] statTexts;
        public Button resetButton;
        public Button okButton;

        private static readonly string[] Names = { "공격", "방어", "명중", "회피", "치명", "최대 HP" };

        private SquadMember member;
        private int[] counts;
        private bool done;
        private int openedFrame; // 앞 대화를 넘긴 스페이스가 첫 능력치를 누르지 않게

        private int Left
        {
            get
            {
                int n = SquadMember.MaxLevelPoints;
                foreach (int c in counts) n -= c;
                return n;
            }
        }

        public IEnumerator Run(SquadMember m)
        {
            member = m;
            counts = new int[SquadMember.PointStats.Length];
            done = false;
            openedFrame = Time.frameCount;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            if (titleText != null) titleText.text = $"<color=#ffd27a>{m.data.unitName}</color>  Lv.{SquadMember.MaxLevel} 달성!";
            if (anim != null) { anim.SetFrames(m.data.idleFrames, m.data.frameRate); anim.SetPlaying(true); }
            Refresh();
            while (!done) yield return null;
            gameObject.SetActive(false);
            yield return null; // 누른 키가 다음 창으로 넘어가지 않게
        }

        private void Refresh()
        {
            int left = Left;
            if (remainText != null) remainText.text = left > 0 ? $"원하는 능력치에 포인트를 주세요  (남은 포인트 <color=#ffd27a>{left}</color>)" : "[확인]을 누르면 정해진다";
            for (int i = 0; i < statButtons.Length; i++)
            {
                int stat = SquadMember.PointStats[i], v = SquadMember.PointValues[i];
                bool percent = stat == TraitTable.CRIT || stat == TraitTable.HP;
                string unit = percent ? "%" : "";
                float now = member.EffectiveStat(stat);
                if (statButtons[i] != null) statButtons[i].interactable = left > 0;
                if (statTexts[i] == null) continue;
                string cur = $"{Mathf.RoundToInt(now)}{(stat == TraitTable.CRIT ? "%" : "")}";
                string add = counts[i] > 0 ? $"  <color=#7dff8a>+{v * counts[i]}{unit}</color>" : "";
                statTexts[i].text = $"{Names[i]}  {cur}{add}\n<size=20><color=#aab0bd>1포인트 +{v}{unit}</color></size>";
            }
            if (resetButton != null) resetButton.interactable = left < SquadMember.MaxLevelPoints;
            if (okButton != null) okButton.interactable = left == 0;
        }

        public void OnClickStat(int i)
        {
            if (done || Time.frameCount <= openedFrame || i < 0 || i >= counts.Length || Left <= 0) return;
            counts[i]++;
            Refresh();
            if (Left == 0) Select(okButton);
        }

        public void OnClickReset()
        {
            if (done) return;
            counts = new int[counts.Length];
            Refresh();
            Select(statButtons[0]);
        }

        public void OnClickOk()
        {
            if (done || Left != 0) return;
            member.ApplyMaxPoints(counts);
            done = true;
        }

        private static void Select(Selectable s)
        {
            if (EventSystem.current != null && s != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }
    }
}
