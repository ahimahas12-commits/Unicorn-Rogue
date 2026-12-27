using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 편성 화면의 한 줄 (12-27): 왼쪽 그림 · 이름 · 효과 한 줄 · 오른쪽에 기력 구슬이나 꼬리표 (고유 · 리더 · 정예).
    /// 기술 · 고유 패시브 · 리더 효과가 같은 모양을 쓴다. 보기만 하고, 마우스나 키보드 커서가 오면 자세한 설명이 위에 뜬다.
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 그림 · 글 · 색만 바꾼다.
    /// </summary>
    public class FormationSkillCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, INoCursorFrame
    {
        [Header("빌드 스크립트가 연결")]
        public FormationView owner;
        [Tooltip("누르는 일은 없고 키보드 커서용")]
        public Button button;
        public Image frame;
        [Tooltip("그림 뒤 색 칸")]
        public Image tile;
        public Image icon;
        public Text nameText;
        [Tooltip("효과 한 줄")]
        public Text descText;
        [Tooltip("오른쪽 위: 고유 · 리더 · 정예, 잠긴 기술은 여는 방법")]
        public Text tagText;
        [Tooltip("드는 기력 구슬 (오른쪽 끝부터, 기술 줄만)")]
        public Image[] orbs = new Image[0];
        [Tooltip("잠긴 기술: 그림 위의 자물쇠")]
        public GameObject lockRoot;

        [Header("색")]
        public Color frameColor = new Color(0.27f, 0.28f, 0.34f);
        public Color hoverColor = Color.white;
        public Color tileColor = Color.white;
        public Color tagColor = Color.white;
        public Color descColor = new Color(0.71f, 0.74f, 0.8f);
        public Color lockedTile = new Color(0.133f, 0.141f, 0.176f);
        public Color lockedIcon = new Color(0.3f, 0.3f, 0.33f);
        public Color lockedName = new Color(0.49f, 0.5f, 0.56f);
        public Color lockedDesc = new Color(0.4f, 0.42f, 0.48f);
        public Color lockedTag = new Color(0.66f, 0.69f, 0.75f);

        private string title, full;

        /// <param name="picture">왼쪽 그림 (null이면 만들어 둔 그림 그대로)</param>
        /// <param name="line">효과 한 줄</param>
        /// <param name="detail">마우스를 올렸을 때의 자세한 설명</param>
        /// <param name="tag">오른쪽 위 글 (잠겼으면 여는 방법)</param>
        /// <param name="energy">드는 기력 (구슬 수)</param>
        public void Set(Sprite picture, string skillName, string line, string detail, bool open, string tag, int energy = 0)
        {
            title = skillName;
            full = detail;
            if (picture != null) icon.sprite = picture;
            nameText.text = skillName;
            descText.text = line;
            tagText.text = tag;
            nameText.color = open ? Color.white : lockedName;
            descText.color = open ? descColor : lockedDesc;
            tagText.color = open ? tagColor : lockedTag;
            tile.color = open ? tileColor : lockedTile;
            icon.color = open ? Color.white : lockedIcon;
            if (lockRoot != null) lockRoot.SetActive(!open);
            for (int i = 0; i < orbs.Length; i++) orbs[i].gameObject.SetActive(open && i < energy);
        }

        private void Hover(bool on)
        {
            frame.color = on ? hoverColor : frameColor;
            if (owner == null) return;
            if (on) owner.ShowSkillTip((RectTransform)transform, title, full);
            else owner.HideSkillTip();
        }

        public void OnPointerEnter(PointerEventData e) => Hover(true);
        public void OnPointerExit(PointerEventData e) => Hover(false);
        public void OnSelect(BaseEventData e) => Hover(true);
        public void OnDeselect(BaseEventData e) => Hover(false);
        private void OnDisable() => Hover(false);
    }
}
