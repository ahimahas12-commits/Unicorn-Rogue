using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 숙련도 창 (GDD 12.16 · 21장 ③): 유닛 종류마다 0~5단계, 그 계열 병법서로만 한 단계씩 올린다 (공적은 안 씀, 12-21).
    ///   1 = 패시브 1 · 2 = 액티브 2 · 3 = 패시브 2 · 4 = 액티브 3 · 5 = 패시브 3.
    ///   기술은 숙련도만 채우면 레벨과 상관없이 열린다 (테스트 스위치 '스킬 전부 열림'을 끄면, 12-22).
    /// 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class MasteryPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        [Tooltip("1~5단계 줄")]
        public Text[] stepTexts = new Text[MetaProgress.MaxMastery];
        public Image[] stepBacks = new Image[MetaProgress.MaxMastery];
        [Tooltip("줄 오른쪽 끝: 필요한 병법서 (또는 완료), 오른쪽 정렬 (12-21)")]
        public Text[] stepCostTexts = new Text[MetaProgress.MaxMastery];
        [Tooltip("다음에 올릴 단계 줄의 노란 테두리 (12-21)")]
        public Outline[] stepOutlines = new Outline[MetaProgress.MaxMastery];
        [Tooltip("단계 줄을 누르면 그 단계 기술 설명을 본다 (12-21)")]
        public Button[] stepButtons = new Button[MetaProgress.MaxMastery];
        [Tooltip("지금 설명을 보고 있는 줄 (다음 단계가 아닐 때) 흰 테두리")]
        public Outline[] stepSelectOutlines = new Outline[MetaProgress.MaxMastery];
        [Tooltip("단계 줄 아래: 고른 단계 (처음엔 다음 단계)에서 열리는 기술 이름 · 설명 (12-21)")]
        public Text detailTitle;
        public Text detailText;
        public Text bookText;
        public Text messageText;
        public Button raiseButton;
        public Text raiseLabel;
        public Button closeButton;

        [Tooltip("이미 올린 단계: 칸은 칠하지 않고 흰 글씨 (12-21)")]
        public Color doneColor = new Color(0.13f, 0.14f, 0.18f, 1f);
        [Tooltip("다음에 올릴 단계 (하이라이트, 노란 테두리와 함께)")]
        public Color nextColor = new Color(0.34f, 0.29f, 0.15f, 1f);
        public Color lockedColor = new Color(0.13f, 0.14f, 0.18f, 1f);
        public Color lockedTextColor = new Color(0.55f, 0.56f, 0.62f);

        private UnitData unit;
        private System.Action closed;
        private int viewStep; // 설명 칸에 보이는 단계 (1~5). 다음 단계가 아니면 [올리기]를 막는다

        public void Open(UnitData data, System.Action onClosed)
        {
            unit = data;
            closed = onClosed;
            if (unit == null) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (messageText != null) messageText.text = "";
            viewStep = 0; // 다음 단계
            Refresh();
        }

        /// <summary>단계 줄 클릭: 그 단계 기술 설명 보기 (다음 단계가 아니면 [올리기] 비활성, 12-21).</summary>
        public void OnClickStep(int step)
        {
            if (unit == null) return;
            viewStep = step;
            Refresh();
            if (messageText != null)
                messageText.text = ViewingNext() || MetaProgress.Mastery(unit) >= MetaProgress.MaxMastery ? "" : "<color=#aaaaaa>올리려면 노란 줄 (다음 단계)을 고르세요</color>";
        }

        public void OnClickRaise()
        {
            if (unit == null) return;
            int before = MetaProgress.Mastery(unit);
            if (!ViewingNext()) return;
            if (MetaProgress.RaiseMastery(unit))
            {
                viewStep = 0; // 새 다음 단계로
                int now = MetaProgress.Mastery(unit);
                if (messageText != null) messageText.text = $"<color=#7dff8a>{now}단계가 되었다!</color>  {StepText(unit, now)}";
            }
            else if (messageText != null)
                messageText.text = before >= MetaProgress.MaxMastery ? "이미 모두 올렸다." : "<color=#ff8a7a>병법서가 모자라다.</color>";
            Refresh();
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            var c = closed;
            closed = null;
            c?.Invoke();
        }

        private void Refresh()
        {
            int m = MetaProgress.Mastery(unit);
            if (viewStep < 1 || viewStep > MetaProgress.MaxMastery) viewStep = Mathf.Min(m + 1, MetaProgress.MaxMastery);
            var cls = MetaProgress.BookClassOf(unit);
            string book = CampaignProgress.ClassShort(cls) + "병서";
            if (titleText != null) titleText.text = $"{unit.unitName} 숙련도  <color=#ffd27a>{m} / {MetaProgress.MaxMastery}</color>";
            for (int k = 1; k <= MetaProgress.MaxMastery; k++)
            {
                int i = k - 1;
                bool done = m >= k, next = m == k - 1;
                // 12-21: 올린 단계 = 흰 글씨만, 다음 단계 = 하이라이트 (밝은 칸 + 노란 테두리), 그 뒤 = 회색
                var textColor = done || next ? Color.white : lockedTextColor;
                if (i < stepTexts.Length && stepTexts[i] != null)
                {
                    stepTexts[i].text = $"{k}단계   {StepText(unit, k)}";
                    stepTexts[i].color = textColor;
                }
                if (stepCostTexts != null && i < stepCostTexts.Length && stepCostTexts[i] != null)
                {
                    stepCostTexts[i].text = done ? "완료" : $"{book} {MetaProgress.MasteryBookCost[i]}권";
                    stepCostTexts[i].color = next ? new Color(1f, 0.85f, 0.45f) : textColor;
                }
                if (i < stepBacks.Length && stepBacks[i] != null) stepBacks[i].color = done ? doneColor : next ? nextColor : lockedColor;
                if (stepOutlines != null && i < stepOutlines.Length && stepOutlines[i] != null) stepOutlines[i].enabled = next;
                if (stepSelectOutlines != null && i < stepSelectOutlines.Length && stepSelectOutlines[i] != null)
                    stepSelectOutlines[i].enabled = k == viewStep && !next;
            }
            FillDetail();
            int have = MetaProgress.Books(cls);
            int need = MetaProgress.NextMasteryCost(unit);
            if (bookText != null) bookText.text = $"가진 {book}: <color=#ffd27a>{have}권</color>";
            bool can = m < MetaProgress.MaxMastery && have >= need && ViewingNext();
            if (raiseButton != null) raiseButton.interactable = can;
            if (raiseLabel != null) raiseLabel.text = m >= MetaProgress.MaxMastery ? "모두 올림" : $"올리기 ({book} {need}권)";
        }

        /// <summary>설명 칸이 다음에 올릴 단계를 보고 있나 (아니면 [올리기] 비활성).</summary>
        private bool ViewingNext() => unit != null && viewStep == MetaProgress.Mastery(unit) + 1;

        /// <summary>단계 줄 아래 설명 칸: 고른 단계 (처음엔 다음 단계)에서 열리는 기술 (12-21).</summary>
        private void FillDetail()
        {
            int k = viewStep;
            string title = StepText(unit, k), body = StepDescription(unit, k);
            if (detailTitle != null) detailTitle.text = title;
            if (detailText != null) detailText.text = body;
        }

        /// <summary>그 단계에서 열리는 기술의 설명 글 (없으면 "").</summary>
        public static string StepDescription(UnitData u, int step)
        {
            for (int i = 0; i < UnitData.PassiveMasterySteps.Length; i++)
                if (UnitData.PassiveMasterySteps[i] == step)
                {
                    var p = u != null && u.learnablePassives != null && i < u.learnablePassives.Length ? u.learnablePassives[i] : null;
                    return p != null ? p.description : "";
                }
            for (int i = 0; i < UnitData.ActiveMasterySteps.Length; i++)
                if (UnitData.ActiveMasterySteps[i] == step)
                {
                    var a = u != null && u.learnableActives != null && i < u.learnableActives.Length ? u.learnableActives[i] : null;
                    return a != null ? a.description : "";
                }
            return "";
        }

        /// <summary>그 단계에서 열리는 것</summary>
        public static string StepText(UnitData u, int step)
        {
            for (int i = 0; i < UnitData.PassiveMasterySteps.Length; i++)
                if (UnitData.PassiveMasterySteps[i] == step)
                {
                    var p = u != null && u.learnablePassives != null && i < u.learnablePassives.Length ? u.learnablePassives[i] : null;
                    return $"패시브 「{(p != null ? p.skillName : "-")}」";
                }
            for (int i = 0; i < UnitData.ActiveMasterySteps.Length; i++)
                if (UnitData.ActiveMasterySteps[i] == step)
                {
                    var a = u != null && u.learnableActives != null && i < u.learnableActives.Length ? u.learnableActives[i] : null;
                    return $"액티브 「{(a != null ? a.skillName : "-")}」";
                }
            return "";
        }
    }
}
