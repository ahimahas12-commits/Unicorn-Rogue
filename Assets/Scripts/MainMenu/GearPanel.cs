using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 아이템 보관함 (GDD 12.19, 캠페인 지도의 [편성]에서만). 스킬 칸 자리를 덮는다.
    /// 아이템을 하나 고르고 [장착]. 창을 연 채로 왼쪽의 다른 유닛을 고르면 그 유닛의 아이템을 바꾼다.
    /// 오브젝트는 5번 메뉴가 만들고, 여기서는 글 · 색 · 보이기만 바꾼다.
    /// </summary>
    public class GearPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public Text titleText;
        [Tooltip("지금 낀 아이템")]
        public Text currentText;
        public GearCardView[] cards;
        public Text emptyText;
        public Button prevButton, nextButton;
        public Text pageText;
        public Button equipButton;
        public Text equipLabel;
        [Tooltip("목록 첫 칸 (점선): 낀 아이템을 보관함으로")]
        public Button unequipButton;
        public Text unequipTitle, unequipText;
        public Color unequipOnColor = Color.white, unequipOffColor = new Color(0.45f, 0.47f, 0.54f);

        private CampaignProgress campaign;
        private SquadMember member;
        private Action onChanged;
        /// <summary>보관함을 종류 · 등급으로 묶은 목록 (전설 → 고급 → 일반)</summary>
        private readonly List<(GearItem item, int count)> list = new List<(GearItem, int)>();
        private GearItem picked;
        private int page;

        public bool IsOpen => gameObject.activeSelf;

        public void Open(CampaignProgress c, SquadMember m, Action changed)
        {
            campaign = c;
            onChanged = changed;
            page = 0;
            picked = null;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Bind(m);
        }

        /// <summary>이 유닛의 아이템을 바꾸게 한다 (왼쪽에서 다른 유닛을 고를 때도).</summary>
        public void Bind(SquadMember m)
        {
            member = m;
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        public void OnClickCard(int i)
        {
            int k = page * cards.Length + i;
            if (k < 0 || k >= list.Count) return;
            picked = list[k].item;
            Refresh();
        }

        public void OnClickPrev() { page--; Refresh(); }
        public void OnClickNext() { page++; Refresh(); }

        public void OnClickEquip()
        {
            if (campaign == null || !campaign.Equip(member, picked)) return;
            picked = null;
            Changed();
        }

        public void OnClickUnequip()
        {
            if (campaign == null || !campaign.Unequip(member)) return;
            Changed();
        }

        private void Changed()
        {
            Refresh();
            onChanged?.Invoke();
        }

        private void Refresh()
        {
            list.Clear();
            foreach (var g in campaign.storage)
            {
                int at = list.FindIndex(x => x.item.Same(g));
                if (at >= 0) list[at] = (list[at].item, list[at].count + 1);
                else list.Add((g, 1));
            }
            list.Sort((a, b) => a.item.grade != b.item.grade ? b.item.grade.CompareTo(a.item.grade) : a.item.kind.CompareTo(b.item.kind));
            if (picked != null && !list.Exists(x => x.item.Same(picked))) picked = null;

            int pages = Mathf.Max(1, (list.Count + cards.Length - 1) / cards.Length);
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int i = 0; i < cards.Length; i++)
            {
                int k = page * cards.Length + i;
                cards[i].gameObject.SetActive(k < list.Count);
                if (k < list.Count) cards[i].Bind(list[k].item, "", "", list[k].count, list[k].item.Same(picked));
            }
            emptyText.gameObject.SetActive(list.Count == 0);
            prevButton.gameObject.SetActive(pages > 1);
            nextButton.gameObject.SetActive(pages > 1);
            prevButton.interactable = page > 0;
            nextButton.interactable = page < pages - 1;
            pageText.text = pages > 1 ? $"{page + 1} / {pages}" : "";

            titleText.text = member != null ? $"아이템 보관함  ·  {member.data.unitName}" : "아이템 보관함";
            var worn = member != null ? member.gear : null;
            currentText.text = worn != null ? $"지금: {worn.ColoredName}  {worn.Desc}" : "지금: 없음";
            equipButton.interactable = member != null && picked != null;
            equipLabel.text = worn != null ? "바꿔 끼기" : "장착";
            unequipButton.interactable = worn != null;
            unequipTitle.color = worn != null ? unequipOnColor : unequipOffColor;
            unequipText.text = worn != null ? Korean.With(worn.Name, "을", "를") + " 보관함에 넣는다" : "낀 아이템이 없다";
        }
    }
}
