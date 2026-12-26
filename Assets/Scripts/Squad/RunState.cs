namespace UnicornRogue
{
    /// <summary>
    /// 지금 진행 중인 한 판 (메인 화면 → 천하 지도 → 웨이브 씬으로 넘길 때 쓴다).
    /// 씬이 바뀌어도 남아 있다. 메인 화면으로 돌아가면 비운다.
    /// </summary>
    public static class RunState
    {
        public const string MainMenuSceneName = "MainMenu";
        public const string MapSceneName = "CampaignMap";
        public const string WaveSceneName = "WaveBattle";

        /// <summary>지금 싸우는 부대. 캠페인에서는 내 부대들 (CampaignProgress.squads) 중 고른 것.</summary>
        public static SquadState Squad { get; private set; }
        /// <summary>지금 싸우러 가는 웨이브.</summary>
        public static WaveData Wave { get; private set; }
        /// <summary>천하 지도 진행 (땅 · 턴 · 부대). 지도 없이 웨이브만 하면 null.</summary>
        public static CampaignProgress Campaign { get; private set; }

        /// <summary>PR 모드 (이야기 전투) 진행. 아니면 null.</summary>
        public static PrRun Pr { get; private set; }

        public static bool IsActive => Squad != null && Wave != null;
        public static bool InPr => Squad != null && Pr != null;
        public static bool InCampaign => Squad != null && Campaign != null;
        /// <summary>지금 판의 가방 · 사기 (PR 또는 캠페인). 지도 없이 웨이브만 하면 null.</summary>
        public static RunItems Items => Pr != null ? (RunItems)Pr : Campaign;

        /// <summary>웨이브 하나만 (지도 없이) 시작. 웨이브 씬을 바로 Play 할 때 쓴다.</summary>
        public static void Begin(SquadState squad, WaveData wave)
        {
            Squad = squad;
            Wave = wave;
            Campaign = null;
            Pr = null;
        }

        /// <summary>
        /// 캠페인 시작 (12-25): 대기 칸은 처음 칸 수, 기술은 캠페인 숙련도 (모두 0단계)에 맞춘다. PR에서 산 것 · 올린 숙련도는 쓰지 않는다.
        /// </summary>
        public static void BeginCampaign(SquadState squad, CampaignData data)
        {
            Squad = squad;
            Wave = null;
            Campaign = new CampaignProgress(data);
            Pr = null;
            squad.reserveOpen = MetaProgress.BaseReserveSlots;
            Campaign.squads.Add(squad);
            foreach (var m in Campaign.AllMembers()) m.ClampToLearned();
        }

        /// <summary>캠페인에서 출진할 (편성 · 모병소에서 다룰) 부대를 고른다. 지도 (총공격의 문 고르기 포함)에서만.</summary>
        public static void SelectSquad(int index)
        {
            if (Campaign == null || Campaign.attackingRoute != null || index < 0 || index >= Campaign.squads.Count) return;
            Squad = Campaign.squads[index];
        }

        /// <summary>저장한 캠페인 이어하기 (CampaignSave.TryLoad로 읽은 것).</summary>
        public static void ResumeCampaign(SquadState squad, CampaignProgress progress)
        {
            Squad = squad;
            Wave = null;
            Campaign = progress;
            Pr = null;
            foreach (var m in progress.AllMembers()) m.ClampToLearned();
        }

        /// <summary>PR 모드 시작: 이야기의 startSegment번째 단계부터 (0 = 처음).</summary>
        public static void BeginPr(SquadState squad, PrStory story, int startSegment = 0)
        {
            Squad = squad;
            Campaign = null;
            Pr = new PrRun(squad, story, startSegment);
            Wave = Pr.CurrentWave;
        }

        /// <summary>
        /// 보스 테스트 (12-24)를 시작한 메인 화면의 부대. 끝나고 돌아온 메인 화면이 그대로 다시 채우고 비운다 (Clear로는 비우지 않음).
        /// </summary>
        public static SquadState MenuSquad { get; set; }

        /// <summary>보스 테스트 시작: segment번째 단계의 보스 전투 하나만. squad = 레벨을 올린 사본, menuSquad = 메인 화면 부대.</summary>
        public static void BeginBossTest(SquadState squad, SquadState menuSquad, PrStory story, int segment)
        {
            Squad = squad;
            MenuSquad = menuSquad;
            Campaign = null;
            Pr = new PrRun(squad, story, segment, true);
            Wave = Pr.CurrentWave;
        }

        /// <summary>지도에서 출진할 웨이브를 정한다 (null = 지도에 있음).</summary>
        public static void SetWave(WaveData wave)
        {
            Wave = wave;
        }

        public static void Clear()
        {
            Squad = null;
            Wave = null;
            Campaign = null;
            Pr = null;
        }
    }
}
