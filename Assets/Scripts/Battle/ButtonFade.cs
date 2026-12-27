using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>못 누르는 동안 버튼 전체를 흐리게 (Button의 색 바꾸기는 그림 한 장에만 걸려서, 여러 장으로 된 카드 모양 버튼에 쓴다).</summary>
    public class ButtonFade : MonoBehaviour
    {
        public Button button;
        public CanvasGroup group;
        public float disabledAlpha = 0.45f;

        private void OnEnable() => Apply();
        private void LateUpdate() => Apply();

        private void Apply()
        {
            if (button == null || group == null) return;
            float a = button.interactable ? 1f : disabledAlpha;
            if (!Mathf.Approximately(group.alpha, a)) group.alpha = a;
        }
    }
}
