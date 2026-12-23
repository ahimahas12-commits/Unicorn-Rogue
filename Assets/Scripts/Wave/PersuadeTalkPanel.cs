using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnicornRogue.Battle;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 회유 대화 창 (GDD 19장, PR 모드). 오브젝트는 빌드 스크립트 (4번 메뉴)가 만든다.
    ///   적 그림 · 이름 → 질문 + 답 3개 (클릭 · 키보드 1 · 2 · 3 · ↑↓ + 엔터) → 반응 · 확률 → 결과 대사.
    ///   문장은 저절로 넘어가지 않는다: [계속] 클릭 · 스페이스 · 엔터.
    /// </summary>
    public class PersuadeTalkPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Image portrait;
        public Text nameText;
        public Text lineText;
        [Tooltip("회유 확률 줄")]
        public Text chanceText;
        public Button[] answerButtons = new Button[3];
        public Text[] answerLabels = new Text[3];
        public Button nextButton;
        [Tooltip("문장이 뜬 뒤 이 시간 동안은 넘기기 입력을 받지 않는다 (연타로 문장이 스쳐 지나가지 않게, 12-21)")]
        public float minShowSeconds = 0.35f;

        /// <summary>Ask에서 고른 답 (보여준 순서 기준 0~2)</summary>
        public int Picked { get; private set; } = -1;

        private bool asking;
        private bool nextRequested;
        private int openedFrame;

        public void OnClickAnswer(int i) { if (asking) Picked = i; }
        public void OnClickNext() { nextRequested = true; }

        /// <summary>창을 연다: 대화 상대 그림 · 이름.</summary>
        public void Open(BattleUnit enemy)
        {
            gameObject.SetActive(true);
            openedFrame = Time.frameCount;
            if (portrait != null)
            {
                var f = enemy != null ? enemy.data.idleFrames : null;
                portrait.sprite = f != null && f.Length > 0 ? f[0] : null;
                portrait.enabled = portrait.sprite != null;
                var sc = portrait.rectTransform.localScale;
                sc.x = -Mathf.Abs(sc.x); // 적은 왼쪽을 본다
                portrait.rectTransform.localScale = sc;
            }
            if (nameText != null) nameText.text = enemy != null ? enemy.data.unitName + $" <size=20><color=#cccccc>Lv{Persuasion.LevelOf(enemy)}</color></size>" : "";
            if (lineText != null) lineText.text = "";
            if (chanceText != null) chanceText.text = "";
            ShowAnswers(null);
            if (nextButton != null) nextButton.gameObject.SetActive(false);
        }

        public void Close()
        {
            asking = false;
            gameObject.SetActive(false);
        }

        /// <summary>질문 + 답 3개. 고를 때까지 기다린다 → Picked.</summary>
        public IEnumerator Ask(string question, string[] answers, string chanceLine)
        {
            Picked = -1;
            if (lineText != null) lineText.text = question;
            if (chanceText != null) chanceText.text = chanceLine;
            if (nextButton != null) nextButton.gameObject.SetActive(false);
            ShowAnswers(answers);
            yield return null; // 창을 연 키 입력이 바로 답으로 읽히지 않게
            asking = true;
            while (Picked < 0)
            {
                var kb = Keyboard.current;
                if (kb != null && Time.frameCount > openedFrame)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Picked = 0;
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Picked = 1;
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Picked = 2;
                }
                if (Picked >= (answers != null ? answers.Length : 0)) Picked = -1;
                yield return null;
            }
            asking = false;
            ShowAnswers(null);
        }

        /// <summary>한 줄 보여주고 [계속] · 스페이스 · 엔터 · 클릭을 기다린다.</summary>
        public IEnumerator Say(string line, string chanceLine)
        {
            if (lineText != null) lineText.text = line;
            if (chanceText != null && chanceLine != null) chanceText.text = chanceLine;
            ShowAnswers(null);
            if (nextButton != null)
            {
                nextButton.gameObject.SetActive(true);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(nextButton.gameObject);
            }
            yield return null; // 답을 고른 그 키가 바로 넘기지 않게
            float shownAt = Time.unscaledTime;
            nextRequested = false;
            while (!nextRequested)
            {
                // 문장이 막 떴을 때 들어온 입력 (연타 · 버튼 클릭)은 버린다
                if (Time.unscaledTime - shownAt < minShowSeconds) { nextRequested = false; yield return null; continue; }
                var kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    nextRequested = true;
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) nextRequested = true;
                yield return null;
            }
            nextRequested = false;
            if (nextButton != null) nextButton.gameObject.SetActive(false);
            yield return null; // 같은 키가 다음 창 (명령 칸)으로 넘어가지 않게
        }

        private void ShowAnswers(string[] answers)
        {
            for (int i = 0; i < answerButtons.Length; i++)
            {
                bool on = answers != null && i < answers.Length;
                if (answerButtons[i] != null) answerButtons[i].gameObject.SetActive(on);
                if (on && answerLabels != null && i < answerLabels.Length && answerLabels[i] != null)
                    answerLabels[i].text = $"{i + 1}. {answers[i]}";
            }
            if (answers != null && answerButtons.Length > 0 && answerButtons[0] != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(answerButtons[0].gameObject);
        }
    }
}
