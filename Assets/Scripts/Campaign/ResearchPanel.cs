using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnicornRogue.MainMenu;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 천하 지도의 연구소 창 (12-25, GDD 12.16): 병법서로 유닛 종류마다 액티브를 해금하고 강화한다.
    ///   왼쪽 = 유닛 종류 목록 (합류한 장수 · 모병소에 나올 수 있는 유닛 · 데리고 있는 유닛). 다 끝낸 유닛은 황금 테두리
    ///   오른쪽 = 고른 유닛의 고유 패시브 · 액티브 3개 카드와 [해금] [강화] (숙련도 창과 같은 MasteryPanel). 유닛을 고르기 전에는 비어 있다 (12-26)
    /// 지도 자리에 나오고, 오른쪽 정보 뷰에는 책사의 그림 · 대사와 [뒤로] · [해금] / [강화]. 병법서는 지도의 위 막대에도 보인다.
    /// 오브젝트는 빌드 스크립트(5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class ResearchPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        [Tooltip("책사 (그림 · 대사)")]
        public KeeperView keeper;
        public ResearchCellView[] cells;
        [Tooltip("고른 유닛의 액티브 카드 3장 · 병법서")]
        public MasteryPanel mastery;
        public UIFrameAnimator unitAnim;
        public Text innateText;
        [Tooltip("양쪽 아래 장식 가구")]
        public FacilityDecor decor;
        [Tooltip("유닛 종류가 이보다 많으면 목록이 왼쪽 가구 자리까지 내려오므로 가구를 숨긴다")]
        public int decorMaxUnits = 12;

        private CampaignProgress progress;
        private Action onClose, onChanged;
        private List<UnitData> units = new List<UnitData>();
        private int selected = None;
        private const int None = -1;

        /// <param name="basics">모병소의 기본 유닛 (목록에 늘 나온다)</param>
        /// <param name="changed">병법서가 바뀌었을 때 (위 막대를 다시 그린다)</param>
        public void Open(CampaignProgress p, UnitData[] basics, Action closed, Action changed)
        {
            progress = p;
            onClose = closed;
            onChanged = changed;
            units = progress.ResearchUnits(basics);
            mastery.upgraded = OnUpgraded;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            selected = None;
            if (decor != null) decor.ShowLeft(units.Count <= decorMaxUnits);
            mastery.ShowNone("유닛을 고르세요");
            RefreshCells();
            keeper.Say(units.Exists(MetaProgress.CanUpgradeAny) ? "병법서가 모였군요. 누구의 기술을 다듬어 볼까요?"
                : "지금은 병법서가 모자랍니다. 싸움터에서 더 구해 오시지요.");
        }

        public void OnClickClose()
        {
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        public void OnClickUnit(int i) => Select(i);

        private void Select(int i)
        {
            if (i < 0 || i >= units.Count) return;
            selected = i;
            var u = units[i];
            mastery.Open(u, null);
            unitAnim.SetFrames(u.idleFrames, u.frameRate);
            unitAnim.SetPlaying(true);
            innateText.text = u.innatePassive != null ? $"<color=#8ec5ff>고유 「{u.innatePassive.skillName}」</color>  {u.innatePassive.description.Replace("\n", " ")}" : "";
            RefreshCells();
        }

        private void OnUpgraded(int index, bool enhanced)
        {
            CampaignSave.Save(); // 창을 연 채로 꺼도 남게
            onChanged?.Invoke();
            RefreshCells();
            var u = units[selected];
            string skill = SquadMember.ActiveOf(u, index).skillName;
            keeper.Say(MetaProgress.Mastery(u) >= MetaProgress.MaxMastery ? $"{u.unitName}에게 더 가르칠 것이 없습니다. 훌륭하군요!"
                : enhanced ? $"「{skill}」, 한결 날카로워졌습니다." : $"새 기술 「{skill}」입니다. 같은 병사는 모두 쓸 수 있지요.");
        }

        private void RefreshCells()
        {
            for (int i = 0; i < cells.Length; i++)
                cells[i].Bind(i < units.Count ? units[i] : null, i == selected);
        }
    }
}
