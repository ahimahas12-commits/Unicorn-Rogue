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
        public Text fxButtonLabel;
        [Tooltip("사기 붕괴 컷인 (연출 3단계)")]
        public CutInView cutIn;
        public Button nextRoundButton;
        public Text modeButtonLabel;
        [Tooltip("화면 위쪽 공격 순서 바")]
        public TurnOrderBar turnOrderBar;
        [Tooltip("화면 맨 위 사기 막대")]
        public MoraleBar moraleBar;
        [Tooltip("적의 다음 수 빨간 선 (Tab = 전부, 마우스 = 하나)")]
        public IntentLines intentLines;
        [Tooltip("보스 기믹 예고 띠 (오른쪽 위, GDD 14.5)")]
        public BossGimmickBanner gimmickBanner;
        [Tooltip("적 리더에게 보스 기믹이 있으면 켠다 (테스트)")]
        public bool testBossGimmick = true;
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
            if (BattleFx.Instance != null) BattleFx.Instance.ResetCamera();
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
            if (!(commandPanel != null && commandPanel.IsChoosing)) ShowCommandArea();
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

        /// <summary>사기 붕괴 컷인 (연출 3단계): 이긴 쪽 리더(없으면 아무나)의 실루엣 + "적군 사기 붕괴!".</summary>
        private IEnumerator CollapseCutIn(BattleEvent e)
        {
            if (cutIn == null || sim == null) yield break;
            Team winner = e.morale > 0 ? Team.Ally : Team.Enemy;
            BattleUnit face = sim.Leader(winner);
            if (face == null) foreach (var u in sim.units) if (u.team == winner && u.IsAlive) { face = u; break; }
            Sprite sp = face != null && face.data.idleFrames != null && face.data.idleFrames.Length > 0 ? face.data.idleFrames[0] : null;
            bool ally = winner == Team.Ally;
            yield return cutIn.Play(sp, ally, ally ? "적군 사기 붕괴!" : "아군 사기 붕괴!",
                ally ? "적 전원 버팀칸 −1" : "아군 전원 버팀칸 −1",
                ally ? new Color(0.45f, 0.7f, 1f) : new Color(1f, 0.4f, 0.35f), speed);
        }

        /// <summary>보스 기믹 컷인 (GDD 14.5): 예고 = 기믹 이름 + 예고 대사, 발동 = 기믹 이름 + 발동 대사.</summary>
        private IEnumerator GimmickCutIn(BattleEvent e)
        {
            if (cutIn == null || e.actor == null) yield break;
            var d = e.actor.data;
            Sprite sp = d.idleFrames != null && d.idleFrames.Length > 0 ? d.idleFrames[0] : null;
            string sub = string.IsNullOrEmpty(e.line) ? d.unitName : $"{d.unitName}: \"{e.line}\"";
            bool warn = e.gimmickPhase == GimmickPhase.Warn;
            yield return cutIn.Play(sp, false, warn ? $"{e.label} (예고)" : e.label + "!", sub,
                warn ? new Color(0.8f, 0.4f, 1f) : new Color(1f, 0.3f, 0.35f), speed);
        }

        /// <summary>연출: 보통 → 빠르게 → 끄기 (저장됨).</summary>
        public void OnClickFx()
        {
            BattleFx.Cycle();
            UpdateLabels();
        }

        // ── 진행 ──────────────────────────────────────────

        private void ResetBattle()
        {
            int seed = randomSeed != 0 ? randomSeed : System.Environment.TickCount;
            sim = new BattleSimulator(seed);
            if (moraleBar != null) moraleBar.SetInstant(0);
            if (intentLines != null) intentLines.Bind(sim, views);
            if (gimmickBanner != null) gimmickBanner.Hide(true);
            views.Clear();
            logLines.Clear();
            Player.ResetAway();
            Player.Sim = sim;

            Place(allyFront,  Team.Ally,  Row.Front, allySlots, 0);
            Place(allyBack,   Team.Ally,  Row.Back,  allySlots, 3);
            Place(enemyFront, Team.Enemy, Row.Front, enemySlots, 0);
            Place(enemyBack,  Team.Enemy, Row.Back,  enemySlots, 3);
            if (testBossGimmick) sim.EnableBossGimmick(sim.Leader(Team.Enemy), UnicornRogue.BossAwakening.TestAwakened);

            if (turnOrderBar != null) turnOrderBar.Clear();
            roundText.text = "준비 (전멸할 때까지)";
            resultText.text = "";
            AppendLog($"전투 준비 완료. 시드 {seed}");
            if (turnOrderBar != null) turnOrderBar.ShowRound(sim.PreviewOrder()); // 1라운드 순서 미리 보기
            UpdateLabels();
            ShowCommandArea();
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
            ShowCommandArea();
            yield return PlayRoundSteps();
            yield return ReturnAway();
            playing = false;
            UpdateLabels();
            if (sim.IsOver && turnOrderBar != null) turnOrderBar.Clear();
            if (sim.IsOver) ShowCommandArea(); // 끝나면 전투 기록으로

            // 수동 모드는 라운드 사이에 멈추지 않는다 (아군 차례마다 멈춤). 자동 모드는 연속 진행이 켜져 있을 때만
            if ((auto || BattleMode.Manual) && !sim.IsOver)
            {
                yield return new WaitForSeconds((BattleMode.Manual ? 0.3f : 0.6f) / speed);
                if ((auto || BattleMode.Manual) && !playing) StartCoroutine(PlayRound());
            }
        }

        /// <summary>명령 칸을 전투 기록 자리에 띄우고 고를 때까지 기다린다.</summary>
        private IEnumerator ChooseCommand(BattleUnit actor)
        {
            if (logScroll != null) logScroll.gameObject.SetActive(false);
            yield return commandPanel.Choose(sim, actor, views);
            if (!BattleMode.Manual) ShowCommandArea(); // 고르는 중에 자동으로 바꿨으면 전투 기록으로
        }

        private BattlePlayer player;

        private BattlePlayer Player
        {
            get
            {
                if (player != null) return player;
                player = new BattlePlayer(this, views)
                {
                    Speed = () => speed,
                    Log = AppendLog,
                    SetRoundText = t => roundText.text = t,
                    OnBattleEnd = e => { resultText.text = e.message.TrimStart('■', ' '); auto = false; },
                    CollapseCutIn = CollapseCutIn,
                    GimmickCutIn = GimmickCutIn,
                    GimmickBanner = gimmickBanner,
                    Morale = moraleBar,
                    TurnBar = turnOrderBar,
                    Command = commandPanel,
                    Choose = ChooseCommand,
                };
                return player;
            }
        }

        private IEnumerator PlayRoundSteps() { Player.Sim = sim; yield return Player.PlayRoundSteps(); }
        private IEnumerator ReturnAway() => Player.ReturnAway();

        /// <summary>수동 모드: 전투 기록 대신 명령 칸 (연출 중엔 어둡게). 자동 모드: 전투 기록.</summary>
        private void ShowCommandArea()
        {
            bool manual = BattleMode.Manual && commandPanel != null && sim != null && !sim.IsOver;
            if (logScroll != null) logScroll.gameObject.SetActive(!manual);
            if (commandPanel == null) return;
            commandPanel.SetLoot("<color=#aaaaaa>전투 테스트 — 전리품 없음</color>");
            if (manual) { if (!commandPanel.IsChoosing) commandPanel.ShowIdle(null); }
            else commandPanel.Hide();
        }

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
            if (fxButtonLabel != null) fxButtonLabel.text = BattleFx.Label;
            if (nextRoundButton != null) nextRoundButton.interactable = !playing && sim != null && !sim.IsOver;
        }
    }
}
