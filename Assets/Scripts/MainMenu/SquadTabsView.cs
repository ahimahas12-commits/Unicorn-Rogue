using System;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 캠페인의 [부대 1] [부대 2] [부대 3] 버튼 줄 (12-25, GDD 12.6). 천하 지도 · 편성 · 모병소에 하나씩 있고, 어디서 골라도 같은 부대가 골라진다
    /// (RunState.Squad = 출진할 부대). 아직 없는 부대의 버튼은 숨기고, 출진 준비에서만 어두운 빈칸으로 남긴다 (showMissing).
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class SquadTabsView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button[] buttons = new Button[0];
        public Text[] labels = new Text[0];
        public Color onColor = new Color(0.78f, 0.58f, 0.16f);
        public Color offColor = new Color(0.27f, 0.29f, 0.37f);

        [Tooltip("장수 이름을 아랫줄에 (좁은 자리)")]
        public bool twoLines;

        [Tooltip("장수 그림 (출진 준비에서만, 없으면 비움): 고른 부대만 움직인다")]
        public UIFrameAnimator[] portraits = new UIFrameAnimator[0];

        [Tooltip("아직 없는 부대를 숨기지 않고 누를 수 없는 어두운 빈칸으로 보인다 (출진 준비)")]
        public bool showMissing;
        public Color missingColor = new Color(0.13f, 0.14f, 0.18f);

        /// <summary>지금 있는 부대의 버튼 수</summary>
        public int Count => RunState.InCampaign ? Mathf.Min(buttons.Length, RunState.Campaign.squads.Count) : 0;

        private Action onChanged;
        private UnitData[] shown;

        /// <param name="changed">다른 부대를 골랐을 때 (화면을 다시 그린다)</param>
        public void Bind(Action changed)
        {
            onChanged = changed;
            Refresh();
        }

        public void OnClick(int index)
        {
            var before = RunState.Squad;
            RunState.SelectSquad(index);
            if (RunState.Squad == before) return;
            Refresh();
            onChanged?.Invoke();
        }

        public void Refresh()
        {
            var squads = RunState.InCampaign ? RunState.Campaign.squads : null;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = squads != null && i < squads.Count;
                buttons[i].gameObject.SetActive(on || showMissing);
                buttons[i].interactable = on;
                if (!on)
                {
                    labels[i].text = $"<color=#6A6D7C>부대 {i + 1}</color>";
                    buttons[i].targetGraphic.color = missingColor;
                    if (i < portraits.Length) ShowPortrait(i, null, false);
                    continue;
                }
                var leader = CampaignProgress.LeaderOf(squads[i]);
                labels[i].text = $"부대 {i + 1}" + (leader != null ? $"{(twoLines ? "\n" : "  ")}<size={(twoLines ? 18 : 20)}>{leader.data.unitName} Lv.{leader.level}</size>" : "");
                buttons[i].targetGraphic.color = squads[i] == RunState.Squad ? onColor : offColor;
                if (i < portraits.Length) ShowPortrait(i, leader != null ? leader.data : null, squads[i] == RunState.Squad);
            }
        }

        private void ShowPortrait(int i, UnitData unit, bool selected)
        {
            if (shown == null) shown = new UnitData[portraits.Length];
            if (unit != shown[i] || unit == null)
            {
                shown[i] = unit;
                portraits[i].SetFrames(unit != null ? unit.idleFrames : null, unit != null ? unit.frameRate : 6f);
            }
            portraits[i].SetPlaying(selected);
        }
    }
}
