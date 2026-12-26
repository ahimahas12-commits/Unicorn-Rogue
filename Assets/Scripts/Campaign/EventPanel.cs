using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 이벤트 화면 (GDD 12.21, 12-26): 천하 지도는 그대로 보이고, 그 위에 갈 수 있는 길마다 깃발이 꽂힌다.
    ///   깃발을 고르면 싸울 땅에 금색 테두리, 그 사이 이웃 세력이 차지할 땅에 화살표. 오른쪽 = 설명 · 함께할 동료 · [○○ 시작] · [확인]
    ///   [시작] → 동료가 있으면 합류 장면 (그림 · 한마디 · 데려온 병사) → [확인]
    ///   벌이는 이벤트가 있으면 그 내용만 보인다.
    /// 규칙은 CampaignEvents.cs, 오브젝트는 빌드 스크립트 (5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class EventPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 지도 위 (순서 = CampaignData.events 순서)")]
        public Button[] flags;
        [Tooltip("깃발 테두리 (고른 것 = 금색)")]
        public Image[] flagFrames;
        public Image[] flagFaces;
        public Text[] flagTexts;
        [Tooltip("이벤트마다 이웃 세력의 화살표 묶음")]
        public GameObject[] arrows;

        [Header("빌드 스크립트가 연결 — 오른쪽")]
        public Text titleText;
        public Text landsText;
        public Text summaryText;
        [Tooltip("함께할 동료 (없으면 숨김)")]
        public GameObject companionBox;
        public UIFrameAnimator companionAnim;
        public Text companionName;
        public GameObject[] unitBoxes;
        public UIFrameAnimator[] unitAnims;
        public Text unitsText;
        [Tooltip("그 사이 천하는 (없으면 숨김)")]
        public GameObject worldBox;
        public Image[] worldDots;
        public Text[] worldTexts;
        [Tooltip("[시작] 대신 보이는 글 (진행 중 · 준비 중)")]
        public Text stateText;
        public Button startButton;
        public Text startText;
        public Button closeButton;

        [Header("빌드 스크립트가 연결 — 동료 합류 장면")]
        public GameObject joinView;
        public UIFrameAnimator joinAnim;
        public UIFrameAnimator[] joinUnitAnims;
        public Text joinName;
        public Text joinLine;
        public Text joinSquadText;
        public Text[] joinMembers;
        public Button joinButton;

        [Header("색")]
        public Color frameOnColor = new Color(1f, 0.85f, 0.45f);
        public Color frameOffColor = new Color(0.34f, 0.36f, 0.44f);
        public Color readyColor = new Color(0.62f, 0.2f, 0.17f);
        public Color lockedColor = new Color(0.2f, 0.21f, 0.25f);
        public Color textColor = Color.white, lockedTextColor = new Color(0.6f, 0.61f, 0.67f);

        private CampaignProgress progress;
        private Action<int> onShow;
        private Action onStarted, onClosed;
        private int selected = CampaignProgress.NoEvent;
        /// <summary>지금 누를 수 있는 깃발들</summary>
        private readonly List<int> shown = new List<int>();

        /// <param name="show">고른 이벤트가 바뀔 때 (지도의 테두리). NoEvent = 닫힘</param>
        /// <param name="started">이벤트를 시작한 직후 (저장 · 지도 갱신)</param>
        public void Open(CampaignProgress p, Action<int> show, Action started, Action closed)
        {
            progress = p;
            onShow = show;
            onStarted = started;
            onClosed = closed;
            joinView.SetActive(false);
            transform.SetAsLastSibling();
            shown.Clear();
            if (p.currentEvent != CampaignProgress.NoEvent) shown.Add(p.currentEvent);
            else shown.AddRange(p.EventChoices());
            for (int i = 0; i < flags.Length; i++) flags[i].gameObject.SetActive(shown.Contains(i));
            int first = shown.FindIndex(p.CanStartEvent);
            Select(shown.Count == 0 ? CampaignProgress.NoEvent : shown[Mathf.Max(0, first)]);
            gameObject.SetActive(true);
        }

        /// <summary>지도의 깃발</summary>
        public void OnClickFlag(int e) => Select(e);

        private void Select(int e)
        {
            selected = e;
            onShow(e);
            Refresh();
        }

        private void Refresh()
        {
            var ev = progress.Event(selected);
            bool running = selected != CampaignProgress.NoEvent && selected == progress.currentEvent, ready = ev != null && ev.ready;
            for (int i = 0; i < flags.Length; i++)
            {
                bool open = progress.Event(i) != null && progress.Event(i).ready;
                flagFrames[i].color = i == selected ? frameOnColor : frameOffColor;
                flagFaces[i].color = open ? readyColor : lockedColor;
                flagTexts[i].color = open ? textColor : lockedTextColor;
                arrows[i].SetActive(i == selected && open);
            }
            if (ev == null) return;

            titleText.text = ev.title;
            landsText.text = LandsLine(selected);
            summaryText.text = ev.summary;

            // 함께할 동료: 아직 시작하지 않은 이벤트만
            var leader = running || !ready ? null : progress.CompanionOf(selected);
            companionBox.SetActive(leader != null);
            if (leader != null)
            {
                Play(companionAnim, leader);
                companionName.text = leader.unitName;
                for (int i = 0; i < unitBoxes.Length; i++)
                {
                    bool on = i < ev.companionUnits.Length && ev.companionUnits[i] != null;
                    unitBoxes[i].SetActive(on);
                    if (on) Play(unitAnims[i], ev.companionUnits[i]);
                }
                unitsText.text = UnitsLine(ev.companionUnits);
            }

            // 그 사이 천하는
            var world = new List<(Color color, string text)>();
            if (ready) foreach (var a in ev.aftermath) if (progress.AbsorbLine(a, out var line, out var color)) world.Add((color, line));
            worldBox.SetActive(world.Count > 0);
            for (int i = 0; i < worldTexts.Length; i++)
            {
                bool on = i < world.Count;
                worldTexts[i].gameObject.SetActive(on);
                worldDots[i].gameObject.SetActive(on);
                if (!on) continue;
                worldTexts[i].text = world[i].text;
                worldDots[i].color = world[i].color;
            }

            bool can = progress.CanStartEvent(selected);
            startButton.gameObject.SetActive(can);
            startText.text = $"{ev.title} 시작";
            stateText.text = can ? "" : running ? "진행 중" : "준비 중";
            LinkKeys(can);
        }

        /// <summary>방향키: 깃발끼리 ← →, 맨 오른쪽 깃발에서 → 는 오른쪽 버튼</summary>
        private void LinkKeys(bool can)
        {
            Selectable right = can ? startButton : closeButton;
            for (int i = 0; i < shown.Count; i++)
                Link(flags[shown[i]], null, null, i > 0 ? flags[shown[i - 1]] : null, i + 1 < shown.Count ? flags[shown[i + 1]] : right);
            var flag = selected != CampaignProgress.NoEvent ? flags[selected] : null;
            Link(startButton, flag, closeButton, flag, null);
            Link(closeButton, can ? startButton : flag, null, flag, null);
        }

        private static void Link(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right) =>
            s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };

        /// <summary>싸울 곳 한 줄: 바깥 땅 → 본거지. 바깥 땅이 많으면 수만.</summary>
        private string LandsLine(int e)
        {
            var outer = new List<string>();
            string last = "";
            for (int t = 0; t < progress.lands.Length; t++)
            {
                if (!progress.IsLandOf(e, t) || (progress.IsMine(t) && t != progress.HomeLand)) continue;
                var fa = progress.OwnerFaction(t);
                if (t == progress.HomeLand || (fa != null && fa.regionName == progress.LandName(t))) last = progress.LandName(t);
                else outer.Add(progress.LandName(t));
            }
            string way = outer.Count > 3 ? $"땅 {outer.Count}곳" : string.Join(" · ", outer);
            return way == "" ? last : last == "" ? way : $"{way} → {last}";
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

        private static void Play(UIFrameAnimator anim, UnitData u)
        {
            anim.SetFrames(u != null ? u.idleFrames : null, u != null ? u.frameRate : 10f);
            anim.SetPlaying(true);
        }

        /// <summary>[○○ 시작]</summary>
        public void OnClickStart()
        {
            if (!progress.CanStartEvent(selected)) return;
            var ev = progress.Event(selected);
            var squad = progress.StartEvent(selected);
            onStarted();
            if (squad == null) { OnClickClose(); return; }

            var leader = CampaignProgress.LeaderOf(squad);
            Play(joinAnim, leader.data);
            joinName.text = leader.data.unitName;
            joinLine.text = leader.data == ev.companion ? ev.companionLine : "저도 함께 싸우겠습니다!"; // 대신 온 장수
            joinSquadText.text = $"부대 {progress.squads.Count}";
            var members = new List<SquadMember> { leader };
            for (int i = 0; i < SquadState.TotalSlots; i++) if (!squad.IsEmpty(i) && squad.slots[i] != leader) members.Add(squad.slots[i]);
            for (int i = 0; i < joinUnitAnims.Length; i++) Play(joinUnitAnims[i], i + 1 < members.Count ? members[i + 1].data : null);
            for (int i = 0; i < joinMembers.Length; i++) joinMembers[i].text = i < members.Count ? $"{members[i].data.unitName}  <color=#ccccd9>Lv.{members[i].level}</color>" : "";
            for (int i = 0; i < arrows.Length; i++) arrows[i].SetActive(false);
            joinView.SetActive(true);
        }

        /// <summary>[확인] · Esc (합류 장면의 [확인]도)</summary>
        public void OnClickClose()
        {
            joinView.SetActive(false);
            gameObject.SetActive(false);
            onShow(CampaignProgress.NoEvent);
            onClosed();
        }
    }
}
