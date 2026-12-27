using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue
{
    /// <summary>UI Image에 프레임 그림을 넘겨 재생한다. 멈추면 첫 프레임에 고정.</summary>
    public class UIFrameAnimator : MonoBehaviour
    {
        public Image target;
        [Tooltip("키가 큰 그림 (말 탄 유닛)일 때 줄일 부모. 발 위치가 기준이라 발은 그 자리에 있다. 없으면 줄이지 않는다")]
        public RectTransform zoom;
        [Tooltip("줄여서 보여 줄 키 큰 그림 파일")]
        public Texture2D[] tallArt;
        public float tallScale = 0.62f;

        private Sprite[] frames;
        private float frameRate = 10f;
        private float timer;
        private int frame;
        private bool playing;

        public void SetFrames(Sprite[] newFrames, float rate)
        {
            frames = newFrames;
            frameRate = Mathf.Max(1f, rate);
            frame = 0;
            timer = 0f;
            if (zoom != null)
            {
                bool tall = tallArt != null && frames != null && frames.Length > 0 && frames[0] != null && System.Array.IndexOf(tallArt, frames[0].texture) >= 0;
                zoom.localScale = tall ? new Vector3(tallScale, tallScale, 1f) : Vector3.one;
            }
            Apply();
        }

        public void SetPlaying(bool play)
        {
            if (playing == play) return;
            playing = play;
            frame = 0;
            timer = 0f;
            Apply();
        }

        private void Apply()
        {
            if (target == null) return;
            bool has = frames != null && frames.Length > 0;
            target.enabled = has;
            if (has) target.sprite = frames[frame % frames.Length];
        }

        private void Update()
        {
            if (!playing || frames == null || frames.Length < 2) return;
            timer += Time.deltaTime;
            if (timer < 1f / frameRate) return;
            timer = 0f;
            frame = (frame + 1) % frames.Length;
            target.sprite = frames[frame];
        }
    }
}
