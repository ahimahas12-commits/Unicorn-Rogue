using UnityEngine;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 차례인 유닛에서 겨눈 적까지 바닥에 그리는 주황 화살 (12-27). 선과 촉은 빌드 스크립트가 만들고 여기서는 자리만 바꾼다.
    /// </summary>
    public class AimArrow : MonoBehaviour
    {
        public LineRenderer line;
        [Tooltip("화살촉 (오른쪽을 향한 그림)")]
        public Transform head;
        [Tooltip("유닛 칸 중심에서 얼마나 아래로 지나가나")]
        public float drop = 0.72f;
        [Tooltip("시작 · 끝을 유닛에게서 떼는 거리")]
        public float startGap = 0.9f;
        public float endGap = 1.05f;
        [Tooltip("촉의 길이")]
        public float headLength = 0.4f;

        public void Show(Vector3 from, Vector3 to)
        {
            var a = new Vector3(from.x, from.y - drop, 0f);
            var b = new Vector3(to.x, to.y - drop, 0f);
            var d = b - a;
            float len = d.magnitude;
            if (len < startGap + endGap + headLength) { Hide(); return; }
            d /= len;
            var tip = b - d * endGap;
            var neck = tip - d * headLength;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (line != null)
            {
                line.positionCount = 2;
                line.SetPosition(0, a + d * startGap);
                line.SetPosition(1, neck);
            }
            if (head != null)
            {
                head.position = neck + d * (headLength * 0.5f);
                head.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
