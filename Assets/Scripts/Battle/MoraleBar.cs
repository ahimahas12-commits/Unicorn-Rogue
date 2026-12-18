using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 사기 줄다리기 막대 (GDD 14.3). 칸 10개: 왼쪽 = 아군(파랑), 오른쪽 = 적군(빨강).
    /// 가운데(0)에서 시작해 아군이 밀면 파란 칸이 오른쪽으로 늘고, 적이 밀면 빨간 칸이 왼쪽으로 는다.
    /// 오브젝트는 URBattleSceneBuilder가 만든다. 여기서는 색 · 글자만 바꾼다.
    /// </summary>
    public class MoraleBar : MonoBehaviour
    {
        [Tooltip("왼쪽부터 칸 10개 (빌드 스크립트가 연결)")]
        public Image[] cells = new Image[BattleSimulator.MoraleMax * 2];
        [Tooltip("막대 왼쪽 글자 (아군 우세 · 압도)")]
        public Text allyLabel;
        [Tooltip("막대 오른쪽 글자 (적군 우세 · 압도)")]
        public Text enemyLabel;
        [Tooltip("막대 오른쪽 효과 설명 (예: 아군 우세: 공격 +10% · 치명 +10%p)")]
        public Text effectText;
        [Tooltip("막대 위에 잠깐 뜨는 큰 글자 (사기 붕괴!)")]
        public Text bigText;
        [Tooltip("가운데 숫자 칸 바탕")]
        public Image centerBadge;
        [Tooltip("가운데 숫자: 아군 - 적군 사기 차이 (+2 / 0 / -3)")]
        public Text centerValueText;
        [Tooltip("가운데 숫자 아래 상태 (균형 · 유리 · 우세 · 압도 / 불리 · 열세 · 위기)")]
        public Text centerStateText;

        public Color allyColor = new Color(0.3f, 0.55f, 1f, 1f);
        public Color enemyColor = new Color(1f, 0.32f, 0.28f, 1f);
        public Color flashColor = Color.white;

        private int value;
        private Coroutine anim;

        private void Awake()
        {
            if (bigText != null) bigText.text = "";
            SetInstant(0);
        }

        /// <summary>애니메이션 없이 값만 (전투 시작 때 0).</summary>
        public void SetInstant(int morale)
        {
            if (anim != null) { StopCoroutine(anim); anim = null; }
            transform.localScale = Vector3.one;
            if (bigText != null) bigText.text = "";
            value = morale;
            Paint();
        }

        /// <summary>사기 값이 바뀜 (collapse = 사기 붕괴 순간: 끝까지 차오른 뒤 번쩍).</summary>
        public void Set(int morale, bool collapse, float speed)
        {
            if (!isActiveAndEnabled) { SetInstant(morale); return; }
            if (anim != null) { StopCoroutine(anim); transform.localScale = Vector3.one; Paint(); }
            anim = StartCoroutine(collapse ? Collapse(morale, speed) : Punch(morale, speed));
        }

        /// <summary>
        /// 사기가 밀림 (GDD 18.1 ⑥): 바뀐 칸이 하얗게 반짝이고, 막대 아래에 "아군 사기 +1" 글자가 잠깐 뜬다.
        /// </summary>
        private IEnumerator Punch(int morale, float speed)
        {
            int before = value;
            value = morale;
            Paint();
            int diff = morale - before;
            float s = Mathf.Max(0.1f, speed);
            if (diff != 0 && bigText != null)
            {
                bigText.text = diff > 0 ? $"아군 사기 +{diff}" : $"적군 사기 +{-diff}";
                bigText.color = diff > 0 ? allyColor : enemyColor;
            }
            // 바뀐 칸 (before ~ morale 사이) 반짝
            int half = BattleSimulator.MoraleMax;
            int lo = half + Mathf.Min(before, morale), hi = half + Mathf.Max(before, morale);
            float t = 0f, dur = 0.6f / s;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k01 = Mathf.Clamp01(t / dur);
                float k = 1f + 0.12f * Mathf.Sin(Mathf.Min(1f, k01 * 1.8f) * Mathf.PI);
                transform.localScale = new Vector3(k, k, 1f);
                bool on = Mathf.Repeat(t * s * 8f, 1f) < 0.5f;
                for (int i = lo; i < hi && i < cells.Length; i++)
                    if (i >= 0 && cells[i] != null) cells[i].color = on ? flashColor : (i < half + value ? allyColor : enemyColor);
                yield return null;
            }
            transform.localScale = Vector3.one;
            Paint();
            yield return new WaitForSeconds(0.9f / s); // 사기 글자를 읽을 여유 (12-18)
            if (bigText != null) bigText.text = "";
            anim = null;
        }

        private IEnumerator Collapse(int after, float speed)
        {
            // 끝까지 밀린 모습 → 전부 번쩍 → 우세 칸으로 돌아감
            int full = after > 0 ? BattleSimulator.MoraleMax : -BattleSimulator.MoraleMax;
            value = full;
            Paint();
            if (bigText != null)
            {
                bigText.text = (after > 0 ? "적군" : "아군") + " 사기 붕괴!";
                bigText.color = after > 0 ? allyColor : enemyColor;
            }
            float s = Mathf.Max(0.1f, speed);
            for (int i = 0; i < 3; i++)
            {
                foreach (var c in cells) if (c != null) c.color = flashColor;
                transform.localScale = new Vector3(1.18f, 1.18f, 1f);
                yield return new WaitForSeconds(0.08f / s);
                Paint();
                transform.localScale = Vector3.one;
                yield return new WaitForSeconds(0.08f / s);
            }
            yield return new WaitForSeconds(0.3f / s);
            value = after;
            Paint();
            yield return new WaitForSeconds(0.5f / s);
            if (bigText != null) bigText.text = "";
            anim = null;
        }

        private void Paint()
        {
            int half = BattleSimulator.MoraleMax;
            int blue = half + value; // 왼쪽부터 파란 칸 수
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != null) cells[i].color = i < blue ? allyColor : enemyColor;
            if (centerValueText != null)
            {
                centerValueText.text = value > 0 ? "+" + value : value.ToString();
                centerValueText.color = value > 0 ? allyColor : value < 0 ? enemyColor : Color.white;
            }
            if (centerStateText != null) centerStateText.text = CenterState(value);
            if (allyLabel != null) allyLabel.text = StateName(value);
            if (enemyLabel != null) enemyLabel.text = StateName(-value);
            if (effectText != null)
            {
                string ally = StateName(value), enemy = StateName(-value);
                if (ally != "") { effectText.text = $"아군 {ally}: {BattleSimulator.MoraleEffectText(ally)}"; effectText.color = allyColor; }
                else if (enemy != "") { effectText.text = $"적군 {enemy}: {BattleSimulator.MoraleEffectText(enemy)}"; effectText.color = enemyColor; }
                else effectText.text = "";
            }
        }

        /// <summary>아군 입장 상태: 0 균형, ±1 유리/불리, 우세/열세, 압도/위기.</summary>
        private static string CenterState(int m)
        {
            if (m >= BattleSimulator.MoraleDominateAt) return "압도";
            if (m >= BattleSimulator.MoraleAdvantageAt) return "우세";
            if (m > 0) return "유리";
            if (m == 0) return "균형";
            if (m <= -BattleSimulator.MoraleDominateAt) return "위기";
            if (m <= -BattleSimulator.MoraleAdvantageAt) return "열세";
            return "불리";
        }

        private static string StateName(int m) =>
            m >= BattleSimulator.MoraleDominateAt ? "압도" : m >= BattleSimulator.MoraleAdvantageAt ? "우세" : "";
    }
}
