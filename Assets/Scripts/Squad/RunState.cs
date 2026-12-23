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

        public static SquadState Squad { get; private set; }
        /// <summary>지금 싸우러 가는 웨이브.</summary>
        public static WaveData Wave { get; private set; }
        /// <summary>천하 지도 진행 (점령도 · 단계 · 턴). 지도 없이 웨이브만 하면 null.</summary>
        public static CampaignProgress Campaign { get; private set; }

        /// <summary>PR 모드 (이야기 전투) 진행. 아니면 null.</summary>
        public static PrRun Pr { get; private set; }

        public static bool IsActive => Squad != null && Wave != null;
        public static bool InPr => Squad != null && Pr != null;
        public static bool InCampaign => Squad != null && Campaign != null;

        /// <summary>웨이브 하나만 (지도 없이) 시작. 웨이브 씬을 바로 Play 할 때 쓴다.</summary>
        public static void Begin(SquadState squad, WaveData wave)
        {
            Squad = squad;
            Wave = wave;
            Campaign = null;
            Pr = null;
        }

        /// <summary>천하 지도로 한 판 시작.</summary>
        public static void BeginCampaign(SquadState squad, CampaignData data)
        {
            Squad = squad;
            Wave = null;
            Campaign = new CampaignProgress(data);
            Pr = null;
        }

        /// <summary>PR 모드 시작: 이야기의 startSegment번째 단계부터 (0 = 처음).</summary>
        public static void BeginPr(SquadState squad, PrStory story, int startSegment = 0)
        {
            Squad = squad;
            Campaign = null;
            Pr = new PrRun(squad, story, startSegment);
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
