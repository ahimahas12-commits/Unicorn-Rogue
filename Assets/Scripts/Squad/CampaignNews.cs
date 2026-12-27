using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>전황 일지 한 칸의 색: 위험(빨강) · 기회(노랑) · 소식(회색).</summary>
    public enum NewsKind { Danger, Chance, Info }

    /// <summary>전황 일지 [가기] 버튼이 하는 일.</summary>
    public enum NewsAction { None, Recovery, Land, Recruit, Research, Event }

    /// <summary>전황 일지 한 칸: 그림 · 제목 · 짧은 설명 · [가기].</summary>
    public class NewsItem
    {
        public NewsKind kind;
        public string title, detail;
        /// <summary>왼쪽 그림으로 쓸 유닛 (null = 책사 그림)</summary>
        public UnitData unit;
        public NewsAction action;
        /// <summary>action이 Land일 때 땅 번호, Recruit일 때 부대 번호 (-1 = 지금 부대 그대로)</summary>
        public int target = -1;
        /// <summary>장수가 땅을 옮긴 소식일 때 떠난 땅 (도착한 땅 = target, 아니면 -1). 일지를 닫으면 지도에서 걸어가는 모습을 보여준다</summary>
        public int movedFrom = -1;

        public NewsItem(NewsKind kind, string title, string detail, UnitData unit, NewsAction action = NewsAction.None, int target = -1)
        {
            this.kind = kind;
            this.title = title;
            this.detail = detail;
            this.unit = unit;
            this.action = action;
            this.target = target;
        }
    }

    /// <summary>
    /// 턴이 지날 때마다 (출진 · 쉬기 · 빈 땅 얻기) 한 번 보여주는 전황 일지의 내용 (GDD 12.3, 12-25).
    ///   왼쪽 = 소식 (BuildNews), 오른쪽 위 = 천하 통일까지의 목표 (Goals), 오른쪽 아래 = 방금 싸운 땅 (FocusLand)
    /// </summary>
    public partial class CampaignProgress
    {
        public const int MaxNews = 5;

        /// <summary>마지막으로 싸운 땅 (NoLand = 아직 없음)</summary>
        public int lastLand = NoLand;
        /// <summary>지난 웨이브에서 병법서를 얻었나 (연구할 수 있다는 소식은 그때만)</summary>
        public bool gotBooks;
        private int booksBefore;

        /// <summary>모병소에 한 번이라도 나온 적이 있는 유닛 종류 (에셋 이름, 기본 유닛은 빼고)</summary>
        public readonly HashSet<string> seenRecruits = new HashSet<string>();
        /// <summary>이번 턴에 모병소에 처음 나온 유닛 (기본 유닛은 빼고)</summary>
        private readonly List<UnitData> newRecruits = new List<UnitData>();

        private int TotalBooks { get { int n = 0; foreach (int b in books) n += b; return n; } }

        /// <summary>후보를 새로 뽑은 뒤: 기본 유닛이 아닌데 처음 보는 종류를 적어 둔다 (12-25, 사용자: 이때만 알린다).</summary>
        private void NoteNewRecruits(UnitData[] basics)
        {
            newRecruits.Clear();
            foreach (var m in recruits)
                if (m != null && (basics == null || System.Array.IndexOf(basics, m.data) < 0) && seenRecruits.Add(m.data.name)) newRecruits.Add(m.data);
        }

        /// <summary>
        /// 전황 일지의 소식 (최대 5개, 위험 → 기회 → 소식 순, 같은 종류끼리는 적은 순서대로). 웨이브 결과 화면에 이미 나온 내용은 넣지 않는다. basics = 모병소의 기본 유닛.
        ///   위험: 한 번 더 쓰러지면 끝인 장수 · 유닛
        ///   이번 턴의 사건 (turnEvents): 얻은 땅, 이웃 세력이 차지한 땅, 수비 회복, 장수 이동, 모병에 등장하는 유닛
        ///   기회: 고를 수 있는 이벤트, 장수 혼자인 부대, 두목 · 장수 출현, 열린 본거지, 부활시킬 수 있는 유닛, 모병소에 처음 온 유닛, 병법서를 얻어 연구할 수 있음
        ///   소식: 회복소에서 돌아온 유닛
        /// </summary>
        public List<NewsItem> BuildNews(UnitData[] basics)
        {
            var list = new List<NewsItem>(turnEvents);
            var members = new List<SquadMember>(AllMembers());

            foreach (var m in members.FindAll(x => x.IsLeader && x.IsCritical))
                list.Add(new NewsItem(NewsKind.Danger, $"{m.data.unitName}의 상처가 깊다",
                    $"한 번 더 상처를 입으면 게임 오버다. 회복소에서 군자금 {WoundCureCost}에 치료할 수 있다.", m.data, NewsAction.Recovery));
            var critical = members.FindAll(x => !x.IsLeader && x.IsCritical);
            if (critical.Count > 0)
                list.Add(new NewsItem(NewsKind.Danger, $"{critical[0].data.unitName}{(critical.Count > 1 ? $" 외 {critical.Count - 1}명" : "")}의 상처가 깊다",
                    $"한 번 더 쓰러지면 전사한다. 회복소에서 군자금 {UnitWoundCureCost}에 치료할 수 있다.", critical[0].data, NewsAction.Recovery));

            if (EventWaiting)
                list.Add(new NewsItem(NewsKind.Chance, "다음에 갈 길을 고를 때다", string.Join(" · ", EventChoices().FindAll(CanStartEvent).ConvertAll(e => Event(e).title)), null, NewsAction.Event));

            // 장수 혼자인 부대
            for (int i = 1; i < squads.Count; i++)
            {
                var leader = LeaderOf(squads[i]);
                if (squads[i].Count == 1 && leader != null)
                    list.Add(new NewsItem(NewsKind.Chance, $"부대 {i + 1}에 병사가 없다", $"아직 {leader.data.unitName} 혼자다. 모병소에서 유닛을 모으자.", leader.data, NewsAction.Recruit, i));
            }

            for (int t = 0; t < lands.Length; t++)
            {
                if (!BossNext(t) || !CanAttackLand(t)) continue;
                var boss = BossUnit(t);
                if (t == HomeLand)
                    list.Add(new NewsItem(NewsKind.Chance, $"{LandName(t)}에 두목이 나타났다",
                        homeLevel + 1 < HomeLevelCount ? "이기면 산적 토벌 다음 단계로 넘어간다." : $"이기면 {LandName(t)} 평정이다.", boss, NewsAction.Land, t));
                else if (IsCapital(t))
                    list.Add(new NewsItem(NewsKind.Chance, $"{OwnerFaction(t).factionName}의 본거지 {Korean.With(LandName(t), "이", "가")} 열렸다", $"총공격으로 본성까지 뚫으면 {Korean.With(OwnerFaction(t).factionName, "이", "가")} 멸망한다.", boss, NewsAction.Land, t));
                else
                    list.Add(new NewsItem(NewsKind.Chance, $"{Korean.With(boss.unitName, "이", "가")} {LandName(t)}에서 기다린다", $"이기면 {Korean.With(LandName(t), "이", "가")} 우리 땅이 된다.", boss, NewsAction.Land, t));
            }

            var dead = members.FindAll(m => m.IsDead && !m.IsRecovering);
            if (dead.Count > 0)
                list.Add(new NewsItem(NewsKind.Chance, $"쓰러진 유닛이 {dead.Count}명 있다", "회복소에서 부활시킬 수 있다.", dead[0].data, NewsAction.Recovery));

            var arrived = newRecruits.FindAll(u => System.Array.Exists(recruits, m => m != null && m.data == u));
            if (arrived.Count > 0)
                list.Add(new NewsItem(NewsKind.Chance, $"모병소에 새 유닛: {string.Join(", ", arrived.ConvertAll(u => u.unitName))}",
                    "처음 찾아온 유닛이다. 출진하고 돌아오면 떠난다.", arrived[0], NewsAction.Recruit));

            int raisable = gotBooks ? ResearchUnits(basics).FindAll(MetaProgress.CanUpgradeAny).Count : 0;
            if (raisable > 0)
                list.Add(new NewsItem(NewsKind.Chance, "새로 얻은 병법서로 연구할 수 있다", $"해금하거나 강화할 수 있는 유닛이 {raisable}종 있다.", null, NewsAction.Research));

            if (lastReturned.Count > 0)
            {
                var back = members.Find(m => m.data.unitName == lastReturned[0]);
                list.Add(new NewsItem(NewsKind.Info, $"회복소에서 돌아왔다: {string.Join(", ", lastReturned)}", "HP 100%로 다시 싸울 수 있다.", back != null ? back.data : null));
            }

            // 위험 → 기회 → 소식 (같은 종류는 순서 그대로)
            var sorted = new List<NewsItem>();
            foreach (var kind in new[] { NewsKind.Danger, NewsKind.Chance, NewsKind.Info }) sorted.AddRange(list.FindAll(n => n.kind == kind));
            list = sorted;
            if (list.Count > MaxNews) list.RemoveRange(MaxNews, list.Count - MaxNews);
            return list;
        }

        /// <summary>저장 요약 한 줄: 내 땅 수 · 신야 산적 (메인 화면).</summary>
        public string HomeLine()
        {
            if (HomeStage == null) return "";
            string bandit = IsHomeCalm ? "<color=#aaaaaa>평정 완료</color>"
                : $"{homeLevel + 1}단계 · 수비 {Defense(HomeLand)}/{MaxDefense(HomeLand)}" + (BossNext(HomeLand) ? "  <color=#ffd27a>두목 출현</color>" : "");
            return $"내 땅 {LandCount(OwnerMe)}곳  ·  {data.playerRegionName} 산적  {bandit}";
        }

        /// <summary>다음에 싸울 만한 땅: 산적 토벌 이벤트 동안은 신야, 그 뒤에는 갈 수 있는 적 땅 중 적 레벨이 가장 낮은 곳. 없으면 신야의 남은 산적, 그것도 없으면 NoLand.</summary>
        public int NextGoal()
        {
            bool bandits = HomeStage != null && !IsHomeCalm;
            if (bandits && (!HasEvents || doneEvents.Count == 0)) return HomeLand;
            int best = NoLand;
            for (int t = 0; t < lands.Length; t++)
                if (t != HomeLand && CanAttackLand(t) && (best < 0 || EnemyLevel(t, NextRoute(t, 0)) < EnemyLevel(best, NextRoute(best, 0)))) best = t;
            return best == NoLand && bandits ? HomeLand : best;
        }

        /// <summary>전황 일지 오른쪽 아래에 보일 땅: 방금 싸운 곳. 그곳을 얻었으면 다음 목표.</summary>
        public int FocusLand() =>
            lastLand != NoLand && CanAttackLand(lastLand) && !(lastLand == HomeLand && IsHomeCalm) ? lastLand : NextGoal();

        /// <summary>천하 통일까지의 목표 한 줄.</summary>
        public struct GoalLine
        {
            public string text;
            public bool done;
            /// <summary>전황 일지가 보여주는 땅의 목표인가 (밝게)</summary>
            public bool current;
        }

        /// <summary>천하 통일까지의 목표: 신야 산적 단계마다 한 줄, 끝낸 이벤트 → 벌이는 이벤트 → 앞으로의 이벤트 (만들어진 것만).</summary>
        public List<GoalLine> Goals()
        {
            var list = new List<GoalLine>();
            for (int i = 0; i < HomeLevelCount; i++)
                list.Add(new GoalLine { text = $"{data.playerRegionName} 산적 {i + 1}단계 토벌", done = homeLevel > i, current = FocusLand() == HomeLand && homeLevel == i });
            void Add(int e, bool done)
            {
                int f = EventTarget(e);
                if (f < 0) return; // 산적 토벌은 위에
                string left = !done && IsBig(f) ? OuterLeft(f) > 0 ? $" (본거지까지 {OuterLeft(f)}곳)" : " (본거지 열림)" : "";
                list.Add(new GoalLine { text = Event(e).title + left, done = done, current = e == currentEvent });
            }
            foreach (int e in doneEvents) Add(e, true);
            if (currentEvent != NoEvent) Add(currentEvent, false);
            for (int e = 0; HasEvents && e < data.events.Length; e++)
                if (Event(e).ready && e != currentEvent && !doneEvents.Contains(e)) Add(e, false);
            return list;
        }
    }
}
