using System;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>한 세력의 한 단계: 점령도를 채우는 일반 웨이브 + 다 채우면 나오는 보스 웨이브.</summary>
    [Serializable]
    public class CampaignStage
    {
        [Tooltip("이길 때마다 점령도 +1")]
        public WaveData normalWave;
        [Tooltip("점령도가 다 차면 나오는 보스 웨이브 (이기면 다음 단계)")]
        public WaveData bossWave;
    }

    /// <summary>천하 지도의 적 세력 하나 (지금은 지역 1개 = 세력 1개).</summary>
    [Serializable]
    public class CampaignFaction
    {
        public string factionName = "조조군";
        public string rulerName = "조조";
        public string regionName = "허창";
        [Tooltip("지도 위 지역 버튼 색")]
        public Color color = new Color(0.78f, 0.25f, 0.2f);
        [Tooltip("지도 위 지역 버튼 가운데 (지도 영역 왼쪽 위 기준 픽셀). 바꾸면 5번 메뉴 다시 실행")]
        public Vector2 mapPosition = new Vector2(820f, 380f);
        [Tooltip("보스가 나오기까지 채워야 하는 점령도")]
        [Min(1)] public int occupationGoal = 3;
        [Tooltip("이 세력 웨이브를 이기면 주는 병법서 계열 (조조군 = 기병)")]
        public ClassType bookClass = ClassType.Cavalry;
                [Tooltip("단계 순서대로. 마지막 단계 보스를 이기면 멸망")]
        public CampaignStage[] stages = new CampaignStage[0];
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
        public Color playerColor = new Color(0.25f, 0.45f, 0.85f);
        [Tooltip("지도 위 내 지역 버튼 가운데 (지도 영역 왼쪽 위 기준 픽셀). 바꾸면 5번 메뉴 다시 실행")]
        public Vector2 playerMapPosition = new Vector2(520f, 640f);
        public CampaignFaction[] factions = new CampaignFaction[0];
        [Tooltip("내 지역을 누르면 나오는 '영토 내 산적 토벌' 웨이브, 단계 순서대로 (반복 가능, 이길 때마다 다음 단계, 마지막 단계는 계속 유지)")]
        public WaveData[] homeWaves = new WaveData[0];
        [Tooltip("PR 모드 이야기 (지금은 유비 편 하나, 2번 메뉴가 채움)")]
        public PrStory[] prStories = new PrStory[0];
        [Tooltip("모든 세력을 멸망시켰을 때 글")]
        [TextArea(2, 4)] public string clearText = "모든 적 세력을 멸망시켰다!";

        [HideInInspector] public int builderVersion;
    }
}
