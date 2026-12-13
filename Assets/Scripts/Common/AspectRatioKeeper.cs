using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 카메라가 항상 16:9(1920x1080) 비율로만 그리도록 viewport(rect)를 맞춘다.
    /// 남는 부분은 뒤에 있는 배경 카메라(검은색)가 채운다 → 위아래 또는 좌우 검은 여백.
    /// 씬 빌드 스크립트가 Main Camera에 붙인다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class AspectRatioKeeper : MonoBehaviour
    {
        public float targetWidth = 1920f;
        public float targetHeight = 1080f;

        private Camera cam;
        private int lastW, lastH;

        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            lastW = lastH = 0;
            Apply();
        }

        private void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH) Apply();
        }

        private void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            lastW = Screen.width;
            lastH = Screen.height;
            if (lastW <= 0 || lastH <= 0) return;

            float target = targetWidth / targetHeight;
            float screen = (float)lastW / lastH;
            if (screen > target)
            {
                // 화면이 더 넓다 → 좌우 여백
                float w = target / screen;
                cam.rect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                // 화면이 더 높다 → 위아래 여백
                float h = screen / target;
                cam.rect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }
    }
}
