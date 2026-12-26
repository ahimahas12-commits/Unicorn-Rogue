using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도 시설의 주인 (12-25, GDD 12.3): 정보 뷰 위쪽의 그림과 그 아래 짧은 대사 한마디.
    /// 넘기는 대화가 아니라 상황에 맞춰 바뀌는 말이다 (들어왔을 때, 모병 · 부활 · 치료했을 때). 글자는 한 자씩 나온다.
    /// 오브젝트와 그림은 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class KeeperView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public UIFrameAnimator anim;
        public Text lineText;
        [Tooltip("주인 그림 (임시: 가지고 있는 유닛 그림)")]
        public Sprite[] frames;
        public float frameRate = 6f;
        [Tooltip("1초에 나오는 글자 수")]
        public float charsPerSecond = 40f;

        private string line = "";
        private float shown;

        private void OnEnable()
        {
            if (anim == null) return;
            anim.SetFrames(frames, frameRate);
            anim.SetPlaying(true);
        }

        public void Say(string text)
        {
            line = text ?? "";
            shown = 0f;
            Show(0);
        }

        private void Update()
        {
            if (shown >= line.Length) return;
            shown = Mathf.Min(line.Length, shown + charsPerSecond * Time.unscaledDeltaTime);
            Show((int)shown);
        }

        /// <summary>아직 안 나온 글자는 투명하게 둔다 (나오는 동안 줄이 바뀌며 흔들리지 않게).</summary>
        private void Show(int n)
        {
            if (lineText != null)
                lineText.text = n >= line.Length ? line : $"{line.Substring(0, n)}<color=#00000000>{line.Substring(n)}</color>";
        }
    }
}
