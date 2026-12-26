using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace UnicornRogue
{
    /// <summary>웨이브를 끝까지 이기면 받는 병법서 (계열 · 권수).</summary>
    [Serializable]
    public class RewardBook
    {
        public ClassType bookClass;
        [Min(1)] public int count = 1;
    }

    /// <summary>
    /// 한 지역에서 고를 수 있는 길 하나 : 웨이브 + 그 길의 보상.
    /// 정찰 = 짧고 쉬움 (군자금 · 경험치), 공략 = 길고 어려움 (조합 · 정예, 병법서 · 공적까지).
    /// </summary>
    [Serializable]
    public class CampaignRoute
    {
        [Tooltip("버튼 글 (정찰 · 공략)")]
        public string label = "";
        public WaveData wave;
        [Tooltip("전투 1번 이길 때마다 전리품 군자금")]
        public int battleGold;
        [Tooltip("끝까지 이기면 받는 군자금")]
        public int clearGold;
        [Tooltip("전투 1번 이길 때마다 경험치 (출전 유닛 1명)")]
        public int battleExp;
        [Tooltip("끝까지 이기면 받는 경험치")]
        public int clearExp;
        [Tooltip("끝까지 이기면 받는 공적")]
        public int merit;
        [Tooltip("끝까지 이기면 받는 병법서")]
        public RewardBook[] clearBooks = new RewardBook[0];
        [Tooltip("마지막 전투의 보상 카드에 한 등급 좋은 회복약이 나온다 (공략)")]
        public bool betterLastReward;
        [Tooltip("끝까지 이기면 깎는 수비 칸 (정찰 = 1, 공략 = 2). 퇴각하면 깎지 못함")]
        [FormerlySerializedAs("alertUp")]
        [Min(0)] public int defenseDown = 1;
        [Tooltip("깎인 수비 1칸마다 적 레벨도 1 오른다 (신야 · 형남의 공략). 꺼짐 = 기본 레벨 그대로")]
        public bool levelRises;
        [Tooltip("전투 뒤 보상 카드 없음 (평정한 뒤의 산적: 군자금만)")]
        public bool noCards;
        [Tooltip("보스전: 기믹 표적을 이만큼 더 (2단계 산적두목 = 1, 몰매 표적 2명)")]
        public int bossExtraTargets;
        [Tooltip("보스전: 보스가 쓰는 기술 단계 (0 = 처음 기술, 1, 2 = 모두, BossGrowth). 산적두목은 토벌 단계로 정한다")]
        [Range(0, 2)] public int bossStep;
    }

    /// <summary>
    /// 한 땅에서 벌이는 싸움 (12-26): 길 하나를 골라 이길 때마다 수비가 깎이고, 0칸이 되면 땅을 얻는다.
    /// 그 땅에 장수가 있으면 (신야 산적 · 형남 · 나와 있는 장수) 0칸이 된 다음에 bossRoute (장수와 단판). 본거지는 길 없이 bossRoute만.
    /// </summary>
    [Serializable]
    public class CampaignStage
    {
        [Tooltip("기본 적 레벨. 정찰 = 이 값 그대로, 장수전 = +4. 큰 세력의 바깥 땅은 그 세력에게서 뺏은 땅마다 +1. 내 레벨과는 상관없다")]
        public int enemyLevel;
        [Tooltip("고를 수 있는 길 (정찰, 공략). 본거지는 비어 있다")]
        public CampaignRoute[] routes = new CampaignRoute[0];
        [Tooltip("장수와의 단판")]
        public CampaignRoute bossRoute = new CampaignRoute();
    }

    /// <summary>천하 지도의 땅 하나 (12-26, GDD 12.2). 붙은 땅 · 수비 · 출신 유닛 · 이 땅에서 벌이는 싸움.</summary>
    [Serializable]
    public class CampaignLand
    {
        [Tooltip("땅 이름 (URCampaignMapArt.RegionNames와 같은 이름 · 순서)")]
        public string landName = "";
        [Tooltip("수비 칸 (3 ~ 5). 빈 땅이면 얻는 값을 정한다")]
        [Range(1, 5)] public int defense = 3;
        [Tooltip("붙어 있는 땅 이름")]
        public string[] neighbors = new string[0];
        [Tooltip("이 땅 출신 유닛: 회유한 적이 있고 이 땅이 내 것이면 모병소에 나온다")]
        public UnitData[] originUnits = new UnitData[0];
        [Tooltip("이 땅에서 싸울 때 적과 나에게 똑같이 걸리는 효과 (이름이 비어 있으면 없음)")]
        public LandTrait trait = new LandTrait();
        [Tooltip("적 땅일 때의 싸움 (신야는 비어 있음: homeStages). 이벤트로 주인이 바뀌는 빈 땅 · 다른 세력의 땅은 새 주인과의 싸움을 넣어 둔다")]
        public CampaignStage stage = new CampaignStage();
    }

    /// <summary>천하 지도의 적 세력 하나. 땅이 여럿이면 장수 한 명이 바깥 땅을 옮겨 다니고, 본거지 (regionName)는 나머지 땅을 모두 뺏어야 열린다.</summary>
    [Serializable]
    public class CampaignFaction
    {
        public string factionName = "조조군";
        public string rulerName = "조조";
        [Tooltip("본거지 땅 이름")]
        public string regionName = "허창";
        [Tooltip("지도 위 땅 색")]
        public Color color = new Color(0.25f, 0.45f, 0.85f);
        [Tooltip("지도 위 본거지 성 자리 (지도 영역 왼쪽 위 기준 픽셀). 바꾸면 5번 메뉴 다시 실행")]
        public Vector2 mapPosition = new Vector2(820f, 380f);
        [Tooltip("이 세력이 처음 가진 땅 이름 (본거지 포함, URCampaignMapArt.RegionNames 중에서). 바꾸면 5번 메뉴 다시 실행")]
        public string[] lands = new string[0];
        [Tooltip("이 세력 웨이브를 이기면 주는 병법서 계열 (조조군 = 기병)")]
        public ClassType bookClass = ClassType.Cavalry;
        [Tooltip("본거지를 열려면 뺏어야 하는 바깥 땅 수 (0 = 모두). 본거지가 무너지면 남은 땅은 항복한다")]
        [Min(0)] public int capitalOpenAfter;
        [Tooltip("지도에 표시만 한다 (아직 유닛이 없는 세력, 12-26): 칠 수 없고, 클리어 조건 · 목표에도 넣지 않는다")]
        public bool displayOnly;
        [Tooltip("표시만 하는 세력의 본거지에 보일 얼굴 (임시 그림)")]
        public UnitData rulerUnit;
    }

    /// <summary>이벤트가 끝날 때 이웃 세력이 차지하는 땅 하나.</summary>
    [Serializable]
    public class LandAbsorb
    {
        [Tooltip("넘어가는 땅 이름")]
        public string land = "";
        [Tooltip("차지하는 세력 이름")]
        public string faction = "";
    }

    /// <summary>
    /// 시나리오 이벤트 하나 (12-26, GDD 12.21): 고르면 상대 세력의 땅이 열리고 동료가 합류한다. 상대가 멸망하면 끝나고, 이어지는 이벤트를 고른다.
    /// </summary>
    [Serializable]
    public class CampaignEvent
    {
        [Tooltip("저장 · 순서에 쓰는 이름 (바꾸지 말 것)")]
        public string id = "";
        public string title = "";
        [Tooltip("한 줄 설명")]
        public string summary = "";
        [Tooltip("상대 세력 이름. 비어 있으면 신야의 산적")]
        public string targetFaction = "";
        [Tooltip("상대 세력의 땅 말고도 함께 열리는 땅 (가는 길의 빈 땅)")]
        public string[] extraLands = new string[0];
        [Tooltip("지도 위 깃발의 가운데 자리 (지도 영역 왼쪽 위 기준 픽셀). 바꾸면 5번 메뉴 다시 실행")]
        public Vector2 flagPosition;
        [Tooltip("이 중 하나를 방금 끝냈으면 고를 수 있다. 비어 있으면 처음부터 벌이는 이벤트")]
        public string[] after = new string[0];
        [Tooltip("만들어진 이벤트인가. 꺼짐 = '준비 중'으로 어둡게 보인다")]
        public bool ready;
        [Tooltip("시작할 때 합류하는 장수. 비어 있으면 없음")]
        public UnitData companion;
        [Tooltip("그 장수가 데려오는 병사")]
        public UnitData[] companionUnits = new UnitData[0];
        [Tooltip("합류할 때 하는 말")]
        public string companionLine = "";
        [Tooltip("끝날 때 이웃 세력이 차지하는 땅")]
        public LandAbsorb[] aftermath = new LandAbsorb[0];
    }

    /// <summary>PR 이야기의 한 단계 = 전투 5번 (일반 4 + 보스 1).</summary>
    [Serializable]
    public class PrStage
    {
        [Tooltip("화면 위 제목 (예: 유장군 1단계)")]
        public string stageName;
        public WaveData wave;
        [Tooltip("이 단계를 시작할 때 기대하는 아군 출진 인원 (난이도 기준, 중간부터 시작할 때 자동 부대 인원)")]
        public int allyCount = 4;
    }

    /// <summary>
    /// PR 모드의 이야기 하나 (12-23, GDD 19장): 정해진 순서의 단계를 이어서 싸운다.
    /// 유비 편 = 산적 → 형남 4군 → 유장군 1단계 → 유장군 2단계 (20전투).
    /// </summary>
    [Serializable]
    public class PrStory
    {
        public string storyName;
        [Tooltip("이 이야기의 세력. 여기서 회유로 얻은 유닛은 이 세력 리더만 쓸 수 있다")]
        public Faction faction;
        public PrStage[] stages = new PrStage[0];
    }

    /// <summary>
    /// 천하 지도 한 판의 구성 (내 지역 + 적 세력들).
    /// 빌드 스크립트(Tools > Unicorn Rogue > 2. 웨이브 데이터 만들기)가 만든다.
    /// </summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Campaign", fileName = "Campaign_")]
    public class CampaignData : ScriptableObject
    {
        public string playerRegionName = "신야";
        public Color playerColor = new Color(0.27f, 0.62f, 0.33f);
        [Tooltip("지도 위 내 본거지 성 자리 (지도 영역 왼쪽 위 기준 픽셀). 바꾸면 5번 메뉴 다시 실행")]
        public Vector2 playerMapPosition = new Vector2(520f, 640f);
        [Tooltip("내가 처음 가진 땅 이름 (URCampaignMapArt.RegionNames 중에서). 바꾸면 5번 메뉴 다시 실행")]
        public string[] playerLands = new string[0];
        public CampaignFaction[] factions = new CampaignFaction[0];
        [Tooltip("지도의 모든 땅 (URCampaignMapArt.RegionNames 순서)")]
        public CampaignLand[] lands = new CampaignLand[0];
        [Tooltip("내 지역의 산적 토벌, 단계 순서대로 (단계마다 정찰 · 공략 + 두목전). 두목을 이길 때마다 다음 칸. 마지막 칸은 평정한 뒤 (두목 없음, 계속 반복)")]
        public CampaignStage[] homeStages = new CampaignStage[0];
        [Tooltip("시나리오 이벤트 (2번 메뉴가 채움). 비어 있으면 모든 땅이 처음부터 열려 있다")]
        public CampaignEvent[] events = new CampaignEvent[0];
        [Tooltip("몇 번째 이벤트인지에 따른 기본 적 레벨: 바깥 땅 (첫 칸 = 산적 토벌, 쓰지 않음)")]
        public int[] eventLevels = new int[0];
        [Tooltip("몇 번째 이벤트인지에 따른 기본 적 레벨: 본거지 (칸 수는 위와 같게)")]
        public int[] eventCapitalLevels = new int[0];
        [Tooltip("이벤트의 동료를 처음부터 리더로 데리고 있을 때 대신 합류하는 장수")]
        public UnitData spareJoinLeader;
        [Tooltip("PR 모드 이야기 (지금은 유비 편 하나, 2번 메뉴가 채움)")]
        public PrStory[] prStories = new PrStory[0];
        [Tooltip("모든 세력을 멸망시켰을 때 글")]
        [TextArea(2, 4)] public string clearText = "모든 적 세력을 멸망시켰다!";

        [HideInInspector] public int builderVersion;
        [HideInInspector] public int homeStagesVersion;
        [HideInInspector] public int landsVersion;
        [HideInInspector] public int mapColorVersion;
        [HideInInspector] public int eventsVersion;
    }
}
