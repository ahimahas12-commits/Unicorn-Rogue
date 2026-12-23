using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// [PR]을 누르면 뜨는 구간 고르기 창 (12-23, 시험용, GDD 19장).
    /// 첫 구간 = 고른 부대로 처음부터. 뒤 구간 = 고른 리더 + 자동 부대 (PrTestSquad).
    /// 오브젝트는 빌드 스크립트 (3번 메뉴)가 만든다.
    /// </summary>
    public class StagePickPanel : MonoBehaviour
    {
        public const int MaxStages = 4;

        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        public Button[] stageButtons = new Button[MaxStages];
        public Text[] nameTexts = new Text[MaxStages];
        public Text[] infoTexts = new Text[MaxStages];
        public Button closeButton;

        private System.Action<int> picked;

        public void Open(PrStory story, int startCount, System.Action<int> onPicked)
        {
            picked = onPicked;
            if (titleText != null) titleText.text = $"{story.storyName}  <size=24><color=#aab0bd>어디부터 시작할까?</color></size>";
            for (int i = 0; i < stageButtons.Length; i++)
            {
                bool has = i < story.stages.Length;
                if (stageButtons[i] == null) continue;
                stageButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                int first = i * PrRun.BattlesPerSegment + 1;
                nameTexts[i].text = $"{story.stages[i].stageName}  <size=20><color=#aab0bd>전투 {first}~{first + PrRun.BattlesPerSegment - 1}</color></size>";
                infoTexts[i].text = i == 0
                    ? $"내가 고른 {startCount}명 · Lv.1"
                    : $"자동 부대 {story.stages[i].allyCount}명 · Lv.{PrTestSquad.StageLevel(i)}";
            }
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
        }

        public void OnClickStage(int i)
        {
            var p = picked;
            if (p == null) return;
            picked = null; // 두 번 눌러도 한 번만
            p(i);
        }

        public void OnClickClose()
        {
            picked = null;
            gameObject.SetActive(false);
        }
    }
}
