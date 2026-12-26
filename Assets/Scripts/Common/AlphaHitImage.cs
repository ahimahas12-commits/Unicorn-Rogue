using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue
{
    /// <summary>
    /// 그림의 투명한 곳은 클릭되지 않게 한다 (천하 지도의 땅 모양 버튼). 그림은 Read/Write가 켜져 있어야 한다.
    /// 이 값은 씬에 저장되지 않아서 시작할 때 넣는다.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class AlphaHitImage : MonoBehaviour
    {
        [Range(0.01f, 1f)] public float threshold = 0.5f;

        private void Awake()
        {
            var img = GetComponent<Image>();
            if (img.sprite != null && img.sprite.texture.isReadable) img.alphaHitTestMinimumThreshold = threshold;
        }
    }
}
