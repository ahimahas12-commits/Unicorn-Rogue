using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 이벤트 목록의 카드 하나 (12-26): 평소에는 이름 · 한 줄 설명, 고르면 그 자리에서 펼쳐져 함께할 동료와 그 사이의 정세가 보인다.
    /// 오브젝트는 빌드 스크립트 (5. 천하 지도 씬 만들기)가 만든다. 펼친 만큼 아래 카드가 내려가는 것은 VerticalLayoutGroup이 한다.
    /// </summary>
    public class EventItemView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Button button;
        [Tooltip("테두리 (고른 카드 = 금색)")]
        public Image frame;
        public Image inner;
        public Text titleText, summaryText;
        [Tooltip("진행 중 · 준비 중")]
        public Text stateText;
        [Tooltip("펼쳤을 때: 함께할 동료")]
        public GameObject companionBox;
        public UIFrameAnimator companionAnim;
        public Text companionName;
        public GameObject[] unitBoxes;
        public UIFrameAnimator[] unitAnims;
        public Text unitsText;
        [Tooltip("펼쳤을 때: 그 사이 천하는")]
        public GameObject worldHead;
        public GameObject[] worldRows;
        public Image[] worldDots;
        public Text[] worldTexts;
        [Tooltip("펼쳤을 때 맨 아래의 여백")]
        public GameObject foot;

        [Header("색")]
        public Color selectedColor = new Color(1f, 0.85f, 0.45f);
        public Color normalColor = new Color(0.34f, 0.36f, 0.44f), lockedColor = new Color(0.24f, 0.25f, 0.3f);
        public Color innerColor = new Color(0.17f, 0.18f, 0.235f), innerLockedColor = new Color(0.15f, 0.155f, 0.19f);
        public Color textColor = Color.white, subTextColor = new Color(0.8f, 0.8f, 0.85f), lockedTextColor = new Color(0.49f, 0.5f, 0.55f);

        /// <param name="open">고른 카드 (펼친다)</param>
        /// <param name="companion">함께할 장수 (없으면 null)</param>
        /// <param name="world">그 사이 이웃 세력이 하는 일</param>
        public void Bind(CampaignEvent ev, bool open, bool running, UnitData companion, List<(Color color, string text)> world)
        {
            bool ready = ev.ready;
            button.interactable = ready;
            frame.color = open ? selectedColor : ready ? normalColor : lockedColor;
            inner.color = ready ? innerColor : innerLockedColor;
            titleText.text = ev.title;
            titleText.color = ready ? textColor : lockedTextColor;
            summaryText.text = ev.summary;
            summaryText.color = ready ? subTextColor : lockedTextColor;
            stateText.text = running ? "진행 중" : ready ? "" : "준비 중";

            bool mate = open && companion != null, news = open && world.Count > 0;
            companionBox.SetActive(mate);
            worldHead.SetActive(news);
            foot.SetActive(mate || news);
            for (int i = 0; i < worldRows.Length; i++)
            {
                bool on = news && i < world.Count;
                worldRows[i].SetActive(on);
                if (!on) continue;
                worldDots[i].color = world[i].color;
                worldTexts[i].text = world[i].text;
            }
            if (!mate) return;
            Play(companionAnim, companion);
            companionName.text = companion.unitName;
            for (int i = 0; i < unitBoxes.Length; i++)
            {
                bool on = i < ev.companionUnits.Length && ev.companionUnits[i] != null;
                unitBoxes[i].SetActive(on);
                if (on) Play(unitAnims[i], ev.companionUnits[i]);
            }
            unitsText.text = UnitsLine(ev.companionUnits);
        }

        private static void Play(UIFrameAnimator anim, UnitData u)
        {
            anim.SetFrames(u.idleFrames, u.frameRate);
            anim.SetPlaying(true);
        }

        /// <summary>"단창기병 2 · 의용궁병 1"</summary>
        private static string UnitsLine(UnitData[] units)
        {
            var names = new List<string>();
            foreach (var u in units)
            {
                if (u == null || names.Exists(n => n.StartsWith(u.unitName + " "))) continue;
                names.Add($"{u.unitName} {Array.FindAll(units, x => x == u).Length}");
            }
            return string.Join(" · ", names);
        }
    }
}
