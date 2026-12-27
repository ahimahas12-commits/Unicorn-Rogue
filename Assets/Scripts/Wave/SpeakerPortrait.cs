using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 말하는 사람이 있을 때의 대화 상자 (보스 등장 대사, GDD 17장 · 12.22): 왼쪽에 큰 그림, 상자 맨 위에 이름 줄.
    /// 나레이션 (승리 · 전리품 · 레벨업)은 그림 없이 상자가 화면 왼쪽 끝부터. 오른쪽 끝은 둘 다 선택 버튼 앞까지로 같다.
    /// 오브젝트는 빌드 스크립트(4. 전투 씬 만들기)가 만들어 두고, 여기서는 두 모양 중 하나로 바꾸기만 한다.
    /// </summary>
    public class SpeakerPortrait : MonoBehaviour
    {
        public Image picture;
        [Tooltip("큰 그림의 자리: 보통 / 말을 타서 키가 큰 유닛")]
        public Vector2 normalPosition;
        public Vector2 tallPosition;

        [Header("대화 상자 (빌드 스크립트가 연결)")]
        public RectTransform box;
        [Tooltip("상자 안 어두운 칸: 이름 줄이 생기면 그만큼 내려간다")]
        public RectTransform inner;
        public Text nameText;

        [Header("나레이션 / 말하는 사람이 있을 때")]
        [Tooltip("상자 왼쪽 끝 · 폭")]
        public Vector2 plainBox = new Vector2(30f, 1560f);
        public Vector2 speakerBox = new Vector2(430f, 1160f);
        public float plainInnerTop = 16f;
        public float speakerInnerTop = 62f;

        /// <param name="tall">말을 탄 유닛 (얼굴이 비슷한 높이에 오게 더 내린다)</param>
        public void Show(Sprite sprite, string speaker, bool tall)
        {
            if (sprite == null) { Hide(); return; }
            gameObject.SetActive(true);
            if (picture != null)
            {
                picture.sprite = sprite;
                picture.rectTransform.anchoredPosition = tall ? tallPosition : normalPosition;
            }
            Layout(speaker);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            Layout("");
        }

        private void Layout(string speaker)
        {
            bool on = !string.IsNullOrEmpty(speaker);
            if (nameText != null)
            {
                nameText.text = speaker;
                nameText.gameObject.SetActive(on);
            }
            if (box != null)
            {
                var b = on ? speakerBox : plainBox;
                box.anchoredPosition = new Vector2(b.x, box.anchoredPosition.y);
                box.sizeDelta = new Vector2(b.y, box.sizeDelta.y);
            }
            if (inner != null) inner.offsetMax = new Vector2(inner.offsetMax.x, -(on ? speakerInnerTop : plainInnerTop));
        }
    }
}
