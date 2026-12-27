using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>[교대]를 골랐을 때 뜨는 대기 유닛 카드 한 장 (12-27). 오브젝트는 빌드 스크립트가 만들고 여기서는 내용 · 색만 바꾼다.</summary>
    public class BenchCardView : MonoBehaviour, IPointerEnterHandler
    {
        [Header("빌드 스크립트가 연결")]
        public BattleCommandPanel panel;
        public int index;
        public Button button;
        public Image frame;
        public Image fillTop;
        public Image fillBottom;
        public Image picture;
        public UIFrameAnimator animator;
        public Text keyText;
        public Text nameText;
        public Text levelText;
        public GameObject hpBar;
        public RectTransform hpFill;
        [Tooltip("HP 숫자 (못 들어오면 그 까닭)")]
        public Text hpText;

        [Header("색")]
        public Color topColor = new Color(0.235f, 0.298f, 0.455f, 1f);
        public Color bottomColor = new Color(0.133f, 0.169f, 0.271f, 1f);
        public Color cursorTop = new Color(0.722f, 0.337f, 0.173f, 1f);
        public Color cursorBottom = new Color(0.427f, 0.165f, 0.11f, 1f);
        public Color disabledFill = new Color(0.165f, 0.173f, 0.2f, 1f);
        public Color frameColor = new Color(0.047f, 0.059f, 0.094f, 1f);
        public Color blockedColor = new Color(0.85f, 0.5f, 0.45f, 1f);

        private SquadMember shown;

        public void Show(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        /// <summary>대기 유닛의 그림 · 이름 · Lv · HP. blocked = 못 들어오는 까닭 (없으면 "").</summary>
        public void SetContent(SquadMember m, string blocked)
        {
            if (shown != m)
            {
                shown = m;
                animator.SetFrames(m.data.idleFrames, m.data.frameRate);
                animator.SetPlaying(true);
            }
            nameText.text = m.data.unitName;
            levelText.text = $"Lv{m.level}";
            hpFill.anchorMax = new Vector2(Mathf.Clamp01(m.hpRatio), 1f);
            hpText.text = blocked != "" ? blocked : $"HP {m.CurrentHp} / {m.MaxHp}";
            hpText.color = blocked != "" ? blockedColor : Color.white;
        }

        public void SetState(bool usable, bool cursor)
        {
            button.interactable = usable;
            frame.color = usable && cursor ? Color.white : frameColor;
            fillTop.color = !usable ? disabledFill : cursor ? cursorTop : topColor;
            fillBottom.color = !usable ? disabledFill : cursor ? cursorBottom : bottomColor;
            picture.color = usable ? Color.white : new Color(0.38f, 0.38f, 0.4f, 1f);
            nameText.color = usable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
        }

        public void OnPointerEnter(PointerEventData eventData) { if (panel != null) panel.OnHoverBench(index); }
    }
}
