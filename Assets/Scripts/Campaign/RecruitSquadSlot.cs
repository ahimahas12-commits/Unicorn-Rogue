using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.Campaign
{
    /// <summary>모병소 아래쪽에 보이는 부대 칸 하나 (보기만 한다). 방금 데려온 유닛은 금색 테두리.</summary>
    public class RecruitSquadSlot : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Image frame;
        public UIFrameAnimator anim;
        public Text nameText;
        public Text levelText;
        public Text emptyText;

        public Color filledColor = new Color(0.36f, 0.37f, 0.46f), emptyColor = new Color(0.23f, 0.24f, 0.29f), newColor = new Color(1f, 0.85f, 0.3f);

        /// <param name="open">쓸 수 있는 칸인가 (아니면 숨긴다)</param>
        public void Bind(SquadMember m, bool open, bool isNew)
        {
            gameObject.SetActive(open);
            if (!open) return;
            bool has = m != null && m.data != null;
            frame.color = isNew ? newColor : has ? filledColor : emptyColor;
            anim.SetFrames(has ? m.data.idleFrames : null, has ? m.data.frameRate : 10f);
            anim.SetPlaying(false);
            nameText.text = has ? (m.IsLeader ? "★" : "") + m.data.unitName : "";
            levelText.text = has ? $"Lv.{m.level}" : "";
            emptyText.gameObject.SetActive(!has);
        }
    }
}
