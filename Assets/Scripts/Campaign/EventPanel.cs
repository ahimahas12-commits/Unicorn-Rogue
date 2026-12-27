using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 이벤트 화면 (GDD 12.21, 12-26): 천하 지도는 그대로 보이고, 그 위에 갈 수 있는 길마다 깃발이 꽂힌다.
    ///   들어가면 오른쪽에 이벤트 목록만 보이고, 아무것도 골라져 있지 않아 [이벤트 시작]은 꺼져 있다.
    ///   목록 (또는 깃발)에서 고르면 카드가 펼쳐지고 (동료 · 그 사이 천하는), 지도에는 싸울 땅의 금색 테두리와 이웃 세력의 화살표, [이벤트 시작]이 켜진다.
    ///   [이벤트 시작] → 동료가 있으면 합류 장면 (그림 · 한마디 · 데려온 병사) → [확인]
    ///   벌이는 이벤트가 있으면 그 카드 하나만 보인다 ([뒤로]만).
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
        [Tooltip("다음 이벤트 · 진행 중인 이벤트")]
        public Text headText;
        [Tooltip("목록의 카드 (순서 = CampaignData.events 순서)")]
        public EventItemView[] items;
        [Tooltip("[이벤트 시작]")]
        public Button startButton;
        [Tooltip("[뒤로]")]
        public Button closeButton;
        [Tooltip("키보드 범위 (처음 커서 = 고를 수 있는 첫 카드)")]
        public KeyboardScope scope;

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
            for (int i = 0; i < items.Length; i++) items[i].gameObject.SetActive(shown.Contains(i));
            bool running = p.currentEvent != CampaignProgress.NoEvent;
            headText.text = running ? "진행 중인 이벤트" : "다음 이벤트";
            startButton.gameObject.SetActive(!running);
            // 처음에는 아무것도 고르지 않는다. 벌이는 이벤트를 다시 볼 때만 펼쳐 둔다
            Select(running ? p.currentEvent : CampaignProgress.NoEvent);
            int first = shown.FindIndex(p.CanStartEvent);
            scope.firstSelected = first >= 0 ? items[shown[first]].button : closeButton;
            gameObject.SetActive(true);
        }

        /// <summary>목록의 카드 · 지도의 깃발</summary>
        public void OnClickEvent(int e) => Select(e);

        private void Select(int e)
        {
            selected = e;
            onShow(e);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < flags.Length; i++)
            {
                var ev = progress.Event(i);
                bool open = ev != null && ev.ready, on = i == selected;
                flags[i].interactable = open;
                flagFrames[i].color = on ? frameOnColor : frameOffColor;
                flagFaces[i].color = open ? readyColor : lockedColor;
                flagTexts[i].color = open ? textColor : lockedTextColor;
                arrows[i].SetActive(on && open);
                if (ev == null || !shown.Contains(i)) continue;

                bool running = i == progress.currentEvent;
                var world = new List<(Color color, string text)>();
                if (on) foreach (var a in ev.aftermath) if (progress.AbsorbLine(a, out var line, out var color)) world.Add((color, line));
                items[i].Bind(ev, on, running, on && !running ? progress.CompanionOf(i) : null, world);
            }
            startButton.interactable = progress.CanStartEvent(selected);
            LinkKeys();
        }

        /// <summary>방향키: 목록은 ↑ ↓, ← 는 지도의 깃발, 맨 아래는 [이벤트 시작] · [뒤로]</summary>
        private void LinkKeys()
        {
            var open = shown.FindAll(e => progress.Event(e).ready);
            Selectable bottom = startButton.interactable && startButton.gameObject.activeSelf ? startButton : closeButton;
            var last = open.Count > 0 ? items[open[open.Count - 1]].button : null;
            for (int i = 0; i < open.Count; i++)
            {
                Link(items[open[i]].button, i > 0 ? items[open[i - 1]].button : null, i + 1 < open.Count ? items[open[i + 1]].button : bottom, flags[open[i]], null);
                Link(flags[open[i]], null, null, i > 0 ? flags[open[i - 1]] : null, i + 1 < open.Count ? flags[open[i + 1]] : items[open[i]].button);
            }
            Link(startButton, last, null, closeButton, null);
            Link(closeButton, last, null, null, bottom == startButton ? startButton : null);
        }

        private static void Link(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right) =>
            s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };

        private static void Play(UIFrameAnimator anim, UnitData u)
        {
            anim.SetFrames(u != null ? u.idleFrames : null, u != null ? u.frameRate : 10f);
            anim.SetPlaying(true);
        }

        /// <summary>[이벤트 시작]</summary>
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

        /// <summary>[뒤로] · Esc (합류 장면의 [확인]도)</summary>
        public void OnClickClose()
        {
            joinView.SetActive(false);
            gameObject.SetActive(false);
            onShow(CampaignProgress.NoEvent);
            onClosed();
        }
    }
}
