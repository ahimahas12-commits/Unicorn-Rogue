using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnicornRogue.Wave
{
    /// <summary>
    /// 전투 화면 왼쪽 위의 지형 표시 (12-27, GDD 12.20): 지금 싸우는 땅의 특성 그림 · 이름. 효과는 마우스를 올릴 때만 이름 옆에.
    /// 특성이 없는 땅은 흐린 '특성 없음'. 오브젝트는 빌드 스크립트(4. 전투 씬 만들기)가 만든다.
    /// </summary>
    public class BattleLandChip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("빌드 스크립트가 연결")]
        public Image icon;
        public Text nameText;
        public Text effectText;
        [Tooltip("그림이 있는 땅 이름 · 그 그림 (같은 순서)")]
        public string[] landNames;
        public Sprite[] landIcons;
        public Color nameColor = Color.white;
        public Color noneColor = new Color(0.68f, 0.71f, 0.76f);
        [Tooltip("이름이 시작하는 자리: 그림이 있을 때 / 없을 때 · 이름과 효과 사이")]
        public float nameWithIconX = 54f;
        public float nameAloneX = 6f;
        public float effectGap = 20f;

        private bool has;

        /// <summary>trait가 null이거나 없는 특성이면 '특성 없음'.</summary>
        public void Show(string landName, LandTrait trait)
        {
            has = trait != null && !trait.IsNone;
            gameObject.SetActive(true);
            int i = has ? Array.IndexOf(landNames, landName) : -1;
            bool picture = i >= 0 && landIcons[i] != null;
            icon.gameObject.SetActive(picture);
            if (picture) icon.sprite = landIcons[i];

            nameText.text = has ? trait.traitName : "특성 없음";
            nameText.color = has ? nameColor : noneColor;
            effectText.text = has ? trait.effectText : "";
            effectText.gameObject.SetActive(false);

            // 이름 길이가 땅마다 달라서 효과의 자리와 마우스가 닿는 폭을 이름에 맞춘다
            float x = picture ? nameWithIconX : nameAloneX;
            float end = x + nameText.preferredWidth;
            nameText.rectTransform.anchoredPosition = new Vector2(x, 0f);
            effectText.rectTransform.anchoredPosition = new Vector2(end + effectGap, 0f);
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(end, rt.sizeDelta.y);
        }

        public void Hide() => gameObject.SetActive(false);

        public void OnPointerEnter(PointerEventData eventData) => effectText.gameObject.SetActive(has);
        public void OnPointerExit(PointerEventData eventData) => effectText.gameObject.SetActive(false);
        private void OnDisable() => effectText.gameObject.SetActive(false);
    }
}
