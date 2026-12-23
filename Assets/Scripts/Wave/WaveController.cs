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
        [Tooltip("PR 모드: 전투 사이 [가방] (아이템 쓰기, GDD 20장)")]
        public Button bagButton;
        public Outline bagCursor;
        [Tooltip("PR 모드: 전투 뒤 보상 고르기 창")]
        public RewardPickPanel rewardPanel;
        [Tooltip("PR 모드: 가방 창")]
        public BagPanel bagPanel;
        [Tooltip("PR 모드: 회유 대화 창 (GDD 19장)")]
        public PersuadeTalkPanel talkPanel;
        [Tooltip("회유 대화 데이터 (1번 메뉴가 만들고 4번 메뉴가 연결)")]
        public PersuadeTalkData persuadeTalk;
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
        [Tooltip("전투 중 [편성 보기]: 수동 모드에서 아군 기술을 고르는 동안만 누를 수 있다 (12-22, 키 F)")]
        public Button battleFormationButton;
        [Tooltip("화면 위쪽 공격 순서 바")]
        public TurnOrderBar turnOrderBar;
        [Tooltip("화면 맨 위 사기 막대")]
        public MoraleBar moraleBar;
        [Tooltip("적의 다음 수 빨간 선 (Tab = 전부, 마우스 = 하나)")]
        public IntentLines intentLines;
        [Tooltip("보스 기믹 예고 띠 (오른쪽 위, GDD 14.5)")]
        public BossGimmickBanner gimmickBanner;
        [Tooltip("수동 모드 명령 칸 (전투 기록 자리)")]
        public BattleCommandPanel commandPanel;
        [Tooltip("PR 모드: 회유했는데 대기 칸이 꽉 찼을 때 교체할 유닛 고르기 창 (12-23)")]
        public ReserveSwapPanel swapPanel;
        [Tooltip("PR 모드: Lv20이 된 유닛의 포인트 3개 나누기 창 (12-23)")]
        public MaxPointPanel maxPointPanel;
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
        [Tooltip("(12-20부터 안 씀: 대사는 클릭 · 스페이스 · 엔터로만 넘어간다)")]
        public float autoNextSeconds = 2.5f;

        [Header("이 씬을 바로 Play 할 때만 쓰는 테스트 부대 (메인 화면에서 오면 무시)")]
        public WaveData testWave;
        [Tooltip("0~2 전열(위→아래), 3~5 후열, 6~9 대기")]
        public UnitData[] testSquad = new UnitData[SquadState.TotalSlots];
        [Range(1, SquadMember.MaxLevel)] public int testLevel = 1;

        private SquadState squad;
        private WaveData wave;
        private int battleIndex;
        private EnemyFormation currentEnemy;
        /// <summary>지금 적 칸마다 레벨 (적이 나올 때 한 번 정한다, 편성 뒤 다시 세워도 그대로)</summary>
        private readonly int[] enemyLevels = new int[6];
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
            if (swapPanel != null) swapPanel.gameObject.SetActive(false);
            if (maxPointPanel != null) maxPointPanel.gameObject.SetActive(false);
            if (rewardPanel != null) rewardPanel.gameObject.SetActive(false);
            if (bagPanel != null) bagPanel.gameObject.SetActive(false);
            if (talkPanel != null) talkPanel.gameObject.SetActive(false);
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
            Persuasion.BossBattle = b.isBoss; // 보스전 회유 불가 (12-22)
            if (RunState.InPr)
            {
                var pr = RunState.Pr;
                currentEnemy = b.Generate(rng); // 보스 각성은 테스트 스위치만 (유비 편은 각성 없음, 12-23)
                RollEnemyLevels(EnemyLevels.PrExpected(pr.GlobalBattleNumber(battleIndex)), b.isBoss);
                bossStep = b.isBoss ? BossGrowth.Step(EnemyBoss()) : 0;
                titleText.text = $"{pr.SegmentName}  ·  전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}" + (b.isBoss ? $"  ({BossGrowth.Title(bossStep)})" : "");
                roundText.text = "";
                return;
            }
            currentEnemy = b.Generate(rng); // 후보 부대 + 칸마다 무작위 병과
            RollEnemyLevels(RunState.InCampaign ? EnemyLevels.CampaignExpected(RunState.Campaign) : EnemyLevels.SquadAverage(squad), b.isBoss);
            titleText.text = $"{wave.waveName}  ·  전투 {battleIndex + 1} / {wave.battles.Length}" + (b.isBoss ? "  (보스)" : "");
            roundText.text = "";
        }

        /// <summary>PR 보스전: 이 보스가 이긴 횟수로 강해진 단계 (BossGrowth). 이 단계로 기술과 보상을 정한다.</summary>
        private int bossStep;

        /// <summary>지금 적 편성의 보스 (이긴 횟수로 강해지는 장수). 없으면 null.</summary>
        private UnitData EnemyBoss()
        {
            if (currentEnemy == null || currentEnemy.slots == null) return null;
            foreach (var e in currentEnemy.slots) if (e != null && BossGrowth.Has(e.unit)) return e.unit;
            return null;
        }

        /// <summary>적 칸마다 레벨을 정한다: 아군 예상 레벨 언저리 ~ 살짝 위 (EnemyLevels, 12-20).</summary>
        private void RollEnemyLevels(int expected, bool bossBattle)
        {
            for (int i = 0; i < enemyLevels.Length; i++)
            {
                var e = currentEnemy != null && currentEnemy.slots != null && i < currentEnemy.slots.Length ? currentEnemy.slots[i] : null;
                enemyLevels[i] = e != null && e.unit != null ? EnemyLevels.Roll(expected, bossBattle, e.elite, rng) : 1;
            }
        }

        /// <summary>
        /// 적 하나가 이번 전투에서 쓰는 기술 (번호 = 유닛의 배울 수 있는 기술 칸 0~2).
        ///   보스별 제한 (activeIndices)이 있으면 그것만. 고정 편성 (보스전)은 데이터 그대로 = 액티브 3개 모두 · 정한 패시브.
        ///   나머지는 데이터가 정한 액티브 1개 + 레벨로 열린 액티브 · 패시브 (아군과 같은 레벨 규칙, 데이터의 패시브는 무시).
        /// </summary>
        private void EnemySkills(EnemyUnitEntry e, int lv, List<int> actives, List<int> passives)
        {
            actives.Clear();
            passives.Clear();
            var d = e.unit;
            // PR 보스: 이긴 횟수로 열린 기술 (12-23). 각성 편성 (테스트 스위치)은 웨이브 데이터 그대로
            if (RunState.InPr && Persuasion.BossBattle && !currentEnemy.awakened && BossGrowth.Has(d))
            {
                BossGrowth.Skills(d, bossStep, actives, passives);
                return;
            }
            bool levelSkills = currentEnemy != null && !currentEnemy.fixedSlots;
            // 웨이브 데이터가 정한 패시브는 고정 편성 (보스전)만. 일반 적은 레벨 규칙만 따른다 (12-20)
            if (!levelSkills)
                foreach (int pi in e.PassiveIndexList()) if (Pick(d.learnablePassives, pi) != null && !passives.Contains(pi)) passives.Add(pi);
            if (levelSkills)
                for (int k = 0; k < UnitData.PassiveLearnLevels.Length; k++)
                    if (Pick(d.learnablePassives, k) != null && lv >= UnitData.PassiveLearnLevels[k] && !passives.Contains(k)) passives.Add(k);
            if (e.activeIndices != null && e.activeIndices.Length > 0)
            {
                foreach (int ai in e.activeIndices) if (Pick(d.learnableActives, ai) != null && !actives.Contains(ai)) actives.Add(ai);
                return;
            }
            if (!levelSkills)
            {
                for (int k = 0; k < UnitData.ActiveLearnLevels.Length; k++) if (Pick(d.learnableActives, k) != null) actives.Add(k);
                return;
            }
            if (Pick(d.learnableActives, e.activeIndex) != null) actives.Add(e.activeIndex);
            for (int k = 0; k < UnitData.ActiveLearnLevels.Length; k++)
                if (Pick(d.learnableActives, k) != null && lv >= UnitData.ActiveLearnLevels[k] && !actives.Contains(k)) actives.Add(k);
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

        /// <summary>
        /// [편성 보기] (전투 중, 12-22): 아군 기술을 고르는 차례에만. 보기만 할 수 있고, HP는 지금 전투 상황 그대로.
        /// 열려 있는 동안 명령 칸은 멈춰 기다린다.
        /// </summary>
        public void OnClickBattleFormation()
        {
            if (!CanViewFormation) return;
            WriteBackHp(); // 아군 HP를 지금 값으로 (전투가 끝나면 다시 쓴다)
            var enemies = EnemySquad();
            for (int i = 0; i < SquadState.BattleSlots; i++)
            {
                if (enemies.IsEmpty(i)) continue;
                BattleUnit u = null;
                foreach (var x in sim.units)
                    if (x.team == Team.Enemy && (x.row == Row.Front ? 0 : SquadState.FrontSlots) + x.slot == i) { u = x; break; }
                if (u == null || u.recruited) enemies.slots[i] = null; // 회유로 빠진 적
                else enemies.slots[i].hpRatio = u.IsAlive ? Mathf.Clamp01(u.HpRatio) : 0f;
            }
            commandPanel.Paused = true;
            formationView.Open(squad, CloseBattleFormation, null, false, enemies, true);
        }

        private void CloseBattleFormation()
        {
            if (commandPanel != null) commandPanel.Paused = false;
        }

        private bool CanViewFormation => battling && sim != null && formationView != null && !formationView.gameObject.activeSelf
            && commandPanel != null && commandPanel.IsChoosing && !commandPanel.Paused;

        /// <summary>편성 화면의 [적군] 보기용: 지금 적 편성을 부대 모양으로 만든다.</summary>
        private SquadState EnemySquad()
        {
            var s = new SquadState();
            if (currentEnemy == null || currentEnemy.slots == null) return s;
            for (int i = 0; i < SquadState.BattleSlots && i < currentEnemy.slots.Length; i++)
            {
                var e = currentEnemy.slots[i];
                if (e == null || e.unit == null) continue;
                // 적의 레벨 · 이번 전투에서 실제로 쓰는 기술만 '배움'으로 보인다 (12-20)
                var m = new SquadMember(e.unit, enemyLevels[i], 0);
                var acts = new List<int>();
                var pas = new List<int>();
                EnemySkills(e, enemyLevels[i], acts, pas);
                m.enemyActives = new bool[UnitData.ActiveLearnLevels.Length];
                m.enemyPassives = new bool[UnitData.PassiveLearnLevels.Length];
                foreach (int k in acts) if (k >= 0 && k < m.enemyActives.Length) m.enemyActives[k] = true;
                foreach (int k in pas) if (k >= 0 && k < m.enemyPassives.Length) m.enemyPassives[k] = true;
                m.equippedActive = acts.Count > 0 ? acts[0] : -1;
                for (int k = 0; k < m.passiveOn.Length; k++) m.passiveOn[k] = m.enemyPassives[k];
                m.SetEnemyGrowth();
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

        /// <summary>PR 모드 [가방]: 전투 사이에 아이템을 쓴다 (GDD 20장).</summary>
        public void OnClickBag()
        {
            if (!RunState.InPr || battling || bagPanel == null) return;
            if (speakerPortrait != null) speakerPortrait.Hide();
            ShowButtons(false, false);
            bagPanel.Open(RunState.Pr, squad, OnBagClosed);
        }

        private void OnBagClosed()
        {
            PrepareBattle(); // 회복 · 부활한 HP로 다시 세운다
            ShowPreviewOrder();
            ShowButtons(true, false);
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
            if (gimmickBanner != null) gimmickBanner.Hide(true);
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
            // PR 아이템 (다음 전투에 적용): 탁주 = 아군 공격 +%, 전고 = 시작 사기 + (실제로 쓰는 건 전투를 시작할 때)
            if (RunState.InPr)
            {
                var pr = RunState.Pr;
                if (pr.pendingAttackPercent > 0)
                    foreach (var u in sim.units) if (u.team == Team.Ally) u.itemAttackPercent = pr.pendingAttackPercent;
                if (pr.pendingMorale != 0)
                {
                    sim.SetStartMorale(pr.pendingMorale);
                    if (moraleBar != null) moraleBar.SetInstant(sim.Morale);
                }
            }

            // 적: 정해 둔 레벨 (아군 예상 레벨 언저리 ~ 살짝 위) + 그 레벨로 열린 기술 (보스전 고정 편성은 데이터 그대로)
            var actIdx = new List<int>();
            var pasIdx = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                var e = currentEnemy != null && currentEnemy.slots != null && i < currentEnemy.slots.Length ? currentEnemy.slots[i] : null;
                BattleUnit u = null;
                if (e != null && e.unit != null)
                {
                    var d = e.unit;
                    int lv = enemyLevels[i];
                    EnemySkills(e, lv, actIdx, pasIdx);
                    var act = (actIdx.Count == 0 || actIdx.Contains(e.activeIndex) ? Pick(d.learnableActives, e.activeIndex) : null) ?? (actIdx.Count > 0 ? Pick(d.learnableActives, actIdx[0]) : null) ?? d.activeSkill;
                    var pas = new List<PassiveSkillData>();
                    foreach (int pi in pasIdx) { var p = Pick(d.learnablePassives, pi); if (p != null && !pas.Contains(p)) pas.Add(p); }
                    u = sim.AddUnit(d, Team.Enemy, i < 3 ? Row.Front : Row.Back, i % 3, act, pas, null, 1f);
                    if (u != null && lv > 1) u.SetEnemyLevel(lv);
                    if (u != null)
                    {
                        u.enemyActives = new List<ActiveSkillData>();
                        foreach (int ai in actIdx) { var a = Pick(d.learnableActives, ai); if (a != null && !u.enemyActives.Contains(a)) u.enemyActives.Add(a); }
                        if (u.enemyActives.Count == 0 && act != null) u.enemyActives.Add(act);
                    }
                    // 처음부터 분노 (하후돈 각성 청주병)
                    if (u != null && e.startRagePercent > 0) u.allyDeathAttackPercent = e.startRagePercent;
                }
                Bind(enemySlots[i], u);
            }
            // 보스 기믹 (GDD 14.5): 보스전의 적 리더만
            if (wave != null && battleIndex >= 0 && battleIndex < wave.battles.Length && wave.battles[battleIndex].isBoss)
                sim.EnableBossGimmick(sim.Leader(Team.Enemy), currentEnemy != null && currentEnemy.awakened);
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
            // PR 아이템: 이번 전투에 썼으니 비운다
            if (RunState.InPr)
            {
                var pr = RunState.Pr;
                if (pr.pendingMorale > 0) AppendLog($"[전고] 북소리가 울린다! 사기 +{pr.pendingMorale}로 시작");
                if (pr.pendingAttackPercent > 0) AppendLog($"[탁주] 아군 공격 +{pr.pendingAttackPercent}% (이번 전투)");
                pr.pendingMorale = 0;
                pr.pendingAttackPercent = 0;
            }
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
                if (RunState.InPr)
                {
                    // PR 모드: 전멸 = 게임 오버 → 메인 화면
                    var pr = RunState.Pr;
                    // 회유한 유닛 해금 · 공적 · 병법서는 전멸해도 남는다. 얻은 것은 메인 화면 요약 창에서 보여준다 (12-21)
                    pr.SaveToMeta(false, pr.GlobalBattleNumber(battleIndex));
                    yield return Say($"부대가 전멸했다…\nPR 게임 오버 (전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}에서 쓰러짐)", true);
                    ShowButtons(false, true);
                }
                else if (RunState.InCampaign)
                {
                    // 전멸 = 지도로 퇴각 (모은 전리품을 잃고 리더 상처 +1, 3개면 게임 오버) → 결과 화면
                    yield return Say("부대가 전멸했다…\n지도로 퇴각한다.", true);
                    var hp = WaveResultPanel.Snapshot(squad);
                    ShowResult(RunState.Campaign.OnWaveLost(squad), hp);
                }
                else
                {
                    yield return Say("부대가 전멸했다…\n이번 출정은 여기까지다.", true);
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
                camp.expEarned += e; // 적 레벨 기준 (아군 예상 레벨)
                if (battleIndex + 1 >= wave.battles.Length)
                {
                    CampaignProgress.GiveExp(squad, camp.WaveClearExp, fought); // 완료 보너스
                    camp.expEarned += camp.WaveClearExp;
                }
                lootText = $"\n전리품: 군자금 +{g} (모은 전리품 {camp.waveLootGold}) · 경험치 +{e}";
            }

            if (RunState.InPr)
            {
                yield return PrAfterWin(afterEffects);
                yield break;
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
                    yield return Say(clear, true);
                    ShowButtons(false, true);
                }
                yield break;
            }

            string afterText = "승리했다!" + lootText + afterEffects;
            yield return Say(afterText, true);

            // 진군 / 퇴각 (천하 지도에서 왔을 때): 다음 적을 보고 [전투] 또는 [퇴각]을 고른다
            yield return MarchToNext();
        }

        // ─────────────────────────────────────────────────────
        // PR 모드 (전투 집중 시험 모드, PrRun)
        // ─────────────────────────────────────────────────────

        /// <summary>PR 모드 승리 뒤: 다음 전투 / 단계 끝 (전원 회복 → 다음 단계) / 모두 끝 (클리어).</summary>
        private IEnumerator PrAfterWin(string afterEffects)
        {
            var pr = RunState.Pr;
            bool bossBattle = wave.battles[battleIndex].isBoss;
            int battleNo = pr.GlobalBattleNumber(battleIndex);
            string grows = "";
            if (bossBattle)
            {
                var boss = sim.Leader(Team.Enemy);
                if (boss != null)
                {
                    int before = BossGrowth.StepFor(MetaProgress.BossKills(boss.data.name));
                    MetaProgress.AddBossKill(boss.data.name); // 보스 격파 기록 (공적 상점 · 소문 · 보스가 강해짐)
                    if (BossGrowth.Has(boss.data) && BossGrowth.StepFor(MetaProgress.BossKills(boss.data.name)) > before)
                        grows = $"다음에 만날 {boss.data.unitName}{Josa(boss.data.unitName, "은", "는")} 새로운 기술을 쓴다.\n이기면 공적과 병법서도 더 많이 얻는다!";
                }
            }
            // 보상 (공적, 보스는 병법서도) → 경험치 막대 → 레벨업한 유닛 한 명씩 → 만렙 포인트
            string reward = pr.AddBattleReward(bossBattle, rng, bossStep);
            yield return Say("승리했다!  " + reward + afterEffects, true);
            if (grows != "") yield return Say(grows, true);
            yield return PrGiveExp(battleNo, bossBattle);
            yield return SpendMaxPoints();

            // 보상 고르기 (3장 중 1장, GDD 20장)
            if (rewardPanel != null)
            {
                var options = pr.RollRewards(battleNo, bossBattle, rng);
                if (options.Count > 0)
                {
                    rewardPanel.OpenBag = bagPanel == null ? (System.Action)null
                        : () => bagPanel.Open(pr, squad, () => { StartCoroutine(RefillAllies(0.4f)); rewardPanel.OnBagClosed(); });
                    yield return rewardPanel.Run(pr, options, bossBattle ? "보스 격파! 보상을 하나 고르세요" : "승리! 보상을 하나 고르세요");
                    if (!string.IsNullOrEmpty(rewardPanel.Result)) yield return Say(rewardPanel.Result, true);
                }
            }

            pr.battlesWon++;
            battleIndex++;
            if (battleIndex < wave.battles.Length)
            {
                yield return MarchToNext();
                yield break;
            }

            // 묶음 끝 (보스를 잡음): 모두 HP 100% + 부활
            string clear = string.IsNullOrEmpty(wave.clearText) ? "돌파했다!" : wave.clearText;
            PrRun.HealAll(squad);
            if (pr.IsLastSegment)
            {
                yield return Say(clear, true);
                pr.SaveToMeta(true, pr.TotalBattles); // 얻은 것은 메인 화면 요약 창에서 (12-21)
                yield return Say($"{pr.story.storyName} 완료! 전투 {pr.battlesWon}번을 모두 돌파했다.", true);
                ShowButtons(false, true);
                yield break;
            }
            // 12-22 (사용자): 회복 문장 → 화면의 HP 막대가 차오름 → 클릭 · 스페이스 · 엔터를 받은 뒤에 다음 단계로
            yield return Say(clear, true);
            yield return Say("부대가 정비를 마쳤다.\n모든 유닛의 HP가 회복되고, 쓰러진 유닛도 다시 일어났다!", false);
            yield return RefillAllies(refillSeconds);
            yield return WaitForNext();

            var next = pr.NextSegment();
            if (next == null || next.battles == null || next.battles.Length == 0)
            {
                Debug.LogError("[Wave] PR: 다음 단계 웨이브가 없습니다. 2번 메뉴 (웨이브 데이터)를 다시 실행하세요.");
                ShowButtons(false, true);
                yield break;
            }
            wave = next;
            RunState.SetWave(next);
            battleIndex = 0;
            if (background != null && next.background != null) background.SetSprite(next.background);
            if (!string.IsNullOrEmpty(next.introText)) yield return Say(next.introText, true);
            yield return MarchToNext();
        }

        [Tooltip("보스를 잡은 뒤 아군 HP 막대가 가득 차오르는 시간 (초, 배속으로 나눔)")]
        public float refillSeconds = 1.2f;

        /// <summary>
        /// 전투가 끝난 화면의 아군 HP 막대를 부대원의 지금 HP까지 채운다 (보스 뒤 전원 회복 · 보상 화면에서 가방을 쓴 뒤, 12-22).
        /// 쓰러졌던 유닛은 다시 일어난다.
        /// </summary>
        private IEnumerator RefillAllies(float seconds)
        {
            var list = new List<KeyValuePair<UnitSlotView, Vector2>>(); // x = 지금 HP, y = 채울 HP
            foreach (var v in allySlots)
            {
                var u = v != null ? v.Unit : null;
                if (u == null || u.member == null) continue;
                int to = u.member.IsDead ? 0 : Mathf.Clamp(Mathf.RoundToInt(u.maxHp * u.member.hpRatio), 1, u.maxHp);
                int from = u.hp;
                if (to <= from) continue;
                bool wasDead = !u.IsAlive;
                u.hp = to;
                if (wasDead) StartCoroutine(v.PlayRevive(0, u.maxHp, speed));
                v.ShowFloat($"+{to - from}", new Color(0.4f, 0.9f, 0.5f), speed);
                list.Add(new KeyValuePair<UnitSlotView, Vector2>(v, new Vector2(from, to)));
            }
            if (list.Count == 0) yield break;
            float t = 0f, dur = Mathf.Max(0.05f, seconds / speed);
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                foreach (var kv in list)
                    if (kv.Key.Unit != null) kv.Key.RefreshHp(Mathf.RoundToInt(Mathf.Lerp(kv.Value.x, kv.Value.y, k)), kv.Key.Unit.maxHp);
                yield return null;
            }
        }

        [Header("PR 모드 경험치 연출")]
        [Tooltip("경험치 막대가 차오르는 시간 (초, 배속으로 나눔)")]
        public float expFillSeconds = 1.1f;

        /// <summary>
        /// PR 모드 경험치 (GDD 19장): 공헌 점수로 나눠 바로 반영. 살아 있는 아군 HP 밑에 막대가 차오르고 "경험치 +XX".
        /// 레벨업한 유닛은 한 명씩 ▲ 화살표 + 대화창 문장 (오른 능력치 · 새 기술 · 특성).
        /// </summary>
        private IEnumerator PrGiveExp(int battleNo, bool bossBattle)
        {
            var shares = PrRun.SplitExp(squad, sim, battleNo, bossBattle);
            var ups = new List<KeyValuePair<PrRun.ExpShare, SquadMember.ExpResult>>();
            var shown = new List<UnitSlotView>();
            float secs = expFillSeconds / speed;
            foreach (var sh in shares)
            {
                var m = sh.member;
                float from = m.ExpRatio;
                m.pendingExp += sh.amount;
                var r = m.ApplyPendingExp(rng);
                if (r.levelUps.Count > 0) ups.Add(new KeyValuePair<PrRun.ExpShare, SquadMember.ExpResult>(sh, r));
                var v = AllyView(m);
                if (v == null) continue;
                shown.Add(v);
                v.ShowExp(true, from);
                StartCoroutine(v.FillExp(from, r.levelUps.Count, m.ExpRatio, secs));
                v.ShowFloat($"경험치 +{sh.amount}" + (sh.mvp ? "  공훈!" : ""), sh.mvp ? new Color(1f, 0.85f, 0.3f) : new Color(0.55f, 0.85f, 1f), speed);
            }
            yield return new WaitForSeconds(secs + 0.5f / speed);

            foreach (var kv in ups)
            {
                var m = kv.Key.member;
                var v = AllyView(m);
                if (v != null)
                {
                    v.RefreshName();
                    v.SetLevelUpArrow(true);
                    v.ShowFloat("LEVEL UP!", new Color(0.5f, 1f, 0.5f), speed, true);
                }
                yield return Say(LevelUpText(m, kv.Value), true);
                if (v != null) v.SetLevelUpArrow(false);
            }
            foreach (var v in shown) v.ShowExp(false);
        }

        /// <summary>이 부대원이 서 있는 아군 칸 (살아 있어서 보이는 것만)</summary>
        private UnitSlotView AllyView(SquadMember m)
        {
            foreach (var v in allySlots)
                if (v != null && v.Unit != null && v.Unit.member == m && v.Unit.IsAlive) return v;
            return null;
        }

        private static readonly string[] StatSubject = { "최대 HP가", "공격력이", "방어력이", "명중이", "회피가", "치명이", "속도가" };

        /// <summary>"경보병이 Lv.2가 되었습니다!" + 오른 능력치 + 새 기술 · 특성</summary>
        private static string LevelUpText(SquadMember m, SquadMember.ExpResult r)
        {
            string name = m.data.unitName;
            var sb = new StringBuilder();
            sb.Append($"{name}{Josa(name, "이", "가")} Lv.{m.level}{Josa(m.level.ToString(), "이", "가")} 되었습니다!");
            if (r.levelUps.Count > 1) sb.Append($" ({r.levelUps.Count}레벨 상승)");
            var delta = new float[7];
            var news = new List<string>();
            foreach (var lu in r.levelUps)
            {
                for (int k = 0; k < 7; k++) delta[k] += lu.statDelta[k];
                foreach (var a in lu.newActives) news.Add($"새 기술 「{a}」{Josa(a, "을", "를")} 배웠습니다.");
                foreach (var p in lu.newPassives) news.Add($"새 패시브 「{p}」{Josa(p, "을", "를")} 배웠습니다.");
                foreach (var t in lu.newTraits) news.Add($"특성 <color={TraitTable.TextColorHex}>「{t}」</color>{Josa(t, "을", "를")} 얻었습니다.");
            }
            var stats = new List<string>();
            for (int k = 0; k < 7; k++)
            {
                if (delta[k] < 0.01f) continue;
                int n = Mathf.RoundToInt(delta[k]);
                stats.Add($"{StatSubject[k]} {(n >= 1 ? n.ToString() : "조금")} 올랐습니다.");
            }
            // 12-21: 오른 능력치 · 새 기술은 한 줄에 하나씩
            foreach (var line in stats) sb.Append("\n").Append(line);
            foreach (var line in news) sb.Append("\n").Append(line);
            return sb.ToString();
        }

        /// <summary>받침이 있으면 a (이 · 을), 없으면 b (가 · 를). 숫자는 읽는 소리로.</summary>
        private static string Josa(string word, string a, string b)
        {
            if (string.IsNullOrEmpty(word)) return b;
            char c = word[word.Length - 1];
            if (c >= '0' && c <= '9') return "013678".IndexOf(c) >= 0 ? a : b; // 영 일 삼 육 칠 팔 = 받침
            if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28 != 0 ? a : b;
            return b;
        }

        /// <summary>Lv20이 된 부대원마다 포인트 3개를 나눠 준다 (12-23, 대기 칸 · 만렙으로 회유한 유닛 포함).</summary>
        private IEnumerator SpendMaxPoints()
        {
            if (maxPointPanel == null) yield break;
            for (int i = 0; i < SquadState.TotalSlots; i++)
                if (!squad.IsEmpty(i) && squad.slots[i].NeedsMaxPoints)
                    yield return maxPointPanel.Run(squad.slots[i]);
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
        /// waitNext = 다 보인 뒤 ▼ 표시를 반짝이며 기다린다: 클릭 · 스페이스 · 엔터를 눌러야 다음으로 (저절로 넘어가지 않음, 12-20).
        /// false는 바로 아래에 고를 버튼이 같이 뜨는 문장 (적 등장 "어떻게 할까?" · 퇴각 확인 · 전리품 안내)에만 쓴다.
        /// 그 밖의 대화는 모두 true (GDD 0장 대화창 규칙, 12-21).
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
                shown = SkipTags(text, shown);
                timer += Time.deltaTime;
                while (timer >= typeInterval && shown < text.Length)
                {
                    timer -= typeInterval;
                    shown = SkipTags(text, shown + 1);
                    while (shown < text.Length && char.IsWhiteSpace(text[shown - 1])) shown++; // 공백은 기다리지 않음
                }
                dialogText.text = CloseColor(text.Substring(0, shown));
                yield return null;
            }
            dialogText.text = text;
            if (waitNext) yield return WaitForNext();
        }

        /// <summary>글자 색 표시 (&lt;color=…&gt;)는 한 글자씩 찍지 않고 통째로 넘긴다 (12-23).</summary>
        private static int SkipTags(string text, int i)
        {
            while (i < text.Length && (string.CompareOrdinal(text, i, "<color=", 0, 7) == 0 || string.CompareOrdinal(text, i, "</color>", 0, 8) == 0))
            {
                int end = text.IndexOf('>', i);
                if (end < 0) break;
                i = end + 1;
            }
            return i;
        }

        /// <summary>찍는 중이라 아직 닫히지 않은 색을 임시로 닫는다.</summary>
        private static string CloseColor(string s) =>
            s.LastIndexOf("<color=", System.StringComparison.Ordinal) > s.LastIndexOf("</color>", System.StringComparison.Ordinal) ? s + "</color>" : s;

        /// <summary>▼를 띄우고 클릭 · 스페이스 · 엔터를 기다린다.</summary>
        private IEnumerator WaitForNext()
        {
            yield return null; // 문장을 다 보이게 한 그 클릭이 '다음'까지 넘기지 않도록
            dialogClicked = false;
            SetArrow(true);
            // 12-20 (사용자): 저절로 넘어가지 않는다. 클릭 · 스페이스 · 엔터를 눌러야 다음으로
            while (!dialogClicked) yield return null;
            SetArrow(false);
            dialogClicked = false;
        }

        private void SetArrow(bool on)
        {
            if (nextArrow != null) nextArrow.gameObject.SetActive(on);
        }

        private string fittedDialog;

        /// <summary>대화 글이 칸보다 길면 위로 밀어 올려 마지막 줄이 보이게 (12-22, 레벨업 글 등).</summary>
        private void LateUpdate()
        {
            if (dialogText == null || !dialogText.gameObject.activeInHierarchy) return;
            if (ReferenceEquals(fittedDialog, dialogText.text)) return;
            fittedDialog = dialogText.text;
            var rt = dialogText.rectTransform;
            var view = rt.parent as RectTransform;
            if (view == null) return;
            float viewH = view.rect.height;
            float h = dialogText.preferredHeight;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(h, viewH));
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, Mathf.Max(0f, h - viewH));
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
            if (battleFormationButton != null) battleFormationButton.interactable = CanViewFormation;
            HandleKeyboard();
        }

        /// <summary>
        /// 키보드: 대화창 = 스페이스 · 엔터로 넘기기. [전투] [편성] = ↑↓로 고르고 스페이스 · 엔터.
        /// (전투 중 수동 모드 조작은 BattleCommandPanel이 한다)
        /// </summary>
        private void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            // F: 전투 중 편성 보기 열기 · 닫기 (12-22)
            if (battling && kb.fKey.wasPressedThisFrame)
            {
                if (CanViewFormation) OnClickBattleFormation();
                else if (formationView != null && formationView.gameObject.activeSelf) formationView.OnClickBack();
            }
            if (battling) return;
            if (formationView != null && formationView.gameObject.activeSelf) return;
            if (resultPanel != null && resultPanel.gameObject.activeSelf) return; // 결과 화면은 키보드 커서가 맡는다
            if (maxPointPanel != null && maxPointPanel.gameObject.activeSelf) return; // 만렙 포인트 창도
            if (rewardPanel != null && rewardPanel.gameObject.activeSelf) return; // 보상 고르기 · 가방 창은 키보드 커서가 맡는다
            if (bagPanel != null && bagPanel.gameObject.activeSelf) return;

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
                    else if (b == bagButton) OnClickBag();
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
            if (bagButton != null && bagButton.gameObject.activeSelf) list.Add(bagButton);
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
            if (bagCursor != null) bagCursor.enabled = on == bagButton;
        }

        private void ShowButtons(bool choice, bool mainMenu, bool map = false)
        {
            if (choiceButtons != null) choiceButtons.SetActive(choice);
            // [퇴각] [전리품]: 전투 사이 (천하 지도에서 왔고 1번 이상 이긴 뒤)
            if (retreatButton != null) retreatButton.gameObject.SetActive(choice && CanRetreat);
            if (lootButton != null) lootButton.gameObject.SetActive(choice && CanRetreat);
            if (bagButton != null) bagButton.gameObject.SetActive(choice && RunState.InPr); // PR 모드: [가방]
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
            // 편성 보기는 수동 모드에서만 (연속 진행 자리)
            if (battleFormationButton != null) battleFormationButton.gameObject.SetActive(BattleMode.Manual && formationView != null);
        }

        /// <summary>명령 칸 (전투 기록 자리)에서 고를 때까지 기다린다. 고른 뒤에는 연출이 끝날 때까지 어둡게 잠긴다.</summary>
        private IEnumerator ChooseCommand(BattleUnit actor)
        {
            if (logRoot != null) logRoot.SetActive(false);
            // 회유 (GDD 19장): PR 모드 · 아군 리더 차례에만 [회유]
            commandPanel.PersuadeAllowed = RunState.InPr && talkPanel != null && actor != null && actor.team == Team.Ally && actor.IsLeader;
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
            if (RunState.InPr)
            {
                var pr = RunState.Pr;
                return $"PR 모드  ·  전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}  ({pr.SegmentName})\n"
                    + $"공적 {pr.merit}\n"
                    + $"<color=#aaaaaa>이기면 공적 +{PrRun.NormalBattleMerit} (보스 +{PrRun.BossBattleMerit} · 병법서 1권, 강해진 보스는 더 많이)</color>";
            }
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
                    GimmickCutIn = GimmickCutIn,
                    GimmickBanner = gimmickBanner,
                    Morale = moraleBar,
                    TurnBar = turnOrderBar,
                    Command = commandPanel,
                    Choose = ChooseCommand,
                    Persuade = Persuade,
                };
                return player;
            }
        }

        private IEnumerator PlayRoundSteps() { Player.Sim = sim; yield return Player.PlayRoundSteps(); }

        /// <summary>
        /// 회유 (GDD 19장, PR 모드): 리더가 기병처럼 달려가 → 적이 성격에 맞는 질문 1개, 답 3개 중 하나 (±25%p)
        /// → 굴려서 성공이면 그 적은 내 대기 칸으로 (꽉 찼으면 바꿀 유닛 고르기, 안 바꾸면 떠나고 해금도 없음, 12-23), 실패면 적 사기 +1. 리더 차례를 쓴다.
        /// </summary>
        private IEnumerator Persuade(BattleUnit leader, BattleUnit target)
        {
            views.TryGetValue(leader, out var lv);
            views.TryGetValue(target, out var tv);
            int chance = Persuasion.Chance(leader, target);
            if (chance < 0) chance = 0;
            if (lv != null && tv != null) yield return lv.DashTo(tv, speed);

            var talk = persuadeTalk != null ? persuadeTalk.Talk(target.data.personality) : null;
            int final = chance;
            bool talked = talkPanel != null && talk != null && talk.questions != null && talk.questions.Length > 0;
            if (talked)
            {
                var q = talk.questions[rng.Next(talk.questions.Length)];
                int n = q.answers != null ? q.answers.Length : 0;
                // 답 순서를 섞는다 (늘 첫 번째가 정답이 아니게)
                var order = new List<int>();
                for (int i = 0; i < n; i++) order.Insert(rng.Next(order.Count + 1), i);
                var texts = new string[n];
                for (int i = 0; i < n; i++) texts[i] = q.answers[order[i]].text;

                talkPanel.Open(target);
                yield return talkPanel.Ask(q.question, texts, $"회유 확률 {chance}%");
                int effect = n > 0 ? q.answers[order[Mathf.Clamp(talkPanel.Picked, 0, n - 1)]].effect : 0;
                final = Persuasion.WithAnswer(chance, effect);
                string react = effect > 0 ? persuadeTalk.likeReaction : effect < 0 ? persuadeTalk.dislikeReaction : persuadeTalk.neutralReaction;
                string diff = effect == 0 ? "" : $" ({(effect > 0 ? "+" : "")}{effect}%p)";
                yield return talkPanel.Say(react + diff, $"회유 확률 {chance}% → <color=#ffd27a>{final}%</color>");
            }

            bool success = rng.Next(100) < final;
            int slot = RunState.InPr ? RunState.Pr.FreeSlotFor(target.data) : -1;
            bool hasRoom = slot >= 0;
            string where = hasRoom && !SquadState.IsReserve(slot) ? "빈 출진 칸" : "대기 칸"; // 대기 칸이 차 있으면 빈 출진 칸으로 (다음 전투부터 싸움)
            string line = success ? talk?.successLine : talk?.failLine;
            if (string.IsNullOrEmpty(line)) line = success ? "…좋다, 따르겠다." : "거절한다!";
            if (talked)
            {
                string result = !success ? "<color=#ff8a7a>회유 실패…</color>"
                    : hasRoom ? $"<color=#7dff8a>회유 성공! {where}에 들어왔다.</color>"
                    : "<color=#ffd27a>회유 성공! 부대가 꽉 차 있어 대기 유닛과 바꿔야 한다.</color>";
                yield return talkPanel.Say($"{target.data.unitName}: \"{line}\"", result);
                talkPanel.Close();
            }

            // 대기 칸에 넣기 (그 적의 레벨 그대로, 잃은 HP의 절반 회복). 꽉 찼으면 바꿀 유닛을 고른다
            if (success && RunState.InPr)
            {
                string leaving = "";
                if (!hasRoom && swapPanel != null)
                {
                    yield return swapPanel.Choose(target, squad);
                    slot = swapPanel.PickedSlot;
                    if (slot >= 0 && !squad.IsEmpty(slot)) leaving = squad.slots[slot].data.unitName;
                }
                var m = RunState.Pr.Recruit(target.data, Persuasion.LevelOf(target), target.HpRatio, slot, rng);
                if (m == null)
                {
                    line = persuadeTalk != null && !string.IsNullOrEmpty(persuadeTalk.fullLine) ? persuadeTalk.fullLine : "그럼 이만 물러가겠다.";
                    if (talked)
                    {
                        talkPanel.Open(target);
                        yield return talkPanel.Say($"{target.data.unitName}: \"{line}\"", "<color=#aaaaaa>돌려보냈다. 해금되지 않는다.</color>");
                        talkPanel.Close();
                    }
                }
                AppendLog(m == null ? $"   {target.data.unitName}{Josa(target.data.unitName, "을", "를")} 돌려보냈다."
                    : leaving.Length > 0 ? $"   {leaving} 대신 {target.data.unitName} Lv{m.level}{Josa(target.data.unitName, "이", "가")} 대기 칸에 들어왔다."
                    : $"   {target.data.unitName} Lv{m.level}{Josa(target.data.unitName, "이", "가")} {where}에 들어왔다.");
            }
            yield return Player.PlayEvents(sim.Persuade(target, success, line));
            if (lv != null) yield return lv.ReturnHome(speed);
        }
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
