using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 우리 부대의 사기 막대 (GDD 14.3, 12-24 다시 만듦). 왼쪽 숫자 칸 + 칸 10개: 남은 사기만큼 왼쪽부터 켜진다.
    /// 평소 = 파랑, 동요 (4 이하) = 주황, 공포 (2 이하) = 빨강. 오른쪽에 지금 걸린 벌칙.
    /// 오브젝트는 URBattleSceneBuilder가 만든다. 여기서는 색 · 글자만 바꾼다.
    /// </summary>
    public class MoraleBar : MonoBehaviour
    {
        [Tooltip("왼쪽부터 칸 10개 (빌드 스크립트가 연결)")]
        public Image[] cells = new Image[BattleSimulator.MoraleMax];
        [Tooltip("막대 오른쪽: 낮은 사기의 벌칙 (예: 동요: 명중 −10%p · 적 치명 +10%p)")]
        public Text effectText;
        [Tooltip("막대 아래에 잠깐 뜨는 큰 글자 (사기 −1)")]
        public Text bigText;
        [Tooltip("숫자 칸: 지금 사기")]
        public Text valueText;
        [Tooltip("숫자 아래 상태 (사기 · 동요 · 공포)")]
        public Text stateText;

        public Color normalColor = new Color(0.3f, 0.55f, 1f, 1f);
        public Color shakenColor = new Color(1f, 0.6f, 0.2f, 1f);
        public Color fearColor = new Color(1f, 0.32f, 0.28f, 1f);
        public Color emptyColor = new Color(0.22f, 0.22f, 0.26f, 1f);
        public Color flashColor = Color.white;
        [Tooltip("'사기 +2' · '사기 −1' 글자 색")]
        public Color upColor = new Color(0.55f, 0.8f, 1f, 1f);
        public Color downColor = new Color(1f, 0.45f, 0.35f, 1f);

        private int value = BattleSimulator.MoraleMax;
        private Coroutine anim;

        private void Awake()
        {
            SetInstant(value);
        }

        /// <summary>애니메이션 없이 값만 (전투 시작 때).</summary>
        public void SetInstant(int morale)
        {
            if (anim != null) { StopCoroutine(anim); anim = null; }
            transform.localScale = Vector3.one;
            if (bigText != null) bigText.text = "";
            value = morale;
            Paint();
        }

        /// <summary>사기 값이 바뀜: 바뀐 칸이 반짝이고 막대 아래에 "사기 −1" 글자가 잠깐 뜬다.</summary>
        public void Set(int morale, float speed)
        {
            if (!isActiveAndEnabled) { SetInstant(morale); return; }
            if (anim != null) { StopCoroutine(anim); transform.localScale = Vector3.one; }
            anim = StartCoroutine(Punch(morale, speed));
        }

        private IEnumerator Punch(int morale, float speed)
        {
            int before = value;
            value = morale;
            Paint();
            int diff = morale - before;
            float s = Mathf.Max(0.1f, speed);
            if (bigText != null)
            {
                bigText.text = diff > 0 ? $"사기 +{diff}" : diff < 0 ? $"사기 −{-diff}" : "";
                bigText.color = diff > 0 ? upColor : downColor;
            }
            int lo = Mathf.Min(before, morale), hi = Mathf.Max(before, morale);
            float t = 0f, dur = 0.6f / s;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k01 = Mathf.Clamp01(t / dur);
                float k = 1f + 0.12f * Mathf.Sin(Mathf.Min(1f, k01 * 1.8f) * Mathf.PI);
                transform.localScale = new Vector3(k, k, 1f);
                bool on = Mathf.Repeat(t * s * 8f, 1f) < 0.5f;
                for (int i = lo; i < hi && i < cells.Length; i++)
                    if (cells[i] != null) cells[i].color = on ? flashColor : CellColor(i);
                yield return null;
            }
            transform.localScale = Vector3.one;
            Paint();
            yield return new WaitForSeconds(0.9f / s); // 사기 글자를 읽을 여유 (12-18)
            if (bigText != null) bigText.text = "";
            anim = null;
        }

        private Color StateColor() =>
            value <= BattleSimulator.MoraleFearAt ? fearColor : value <= BattleSimulator.MoraleShakenAt ? shakenColor : normalColor;

        private Color CellColor(int i) => i < value ? StateColor() : emptyColor;

        private void Paint()
        {
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != null) cells[i].color = CellColor(i);
            string state = BattleSimulator.MoraleStateName(value);
            if (valueText != null)
            {
                valueText.text = value.ToString();
                valueText.color = state == "" ? Color.white : StateColor();
            }
            if (stateText != null) stateText.text = state == "" ? "사기" : state;
            if (effectText != null)
            {
                effectText.text = state == "" ? "" : $"{state}: {BattleSimulator.MoraleEffectText(state)}";
                effectText.color = StateColor();
            }
        }
    }
}
