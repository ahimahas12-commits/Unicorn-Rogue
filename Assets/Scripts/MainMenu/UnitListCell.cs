using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>가운데 유닛 목록의 한 칸. 고르면 애니메이션 + 아래에 "추가" 버튼.</summary>
    public class UnitListCell : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public UIFrameAnimator anim;
        public Image selectFrame;
        public Button addButton;

        public void Bind(UnitData data)
        {
            anim.SetFrames(data != null ? data.idleFrames : null, data != null ? data.frameRate : 10f);
            SetSelected(false, false);
        }

        public void SetSelected(bool selected, bool canAdd)
        {
            selectFrame.enabled = selected;
            anim.SetPlaying(selected);
            addButton.gameObject.SetActive(selected);
            addButton.interactable = canAdd;
        }
    }
}
