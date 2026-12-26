using UnityEngine;
using UnityEngine.EventSystems;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 땅 하나. 키보드 커서가 오면 바로 그 땅을 고른다 (금색 테두리로 보이므로 흰 테두리는 그리지 않는다).
    /// </summary>
    public class MapLand : MonoBehaviour, ISelectHandler, INoCursorFrame
    {
        [Header("빌드 스크립트가 연결")]
        public CampaignMapController owner;
        [Tooltip("땅 번호 (CampaignData.lands 순서)")]
        public int land;

        public void OnSelect(BaseEventData e) => owner.OnClickLand(land);
    }
}
