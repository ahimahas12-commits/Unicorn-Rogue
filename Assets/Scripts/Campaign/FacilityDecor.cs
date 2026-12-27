using System;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 시설 화면 양쪽 아래의 장식 가구 (12-27). 화면이 열릴 때마다 아래에서 뿅 솟았다가 한 번 튕기듯 제자리로 내려앉는다.
    /// 그 뒤에는 프레임이 여러 장인 것 (약탕기 김 · 촛불 · 깃발)만 살짝 움직인다. 누를 수 없다.
    /// </summary>
    public class FacilityDecor : MonoBehaviour
    {
        [Serializable]
        public class Piece
        {
            public Image image;
            [Tooltip("움직이는 그림 (한 장이면 가만히 있다)")]
            public Sprite[] frames;
            public float frameRate = 5f;
            [Tooltip("왼쪽 가구인가")]
            public bool left;
            [Tooltip("제자리 (맨 아래 가운데)")]
            public Vector2 home;
        }

        [Header("빌드 스크립트가 연결")]
        public Piece[] pieces;

        [Header("등장")]
        [Tooltip("솟아오르는 시간 (초)")]
        public float riseSeconds = 0.2f;
        [Tooltip("꼭대기에서 제자리로 내려앉는 시간 (초)")]
        public float dropSeconds = 0.14f;
        [Tooltip("내려앉을 때 살짝 눌렸다 펴지는 시간 (초)")]
        public float squashSeconds = 0.14f;
        [Tooltip("제자리보다 더 솟는 높이")]
        public float overshoot = 44f;
        [Tooltip("눌리는 정도 (0.1 = 10%)")]
        public float squash = 0.1f;
        [Tooltip("가구마다 늦게 나오는 간격 (초)")]
        public float stagger = 0.07f;

        private float time;
        private bool settled;

        private void OnEnable()
        {
            time = 0f;
            settled = false;
            Pose();
        }

        /// <summary>왼쪽 가구를 보이거나 숨긴다 (목록이 길어 자리가 없을 때).</summary>
        public void ShowLeft(bool show)
        {
            foreach (var p in pieces) if (p.left) p.image.gameObject.SetActive(show);
        }

        private void Update()
        {
            time += Mathf.Min(Time.deltaTime, 1f / 30f); // 화면을 여느라 잠깐 멈춰도 등장을 건너뛰지 않게
            if (!settled) Pose();
            foreach (var p in pieces)
                if (p.frames.Length > 1) p.image.sprite = p.frames[(int)(time * p.frameRate) % p.frames.Length];
        }

        private void Pose()
        {
            settled = true;
            for (int i = 0; i < pieces.Length; i++)
            {
                var rt = pieces[i].image.rectTransform;
                float t = time - i * stagger, hidden = -pieces[i].home.y - rt.sizeDelta.y, y = 0f, press = 0f;
                if (t < riseSeconds)
                {
                    float k = 1f - Mathf.Clamp01(t / riseSeconds);
                    y = Mathf.Lerp(overshoot, hidden, k * k); // 빠르게 솟아 꼭대기에서 느려진다
                    press = -0.6f * k; // 솟는 동안 살짝 길쭉하게
                }
                else if (t < riseSeconds + dropSeconds)
                {
                    float k = (t - riseSeconds) / dropSeconds;
                    y = overshoot * (1f - k * k); // 떨어질수록 빠르게
                }
                else if (t < riseSeconds + dropSeconds + squashSeconds)
                    press = Mathf.Sin((t - riseSeconds - dropSeconds) / squashSeconds * Mathf.PI);
                if (t < riseSeconds + dropSeconds + squashSeconds) settled = false;
                rt.anchoredPosition = pieces[i].home + new Vector2(0f, y);
                rt.localScale = new Vector3(1f + squash * 0.5f * press, 1f - squash * press, 1f);
            }
        }
    }
}
