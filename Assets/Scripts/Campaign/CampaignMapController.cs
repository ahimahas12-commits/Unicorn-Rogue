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
    ///   · [출진] = 고른 세력의 다음 웨이브로 웨이브 씬, [편성] = 편성 창 (자리 · 스킬만), [메인으로]
    ///   · 모든 세력이 멸망하면 클리어 창
    /// 오브젝트는 빌드 스크립트(Tools > Unicorn Rogue > 5. 천하 지도 씬 만들기)가 만들고, 여기서는 보이기/숨기기와 글 · 색만 바꾼다.
    /// 이 씬을 바로 Play 하면 테스트 부대로 새 판을 시작한다.
    /// </summary>
    public class CampaignMapController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 위")]
        public Text turnText;

        [Header("빌드 스크립트가 연결 — 지도 (세력 순서 = CampaignData.factions 순서)")]
        public Image[] regionImages;
        public Image[] regionSelectFrames;
        public Text[] regionStatusTexts;

        [Header("빌드 스크립트가 연결 — 오른쪽 정보")]
        public GameObject infoContent;
        public Text factionNameText;
        public Text stageText;
        [Tooltip("점령도 칸 (목표보다 많은 칸은 숨김)")]
        public Image[] occupationPips;
        public Text occupationText;
        public Text nextWaveText;
        public Text rewardText;
        public Button attackButton;
        public Text attackLabel;
        public Button formationButton;
        public Button mainMenuButton;
        public FormationView formationView;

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
        [Range(1, 25)] public int testLevel = 15;

        private CampaignProgress progress;
        private int selected = -1;

        private void Start()
        {
            if (!RunState.InCampaign) RunState.BeginCampaign(BuildTestSquad(), campaign);
            RunState.SetWave(null);
            progress = RunState.Campaign;

            if (formationView != null) formationView.gameObject.SetActive(false);
            if (clearPanel != null) clearPanel.SetActive(false);

            // 처음 고를 지역 = 아직 멸망하지 않은 첫 세력
            selected = -1;
            for (int i = 0; i < progress.factions.Length; i++)
                if (!progress.IsDestroyed(i)) { selected = i; break; }
            Refresh();

            if (progress.IsCleared && clearPanel != null)
            {
                if (clearText != null) clearText.text = progress.data != null ? progress.data.clearText : "";
                clearPanel.transform.SetAsLastSibling();
                clearPanel.SetActive(true);
            }
        }

        private SquadState BuildTestSquad()
        {
            var s = new SquadState();
            for (int i = 0; i < SquadState.TotalSlots && testSquad != null && i < testSquad.Length; i++)
                if (testSquad[i] != null) s.slots[i] = new SquadMember(testSquad[i], testLevel, 0);
            return s;
        }

        // ── 버튼 ──

        public void OnClickRegion(int index)
        {
            if (index < 0 || index >= progress.factions.Length) return;
            selected = index;
            Refresh();
        }

        public void OnClickAttack()
        {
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

        public void OnClickMainMenu()
        {
            RunState.Clear();
            SceneManager.LoadScene(RunState.MainMenuSceneName);
        }

        private bool CanAttack(int f) =>
            f >= 0 && f < progress.factions.Length && !progress.IsDestroyed(f) && progress.NextWave(f) != null
            && RunState.Squad != null && RunState.Squad.AliveBattleCount > 0;

        // ── 화면 갱신 ──

        private void Refresh()
        {
            var data = progress.data;
            if (turnText != null) turnText.text = $"{progress.turn} 턴";

            for (int i = 0; i < regionImages.Length; i++)
            {
                var fa = progress.Faction(i);
                if (fa == null) continue;
                bool destroyed = progress.IsDestroyed(i);
                regionImages[i].color = destroyed && data != null ? data.playerColor : fa.color;
                if (regionSelectFrames != null && i < regionSelectFrames.Length && regionSelectFrames[i] != null)
                    regionSelectFrames[i].enabled = i == selected;
                if (regionStatusTexts != null && i < regionStatusTexts.Length && regionStatusTexts[i] != null)
                    regionStatusTexts[i].text = destroyed ? "점령 완료"
                        : progress.IsBossNext(i) ? "보스 출현!"
                        : $"점령도 {progress.factions[i].occupation} / {progress.Goal(i)}";
            }

            RefreshInfo();
        }

        private void RefreshInfo()
        {
            var fa = progress.Faction(selected);
            if (infoContent != null) infoContent.SetActive(fa != null);
            if (fa == null)
            {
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
            rewardText.text = "보상: (나중에 추가)";

            bool can = CanAttack(selected);
            attackButton.interactable = can;
            if (attackLabel != null)
                attackLabel.text = destroyed ? "점령 완료"
                    : RunState.Squad != null && RunState.Squad.AliveBattleCount == 0 ? "출진할 유닛 없음"
                    : progress.IsBossNext(selected) ? "보스에 도전" : "출진";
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
