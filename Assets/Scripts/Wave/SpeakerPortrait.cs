using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 대화창 위 왼쪽에 붙는 말하는 사람 그림 (보스 등장 대사, GDD 17장).
    /// 오브젝트는 빌드 스크립트(4. 전투 씬 만들기)가 만들어 두고 꺼 둔다.
    /// </summary>
    public class SpeakerPortrait : MonoBehaviour
    {
        [Tooltip("그림 (테두리 안에서 크게 확대, RectMask2D로 잘림)")]
        public Image picture;
        public Text nameText;

        /// <param name="faceLeft">그림이 왼쪽을 보게 (적)</param>
        public void Show(Sprite sprite, string speaker, bool faceLeft)
        {
            if (sprite == null) { Hide(); return; }
            gameObject.SetActive(true);
            if (picture != null)
            {
                picture.sprite = sprite;
                var s = picture.rectTransform.localScale;
                s.x = Mathf.Abs(s.x) * (faceLeft ? -1f : 1f);
                picture.rectTransform.localScale = s;
            }
            if (nameText != null) nameText.text = speaker;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
