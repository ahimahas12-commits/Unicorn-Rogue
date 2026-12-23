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
    ///   → ④ 버팀칸 → ⑤ 디버프 이름 → ⑥ 사기 막대 → ⑦ 반격 · 엄호 · 회복은 따로 한 박자씩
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
        public Func<BattleEvent, IEnumerator> CollapseCutIn;
        /// <summary>보스 기믹 컷인 (예고 · 발동): 보스 실루엣 + 기믹 이름 + 대사</summary>
        public Func<BattleEvent, IEnumerator> GimmickCutIn;
        /// <summary>보스 기믹 예고 띠 (오른쪽 위)</summary>
        public BossGimmickBanner GimmickBanner;
        public MoraleBar Morale;
        public TurnOrderBar TurnBar;
        public BattleCommandPanel Command;
        /// <summary>수동 모드에서 아군 명령 고르기 (컨트롤러가 명령 칸을 띄우고 기다림)</summary>
        public Func<BattleUnit, IEnumerator> Choose;
        /// <summary>회유 (PR 모드, GDD 19장): 리더가 달려가 대화 → 결과 재생까지 컨트롤러가 한다 (actor, target)</summary>
        public Func<BattleUnit, BattleUnit, IEnumerator> Persuade;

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
        public void ResetAway() => awayView = null;

        public IEnumerator ReturnAway()
        {
            if (awayView == null) yield break;
            var v = awayView;
            awayView = null;
            yield return v.ReturnHome(speed);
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
                if (BattleMode.Manual && Command != null && Choose != null && sim.NeedsManualChoice(actor))
                {
                    yield return ReturnAway();
                    yield return TurnBeat(actor);
                    yield return Choose(actor);
                    if (!Command.Cancelled) { skill = Command.ChosenSkill; target = Command.ChosenTarget; persuade = Command.ChosenPersuade; defend = Command.ChosenDefend; }
                }
                if (defend) yield return PlayEvents(sim.Defend());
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
                    yield return PlayEvents(sim.ActExtra(s2, t2));
                }
                if (TurnBar != null) TurnBar.SetOrder(sim.PredictOrder(), null);
            }
            if (!sim.IsOver)
                yield return PlayEvents(sim.EndRound());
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

        /// <summary>전투 기록 재생. 궁병이 여러 명을 한꺼번에 쏘는 공격은 화살이 동시에 날아가고 피해도 동시에.</summary>
        public IEnumerator PlayEvents(List<BattleEvent> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                int end = BattleEventGroups.VolleyEnd(list, i);
                if (end > i)
                {
                    yield return PlayVolley(list, i, end);
                    i = end - 1;
                    continue;
                }
                BattleFx.PrepareAct(list, i); // 모든 공격 줌 준비 (치명타 · 약점은 더 크게)
                yield return PlayEvent(list[i]);
            }
            // 행동 결과가 다 나온 뒤 원래 화면으로 천천히 + 상태 칸 갱신
            BattleFx.Release();
            RefreshAllStatus();
            if (TurnBar != null) TurnBar.SyncTags(); // 순서 바의 기절 · 지연 글자는 연출이 끝난 뒤에 (12-22)
        }

        /// <summary>모든 유닛의 상태 칸 (기절 · 도발 · 표식 · 능력↓)을 지금 값으로.</summary>
        public void RefreshAllStatus()
        {
            foreach (var kv in views) if (kv.Value != null && kv.Value.Unit == kv.Key) kv.Value.RefreshStatus();
        }

        private IEnumerator PlayVolley(List<BattleEvent> list, int start, int end)
        {
            var first = list[start];
            UnitSlotView av = first.actor != null && views.TryGetValue(first.actor, out var a) ? a : null;
            if (awayView != null && awayView != av) yield return ReturnAway();
            var targets = new List<UnitSlotView>();
            bool big = false;
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Hit && (e.critical || e.weakness)) big = true;
                if (e.type != BattleEventType.Act) continue;
                AppendLog(e.message);
                if (e.target != null && views.TryGetValue(e.target, out var tv)) targets.Add(tv);
            }
            // ① 기술 이름 (동시에 맞는 무리 가운데로 줌인)
            BattleFx.BeginGroup(av, targets, big);
            if (av != null && !string.IsNullOrEmpty(first.label))
            {
                av.ShowFloat(first.label, skillNameColor, speed, true);
                yield return Wait(0.4f);
            }
            if (av != null) yield return av.ShootVolley(targets, speed);
            // 맞음 · 빗나감은 동시에
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Hit || e.type == BattleEventType.Miss) host.StartCoroutine(PlayEvent(e));
            }
            yield return Wait(0.55f);
            // 나머지 (패시브 · 무너짐 · 쓰러짐 · 사기)는 차례대로
            for (int i = start; i < end; i++)
            {
                var e = list[i];
                if (e.type == BattleEventType.Act || e.type == BattleEventType.Hit || e.type == BattleEventType.Miss) continue;
                yield return PlayEvent(e);
            }
        }

        /// <summary>디버프 · 상태 이름인가 (보라색으로 크게).</summary>
        private static bool IsDebuffLabel(string l) =>
            !string.IsNullOrEmpty(l) && (l.EndsWith("↓") || l == "기절!" || l == "도발" || l == "표식" || l == "연장" || l == "묶임!" || l == "묶임 연장");

        public IEnumerator PlayEvent(BattleEvent e)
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
                    if (av != null)
                    {
                        if (e.broken) BattleFx.BreakFx(av); // 버팀칸이 깨져 흩어짐 + 화면 흔들림 (연출 2단계)
                        av.SetBreak(e.breakAfter, e.broken);
                        if (e.broken) av.ShowFloat("무너짐!", new Color(1f, 0.45f, 0.2f), speed, true);
                    }
                    yield return Wait(e.broken ? 0.8f : 0.4f);
                    break;
                case BattleEventType.Morale:
                    // ⑥ 사기 막대
                    if (Morale != null) Morale.Set(e.morale, e.collapse, speed);
                    yield return Wait(e.collapse ? 0.8f : 1.3f); // 사기 글자 · 막대가 다 바뀔 때까지 (12-18)
                    if (e.collapse && CollapseCutIn != null) yield return CollapseCutIn(e);
                    break;
                case BattleEventType.Act:
                    // 다른 유닛이 나가 있으면 먼저 돌아오고, 이 유닛이 공격 (보병 점프 · 기병 돌진 · 궁병 화살)
                    if (awayView != null && awayView != av) yield return ReturnAway();
                    if (av != null)
                    {
                        BattleFx.BeginAct(av, tv); // 공격 시작과 함께 줌인 (12-18)
                        if (e.isCounter) yield return Wait(0.25f); // ⑦ 후속 공격은 한 박자 쉬고
                        else if (!string.IsNullOrEmpty(e.label))
                        {
                            // ① 기술 이름
                            av.ShowFloat(e.label, skillNameColor, speed, true);
                            yield return Wait(0.4f);
                        }
                        yield return av.Strike(tv, speed);
                        if (av.IsAway) awayView = av;
                    }
                    break;
                case BattleEventType.Support:
                    // 공격하지 않는 기술: 기술 이름 → 제자리 동작 (회복 · 디버프 제거는 뒤에 따로)
                    if (awayView != null) yield return ReturnAway();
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
                    // ⑤ 디버프 · ⑦ 패시브 (반격 · 엄호 · 회복 등): 누가 무엇을 했는지 한 박자씩
                    if (av != null)
                    {
                        bool debuff = IsDebuffLabel(e.label);
                        av.ShowFloat(string.IsNullOrEmpty(e.label) ? "패시브" : e.label, debuff ? debuffColor : passiveColor, speed, debuff);
                        if (debuff || (e.label != null && e.label.EndsWith("해제"))) av.RefreshStatus(); // 걸리는 · 풀리는 순간 상태 칸에도
                    }
                    yield return Wait(IsDebuffLabel(e.label) ? 0.65f : 0.55f);
                    break;
                case BattleEventType.Miss:
                    BattleFx.MissFx();
                    if (tv != null) tv.ShowFloat("빗나감", Color.white, speed);
                    yield return Wait(0.4f);
                    break;
                case BattleEventType.Hit:
                    // ② 맞는 순간 멈춤 · ③ 피해 숫자 + HP 잔상
                    if (tv != null)
                    {
                        string s = e.damage.ToString();
                        if (e.critical) s += "!";
                        if (e.weakness) s = "약점 " + s;
                        if (e.guarded) s = "가드 " + s;
                        tv.ShowDamage(s, e.critical, speed);
                        var hit = host.StartCoroutine(e.hpAfter >= 0 ? tv.PlayHit(speed, e.hpAfter, e.maxHpAfter) : tv.PlayHit(speed));
                        yield return BattleFx.HitFx(e, tv, speed);
                        yield return hit;
                    }
                    yield return Wait(0.55f);
                    break;
                case BattleEventType.Heal:
                    if (tv != null)
                    {
                        tv.ShowFloat("+" + e.damage, new Color(0.4f, 1f, 0.5f), speed);
                        if (e.hpAfter >= 0) tv.RefreshHp(e.hpAfter, e.maxHpAfter); else tv.RefreshHp();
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
                    // 회유 성공: 초록 글자 → 그 적이 사라진다 (쓰러짐이 아니라 우리 편으로)
                    if (av != null)
                    {
                        av.ShowFloat(string.IsNullOrEmpty(e.label) ? "회유 성공!" : e.label, new Color(0.45f, 1f, 0.55f), speed, true);
                        yield return Wait(0.7f);
                        yield return av.PlayDeath(speed);
                    }
                    break;
                case BattleEventType.Revive:
                    if (av != null) yield return av.PlayRevive(e.hpAfter, e.maxHpAfter, speed);
                    break;
                case BattleEventType.Gimmick:
                    // 보스 기믹 (GDD 14.5): 예고 = 컷인 (대사) + 띠, 취소 = 띠가 깨지고 대사, 발동 = 띠가 빠지고 컷인
                    yield return ReturnAway();
                    switch (e.gimmickPhase)
                    {
                        case GimmickPhase.Warn:
                            if (GimmickCutIn != null) yield return GimmickCutIn(e);
                            if (GimmickBanner != null) GimmickBanner.Show(e.label, e.hint);
                            if (av != null) av.ShowFloat(e.label + "!", new Color(1f, 0.35f, 0.45f), speed, true);
                            yield return Wait(0.6f);
                            break;
                        case GimmickPhase.Cancel:
                            if (GimmickBanner != null) GimmickBanner.Break();
                            if (av != null) av.ShowFloat(string.IsNullOrEmpty(e.line) ? "취소!" : e.line, new Color(0.6f, 0.85f, 1f), speed, true);
                            yield return Wait(1.1f);
                            break;
                        case GimmickPhase.Fire:
                            if (GimmickBanner != null) GimmickBanner.Hide();
                            if (GimmickCutIn != null) yield return GimmickCutIn(e);
                            break;
                        default:
                            if (GimmickBanner != null) GimmickBanner.Hide();
                            break;
                    }
                    break;
                case BattleEventType.BattleEnd:
                    if (GimmickBanner != null) GimmickBanner.Hide();
                    yield return ReturnAway();
                    OnBattleEnd?.Invoke(e);
                    break;
            }
        }
    }
}
