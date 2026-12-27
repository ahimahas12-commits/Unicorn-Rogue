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
    ///      천하 지도에서 왔으면: 클리어 → 수비 · 땅 결과 + [지도로], 전멸 → 게임 오버 + [메인으로]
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
        [Tooltip("왼쪽 위 지형 표시 (캠페인만)")]
        public BattleLandChip landChip;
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
        [Tooltip("테스트용 [성공]: 남은 전투를 건너뛰고 웨이브 성공 (캠페인에서만 보임)")]
        public Button testWinButton;
        public Outline testWinCursor;
        public Outline lootCursor;
        [Tooltip("전투 사이 [가방] (아이템 쓰기, GDD 20장, PR · 캠페인)")]
        public Button bagButton;
        public Outline bagCursor;
        [Tooltip("전투 뒤 보상 고르기 창 (PR · 캠페인)")]
        public RewardPickPanel rewardPanel;
        [Tooltip("가방 창 (PR · 캠페인)")]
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
        [Tooltip("보스 기믹 · 보스 각성 컷인 (연출 3단계)")]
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
        [Tooltip("전투 중 [테스트] 버튼 위에 열리는 창 (모드 · 연출 · 전리품 · 연속 진행 · 계속, 12-24)")]
        public GameObject battleTestPanel;
        [Tooltip("[테스트] 창의 콤보 보기 버튼 (수동 모드에서 기술을 고르는 동안만 눌린다)")]
        public Button comboPreviewButton;
        public Text comboPreviewLabel;
        public Text battleTestLabel;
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
        /// <summary>정예 적이 들고 있는 아이템 (캠페인만, 없으면 null)</summary>
        private readonly GearItem[] enemyGear = new GearItem[6];
        private BattleSimulator sim;
        private readonly Dictionary<BattleUnit, UnitSlotView> views = new Dictionary<BattleUnit, UnitSlotView>();
        private readonly List<string> logLines = new List<string>();
        private const int MaxLogLines = 60;
        private float speed = 1f;
        private bool autoRounds;
        private bool continueRequested;
        private bool dialogClicked;
        private bool battling;      // 전투 진행 중 (스페이스가 대화 넘기기 · 버튼으로 읽히지 않게)
        private int choiceCursor;   // 보이는 버튼 중 위에서 몇 번째 ([전리품] [성공] [퇴각] [가방] [편성] [전투])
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
            if (IsBossTest) battleIndex = wave.battles.Length - 1; // 보스 테스트: 보스전 하나만
            if (background != null) background.SetSprite(wave.background);
            UpdateBattleLabels();
            ShowBattleButtons(false);
            if (nextArrow != null) nextArrow.gameObject.SetActive(false);
            StartCoroutine(Intro());
        }

        /// <summary>보스 테스트 (12-24): 보스와 한 번 싸우고 바로 메인 화면으로. 얻는 것 없음.</summary>
        private static bool IsBossTest => RunState.InPr && RunState.Pr.bossTest;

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
            ShowLand();
            PickEnemy();
            PrepareBattle();

            // 아군 입장 (배경이 흐른다)
            foreach (var v in enemySlots) v.PlaceAt(new Vector3(offscreenDistance, 0f, 0f));
            yield return WalkIn(allySlots, new Vector3(-offscreenDistance, 0f, 0f), allyWalkSeconds, true);

            if (!IsBossTest && Siege == null && !string.IsNullOrEmpty(wave.introText)) yield return Say(wave.introText, true);
            if (Trait != null) yield return Say($"이 땅의 특성 「{Trait.traitName}」\n<color=#9fd8ff>{Trait.effectText}</color> (우리와 적 모두)", true);
            yield return EnemyAppears();
        }

        // ─────────────────────────────────────────────────────
        // 적 등장 · 선택
        // ─────────────────────────────────────────────────────

        /// <summary>지금 싸우는 땅의 특성 (캠페인만, 없으면 null)</summary>
        private static LandTrait Trait
        {
            get
            {
                var t = RunState.InCampaign ? RunState.Campaign.AttackingTrait : null;
                return t != null && !t.IsNone ? t : null;
            }
        }

        private static float HealFactor => Trait != null ? Trait.HealFactor : 1f;

        /// <summary>오른쪽 위 글: 라운드</summary>
        private void SetRoundText(string t) => roundText.text = t;

        /// <summary>왼쪽 위 지형 표시 (12-27): 캠페인에서 웨이브 내내. PR · 시험 전투에는 땅이 없어 숨긴다.</summary>
        private void ShowLand()
        {
            if (landChip == null) return;
            var land = RunState.InCampaign ? RunState.Campaign.Land(RunState.Campaign.attackingLand) : null;
            if (land != null) landChip.Show(land.landName, Trait);
            else landChip.Hide();
        }

        /// <summary>벌이고 있는 본거지 총공격 (아니면 null). 이 씬에서는 문 하나의 단판만 싸우고 지도의 총공격 화면으로 돌아간다.</summary>
        private static Assault Siege => RunState.InCampaign ? RunState.Campaign.assault : null;

        /// <summary>총공격: 이미 쓰러뜨린 적은 빼고, 적 레벨은 처음 정한 그대로.</summary>
        private void ApplyGate(AssaultGate gate)
        {
            for (int i = 0; i < currentEnemy.slots.Length && i < gate.fallen.Length; i++) if (gate.fallen[i]) currentEnemy.slots[i] = null;
            if (gate.slotLevels == null) gate.slotLevels = (int[])enemyLevels.Clone();
            else gate.slotLevels.CopyTo(enemyLevels, 0);
            if (gate.BossFallen) currentEnemy.appearText = $"장수를 잃은 적이 아직 {Korean.With(gate.name, "을", "를")} 지키고 있다!";
            titleText.text = $"{Siege.landName} 총공격  ·  {gate.name}  ({gate.boss.unitName})";
        }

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
                titleText.text = (pr.bossTest ? "보스 테스트" : $"{pr.SegmentName}  ·  전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}") + (b.isBoss ? $"  ({BossGrowth.Title(bossStep)})" : "");
                SetRoundText("");
                return;
            }
            currentEnemy = b.Generate(rng, null, RunState.InCampaign && b.isBoss ? RunState.Campaign.AttackingBossPick : -1); // 후보 부대 + 칸마다 무작위 병과
            RollEnemyLevels(RunState.InCampaign ? RunState.Campaign.AttackingLevel : EnemyLevels.SquadAverage(squad), b.isBoss);
            bossStep = b.isBoss && RunState.InCampaign ? RunState.Campaign.BossStep(RunState.Campaign.attackingLand) : 0;
            bool chief = RunState.InCampaign && RunState.Campaign.AttackingHome; // 강해진 단계는 산적두목만 이름에 붙인다
            titleText.text = $"{wave.waveName}  ·  전투 {battleIndex + 1} / {wave.battles.Length}" + (b.isBoss ? $"  ({BossGrowth.Title(chief ? bossStep : 0)})" : "");
            if (Siege != null && Siege.Gate != null) ApplyGate(Siege.Gate);
            SetRoundText("");
        }

        /// <summary>보스가 강해진 단계 (BossGrowth): PR = 이긴 횟수, 캠페인 = 산적두목은 토벌 단계 · 나머지는 데이터 (CampaignProgress.BossStep). 이 단계로 기술 (PR은 보상도)을 정한다.</summary>
        private int bossStep;

        /// <summary>지금 적 편성의 보스 (이긴 횟수로 강해지는 장수). 없으면 null.</summary>
        private UnitData EnemyBoss()
        {
            if (currentEnemy == null || currentEnemy.slots == null) return null;
            foreach (var e in currentEnemy.slots) if (e != null && BossGrowth.Has(e.unit)) return e.unit;
            return null;
        }

        /// <summary>적 칸마다 레벨을 정한다 (EnemyLevels): 캠페인 = 지도에 보이는 그 지역의 적 레벨 언저리, PR = 아군 예상 레벨 언저리.</summary>
        private void RollEnemyLevels(int expected, bool bossBattle)
        {
            for (int i = 0; i < enemyLevels.Length; i++)
            {
                var e = currentEnemy != null && currentEnemy.slots != null && i < currentEnemy.slots.Length ? currentEnemy.slots[i] : null;
                enemyLevels[i] = e == null || e.unit == null ? 1
                    : RunState.InCampaign ? EnemyLevels.RollRegion(expected, bossBattle, e.unit.isLeader, e.elite, rng)
                    : EnemyLevels.Roll(expected, bossBattle, e.elite, rng);
                enemyGear[i] = e != null && e.elite && RunState.InCampaign ? GearTable.RollElite(enemyLevels[i], rng) : null; // 정예 = 고유 패시브 + 아이템
            }
        }

        /// <summary>
        /// 적 하나가 이번 전투에서 쓰는 기술 (번호 = 유닛의 배울 수 있는 기술 칸 0~2).
        ///   액티브: 보스별 제한 (activeIndices)이 있으면 그것만. 고정 편성 (보스전)은 3개 모두, 나머지는 데이터가 정한 1개 + 레벨로 열린 것 (강화는 없음).
        ///   패시브: 고유 패시브가 있는 유닛은 늘 그것 하나 (passives는 비워 둔다, 12-25). 보스 장수는 이긴 횟수 · 웨이브 데이터가 정한 것.
        /// </summary>
        private void EnemySkills(EnemyUnitEntry e, int lv, List<int> actives, List<int> passives)
        {
            actives.Clear();
            passives.Clear();
            var d = e.unit;
            // PR 보스: 이긴 횟수로 열린 기술 (12-23), 캠페인 장수: BossStep으로 열린 기술 (12-25). 각성 편성 (테스트 스위치)은 웨이브 데이터 그대로
            if ((RunState.InPr || RunState.InCampaign) && Persuasion.BossBattle && !currentEnemy.awakened && BossGrowth.Has(d))
            {
                BossGrowth.Skills(d, bossStep, actives, passives);
                return;
            }
            bool levelSkills = currentEnemy != null && !currentEnemy.fixedSlots;
            if (d.innatePassive == null)
                foreach (int pi in e.PassiveIndexList()) if (Pick(d.learnablePassives, pi) != null && !passives.Contains(pi)) passives.Add(pi);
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
            if (b.isBoss && speakerPortrait != null && boss != null) speakerPortrait.Show(bossSprite, boss.data.unitName, (boss.data.classTypes & ClassType.Cavalry) != 0);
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
            if (Siege != null) RunState.Campaign.StartGateFight(squad);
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

        // ── [테스트] 콤보 보기 (GDD 17.1): 지금 싸우는 유닛들로 콤보 연출만 보여준다. 전투에는 아무 영향이 없다 ──

        private int comboPreviewIndex;
        private BattleSimulator comboPreviewSim; // 새 전투면 처음 (그 보스의 기믹)부터
        private bool previewingCombo;

        /// <summary>누를 때마다 다음 종류. 수동 모드에서 기술을 고르는 동안만.</summary>
        public void OnClickComboPreview()
        {
            if (!CanPreviewCombo) return;
            StartCoroutine(PreviewCombo());
        }

        private bool CanPreviewCombo => CanViewFormation; // 둘 다 '기술을 고르는 동안'

        private IEnumerator PreviewCombo()
        {
            previewingCombo = commandPanel.Paused = true;
            if (comboPreviewSim != sim) { comboPreviewSim = sim; comboPreviewIndex = 0; }
            int kind = ComboPreview.Order(sim)[comboPreviewIndex];
            comboPreviewIndex = (comboPreviewIndex + 1) % ComboPreview.Names.Length;
            if (comboPreviewLabel != null) comboPreviewLabel.text = "콤보: " + ComboPreview.Names[kind];
            yield return Player.PlayEvents(ComboPreview.Build(sim, kind));
            yield return Player.ReturnAway();
            foreach (var kv in views) if (kv.Value != null && kv.Value.Unit == kv.Key && kv.Key.IsAlive) kv.Value.RefreshHp(); // 진짜 HP로
            previewingCombo = commandPanel.Paused = false;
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
                if (e.unit.innatePassive == null) m.enemyPassives = new bool[e.unit.learnablePassives.Length];
                foreach (int k in acts) if (k >= 0 && k < m.enemyActives.Length) m.enemyActives[k] = true;
                foreach (int k in pas) if (m.enemyPassives != null && k >= 0 && k < m.enemyPassives.Length) m.enemyPassives[k] = true;
                m.equippedActive = acts.Count > 0 ? acts[0] : -1;
                m.SetEnemyGrowth();
                m.enemyElite = e.elite;
                m.gear = enemyGear[i];
                if (wave.battles[battleIndex].isBoss && e.unit.isLeader && e.unit.bossGimmick != null) m.enemyHpPercent = e.unit.bossGimmick.bossHpPercent; // 산적두목 HP 2배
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
        private void ShowResult(WaveReport r, float[] hpBefore, string title = null, int battles = 0)
        {
            if (r.gameOver) CampaignSave.Delete(); // 리더 상처 3개 = 캠페인 끝
            else CampaignSave.Save(); // 결과가 정해진 순간 저장 (결과 화면에서 꺼도 남는다)
            ShowButtons(false, false);
            if (resultPanel == null)
            {
                dialogText.text = string.Join("\n", r.lines);
                if (r.gameOver) ShowButtons(false, true);
                else ShowButtons(false, false, true);
                return;
            }
            resultPanel.Show(r, title ?? wave.waveName, battles > 0 ? battles : wave.battles.Length, squad, hpBefore, wave.background, OnClickMap, OnClickMainMenu);
        }

        /// <summary>
        /// [퇴각]: 처음 누르면 확인을 묻고, 한 번 더 누르면 지도로 퇴각 (모은 것은 조금만 가져감, 수비 · 완료 보너스 없음, 턴 +1). 첫 전투 전에도 된다 (12-25).
        /// </summary>
        public void OnClickRetreat()
        {
            if (!CanRetreat || battling) return;
            if (Siege != null) // 총공격: 싸우기 전이면 문 고르기로 돌아갈 뿐이다
            {
                RunState.Campaign.LeaveGate();
                OnClickMap();
                return;
            }
            if (!retreatArmed)
            {
                retreatArmed = true;
                var c = RunState.Campaign;
                int cards = c.WaveCardCount;
                string keep = battleIndex == 0 ? "싸우지 않고 돌아가도 턴은 지나간다."
                    : $"모은 것의 대부분을 잃고, {(cards > 0 ? $"군자금 {c.RetreatGold}, 보상 {Mathf.Min(cards, CampaignProgress.RetreatKeepCards)}개만" : $"군자금 {c.RetreatGold}만")} 들고 돌아간다. 턴도 지나간다.";
                StartCoroutine(Say($"정말 퇴각할까? {keep}\n[퇴각]을 한 번 더 누르면 퇴각한다.", false));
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

        /// <summary>[성공] (테스트용): 남은 전투를 모두 이긴 것으로 치고 결과 화면 → 지도로.</summary>
        public void OnClickTestWin()
        {
            if (!CanRetreat || battling) return;
            retreatArmed = false;
            ShowButtons(false, false);
            if (speakerPortrait != null) speakerPortrait.Hide();
            if (turnOrderBar != null) turnOrderBar.Clear();
            var c = RunState.Campaign;
            c.TestWinBattles(squad, wave, battleIndex);
            battleIndex = wave.battles.Length;
            if (Siege != null) { StartCoroutine(GateWon()); return; }
            var hp = WaveResultPanel.Snapshot(squad);
            ShowResult(c.OnWaveWon(squad), hp);
        }

        /// <summary>총공격: 문 하나를 뚫었다 → 남은 문이 있으면 총공격 화면으로, 없으면 결과 화면.</summary>
        private IEnumerator GateWon()
        {
            var a = Siege;
            var gate = a.Gate;
            var hp = WaveResultPanel.Snapshot(squad);
            var r = RunState.Campaign.WinGate(squad);
            if (r != null)
            {
                yield return Say(string.IsNullOrEmpty(wave.clearText) ? $"{Korean.With(a.landName, "을", "를")} 함락했다!" : wave.clearText, true);
                ShowResult(r, hp, a.landName + " 총공격", a.gates.Count);
                yield break;
            }
            yield return Say($"{Korean.With(gate.name, "을", "를")} 뚫었다!" + (a.GatesLeft == 1 ? "\n본성으로 가는 길이 열렸다!" : ""), true);
            OnClickMap();
        }

        /// <summary>총공격: 부대가 전멸했다 → 보낼 부대가 남았으면 총공격 화면으로, 없으면 결과 화면.</summary>
        private IEnumerator GateLost()
        {
            var a = Siege;
            var gate = a.Gate;
            var down = new bool[SquadState.BattleSlots];
            foreach (var u in sim.units)
                if (u.team == Team.Enemy && !u.IsAlive) down[(u.row == Row.Front ? 0 : SquadState.FrontSlots) + u.slot] = true;
            var hp = WaveResultPanel.Snapshot(squad);
            var r = RunState.Campaign.LoseGate(squad, down);
            if (r != null)
            {
                yield return Say("부대가 전멸했다…\n" + (r.gameOver ? "지도로 퇴각한다." : "더 보낼 부대가 없다. 총공격은 실패했다."), true);
                ShowResult(r, hp, a.landName + " 총공격", a.gates.Count);
                yield break;
            }
            yield return Say("부대가 전멸했다…" + (gate.FallenCount > 0 ? $"\n그래도 {gate.name}의 적 {gate.FallenCount}명을 쓰러뜨렸다. 다른 부대가 이어서 칠 수 있다." : "\n다른 부대가 이어서 칠 수 있다."), true);
            OnClickMap();
        }

        /// <summary>[전리품]: 이번 웨이브에서 모은 전리품을 대화창에 보여준다.</summary>
        public void OnClickLoot()
        {
            if (!RunState.InCampaign || battling) return;
            retreatArmed = false;
            var c = RunState.Campaign;
            string text = c.waveBattlesWon == 0
                ? "아직 모은 전리품이 없다."
                : $"모은 전리품: 군자금 {c.waveLootGold} · {CampaignProgress.BookLine(c.waveBooks)} (전투 {c.waveBattlesWon}번 승리)\n끝까지 이기면 군자금 {c.ClearGold}{(ClearBooksText(c) != "" ? " · " + ClearBooksText(c) : "")} 더 받는다. 퇴각하면 대부분을 잃는다.";
            StartCoroutine(Say(text, false));
        }

        /// <summary>지금 웨이브를 끝까지 이기면 받는 병법서 글 (없으면 "").</summary>
        private static string ClearBooksText(CampaignProgress c)
        {
            var parts = new List<string>();
            if (c.attackingRoute != null && c.attackingRoute.clearBooks != null)
                foreach (var b in c.attackingRoute.clearBooks)
                    if (b != null) parts.Add($"{ItemInfo.Name(ItemKind.Book, b.bookClass)} {b.count * c.ClearBookTimes}권");
            return string.Join(" · ", parts);
        }

        /// <summary>[가방]: 전투 사이에 아이템을 쓴다 (GDD 20장, PR · 캠페인).</summary>
        public void OnClickBag()
        {
            if (RunState.Items == null || battling || bagPanel == null) return;
            if (speakerPortrait != null) speakerPortrait.Hide();
            ShowButtons(false, false);
            ShowDialogBox(false); // 그 자리에 아이템 카드가 뜬다
            bagPanel.Open(RunState.Items, squad, OnBagClosed);
        }

        /// <summary>대화 상자 켜기 · 끄기 (보상 · 가방 화면은 그 자리를 쓴다, 12-27).</summary>
        private void ShowDialogBox(bool on)
        {
            if (speakerPortrait != null && speakerPortrait.box != null) speakerPortrait.box.gameObject.SetActive(on);
        }

        private void OnBagClosed()
        {
            ShowDialogBox(true);
            PrepareBattle(); // 회복 · 부활한 HP로 다시 세운다
            ShowPreviewOrder();
            ShowButtons(true, false);
        }

        /// <summary>퇴각할 수 있나: 천하 지도에서 왔고, 아직 남은 전투가 있다 (첫 전투 전에도, 12-25).</summary>
        private bool CanRetreat => RunState.InCampaign && battleIndex < wave.battles.Length;

        public void OnClickSpeed()
        {
            speed = speed >= 3f ? 1f : speed + 1f;
            UpdateBattleLabels();
        }

        /// <summary>보스 기믹 컷인 (GDD 14.5): 예고 = 기믹 이름 + 예고 대사 (대사가 없으면 '1턴 뒤'), 발동 = 기믹 이름 + 발동 대사. 저절로 넘어간다 (수동 모드는 조금 더 오래).</summary>
        private IEnumerator GimmickCutIn(BattleEvent e)
        {
            if (cutIn == null || e.actor == null) yield break;
            var d = e.actor.data;
            Sprite sp = d.idleFrames != null && d.idleFrames.Length > 0 ? d.idleFrames[0] : null;
            string sub = string.IsNullOrEmpty(e.line) ? (string.IsNullOrEmpty(e.hint) ? d.unitName : e.hint) : $"{d.unitName}: \"{e.line}\"";
            bool warn = e.gimmickPhase == GimmickPhase.Warn;
            yield return cutIn.Play(sp, false, warn ? (string.IsNullOrEmpty(e.line) ? e.label : $"{e.label} (예고)") : e.label + "!", sub,
                warn ? new Color(0.8f, 0.4f, 1f) : new Color(1f, 0.3f, 0.35f), speed, BattleMode.Manual ? CutInView.GimmickHoldSeconds : 0f);
        }

        /// <summary>[테스트]: 버튼 위 작은 창을 켜고 끈다. 뒤를 막지 않아서 켜 둔 채로 싸울 수 있다.</summary>
        public void OnClickBattleTest()
        {
            if (battleTestPanel == null) return;
            battleTestPanel.SetActive(!battleTestPanel.activeSelf);
            UpdateBattleLabels();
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
            if (previewingCombo) return; // 콤보 보기가 끝난 뒤에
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

        private int waveMorale = BattleSimulator.MoraleMax;
        /// <summary>전투 사이에 이어지는 우리 사기 (보스를 잡고 다음 구간으로 가면 다시 가득). 가방에서도 봐야 해서 PR · 캠페인은 RunItems에 둔다.</summary>
        private int CarriedMorale
        {
            get => RunState.Items != null ? RunState.Items.morale : waveMorale;
            set { if (RunState.Items != null) RunState.Items.morale = value; else waveMorale = value; }
        }

        /// <summary>전투를 시작할 때 대기 칸에 있던 부대원 (교대 후보)</summary>
        private readonly List<SquadMember> bench = new List<SquadMember>();

        /// <summary>지금 부대와 지금 적 부대로 새 전투를 만들고 칸에 그린다.</summary>
        private void PrepareBattle()
        {
            int seed = rng.Next();
            sim = new BattleSimulator(seed);
            if (Trait != null) sim.Land = Trait;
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
            // 교대로 들어올 수 있는 것은 전투를 시작할 때 대기 칸에 있던 유닛만 (이 전투에서 회유한 적은 다음 전투부터)
            bench.Clear();
            for (int i = SquadState.BattleSlots; i < SquadState.TotalSlots; i++)
                if (!squad.IsEmpty(i)) bench.Add(squad.slots[i]);
            // 사기: 보스까지 이어진다 (12-24)
            sim.SetStartMorale(CarriedMorale + (RunState.Items != null ? RunState.Items.pendingMorale : 0));
            if (moraleBar != null) moraleBar.SetInstant(sim.Morale);
            // 아이템 (다음 전투에 적용): 탁주 = 아군 공격 +%, 전고 = 시작 사기 + (실제로 쓰는 건 전투를 시작할 때)
            if (RunState.Items != null)
            {
                var items = RunState.Items;
                if (items.pendingAttackPercent > 0)
                    foreach (var u in sim.units) if (u.team == Team.Ally) u.itemAttackPercent = items.pendingAttackPercent;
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
                    if (d.innatePassive != null) pas.Add(d.innatePassive);
                    foreach (int pi in pasIdx) { var p = Pick(d.learnablePassives, pi); if (p != null && !pas.Contains(p)) pas.Add(p); }
                    if (enemyGear[i] != null) GearTable.AddTo(pas, enemyGear[i]);
                    u = sim.AddUnit(d, Team.Enemy, i < 3 ? Row.Front : Row.Back, i % 3, act, pas, null, 1f);
                    if (u != null && lv > 1) u.SetEnemyLevel(lv);
                    if (u != null && e.elite) u.MakeElite();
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
            {
                var boss = sim.Leader(Team.Enemy);
                int extraTargets = RunState.InCampaign && RunState.Campaign.attackingRoute != null ? RunState.Campaign.attackingRoute.bossExtraTargets : 0; // 2단계 산적두목: 몰매 표적 2명
                sim.EnableBossGimmick(boss, currentEnemy != null && currentEnemy.awakened, extraTargets);
                if (boss != null && views.TryGetValue(boss, out var bossView)) bossView.Bind(boss); // 기믹으로 늘어난 HP · 상태 네모 다시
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
            // 아이템: 이번 전투에 썼으니 비운다
            if (RunState.Items != null)
            {
                var items = RunState.Items;
                if (items.pendingMorale > 0) AppendLog($"[전고] 북소리가 울린다! 사기 +{items.pendingMorale}");
                if (items.pendingAttackPercent > 0) AppendLog($"[탁주] 아군 공격 +{items.pendingAttackPercent}% (이번 전투)");
                items.pendingMorale = 0;
                items.pendingAttackPercent = 0;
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
            if (sim.Result == BattleResult.AllyWin) CarriedMorale = sim.Morale; // 다음 전투로 이어진다

            // 이긴 뒤 다음 전투가 남아 있으면 리더 효과(후방 보급)를 마지막 라운드 끝에 적용하고 리더 위에 띄운다
            string afterEffects = "";
            if (sim.Result == BattleResult.AllyWin && squad.AliveCount > 0 && (battleIndex + 1 < wave.battles.Length || (Siege != null && Siege.GatesLeft > 1)))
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

            // 보스 테스트: 이기든 지든 결과 한 줄만 보여주고 바로 메인 화면으로 (보상 · 경험치 · 기록 없음)
            if (IsBossTest)
            {
                SetRoundText("");
                bool won = sim.Result == BattleResult.AllyWin && squad.AliveCount > 0;
                yield return Say((won ? $"승리했다!  ({sim.Round}라운드)" : $"부대가 전멸했다…  ({sim.Round}라운드)") + "\n보스 테스트라 얻는 것은 없다. 메인 화면으로 돌아간다.", true);
                OnClickMainMenu();
                yield break;
            }

            if (sim.Result != BattleResult.AllyWin || squad.AliveCount == 0)
            {
                SetRoundText("");
                if (RunState.InPr)
                {
                    // PR 모드: 전멸 = 게임 오버 → 메인 화면
                    var pr = RunState.Pr;
                    // 회유한 유닛 해금 · 공적 · 병법서는 전멸해도 남는다. 얻은 것은 메인 화면 요약 창에서 보여준다 (12-21)
                    pr.SaveToMeta(false, pr.GlobalBattleNumber(battleIndex));
                    yield return Say($"부대가 전멸했다…\nPR 게임 오버 (전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}에서 쓰러짐)", true);
                    ShowButtons(false, true);
                }
                else if (Siege != null) yield return GateLost();
                else if (RunState.InCampaign)
                {
                    // 전멸 = 지도로 퇴각 (이번 웨이브에서 얻은 것을 잃고 리더 상처 +1, 3개면 게임 오버) → 결과 화면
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
                foreach (var u in sim.withdrawn) fought.Add(u.member); // 교대로 물러난 유닛도 싸운 것으로
                int e = camp.BattleExp;
                camp.GiveExp(squad, e, fought);
                if (battleIndex + 1 >= wave.battles.Length) camp.GiveExp(squad, camp.WaveClearExp, fought); // 완료 보너스
                lootText = $"\n전리품: 군자금 +{g} (모은 전리품 {camp.waveLootGold})" + (e > 0 ? $" · 경험치 +{e}" : "");
            }

            if (RunState.InPr)
            {
                yield return PrAfterWin(afterEffects);
                yield break;
            }

            // 캠페인: 전투마다 보상 카드 3장 중 1장 (12-25). 마지막 전투 뒤에도 고른 다음 웨이브 결과로
            if (RunState.InCampaign)
            {
                yield return Say("승리했다!" + lootText + afterEffects, true);
                bool bossWon = wave.battles[battleIndex].isBoss;
                bool lastBattle = battleIndex + 1 >= wave.battles.Length;
                yield return PickReward(RunState.Campaign, RunState.Campaign.RollRewards(bossWon, lastBattle, rng));
            }

            battleIndex++;
            if (Siege != null)
            {
                yield return GateWon();
                yield break;
            }
            if (battleIndex >= wave.battles.Length)
            {
                string clear = string.IsNullOrEmpty(wave.clearText) ? "웨이브를 돌파했다!" : wave.clearText;
                if (RunState.InCampaign)
                {
                    yield return Say(clear, true);
                    // 전리품 + 완료 보너스 · 수비 · 땅 · 회복소 · 리더 상처 반영 → 결과 화면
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

            if (!RunState.InCampaign) yield return Say("승리했다!" + afterEffects, true);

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
            yield return PickReward(pr, pr.RollRewards(battleNo, bossBattle, rng));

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
            CarriedMorale = BattleSimulator.MoraleMax; // 새 구간: 사기 다시 가득
            if (background != null && next.background != null) background.SetSprite(next.background);
            if (!string.IsNullOrEmpty(next.introText)) yield return Say(next.introText, true);
            yield return MarchToNext();
        }

        /// <summary>전투 뒤 보상 카드 고르기 (3장 중 1장, GDD 20장, PR · 캠페인). 화면 안의 [가방]으로 아이템도 쓸 수 있다.</summary>
        private IEnumerator PickReward(RunItems run, List<RewardOption> options)
        {
            if (rewardPanel == null || options.Count == 0) yield break;
            rewardPanel.OpenBag = bagPanel == null ? (System.Action)null
                : () => bagPanel.Open(run, squad, () => { StartCoroutine(RefillAllies(0.4f)); rewardPanel.OnBagClosed(); });
            if (speakerPortrait != null) speakerPortrait.Hide();
            ShowDialogBox(false);
            yield return rewardPanel.Run(run, options, "하나를 고르세요");
            ShowDialogBox(true);
            if (!string.IsNullOrEmpty(rewardPanel.Result)) yield return Say(rewardPanel.Result, true);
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
            foreach (var u in sim.withdrawn) u.member.hpRatio = Mathf.Clamp01(u.HpRatio); // 교대로 물러난 유닛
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
                m.hpRatio = Mathf.Min(1f, m.hpRatio + e.percent / 100f * HealFactor);
                healed++;
            }
            return healed > 0 ? $"\n[{e.effectName}] 대기 중인 유닛 {healed}명의 HP가 {Mathf.RoundToInt(e.percent * HealFactor)}% 회복됐다." : "";
        }

        // ─────────────────────────────────────────────────────
        // 연출
        // ─────────────────────────────────────────────────────

        /// <summary>칸들의 유닛이 offset 만큼 떨어진 곳에서 걸어 들어온다. scroll = 그동안 배경도 흐름.</summary>
        private IEnumerator WalkIn(UnitSlotView[] slots, Vector3 offset, float seconds, bool scroll)
        {
            if (scroll) ShowEmptyFloors(false);
            if (scroll && background != null) background.scrolling = true;
            foreach (var v in slots)
                if (v != null && v.Unit != null) StartCoroutine(v.WalkIn(offset, seconds));
            yield return new WaitForSeconds(seconds);
            if (scroll && background != null) background.scrolling = false;
            if (scroll) ShowEmptyFloors(true);
        }

        /// <summary>제자리 걸음 + 배경 흐름 = 행군.</summary>
        private IEnumerator March(float seconds)
        {
            foreach (var v in allySlots) if (v != null && v.Unit != null) v.SetWalking(true);
            ShowEmptyFloors(false);
            if (background != null) background.scrolling = true;
            yield return new WaitForSeconds(seconds);
            if (background != null) background.scrolling = false;
            foreach (var v in allySlots) if (v != null && v.Unit != null) v.SetWalking(false);
            ShowEmptyFloors(true);
        }

        /// <summary>빈 칸의 바닥 그림자: 배경이 흐르는 동안은 숨긴다 (제자리에 떠 있는 것처럼 보이지 않게).</summary>
        private void ShowEmptyFloors(bool on)
        {
            foreach (var slots in new[] { allySlots, enemySlots })
                foreach (var v in slots) if (v != null) v.ShowEmptyFloor(on);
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
            if (comboPreviewButton != null) comboPreviewButton.interactable = CanPreviewCombo;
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
            if (formationView != null && formationView.gameObject.activeSelf)
            {
                if (kb.fKey.wasPressedThisFrame) formationView.OnClickBack(); // 전투 전에도 F로 열고 닫는다 (12-24)
                return;
            }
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
                if (kb.fKey.wasPressedThisFrame) { OnClickFormation(); return; } // F: 편성 (12-24)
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
                    else if (b == testWinButton) OnClickTestWin();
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
            if (testWinButton != null && testWinButton.gameObject.activeSelf) list.Add(testWinButton);
            if (retreatButton != null && retreatButton.gameObject.activeSelf) list.Add(retreatButton);
            if (bagButton != null && bagButton.gameObject.activeSelf) list.Add(bagButton);
            list.Add(formationButton);
            list.Add(battleButton);
            return list;
        }

        private void UpdateChoiceCursor()
        {
            var list = ChoiceList();
            var on = list[Mathf.Clamp(choiceCursor, 0, list.Count - 1)];
            if (battleCursor != null) battleCursor.enabled = on == battleButton;
            if (formationCursor != null) formationCursor.enabled = on == formationButton;
            if (retreatCursor != null) retreatCursor.enabled = on == retreatButton;
            if (testWinCursor != null) testWinCursor.enabled = on == testWinButton;
            if (lootCursor != null) lootCursor.enabled = on == lootButton;
            if (bagCursor != null) bagCursor.enabled = on == bagButton;
        }

        private void ShowButtons(bool choice, bool mainMenu, bool map = false)
        {
            if (choiceButtons != null) choiceButtons.SetActive(choice);
            // [퇴각]: 천하 지도에서 왔으면 전투 전에 늘, [전리품]: 1번 이상 이긴 뒤
            if (retreatButton != null) retreatButton.gameObject.SetActive(choice && CanRetreat);
            if (testWinButton != null) testWinButton.gameObject.SetActive(choice && CanRetreat);
            if (lootButton != null) lootButton.gameObject.SetActive(choice && CanRetreat && battleIndex > 0);
            if (bagButton != null) bagButton.gameObject.SetActive(choice && RunState.Items != null && !IsBossTest); // [가방]: PR · 캠페인 (보스 테스트는 빈 가방이라 숨김)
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
            // 편성 보기는 늘 보이고, 수동 모드에서 기술을 고르는 동안만 눌린다 (Update의 CanViewFormation)
            if (battleFormationButton != null) battleFormationButton.gameObject.SetActive(formationView != null);
            if (battleTestLabel != null) battleTestLabel.text = battleTestPanel != null && battleTestPanel.activeSelf ? "테스트 닫기" : "테스트";
        }

        /// <summary>명령 칸 (전투 기록 자리)에서 고를 때까지 기다린다. 고른 뒤에는 연출이 끝날 때까지 어둡게 잠긴다.</summary>
        private IEnumerator ChooseCommand(BattleUnit actor)
        {
            if (logRoot != null) logRoot.SetActive(false);
            // 회유 (GDD 19장): PR 모드 · 캠페인, 아군 리더 차례에만 [회유]
            commandPanel.PersuadeAllowed = RunState.Items != null && talkPanel != null && actor != null && actor.team == Team.Ally && actor.IsLeader;
            // 교대 (GDD 5.2.2): 리더가 아닌 아군만. 지금 대기 칸에 있고 이번 전투에 안 나온 유닛이 후보
            commandPanel.SwapBench = actor != null && actor.member != null && !actor.IsLeader ? SwapCandidates() : null;
            yield return commandPanel.Choose(sim, actor, views);
            if (!BattleMode.Manual) ShowCommandArea(); // 고르는 중에 자동으로 바꿨으면 전투 기록으로
        }

        private List<SquadMember> SwapCandidates()
        {
            var list = new List<SquadMember>();
            foreach (var m in bench)
                if (m.CanFight && !m.IsLeader && SquadState.IsReserve(SlotOf(m)) && !sim.HasFought(m)) list.Add(m);
            return list;
        }

        /// <summary>이 부대원이 있는 부대 칸 (없으면 -1).</summary>
        private int SlotOf(SquadMember m) => System.Array.IndexOf(squad.slots, m);

        /// <summary>교대: 부대 칸도 서로 바꾸고 (전투가 끝나도 그대로) 결과를 재생한다.</summary>
        private IEnumerator Swap(BattleUnit leaving, SquadMember incoming)
        {
            int a = SlotOf(leaving.member), b = SlotOf(incoming);
            var events = sim.Swap(incoming);
            if (events.Count > 0 && a >= 0 && b >= 0)
            {
                squad.slots[a] = incoming;
                squad.slots[b] = leaving.member;
            }
            yield return Player.PlayEvents(events);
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
                if (pr.bossTest) return "<color=#aaaaaa>보스 테스트 (얻는 것 없음)</color>";
                return $"PR 모드  ·  전투 {pr.GlobalBattleNumber(battleIndex)} / {pr.TotalBattles}  ({pr.SegmentName})\n"
                    + $"공적 {pr.merit}\n"
                    + $"<color=#aaaaaa>이기면 공적 +{PrRun.NormalBattleMerit} (보스 +{PrRun.BossBattleMerit} · 병법서 1권, 강해진 보스는 더 많이)</color>";
            }
            if (!RunState.InCampaign) return "<color=#aaaaaa>천하 지도에서 출진하면 전투마다 전리품이 쌓인다.</color>";
            var c = RunState.Campaign;
            string books = ClearBooksText(c);
            return $"군자금 {c.waveLootGold} · {CampaignProgress.BookLine(c.waveBooks)}  <color=#aaaaaa>(전투 {c.waveBattlesWon} / {(c.assault != null ? c.assault.gates.Count : wave.battles.Length)} 승리)</color>\n"
                + $"이 전투를 이기면 군자금 +{c.BattleGold}{(c.attackingRoute != null && c.attackingRoute.noCards ? "" : $" · 보상 카드 1장")}\n"
                + $"<color=#aaaaaa>끝까지 이기면 군자금 +{c.ClearGold}" + (books != "" ? " · " + books : "") + "</color>";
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
                    SetRoundText = SetRoundText,
                    OnBattleEnd = e => SetRoundText(e.message.TrimStart('■', ' ')),
                    GimmickCutIn = GimmickCutIn,
                    GimmickBanner = gimmickBanner,
                    Lines = intentLines,
                    Morale = moraleBar,
                    TurnBar = turnOrderBar,
                    Command = commandPanel,
                    Choose = ChooseCommand,
                    Persuade = Persuade,
                    Swap = Swap,
                };
                return player;
            }
        }

        private IEnumerator PlayRoundSteps() { Player.Sim = sim; yield return Player.PlayRoundSteps(); }

        /// <summary>
        /// 회유 (GDD 19장, PR 모드 · 캠페인): 리더가 기병처럼 달려가 → 적이 성격에 맞는 질문 1개, 답 3개 중 하나 (±25%p)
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
            int slot = RunState.Items != null ? RunState.Items.FreeSlotFor(target.data) : -1;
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
            if (success && RunState.Items != null)
            {
                string leaving = "";
                if (!hasRoom && swapPanel != null)
                {
                    yield return swapPanel.Choose(target, squad);
                    slot = swapPanel.PickedSlot;
                    if (slot >= 0 && !squad.IsEmpty(slot)) leaving = squad.slots[slot].data.unitName;
                }
                var m = RunState.Items.Recruit(target.data, Persuasion.LevelOf(target), target.HpRatio, slot, rng);
                if (m == null)
                {
                    line = persuadeTalk != null && !string.IsNullOrEmpty(persuadeTalk.fullLine) ? persuadeTalk.fullLine : "그럼 이만 물러가겠다.";
                    if (talked)
                    {
                        talkPanel.Open(target);
                        yield return talkPanel.Say($"{target.data.unitName}: \"{line}\"", RunState.InPr ? "<color=#aaaaaa>돌려보냈다. 해금되지 않는다.</color>" : "<color=#aaaaaa>돌려보냈다.</color>");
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
