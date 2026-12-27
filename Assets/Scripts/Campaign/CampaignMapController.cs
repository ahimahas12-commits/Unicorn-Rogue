using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도 화면. 한 판의 웨이브와 웨이브 사이에 머무는 곳.
    ///   · 한 턴에 하나 (12-26): 출진 · 쉬기 · 빈 땅 얻기. 셋 다 끝나면 전황 일지가 뜬다
    ///   · 내 땅과 붙은 땅만 칠 수 있다: 정찰 · 공략 중 하나를 골라 출진, 이기면 수비 −1 · −2, 0이 되면 내 땅 (장수가 있으면 장수와 단판)
    ///   · 출진할 부대 고르기: [부대 1] [부대 2] [부대 3] (한 턴에 한 부대만)
    ///   · 화면은 셋 (12-25): 한 번에 할 일 하나만 보인다
    ///     1) 평소: 지도는 전황만 (누를 수 없고 테두리 없음), 오른쪽 정보 뷰는 [회복소] [모병소] [편성] … [쉬기] [출진 준비]
    ///     2) 회복소 · 모병소: 지도 자리에 그 시설, 정보 뷰에는 주인의 그림 · 대사와 [확인] (RecoveryPanel · RecruitPanel)
    ///     3) 출진 준비: 지도에서 땅을 고른다 (고른 땅 = 금색 테두리, 갈 수 있는 땅 = 옅은 테두리). 출진할 부대는 지도 가운데 아래, 정보 뷰에는 그 땅의 정보 · [뒤로] [출진] (빈 땅이면 [땅 얻기])
    ///   · [이벤트] (12-26): 다음에 갈 길을 지도에서 고른다 (EventPanel). 고른 이벤트의 땅만 칠 수 있다
    ///   · 지도: 땅마다 주인의 색 (빈 땅은 회색), 이름 · 남은 수비 · 나와 있는 장수의 얼굴 (MapLandMark)
    ///   · [편성] = 편성 창 (화면 전체. 자리 · 패시브, [숙련도]에서 병법서로 기술 열기)
    ///   · 위: 턴 · 군자금 · 병법서 · 공적
    ///   · 모든 세력이 멸망하면 클리어 창
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 5. 천하 지도 씬 만들기)가 만들고, 여기서는 보이기/숨기기와 글 · 색만 바꾼다.
    /// 이 씬을 바로 Play 하면 테스트 부대로 새 판을 시작한다.
    /// </summary>
    public class CampaignMapController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 위")]
        public Text turnText;
        public Text goldText;
        [Tooltip("가진 병법서 · 공적 (위 막대)")]
        public Text inventoryText;

        [Header("빌드 스크립트가 연결 — 지도 (땅 순서 = CampaignData.lands 순서)")]
        [Tooltip("땅 그림 (주인 색을 입힘)")]
        public Image[] landImages;
        [Tooltip("땅 둘레 테두리 (고른 땅 · 갈 수 있는 땅)")]
        public Image[] landFrames;
        public Selectable[] landButtons;
        [Tooltip("땅 위의 이름 · 수비 · 장수")]
        public MapLandMark[] landMarks;
        [Tooltip("땅을 옮기는 장수 (평소에는 꺼져 있다): 큰 그림 + 이름")]
        public RectTransform generalWalker;
        public UIFrameAnimator generalWalkerAnim;
        public Text generalWalkerName;
        [Tooltip("장수가 옆 땅까지 걷는 시간 (초)")]
        public float generalWalkSeconds = 1.3f;
        [Tooltip("← 를 누르면 지도로 가는 오른쪽 버튼들 (지금 고른 땅으로 간다)")]
        public Selectable[] leftToMap;

        [Header("빌드 스크립트가 연결 — 정보 뷰 (둘 중 하나만 보인다)")]
        [Tooltip("평소: 메뉴 · [출진 준비]")]
        public GameObject menuView;
        [Tooltip("출진 준비: 웨이브 정보 · 보상 · [뒤로] [출진]")]
        public GameObject sortieView;
        public Button prepareButton;
        [Tooltip("[쉬기]와 확인 창")]
        public Button restButton;
        public GameObject restPanel;
        public Text restText;
        [Tooltip("메뉴 버튼 오른쪽의 짧은 안내")]
        public Text recoveryNote, recruitNote, researchNote, formationNote;
        [Tooltip("메뉴 버튼 왼쪽 그림: 회복소 · 모병소 · 연구소의 주인 (시설 창의 주인 그림과 같다), 편성 = 지금 부대의 장수, 이벤트 = 전황 일지의 책사")]
        public UIFrameAnimator[] menuAnims;
        [Tooltip("지도 화면의 키보드 범위 (처음 커서를 화면에 맞춰 바꾼다)")]
        public KeyboardScope keyboardScope;

        [Header("빌드 스크립트가 연결 — 출진 준비")]
        public GameObject infoContent;
        [Tooltip("출진 준비를 막 열어 아직 땅을 고르지 않았을 때의 한 줄")]
        public GameObject pickLandHint;
        public Text factionNameText;
        public Text stageText;
        [Tooltip("오른쪽 위: 이 땅에 나와 있는 장수의 이름 · 얼굴 (올리면 언제 싸우는지)")]
        public GeneralChip generalChip;
        [Tooltip("'수비' 글자")]
        public Text defenseLabel;
        [Tooltip("남은 수비 칸 (그 땅의 수비보다 많은 칸은 숨김)")]
        public Image[] defensePips;
        public Text defenseText;
        [Tooltip("땅 특성 이름 ('수비' 글자 옆)")]
        public LandTraitChip traitChip;
        [Tooltip("수비 아래의 제목 (빈 땅 · 우리 땅 · 총공격 …)")]
        public Text nextWaveLabel;
        [Tooltip("아래 띠의 길 고르기 버튼 (정찰 · 공략), 고를 길이 있을 때만")]
        public Button[] routeButtons;
        public Text[] routeButtonTexts;
        [Tooltip("길 고르기 버튼 자리: 장수와 단판 승부일 때")]
        public GameObject duelNote;
        public Text duelText;
        public Text nextWaveText;
        [Tooltip("'등장 유닛' 제목")]
        public Text enemyLabel;
        [Tooltip("등장 유닛 칸 (그림만, 올리면 이름)")]
        public EnemyUnitCell[] enemyCells;
        [Tooltip("보상 위 구분선 (보상이 없으면 숨김)")]
        public GameObject rewardDivider;
        [Tooltip("보상 칸 위 제목")]
        public Text rewardText;
        [Tooltip("보상 칸 (왼쪽부터, 보이는 칸끼리 폭을 나눠 가진다)")]
        public GameObject[] rewardIcons;
        public Text[] rewardIconNames;
        public Text[] rewardIconCounts;
        [Tooltip("끝까지 이기면 받는 아이템 (보상 칸 위)")]
        public GearCardView gearCard;
        [Tooltip("등장 유닛 제목 오른쪽: 이 지역의 적 레벨")]
        public Text enemyLevelText;
        [Tooltip("지도 맨 아래의 띠 (어떻게 · 어느 부대가): 지금 칠 수 있는 땅을 골랐을 때만 보인다")]
        public GameObject squadBar;
        [Tooltip("출진할 부대 고르기")]
        public SquadTabsView squadTabs;
        [Tooltip("[뒤로] [출진] 바로 위: 또 쓰러지면 끝인 사람 (출진 칸만, 띠가 보일 때만)")]
        public Text criticalText;
        public Button attackButton;
        public Text attackLabel;
        [Tooltip("[땅 얻기]: 빈 땅을 골랐을 때 [출진] 자리에")]
        public Button claimButton;
        [Tooltip("버튼 아랫줄: 값")]
        public Text claimNote;
        [Tooltip("출진 준비의 [뒤로] (방향키가 켜져 있는 [출진] · [땅 얻기]로 가게)")]
        public Button sortieBack;
        public Button formationButton;
        public FormationView formationView;

        [Header("빌드 스크립트가 연결 — 이벤트")]
        public Button eventButton;
        public Text eventNote;
        [Tooltip("골라야 할 이벤트가 있을 때의 빨간 느낌표")]
        public GameObject eventBadge;
        public EventPanel eventPanel;

        [Header("빌드 스크립트가 연결 — 시설")]
        public Button recoveryButton;
        public RecoveryPanel recoveryPanel;
        public Button recruitButton;
        public RecruitPanel recruitPanel;
        public Button researchButton;
        public ResearchPanel researchPanel;
        [Tooltip("모병소에 처음부터 나오는 기본 유닛 (경보병 · 의용궁병 · 단창기병). 회유한 유닛은 그 땅을 얻으면 저절로 더해진다")]
        public UnitData[] recruitBasics = new UnitData[0];
        [Tooltip("전황 일지 창 (웨이브를 끝내고 돌아왔을 때 한 번)")]
        public NewsPanel newsPanel;

        [Tooltip("본거지 총공격 화면")]
        public AssaultPanel assaultPanel;

        [Header("빌드 스크립트가 연결 — 클리어 창")]
        public GameObject clearPanel;
        public Text clearText;

        [Header("색")]
        public Color pipOnColor = new Color(0.95f, 0.75f, 0.25f);
        [Tooltip("고른 길로 이기면 깎일 수비 칸 (오른쪽 끝부터, 천천히 깜박임)")]
        public Color pipCutColor = new Color(1f, 0.51f, 0.44f);
        [Tooltip("깎일 칸이 한 번 깜박이는 시간 (초)")]
        public float pipBlinkTime = 1.6f;
        public Color pipOffColor = new Color(0.25f, 0.26f, 0.32f);
        public Color bossTextColor = new Color(1f, 0.45f, 0.35f);
        public Color normalTextColor = Color.white;
        [Tooltip("고른 땅 · 갈 수 있는 땅의 테두리 · 빈 땅의 색")]
        public Color landSelectedColor = new Color(1f, 0.85f, 0.3f);
        public Color landReachableColor = new Color(1f, 1f, 1f, 0.45f);
        public Color emptyLandColor = new Color(0.62f, 0.6f, 0.55f);
        [Tooltip("고른 길 · 고르지 않은 길 버튼 색 (빌드 스크립트의 버튼 색 규칙)")]
        public Color routeOnColor = new Color(0.78f, 0.58f, 0.16f);
        public Color routeOffColor = new Color(0.27f, 0.29f, 0.37f);
        [Tooltip("메뉴 안내 글: 챙길 일이 있음 · 위험 · 없음")]
        public Color noteAlertColor = new Color(1f, 0.88f, 0.45f);
        public Color noteDangerColor = new Color(1f, 0.62f, 0.55f);
        public Color noteColor = new Color(0.85f, 0.88f, 0.95f);

        [Header("천하 지도 구성 (2번 → 5번 메뉴가 채움)")]
        public CampaignData campaign;

        [Header("이 씬을 바로 Play 할 때만 쓰는 테스트 부대 (메인 화면에서 오면 무시)")]
        [Tooltip("0~2 전열(위→아래), 3~5 후열, 6~9 대기")]
        public UnitData[] testSquad = new UnitData[SquadState.TotalSlots];
        [Range(1, 25)] public int testLevel = 1;

        private CampaignProgress progress;
        /// <summary>고른 땅 번호. 출진 준비를 열 때마다 비어 있다 (12-26, 사용자)</summary>
        private int selected = CampaignProgress.NoLand;
        /// <summary>이벤트 화면에서 보고 있는 이벤트 (NoEvent = 화면이 닫혀 있음): 지도에 그 땅의 테두리</summary>
        private int shownEvent = CampaignProgress.NoEvent;
        /// <summary>고른 길 번호 (0 = 정찰, 1 = 공략). 싸우고 돌아와도 지난번 것이 골라져 있게 static</summary>
        private static int selectedRoute;
        /// <summary>출진 준비 화면인가 (아니면 평소 화면)</summary>
        private bool sortie;
        /// <summary>출진 준비를 연 시각 ([출진 준비]와 [출진]이 같은 자리라, 두 번 눌러 바로 나가지 않게)</summary>
        private float sortieOpenedAt;
        private const float SortieGuard = 0.4f;

        private void Start()
        {
            if (!RunState.InCampaign) RunState.BeginCampaign(BuildTestSquad(), campaign);
            RunState.SetWave(null);
            progress = RunState.Campaign;
            progress.RollRecruits(recruitBasics); // 턴이 바뀌었으면 새 후보
            progress.RollTurnGear(); // 적 땅마다 걸린 아이템

            if (formationView != null) formationView.gameObject.SetActive(false);
            if (recoveryPanel != null) recoveryPanel.gameObject.SetActive(false);
            if (recruitPanel != null) recruitPanel.gameObject.SetActive(false);
            if (researchPanel != null) researchPanel.gameObject.SetActive(false);
            if (newsPanel != null) newsPanel.gameObject.SetActive(false);
            if (eventPanel != null) eventPanel.gameObject.SetActive(false);
            if (restPanel != null) restPanel.SetActive(false);
            if (assaultPanel != null) assaultPanel.gameObject.SetActive(false);
            if (clearPanel != null) clearPanel.SetActive(false);

            NoteGeneralMoves();
            if (squadTabs != null) squadTabs.Bind(Refresh);
            ShowSortie(false);

            if (progress.IsCleared && clearPanel != null)
            {
                if (clearText != null) clearText.text = progress.data != null ? progress.data.clearText : "";
                clearPanel.transform.SetAsLastSibling();
                clearPanel.SetActive(true);
            }
            else if (progress.assault != null) assaultPanel.Open(progress, OnAssaultBack); // 문 하나를 싸우고 돌아왔다
            else ShowNews();
        }

        /// <summary>총공격 화면에서 싸우지 않고 [뒤로]: 그 땅을 고른 출진 준비로.</summary>
        private void OnAssaultBack() => ShowSortie(true);

        /// <summary>고른 땅, 아직 없으면 키보드 커서가 처음 갈 땅 = 산적 토벌 이벤트 동안은 신야, 그 뒤에는 갈 수 있는 적 땅 중 가장 쉬운 곳 (없으면 얻을 수 있는 빈 땅).</summary>
        private int CursorLand()
        {
            if (progress.Land(selected) != null) return selected;
            int land = progress.NextGoal();
            if (land == CampaignProgress.NoLand || (land == progress.HomeLand && (progress.IsHomeCalm || progress.currentEvent != CampaignProgress.NoEvent)))
            {
                // 칠 수 있는 적 땅이 없으면: 이벤트에서 얻을 수 있는 빈 땅, 그것도 없으면 신야
                land = progress.HomeLand;
                for (int t = 0; t < progress.lands.Length; t++) if (progress.IsClaimable(t)) land = t;
            }
            return land;
        }

        /// <summary>턴이 지났으면 (출진하고 돌아옴 · 쉬기 · 빈 땅 얻기) 전황 일지를 띄운다. 소식이 없어도 매번 띄운다.</summary>
        private void ShowNews()
        {
            if (!progress.newsPending) return;
            progress.newsPending = false;
            if (newsPanel != null) newsPanel.Open(progress, progress.BuildNews(recruitBasics), OnNewsGo, PlayGeneralMoves);
        }

        // ── 장수가 땅을 옮기는 모습 (12-26, 사용자): 일지를 닫을 때까지는 떠난 땅에 서 있다가, 닫으면 새 땅으로 걸어간다 ──

        /// <summary>아직 보여주지 않은 이동 (번호 순서대로 하나씩)</summary>
        private readonly List<NewsItem> generalMoves = new List<NewsItem>();
        /// <summary>지금 걷고 있는 이동 (null = 없음)</summary>
        private NewsItem walking;

        /// <summary>이번 턴에 옮긴 장수를 적어 둔다. 이미 본 턴이면 비운다.</summary>
        private void NoteGeneralMoves()
        {
            StopGeneralMoves();
            if (!progress.newsPending || generalWalker == null) return;
            foreach (var n in progress.turnEvents)
                if (n.movedFrom >= 0 && n.movedFrom < landMarks.Length && n.target >= 0 && n.target < landMarks.Length && n.target != n.movedFrom && n.unit != null) generalMoves.Add(n);
        }

        /// <summary>남은 이동을 보여주지 않고 끝낸다 (모두 새 땅에 서 있다).</summary>
        private void StopGeneralMoves()
        {
            generalMoves.Clear();
            walking = null;
            if (generalWalker != null) generalWalker.gameObject.SetActive(false);
        }

        private void PlayGeneralMoves()
        {
            if (generalMoves.Count > 0) StartCoroutine(WalkGenerals());
        }

        private IEnumerator WalkGenerals()
        {
            yield return new WaitForSeconds(0.25f);
            while (generalMoves.Count > 0)
            {
                walking = generalMoves[0];
                Vector3 from = landMarks[walking.movedFrom].transform.position, to = landMarks[walking.target].transform.position;
                var unit = walking.unit;
                bool walks = unit.walkFrames != null && unit.walkFrames.Length > 0;
                generalWalkerAnim.SetFrames(walks ? unit.walkFrames : unit.idleFrames, unit.frameRate);
                generalWalkerAnim.SetPlaying(true);
                generalWalkerAnim.transform.localScale = new Vector3(to.x < from.x ? -1f : 1f, 1f, 1f); // 가는 쪽을 본다
                generalWalkerName.text = unit.unitName;
                generalWalker.position = from;
                generalWalker.gameObject.SetActive(true);
                RefreshMap(); // 떠난 땅의 얼굴을 끈다
                yield return new WaitForSeconds(0.35f);
                for (float t = 0f; t < generalWalkSeconds; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / generalWalkSeconds);
                    generalWalker.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                    yield return null;
                }
                generalWalker.position = to;
                yield return new WaitForSeconds(0.35f);
                generalMoves.RemoveAt(0);
                walking = null;
                generalWalker.gameObject.SetActive(false);
                RefreshMap(); // 새 땅에 얼굴이 뜬다
            }
        }

        /// <summary>지도에서 이 땅에 보일 장수: 아직 걷지 않은 장수는 떠난 땅에, 걷는 중이면 어디에도 없다.</summary>
        private UnitData GeneralShownAt(int t, UnitData now)
        {
            foreach (var n in generalMoves)
            {
                if (n.target == t) now = null;
                if (n.movedFrom == t && n != walking) return n.unit;
            }
            return now;
        }

        /// <summary>전황 일지 [가기]: 시설 열기 / 그 땅을 고른 채로 출진 준비.</summary>
        private void OnNewsGo(NewsItem n)
        {
            if (n.action == NewsAction.Land) PlayGeneralMoves(); // 지도가 보이므로 여기서도 걸어간다
            else StopGeneralMoves();
            switch (n.action)
            {
                case NewsAction.Recovery: OnClickRecovery(); break;
                case NewsAction.Land: selected = n.target; ShowSortie(true); break;
                case NewsAction.Research: OnClickResearch(); break;
                case NewsAction.Event: OnClickEvent(); break;
                case NewsAction.Recruit:
                    if (n.target >= 0) RunState.SelectSquad(n.target);
                    Refresh();
                    OnClickRecruit();
                    break;
            }
        }

        private SquadState BuildTestSquad()
        {
            var s = new SquadState();
            for (int i = 0; i < SquadState.TotalSlots && testSquad != null && i < testSquad.Length; i++)
                if (testSquad[i] != null) s.slots[i] = new SquadMember(testSquad[i], testLevel, 0);
            s.RollTraitsForRun(); // 바로 Play 할 때도 특성을 뽑는다
            return s;
        }

        // ── 화면 바꾸기 (평소 ↔ 출진 준비) ──

        private void ShowSortie(bool on)
        {
            sortie = on;
            if (on) sortieOpenedAt = Time.unscaledTime;
            if (menuView != null) menuView.SetActive(!on);
            if (sortieView != null) sortieView.SetActive(on);
            // 평소의 지도는 보기만 한다
            foreach (var b in landButtons) b.interactable = on;
            Refresh();

            // 키보드 커서: 평소 = [출진 준비], 출진 준비 = [뒤로] (← 지도), 땅을 고른 채로 열면 길 고르기 (없으면 [출진])
            Selectable first = prepareButton;
            if (on)
            {
                bool hasRoute = routeButtons != null && selectedRoute < routeButtons.Length && routeButtons[selectedRoute].gameObject.activeInHierarchy;
                first = progress.Land(selected) == null ? sortieBack : hasRoute ? routeButtons[selectedRoute] : claimButton != null && claimButton.gameObject.activeSelf ? claimButton : attackButton;
            }
            if (keyboardScope != null) keyboardScope.firstSelected = first;
            if (EventSystem.current != null && KeyboardScope.Top == keyboardScope && first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        // ── 버튼 ──

        /// <summary>[출진 준비]: 땅은 아직 고르지 않은 채로 연다.</summary>
        public void OnClickPrepare()
        {
            selected = CampaignProgress.NoLand;
            ShowSortie(true);
        }

        /// <summary>출진 준비의 [뒤로] · Esc</summary>
        public void OnClickSortieBack()
        {
            if (sortie) ShowSortie(false);
        }

        /// <summary>지도에서 땅 고르기.</summary>
        public void OnClickLand(int index)
        {
            if (!sortie || progress == null || progress.Land(index) == null) return;
            selected = index;
            Refresh();
        }

        /// <summary>길 고르기 (정찰 · 공략).</summary>
        public void OnClickRoute(int index)
        {
            selectedRoute = index;
            Refresh();
        }

        public void OnClickAttack()
        {
            if (!sortie || Time.unscaledTime - sortieOpenedAt < SortieGuard || !CanAttack(selected)) return;
            if (progress.CanAssault(selected))
            {
                if (progress.BeginAssault(selected) != null) assaultPanel.Open(progress, OnAssaultBack);
                return;
            }
            RunState.SetWave(progress.BeginAttack(selected, selectedRoute));
            SceneManager.LoadScene(RunState.WaveSceneName);
        }

        /// <summary>[땅 얻기]: 빈 땅을 군자금으로. 한 턴이 지난다.</summary>
        public void OnClickClaim()
        {
            if (!sortie || Time.unscaledTime - sortieOpenedAt < SortieGuard || !progress.Claim(selected)) return;
            AfterQuietTurn();
        }

        /// <summary>[쉬기]: 정말 쉴지 묻는 창을 연다.</summary>
        public void OnClickRest()
        {
            if (restPanel == null) return;
            int resting = 0;
            foreach (var m in progress.beds) if (m != null) resting++;
            restText.text = (resting > 0 ? $"싸우지 않고 1턴을 보낸다. 병상의 {resting}명이 돌아온다.\n" : "싸우지 않고 1턴을 보낸다. 지금은 병상에 누운 유닛이 없다.\n")
                + "적은 그동안 수비를 다시 쌓을 수 있다. 모병 후보는 그대로 기다린다.";
            restPanel.transform.SetAsLastSibling();
            restPanel.SetActive(true);
        }

        public void OnClickRestCancel() => restPanel.SetActive(false);

        public void OnClickRestConfirm()
        {
            restPanel.SetActive(false);
            progress.Rest();
            AfterQuietTurn();
        }

        /// <summary>싸우지 않고 턴이 지난 뒤: 평소 화면으로 돌아가 전황 일지를 띄운다.</summary>
        private void AfterQuietTurn()
        {
            progress.RollTurnGear();
            NoteGeneralMoves();
            ShowSortie(false);
            ShowNews();
        }

        /// <summary>[이벤트]: 다음에 갈 길을 고르거나, 벌이는 이벤트를 다시 본다.</summary>
        public void OnClickEvent()
        {
            if (eventPanel == null || !HasEventToShow) return;
            eventPanel.Open(progress, ShowEventLands, OnEventStarted, AfterEvent);
        }

        private bool HasEventToShow => progress.currentEvent != CampaignProgress.NoEvent || progress.EventChoices().Count > 0;

        private void ShowEventLands(int e)
        {
            shownEvent = e;
            RefreshMap();
        }

        /// <summary>이벤트를 시작한 직후: 새로 열린 땅의 아이템을 뽑고 바로 저장한다.</summary>
        private void OnEventStarted()
        {
            progress.RollTurnGear();
            Refresh();
        }

        private void AfterEvent() => ShowSortie(false);

        public void OnClickFormation()
        {
            if (formationView == null) return;
            formationView.Open(RunState.Squad, Refresh); // Start 없음 (자리 · 스킬만 바꾼다)
        }

        public void OnClickRecovery()
        {
            if (recoveryPanel == null) return;
            recoveryPanel.Open(progress, Refresh, RefreshTop);
        }

        public void OnClickRecruit()
        {
            if (recruitPanel == null) return;
            recruitPanel.Open(progress, RunState.Squad, Refresh, RefreshTop);
        }

        public void OnClickResearch()
        {
            if (researchPanel == null) return;
            researchPanel.Open(progress, recruitBasics, Refresh, RefreshTop);
        }

        /// <summary>시설 창 왼쪽의 아이콘 줄: 지도로 나가지 않고 바로 다른 시설로. 0 = 회복소, 1 = 모병소, 2 = 연구소</summary>
        public void OnClickFacility(int index)
        {
            var panels = new MonoBehaviour[] { recoveryPanel, recruitPanel, researchPanel };
            if (index < 0 || index >= panels.Length || panels[index].gameObject.activeSelf) return;
            foreach (var p in panels) p.gameObject.SetActive(false);
            Refresh(); // 닫은 창에서 바뀐 것을 지도에
            if (index == 0) OnClickRecovery();
            else if (index == 1) OnClickRecruit();
            else OnClickResearch();
        }

        /// <summary>편성 창을 연 채로 꺼도 바꾼 자리가 남게.</summary>
        private void OnApplicationQuit() => CampaignSave.Save();

        /// <summary>메인 화면으로 (진행은 이미 저장되어 있다. [캠페인] → [이어하기]).</summary>
        public void OnClickMainMenu()
        {
            CampaignSave.Save();
            RunState.Clear();
            SceneManager.LoadScene(RunState.MainMenuSceneName);
        }

        private bool CanAttack(int t)
        {
            if (progress.CanAssault(t)) return progress.AnySquadReady; // 부대는 총공격 화면에서 고른다
            var next = progress.CanAttackLand(t) ? progress.NextRoute(t, selectedRoute) : null;
            return next != null && next.wave != null && CampaignProgress.CanSortie(RunState.Squad);
        }

        // ── 화면 갱신 ──

        private void Refresh()
        {
            CampaignSave.Save(); // 지도에서 무엇이든 바뀌면 저장
            RefreshTop();
            RefreshMenu();
            RefreshMap();
            RefreshInfo();
        }

        /// <summary>위 막대: 턴 · 군자금 · 병법서 · 공적 (회복소 · 모병소 안에서도 바로 바뀐다)</summary>
        private void RefreshTop()
        {
            if (turnText != null) turnText.text = $"{progress.turn} 턴";
            if (goldText != null) goldText.text = $"군자금 {progress.gold}";
            if (inventoryText != null)
                inventoryText.text = $"병법서 보{Books(ClassType.Infantry)} 궁{Books(ClassType.Archer)} 기{Books(ClassType.Cavalry)}  ·  공적 {progress.merit}";
        }

        /// <summary>메뉴 버튼 옆 안내: 들어가 보지 않아도 할 일이 있는지 알 수 있게.</summary>
        private void RefreshMenu()
        {
            RefreshMenuPictures();
            if (eventButton != null)
            {
                bool waiting = progress.EventWaiting;
                var now = progress.Event(progress.currentEvent);
                eventButton.interactable = HasEventToShow;
                eventBadge.SetActive(waiting);
                SetNote(eventNote, waiting ? "새 이벤트" : now != null ? now.title : "", waiting);
            }
            int dead = 0, wounded = 0, critical = 0, resting = 0, hires = 0;
            foreach (var m in progress.AllMembers())
            {
                var care = CampaignProgress.CareFor(m);
                if (care == RecoveryKind.Revive) dead++;
                if (care == RecoveryKind.Cure) wounded++;
                if (m.IsCritical) critical++;
            }
            foreach (var m in progress.beds) if (m != null) resting++;
            foreach (var m in progress.recruits) if (m != null) hires++;
            SetNote(recoveryNote, critical > 0 ? $"위독 {critical}명" + (dead > 0 ? $" · 쓰러짐 {dead}" : "")
                : dead > 0 ? $"쓰러진 유닛 {dead}" : wounded > 0 ? $"상처 {wounded}명" : resting > 0 ? $"회복 중 {resting}" : "", critical > 0 || dead > 0 || wounded > 0);
            if (recoveryNote != null && critical > 0) recoveryNote.color = noteDangerColor;
            SetNote(recruitNote, hires > 0 ? $"후보 {hires}명" : "모병 완료", hires > 0);
            int raisable = 0;
            foreach (var u in progress.ResearchUnits(recruitBasics)) if (MetaProgress.CanUpgradeAny(u)) raisable++;
            SetNote(researchNote, raisable > 0 ? $"연구 가능 {raisable}종" : "병법서 부족", raisable > 0);
            var squad = RunState.Squad;
            bool bare = false; // 아이템 없이 싸우는 유닛이 있는데 보관함에 남은 것이 있나
            foreach (var m in progress.AllMembers()) if (m.gear == null) bare = true;
            if (bare && progress.storage.Count > 0) SetNote(formationNote, $"남은 아이템 {progress.storage.Count}개", true);
            else SetNote(formationNote, squad == null ? "" : progress.squads.Count > 1 ? $"부대 {progress.squads.IndexOf(squad) + 1} · {squad.Count}명" : $"{squad.Count}명", false);
        }

        /// <summary>메뉴 버튼의 그림. 같은 그림이면 다시 넣지 않는다 (움직임이 처음으로 돌아가지 않게).</summary>
        private void RefreshMenuPictures()
        {
            var keepers = new[] { recoveryPanel != null ? recoveryPanel.keeper : null, recruitPanel != null ? recruitPanel.keeper : null, researchPanel != null ? researchPanel.keeper : null };
            for (int i = 0; menuAnims != null && i < menuAnims.Length; i++)
            {
                if (menuAnims[i] == null) continue;
                Sprite[] frames = null;
                float rate = 6f;
                if (i < keepers.Length)
                {
                    if (keepers[i] != null) { frames = keepers[i].frames; rate = keepers[i].frameRate; }
                }
                else if (i > keepers.Length) frames = newsPanel != null ? newsPanel.researchFrames : null; // 이벤트
                else
                {
                    var squad = RunState.Squad;
                    if (squad != null && squad.HasLeader) { var u = squad.slots[squad.LeaderSlot].data; frames = u.idleFrames; rate = u.frameRate; }
                }
                if (frames == menuShown[i]) continue;
                menuShown[i] = frames;
                menuAnims[i].SetFrames(frames, rate);
                menuAnims[i].SetPlaying(true);
            }
        }

        private readonly Sprite[][] menuShown = new Sprite[8][];

        private void SetNote(Text t, string text, bool alert)
        {
            if (t == null) return;
            t.text = text;
            t.color = alert ? noteAlertColor : noteColor;
        }

        private void RefreshMap()
        {
            if (squadTabs != null) squadTabs.Refresh();
            for (int t = 0; t < landImages.Length && t < progress.lands.Length; t++)
            {
                var fa = progress.OwnerFaction(t);
                bool mine = progress.IsMine(t), home = t == progress.HomeLand, capital = progress.IsCapital(t);
                landImages[t].color = mine ? progress.data.playerColor : fa != null ? fa.color : emptyLandColor;
                bool reachable = progress.CanAttackLand(t) || progress.IsClaimable(t);
                bool ofEvent = shownEvent != CampaignProgress.NoEvent && progress.IsLandOf(shownEvent, t) && (!mine || home);
                landFrames[t].enabled = ofEvent || (sortie && (t == selected || reachable));
                landFrames[t].color = ofEvent || t == selected ? landSelectedColor : landReachableColor;

                // 수비 칸은 지금 칠 수 있는 땅에만 (12-26, 사용자)
                bool pips = !capital && progress.CanAttackLand(t) && (fa != null || (home && !progress.IsHomeCalm));
                string note = progress.IsClaimable(t) ? $"빈 땅 {progress.LandPrice(t)}"
                    : capital ? (progress.IsCapitalOpen(t) ? "본거지 열림!" : "본거지") : "";
                bool general = fa != null && !capital && progress.HasGeneral(t);
                var ruler = fa != null && fa.displayOnly && progress.LandName(t) == fa.regionName ? fa.rulerUnit : null; // 표시만 하는 세력의 본거지
                landMarks[t].Bind(mine || fa != null, mine ? "내 땅" : fa != null ? fa.factionName : "", progress.Defense(t), pips ? progress.MaxDefense(t) : 0,
                    note, GeneralShownAt(t, general ? progress.BossUnit(t) : home && progress.BossNext(t) ? progress.BossUnit(t) : ruler));
            }
            if (selected >= 0 && selected < landFrames.Length) landFrames[selected].transform.SetAsLastSibling(); // 고른 땅의 테두리가 옆 땅 테두리 위에

            // 오른쪽 버튼에서 ← = 지금 고른 땅 (커서가 가면 고른 땅이 바뀌므로)
            int cursor = CursorLand();
            var land = cursor >= 0 && cursor < landButtons.Length ? landButtons[cursor] : null;
            for (int i = 0; leftToMap != null && i < leftToMap.Length; i++)
            {
                var s = leftToMap[i];
                var nav = s.navigation;
                nav.selectOnLeft = land;
                s.navigation = nav;
            }
        }

        /// <summary>출진 칸에 상처 2개인 사람이 있으면 경고 한 줄 (없으면 빈 글).</summary>
        private static string CriticalWarning(SquadState squad)
        {
            string first = null;
            int count = 0;
            for (int i = 0; squad != null && i < SquadState.BattleSlots; i++)
            {
                var m = squad.IsEmpty(i) ? null : squad.slots[i];
                if (m == null || !m.IsCritical || !m.CanFight) continue;
                if (m.IsLeader) return $"{m.data.unitName} 또 쓰러지면 게임 오버!";
                if (first == null) first = m.data.unitName;
                count++;
            }
            return count == 0 ? "" : $"전사 위기: {first}{(count > 1 ? $" 외 {count - 1}" : "")}";
        }

        /// <summary>출진 준비의 정보: 고른 땅의 주인 · 수비 · 싸움 · 보상. 빈 땅이면 값과 [땅 얻기].</summary>
        private void RefreshInfo()
        {
            int t = selected;
            RefreshRoutes();
            bool choose = sortie && progress.CanAttackLand(t) && !progress.CanAssault(t); // 길과 부대를 고르는 땅
            if (squadBar != null) squadBar.SetActive(choose);
            if (criticalText != null) criticalText.text = choose ? CriticalWarning(RunState.Squad) : "";
            if (infoContent != null) infoContent.SetActive(progress.Land(t) != null);
            if (pickLandHint != null) pickLandHint.SetActive(progress.Land(t) == null);
            if (progress.Land(t) == null)
            {
                // 아직 고르지 않았다: 안내 한 줄과 꺼진 [출진]
                cutFrom = cutTo = 0;
                claimButton.gameObject.SetActive(false);
                attackButton.gameObject.SetActive(true);
                attackButton.interactable = false;
                attackLabel.text = "출진";
                LinkSortieKeys(attackButton);
                LinkBarKeys(false);
                return;
            }

            var fa = progress.OwnerFaction(t);
            bool home = t == progress.HomeLand, calm = home && progress.IsHomeCalm;
            bool display = fa != null && fa.displayOnly; // 아직 싸울 수 없는 세력
            bool empty = progress.IsEmptyLand(t), fight = home || (fa != null && !display); // 싸울 상대가 있는 땅
            bool capital = progress.IsCapital(t) && !display, boss = fight && progress.BossNext(t), can = progress.CanAttackLand(t);
            var next = fight ? progress.NextRoute(t, selectedRoute) : null;
            var wave = next != null ? next.wave : null;
            var general = fight ? progress.BossUnit(t) : null;
            string bossName = home ? "산적두목" : general != null ? general.unitName : "장수";

            factionNameText.text = $"{progress.LandName(t)}  <size=24>{(fa != null ? fa.factionName : empty ? "빈 땅" : "내 땅")}</size>";
            stageText.text = calm ? "평정 완료" : home ? $"산적 {progress.homeLevel + 1}단계 / {progress.HomeLevelCount}"
                : capital ? "본거지" : "";
            if (generalChip != null) generalChip.Bind(fa != null && !capital ? general : null, boss ? "이번 싸움은 장수와 단판 승부" : "수비가 0이 되면 단판 승부");

            // 수비
            bool pips = fight && !calm && !capital;
            int max = progress.MaxDefense(t), defense = progress.Defense(t);
            int cut = pips && can && !boss && wave != null ? next.defenseDown : 0; // 고른 길로 이기면 깎일 칸
            for (int i = 0; i < defensePips.Length; i++)
            {
                defensePips[i].gameObject.SetActive(pips && i < max);
                defensePips[i].color = i < defense ? pipOnColor : pipOffColor;
            }
            cutFrom = Mathf.Max(0, defense - cut);
            cutTo = cut > 0 ? defense : cutFrom;
            BlinkPips();
            defenseLabel.text = pips ? "수비" : capital ? "본거지까지 뺏을 땅" : "";
            defenseText.text = pips ? $"{defense} / {max}" : capital ? $"{progress.OuterLeft(progress.OwnerOf(t))}곳" : "";

            if (traitChip != null) traitChip.Bind(capital || empty ? null : progress.Land(t).trait);
            // 키보드 ↑: 등장 유닛 첫 줄에서 땅 특성으로, 특성이 없는 땅이면 장수로
            for (int i = 0; traitChip != null && generalChip != null && i < EnemyCols && i < enemyCells.Length; i++)
            {
                var nav = enemyCells[i].selectable.navigation;
                nav.selectOnUp = traitChip.gameObject.activeSelf ? traitChip.GetComponent<Selectable>() : generalChip.selectable;
                enemyCells[i].selectable.navigation = nav;
            }

            // 무슨 일이 일어나나
            bool assault = progress.CanAssault(t);
            nextWaveLabel.text = !fight ? (empty ? "주인 없는 땅" : display ? $"{fa.rulerName}의 땅" : "우리 땅") : assault ? "서문 · 동문 · 본성을 모두 뚫어라" : capital ? "" : boss && !choose ? $"{bossName} · 단판 승부" : "";
            bool duel = choose && boss; // 고를 길이 없다: 띠의 같은 자리에 글만
            if (duelNote != null) duelNote.SetActive(duel);
            if (duelText != null) duelText.text = duel ? $"{bossName} · 단판 승부" : "";
            string what;
            if (empty) what = !progress.IsEventLand(t) ? "지금 이벤트의 땅이 아니다." : progress.IsClaimable(t) ? "싸우지 않고 군자금으로 얻는다. 1턴이 지난다." : "우리 땅과 붙어 있지 않아 얻을 수 없다.";
            else if (display) what = "아직은 싸울 수 없는 세력이다.";
            else if (!fight) what = "이미 우리가 다스리는 땅이다.";
            else if (!can) what = !progress.IsEventLand(t) ? "지금 이벤트의 땅이 아니다."
                : capital ? "바깥 땅을 더 뺏어야 본거지가 열린다." : "우리 땅과 붙어 있지 않아 칠 수 없다.";
            else if (wave == null) what = "(웨이브 데이터 없음 — 2번 메뉴 실행)";
            else if (calm) what = $"경험치는 Lv.{progress.CalmExpLevel}보다 낮은 유닛만 얻는다";
            else if (boss) what = home ? (progress.homeLevel + 1 < progress.HomeLevelCount ? "이기면 산적 토벌 다음 단계" : $"이기면 {progress.LandName(t)} 평정") : capital ? $"이기면 {fa.factionName} 멸망" : "이기면 우리 땅이 된다";
            else what = ""; // 깎이는 수비는 위의 칸 색으로 보인다
            nextWaveText.text = what;
            nextWaveText.color = boss && can ? bossTextColor : normalTextColor;

            if (enemyLabel != null) enemyLabel.text = wave != null ? "등장 유닛" : "";
            enemyLevelText.text = wave != null && !capital ? $"적 Lv.{progress.EnemyLevel(t, next)}" : "";
            if (assault)
            {
                var gates = progress.AssaultGates(t);
                enemyLabel.text = "지키는 적";
                enemyLevelText.text = $"적 Lv.{gates[0].level} ~ {gates[gates.Count - 1].level}";
                BindEnemyUnits(EnemyUnits(gates.ConvertAll(g => g.formation)));
                BindRewards(progress.AssaultRewards(t));
                gearCard.Bind(null, $"전설 아이템 {gates.FindAll(g => g.gear != null).Count}개", string.Join(" · ", gates.FindAll(g => g.gear != null).ConvertAll(g => g.gear.Name)));
            }
            else
            {
                BindEnemyUnits(EnemyUnits(wave));
                BindRewards(wave != null && can ? CampaignProgress.WaveRewards(next) : null); // 갈 수 없는 땅은 보상을 보이지 않는다
            }

            // [출진] · [땅 얻기]는 같은 자리에 하나만
            claimButton.gameObject.SetActive(empty);
            attackButton.gameObject.SetActive(!empty);
            claimButton.interactable = progress.CanClaim(t);
            claimNote.text = !progress.IsEventLand(t) ? "" : !progress.IsClaimable(t) ? "붙어 있지 않다" : $"군자금 {progress.LandPrice(t)}{(progress.gold < progress.LandPrice(t) ? " (모자람)" : "")} · 1턴";
            attackButton.interactable = CanAttack(t);
            var leader = CampaignProgress.LeaderOf(RunState.Squad);
            attackLabel.text = assault ? (progress.AnySquadReady ? "총공격" : "나갈 부대 없음")
                : !can ? "출진" // 갈 수 없는 땅: 버튼만 꺼진다 (이유는 위의 안내 글)
                : leader != null && leader.IsRecovering ? "장수가 병상에 있다"
                : RunState.Squad != null && RunState.Squad.AliveBattleCount == 0 ? "출진할 유닛 없음"
                : boss ? $"{bossName}에게 도전" : "출진";
            LinkSortieKeys(empty ? claimButton : attackButton);
            LinkBarKeys(choose);
        }

        /// <summary>방향키: 등장 유닛 맨 아랫줄 ↓ 와 [뒤로] → 는 지금 보이는 [출진] · [땅 얻기] (꺼져 있으면 등장 유닛 ↓ [뒤로])</summary>
        private void LinkSortieKeys(Button go)
        {
            for (int i = 0; i < enemyCells.Length; i++)
            {
                if (i + EnemyCols < enemyCells.Length && enemyCells[i + EnemyCols].gameObject.activeSelf) continue; // ↓ = 아랫줄 칸
                var down = enemyCells[i].selectable.navigation;
                down.selectOnDown = go.interactable ? go : sortieBack;
                enemyCells[i].selectable.navigation = down;
            }
            var nav = sortieBack.navigation;
            nav.selectOnRight = go.interactable ? go : null;
            sortieBack.navigation = nav;
        }

        /// <summary>방향키: 아래 띠의 [정찰] [공략] [부대 …] → [뒤로] 가 한 줄, ↑ = 고른 땅. 띠가 없으면 [뒤로] ← 는 고른 땅</summary>
        private void LinkBarKeys(bool shown)
        {
            var row = new System.Collections.Generic.List<Selectable>();
            if (shown)
            {
                foreach (var b in routeButtons) if (b.gameObject.activeSelf) row.Add(b);
                for (int i = 0; i < squadTabs.Count; i++) row.Add(squadTabs.buttons[i]);
            }
            int cursor = CursorLand();
            Selectable land = cursor >= 0 && cursor < landButtons.Length ? landButtons[cursor] : null;
            for (int i = 0; i < row.Count; i++)
            {
                var n = row[i].navigation;
                n.selectOnUp = land;
                n.selectOnLeft = i > 0 ? row[i - 1] : land;
                n.selectOnRight = i + 1 < row.Count ? row[i + 1] : sortieBack;
                row[i].navigation = n;
            }
            var nav = sortieBack.navigation;
            nav.selectOnLeft = row.Count > 0 ? row[row.Count - 1] : land;
            sortieBack.navigation = nav;
        }

        /// <summary>깎일 수비 칸의 범위 [cutFrom, cutTo)</summary>
        private int cutFrom, cutTo;

        /// <summary>깎일 수비 칸을 천천히 깜박인다 (분홍 ↔ 빈 칸에 가까운 어두운 색).</summary>
        private void BlinkPips()
        {
            float dim = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime / Mathf.Max(0.1f, pipBlinkTime) * Mathf.PI * 2f);
            var color = Color.Lerp(pipCutColor, pipOffColor, dim * 0.75f);
            for (int i = cutFrom; i < cutTo && i < defensePips.Length; i++) defensePips[i].color = color;
        }

        private void Update()
        {
            if (sortie && cutTo > cutFrom) BlinkPips();
        }

        /// <summary>길 고르기 버튼: 고른 땅에 길이 있을 때만 보이고, 고른 길은 색이 다르다.</summary>
        private void RefreshRoutes()
        {
            var routes = progress.Routes(selected);
            if (routes.Length > 0) selectedRoute = Mathf.Clamp(selectedRoute, 0, routes.Length - 1);
            for (int i = 0; routeButtons != null && i < routeButtons.Length; i++)
            {
                bool on = i < routes.Length && routes[i] != null;
                routeButtons[i].gameObject.SetActive(on);
                if (!on) continue;
                int battles = routes[i].wave != null && routes[i].wave.battles != null ? routes[i].wave.battles.Length : 0;
                routeButtonTexts[i].text = $"{routes[i].label} <size=22>전투 {battles}</size>";
                routeButtons[i].targetGraphic.color = i == selectedRoute ? routeOnColor : routeOffColor;
            }
            if (nextWaveLabel != null) nextWaveLabel.gameObject.SetActive(routes.Length == 0);
        }

        /// <summary>보상 칸: 웨이브를 끝까지 이기면 받는 것 (아이템 한 줄 + 이름 · 수). 경험치는 출전 유닛 1명 기준.</summary>
        private void BindRewards(System.Collections.Generic.List<RewardItem> list)
        {
            int n = list != null ? list.Count : 0;
            var gear = n > 0 ? progress.OfferedGear(selected, selectedRoute) : null;
            if (gearCard != null)
            {
                gearCard.gameObject.SetActive(n > 0);
                gearCard.Bind(gear, "아이템 없음", "");
            }
            if (rewardDivider != null) rewardDivider.SetActive(n > 0);
            if (rewardText != null) rewardText.text = n <= 0 ? "" : "보상";
            for (int i = 0; rewardIcons != null && i < rewardIcons.Length; i++)
            {
                var it = i < n ? list[i] : null;
                rewardIcons[i].SetActive(it != null);
                if (it == null) continue;
                rewardIconNames[i].text = it.ShortName;
                rewardIconNames[i].color = Color.Lerp(it.IconColor, Color.white, 0.45f); // 바탕은 어둡게, 글만 색 (버튼 색과 헷갈리지 않게)
                rewardIconCounts[i].text = it.CountText;
            }
        }

        private int Books(ClassType c) => progress.BookCount(c);

        /// <summary>등장 유닛 칸 채우기: 웨이브의 모든 전투에서 나올 수 있는 유닛을 한 번씩 (장수 → 정예 → 나머지).</summary>
        private void BindEnemyUnits(System.Collections.Generic.List<(UnitData unit, bool elite)> list)
        {
            for (int i = 0; enemyCells != null && i < enemyCells.Length; i++)
                enemyCells[i].Bind(i < list.Count ? list[i].unit : null, i < list.Count && list[i].elite);
            // 키보드 ↓: 아랫줄 칸으로 (비어 있으면 LinkSortieKeys가 [출진] · [뒤로]로 맞춘다)
            for (int i = 0; enemyCells != null && i + EnemyCols < enemyCells.Length; i++)
            {
                var below = enemyCells[i + EnemyCols];
                var nav = enemyCells[i].selectable.navigation;
                nav.selectOnDown = below.selectable;
                enemyCells[i].selectable.navigation = nav;
            }
        }

        /// <summary>등장 유닛 한 줄의 칸 수 (빌드 스크립트와 함께 쓴다)</summary>
        public const int EnemyCols = 6;

        private static System.Collections.Generic.List<(UnitData unit, bool elite)> EnemyUnits(WaveData wave)
        {
            var formations = new System.Collections.Generic.List<EnemyFormation>();
            var pool = new System.Collections.Generic.List<RandomUnitEntry>();
            if (wave != null && wave.battles != null)
                foreach (var b in wave.battles)
                {
                    if (b == null) continue;
                    if (b.candidates != null) formations.AddRange(b.candidates);
                    if (b.pool != null) pool.AddRange(b.pool);
                }
            return EnemyUnits(formations, pool);
        }

        private static System.Collections.Generic.List<(UnitData unit, bool elite)> EnemyUnits(System.Collections.Generic.List<EnemyFormation> formations, System.Collections.Generic.List<RandomUnitEntry> pool = null)
        {
            var leaders = new System.Collections.Generic.List<(UnitData unit, bool elite)>();
            var elites = new System.Collections.Generic.List<(UnitData unit, bool elite)>();
            var others = new System.Collections.Generic.List<(UnitData unit, bool elite)>();
            void Add(UnitData u, bool elite)
            {
                if (u == null || leaders.Contains((u, elite)) || elites.Contains((u, elite)) || others.Contains((u, elite))) return;
                (u.isLeader ? leaders : elite ? elites : others).Add((u, elite));
            }
            foreach (var f in formations)
                if (f != null && f.slots != null)
                    foreach (var e in f.slots) if (e != null) Add(e.unit, e.elite);
            if (pool != null) foreach (var p in pool) if (p != null) Add(p.unit, false);
            leaders.AddRange(elites);
            leaders.AddRange(others);
            return leaders;
        }
    }
}
