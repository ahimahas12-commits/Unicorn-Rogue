using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue
{
    /// <summary>UI Image에 프레임 그림을 넘겨 재생한다. 멈추면 첫 프레임에 고정.</summary>
    public class UIFrameAnimator : MonoBehaviour
    {
        public Image target;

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
