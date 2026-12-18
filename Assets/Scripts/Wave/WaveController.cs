using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnicornRogue.Battle;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 웨이브 화면. 메인 화면에서 편성한 부대(RunState)로 웨이브의 전투를 차례로 진행한다.
    ///   1) 아군이 왼쪽 밖에서 걸어 들어오고 배경이 흐른다 → 전투 자리에서 멈춤
    ///   2) 적군이 오른쪽 밖에서 걸어 들어옴 → 대화창 "적군이 나타났다" + [전투] [편성]
    ///   3) 전투 = 전멸할 때까지. 라운드 사이에 멈추고 [계속]으로 한 라운드씩, [자동]을 켜면 멈추지 않음
    ///      (정비 [편성]에서 Start = 정비 끝 → 전투 전 화면으로 돌아옴)
    ///   대화창: 클릭하면 문장이 바로 다 보이고, 다 보인 뒤 클릭하면 다음 (가만히 두면 잠시 뒤 자동으로 다음)
    ///   4) 이기면 다음 전투로 행군, 마지막까지 이기면 클리어. 전멸하면 패배. → [메인으로]
    ///      천하 지도에서 왔으면: 클리어 → 점령도 결과 + [지도로], 전멸 → 게임 오버 + [메인으로]
    /// HP는 전투가 끝나도 이어지고, 쓰러진 유닛은 웨이브 동안 나오지 못한다.
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 4. 전투 씬 만들기)가 만든다.
    /// </summary>
    public class WaveController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 진형 칸: 전열 0~2, 후열 3~5")]
        public UnitSlotView[] allySlots = new UnitSlotView[6];
        public UnitSlotView[] enemySlots = new UnitSlotView[6];
        public ScrollingBackground background;

        [Header("빌드 스크립트가 연결 — 화면")]
        public Text titleText;
        public Text roundText;
        public Text dialogText;
        public GameObject logRoot;
        public Text logText;
        public ScrollRect logScroll;
        public GameObject choiceButtons;
        public Button battleButton;
        public Button formationButton;
        public Button mainMenuButton;
        [Tooltip("천하 지도에서 왔을 때 웨이브 클리어 후 [지도로]")]
        public Button mapButton;
        [Tooltip("진군 / 퇴각 (천하 지도에서 왔고 전투를 1번 이상 이긴 뒤): 전투 사이에 [퇴각] [전리품]")]
        public Button retreatButton;
        public Button lootButton;
        public Outline retreatCursor;
        public Outline lootCursor;
        [Tooltip("웨이브 결과 화면 (천하 지도에서 왔을 때)")]
        public WaveResultPanel resultPanel;
        [Tooltip("전투 중 버튼 묶음 (자동 · 계속 · 배속)")]
        public GameObject battleButtons;
        public Button autoButton;
        public Text autoLabel;
        public Button continueButton;
        public Button speedButton;
        public Text speedLabel;
        [Tooltip("연출: 보통 / 빠르게 / 끄기 버튼 글자")]
        public Text fxLabel;
        [Tooltip("사기 붕괴 · 보스 각성 컷인 (연출 3단계)")]
        public CutInView cutIn;
        [Tooltip("보스 대사 때 대화창 위에 뜨는 보스 그림")]
        public SpeakerPortrait speakerPortrait;
        [Tooltip("대화창 오른쪽 아래 반짝이는 표시 (클릭하면 다음)")]
        public Text nextArrow;
        public FormationView formationView;
        [Tooltip("수동 / 자동 전환 버튼")]
        public Button modeButton;
        public Text modeLabel;
        [Tooltip("화면 위쪽 공격 순서 바")]
        public TurnOrderBar turnOrderBar;
        [Tooltip("화면 맨 위 사기 막대")]
        public MoraleBar moraleBar;
        [Tooltip("적의 다음 수 빨간 선 (Tab = 전부, 마우스 = 하나)")]
        public IntentLines intentLines;
        [Tooltip("수동 모드 명령 칸 (전투 기록 자리)")]
        public BattleCommandPanel commandPanel;
        [Tooltip("키보드 커서 (전투 · 편성 버튼의 얇은 테두리, 꺼둔 상태로 둔다)")]
        public Outline battleCursor;
        public Outline formationCursor;

        [Header("연출")]
        [Tooltip("화면 밖에서 걸어 들어오는 거리 (월드 단위)")]
        public float offscreenDistance = 13f;
        public float allyWalkSeconds = 2.4f;
        public float enemyWalkSeconds = 1.8f;
        [Tooltip("보스 부대는 이 배수만큼 천천히 걸어 들어온다")]
        public float bossWalkFactor = 2.2f;
        [Tooltip("보스 입장 발소리 간격 (초, 작은 화면 흔들림)")]
        public float bossStepInterval = 0.45f;
        [Tooltip("전투 사이 행군 시간")]
        public float marchSeconds = 1.8f;
        [Tooltip("대화창 글자가 찍히는 간격 (초)")]
        public float typeInterval = 0.03f;
        [Tooltip("문장이 다 나온 뒤 클릭하지 않아도 다음으로 넘어가는 시간 (초)")]
        public float autoNextSeconds = 2.5f;

        [Header("이 씬을 바로 Play 할 때만 쓰는 테스트 부대 (메인 화면에서 오면 무시)")]
        public WaveData testWave;
        [Tooltip("0~2 전열(위→아래), 3~5 후열, 6~9 대기")]
        public UnitData[] testSquad = new UnitData[SquadState.TotalSlots];
        [Range(1, 25)] public int testLevel = 1;

        private SquadState squad;
        private WaveData wave;
        private int battleIndex;
        private EnemyFormation currentEnemy;
        private BattleSimulator sim;
        private readonly Dictionary<BattleUnit, UnitSlotView> views = new Dictionary<BattleUnit, UnitSlotView>();
        private readonly List<string> logLines = new List<string>();
        private const int MaxLogLines = 60;
        private float speed = 1f;
        private bool autoRounds;
        private bool continueRequested;
        private bool dialogClicked;
        private bool battling;      // 전투 진행 중 (스페이스가 대화 넘기기 · 버튼으로 읽히지 않게)
        private int choiceCursor;   // 보이는 버튼 중 위에서 몇 번째 ([전리품] [퇴각] [전투] [편성])
        private bool retreatArmed;  // [퇴각]을 한 번 눌러 확인을 묻는 중
        private int choiceShownFrame = -1; // 버튼이 뜬 프레임 (편성 Confirm을 누른 엔터가 [전투]로 읽히지 않게)
        private System.Random rng;

        // ─────────────────────────────────────────────────────
        // 시작
        // ─────────────────────────────────────────────────────

        private void Start()
        {
            rng = new System.Random(System.Environment.TickCount);
            if (!RunState.IsActive) RunState.Begin(BuildTestSquad(), testWave);
            squad = RunState.Squad;
            wave = RunState.Wave;

            if (formationView != null) formationView.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.gameObject.SetActive(false);
            if (wave == null || wave.battles == null || wave.battles.Length == 0)
            {
                Debug.LogError("[Wave] 웨이브 데이터가 없습니다. Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기 → 4번 메뉴를 다시 실행하세요.");
                return;
            }
            if (background != null) background.SetSprite(wave.background);
            UpdateBattleLabels();
            ShowBattleButtons(false);
            if (nextArrow != null) nextArrow.gameObject.SetActive(false);
            StartCoroutine(Intro());
        }

        private SquadState BuildTestSquad()
        {
            var s = new SquadState();
            for (int i = 0; i < SquadState.TotalSlots && testSquad != null && i < testSquad.Length; i++)
                if (testSquad[i] != null) s.slots[i] = new SquadMember(testSquad[i], testLevel, 0);
            s.RollTraitsForRun(); // 바로 Play 할 때도 특성을 뽑는다
            return s;
        }

        private IEnumerator Intro()
        {
            ShowButtons(false, false);
            ShowLog(false);
            dialogText.text = "";
            PickEnemy();
            PrepareBattle();

            // 아군 입장 (배경이 흐른다)
            foreach (var v in enemySlots) v.PlaceAt(new Vector3(offscreenDistance, 0f, 0f));
            yield return WalkIn(allySlots, new Vector3(-offscreenDistance, 0f, 0f), allyWalkSeconds, true);

            if (!string.IsNullOrEmpty(wave.introText)) yield return Say(wave.introText, true);
            yield return EnemyAppears();
        }

        // ─────────────────────────────────────────────────────
        // 적 등장 · 선택
        // ─────────────────────────────────────────────────────

        private void PickEnemy()
        {
            var b = wave.battles[battleIndex];
            currentEnemy = b.Generate(rng); // 후보 부대 + 칸마다 무작위 병과
            titleText.text = $"{wave.waveName}  ·  전투 {battleIndex + 1} / {wave.battles.Length}" + (b.isBoss ? "  (보스)" : "");
            roundText.text = "";
        }

        private IEnumerator EnemyAppears()
        {
            foreach (var v in enemySlots) v.PlaceAt(new Vector3(offscreenDistance, 0f, 0f));
            var b = wave.battles[battleIndex];
            var boss = b.isBoss && sim != null ? sim.Leader(Team.Enemy) : null;
            Sprite bossSprite = boss != null && boss.data.idleFrames != null && boss.data.idleFrames.Length > 0 ? boss.data.idleFrames[0] : null;
            if (b.isBoss)
            {
                // 보스 등장 (연출 17장): 천천히 웅장하게 걸어 들어오고, 발소리에 맞춰 화면이 살짝 흔들린다
                float secs = enemyWalkSeconds * bossWalkFactor;
                StartCoroutine(BossFootsteps(secs));
                yield return WalkIn(enemySlots, new Vector3(offscreenDistance, 0f, 0f), secs, false);
                // 각성 보스: 컷인
                if (currentEnemy != null && currentEnemy.awakened && cutIn != null && boss != null)
                    yield return cutIn.Play(bossSprite, false, "각성!", boss.data.unitName + " 부대가 각성했다", new Color(1f, 0.8f, 0.25f), 1f);
            }
            else yield return WalkIn(enemySlots, new Vector3(offscreenDistance, 0f, 0f), enemyWalkSeconds, false);
            ShowPreviewOrder();

            string text = currentEnemy != null && !string.IsNullOrEmpty(currentEnemy.appearText) ? currentEnemy.appearText : "적군이 나타났다!";
            if (b.isBoss) text = "【보스】 " + text;
            if (b.isBoss && speakerPortrait != null && boss != null) speakerPortrait.Show(bossSprite, boss.data.unitName, true);
            yield return Say(text + "\n어떻게 할까?", false);
            ShowButtons(true, false);
        }

        private IEnumerator BossFootsteps(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                BattleFx.Footstep();
                yield return new WaitForSeconds(bossStepInterval);
                t += bossStepInterval;
            }
        }

        public void OnClickBattle()
        {
            if (speakerPortrait != null && !(sim == null || sim.IsOver || battling)) speakerPortrait.Hide();
            if (sim == null || sim.IsOver || battling) return;
            if (squad.AliveBattleCount == 0)
            {
                StartCoroutine(Say("출진 칸에 싸울 수 있는 유닛이 없다. 편성에서 대기 유닛을 출진시키자.", false));
                return;
            }
            retreatArmed = false;
            ShowButtons(false, false);
            StartCoroutine(RunBattle());
        }

        public void OnClickFormation()
        {
            if (speakerPortrait != null) speakerPortrait.Hide();
            if (formationView == null) return;
            retreatArmed = false;
            ShowButtons(false, false);
            // 정비 편성: Start 대신 Confirm (닫고 전투 전 화면으로 돌아와 [전투]를 다시 누른다)
            formationView.Open(squad, OnFormationBack, null, false, EnemySquad());
        }

        /// <summary>편성 화면의 [적군] 보기용: 지금 적 편성을 부대 모양으로 만든다.</summary>
        private SquadState EnemySquad()
        {
            var s = new SquadState();
            if (currentEnemy == null || currentEnemy.slots == null) return s;
            for (int i = 0; i < SquadState.BattleSlots && i < currentEnemy.slots.Length; i++)
            {
                var e = currentEnemy.slots[i];
                if (e == null || e.unit == null) continue;
                var m = new SquadMember(e.unit, 25, 0); // 적은 레벨과 상관없이 정해진 스킬을 쓴다 (보기용으로 전부 배운 상태)
                m.equippedActive = e.activeIndex;
                var on = e.PassiveIndexList();
                for (int k = 0; k < m.passiveOn.Length; k++) m.passiveOn[k] = System.Array.IndexOf(on, k) >= 0;
                s.slots[i] = m;
            }
            return s;
        }

        private void OnFormationBack()
        {
            PrepareBattle(); // 자리 · 스킬이 바뀌었을 수 있으니 다시 세운다
            ShowPreviewOrder(); // 바뀐 자리 · 패시브(속도)로 공격 순서도 다시
            ShowButtons(true, false);
        }

        /// <summary>전투 전: 1라운드 공격 순서를 위쪽 바에 미리 보여준다.</summary>
        private void ShowPreviewOrder()
        {
            if (turnOrderBar == null || sim == null) return;
            turnOrderBar.Clear();
            turnOrderBar.ShowRound(sim.PreviewOrder());
        }

        /// <summary>정비 중 Start = 정비 끝. 전투 전 화면으로 돌아가 [전투]를 다시 누른다.</summary>
        private void OnFormationStart()
        {
            formationView.Close();
            OnFormationBack();
        }

        public void OnClickMainMenu()
        {
            RunState.Clear();
            SceneManager.LoadScene(RunState.MainMenuSceneName);
        }

        /// <summary>웨이브 클리어 뒤 천하 지도로 (살아 있는 유닛은 HP 100%로 회복됨: CampaignProgress).</summary>
        public void OnClickMap()
        {
            RunState.SetWave(null);
            SceneManager.LoadScene(RunState.MapSceneName);
        }

        /// <summary>웨이브 결과 화면을 띄운다 (천하 지도에서 왔을 때). 없으면 예전처럼 대화창 + 버튼.</summary>
        private void ShowResult(WaveReport r, float[] hpBefore)
        {
            ShowButtons(false, false);
            if (resultPanel == null)
            {
                dialogText.text = string.Join("\n", r.lines);
                if (r.gameOver) ShowButtons(false, true);
                else ShowButtons(false, false, true);
                return;
            }
            resultPanel.Show(r, wave.waveName, wave.battles.Length, squad, hpBefore, OnClickMap, OnClickMainMenu);
        }

        /// <summary>
        /// [퇴각]: 처음 누르면 확인을 묻고, 한 번 더 누르면 지도로 퇴각 (모은 전리품은 가져감, 점령도 · 완료 보너스 없음, 턴 +1).
        /// </summary>
        public void OnClickRetreat()
        {
            if (!CanRetreat || battling) return;
            if (!retreatArmed)
            {
                retreatArmed = true;
                var c = RunState.Campaign;
                StartCoroutine(Say($"정말 퇴각할까? 모은 전리품 (군자금 {c.waveLootGold})은 가져가지만, 웨이브 완료 보너스와 점령도는 없다.\n[퇴각]을 한 번 더 누르면 퇴각한다.", false));
                return;
            }
            retreatArmed = false;
            if (speakerPortrait != null) speakerPortrait.Hide();
            StartCoroutine(Retreat());
        }

        private IEnumerator Retreat()
        {
            ShowButtons(false, false);
            if (turnOrderBar != null) turnOrderBar.Clear();
            yield return Say("부대를 물려 지도로 돌아간다.", true);
            var hp = WaveResultPanel.Snapshot(squad);
            ShowResult(RunState.Campaign.OnWaveRetreat(squad), hp);
        }

        /// <summary>[전리품]: 이번 웨이브에서 모은 전리품을 대화창에 보여준다.</summary>
        public void OnClickLoot()
        {
            if (!RunState.InCampaign || battling) return;
            retreatArmed = false;
            var c = RunState.Campaign;
            string text = c.waveBattlesWon == 0
                ? "아직 모은 전리품이 없다."
                : $"모은 전리품: 군자금 {c.waveLootGold} (전투 {c.waveBattlesWon}번 승리)\n끝까지 이기면 완료 보너스 {c.ClearGold}를 더 받는다. 퇴각해도 전리품은 가져간다.";
            StartCoroutine(Say(text, false));
        }

        /// <summary>퇴각할 수 있나: 천하 지도에서 왔고, 전투를 1번 이상 이겼고, 아직 남은 전투가 있다.</summary>
        private bool CanRetreat => RunState.InCampaign && battleIndex > 0 && battleIndex < wave.battles.Length;

        public void OnClickSpeed()
        {
            speed = speed >= 3f ? 1f : speed + 1f;
            UpdateBattleLabels();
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

        /// <summary>연출: 보통 → 빠르게 → 끄기 (저장됨).</summary>
        public void OnClickFx()
        {
            BattleFx.Cycle();
            UpdateBattleLabels();
        }

        /// <summary>수동 ↔ 자동. 고르는 중에 자동으로 바꾸면 그 유닛부터 규칙대로 움직인다.</summary>
        public void OnClickMode()
        {
            BattleMode.Manual = !BattleMode.Manual;
            if (!BattleMode.Manual && commandPanel != null) commandPanel.Abort();
            UpdateBattleLabels();
            if (battling && !(commandPanel != null && commandPanel.IsChoosing)) ShowCommandArea();
        }

        /// <summary>연속 진행 (자동 모드): 켜면 라운드 사이에 멈추지 않는다.</summary>
        public void OnClickAuto()
        {
            autoRounds = !autoRounds;
            if (autoRounds) continueRequested = true; // 멈춰 있던 라운드도 바로 이어서
            UpdateBattleLabels();
        }

        /// <summary>계속: 다음 라운드 한 번 진행.</summary>
        public void OnClickContinue()
        {
            continueRequested = true;
        }

        /// <summary>화면 아무 곳 클릭 (대화창 넘기기).</summary>
        public void OnClickDialog()
        {
            dialogClicked = true;
        }

        // ─────────────────────────────────────────────────────
        // 전투 준비 · 진행
        // ─────────────────────────────────────────────────────

        /// <summary>지금 부대와 지금 적 부대로 새 전투를 만들고 칸에 그린다.</summary>
        private void PrepareBattle()
        {
            int seed = rng.Next();
            sim = new BattleSimulator(seed);
            if (moraleBar != null) moraleBar.SetInstant(0);
            if (intentLines != null) intentLines.Bind(sim, views);
            views.Clear();
            Player.ResetAway();
            Player.Sim = sim;

            for (int i = 0; i < SquadState.BattleSlots; i++)
            {
                var m = squad.IsEmpty(i) ? null : squad.slots[i];
                BattleUnit u = null;
                if (m != null && m.CanFight)
                {
                    var act = m.EquippedActive != null ? m.EquippedActive : m.data.activeSkill;
                    u = sim.AddUnit(m.data, Team.Ally, i < 3 ? Row.Front : Row.Back, i % 3, act, m.OnPassives, m, m.hpRatio);
                }
                Bind(allySlots[i], u);
            }

            for (int i = 0; i < 6; i++)
            {
                var e = currentEnemy != null && currentEnemy.slots != null && i < currentEnemy.slots.Length ? currentEnemy.slots[i] : null;
                BattleUnit u = null;
                if (e != null && e.unit != null)
                {
                    var d = e.unit;
                    var act = Pick(d.learnableActives, e.activeIndex) ?? d.activeSkill;
                    var pas = new List<PassiveSkillData>();
                    foreach (int pi in e.PassiveIndexList()) { var p = Pick(d.learnablePassives, pi); if (p != null) pas.Add(p); }
                    u = sim.AddUnit(d, Team.Enemy, i < 3 ? Row.Front : Row.Back, i % 3, act, pas, null, 1f);
                    // 처음부터 분노 (하후돈 각성 청주병)
                    if (u != null && e.startRagePercent > 0) u.allyDeathAttackPercent = e.startRagePercent;
                    // 보스별 기술 제한 (비어 있으면 배울 수 있는 3개 모두)
                    if (u != null && e.activeIndices != null && e.activeIndices.Length > 0)
                    {
                        u.enemyActives = new List<ActiveSkillData>();
                        foreach (int ai in e.activeIndices) { var a = Pick(d.learnableActives, ai); if (a != null) u.enemyActives.Add(a); }
                    }
                }
                Bind(enemySlots[i], u);
            }
        }

        private static T Pick<T>(T[] list, int i) where T : class =>
            list != null && i >= 0 && i < list.Length ? list[i] : null;

        private void Bind(UnitSlotView view, BattleUnit u)
        {
            if (view == null) return;
            view.Bind(u);
            if (u != null) views[u] = view;
        }

        private IEnumerator RunBattle()
        {
            battling = true;
            ShowLog(true);
            ShowCommandArea();
            logLines.Clear();
            AppendLog(currentEnemy != null ? $"전투 시작 — {currentEnemy.name}" : "전투 시작");
            ShowBattleButtons(true);

            while (!sim.IsOver)
            {
                SetContinueReady(false);
                yield return PlayRoundSteps();
                yield return ReturnAway();
                if (sim.IsOver) break;

                // 수동 모드: 라운드 사이에 멈추지 않는다 (어차피 아군 차례마다 멈춤)
                if (BattleMode.Manual)
                {
                    yield return Wait(0.3f);
                    continue;
                }
                if (autoRounds)
                {
                    yield return new WaitForSeconds(0.5f / speed);
                    if (autoRounds) continue;
                }
                // 라운드 사이 멈춤: [계속]을 누르거나 [자동]을 켜면 다음 라운드
                continueRequested = false;
                SetContinueReady(true);
                while (!continueRequested && !autoRounds && !BattleMode.Manual) yield return null;
            }
            if (turnOrderBar != null) turnOrderBar.Clear();
            battling = false;
            if (commandPanel != null) commandPanel.Hide();
            SetContinueReady(false);
            ShowBattleButtons(false);
            WriteBackHp();

            // 이긴 뒤 다음 전투가 남아 있으면 리더 효과(후방 보급)를 마지막 라운드 끝에 적용하고 리더 위에 띄운다
            string afterEffects = "";
            if (sim.Result == BattleResult.AllyWin && squad.AliveCount > 0 && battleIndex + 1 < wave.battles.Length)
            {
                afterEffects = AfterBattleEffects();
                if (afterEffects.Length > 0)
                {
                    AppendLog(afterEffects.Trim());
                    var leader = sim.Leader(Team.Ally);
                    if (leader != null && views.TryGetValue(leader, out var lv))
                        lv.ShowFloat(leader.data.leaderEffect.effectName, new Color(1f, 0.85f, 0.2f), speed);
                    yield return new WaitForSeconds(0.8f / speed);
                }
            }
            yield return new WaitForSeconds(0.8f / speed);
            ShowLog(false);

            if (sim.Result != BattleResult.AllyWin || squad.AliveCount == 0)
            {
                roundText.text = "";
                if (RunState.InCampaign)
                {
                    // 전멸 = 지도로 퇴각 (모은 전리품을 잃고 리더 상처 +1, 3개면 게임 오버) → 결과 화면
                    yield return Say("부대가 전멸했다…\n지도로 퇴각한다.", true);
                    var hp = WaveResultPanel.Snapshot(squad);
                    ShowResult(RunState.Campaign.OnWaveLost(squad), hp);
                }
                else
                {
                    yield return Say("부대가 전멸했다…\n이번 출정은 여기까지다.", false);
                    ShowButtons(false, true);
                }
                yield break;
            }

            // 전리품 (천하 지도에서 왔을 때): 전투마다 모으고, 웨이브가 끝날 때 손에 들어온다
            string lootText = "";
            if (RunState.InCampaign)
            {
                var camp = RunState.Campaign;
                int g = camp.AddBattleLoot();
                // 경험치: 웨이브 동안 모아 두고 결과 화면에서 한꺼번에 반영 (레벨업도 그때)
                var fought = new HashSet<SquadMember>();
                foreach (var u in sim.units) if (u.team == Team.Ally && u.member != null) fought.Add(u.member);
                int e = camp.BattleExp(wave.battles[battleIndex].isBoss);
                CampaignProgress.GiveExp(squad, e, fought);
                if (battleIndex + 1 >= wave.battles.Length) CampaignProgress.GiveExp(squad, camp.WaveClearExp, fought); // 완료 보너스
                lootText = $"\n전리품: 군자금 +{g} (모은 전리품 {camp.waveLootGold}) · 경험치 +{e}";
            }

            battleIndex++;
            if (battleIndex >= wave.battles.Length)
            {
                string clear = string.IsNullOrEmpty(wave.clearText) ? "웨이브를 돌파했다!" : wave.clearText;
                if (RunState.InCampaign)
                {
                    yield return Say(clear, true);
                    // 전리품 + 완료 보너스 · 점령도 · 회복소 · 리더 상처 반영 → 결과 화면
                    var hp = WaveResultPanel.Snapshot(squad);
                    ShowResult(RunState.Campaign.OnWaveWon(squad), hp);
                }
                else
                {
                    yield return Say(clear, false);
                    ShowButtons(false, true);
                }
                yield break;
            }

            string afterText = "승리했다!" + lootText + afterEffects;
            yield return Say(afterText, true);

            // 진군 / 퇴각 (천하 지도에서 왔을 때): 다음 적을 보고 [전투] 또는 [퇴각]을 고른다
            yield return MarchToNext();
        }

        /// <summary>다음 전투로 행군해서 새 적이 나타난다.</summary>
        private IEnumerator MarchToNext()
        {
            foreach (var v in enemySlots) v.Bind(null);
            PickEnemy();
            PrepareBattle(); // 쓰러진 아군은 빠지고, 새 적은 화면 밖에서 대기
            foreach (var v in enemySlots) v.PlaceAt(new Vector3(offscreenDistance, 0f, 0f));
            dialogText.text = "다음 전장으로 이동한다…";
            yield return March(marchSeconds);
            yield return EnemyAppears();
        }

        /// <summary>전투 결과 HP를 부대에 돌려준다 (다음 전투로 이어짐).</summary>
        private void WriteBackHp()
        {
            foreach (var u in sim.units)
                if (u.member != null) u.member.hpRatio = u.IsAlive ? Mathf.Clamp01(u.HpRatio) : 0f;
        }

        /// <summary>전투가 끝난 뒤 리더 효과 (미축: 대기 유닛 회복). 대화창에 붙일 글.</summary>
        private string AfterBattleEffects()
        {
            int ls = squad.LeaderSlot;
            if (ls < 0 || ls >= SquadState.BattleSlots || squad.slots[ls].IsDead) return "";
            var e = squad.slots[ls].data.leaderEffect;
            if (e == null || e.type != LeaderEffectType.ReserveHealAfterBattle) return "";

            int healed = 0;
            for (int i = SquadState.BattleSlots; i < SquadState.TotalSlots; i++)
            {
                var m = squad.IsEmpty(i) ? null : squad.slots[i];
                if (m == null || !m.CanFight || m.hpRatio >= 1f) continue;
                m.hpRatio = Mathf.Min(1f, m.hpRatio + e.percent / 100f);
                healed++;
            }
            return healed > 0 ? $"\n[{e.effectName}] 대기 중인 유닛 {healed}명의 HP가 {e.percent}% 회복됐다." : "";
        }

        // ─────────────────────────────────────────────────────
        // 연출
        // ─────────────────────────────────────────────────────

        /// <summary>칸들의 유닛이 offset 만큼 떨어진 곳에서 걸어 들어온다. scroll = 그동안 배경도 흐름.</summary>
        private IEnumerator WalkIn(UnitSlotView[] slots, Vector3 offset, float seconds, bool scroll)
        {
            if (scroll && background != null) background.scrolling = true;
            foreach (var v in slots)
                if (v != null && v.Unit != null) StartCoroutine(v.WalkIn(offset, seconds));
            yield return new WaitForSeconds(seconds);
            if (scroll && background != null) background.scrolling = false;
        }

        /// <summary>제자리 걸음 + 배경 흐름 = 행군.</summary>
        private IEnumerator March(float seconds)
        {
            foreach (var v in allySlots) if (v != null && v.Unit != null) v.SetWalking(true);
            if (background != null) background.scrolling = true;
            yield return new WaitForSeconds(seconds);
            if (background != null) background.scrolling = false;
            foreach (var v in allySlots) if (v != null && v.Unit != null) v.SetWalking(false);
        }

        /// <summary>
        /// 대화창에 한 글자씩. 찍는 중에 클릭하면 문장이 한 번에 다 보인다.
        /// waitNext = 다 보인 뒤 ▼ 표시를 반짝이며 기다린다: 클릭하면 바로, 가만히 두면 autoNextSeconds 뒤 다음으로.
        /// false면 (버튼을 기다리는 문장) 다 보이면 바로 끝난다.
        /// </summary>
        private IEnumerator Say(string text, bool waitNext)
        {
            ShowLog(false);
            SetArrow(false);
            dialogText.text = "";
            dialogClicked = false;

            float timer = 0f;
            int shown = 0;
            while (shown < text.Length)
            {
                if (dialogClicked) { shown = text.Length; break; }
                timer += Time.deltaTime;
                while (timer >= typeInterval && shown < text.Length)
                {
                    timer -= typeInterval;
                    shown++;
                    while (shown < text.Length && char.IsWhiteSpace(text[shown - 1])) shown++; // 공백은 기다리지 않음
                }
                dialogText.text = text.Substring(0, shown);
                yield return null;
            }
            dialogText.text = text;
            if (!waitNext) yield break;

            yield return null; // 문장을 다 보이게 한 그 클릭이 '다음'까지 넘기지 않도록
            dialogClicked = false;
            SetArrow(true);
            float wait = 0f;
            while (!dialogClicked && wait < autoNextSeconds)
            {
                wait += Time.deltaTime;
                yield return null;
            }
            SetArrow(false);
            dialogClicked = false;
        }

        private void SetArrow(bool on)
        {
            if (nextArrow != null) nextArrow.gameObject.SetActive(on);
        }

        private void Update()
        {
            // ▼ 반짝반짝
            if (nextArrow != null && nextArrow.gameObject.activeSelf)
            {
                var c = nextArrow.color;
                c.a = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(Time.time * 8f));
                nextArrow.color = c;
            }
            HandleKeyboard();
        }

        /// <summary>
        /// 키보드: 대화창 = 스페이스 · 엔터로 넘기기. [전투] [편성] = ↑↓로 고르고 스페이스 · 엔터.
        /// (전투 중 수동 모드 조작은 BattleCommandPanel이 한다)
        /// </summary>
        private void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null || battling) return;
            if (formationView != null && formationView.gameObject.activeSelf) return;
            if (resultPanel != null && resultPanel.gameObject.activeSelf) return; // 결과 화면은 키보드 커서가 맡는다

            bool confirm = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            bool choosing = choiceButtons != null && choiceButtons.activeSelf;
            if (choosing)
            {
                // 스페이스 · 엔터가 마지막에 클릭한 버튼을 다시 누르지 않게
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                    EventSystem.current.SetSelectedGameObject(null);
                var list = ChoiceList();
                if (kb.upArrowKey.wasPressedThisFrame) { choiceCursor = (choiceCursor + list.Count - 1) % list.Count; UpdateChoiceCursor(); }
                if (kb.downArrowKey.wasPressedThisFrame) { choiceCursor = (choiceCursor + 1) % list.Count; UpdateChoiceCursor(); }
                if (confirm && Time.frameCount > choiceShownFrame)
                {
                    var b = list[Mathf.Clamp(choiceCursor, 0, list.Count - 1)];
                    if (b == battleButton) OnClickBattle();
                    else if (b == formationButton) OnClickFormation();
                    else if (b == retreatButton) OnClickRetreat();
                    else if (b == lootButton) OnClickLoot();
                }
                return;
            }
            if (confirm) dialogClicked = true;
        }

        /// <summary>지금 보이는 선택 버튼 (위에서 아래 순서).</summary>
        private List<Button> ChoiceList()
        {
            var list = new List<Button>();
            if (lootButton != null && lootButton.gameObject.activeSelf) list.Add(lootButton);
            if (retreatButton != null && retreatButton.gameObject.activeSelf) list.Add(retreatButton);
            list.Add(battleButton);
            list.Add(formationButton);
            return list;
        }

        private void UpdateChoiceCursor()
        {
            var list = ChoiceList();
            var on = list[Mathf.Clamp(choiceCursor, 0, list.Count - 1)];
            if (battleCursor != null) battleCursor.enabled = on == battleButton;
            if (formationCursor != null) formationCursor.enabled = on == formationButton;
            if (retreatCursor != null) retreatCursor.enabled = on == retreatButton;
            if (lootCursor != null) lootCursor.enabled = on == lootButton;
        }

        private void ShowButtons(bool choice, bool mainMenu, bool map = false)
        {
            if (choiceButtons != null) choiceButtons.SetActive(choice);
            // [퇴각] [전리품]: 전투 사이 (천하 지도에서 왔고 1번 이상 이긴 뒤)
            if (retreatButton != null) retreatButton.gameObject.SetActive(choice && CanRetreat);
            if (lootButton != null) lootButton.gameObject.SetActive(choice && CanRetreat);
            if (choice) { choiceCursor = ChoiceList().IndexOf(battleButton); UpdateChoiceCursor(); choiceShownFrame = Time.frameCount; }
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(mainMenu);
            if (mapButton != null) mapButton.gameObject.SetActive(map);
        }

        private void ShowBattleButtons(bool on)
        {
            if (battleButtons != null) battleButtons.SetActive(on);
        }

        private void SetContinueReady(bool ready)
        {
            if (continueButton != null) continueButton.interactable = ready;
        }

        private void ShowLog(bool on)
        {
            if (logRoot != null) logRoot.SetActive(on);
            if (dialogText != null) dialogText.gameObject.SetActive(!on);
            if (on) SetArrow(false);
        }

        private void UpdateBattleLabels()
        {
            if (speedLabel != null) speedLabel.text = $"배속 {speed:0}x";
            if (fxLabel != null) fxLabel.text = BattleFx.Label;
            if (autoLabel != null) autoLabel.text = autoRounds ? "연속 진행: 켜짐" : "연속 진행: 꺼짐";
            if (modeLabel != null) modeLabel.text = BattleMode.Label;
            // 연속 진행 · 계속은 자동 모드에서만
            if (autoButton != null) autoButton.gameObject.SetActive(!BattleMode.Manual);
            if (continueButton != null) continueButton.gameObject.SetActive(!BattleMode.Manual);
        }

        /// <summary>명령 칸 (전투 기록 자리)에서 고를 때까지 기다린다. 고른 뒤에는 연출이 끝날 때까지 어둡게 잠긴다.</summary>
        private IEnumerator ChooseCommand(BattleUnit actor)
        {
            if (logRoot != null) logRoot.SetActive(false);
            yield return commandPanel.Choose(sim, actor, views);
            if (!BattleMode.Manual) ShowCommandArea(); // 고르는 중에 자동으로 바꿨으면 전투 기록으로
        }

        /// <summary>수동 모드 전투 중에는 전투 기록 대신 명령 칸 (연출 중엔 어둡게), 자동 모드는 전투 기록.</summary>
        private void ShowCommandArea()
        {
            bool manual = battling && BattleMode.Manual && commandPanel != null;
            if (logRoot != null) logRoot.SetActive(battling && !manual);
            if (commandPanel == null) return;
            commandPanel.SetLoot(LootText());
            if (manual) { if (!commandPanel.IsChoosing) commandPanel.ShowIdle(null); }
            else commandPanel.Hide();
        }

        /// <summary>명령 칸 오른쪽 전리품 칸 글: 이번 웨이브에서 모은 것 + 끝까지 이기면 받을 보너스.</summary>
        private string LootText()
        {
            if (!RunState.InCampaign) return "<color=#aaaaaa>천하 지도에서 출진하면 전투마다 전리품이 쌓인다.</color>";
            var c = RunState.Campaign;
            return $"군자금 {c.waveLootGold}  <color=#aaaaaa>(전투 {c.waveBattlesWon} / {wave.battles.Length} 승리)</color>\n"
                + $"이 전투를 이기면 +{c.BattleGold}, 끝까지 이기면 완료 보너스 +{c.ClearGold}\n"
                + "<color=#888888>아이템은 나중에 이 칸에 들어온다.</color>";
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
                    OnBattleEnd = e => roundText.text = e.message.TrimStart('■', ' '),
                    CollapseCutIn = CollapseCutIn,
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
    }
}
