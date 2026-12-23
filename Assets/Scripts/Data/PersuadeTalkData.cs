using System;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>유닛 성격 (회유 대화, GDD 19장). 성격마다 묻는 것이 비슷해서, 몇 번 해 보면 어떤 답을 좋아할지 읽을 수 있다.</summary>
    public enum Personality
    {
        None = 0,
        Loyalty,  // 의리
        Wealth,   // 재물
        Valor,    // 용맹
        Timid,    // 겁
        Ambition, // 출세
        Homeland, // 고향
    }

    [Serializable]
    public class PersuadeAnswer
    {
        [TextArea(1, 2)] public string text;
        [Tooltip("이 답을 고르면 회유 확률이 바뀌는 양 (%p). 좋아함 +25 · 보통 0 · 싫어함 −25")]
        public int effect;
    }

    [Serializable]
    public class PersuadeQuestion
    {
        [TextArea(1, 3)] public string question;
        [Tooltip("답 3개 (보여줄 때는 순서를 섞는다)")]
        public PersuadeAnswer[] answers = new PersuadeAnswer[3];
    }

    [Serializable]
    public class PersonalityTalk
    {
        public Personality personality;
        [Tooltip("성격 이름 (의리 · 재물 …)")]
        public string name;
        public PersuadeQuestion[] questions;
        [Tooltip("회유 성공 때 적의 대사")]
        public string successLine;
        [Tooltip("회유 실패 때 적의 대사")]
        public string failLine;
    }

    /// <summary>
    /// 회유 대화 데이터 (1번 메뉴 '유닛 데이터 만들기'가 만든다). 성격마다 질문 묶음 + 답 3개.
    /// 문장을 늘리려면 빌드 스크립트 표에 질문을 더하고 1번 메뉴를 다시 실행한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Persuade Talk", fileName = "PersuadeTalk")]
    public class PersuadeTalkData : ScriptableObject
    {
        public PersonalityTalk[] talks;
        [Tooltip("대기 칸이 꽉 차서 데려갈 수 없을 때 적의 대사")]
        public string fullLine = "더 이상 나를 받아줄 수 없나 보네. 그럼 이만 물러날게.";
        [Tooltip("답을 골랐을 때 반응 (좋아함 · 보통 · 싫어함)")]
        public string likeReaction = "마음이 움직인 것 같다!";
        public string neutralReaction = "별 반응이 없다.";
        public string dislikeReaction = "표정이 굳었다…";

        /// <summary>그 성격의 대화 (없으면 첫 번째).</summary>
        public PersonalityTalk Talk(Personality p)
        {
            if (talks == null || talks.Length == 0) return null;
            foreach (var t in talks) if (t != null && t.personality == p) return t;
            return talks[0];
        }
    }
}
