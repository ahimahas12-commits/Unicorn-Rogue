using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace UnicornRogue
{
    /// <summary>흰 테두리를 그리지 않는 칸 (고르면 스스로 금색으로 표시하는 것: 지도의 땅, 편성의 유닛 칸).</summary>
    public interface INoCursorFrame { }

    /// <summary>
    /// 키보드 커서 (씬마다 하나, 빌드 스크립트가 만든다). 지금 고른 버튼 위에 얇은 흰 테두리를 그린다.
    ///   · 방향키 이동 · 엔터 누르기는 유니티 UI 기본 기능 (EventSystem), 스페이스는 여기서 엔터와 똑같이
    ///   · 여기서는: 창이 열리면 첫 칸에 커서 놓기, 커서가 지금 창 밖으로 나가지 않게, 아무것도 안 골랐을 때 방향키 → 커서 다시 놓기,
    ///     Esc · Backspace → 지금 창의 뒤로/닫기
    /// </summary>
    public class KeyboardCursor : MonoBehaviour
    {
        [Tooltip("테두리 그림 (꺼진 상태로 시작)")]
        public RectTransform frame;
        [Tooltip("버튼보다 얼마나 크게 그릴지 (픽셀)")]
        public float pad = 6f;

        private KeyboardScope lastTop;
        private GameObject lastSelected;

        private void LateUpdate()
        {
            var es = EventSystem.current;
            var top = KeyboardScope.Top;
            if (es == null || top == null)
            {
                SetFrame(null);
                lastTop = null;
                return;
            }

            // 창이 바뀜 (열림 · 닫힘) → 그 창에서 마지막 자리, 처음이면 첫 칸
            if (top != lastTop)
            {
                lastTop = top;
                var go = top.Contains(top.LastSelected) ? top.LastSelected : top.FirstValid();
                es.SetSelectedGameObject(go);
            }

            var cur = es.currentSelectedGameObject;
            // 창 밖으로 나갔거나 꺼졌으면 되돌린다
            if (cur != null && !top.Contains(cur))
            {
                es.SetSelectedGameObject(top.Contains(lastSelected) ? lastSelected : top.FirstValid());
                cur = es.currentSelectedGameObject;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                // 빈 곳을 클릭해 커서가 없어졌으면 방향키 · 스페이스로 다시 놓는다
                if (cur == null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame
                    || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame
                    || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    es.SetSelectedGameObject(top.Contains(lastSelected) ? lastSelected : top.FirstValid());
                    cur = es.currentSelectedGameObject;
                }
                // 엔터는 유니티 UI 기본 '누르기'. 스페이스도 똑같이 누르게 한다
                else if (cur != null && kb.spaceKey.wasPressedThisFrame)
                    ExecuteEvents.Execute(cur, new BaseEventData(es), ExecuteEvents.submitHandler);
                if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                    top.onCancel?.Invoke();
            }

            if (cur != null && top.Contains(cur))
            {
                lastSelected = cur;
                top.LastSelected = cur;
            }
            SetFrame(cur != null && cur.activeInHierarchy && cur.GetComponent<INoCursorFrame>() == null ? cur.transform as RectTransform : null);
        }

        private void SetFrame(RectTransform target)
        {
            if (frame == null) return;
            if (target == null)
            {
                if (frame.gameObject.activeSelf) frame.gameObject.SetActive(false);
                return;
            }
            if (!frame.gameObject.activeSelf) frame.gameObject.SetActive(true);
            var parent = (RectTransform)frame.parent;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 a = parent.InverseTransformPoint(corners[0]);
            Vector3 b = parent.InverseTransformPoint(corners[2]);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.localPosition = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
            frame.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + pad * 2f, Mathf.Abs(b.y - a.y) + pad * 2f);
        }
    }
}
