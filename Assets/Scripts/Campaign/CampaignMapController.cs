using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도 화면. 한 판의 웨이브와 웨이브 사이에 머무는 곳.
    ///   · 가운데 지도: 내 지역(파랑) + 적 세력 지역 버튼 (세력 색). 지역을 누르면 오른쪽에 정보.
    ///   · 오른쪽 정보: 세력 이름 · 단계 · 점령도 칸 · 다음 웨이브 (일반 / 보스) · 보상(나중에)
    ///   · 다음 웨이브 아래: 그 웨이브에 나올 수 있는 유닛 (보스 먼저, ★)
    ///   · [출진] = 고른 세력의 다음 웨이브로 웨이브 씬, [편성] = 편성 창 (자리 · 스킬만, Back만). 메인으로는 클리어 창에만
    ///   · 시설: [회복소] (부활 · 치료 · 상처 치료), [모병소] [상점] (준비 중)
    ///   · 위: 턴 · 군자금 · 리더 상처
    ///   · 모든 세력이 멸망하면 클리어 창
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 5. 천하 지도 씬 만들기)가 만들고, 여기서는 보이기/숨기기와 글 · 색만 바꾼다.
    /// 이 씬을 바로 Play 하면 테스트 부대로 새 판을 시작한다.
    /// </summary>
    public class CampaignMapController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 위")]
        public Text turnText;
        public Text goldText;
        public Text woundText;
        [Tooltip("가진 병법서 · 공적 (위 막대)")]
        public Text inventoryText;

        [Header("빌드 스크립트가 연결 — 지도 (세력 순서 = CampaignData.factions 순서)")]
        public Image[] regionImages;
        [Tooltip("내 지역 선택 테두리")]
        public Image playerSelectFrame;
        public Image[] regionSelectFrames;
        public Text[] regionStatusTexts;
        [Tooltip("지역 아래 위협도 (■□)")]
        public Text[] regionThreatTexts;

        [Header("빌드 스크립트가 연결 — 오른쪽 정보")]
        public GameObject infoContent;
        public Text factionNameText;
        public Text stageText;
        [Tooltip("점령도 칸 (목표보다 많은 칸은 숨김)")]
        public Image[] occupationPips;
        public Text occupationText;
        public Text nextWaveText;
        [Tooltip("등장 유닛 칸 (그림 + 이름)")]
        public GameObject[] enemyCells;
        public UIFrameAnimator[] enemyAnims;
        public Text[] enemyNames;
        [Tooltip("보상 칸 위 제목")]
        public Text rewardText;
        [Tooltip("보상 아이콘 칸 (왼쪽부터)")]
        public GameObject[] rewardIcons;
        public Image[] rewardIconBgs;
        public Text[] rewardIconNames;
        public Text[] rewardIconCounts;
        public Button attackButton;
        public Text attackLabel;
        public Button formationButton;
        public FormationView formationView;

        [Header("빌드 스크립트가 연결 — 시설")]
        public Button recoveryButton;
        public RecoveryPanel recoveryPanel;
        [Tooltip("정세 보고 창 (웨이브를 끝내고 돌아왔을 때 한 번)")]
        public NewsPanel newsPanel;

        [Header("빌드 스크립트가 연결 — 클리어 창")]
        public GameObject clearPanel;
        public Text clearText;

        [Header("색")]
        public Color pipOnColor = new Color(0.95f, 0.75f, 0.25f);
        public Color pipOffColor = new Color(0.25f, 0.26f, 0.32f);
        public Color bossTextColor = new Color(1f, 0.45f, 0.35f);
        public Color normalTextColor = Color.white;

        [Header("천하 지도 구성 (2번 → 5번 메뉴가 채움)")]
        public CampaignData campaign;

        [Header("이 씬을 바로 Play 할 때만 쓰는 테스트 부대 (메인 화면에서 오면 무시)")]
        [Tooltip("0~2 전열(위→아래), 3~5 후열, 6~9 대기")]
        public UnitData[] testSquad = new UnitData[SquadState.TotalSlots];
        [Range(1, 25)] public int testLevel = 1;

        private CampaignProgress progress;
        private int selected = -1;
        /// <summary>내 지역(산적 토벌)을 고른 상태</summary>
        private bool homeSelected;

        private void Start()
        {
            if (!RunState.InCampaign) RunState.BeginCampaign(BuildTestSquad(), campaign);
            RunState.SetWave(null);
            progress = RunState.Campaign;

            if (formationView != null) formationView.gameObject.SetActive(false);
            if (recoveryPanel != null) recoveryPanel.gameObject.SetActive(false);
            if (newsPanel != null) newsPanel.gameObject.SetActive(false);
            if (clearPanel != null) clearPanel.SetActive(false);

            // 처음 고를 지역 = 아직 멸망하지 않은 첫 세력
            selected = -1;
            for (int i = 0; i < progress.factions.Length; i++)
                if (!progress.IsDestroyed(i)) { selected = i; break; }
            // 한 판을 막 시작했을 때 (1턴)는 내 지역 (산적 토벌)을 고른 상태로
            homeSelected = progress.turn <= 1 && progress.HomeWave != null;
            Refresh();

            if (progress.IsCleared && clearPanel != null)
            {
                if (clearText != null) clearText.text = progress.data != null ? progress.data.clearText : "";
                clearPanel.transform.SetAsLastSibling();
                clearPanel.SetActive(true);
            }
            else ShowNews();
        }

        /// <summary>
        /// 웨이브를 끝내고 돌아왔으면 (승리 · 퇴각 · 전멸 모두 턴이 지남) 정세 보고를 띄운다.
        /// 챙길 일이 없어도 턴 숫자와 세력 정세는 매번 보여준다.
        /// </summary>
        private void ShowNews()
        {
            if (!progress.newsPending) return;
            progress.newsPending = false;
            if (newsPanel == null) return;
            var news = progress.BuildNews(RunState.Squad);
            var lines = new System.Collections.Generic.List<string>();
            for (int f = 0; f < progress.factions.Length; f++) lines.Add(progress.FactionLine(f));
            newsPanel.Open(Mathf.Max(1, progress.turn - 1), progress.turn, lines, news, OnNewsGo);
        }

        /// <summary>정세 보고 [가기]: 회복소 열기 / 그 지역 고르기.</summary>
        private void OnNewsGo(NewsItem n)
        {
            switch (n.action)
            {
                case NewsAction.Recovery: OnClickRecovery(); break;
                case NewsAction.Region: OnClickRegion(n.region); break;
                case NewsAction.Home: OnClickHome(); break;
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

        // ── 버튼 ──

        public void OnClickRegion(int index)
        {
            if (index < 0 || index >= progress.factions.Length) return;
            selected = index;
            homeSelected = false;
            Refresh();
        }

        /// <summary>내 지역 클릭 = 영토 내 산적 토벌.</summary>
        public void OnClickHome()
        {
            homeSelected = true;
            Refresh();
        }

        public void OnClickAttack()
        {
            if (homeSelected)
            {
                if (!CanAttackHome()) return;
                progress.BeginHomeAttack();
                RunState.SetWave(progress.HomeWave);
                SceneManager.LoadScene(RunState.WaveSceneName);
                return;
            }
            if (!CanAttack(selected)) return;
            var wave = progress.NextWave(selected);
            progress.BeginAttack(selected);
            RunState.SetWave(wave);
            SceneManager.LoadScene(RunState.WaveSceneName);
        }

        public void OnClickFormation()
        {
            if (formationView == null) return;
            formationView.Open(RunState.Squad, Refresh); // Start 없음 (자리 · 스킬만 바꾼다)
        }

        public void OnClickRecovery()
        {
            if (recoveryPanel == null) return;
            recoveryPanel.Open(progress, RunState.Squad, Refresh);
        }

        public void OnClickMainMenu()
        {
            RunState.Clear();
            SceneManager.LoadScene(RunState.MainMenuSceneName);
        }

        private bool CanAttackHome() =>
            progress.HomeWave != null && RunState.Squad != null && RunState.Squad.AliveBattleCount > 0;

        private bool CanAttack(int f) =>
            f >= 0 && f < progress.factions.Length && !progress.IsDestroyed(f) && progress.NextWave(f) != null
            && RunState.Squad != null && RunState.Squad.AliveBattleCount > 0;

        // ── 화면 갱신 ──

        private void Refresh()
        {
            var data = progress.data;
            if (turnText != null) turnText.text = $"{progress.turn} 턴";
            if (goldText != null) goldText.text = $"군자금 {progress.gold}";
            if (woundText != null)
            {
                var sq = RunState.Squad;
                var leader = sq != null && sq.LeaderSlot >= 0 ? sq.slots[sq.LeaderSlot] : null;
                string dots = "";
                for (int i = 0; i < SquadMember.MaxWounds; i++) dots += leader != null && i < leader.wounds ? "●" : "○";
                woundText.text = leader != null ? $"{leader.data.unitName} 상처 {dots}" : "";
            }
            if (inventoryText != null)
                inventoryText.text = $"병법서 보{Books(ClassType.Infantry)} 궁{Books(ClassType.Archer)} 기{Books(ClassType.Cavalry)}  ·  공적 {progress.merit}";

            if (playerSelectFrame != null) playerSelectFrame.enabled = homeSelected;
            for (int i = 0; i < regionImages.Length; i++)
            {
                var fa = progress.Faction(i);
                if (fa == null) continue;
                bool destroyed = progress.IsDestroyed(i);
                regionImages[i].color = destroyed && data != null ? data.playerColor : fa.color;
                if (regionSelectFrames != null && i < regionSelectFrames.Length && regionSelectFrames[i] != null)
                    regionSelectFrames[i].enabled = !homeSelected && i == selected;
                if (regionStatusTexts != null && i < regionStatusTexts.Length && regionStatusTexts[i] != null)
                    regionStatusTexts[i].text = destroyed ? "점령 완료"
                        : progress.IsBossNext(i) ? "보스 출현!"
                        : $"점령도 {progress.factions[i].occupation} / {progress.Goal(i)}";
                if (regionThreatTexts != null && i < regionThreatTexts.Length && regionThreatTexts[i] != null)
                    regionThreatTexts[i].text = destroyed ? "" : "위협 " + ThreatBar(progress.factions[i].threat);
            }

            RefreshInfo();
        }

        private void RefreshInfo()
        {
            if (homeSelected) { RefreshHomeInfo(); return; }
            var fa = progress.Faction(selected);
            if (infoContent != null) infoContent.SetActive(fa != null);
            if (fa == null)
            {
                BindEnemyUnits(null);
                attackButton.interactable = false;
                return;
            }

            bool destroyed = progress.IsDestroyed(selected);
            var p = progress.factions[selected];
            int goal = progress.Goal(selected);
            int stages = progress.StageCount(selected);

            factionNameText.text = $"{fa.factionName}  ({fa.regionName})";
            stageText.text = destroyed ? "멸망" : $"{p.stage + 1}단계 / {stages}";

            for (int i = 0; i < occupationPips.Length; i++)
            {
                occupationPips[i].gameObject.SetActive(i < goal);
                occupationPips[i].color = destroyed || i < p.occupation ? pipOnColor : pipOffColor;
            }
            occupationText.text = destroyed ? "점령 완료" : $"{p.occupation} / {goal}";

            if (destroyed)
            {
                nextWaveText.text = "이미 멸망한 세력이다.";
                nextWaveText.color = normalTextColor;
            }
            else
            {
                var wave = progress.NextWave(selected);
                bool boss = progress.IsBossNext(selected);
                nextWaveText.text = wave == null ? "(웨이브 데이터 없음 — 2번 메뉴 실행)"
                    : boss ? $"보스 웨이브: {wave.waveName}\n{BossNames(wave)}"
                    : $"일반 웨이브: {wave.waveName}\n전투 {wave.battles.Length}번, 이기면 점령도 +1";
                nextWaveText.color = boss ? bossTextColor : normalTextColor;
            }
            BindEnemyUnits(destroyed ? null : progress.NextWave(selected));
            if (destroyed) BindRewards(null);
            else BindRewards(progress.WaveRewards(selected, progress.IsBossNext(selected), progress.NextWave(selected)));

            bool can = CanAttack(selected);
            attackButton.interactable = can;
            if (attackLabel != null)
                attackLabel.text = destroyed ? "점령 완료"
                    : RunState.Squad != null && RunState.Squad.AliveBattleCount == 0 ? "출진할 유닛 없음"
                    : progress.IsBossNext(selected) ? "보스에 도전" : "출진";
        }

        /// <summary>내 지역을 골랐을 때: 영토 내 산적 토벌 (반복 가능).</summary>
        private void RefreshHomeInfo()
        {
            var data = progress.data;
            var wave = progress.HomeWave;
            if (infoContent != null) infoContent.SetActive(true);
            factionNameText.text = $"{(data != null ? data.playerRegionName : "")}  (내 영토)";
            stageText.text = ""; // 제목 줄은 이름만 (겹침 방지)
            for (int i = 0; i < occupationPips.Length; i++) occupationPips[i].gameObject.SetActive(false);
            occupationText.text = progress.HomeLevelCount > 0
                ? $"토벌 {progress.homeLevel + 1}단계 / {progress.HomeLevelCount} · 반복 가능" : "반복 가능";
            nextWaveText.text = wave == null ? "(웨이브 데이터 없음 — 2번 메뉴 실행)"
                : $"{wave.waveName}\n전투 {wave.battles.Length}번 · 이기면 턴 +1";
            nextWaveText.color = normalTextColor;
            BindEnemyUnits(wave);
            BindRewards(wave != null ? progress.WaveRewards(CampaignProgress.HomeAttack, false, wave) : null);

            bool can = CanAttackHome();
            attackButton.interactable = can;
            if (attackLabel != null)
                attackLabel.text = RunState.Squad != null && RunState.Squad.AliveBattleCount == 0 ? "출진할 유닛 없음" : "토벌 출진";
        }

        /// <summary>보상 칸: 웨이브를 끝까지 이기면 받는 것 (아이콘 + 수). 경험치는 출전 유닛 1명 기준.</summary>
        private void BindRewards(System.Collections.Generic.List<RewardItem> list)
        {
            int n = list != null ? list.Count : 0;
            if (rewardText != null) rewardText.text = n > 0 ? "보상 (끝까지 이기면)" : "";
            for (int i = 0; rewardIcons != null && i < rewardIcons.Length; i++)
            {
                var it = i < n ? list[i] : null;
                rewardIcons[i].SetActive(it != null);
                if (it == null) continue;
                rewardIconBgs[i].color = it.IconColor;
                rewardIconNames[i].text = it.ShortName;
                rewardIconCounts[i].text = it.CountText;
            }
        }

        private int Books(ClassType c) => progress.BookCount(c, false) + progress.BookCount(c, true);

        private static string ThreatBar(int threat)
        {
            string bar = "";
            for (int i = 0; i < CampaignProgress.MaxThreat; i++) bar += i < threat ? "■" : "□";
            return bar;
        }

        /// <summary>등장 유닛 칸 채우기: 웨이브의 모든 전투에서 나올 수 있는 유닛을 한 번씩 (장수 먼저).</summary>
        private void BindEnemyUnits(WaveData wave)
        {
            var list = EnemyUnits(wave);
            for (int i = 0; enemyCells != null && i < enemyCells.Length; i++)
            {
                var u = i < list.Count ? list[i] : null;
                enemyCells[i].SetActive(u != null);
                if (u == null) continue;
                enemyAnims[i].SetFrames(u.idleFrames, u.frameRate);
                enemyAnims[i].SetPlaying(false);
                enemyNames[i].text = (u.isLeader ? "★" : "") + u.unitName;
            }
        }

        private static System.Collections.Generic.List<UnitData> EnemyUnits(WaveData wave)
        {
            var leaders = new System.Collections.Generic.List<UnitData>();
            var others = new System.Collections.Generic.List<UnitData>();
            void Add(UnitData u)
            {
                if (u == null || leaders.Contains(u) || others.Contains(u)) return;
                (u.isLeader ? leaders : others).Add(u);
            }
            if (wave != null && wave.battles != null)
                foreach (var b in wave.battles)
                {
                    if (b == null) continue;
                    if (b.candidates != null)
                        foreach (var f in b.candidates)
                            if (f != null && f.slots != null)
                                foreach (var e in f.slots) if (e != null) Add(e.unit);
                    if (b.pool != null)
                        foreach (var p in b.pool) if (p != null) Add(p.unit);
                }
            leaders.AddRange(others);
            return leaders;
        }

        /// <summary>보스 웨이브에 나올 수 있는 부대 이름 (예: 조인 부대 또는 조홍 부대).</summary>
        private static string BossNames(WaveData wave)
        {
            if (wave.battles == null) return "";
            foreach (var b in wave.battles)
            {
                if (b == null || !b.isBoss || b.candidates == null || b.candidates.Length == 0) continue;
                var names = new System.Collections.Generic.List<string>();
                foreach (var c in b.candidates) if (c != null && !string.IsNullOrEmpty(c.name)) names.Add(c.name);
                return string.Join(" 또는 ", names) + " (무작위)";
            }
            return "";
        }
    }
}
