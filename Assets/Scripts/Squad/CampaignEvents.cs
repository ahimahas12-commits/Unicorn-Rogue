using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 시나리오 이벤트 (GDD 12.21, 12-26).
    ///   · 한 번에 이벤트 하나만 벌인다. 그 이벤트의 땅 (상대 세력의 땅 + extraLands)만 칠 수 있고 얻을 수 있다. 신야의 산적은 늘 칠 수 있다
    ///   · 새 판은 앞 이벤트가 없는 이벤트 (산적 토벌)를 벌인 채로 시작한다
    ///   · 상대 세력이 멸망하면 (산적 토벌은 1단계 두목을 잡으면, 12-26 사용자) 끝난다. 신야의 산적 2단계는 그 뒤에도 아무 때나 칠 수 있다. 그때 aftermath의 땅을 이웃 세력이 차지하고, 다음 이벤트를 고를 수 있다
    ///   · 이벤트를 시작하면 동료 장수가 병사를 데리고 새 부대로 합류한다
    /// 데이터에 이벤트가 없으면 (2번 메뉴를 다시 돌리기 전) 예전처럼 모든 땅이 열려 있다.
    /// </summary>
    public partial class CampaignProgress
    {
        /// <summary>지금 벌이는 이벤트 번호 (NoEvent = 아직 고르지 않음)</summary>
        public int currentEvent = NoEvent;
        public const int NoEvent = -1;
        /// <summary>산적 토벌 이벤트를 끝내려면 잡아야 하는 두목 수 (12-26, 사용자: 1단계만)</summary>
        public const int BanditEventBosses = 1;
        /// <summary>끝낸 이벤트 번호 (끝낸 순서대로)</summary>
        public readonly List<int> doneEvents = new List<int>();

        public CampaignEvent Event(int e) => HasEvents && e >= 0 && e < data.events.Length ? data.events[e] : null;
        public bool HasEvents => data != null && data.events != null && data.events.Length > 0;

        public int EventIndex(string id)
        {
            for (int e = 0; HasEvents && e < data.events.Length; e++) if (data.events[e].id == id) return e;
            return NoEvent;
        }

        private void ResetEvents()
        {
            for (int e = 0; HasEvents && e < data.events.Length && currentEvent == NoEvent; e++)
                if (data.events[e].after.Length == 0) currentEvent = e;
        }

        /// <summary>이 이벤트의 상대 세력 번호 (산적 토벌처럼 세력이 아니면 -1)</summary>
        public int EventTarget(int e)
        {
            var ev = Event(e);
            for (int f = 0; ev != null && f < factions.Length; f++) if (Faction(f).factionName == ev.targetFaction) return f;
            return -1;
        }

        /// <summary>지금 이벤트에서 싸우거나 얻을 수 있는 땅인가 (신야는 늘)</summary>
        public bool IsEventLand(int t) => !HasEvents || t == HomeLand || IsLandOf(currentEvent, t);

        /// <summary>그 이벤트의 땅인가: 상대 세력이 지금 가진 땅 + 가는 길의 땅</summary>
        public bool IsLandOf(int e, int t)
        {
            var ev = Event(e);
            if (ev == null) return false;
            int f = EventTarget(e);
            return (f >= 0 ? OwnerOf(t) == f : t == HomeLand) || System.Array.IndexOf(ev.extraLands, LandName(t)) >= 0;
        }

        /// <summary>
        /// 지금 고를 수 있는 갈래 (아직 준비 중인 것도 어둡게 보이도록 함께): 방금 끝낸 이벤트에 이어지고, 상대가 아직 남아 있는 이벤트. 벌이는 중이면 빈 목록.
        /// </summary>
        public List<int> EventChoices()
        {
            var list = new List<int>();
            if (!HasEvents || currentEvent != NoEvent || doneEvents.Count == 0) return list;
            string last = Event(doneEvents[doneEvents.Count - 1]).id;
            for (int e = 0; e < data.events.Length; e++)
            {
                int f = EventTarget(e);
                if (!doneEvents.Contains(e) && System.Array.IndexOf(data.events[e].after, last) >= 0 && (f < 0 || LandCount(f) > 0)) list.Add(e);
            }
            return list;
        }

        /// <summary>골라야 할 이벤트가 있나 ([이벤트] 버튼의 느낌표)</summary>
        public bool EventWaiting => EventChoices().Exists(CanStartEvent);

        public bool CanStartEvent(int e) => !InWave && Event(e) != null && Event(e).ready && EventChoices().Contains(e);

        /// <summary>이벤트를 시작한다: 그 땅이 열리고 동료가 합류한다. 턴은 지나지 않는다. 합류한 부대를 돌려준다 (없으면 null).</summary>
        public SquadState StartEvent(int e)
        {
            if (!CanStartEvent(e)) return null;
            currentEvent = e;
            return JoinCompanion(Event(e));
        }

        /// <summary>이 이벤트에서 합류할 장수: 정해진 동료. 이미 데리고 있으면 (처음부터 리더로 골랐으면) 대신 오는 장수. 올 수 없으면 null.</summary>
        public UnitData CompanionOf(int e)
        {
            var ev = Event(e);
            if (ev == null || ev.companion == null || squads.Count == 0 || squads.Count >= MaxSquads) return null;
            foreach (var u in new[] { ev.companion, data.spareJoinLeader })
                if (u != null && !squads.Exists(s => LeaderOf(s) != null && LeaderOf(s).data == u)) return u;
            return null;
        }

        private SquadState JoinCompanion(CampaignEvent ev)
        {
            var leader = CompanionOf(currentEvent);
            if (leader == null) return null;
            int level = Mathf.Max(1, AverageLevel(squads[0]) - JoinLevelGap);
            var squad = new SquadState { reserveOpen = MetaProgress.BaseReserveSlots };
            squad.slots[PrTestSquad.IsBackUnit(leader) ? SquadState.FrontSlots + 1 : 1] = NewMember(leader, level, rng);
            foreach (var u in ev.companionUnits)
            {
                int at = u != null ? HireSlot(squad, u) : -1;
                if (at >= 0) squad.slots[at] = NewMember(u, level, rng);
            }
            squads.Add(squad);
            return squad;
        }

        /// <summary>이 이벤트의 목표를 이루었나: 상대 세력이 땅을 모두 잃음 (산적 토벌 = 1단계 두목을 잡음)</summary>
        private bool IsEventWon(int e) => EventTarget(e) >= 0 ? LandCount(EventTarget(e)) == 0 : homeLevel >= BanditEventBosses;

        /// <summary>
        /// 목표를 이룬 이벤트를 끝낸다: 이웃 세력이 땅을 차지하고, 소식을 올린다. 다음 갈래의 상대도 이미 없앴으면 (이벤트가 생기기 전의 저장) 그것도 이어서 끝낸다.
        /// </summary>
        public void SettleEvents(List<string> lines)
        {
            while (HasEvents)
            {
                int e = currentEvent != NoEvent ? currentEvent : NextWonEvent();
                if (e == NoEvent || !IsEventWon(e)) return;
                currentEvent = NoEvent;
                doneEvents.Add(e);
                if (lines != null) lines.Add($"<color=#ffd27a>이벤트 완료: {Event(e).title}</color>");
                foreach (var a in Event(e).aftermath) Absorb(a);
            }
        }

        /// <summary>끝낸 이벤트에 이어지는 것 중 이미 목표를 이룬 이벤트. EventChoices는 상대가 없어진 이벤트를 빼므로 따로 찾는다.</summary>
        private int NextWonEvent()
        {
            string last = doneEvents.Count > 0 ? Event(doneEvents[doneEvents.Count - 1]).id : "";
            for (int e = 0; e < data.events.Length; e++)
            {
                int f = EventTarget(e);
                if (data.events[e].ready && f >= 0 && !IsDisplayOnly(f) && !doneEvents.Contains(e) && System.Array.IndexOf(data.events[e].after, last) >= 0 && IsEventWon(e)) return e;
            }
            return NoEvent;
        }

        /// <summary>내가 고르지 않은 땅을 이웃 세력이 차지한다. 이미 내 땅이거나 그 세력이 없어졌으면 아무 일도 없다.</summary>
        private void Absorb(LandAbsorb a)
        {
            int t = LandIndex(a.land), by = System.Array.FindIndex(data.factions, f => f.factionName == a.faction);
            if (t < 0 || by < 0 || IsMine(t) || OwnerOf(t) == by || LandCount(by) == 0) return;
            var loser = OwnerFaction(t);
            int loserIndex = OwnerOf(t);
            lands[t].owner = by;
            lands[t].defense = MaxDefense(t);
            lands[t].idle = 0;
            string winner = Faction(by).factionName, land = LandName(t);
            bool gone = loser != null && LandCount(loserIndex) == 0;
            pendingNews.Add(new NewsItem(NewsKind.Danger,
                gone ? $"{Korean.With(winner, "이", "가")} {Korean.With(loser.factionName, "을", "를")} 멸망시켰다" : $"{Korean.With(winner, "이", "가")} {Korean.With(land, "을", "를")} 차지했다",
                $"{Korean.With(land, "은", "는")} 이제 {winner}의 땅이다.", Faction(by).rulerUnit));
        }

        /// <summary>이벤트 화면의 "그 사이 천하는" 한 줄. 이미 일어났거나 일어나지 않을 일이면 false.</summary>
        public bool AbsorbLine(LandAbsorb a, out string line, out Color color)
        {
            int t = LandIndex(a.land), by = System.Array.FindIndex(data.factions, f => f.factionName == a.faction);
            line = "";
            color = Color.white;
            if (t < 0 || by < 0 || IsMine(t) || OwnerOf(t) == by || LandCount(by) == 0) return false;
            var loser = OwnerFaction(t);
            string winner = Korean.With(Faction(by).rulerName, "이", "가");
            line = loser != null && LandCount(OwnerOf(t)) == 1 ? $"{winner} {Korean.With(loser.rulerName, "을", "를")} 멸망시킨다" : $"{winner} {Korean.With(a.land, "을", "를")} 차지한다";
            color = Color.Lerp(Faction(by).color, Color.white, 0.15f);
            return true;
        }

        // ── 이벤트 순서와 적 레벨 ──

        /// <summary>지금이 몇 번째 이벤트인가 (0부터, 고르는 중이면 다음 이벤트의 번호)</summary>
        public int EventOrder => doneEvents.Count;

        /// <summary>
        /// 이 땅의 기본 적 레벨 (12-26, 사용자): 땅이 아니라 몇 번째 이벤트인지로 정한다. 신야의 산적과, 이벤트 순서 표에 없는 경우는 땅에 적힌 레벨.
        /// </summary>
        private int BaseEnemyLevel(int t)
        {
            var s = StageOf(t);
            if (t == HomeLand || !HasEvents || !IsLandOf(currentEvent, t) || EventOrder >= data.eventLevels.Length) return s.enemyLevel;
            return IsCapital(t) ? data.eventCapitalLevels[EventOrder] : data.eventLevels[EventOrder];
        }
    }
}
