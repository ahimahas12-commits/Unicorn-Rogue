using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 메인 화면.
    ///   왼쪽 = 유닛 상세, 가운데 = 유닛 목록 (리더 / 일반 유닛, 고르고 "추가"), 오른쪽 = 고른 유닛 (출진 6 + 대기 4) + [캠페인] [PR].
    ///   리더를 먼저 1명 골라야 일반 유닛을 추가할 수 있다.
    ///   잠긴 장수는 검은 실루엣 + 여는 조건. 일반 유닛은 고른 리더의 세력 이야기에서 얻은 것만 (기본 유닛 셋은 누구나, 12-23).
    ///   숙련도 · 공적 상점은 조건을 채우면 하나씩 열린다 (MetaProgress).
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 보이기/숨기기와 내용만 바꾼다.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public UnitDetailView detailView;
        [Tooltip("리더 / 일반 유닛 칸 (해금한 유닛만 보인다). 인덱스 = units 순서")]
        public UnitListCell[] listCells;
        [Tooltip("테스트 유닛 칸 (아직 해금 안 한 유닛, 시험용). 인덱스 = units 순서")]
        public UnitListCell[] testCells;
        [Tooltip("0~5 = 출진 줄, 6~9 = 대기 줄")]
        public SquadRowView[] squadRows = new SquadRowView[SquadState.TotalSlots];
        public Text battleCountText;
        public Text reserveCountText;
        [Tooltip("가진 재화 한 줄 (공적 · 병법서, 유닛 목록 맨 위, 12-21)")]
        public Text currencyText;
        [Tooltip("캠페인 모드 (천하 지도, 처음부터 열림)")]
        public Button campaignButton;
        public Text campaignButtonText;
        [Tooltip("PR 모드 (전투 집중 시험 모드): 바로 전투로")]
        public Button prButton;
        public FormationView formationView;
        [Tooltip("해금 알림 창 (PR에서 처음 회유한 유닛, GDD 21장)")]
        public UnlockPopup unlockPopup;
        [Tooltip("지난 한 판 요약 창 (PR이 끝나고 돌아왔을 때, 12-21)")]
        public RunSummaryPanel runSummaryPanel;
        [Tooltip("숙련도 창 (병법서로 올리기, GDD 21장 ③)")]
        public MasteryPanel masteryPanel;
        [Tooltip("유닛 상세의 [숙련도 N/5] 버튼")]
        public Button masteryButton;
        public Text masteryButtonText;
        [Tooltip("공적 상점 창과 여는 버튼 (산적두목을 처음 잡으면 보임)")]
        public ShopPanel shopPanel;
        [Tooltip("[PR]을 누르면 뜨는 구간 고르기 창 (12-23, 시험용)")]
        public StagePickPanel stagePanel;
        [Tooltip("저장이 있을 때 [캠페인]을 누르면 뜨는 창: 이어하기 · 새로 시작 (12-25)")]
        public CampaignMenuPanel campaignPanel;
        public Button shopButton;
        [Tooltip("테스트 창 (12-23: 메인 화면의 테스트 버튼을 모은 곳)")]
        public GameObject testPanel;
        [Tooltip("일반 유닛 제목 옆 안내 (리더를 먼저 고르세요)")]
        public Text unitHintText;
        [Tooltip("테스트 스위치: 모든 스킬 열기")]
        public Button skillTestButton;
        public Text skillTestText;
        [Tooltip("테스트 스위치: 한 판을 시작할 때 특성 3개 모두")]
        public Button traitTestButton;
        public Text traitTestText;
        public Button bossTestButton;
        public Text bossTestText;
        [Tooltip("테스트 스위치: 보스를 이긴 횟수 (기록대로 / 0 / 2 / 5번)")]
        public Button bossStepTestButton;
        public Text bossStepTestText;
        [Tooltip("테스트 스위치: 모두 초기화 (모든 기록)")]
        public Button resetTestButton;
        public Text resetTestText;
        [Tooltip("테스트: 다음 장수를 클리어한 것으로")]
        public Button clearTestButton;
        public Text clearTestText;

        [Header("테스트용 (인스펙터에서 바꿔도 씬을 다시 만들 때 유지)")]
        [Tooltip("목록에 보일 유닛. 순서 = 목록 칸 순서 (바꾸면 3번 메뉴 다시 실행)")]
        public UnitData[] units;
        [Tooltip("천하 지도 구성 (2번 → 3번 메뉴가 채움)")]
        public CampaignData campaign;
        [Tooltip("테스트: 메인 화면이 열릴 때 미리 넣어 둘 부대 (0~2 전열 위→아래, 3~5 후열, 6~9 대기). 비우면 빈 부대")]
        public UnitData[] startSquad = new UnitData[SquadState.TotalSlots];
        [Tooltip("새로 넣는 유닛의 레벨 (저장 기능이 생기기 전 임시)")]
        [Range(1, SquadMember.MaxLevel)] public int previewLevel = 1;
        [Tooltip("새로 넣는 유닛의 경험치 비율 (임시)")]
        [Range(0f, 1f)] public float previewExp = 0f;

        public SquadState Squad { get; } = new SquadState();

        private int listSelected = -1;
        private bool listFromTest; // 고른 칸이 테스트 유닛 칸인가 (잠긴 장수도 테스트 칸에서는 쓸 수 있다)
        private int rowSelected = -1;
        private readonly int[] rowSlot = new int[SquadState.TotalSlots];
        private bool resetArmed; // 모두 초기화: 한 번 더 눌러야 실행
        private UnitData shownData; // 지금 왼쪽 상세에 보이는 유닛 (숙련도 버튼 대상)

        private void Start()
        {
            RunState.Clear(); // 메인 화면으로 돌아오면 한 판 끝
            MetaProgress.Load();
            for (int i = 0; i < listCells.Length; i++)
                listCells[i].Bind(units != null && i < units.Length ? units[i] : null);
            if (testCells != null)
                for (int i = 0; i < testCells.Length; i++)
                    if (testCells[i] != null) testCells[i].Bind(units != null && i < units.Length ? units[i] : null);
            if (formationView != null) formationView.gameObject.SetActive(false);
            if (testPanel != null) testPanel.SetActive(false);
            if (shopPanel != null) shopPanel.gameObject.SetActive(false);
            if (stagePanel != null) stagePanel.gameObject.SetActive(false);
            if (campaignPanel != null) campaignPanel.gameObject.SetActive(false);
            FillStartSquad();

            if (units != null && units.Length > 0) OnClickListUnit(Mathf.Max(0, System.Array.FindIndex(units, u => MetaProgress.IsUnlocked(u, StoryFaction))));
            else { detailView.Show(null, 1, 0f); RefreshAll(); }
            // 지난 한 판 요약 → 해금 알림 순서 (12-21)
            var last = MetaProgress.LastRun;
            MetaProgress.LastRun = null;
            if (last != null && runSummaryPanel != null) runSummaryPanel.Show(last, ShowPendingUnlocks);
            else ShowPendingUnlocks();
        }

        /// <summary>새로 열린 유닛 · 장수 · 기능을 알림 창으로 하나씩 (목록에는 이미 들어가 있다).</summary>
        private void ShowPendingUnlocks()
        {
            var list = new System.Collections.Generic.List<UnlockNotice>(MetaProgress.Pending);
            MetaProgress.Pending.Clear();
            if (unlockPopup == null) { RefreshAll(); return; }
            if (list.Count == 0) { unlockPopup.gameObject.SetActive(false); return; }
            unlockPopup.Show(list, FindUnit, RefreshAll);
        }

        /// <summary>에셋 이름으로 유닛 찾기 (목록에 있는 것 중).</summary>
        private UnitData FindUnit(string assetName) =>
            units != null ? System.Array.Find(units, u => u != null && u.name == assetName) : null;

        /// <summary>지금 고른 리더의 세력 (일반 유닛 목록의 기준). 리더가 없으면 유비.</summary>
        private Faction StoryFaction => Squad.HasLeader ? Squad.slots[Squad.LeaderSlot].data.faction : Faction.Shu;

        /// <summary>잠긴 장수를 여는 조건 글 ("곽준으로 클리어").</summary>
        private string LeaderCondition(UnitData leader)
        {
            var need = FindUnit(MetaProgress.LeaderNeed(leader));
            return need != null ? $"{need.unitName}{Ro(need.unitName)} 클리어" : "";
        }

        /// <summary>'으로' / '로' (받침이 없거나 ㄹ이면 '로').</summary>
        private static string Ro(string word)
        {
            char c = string.IsNullOrEmpty(word) ? ' ' : word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return "로";
            int last = (c - 0xAC00) % 28;
            return last == 0 || last == 8 ? "로" : "으로";
        }

        /// <summary>테스트: 미리 정한 시작 부대를 넣는다 (곽준 + 경보병 1 + 의용궁병 2, 3번 메뉴가 채움).</summary>
        private void FillStartSquad()
        {
            // 보스 테스트에서 돌아왔으면 짜 두었던 부대 그대로 (12-24)
            var kept = RunState.MenuSquad;
            RunState.MenuSquad = null;
            if (kept != null)
            {
                for (int i = 0; i < SquadState.TotalSlots; i++) Squad.slots[i] = kept.slots[i];
                return;
            }
            if (startSquad == null) return;
            for (int i = 0; i < SquadState.BattleSlots && i < startSquad.Length; i++)
                if (startSquad[i] != null && Squad.IsEmpty(i) && Squad.Count < MetaProgress.StartUnits)
                    Squad.slots[i] = new SquadMember(startSquad[i], previewLevel, Mathf.RoundToInt(previewExp * SquadMember.ExpToNext));
        }

        // ── 가운데 목록 ──

        public void OnClickListUnit(int index) => SelectUnit(index, false);

        /// <summary>테스트 유닛 칸을 눌렀을 때.</summary>
        public void OnClickTestUnit(int index) => SelectUnit(index, true);

        private void SelectUnit(int index, bool fromTest)
        {
            if (units == null || index < 0 || index >= units.Length) return;
            listSelected = index;
            listFromTest = fromTest;
            rowSelected = -1;
            resetArmed = false;
            shownData = units[index];
            RedrawDetail();
            RefreshAll();
        }

        /// <summary>목록에서 고른 것이 잠긴 장수의 실루엣인가.</summary>
        private bool ShowingLocked => listSelected >= 0 && !listFromTest && units != null && listSelected < units.Length
            && MetaProgress.IsPlayableLeader(units[listSelected]) && !MetaProgress.IsUnlocked(units[listSelected], StoryFaction);

        public void OnClickAdd()
        {
            if (listSelected < 0 || !CanAdd(units[listSelected], listFromTest)) return;
            var data = units[listSelected];
            if (data.isLeader) DropOtherFactionUnits(data.faction);
            Squad.Add(new SquadMember(data, previewLevel, Mathf.RoundToInt(previewExp * SquadMember.ExpToNext)));
            RefreshAll();
        }

        /// <summary>리더가 바뀌면 다른 세력 이야기에서 얻은 유닛은 부대에서 뺀다 (테스트로 넣은, 아직 얻지 않은 유닛은 그대로).</summary>
        private void DropOtherFactionUnits(Faction story)
        {
            for (int i = 0; i < SquadState.TotalSlots; i++)
                if (!Squad.IsEmpty(i) && !Squad.slots[i].IsLeader
                    && !MetaProgress.IsUnlocked(Squad.slots[i].data, story) && MetaProgress.IsUnlockedAnywhere(Squad.slots[i].data))
                    Squad.Remove(i);
        }

        /// <summary>리더는 1명만, 일반 유닛은 리더를 고른 뒤에만. 잠긴 것은 테스트 칸에서만.</summary>
        private bool CanAdd(UnitData data, bool fromTest)
        {
            if (data == null || Squad.Count >= MetaProgress.StartUnits) return false; // 시작 인원 (리더 포함 4명, 상점에서 6명까지). 대기 칸은 회유로만 채운다
            if (!fromTest && !MetaProgress.IsUnlocked(data, StoryFaction)) return false;
            return data.isLeader ? !Squad.HasLeader : Squad.HasLeader;
        }

        // ── 오른쪽 선택 목록 ──

        public void OnClickSquadRow(int row)
        {
            int slot = row >= 0 && row < rowSlot.Length ? rowSlot[row] : -1;
            if (slot < 0) return;
            rowSelected = row;
            listSelected = -1;
            var m = Squad.slots[slot];
            shownData = m.data;
            detailView.Show(m.data, m.level, m.ExpRatio);
            RefreshAll();
        }

        public void OnClickRemove()
        {
            int slot = rowSelected >= 0 ? rowSlot[rowSelected] : -1;
            if (slot >= 0) Squad.Remove(slot);
            rowSelected = -1;
            RefreshAll();
        }

        // ── 테스트 창 (12-23) ──

        public void OnClickTestOpen()
        {
            if (testPanel == null) return;
            resetArmed = false;
            testPanel.transform.SetAsLastSibling();
            testPanel.SetActive(true);
            RefreshAll();
        }

        public void OnClickTestClose()
        {
            resetArmed = false;
            if (testPanel != null) testPanel.SetActive(false);
            RefreshAll();
            ShowPendingUnlocks(); // 테스트로 연 것도 실제처럼 알림을 보여준다
        }

        /// <summary>테스트: 공적 +50, 병법서 계열마다 +5.</summary>
        public void OnClickTestGive()
        {
            MetaProgress.AddMerit(50);
            foreach (var c in new[] { ClassType.Infantry, ClassType.Archer, ClassType.Cavalry }) MetaProgress.AddBooks(c, 5);
            RefreshAll();
        }

        /// <summary>테스트: 아직 클리어하지 않은 첫 장수를 클리어한 것으로 (산적두목 격파 · 한 판 완료도 함께 기록).</summary>
        public void OnClickTestClear()
        {
            string next = NextUncleared();
            if (next == null) return;
            if (!MetaProgress.MasteryOpen) MetaProgress.RecordRun();
            if (!MetaProgress.ShopOpen) MetaProgress.AddBossKill(MetaProgress.ShopNeedBoss);
            MetaProgress.RecordClear(next);
            RefreshAll();
        }

        private static string NextUncleared()
        {
            foreach (var l in MetaProgress.Leaders) if (!MetaProgress.IsCleared(l.leader)) return l.leader;
            return null;
        }

        // ── 공적 상점 ──

        public void OnClickShop()
        {
            if (shopPanel != null && MetaProgress.ShopOpen) shopPanel.Open(RefreshAll);
        }

        /// <summary>모든 유닛의 액티브 · 패시브를 레벨과 상관없이 고를 수 있게 켜고 끈다.</summary>
        public void OnClickSkillTest()
        {
            SquadMember.TestUnlockAllSkills = !SquadMember.TestUnlockAllSkills;
            for (int s = 0; s < SquadState.TotalSlots; s++)
                if (!Squad.IsEmpty(s)) Squad.slots[s].ClampToLearned();

            RedrawDetail();
            RefreshAll();
        }

        /// <summary>켜두면 천하 지도로 들어갈 때 모든 유닛이 특성 3개를 받는다 (끄면 레벨만큼: Lv5 · 10 · 15).</summary>
        public void OnClickTraitTest()
        {
            SquadMember.TestUnlockAllTraits = !SquadMember.TestUnlockAllTraits;
            RefreshAll();
        }

        /// <summary>켜두면 보스전이 각성 편성(6명, 정예 · 호표기)으로 나온다.</summary>
        public void OnClickBossTest()
        {
            BossAwakening.TestAwakened = !BossAwakening.TestAwakened;
            RefreshAll();
        }

        /// <summary>테스트: 모든 보스를 이긴 횟수를 기록대로 → 0번 → 2번 → 5번으로 바꿔 본다 (BossGrowth).</summary>
        public void OnClickBossStepTest()
        {
            BossGrowth.TestStep = BossGrowth.TestStep >= BossGrowth.MaxStep ? -1 : BossGrowth.TestStep + 1;
            RefreshAll();
        }

        /// <summary>목록 칸 [수련] (12-21) → 그 칸 유닛의 숙련도 창.</summary>
        public void OnClickListMastery()
        {
            if (units == null || listSelected < 0 || listSelected >= units.Length) return;
            OpenMastery(units[listSelected]);
        }

        /// <summary>[숙련도 N/5] → 지금 상세에 보이는 유닛의 숙련도 창.</summary>
        public void OnClickMastery() => OpenMastery(shownData);

        private void OpenMastery(UnitData data)
        {
            if (masteryPanel == null || data == null || !MetaProgress.MasteryOpen) return;
            masteryPanel.Open(data, () =>
            {
                RedrawDetail();
                RefreshAll();
            });
        }

        /// <summary>지금 보고 있는 유닛 상세를 다시 그린다 (숙련도 · 스위치가 바뀌었을 때).</summary>
        private void RedrawDetail()
        {
            int slot = rowSelected >= 0 ? rowSlot[rowSelected] : -1;
            if (slot >= 0 && !Squad.IsEmpty(slot)) detailView.Show(Squad.slots[slot].data, Squad.slots[slot].level, Squad.slots[slot].ExpRatio);
            else if (ShowingLocked) detailView.ShowLocked(units[listSelected], LeaderCondition(units[listSelected]));
            else if (units != null && listSelected >= 0 && listSelected < units.Length) detailView.Show(units[listSelected], previewLevel, previewExp);
        }

        /// <summary>테스트: 모든 기록을 처음 상태로. 실수 방지로 두 번 눌러야 실행.</summary>
        public void OnClickResetTest()
        {
            if (!resetArmed) { resetArmed = true; RefreshAll(); return; }
            resetArmed = false;
            MetaProgress.ResetAll();
            for (int s = SquadState.TotalSlots - 1; s >= 0 && Squad.Count > MetaProgress.StartUnits; s--)
                if (!Squad.IsEmpty(s) && !Squad.slots[s].IsLeader) Squad.Remove(s); // 늘린 시작 인원도 처음으로
            Debug.Log("[MainMenu] 테스트: 모두 초기화");
            for (int s = 0; s < SquadState.TotalSlots; s++)
                if (!Squad.IsEmpty(s)) Squad.slots[s].ClampToLearned();
            RedrawDetail();
            RefreshAll();
        }

        // ── 편성 · 시작 ──

        /// <summary>시작할 수 있나: 리더가 있고 출진 칸에 싸울 유닛이 있다.</summary>
        private bool CanStart => Squad.HasLeader && Squad.AliveBattleCount > 0;

        /// <summary>캠페인을 시작할 수 있나: 리더 포함 4명까지 (PR 상점에서 늘린 시작 인원은 쓰지 않는다, 12-25).</summary>
        private bool CanStartCampaign => CanStart && Squad.Count <= MetaProgress.BaseStartUnits;

        /// <summary>[캠페인] (12-25: 처음부터 열려 있음): 저장이 없으면 지금 부대로 바로 시작, 있으면 이어하기 · 새로 시작을 고른다.</summary>
        public void OnClickCampaign()
        {
            if (campaign == null)
            {
                Debug.LogError("[MainMenu] 천하 지도 데이터가 없습니다. 2번 → 3번 메뉴를 다시 실행하세요.");
                return;
            }
            if (!CampaignSave.Exists || campaignPanel == null)
            {
                StartNewCampaign();
                return;
            }
            bool ok = CampaignSave.TryLoad(campaign, FindUnit, out var squad, out var progress);
            campaignPanel.Open(ok ? SaveInfo(squad, progress) : null, CanStartCampaign,
                CanStartCampaign ? $"지금 고른 부대 {Squad.Count}명으로 처음부터" : !CanStart ? "리더와 출진할 유닛을 먼저 고르세요" : $"리더 포함 {MetaProgress.BaseStartUnits}명까지만 데려갈 수 있습니다",
                () =>
                {
                    RunState.ResumeCampaign(squad, progress);
                    SceneManager.LoadScene(RunState.MapSceneName);
                }, StartNewCampaign);
        }

        private void StartNewCampaign()
        {
            if (!CanStartCampaign) return;
            Squad.RollTraitsForRun(); // 캠페인 시작: 특성을 뽑는다
            RunState.BeginCampaign(Squad, campaign);
            RunState.Campaign.autosave = true; // 지도에 들어가면 저장 (예전 저장을 덮어쓴다)
            SceneManager.LoadScene(RunState.MapSceneName);
        }

        /// <summary>저장 요약: 리더 · 인원 · 턴 · 군자금 / 신야 산적 상태.</summary>
        private static string SaveInfo(SquadState squad, CampaignProgress c)
        {
            var leader = squad.slots[squad.LeaderSlot];
            string home = c.HomeLine();
            return $"{leader.data.unitName} Lv.{leader.level} · {(c.squads.Count > 1 ? $"부대 {c.squads.Count}개" : $"부대 {squad.Count}명")} · {c.turn}턴 · 군자금 {c.gold}" + (home != "" ? "\n" + home : "");
        }

        /// <summary>[PR] → 고른 리더의 이야기 전투로 (GDD 19장). 지금은 유비 편 하나.</summary>
        public void OnClickPr()
        {
            if (!CanStart) return;
            var story = PrStoryFor(StoryFaction);
            if (story == null)
            {
                Debug.LogError("[MainMenu] PR: 이야기 데이터가 없습니다. 2번 → 3번 메뉴를 다시 실행하세요.");
                return;
            }
            if (stagePanel != null) stagePanel.Open(story, Squad.BattleCount, i => StartPr(story, i), i => StartBossTest(story, i));
            else StartPr(story, 0);
        }

        /// <summary>
        /// 고른 구간부터 시작. 첫 구간 = 내가 고른 부대, 뒤 구간 = 고른 리더 + 쓸 수 있는 유닛으로 만든 자동 부대 (그 구간의 기대 인원 · 레벨).
        /// </summary>
        private void StartPr(PrStory story, int stage)
        {
            var squad = Squad;
            if (stage > 0)
            {
                var usable = new System.Collections.Generic.List<UnitData>();
                foreach (var u in units)
                    if (u != null && !u.isLeader && MetaProgress.IsUnlocked(u, StoryFaction)) usable.Add(u);
                squad = PrTestSquad.Build(Squad.slots[Squad.LeaderSlot].data, usable, story.stages[stage].allyCount,
                    PrTestSquad.StageLevel(stage), MetaProgress.ReserveSlots, new System.Random());
            }
            else squad.RollTraitsForRun(); // 한 판 시작: 특성을 뽑는다
            squad.reserveOpen = MetaProgress.ReserveSlots;
            RunState.BeginPr(squad, story, stage);
            SceneManager.LoadScene(RunState.WaveSceneName);
        }

        /// <summary>보스만 테스트 (12-24, 시험용): 지금 부대의 사본을 그 보스를 만날 때의 예상 레벨로 키워 보스전 하나만 한다.</summary>
        private void StartBossTest(PrStory story, int stage)
        {
            Squad.reserveOpen = MetaProgress.ReserveSlots;
            RunState.BeginBossTest(PrTestSquad.RaisedCopy(Squad, PrTestSquad.BossLevel(stage), new System.Random()), Squad, story, stage);
            SceneManager.LoadScene(RunState.WaveSceneName);
        }

        /// <summary>그 세력의 이야기. 아직 없으면 (테스트로 고른 다른 세력 장수) 첫 이야기.</summary>
        private PrStory PrStoryFor(Faction faction)
        {
            PrStory first = null;
            if (campaign != null && campaign.prStories != null)
                foreach (var st in campaign.prStories)
                {
                    if (!PrRun.IsPlayable(st)) continue;
                    if (st.faction == faction) return st;
                    if (first == null) first = st;
                }
            return first;
        }

        // ── 화면 갱신 ──

        private void RefreshAll()
        {
            // 장수 칸 = 플레이할 수 있는 장수 (잠겼으면 실루엣 + 조건), 일반 칸 = 이 세력에서 쓸 수 있는 유닛, 나머지는 테스트 칸
            var story = StoryFaction;
            for (int i = 0; i < listCells.Length; i++)
            {
                var data = units != null && i < units.Length ? units[i] : null;
                bool unlocked = MetaProgress.IsUnlocked(data, story);
                bool silhouette = !unlocked && MetaProgress.IsPlayableLeader(data);
                bool selected = i == listSelected;
                listCells[i].SetShown(unlocked || silhouette);
                listCells[i].SetLocked(silhouette, silhouette ? LeaderCondition(data) : "");
                listCells[i].SetSelected(selected && !listFromTest, CanAdd(data, false), MetaProgress.MasteryOpen);
                var test = testCells != null && i < testCells.Length ? testCells[i] : null;
                if (test == null) continue;
                test.SetShown(!unlocked);
                test.SetSelected(selected && listFromTest, CanAdd(data, true), MetaProgress.MasteryOpen);
            }
            if (unitHintText != null) unitHintText.gameObject.SetActive(!Squad.HasLeader);

            // 출진 / 대기 칸을 각각 위로 당겨서 보여준다
            for (int r = 0; r < rowSlot.Length; r++) rowSlot[r] = -1;
            int row = 0;
            for (int s = 0; s < SquadState.BattleSlots; s++) if (!Squad.IsEmpty(s)) rowSlot[row++] = s;
            row = SquadState.BattleSlots;
            for (int s = SquadState.BattleSlots; s < SquadState.TotalSlots; s++) if (!Squad.IsEmpty(s)) rowSlot[row++] = s;

            for (int r = 0; r < squadRows.Length; r++)
                squadRows[r].Bind(rowSlot[r] >= 0 ? Squad.slots[rowSlot[r]] : null, r == rowSelected,
                    r < SquadState.BattleSlots ? r >= MetaProgress.StartUnits : r - SquadState.BattleSlots >= MetaProgress.ReserveSlots);

            battleCountText.text = $"시작 부대  {Squad.Count} / {MetaProgress.StartUnits}";
            // 재화 줄 · 공적 상점은 쓸 데가 생긴 뒤에 보인다 (하나씩 열기)
            if (shopButton != null) shopButton.gameObject.SetActive(MetaProgress.ShopOpen);
            if (currencyText != null)
                currencyText.text = !MetaProgress.MasteryOpen && !MetaProgress.ShopOpen ? "" : $"공적 <color=#ffd27a>{MetaProgress.Merit}</color>    "
                    + $"보병서 <color=#9fd0ff>{MetaProgress.Books(ClassType.Infantry)}</color>    궁병서 <color=#9fd0ff>{MetaProgress.Books(ClassType.Archer)}</color>    "
                    + $"기병서 <color=#9fd0ff>{MetaProgress.Books(ClassType.Cavalry)}</color>";
            reserveCountText.text = $"대기 {MetaProgress.ReserveSlots}칸  <size=18>회유로 채움</size>";
            if (campaignButton != null) campaignButton.interactable = CanStartCampaign || CampaignSave.Exists;
            if (campaignButtonText != null)
                campaignButtonText.text = CanStart && !CanStartCampaign && !CampaignSave.Exists ? $"캠페인\n<size=18>{MetaProgress.BaseStartUnits}명까지</size>" : "캠페인";
            if (prButton != null) prButton.interactable = CanStart;

            if (skillTestText != null)
                skillTestText.text = SquadMember.TestUnlockAllSkills ? "스킬 전부 열림  ON" : "스킬 전부 열림  OFF";
            if (skillTestButton != null && skillTestButton.targetGraphic != null)
                skillTestButton.targetGraphic.color = SquadMember.TestUnlockAllSkills ? new Color(0.25f, 0.55f, 0.3f) : new Color(0.32f, 0.33f, 0.4f);
            if (traitTestText != null)
                traitTestText.text = SquadMember.TestUnlockAllTraits ? "특성 전부 열림  ON" : "특성 전부 열림  OFF";
            if (traitTestButton != null && traitTestButton.targetGraphic != null)
                traitTestButton.targetGraphic.color = SquadMember.TestUnlockAllTraits ? new Color(0.25f, 0.55f, 0.3f) : new Color(0.32f, 0.33f, 0.4f);
            if (masteryButton != null) masteryButton.gameObject.SetActive(shownData != null && MetaProgress.MasteryOpen && (rowSelected >= 0 || !ShowingLocked));
            if (clearTestText != null)
            {
                var next = FindUnit(NextUncleared());
                clearTestText.text = next != null ? $"{next.unitName}{Ro(next.unitName)} 클리어한 것으로" : "모든 장수 클리어함";
                if (clearTestButton != null) clearTestButton.interactable = next != null;
            }
            if (masteryButtonText != null && shownData != null)
                masteryButtonText.text = $"숙련도 {MetaProgress.Mastery(shownData)}/{MetaProgress.MaxMastery}";
            if (resetTestText != null)
                resetTestText.text = resetArmed ? "한 번 더 누르면 초기화" : "모두 초기화";
            if (resetTestButton != null && resetTestButton.targetGraphic != null)
                resetTestButton.targetGraphic.color = resetArmed ? new Color(0.75f, 0.25f, 0.2f) : new Color(0.32f, 0.33f, 0.4f);
            int bossStep = BossGrowth.TestStep;
            if (bossStepTestText != null)
                bossStepTestText.text = bossStep < 0 ? "보스 이긴 횟수  기록대로" : $"보스 이긴 횟수  {BossGrowth.KillsForStep[bossStep]}번";
            if (bossStepTestButton != null && bossStepTestButton.targetGraphic != null)
                bossStepTestButton.targetGraphic.color = bossStep >= 0 ? new Color(0.6f, 0.3f, 0.25f) : new Color(0.32f, 0.33f, 0.4f);
            if (bossTestText != null)
                bossTestText.text = BossAwakening.TestAwakened ? "보스 각성  ON" : "보스 각성  OFF";
            if (bossTestButton != null && bossTestButton.targetGraphic != null)
                bossTestButton.targetGraphic.color = BossAwakening.TestAwakened ? new Color(0.6f, 0.3f, 0.25f) : new Color(0.32f, 0.33f, 0.4f);
        }

        private void OnValidate()
        {
            // 플레이 중 인스펙터에서 레벨을 바꾸면 목록에서 고른 유닛 상세에 바로 반영
            if (Application.isPlaying && detailView != null && units != null && listSelected >= 0 && listSelected < units.Length)
                RedrawDetail();
        }
    }
}
