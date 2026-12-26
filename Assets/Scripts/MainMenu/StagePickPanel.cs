using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// [PR]을 누르면 뜨는 구간 고르기 창 (12-23, 시험용, GDD 19장).
    /// 첫 구간 = 고른 부대로 처음부터. 뒤 구간 = 고른 리더 + 자동 부대 (PrTestSquad).
    /// 아래 줄 = 보스만 테스트 (12-24): 고른 부대로 보스 한 번만 싸우고 돌아온다.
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
        [Tooltip("보스만 테스트 버튼 (i번째 = i번째 단계의 보스)")]
        public Button[] bossButtons = new Button[BossTestNames.Length];
        public Text bossInfoText;
        public Button closeButton;

        /// <summary>보스만 테스트할 수 있는 보스 이름 (단계 순서). 보스를 하나씩 고치면서 늘린다.</summary>
        public static readonly string[] BossTestNames = { "산적두목", "진응" };

        private System.Action<int> picked;
        private System.Action<int> bossPicked;

        public void Open(PrStory story, int startCount, System.Action<int> onPicked, System.Action<int> onBossPicked)
        {
            picked = onPicked;
            bossPicked = onBossPicked;
            for (int i = 0; i < bossButtons.Length; i++)
                if (bossButtons[i] != null) bossButtons[i].gameObject.SetActive(i < story.stages.Length);
            if (bossInfoText != null)
            {
                var levels = new System.Collections.Generic.List<string>(); // 보스마다 부대를 올려 주는 레벨
                for (int i = 0; i < BossTestNames.Length && i < story.stages.Length; i++) levels.Add($"{BossTestNames[i]} Lv.{PrTestSquad.BossLevel(i)}");
                bossInfoText.text = $"보스만 테스트  <size=20><color=#aab0bd>내가 고른 {startCount}명 · {string.Join(" · ", levels)} · 얻는 것 없음</color></size>";
            }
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
            bossPicked = null;
            p(i);
        }

        /// <summary>보스만 테스트: i번째 단계의 보스.</summary>
        public void OnClickBoss(int i)
        {
            var p = bossPicked;
            if (p == null) return;
            picked = null;
            bossPicked = null;
            p(i);
        }

        public void OnClickClose()
        {
            picked = null;
            bossPicked = null;
            gameObject.SetActive(false);
        }
    }
}
