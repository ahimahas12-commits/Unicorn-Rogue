using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 전투 테스트 씬. 인스펙터에서 양쪽 진형(전열 3칸 · 후열 3칸)에 유닛을 넣고 Play.
    /// 칸 순서: 0 = 위, 1 = 가운데, 2 = 아래.
    /// </summary>
    public class BattleTestController : MonoBehaviour
    {
        [Header("아군 진형 (0 위 · 1 가운데 · 2 아래)")]
        public UnitData[] allyFront = new UnitData[3];
        public UnitData[] allyBack  = new UnitData[3];

        [Header("적군 진형 (0 위 · 1 가운데 · 2 아래)")]
        public UnitData[] enemyFront = new UnitData[3];
        public UnitData[] enemyBack  = new UnitData[3];

        [Header("규칙")]
        [Tooltip("몇 라운드마다 피로가 한 단계 쌓이나")]
        public int fatigueInterval = 2;
        [Tooltip("피로 한 단계당 공격 +%, 방어 -%, 회복력 -%")]
        public int fatigueStepPercent = 20;
        [Tooltip("0이면 매번 무작위. 숫자를 넣으면 같은 결과가 반복된다.")]
        public int randomSeed;

        [Header("빌드 스크립트가 연결 — 인덱스: 전열 0~2, 후열 3~5")]
        public UnitSlotView[] allySlots  = new UnitSlotView[6];
        public UnitSlotView[] enemySlots = new UnitSlotView[6];
        public Text roundText;
        public Text resultText;
        public Text logText;
        public ScrollRect logScroll;
        public Text autoButtonLabel;
        public Text speedButtonLabel;
        public Button nextRoundButton;
        public Text modeButtonLabel;
        [Tooltip("화면 위쪽 공격 순서 바")]
        public TurnOrderBar turnOrderBar;
        [Tooltip("수동 모드 명령 칸 (전투 기록 자리)")]
        public BattleCommandPanel commandPanel;

        private BattleSimulator sim;
        private readonly Dictionary<BattleUnit, UnitSlotView> views = new Dictionary<BattleUnit, UnitSlotView>();
        private readonly List<string> logLines = new List<string>();
        private const int MaxLogLines = 80;

        private bool playing;
        private bool auto;
        private float speed = 1f;

        private void Start()
        {
            ResetBattle();
        }

        // ── 버튼 ──────────────────────────────────────────

        public void OnClickReset()
        {
            StopAllCoroutines();
            playing = false;
            if (commandPanel != null) commandPanel.ForceClear();
            if (logScroll != null) logScroll.gameObject.SetActive(true);
            ResetBattle();
        }

        public void OnClickNextRound()
        {
            if (playing || sim == null || sim.IsOver) return;
            StartCoroutine(PlayRound());
        }

        /// <summary>수동 ↔ 자동. 고르는 중에 자동으로 바꾸면 그 유닛부터 규칙대로 움직인다.</summary>
        public void OnClickMode()
        {
            BattleMode.Manual = !BattleMode.Manual;
            if (!BattleMode.Manual && commandPanel != null) commandPanel.Abort();
            UpdateLabels();
        }

        /// <summary>연속 진행: 켜면 라운드 사이에 멈추지 않는다 (수동 모드는 늘 이어서 진행).</summary>
        public void OnClickAuto()
        {
            auto = !auto;
            UpdateLabels();
            if (auto) OnClickNextRound();
        }

        public void OnClickSpeed()
        {
            speed = speed >= 2f ? 1f : 2f;
            UpdateLabels();
        }

        // ── 진행 ──────────────────────────────────────────

        private void ResetBattle()
        {
            int seed = randomSeed != 0 ? randomSeed : System.Environment.TickCount;
            sim = new BattleSimulator(seed) { fatigueInterval = fatigueInterval, fatigueStepPercent = fatigueStepPercent };
            views.Clear();
            logLines.Clear();
            awayView = null;

            Place(allyFront,  Team.Ally,  Row.Front, allySlots, 0);
            Place(allyBack,   Team.Ally,  Row.Back,  allySlots, 3);
            Place(enemyFront, Team.Enemy, Row.Front, enemySlots, 0);
            Place(enemyBack,  Team.Enemy, Row.Back,  enemySlots, 3);

            if (turnOrderBar != null) turnOrderBar.Clear();
            roundText.text = "준비 (전멸할 때까지)";
            resultText.text = "";
            AppendLog($"전투 준비 완료. 시드 {seed}");
            if (turnOrderBar != null) turnOrderBar.ShowRound(sim.PreviewOrder()); // 1라운드 순서 미리 보기
            UpdateLabels();
        }

        private void Place(UnitData[] setup, Team team, Row row, UnitSlotView[] slots, int offset)
        {
            for (int i = 0; i < 3; i++)
            {
                var view = slots[offset + i];
                var data = setup != null && i < setup.Length ? setup[i] : null;
                if (data == null)
                {
                    if (view != null) view.Bind(null);
                    continue;
                }
                sim.AddUnit(data, team, row, i);
                var unit = sim.units[sim.units.Count - 1];
                if (view != null)
                {
                    view.Bind(unit);
                    views[unit] = view;
                }
            }
        }

        private IEnumerator PlayRound()
        {
            playing = true;
            UpdateLabels();
            yield return PlayRoundSteps();
            yield return ReturnAway();
            playing = false;
            UpdateLabels();
            if (sim.IsOver && turnOrderBar != null) turnOrderBar.Clear();

            // 수동 모드는 라운드 사이에 멈추지 않는다 (아군 차례마다 멈춤). 자동 모드는 연속 진행이 켜져 있을 때만
            if ((auto || BattleMode.Manual) && !sim.IsOver)
            {
                yield return new WaitForSeconds((BattleMode.Manual ? 0.3f : 0.6f) / speed);
                if ((auto || BattleMode.Manual) && !playing) StartCoroutine(PlayRound());
            }
        }

        /// <summary>
        /// 한 라운드를 한 차례씩: 공격 순서 바를 갱신하고, 수동 모드의 아군 차례에는 플레이어가 고를 때까지 기다린다.
        /// (자동 모드 · 적은 규칙대로)
        /// </summary>
        private IEnumerator PlayRoundSteps()
        {
            foreach (var e in sim.StartRound()) yield return PlayEvent(e);
            if (turnOrderBar != null) turnOrderBar.ShowRound(sim.PredictOrder());
            while (!sim.IsOver)
            {
                var actor = sim.NextActor();
                if (actor == null) break;
                if (turnOrderBar != null) turnOrderBar.SetOrder(sim.PredictOrder(), actor);

                ActiveSkillData skill = null;
                BattleUnit target = null;
                if (BattleMode.Manual && commandPanel != null && sim.NeedsManualChoice(actor))
                {
                    yield return ReturnAway();
                    yield return ChooseCommand(actor);
                    if (!commandPanel.Cancelled) { skill = commandPanel.ChosenSkill; target = commandPanel.ChosenTarget; }
                }
                foreach (var e in sim.ActNext(skill, target)) yield return PlayEvent(e);

                // 내려찍기: 적을 쓰러뜨려 한 번 더 → 다시 고른다
                while (sim.PendingExtraActor != null && !sim.IsOver)
                {
                    var ex = sim.PendingExtraActor;
                    ActiveSkillData s2 = null;
                    BattleUnit t2 = null;
                    if (BattleMode.Manual && commandPanel != null && sim.NeedsManualChoice(ex))
                    {
                        yield return ReturnAway();
                        yield return ChooseCommand(ex);
                        if (!commandPanel.Cancelled) { s2 = commandPanel.ChosenSkill; t2 = commandPanel.ChosenTarget; }
                    }
                    foreach (var e in sim.ActExtra(s2, t2)) yield return PlayEvent(e);
                }
                if (turnOrderBar != null) turnOrderBar.SetOrder(sim.PredictOrder(), null);
            }
            if (!sim.IsOver)
                foreach (var e in sim.EndRound()) yield return PlayEvent(e);
        }

        /// <summary>명령 칸을 전투 기록 자리에 띄우고 고를 때까지 기다린다.</summary>
        private IEnumerator ChooseCommand(BattleUnit actor)
        {
            if (logScroll != null) logScroll.gameObject.SetActive(false);
            yield return commandPanel.Choose(sim, actor, views);
            if (logScroll != null) logScroll.gameObject.SetActive(true);
        }

        private IEnumerator PlayEvent(BattleEvent e)
        {
            if (!string.IsNullOrEmpty(e.message)) AppendLog(e.message);
            UnitSlotView av = e.actor != null && views.TryGetValue(e.actor, out var a) ? a : null;
            UnitSlotView tv = e.target != null && views.TryGetValue(e.target, out var t) ? t : null;

            switch (e.type)
            {
                case BattleEventType.RoundStart:
                    yield return ReturnAway();
                    roundText.text = sim.FatigueStage > 0
                        ? $"{sim.Round} 라운드  (피로 공격 +{sim.FatigueStage * sim.fatigueStepPercent}% / 방어 -{sim.FatigueStage * sim.fatigueStepPercent}%)"
                        : $"{sim.Round} 라운드";
                    yield return Wait(0.4f);
                    break;
                case BattleEventType.Act:
                    // 다른 유닛이 나가 있으면 먼저 돌아오고, 이 유닛이 공격 (보병 점프 · 기병 돌진 · 궁병 화살)
                    if (awayView != null && awayView != av) yield return ReturnAway();
                    if (av != null)
                    {
                        yield return av.Strike(tv, speed);
                        if (av.IsAway) awayView = av;
                    }
                    break;
                case BattleEventType.Skip:
                    if (av != null) av.ShowFloat("대기", Color.gray, speed);
                    yield return Wait(0.5f);
                    break;
                case BattleEventType.PassiveProc:
                    if (av != null) av.ShowFloat(PassiveName(e), new Color(1f, 0.85f, 0.2f), speed);
                    yield return Wait(0.35f);
                    break;
                case BattleEventType.Miss:
                    if (tv != null) tv.ShowFloat("빗나감", Color.white, speed);
                    yield return Wait(0.35f);
                    break;
                case BattleEventType.Hit:
                    if (tv != null)
                    {
                        string s = e.damage.ToString();
                        if (e.critical) s += "!";
                        if (e.guarded) s = "가드 " + s;
                        tv.ShowDamage(s, e.critical, speed);
                        if (e.hpAfter >= 0) yield return tv.PlayHit(speed, e.hpAfter, e.maxHpAfter);
                        else yield return tv.PlayHit(speed);
                    }
                    yield return Wait(0.3f);
                    break;
                case BattleEventType.Heal:
                    if (tv != null)
                    {
                        tv.ShowFloat("+" + e.damage, new Color(0.4f, 1f, 0.5f), speed);
                        if (e.hpAfter >= 0) tv.RefreshHp(e.hpAfter, e.maxHpAfter); else tv.RefreshHp();
                    }
                    yield return Wait(0.35f);
                    break;
                case BattleEventType.Info:
                    if (av != null && e.hpAfter >= 0) av.RefreshHp(e.hpAfter, e.maxHpAfter);
                    break;
                case BattleEventType.Death:
                    if (av != null) yield return av.PlayDeath(speed);
                    break;
                case BattleEventType.BattleEnd:
                    yield return ReturnAway();
                    resultText.text = e.message.TrimStart('■', ' ');
                    auto = false;
                    break;
            }
        }

        private static string PassiveName(BattleEvent e)
        {
            return !string.IsNullOrEmpty(e.label) ? e.label : "패시브";
        }

        private UnitSlotView awayView; // 근접 공격하러 나가 있는 유닛

        private IEnumerator ReturnAway()
        {
            if (awayView == null) yield break;
            var v = awayView;
            awayView = null;
            yield return v.ReturnHome(speed);
        }

        private WaitForSeconds Wait(float sec) => new WaitForSeconds(sec / speed);

        private void AppendLog(string line)
        {
            logLines.Add(line);
            if (logLines.Count > MaxLogLines) logLines.RemoveAt(0);
            var sb = new StringBuilder();
            foreach (var l in logLines) sb.AppendLine(l);
            logText.text = sb.ToString();
            if (logScroll != null)
            {
                // 글 길이에 맞춰 칸 크기를 바로 다시 계산한 뒤 맨 아래로 (안 하면 마지막 줄이 가려짐)
                Canvas.ForceUpdateCanvases();
                if (logScroll.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(logScroll.content);
                logScroll.verticalNormalizedPosition = 0f;
            }
        }

        private void UpdateLabels()
        {
            if (autoButtonLabel != null) autoButtonLabel.text = auto ? "연속 진행: 켜짐" : "연속 진행: 꺼짐";
            if (modeButtonLabel != null) modeButtonLabel.text = BattleMode.Label;
            if (speedButtonLabel != null) speedButtonLabel.text = $"배속 {speed:0}x";
            if (nextRoundButton != null) nextRoundButton.interactable = !playing && sim != null && !sim.IsOver;
        }
    }
}
