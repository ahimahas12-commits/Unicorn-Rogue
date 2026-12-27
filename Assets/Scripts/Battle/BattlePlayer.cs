using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 전투 기록 재생 (웨이브 화면 · 전투 테스트 화면이 같이 쓴다).
    /// 한 번의 행동을 단계로 나눠, 단계마다 짧게 멈추며 보여준다 (GDD 18.1):
    ///   ① 공격자 위 기술 이름 → ② 공격 · 줌인 · 맞는 순간 멈춤 → ③ 피해 숫자 + HP 막대 흰 잔상
    ///   → ④ 버팀칸 → ⑤ 디버프 이름 → ⑥ 사기 막대
    /// 반격 · 엄호 · 이어 쏘기 · 긴급 구조처럼 바로 이어지는 일은 콤보로 묶어 빠르게 (GDD 17.1, PlayCombo).
    /// 보스 기믹은 보스마다 다른 박자로 (GDD 17.2, BattleEvent.beat → PlayBeatAct).
    /// 단계 사이 간격은 배속과 연출 설정(BattleFx.BeatScale)에 따라 줄어든다.
    /// </summary>
    public class BattlePlayer
    {
        private readonly MonoBehaviour host;
        private readonly IDictionary<BattleUnit, UnitSlotView> views;

        /// <summary>지금 전투 (새 전투마다 바뀜)</summary>
        public BattleSimulator Sim;
        public Func<float> Speed = () => 1f;
        public Action<string> Log;
        public Action<string> SetRoundText;
        public Action<BattleEvent> OnBattleEnd;
        /// <summary>보스 기믹 컷인 (예고 · 발동): 보스 실루엣 + 기믹 이름 + 대사</summary>
        public Func<BattleEvent, IEnumerator> GimmickCutIn;
        /// <summary>보스 기믹 예고 띠 (오른쪽 위)</summary>
        public BossGimmickBanner GimmickBanner;
        /// <summary>던지는 포물선 (진응의 그물)</summary>
        public IntentLines Lines;
        public MoraleBar Morale;
        public TurnOrderBar TurnBar;
        public BattleCommandPanel Command;
        /// <summary>수동 모드에서 아군 명령 고르기 (컨트롤러가 명령 칸을 띄우고 기다림)</summary>
        public Func<BattleUnit, IEnumerator> Choose;
        /// <summary>회유 (PR 모드, GDD 19장): 리더가 달려가 대화 → 결과 재생까지 컨트롤러가 한다 (actor, target)</summary>
        public Func<BattleUnit, BattleUnit, IEnumerator> Persuade;
        /// <summary>교대 (12-27): 부대 칸을 바꾸고 결과를 재생하는 것까지 컨트롤러가 한다 (물러나는 유닛, 들어올 부대원)</summary>
        public Func<BattleUnit, SquadMember, IEnumerator> Swap;

        public Color skillNameColor = new Color(1f, 1f, 1f, 1f);
        public Color passiveColor = new Color(1f, 0.85f, 0.2f);
        public Color debuffColor = new Color(0.85f, 0.55f, 1f);

        private UnitSlotView awayView; // 근접 공격하러 나가 있는 유닛

        public BattlePlayer(MonoBehaviour host, IDictionary<BattleUnit, UnitSlotView> views)
        {
            this.host = host;
            this.views = views;
        }

        private float speed => Mathf.Max(0.1f, Speed != null ? Speed() : 1f);

        /// <summary>단계 사이 멈춤 (배속 · 연출 설정 반영).</summary>
        public WaitForSeconds Wait(float sec) => new WaitForSeconds(sec * BattleFx.BeatScale / speed);

        /// <summary>새 전투: 나가 있던 유닛 기록을 지운다.</summary>
        public void ResetAway() { awayView = null; comboPlayed = false; comboMovers.Clear(); coverViews.Clear(); playedCovers.Clear(); ClearBeats(); }

        // ── 대신 맞기 (12-24): 지켜 줄 아군 앞으로 뛰어가 맞고 돌아온다. 대신 맞는 스킬은 모두 이 형식 (BattleEvent.coverBy) ──
        private readonly List<UnitSlotView> coverViews = new List<UnitSlotView>(); // 지금 앞에 나와 있는 유닛
        private readonly HashSet<BattleEvent> playedCovers = new HashSet<BattleEvent>(); // 공격과 함께 이미 보여준 것

        private UnitSlotView ViewOf(BattleUnit u) => u != null && views.TryGetValue(u, out var v) ? v : null;

        /// <summary>이 공격(Act)을 다른 유닛이 대신 맞나: 맞음 · 빗나감이 나오기 전의 '대신 맞기' 기록 (없으면 null).</summary>
        private static BattleEvent CoverOf(List<BattleEvent> list, int act)
        {
            if (list[act].type != BattleEventType.Act) return null;
            for (int j = act + 1; j < list.Count; j++)
            {
                var e = list[j];
                if (e.type == BattleEventType.Act || e.type == BattleEventType.Hit || e.type == BattleEventType.Miss) return null;
                if (e.coverBy != null) return e;
            }
            return null;
        }

        /// <summary>스킬 이름 → 지켜 줄 아군 앞으로 뛰어간다.</summary>
        private IEnumerator StepInFront(BattleEvent cover)
        {
            AppendLog(cover.message);
            playedCovers.Add(cover);
            var by = ViewOf(cover.coverBy);
            var caller = ViewOf(cover.actor);
            if (caller != null) caller.ShowFloat(cover.label, passiveColor, speed);
            if (by == null) yield break;
            if (!coverViews.Contains(by)) coverViews.Add(by);
            yield return by.GuardInFront(ViewOf(cover.coverFor), speed);
        }

        /// <summary>대신 맞으러 나간 유닛을 제자리로 (stay는 그대로 둔다).</summary>
        private IEnumerator ReturnCovers(UnitSlotView stay = null)
        {
            for (int i = coverViews.Count - 1; i >= 0; i--)
            {
                var v = coverViews[i];
                if (v == stay) continue;
                coverViews.RemoveAt(i);
                if (v != null) yield return v.ReturnHome(speed);
            }
        }

        /// <summary>
        /// 공격 횟수가 여러 번이면 (진응의 추가 공격 뒤 자기 차례, 한 번 더 행동 등) 제자리로 돌아왔다가 다시 나간다 (12-24).
        /// 한 번의 공격으로 여러 명 · 여러 번 때리는 것은 나간 자리에서 이어 때린다 (ClearWayFor).
        /// </summary>
        private IEnumerator ReturnBeforeAct(BattleUnit actor)
        {
            var v = ViewOf(actor);
            if (v != null && awayView == v) yield return ReturnAway();
        }

        public IEnumerator ReturnAway()
        {
            yield return ReturnMovers();
            yield return ReturnBeats();
            yield return ReturnStriker();
        }

        private IEnumerator ReturnStriker()
        {
            var v = awayView;
            awayView = null;
            if (v != null) yield return v.ReturnHome(speed);
        }

        /// <summary>
        /// 공격(Act)하기 전에 나가 있는 유닛 정리. 같은 유닛이 이어서 때리면 (여러 명을 때리는 기술) 제자리로 돌아가지 않고 다음 대상으로 바로 간다 (12-24).
        /// 도중에 낀 반격 · 엄호는 콤보로 재생되고, 콤보는 때리던 유닛을 그 자리에 둔다.
        /// </summary>
        private IEnumerator ClearWayFor(UnitSlotView av)
        {
            yield return ReturnMovers();
            if (!crew.Contains(av)) yield return ReturnBeats(); // 몰매 도중이 아니면 둘러싼 부하들도 돌아간다
            if (awayView != null && awayView != av) yield return ReturnStriker();
        }

        private void AppendLog(string line)
        {
            if (!string.IsNullOrEmpty(line)) Log?.Invoke(line);
        }

        // ─────────────────────────────────────────────────────
        // 라운드 진행 (한 차례씩)
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// 한 라운드를 한 차례씩: 공격 순서 바를 갱신하고, 수동 모드의 아군 차례에는 플레이어가 고를 때까지 기다린다.
        /// 연출 중에는 명령 칸이 어둡게 잠긴다 (GDD 18.1).
        /// </summary>
        public IEnumerator PlayRoundSteps()
        {
            var sim = Sim;
            PreviewNextAlly(null);
            yield return PlayEvents(sim.StartRound());
            if (TurnBar != null) TurnBar.ShowRound(sim.PredictOrder());
            while (!sim.IsOver)
            {
                var actor = sim.NextActor();
                if (actor == null) break;
                if (TurnBar != null) TurnBar.SetOrder(sim.PredictOrder(), actor);
                PreviewNextAlly(actor);

                ActiveSkillData skill = null;
                BattleUnit target = null;
                bool persuade = false, defend = false;
                SquadMember swap = null;
                if (BattleMode.Manual && Command != null && Choose != null && sim.NeedsManualChoice(actor))
                {
                    yield return ReturnAway();
                    yield return TurnBeat(actor);
                    yield return Choose(actor);
                    if (!Command.Cancelled) { skill = Command.ChosenSkill; target = Command.ChosenTarget; persuade = Command.ChosenPersuade; defend = Command.ChosenDefend; swap = Command.ChosenSwap; }
                }
                yield return ReturnBeforeAct(actor);
                if (defend) yield return PlayEvents(sim.Defend());
                else if (swap != null && Swap != null) yield return Swap(actor, swap);
                else if (persuade && target != null && Persuade != null) yield return Persuade(actor, target);
                else yield return PlayEvents(sim.ActNext(skill, target));

                // 내려찍기 · 질풍 연격: 한 번 더 → 다시 고른다
                while (sim.PendingExtraActor != null && !sim.IsOver)
                {
                    var ex = sim.PendingExtraActor;
                    ActiveSkillData s2 = null;
                    BattleUnit t2 = null;
                    if (BattleMode.Manual && Command != null && Choose != null && sim.NeedsManualChoice(ex))
                    {
                        yield return ReturnAway();
                        yield return TurnBeat(ex);
                        yield return Choose(ex);
                        if (!Command.Cancelled) { s2 = Command.ChosenSkill; t2 = Command.ChosenTarget; }
                    }
                    yield return ReturnBeforeAct(ex);
                    yield return PlayEvents(sim.ActExtra(s2, t2));
                }
                if (TurnBar != null) TurnBar.SetOrder(sim.PredictOrder(), null);
            }
            yield return ReturnAway(); // 라운드 끝 효과 (군수 보급 등)는 모두 제자리로 돌아온 뒤에 (12-24)
            yield return PlayEvents(sim.EndRound()); // 전투가 끝난 라운드도 라운드 끝 효과까지 한 뒤 승패를 알린다
        }

        /// <summary>
        /// 연출 중에도 명령 칸이 비어 있지 않게 (12-21): 지금 움직일 유닛(또는 그 뒤 순서)에서 처음 오는 '고를 아군'의 스킬을
        /// 어둡게 미리 보여준다. 그 아군 차례가 오면 바로 밝아진다.
        /// </summary>
        private void PreviewNextAlly(BattleUnit current)
        {
            if (!BattleMode.Manual || Command == null || Command.IsChoosing || Choose == null) return;
            var sim = Sim;
            if (sim == null) return;
            BattleUnit next = current != null && sim.NeedsManualChoice(current) ? current : null;
            if (next == null)
                foreach (var u in sim.PredictOrder())
                    if (u != current && sim.NeedsManualChoice(u)) { next = u; break; }
            if (next != null) Command.ShowIdle(next);
        }

        /// <summary>아군 차례가 오면: 그 유닛 표시를 먼저 띄우고 잠깐 쉰 뒤 명령 칸을 연다 (12-18, 정신없지 않게).</summary>
        private IEnumerator TurnBeat(BattleUnit actor)
        {
            if (actor != null && views.TryGetValue(actor, out var v)) v.SetTurnMarker(true);
            yield return new WaitForSeconds(turnBeatSeconds * BattleFx.BeatScale);
        }

        [Tooltip("아군 차례 표시 뒤 명령 칸이 열리기까지 (초)")]
        public float turnBeatSeconds = 0.5f;

        // ─────────────────────────────────────────────────────
        // 전투 기록 재생
        // ─────────────────────────────────────────────────────

        /// <summary>전투 기록 재생. 궁병이 여러 명을 쏘는 공격은 화살도 피해도 동시에, 근접 유닛이 여러 명을 치는 공격은 멈추지 않고 옮겨 가며.</summary>
        public IEnumerator PlayEvents(List<BattleEvent> list)
        {
            list = BattleEventGroups.GatherLinks(list);
            resumed = BattleEventGroups.ResumedActs(list);
            for (int i = 0; i < list.Count; i++)
            {
                var combo = BattleEventGroups.ComboAt(list, i, resumed);
                if (combo != null)
                {
                    yield return PlayCombo(list, combo);
                    i = combo.end - 1;
                    continue;
                }
                int end = BattleEventGroups.GroupEnd(list, i, resumed);
                if (end > i)
                {
                    yield return PlayGroup(list, i, end);
                    i = end - 1;
                    continue;
                }
                if (playedCovers.Remove(list[i])) continue;
                if (QuickInMob(list[i]) || ResumesAfter(list, i)) { PlayQuick(list[i]); continue; }
                BattleFx.PrepareAct(list, i); // 모든 공격 줌 준비 (치명타 · 약점은 더 크게)
                yield return PlayEvent(list[i], CoverOf(list, i));
            }
            // 몰매는 부하마다 기록이 따로 온다: 두목의 한 방까지 끝날 때까지 둘러싼 채로, 조여든 화면 그대로
            if (InMob && !list.Exists(e => e.beat == GimmickBeat.MobBlow))
            {
                if (comboPlayed) yield return ReturnMovers();
                comboPlayed = false;
                yield return ReturnCovers();
                RefreshAllStatus();
                if (TurnBar != null) TurnBar.SyncTags();
                yield break;
            }
            // 행동 결과가 다 나온 뒤 원래 화면으로 천천히 + 상태 칸 갱신
            BattleFx.Release();
            if (comboPlayed || InMob || pulled.Count > 0)
            {
                // 콤보가 있었으면 화면이 돌아오는 것과 함께 모두 제자리로 (GDD 17.1)
                comboPlayed = false;
                yield return ReturnAway();
            }
            yield return ReturnCovers();
            RefreshAllStatus();
            if (TurnBar != null) TurnBar.SyncTags(); // 순서 바의 기절 · 지연 글자는 연출이 끝난 뒤에 (12-22)
        }

        /// <summary>모든 유닛의 상태 칸 (기절 · 도발 · 표식 · 능력↓)을 지금 값으로.</summary>
        public void RefreshAllStatus()
        {
            foreach (var kv in views) if (kv.Value != null && kv.Value.Unit == kv.Key) kv.Value.RefreshStatus();
        }

        private HashSet<BattleEvent> resumed = new HashSet<BattleEvent>(); // 도중의 반격 뒤에 다시 이어 치는 공격들 (이번 기록)

        /// <summary>start부터의 결과들 뒤에 곧바로 열 공격이 다시 이어지나 (그러면 결과를 기다리지 않는다).</summary>
        private bool ResumesAfter(List<BattleEvent> list, int start)
        {
            for (int j = start; j < list.Count; j++)
                if (list[j].type == BattleEventType.Act) return j > start && resumed.Contains(list[j]);
            return false;
        }

        /// <summary>여러 명을 치는 공격 한 번 (BattleEventGroups.GroupEnd로 묶은 것).</summary>
        private IEnumerator PlayGroup(List<BattleEvent> list, int start, int end, bool quick = false) =>
            list[start].actor.HasClass(ClassType.Archer) ? PlayVolley(list, start, end, quick) : PlaySweep(list, start, end, quick);

        /// <summary>근접 열 공격 (GDD 18.1): 기술 이름은 한 번만, 치자마자 다음 대상으로. 숫자 · 디버프 · 쓰러짐은 기다리지 않고 함께 나온다.</summary>
        private IEnumerator PlaySweep(List<BattleEvent> list, int start, int end, bool quick)
        {
            var first = list[start];
            var av = ViewOf(first.actor);
            yield return ClearWayFor(av);
            yield return ReturnCovers();
            beatAct = null;
            var targets = new List<UnitSlotView>();
            int lastAct = start;
            for (int i = start; i < end; i++)
            {
                if (list[i].type != BattleEventType.Act) continue;
                lastAct = i;
                var t = ViewOf(list[i].target);
                if (t != null && !targets.Contains(t)) targets.Add(t);
            }
            bool again = resumed.Contains(first);
            BattleFx.BeginGroup(av, targets, false);
            if (!again && av != null && !string.IsNullOrEmpty(first.label))
            {
                av.ShowFloat(first.label, skillNameColor, speed, true);
                yield return Wait(0.4f);
            }
            float rest = 0.55f; // 마지막 한 대 뒤, 나온 것들을 읽을 시간
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Act)
                {
                    AppendLog(e.message);
                    if (i > start) yield return BeatWait(BattleFx.Combo.sweepGap, speed);
                    var struck = ViewOf(e.target);
                    var cover = CoverOf(list, i);
                    if (cover != null)
                    {
                        yield return StepInFront(cover);
                        struck = ViewOf(cover.coverBy) ?? struck;
                    }
                    if (av == null) continue;
                    if (i == start && !again) yield return av.Strike(struck, speed);
                    else yield return av.ComboStrike(struck, av.ComboSpot(struck), speed);
                    if (av.IsAway) awayView = av;
                    continue;
                }
                if (playedCovers.Remove(e)) continue;
                PlayQuick(e);
                if (e.type == BattleEventType.Hit && ViewOf(e.target) != null) yield return BattleFx.SweepHit(e, ViewOf(e.target), i > lastAct, speed);
                if (e.type == BattleEventType.Morale) rest = 1.3f;
                else if (e.type == BattleEventType.Death || (e.type == BattleEventType.Stagger && e.broken)) rest = Mathf.Max(rest, 0.8f);
            }
            if (!quick) yield return Wait(rest);
        }

        /// <param name="quick">콤보의 시작이면 true: 맞는 순간까지만 기다리고 나머지는 멈추지 않고 보여준다</param>
        private IEnumerator PlayVolley(List<BattleEvent> list, int start, int end, bool quick = false)
        {
            var first = list[start];
            UnitSlotView av = first.actor != null && views.TryGetValue(first.actor, out var a) ? a : null;
            yield return ClearWayFor(av);
            yield return ReturnCovers();
            var covers = new List<BattleEvent>();
            var targets = new List<UnitSlotView>();
            bool big = false;
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Hit && (e.critical || e.weakness)) big = true;
                if (e.type != BattleEventType.Act) continue;
                AppendLog(e.message);
                // 대신 맞는 유닛이 있으면 화살은 그 유닛에게 날아간다
                var cover = CoverOf(list, i);
                if (cover != null) covers.Add(cover);
                var tv = ViewOf(cover != null ? cover.coverBy : e.target);
                if (tv != null) targets.Add(tv);
            }
            // ① 기술 이름 (동시에 맞는 무리 가운데로 줌인)
            BattleFx.BeginGroup(av, targets, big);
            if (av != null && !string.IsNullOrEmpty(first.label))
            {
                av.ShowFloat(first.label, skillNameColor, speed, true);
                yield return Wait(0.4f);
            }
            foreach (var c in covers) yield return StepInFront(c);
            if (av != null) yield return av.ShootVolley(targets, speed);
            // 맞음 · 빗나감은 동시에
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Hit || e.type == BattleEventType.Miss) host.StartCoroutine(PlayEvent(e));
            }
            if (!quick) yield return Wait(0.55f);
            // 나머지 (패시브 · 무너짐 · 쓰러짐 · 사기)는 차례대로
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Act || e.type == BattleEventType.Hit || e.type == BattleEventType.Miss) continue;
                if (playedCovers.Remove(e)) continue;
                if (quick) PlayQuick(e);
                else yield return PlayEvent(e);
            }
        }

        // ─────────────────────────────────────────────────────
        // 콤보 (GDD 17.1): 시작 → 연타 몇 번이든 → 마무리. 기술마다 따로 만들지 않고, 기록에 '이어지는 일'
        // (BattleEvent.IsLink)이 있으면 모두 이 연출을 탄다. 빠르기 · 세기는 BattleFx.Combo 한곳에서 정한다.
        // ─────────────────────────────────────────────────────

        private readonly List<UnitSlotView> comboMovers = new List<UnitSlotView>(); // 이어 치러 나가 있는 근접 유닛
        private bool comboPlayed; // 이번 행동에 콤보가 있었나

        /// <summary>재생 중인 콤보 하나의 상태 (마디들이 겹쳐 재생되므로 함께 쓴다).</summary>
        private class ComboRun
        {
            public List<BattleEvent> list;
            public BattleCombo combo;
            /// <summary>다음에 닿을 마디 · 그 마디가 닿아도 되는 때: 연타는 늘 기록 순서대로, 고른 간격으로 닿는다</summary>
            public int next;
            public float readyAt;
            /// <summary>대상마다: 콤보에서 맞는 횟수 · 지금까지 맞은 횟수</summary>
            public readonly Dictionary<BattleUnit, int> hits = new Dictionary<BattleUnit, int>();
            public readonly Dictionary<BattleUnit, int> shown = new Dictionary<BattleUnit, int>();
        }

        private IEnumerator PlayCombo(List<BattleEvent> list, BattleCombo c)
        {
            comboPlayed = true;
            var run = new ComboRun { list = list, combo = c };
            for (int i = c.start; i < c.end; i++)
            {
                var e = list[i];
                if (e.type != BattleEventType.Hit || e.target == null) continue;
                run.hits.TryGetValue(e.target, out int n);
                run.hits[e.target] = n + 1;
            }

            // ① 시작: 공격이 닿는 순간까지는 보통 박자, 그 결과는 멈추지 않고 보여준다
            if (c.HasStarter)
            {
                int i = c.start;
                if (c.groupEnd > c.start)
                {
                    yield return PlayGroup(list, c.start, c.groupEnd, true);
                    for (; i < c.groupEnd; i++) CountHit(run, list[i]);
                }
                else
                {
                    BattleFx.PrepareAct(list, i);
                    yield return PlayEvent(list[i], CoverOf(list, i));
                    i++;
                }
                for (; i < c.firstLink; i++)
                {
                    if (playedCovers.Remove(list[i])) continue;
                    CountHit(run, list[i]);
                    if (IsBeatHit(list[i])) { AppendLog(list[i].message); yield return PlayBeatHit(list[i]); continue; }
                    PlayQuick(list[i]);
                    var hv = list[i].type == BattleEventType.Hit ? ViewOf(list[i].target) : null;
                    if (hv != null) yield return BattleFx.HitFx(list[i], hv, speed);
                    if (list[i].type == BattleEventType.Miss) BattleFx.SlowMoment(speed);
                }
            }

            // ② 연타: 마지막 발이 닿을 때를 먼저 정하고 거꾸로 세어, 서로 겹쳐서 고른 간격으로 닿게 출발시킨다
            int count = c.links.Count;
            var spots = new Vector3[count];
            var takes = new float[count];
            UnitSlotView victim = null;
            for (int k = 0; k < count; k++)
            {
                var link = c.links[k];
                var e = list[link.act >= 0 ? link.act : link.from];
                var av = ViewOf(e.actor);
                var tv = ViewOf(e.target);
                if (victim == null) victim = tv;
                spots[k] = av != null ? av.transform.position : new Vector3(0f, -100f, 0f);
                if (link.act < 0) takes[k] = BattleFx.ComboTime(BattleFx.Combo.supportSeconds, speed);
                if (av == null || link.act < 0) continue;
                spots[k] = FreeSpot(av, tv, spots, k);
                takes[k] = av.ComboStrikeSeconds(tv, spots[k], speed);
            }
            BattleFx.BeginCombo(victim);
            float gap = BattleFx.ComboInterval(speed);
            float last = c.HasStarter ? 0f : BattleFx.ComboTime(BattleFx.Combo.leadSeconds, speed) + takes[0] + gap * (count - 1);
            for (int k = 0; k < count; k++) last = Mathf.Max(last, takes[k] + gap * (count - 1 - k));
            if (c.HasStarter) last += BattleFx.ComboTime(BattleFx.Combo.beatSeconds, speed); // 앞의 공격을 보고 한 박자 쉰 뒤 몰아친다 (이름은 바로 뜬다)
            for (int k = 0; k < count; k++)
                host.StartCoroutine(PlayLink(run, k, last - gap * (count - 1 - k) - takes[k], spots[k]));
            while (run.next < count) yield return null;

            // ③ 마지막 피해를 읽을 시간. 돌아가는 것은 행동의 나머지 결과까지 다 나온 뒤 (PlayEvents 끝)
            foreach (var u in run.hits.Keys) ViewOf(u)?.EndCombo(speed);
            yield return BeatWait(ResumesAfter(list, c.end) || (c.end < list.Count && resumed.Contains(list[c.end])) ? BattleFx.Combo.sweepResume : BattleFx.Combo.afterSeconds, speed);
        }

        /// <summary>콤보의 한 마디. 출발은 겹치지만 닿는 것은 순서대로 (run.next).</summary>
        private IEnumerator PlayLink(ComboRun run, int k, float delay, Vector3 spot)
        {
            var list = run.list;
            var link = run.combo.links[k];
            var first = list[link.from];
            var av = ViewOf(first.actor);
            if (av != null && first.type == BattleEventType.PassiveProc) ShowProc(first, av);
            if (delay > 0f) yield return new WaitForSeconds(delay);
            // 같은 유닛이 두 번 이어 치면 앞의 것이 닿은 뒤에 움직인다
            int before = -1;
            for (int j = 0; j < k; j++) if (list[run.combo.links[j].from].actor == first.actor) before = j;
            while (run.next <= before) yield return null;

            if (link.act < 0) yield return new WaitForSeconds(BattleFx.ComboTime(BattleFx.Combo.supportSeconds, speed));
            else if (av != null)
            {
                yield return av.ComboStrike(ViewOf(list[link.act].target), spot, speed);
                if (av.IsAway && av != awayView && !crew.Contains(av) && !pulled.Contains(av) && !coverViews.Contains(av) && !comboMovers.Contains(av)) comboMovers.Add(av);
            }
            while (run.next < k || Time.time < run.readyAt) yield return null;

            bool isLast = k == run.combo.links.Count - 1;
            for (int i = link.from; i < link.to; i++)
            {
                var e = list[i];
                if (i == link.from && e.type == BattleEventType.PassiveProc) { AppendLog(e.message); continue; } // 이름은 출발할 때 띄웠다
                CountHit(run, e);
                if (i != link.impact || e.type != BattleEventType.Hit) { PlayQuick(e); continue; }

                var tv = ViewOf(e.target);
                AppendLog(e.message);
                if (tv == null) continue;
                int n = run.shown[e.target], all = run.hits[e.target];
                if (n < all) tv.ShowComboNumber(HitText(e), e.critical, n - 1, speed);
                else tv.ShowDamage(HitText(e), e.critical, speed, isLast ? BattleFx.Combo.finishNumberScale : 1f);
                tv.AddComboPush();
                PlayHitMotion(tv, e);
                yield return isLast ? BattleFx.ComboFinish(e, tv, speed) : BattleFx.ComboHit(speed);
            }
            run.readyAt = Time.time + BattleFx.ComboInterval(speed);
            run.next++;
        }

        private static void CountHit(ComboRun run, BattleEvent e)
        {
            if (e.type != BattleEventType.Hit || e.target == null) return;
            run.shown.TryGetValue(e.target, out int n);
            run.shown[e.target] = n + 1;
        }

        /// <summary>근접으로 이어 칠 자리: 다른 유닛이 이미 서 있으면 (공격하던 아군, 먼저 달려든 아군) 조금 뒤 위아래로 비켜 선다.</summary>
        private Vector3 FreeSpot(UnitSlotView av, UnitSlotView tv, Vector3[] taken, int count)
        {
            Vector3 spot = av.ComboSpot(tv);
            if (spot == av.transform.position) return spot;
            Vector3 back = av.faceLeft ? Vector3.right : Vector3.left;
            Vector3 dest = spot;
            for (int step = 1; step <= 6; step++)
            {
                bool used = false;
                foreach (var kv in views)
                    if (kv.Value != null && kv.Value != av && kv.Value.Unit == kv.Key && Near(kv.Value.transform.position, dest)) used = true;
                for (int j = 0; j < count && !used; j++) used = Near(taken[j], dest);
                if (!used) break;
                dest = spot + back * (0.35f * step) + Vector3.up * (step % 2 == 0 ? 0.45f : -0.45f);
            }
            return dest;
        }

        private static bool Near(Vector3 a, Vector3 b) => ((Vector2)(a - b)).sqrMagnitude < 0.16f;

        /// <summary>이어 치러 나갔던 유닛들이 한꺼번에 돌아온다.</summary>
        private IEnumerator ReturnMovers()
        {
            if (comboMovers.Count == 0) yield break;
            var going = new List<Coroutine>();
            foreach (var v in comboMovers) if (v != null) going.Add(host.StartCoroutine(v.ReturnHome(speed)));
            comboMovers.Clear();
            foreach (var g in going) yield return g;
        }

        /// <summary>콤보 도중의 일: 보여주기만 하고 기다리지 않는다 (박자를 끊지 않게).</summary>
        private void PlayQuick(BattleEvent e)
        {
            AppendLog(e.message);
            var av = ViewOf(e.actor);
            var tv = ViewOf(e.target);
            switch (e.type)
            {
                case BattleEventType.Hit:
                    if (tv == null) break;
                    tv.ShowDamage(HitText(e), e.critical, speed, e.payoff ? BattleFx.PayoffNumberScale : 1f);
                    PlayHitMotion(tv, e);
                    break;
                case BattleEventType.Miss:
                    BattleFx.MissFx();
                    if (tv == null) break;
                    tv.ShowFloat("빗나감", Color.white, speed);
                    tv.Dodge(speed);
                    break;
                case BattleEventType.Stagger:
                    ShowStagger(e, av);
                    break;
                case BattleEventType.Energy:
                    ShowEnergy(e, av);
                    break;
                case BattleEventType.Morale:
                    if (Morale != null) Morale.Set(e.morale, speed);
                    break;
                case BattleEventType.PassiveProc:
                    if (av != null) ShowProc(e, av);
                    break;
                case BattleEventType.Heal:
                    if (tv == null) break;
                    tv.ShowHeal("+" + e.damage, speed);
                    if (e.hpAfter >= 0) host.StartCoroutine(tv.PlayHeal(e.hpAfter, e.maxHpAfter, speed)); else tv.RefreshHp();
                    break;
                case BattleEventType.Info:
                    if (av != null && e.hpAfter >= 0) av.RefreshHp(e.hpAfter, e.maxHpAfter);
                    break;
                case BattleEventType.Death:
                    if (av != null) host.StartCoroutine(av.PlayDeath(speed));
                    break;
            }
        }

        // ── 보통 박자 (PlayEvent)와 콤보 (PlayQuick)가 함께 쓰는 것 ──

        private static string HitText(BattleEvent e)
        {
            string s = e.damage.ToString();
            if (e.critical) s += "!";
            if (e.weakness) s = "약점 " + s;
            if (e.guarded) s = "가드 " + s;
            return s;
        }

        private Coroutine PlayHitMotion(UnitSlotView tv, BattleEvent e) =>
            host.StartCoroutine(e.hpAfter >= 0 ? tv.PlayHit(speed, e.hpAfter, e.maxHpAfter) : tv.PlayHit(speed));

        private void ShowStagger(BattleEvent e, UnitSlotView av)
        {
            if (av == null) return;
            if (e.broken) BattleFx.BreakFx(av); // 버팀칸이 깨져 흩어짐 + 화면 흔들림 (연출 2단계)
            av.SetBreak(e.breakAfter, e.broken);
            if (e.broken) av.ShowFloat("무너짐!", new Color(1f, 0.45f, 0.2f), speed, true);
        }

        private void ShowEnergy(BattleEvent e, UnitSlotView av)
        {
            if (av == null) return;
            av.SetEnergy(e.energyAfter);
            if (!string.IsNullOrEmpty(e.label)) av.ShowFloat(e.label, av.energyColor, speed);
        }

        /// <summary>⑤ 디버프 · 패시브 이름: 누가 무엇을 했는지.</summary>
        private void ShowProc(BattleEvent e, UnitSlotView av)
        {
            bool debuff = IsDebuffLabel(e.label), stack = e.label == BattleSimulator.MobStackLabel;
            av.ShowFloat(string.IsNullOrEmpty(e.label) ? "패시브" : e.label, debuff ? debuffColor : passiveColor, speed, debuff || stack);
            if (debuff || stack || (e.label != null && (e.label.EndsWith("해제") || e.label == BattleSimulator.FollowerGuardName || e.label == BattleSimulator.RideGuardName))) av.RefreshStatus(); // 걸리는 · 풀리는 순간 상태 칸에도
        }

        /// <summary>디버프 · 상태 이름인가 (보라색으로 크게).</summary>
        private static bool IsDebuffLabel(string l) =>
            !string.IsNullOrEmpty(l) && (l.EndsWith("↓") || l == "기절!" || l == "도발" || l == "표식" || l == "연장" || l == "묶임!" || l == "묶임 연장" || l == BattleSimulator.MobTargetName
                || l == BattleSimulator.RopeNetName || l == BattleSimulator.RopeTautName || l == BattleSimulator.RopeDragName);

        // ─────────────────────────────────────────────────────
        // 보스 기믹의 박자 (GDD 17.2). 콤보와 달리 보스마다 따로: 기록의 BattleEvent.beat를 보고 고른다.
        // 빠르기 · 세기는 BattleFx.Mob (산적두목) · BattleFx.Rope (진응)에서 정한다.
        // ─────────────────────────────────────────────────────

        private readonly List<UnitSlotView> crew = new List<UnitSlotView>();   // 몰매: 표적을 둘러싼 부하들
        private readonly List<UnitSlotView> pulled = new List<UnitSlotView>(); // 그물줄: 말에 끌려간 아군들
        private int mobSwings;       // 이번 몰매에서 몇 번째 매인가
        private BattleEvent beatAct; // 지금 재생 중인 기믹 공격 (그 맞음도 같은 박자로)

        private bool InMob => crew.Count > 0;

        private void ClearBeats()
        {
            crew.Clear();
            pulled.Clear();
            mobSwings = 0;
            beatAct = null;
        }

        /// <summary>기믹 때문에 자리를 옮긴 유닛들이 한꺼번에 제자리로.</summary>
        private IEnumerator ReturnBeats()
        {
            if (crew.Count == 0 && pulled.Count == 0) { beatAct = null; yield break; }
            if (InMob) BattleFx.Release();
            var going = new List<Coroutine>();
            foreach (var v in crew) if (v != null) going.Add(host.StartCoroutine(v.ReturnHome(speed)));
            foreach (var v in pulled) if (v != null) going.Add(host.StartCoroutine(v.ReturnHome(speed)));
            ClearBeats();
            foreach (var g in going) yield return g;
        }

        private static WaitForSeconds BeatWait(float seconds, float speed) => new WaitForSeconds(BattleFx.ComboTime(seconds, speed));

        /// <summary>몰매 도중의 결과 (빗나감 · 버팀칸 · "몰매 +1" 등)는 박자를 끊지 않게 기다리지 않는다.</summary>
        private bool QuickInMob(BattleEvent e)
        {
            if (!InMob || beatAct == null || beatAct.beat != GimmickBeat.MobHit) return false;
            switch (e.type)
            {
                case BattleEventType.Miss:
                case BattleEventType.Stagger:
                case BattleEventType.Energy:
                case BattleEventType.Morale:
                case BattleEventType.Info:
                    return true;
                case BattleEventType.PassiveProc:
                    return !IsDebuffLabel(e.label);
                default:
                    return false;
            }
        }

        /// <summary>표적을 둘러싸는 자리: 앞 → 위 → 아래 → 그 바깥. 궁병은 한 걸음 뒤.</summary>
        private static Vector3 CrewSpot(UnitSlotView v, UnitSlotView target, int index)
        {
            Vector3 back = v.faceLeft ? Vector3.right : Vector3.left;
            int ring = (index + 1) / 2;
            float side = index == 0 ? 0f : index % 2 == 1 ? 1f : -1f;
            float gap = v.strikeGap + 0.3f * Mathf.Max(0, ring - 1);
            if (v.Unit != null && v.Unit.HasClass(ClassType.Archer)) gap += 0.7f;
            return target.transform.position + back * gap + Vector3.up * (side * (0.55f + 0.2f * ring));
        }

        /// <summary>몰매 시작: 부하들이 우르르 달려들어 둘러싼다.</summary>
        private IEnumerator PlayMobRush(BattleEvent e)
        {
            var tv = ViewOf(e.target);
            if (tv == null || e.beatUnits == null) yield break;
            var m = BattleFx.Mob;
            float secs = BattleFx.ComboTime(m.rushSeconds, speed);
            BattleFx.Lean(tv.transform.position, m.zoomStart, m.rushSeconds);
            var going = new List<Coroutine>();
            for (int i = 0; i < e.beatUnits.Count; i++)
            {
                var v = ViewOf(e.beatUnits[i]);
                if (v == null || crew.Contains(v)) continue;
                // 도발당한 부하는 처음부터 도발한 아군에게
                var aim = e.beatAims != null && i < e.beatAims.Count ? ViewOf(e.beatAims[i]) ?? tv : tv;
                going.Add(host.StartCoroutine(v.RushTo(CrewSpot(v, aim, crew.Count), secs * (1f + 0.25f * crew.Count)))); // 조금씩 늦게 닿는다
                crew.Add(v);
            }
            foreach (var g in going) yield return g;
        }

        private IEnumerator PlayBeatAct(BattleEvent e, UnitSlotView av, UnitSlotView tv, BattleEvent cover)
        {
            if (e.beat == GimmickBeat.MobHit && !crew.Contains(av)) crew.Add(av);
            if (e.beat == GimmickBeat.RopeDrag)
            {
                yield return ReturnMovers();
                yield return ReturnStriker();
            }
            else if (e.beat != GimmickBeat.MobBlow) yield return ClearWayFor(av);
            yield return ReturnCovers(cover != null ? ViewOf(cover.coverBy) : null);
            if (cover != null)
            {
                yield return StepInFront(cover);
                tv = ViewOf(cover.coverBy) ?? tv;
            }
            beatAct = e;
            switch (e.beat)
            {
                case GimmickBeat.MobHit: yield return PlayMobHit(av, tv); break;
                case GimmickBeat.MobBlow: yield return PlayMobBlow(e, av, tv); break;
                case GimmickBeat.RopeDrag: yield return PlayRopeDrag(e, av, tv); break;
            }
        }

        /// <summary>부하의 매: 뜸이 점점 짧아지고 화면이 조여든다.</summary>
        private IEnumerator PlayMobHit(UnitSlotView av, UnitSlotView tv)
        {
            var m = BattleFx.Mob;
            int k = mobSwings++;
            BattleFx.Lean(tv.transform.position, Mathf.Max(0.75f, m.zoomStart - m.zoomStep * (k + 1)), 0.15f);
            yield return BeatWait(Mathf.Max(m.minGap, m.firstGap * Mathf.Pow(m.gapShrink, k)), speed);
            // 도발당했거나 표적이 둘이면 때릴 아군이 바뀐다 → 그쪽으로
            yield return av.RushTo(CrewSpot(av, tv, crew.IndexOf(av)), BattleFx.ComboTime(m.rushSeconds * 0.5f, speed));
            yield return av.ComboStrike(tv, av.transform.position, speed);
        }

        /// <summary>두목의 한 방: 부하들이 물러서고 정적 → 뚜벅뚜벅 → 치켜들고 → 쾅. 맞힌 부하가 없으면 싱겁게 한 대.</summary>
        private IEnumerator PlayMobBlow(BattleEvent e, UnitSlotView av, UnitSlotView tv)
        {
            var m = BattleFx.Mob;
            Vector3 back = av.faceLeft ? Vector3.right : Vector3.left;
            foreach (var v in crew)
                if (v != null && v.IsAway && v.Unit != null && v.Unit.IsAlive)
                    host.StartCoroutine(v.PaceTo(v.transform.position + back * 0.7f + Vector3.up * (v.transform.position.y >= tv.transform.position.y ? 0.35f : -0.35f),
                        BattleFx.ComboTime(m.hushSeconds, speed)));
            BattleFx.Lean(tv.transform.position, m.zoomStart, 0.3f);
            if (e.beatCount <= 0) yield return av.Strike(tv, speed);
            else
            {
                yield return BeatWait(m.hushSeconds, speed);
                yield return av.PaceTo(av.ComboSpot(tv), BattleFx.ComboTime(m.walkSeconds, speed), m.walkSteps);
                BattleFx.Lean(tv.transform.position, Mathf.Max(0.72f, m.zoomStart - m.zoomStep * (e.beatCount + 2)), m.raiseSeconds);
                yield return av.HeavyStrike(BattleFx.ComboTime(m.raiseSeconds, speed), speed);
            }
            if (av.IsAway) awayView = av;
        }

        /// <summary>끌려가기: 줄이 팽팽한 채 버티다가 → 휙 끌려가 처박힌다. 뒤따르는 사람은 뜸 없이.</summary>
        private IEnumerator PlayRopeDrag(BattleEvent e, UnitSlotView av, UnitSlotView tv)
        {
            var r = BattleFx.Rope;
            float hold = BattleFx.ComboTime(e.beatIndex == 0 ? r.resistSeconds : r.resistNext, speed);
            BattleFx.Lean((av.transform.position + tv.transform.position) * 0.5f, 0.9f, 0.2f);
            if (Lines != null) host.StartCoroutine(Lines.PlayTaut(av, tv, hold + BattleFx.ComboTime(r.yankSeconds, speed)));
            host.StartCoroutine(tv.Tremble(hold, 0.07f));
            yield return new WaitForSeconds(hold);
            Vector3 front = av.faceLeft ? Vector3.left : Vector3.right;
            float lane = e.beatIndex == 0 ? 0f : (e.beatIndex % 2 == 1 ? 1f : -1f) * 0.45f * ((e.beatIndex + 1) / 2);
            if (!pulled.Contains(tv)) pulled.Add(tv);
            BattleFx.Lean(av.transform.position, 0.86f, r.yankSeconds);
            host.StartCoroutine(av.ComboStrike(tv, av.transform.position, speed));
            yield return tv.RushTo(av.transform.position + front * tv.strikeGap + Vector3.up * lane, BattleFx.ComboTime(r.yankSeconds, speed));
        }

        /// <summary>줄이 팽팽해지는 순간: 멈칫. 팽팽한 줄이 많을수록 오래, 가까이.</summary>
        private IEnumerator PlayRopeTaut(BattleEvent e, UnitSlotView av)
        {
            var r = BattleFx.Rope;
            float hold = BattleFx.ComboTime(r.tautSeconds + r.tautPerRope * e.beatCount, speed);
            BattleFx.Lean(av.transform.position, Mathf.Max(0.8f, r.tautZoom - r.tautZoomPerRope * (e.beatCount - 1)), 0.18f);
            if (Lines != null) host.StartCoroutine(Lines.PlayTaut(ViewOf(e.beatFrom), av, hold));
            host.StartCoroutine(av.Tremble(hold));
            ShowProc(e, av);
            yield return new WaitForSeconds(hold);
        }

        /// <summary>낙마: 줄이 하나씩 탁 · 탁 · 탁 → 정적 → 붕 떴다가 쿵.</summary>
        private IEnumerator PlayRopeFall(BattleEvent e, UnitSlotView av)
        {
            if (av == null || e.beatUnits == null || e.beatUnits.Count == 0) yield break;
            var r = BattleFx.Rope;
            float left = 0f;
            for (int k = 0; k < e.beatUnits.Count; k++) left += r.tugGap * Mathf.Pow(r.tugShrink, k);
            left += r.hangSeconds;
            for (int k = 0; k < e.beatUnits.Count; k++)
            {
                var v = ViewOf(e.beatUnits[k]);
                float gap = r.tugGap * Mathf.Pow(r.tugShrink, k);
                BattleFx.Lean(av.transform.position, Mathf.Max(0.78f, 0.92f - 0.04f * k), 0.12f);
                if (v != null)
                {
                    if (Lines != null) host.StartCoroutine(Lines.PlayTaut(av, v, BattleFx.ComboTime(left, speed))); // 당긴 줄은 떨어질 때까지 팽팽하게
                    v.Jerk(-0.25f, BattleFx.ComboTime(0.25f, speed));
                }
                av.Jerk(0.25f + 0.08f * k, BattleFx.ComboTime(gap * 0.8f, speed));
                yield return BattleFx.Impact(0.03f, r.tugShake * (1 + k), speed);
                yield return BeatWait(gap, speed);
                left -= gap;
            }
            float hang = BattleFx.ComboTime(r.hangSeconds, speed);
            host.StartCoroutine(av.Tremble(hang, 0.08f));
            yield return new WaitForSeconds(hang);
            yield return av.Topple(r.fallHeight, BattleFx.ComboTime(r.fallSeconds, speed));
            av.Flash();
            yield return BattleFx.Impact(r.fallStop, r.fallShake, speed);
            yield return BeatWait(r.afterSeconds, speed);
        }

        /// <summary>지금 재생 중인 기믹 공격이 맞은 것인가 (반격은 아님).</summary>
        private bool IsBeatHit(BattleEvent e) => beatAct != null && e.type == BattleEventType.Hit && e.actor == beatAct.actor && !e.IsLink;

        private IEnumerator PlayBeatHit(BattleEvent e)
        {
            var tv = ViewOf(e.target);
            if (tv == null) yield break;
            var act = beatAct;
            if (act.beat == GimmickBeat.MobHit)
            {
                tv.ShowComboNumber(HitText(e), e.critical, mobSwings - 1, speed);
                PlayHitMotion(tv, e);
                yield return BattleFx.Impact(BattleFx.Mob.hitStop, BattleFx.Mob.hitShake * (1f + 0.3f * (mobSwings - 1)), speed);
                yield break;
            }
            bool blow = act.beat == GimmickBeat.MobBlow;
            var m = BattleFx.Mob;
            var r = BattleFx.Rope;
            int n = act.beatCount;
            tv.ShowDamage(HitText(e), e.critical, speed, !blow ? r.crashNumber : n > 0 ? m.blowNumber + m.blowNumberPerHit * n : 1f);
            PlayHitMotion(tv, e);
            if (!blow) yield return BattleFx.Impact(r.crashStop, r.crashShake, speed);
            else if (n > 0) yield return BattleFx.Impact(m.blowStop + m.blowStopPerHit * n, m.blowShake + m.blowShakePerHit * n, speed);
            else yield return BattleFx.HitFx(e, tv, speed);
            yield return Wait(!blow && act.beatIndex < n - 1 ? 0.12f : 0.55f);
        }

        /// <param name="cover">공격(Act)을 다른 유닛이 대신 맞으면 그 기록</param>
        public IEnumerator PlayEvent(BattleEvent e, BattleEvent cover = null)
        {
            AppendLog(e.message);
            UnitSlotView av = e.actor != null && views.TryGetValue(e.actor, out var a) ? a : null;
            UnitSlotView tv = e.target != null && views.TryGetValue(e.target, out var t) ? t : null;

            switch (e.type)
            {
                case BattleEventType.RoundStart:
                    yield return ReturnAway();
                    SetRoundText?.Invoke($"{Sim.Round} 라운드");
                    yield return Wait(0.4f);
                    break;
                case BattleEventType.Stagger:
                    // ④ 버팀칸
                    ShowStagger(e, av);
                    yield return Wait(e.broken ? 0.8f : 0.4f);
                    break;
                case BattleEventType.Swap:
                    // 교대: 있던 유닛이 자기편 바깥으로 뛰어 나가고, 같은 칸에 새 유닛이 뛰어 들어온다
                    yield return ReturnAway();
                    if (av != null)
                    {
                        av.ShowFloat(e.label, passiveColor, speed, true);
                        yield return Wait(0.35f);
                        yield return av.LeapAway(speed);
                        views.Remove(e.actor);
                        av.Bind(e.target);
                        views[e.target] = av;
                        yield return av.LeapIn(speed);
                    }
                    yield return Wait(0.3f);
                    break;
                case BattleEventType.Energy:
                    ShowEnergy(e, av);
                    yield return Wait(string.IsNullOrEmpty(e.label) ? 0.15f : 0.3f);
                    break;
                case BattleEventType.Morale:
                    // ⑥ 사기 막대
                    if (Morale != null) Morale.Set(e.morale, speed);
                    yield return Wait(1.3f); // 사기 글자 · 막대가 다 바뀔 때까지 (12-18)
                    break;
                case BattleEventType.Act:
                    if (e.beat != GimmickBeat.None && av != null && tv != null) { yield return PlayBeatAct(e, av, tv, cover); break; }
                    beatAct = null;
                    // 다른 유닛이 나가 있으면 먼저 돌아오고, 이 유닛이 공격 (보병 점프 · 기병 돌진 · 궁병 화살)
                    yield return ClearWayFor(av);
                    yield return ReturnCovers(cover != null ? ViewOf(cover.coverBy) : null);
                    if (av != null)
                    {
                        BattleFx.BeginAct(av, tv); // 공격 시작과 함께 줌인 (12-18)
                        if (!string.IsNullOrEmpty(e.label))
                        {
                            // ① 기술 이름
                            av.ShowFloat(e.label, skillNameColor, speed, true);
                            yield return Wait(0.4f);
                        }
                        var struck = tv;
                        if (cover != null)
                        {
                            yield return StepInFront(cover);
                            struck = ViewOf(cover.coverBy) ?? tv;
                        }
                        yield return av.Strike(struck, speed);
                        if (av.IsAway) awayView = av;
                    }
                    break;
                case BattleEventType.Support:
                    // 공격하지 않는 기술: 기술 이름 → 제자리 동작 (회복 · 디버프 제거는 뒤에 따로)
                    yield return ReturnAway();
                    if (av != null)
                    {
                        av.ShowFloat(e.label, skillNameColor, speed, true);
                        yield return Wait(0.4f);
                        yield return av.PlayAttack(speed);
                    }
                    break;
                case BattleEventType.Skip:
                    if (av != null) av.ShowFloat("대기", Color.gray, speed);
                    yield return Wait(0.5f);
                    break;
                case BattleEventType.PassiveProc:
                    // 던진 것 (진응의 그물): 포물선이 날아가 사라진 뒤에 상태가 걸린다
                    if (e.thrownBy != null && Lines != null && av != null && ViewOf(e.thrownBy) != null)
                    {
                        yield return ReturnAway();
                        yield return Lines.PlayThrow(ViewOf(e.thrownBy), av, speed);
                    }
                    if (e.beat == GimmickBeat.RopeTaut && av != null) { yield return PlayRopeTaut(e, av); break; }
                    if (av != null) ShowProc(e, av);
                    yield return Wait(IsDebuffLabel(e.label) ? 0.65f : 0.55f);
                    break;
                case BattleEventType.Miss:
                    BattleFx.MissFx();
                    if (tv != null) tv.ShowFloat("빗나감", Color.white, speed);
                    yield return Wait(0.4f);
                    break;
                case BattleEventType.Hit:
                    if (IsBeatHit(e)) { yield return PlayBeatHit(e); break; }
                    // ② 맞는 순간 멈춤 · ③ 피해 숫자 + HP 잔상
                    if (tv != null)
                    {
                        tv.ShowDamage(HitText(e), e.critical, speed, e.payoff ? BattleFx.PayoffNumberScale : 1f);
                        var hit = PlayHitMotion(tv, e);
                        yield return BattleFx.HitFx(e, tv, speed);
                        yield return hit;
                    }
                    yield return Wait(0.55f);
                    break;
                case BattleEventType.Heal:
                    if (tv != null)
                    {
                        // 회복량은 피해 숫자와 같은 크기, HP 바는 회복될 자리까지 밝게 보인 뒤 차오른다 (12-24)
                        tv.ShowHeal("+" + e.damage, speed);
                        if (e.hpAfter >= 0) yield return tv.PlayHeal(e.hpAfter, e.maxHpAfter, speed); else tv.RefreshHp();
                    }
                    yield return Wait(0.45f);
                    break;
                case BattleEventType.Info:
                    if (av != null && e.hpAfter >= 0) av.RefreshHp(e.hpAfter, e.maxHpAfter);
                    break;
                case BattleEventType.Death:
                    if (av != null) yield return av.PlayDeath(speed);
                    break;
                case BattleEventType.Recruit:
                    // 회유 성공 · 부하 도망: 초록 글자 → 그 적이 사라진다 (쓰러짐이 아님)
                    if (av != null)
                    {
                        av.ShowFloat(string.IsNullOrEmpty(e.label) ? "회유 성공!" : e.label, new Color(0.45f, 1f, 0.55f), speed, true);
                        yield return Wait(0.7f);
                        yield return av.PlayDeath(speed);
                    }
                    break;
                case BattleEventType.Revive:
                    if (av != null) yield return av.PlayRevive(e.hpAfter, e.maxHpAfter, speed, e.label);
                    break;
                case BattleEventType.Gimmick:
                    // 보스 기믹 (GDD 14.5): 예고 = 컷인 (대사) → 표적 디버프 → 띠, 취소 = 띠가 깨지고 대사, 발동 = 띠가 빠지고 컷인
                    yield return ReturnAway();
                    if (e.beat == GimmickBeat.RopeFall) yield return PlayRopeFall(e, av);
                    switch (e.gimmickPhase)
                    {
                        case GimmickPhase.Warn:
                            if (GimmickCutIn != null) yield return GimmickCutIn(e);
                            if (av != null) av.ShowFloat(e.label + "!", new Color(1f, 0.35f, 0.45f), speed, true);
                            yield return Wait(0.6f);
                            break;
                        case GimmickPhase.Banner:
                            if (GimmickBanner != null) GimmickBanner.Show(e.label, e.hint);
                            yield return Wait(0.5f);
                            break;
                        case GimmickPhase.Cancel:
                            if (GimmickBanner != null) GimmickBanner.Break();
                            if (av != null) av.ShowFloat(string.IsNullOrEmpty(e.line) ? "취소!" : e.line, new Color(0.6f, 0.85f, 1f), speed, true);
                            yield return Wait(1.1f);
                            break;
                        case GimmickPhase.Call:
                            if (GimmickCutIn != null) yield return GimmickCutIn(e);
                            break;
                        case GimmickPhase.Fire:
                            if (GimmickBanner != null) GimmickBanner.Hide();
                            if (GimmickCutIn != null) yield return GimmickCutIn(e);
                            break;
                        default:
                            if (GimmickBanner != null) GimmickBanner.Hide();
                            break;
                    }
                    if (e.beat == GimmickBeat.MobRush) yield return PlayMobRush(e);
                    break;
                case BattleEventType.BattleEnd:
                    if (GimmickBanner != null) GimmickBanner.Hide();
                    yield return ReturnCovers();
                    yield return ReturnAway();
                    OnBattleEnd?.Invoke(e);
                    break;
            }
        }
    }
}
