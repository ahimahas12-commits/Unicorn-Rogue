using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue
{
    /// <summary>
    /// 세로 스크롤 목록: 키보드 커서(선택된 버튼)가 목록 밖으로 나가면 그만큼 스크롤해서 보이게 한다.
    /// 선택이 바뀔 때만 움직이므로 마우스 휠 스크롤과 다투지 않는다.
    /// </summary>
    public class ScrollFollowSelected : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public ScrollRect scroll;
        public float margin = 12f;

        private GameObject last;
        private readonly Vector3[] corners = new Vector3[4];

        private void LateUpdate()
        {
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            if (sel == last) return;
            last = sel;
            if (sel == null || scroll == null || scroll.content == null || scroll.viewport == null) return;
            if (!sel.transform.IsChildOf(scroll.content)) return;

            var vp = scroll.viewport;
            ((RectTransform)sel.transform).GetWorldCorners(corners);
            float top = vp.InverseTransformPoint(corners[1]).y;
            float bottom = vp.InverseTransformPoint(corners[0]).y;
            var r = vp.rect;

            var pos = scroll.content.anchoredPosition;
            if (top + margin > r.yMax) pos.y -= top + margin - r.yMax;
            else if (bottom - margin < r.yMin) pos.y += r.yMin - (bottom - margin);
            else return;

            float max = Mathf.Max(0f, scroll.content.rect.height - r.height);
            pos.y = Mathf.Clamp(pos.y, 0f, max);
            scroll.content.anchoredPosition = pos;
            scroll.velocity = Vector2.zero;
        }
    }
}
