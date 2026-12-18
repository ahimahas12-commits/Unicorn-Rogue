using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnicornRogue.MainMenu
{
    /// <summary>
    /// 메인 화면.
    ///   왼쪽 = 유닛 상세, 가운데 = 유닛 목록 (리더 / 일반 유닛, 고르고 "추가"), 오른쪽 = 고른 유닛 (출진 6 + 대기 4) + "편성" 버튼.
    ///   리더를 먼저 1명 골라야 일반 유닛을 추가할 수 있다.
    ///   편성에서 Start → 천하 지도 씬으로 (한 판 시작).
    /// 오브젝트는 빌드 스크립트가 만들고, 여기서는 보이기/숨기기와 내용만 바꾼다.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public UnitDetailView detailView;
        public UnitListCell[] listCells;
        [Tooltip("0~5 = 출진 줄, 6~9 = 대기 줄")]
        public SquadRowView[] squadRows = new SquadRowView[SquadState.TotalSlots];
        public Text battleCountText;
        public Text reserveCountText;
        public Button formationButton;
        public FormationView formationView;
        [Tooltip("일반 유닛 제목 옆 안내 (리더를 먼저 고르세요)")]
        public Text unitHintText;
        [Tooltip("테스트 스위치: 모든 스킬 열기")]
        public Button skillTestButton;
        public Text skillTestText;
        [Tooltip("테스트 스위치: 한 판을 시작할 때 특성 3개 모두")]
        public Button traitTestButton;
        public Text traitTestText;
        public Button bossTestButton;
        public Text bossTestText;

        [Header("테스트용 (인스펙터에서 바꿔도 씬을 다시 만들 때 유지)")]
        [Tooltip("목록에 보일 유닛. 순서 = 목록 칸 순서 (바꾸면 3번 메뉴 다시 실행)")]
        public UnitData[] units;
        [Tooltip("천하 지도 구성 (2번 → 3번 메뉴가 채움)")]
        public CampaignData campaign;
        [Tooltip("새로 넣는 유닛의 레벨 (저장 기능이 생기기 전 임시)")]
        [Range(1, 25)] public int previewLevel = 1;
        [Tooltip("새로 넣는 유닛의 경험치 비율 (임시)")]
        [Range(0f, 1f)] public float previewExp = 0f;

        public SquadState Squad { get; } = new SquadState();

        private int listSelected = -1;
        private int rowSelected = -1;
        private readonly int[] rowSlot = new int[SquadState.TotalSlots];

        private void Start()
        {
            RunState.Clear(); // 메인 화면으로 돌아오면 한 판 끝
            for (int i = 0; i < listCells.Length; i++)
                listCells[i].Bind(units != null && i < units.Length ? units[i] : null);
            if (formationView != null) formationView.gameObject.SetActive(false);

            if (units != null && units.Length > 0) OnClickListUnit(0);
            else { detailView.Show(null, 1, 0f); RefreshAll(); }
        }

        // ── 가운데 목록 ──

        public void OnClickListUnit(int index)
        {
            if (units == null || index < 0 || index >= units.Length) return;
            listSelected = index;
            rowSelected = -1;
            detailView.Show(units[index], previewLevel, previewExp);
            RefreshAll();
        }

        public void OnClickAdd()
        {
            if (listSelected < 0 || !CanAdd(units[listSelected])) return;
            var data = units[listSelected];
            Squad.Add(new SquadMember(data, previewLevel, Mathf.RoundToInt(previewExp * SquadMember.ExpToNext)));
            RefreshAll();
        }

        /// <summary>리더는 1명만, 일반 유닛은 리더를 고른 뒤에만.</summary>
        private bool CanAdd(UnitData data)
        {
            if (data == null || Squad.IsFull) return false;
            return data.isLeader ? !Squad.HasLeader : Squad.HasLeader;
        }

        // ── 오른쪽 선택 목록 ──

        public void OnClickSquadRow(int row)
        {
            int slot = row >= 0 && row < rowSlot.Length ? rowSlot[row] : -1;
            if (slot < 0) return;
            rowSelected = row;
            listSelected = -1;
            var m = Squad.slots[slot];
            detailView.Show(m.data, m.level, m.ExpRatio);
            RefreshAll();
        }

        public void OnClickRemove()
        {
            int slot = rowSelected >= 0 ? rowSlot[rowSelected] : -1;
            if (slot >= 0) Squad.Remove(slot);
            rowSelected = -1;
            RefreshAll();
        }

        // ── 테스트 스위치 ──

        /// <summary>모든 유닛의 액티브 · 패시브를 레벨과 상관없이 고를 수 있게 켜고 끈다.</summary>
        public void OnClickSkillTest()
        {
            SquadMember.TestUnlockAllSkills = !SquadMember.TestUnlockAllSkills;
            for (int s = 0; s < SquadState.TotalSlots; s++)
                if (!Squad.IsEmpty(s)) Squad.slots[s].ClampToLearned();

            // 지금 보고 있는 유닛 상세를 다시 그린다
            int slot = rowSelected >= 0 ? rowSlot[rowSelected] : -1;
            if (slot >= 0 && !Squad.IsEmpty(slot)) detailView.Show(Squad.slots[slot].data, Squad.slots[slot].level, Squad.slots[slot].ExpRatio);
            else if (units != null && listSelected >= 0 && listSelected < units.Length) detailView.Show(units[listSelected], previewLevel, previewExp);
            RefreshAll();
        }

        /// <summary>켜두면 천하 지도로 들어갈 때 모든 유닛이 특성 3개를 받는다 (끄면 레벨만큼: 1 + Lv15 + Lv30).</summary>
        public void OnClickTraitTest()
        {
            SquadMember.TestUnlockAllTraits = !SquadMember.TestUnlockAllTraits;
            RefreshAll();
        }

        /// <summary>켜두면 보스전이 각성 편성(6명, 정예 · 호표기)으로 나온다.</summary>
        public void OnClickBossTest()
        {
            BossAwakening.TestAwakened = !BossAwakening.TestAwakened;
            RefreshAll();
        }

        // ── 편성 · 시작 ──

        public void OnClickFormation()
        {
            if (!Squad.HasLeader || formationView == null) return;
            formationView.Open(Squad, OnFormationClosed, StartWave, true);
        }

        private void OnFormationClosed()
        {
            rowSelected = -1;
            RefreshAll();
        }

        /// <summary>편성 Start → 천하 지도로 (편성 창은 연 채로 씬을 불러온다).</summary>
        private void StartWave()
        {
            if (campaign == null)
            {
                Debug.LogError("[MainMenu] 천하 지도 데이터가 없습니다. 2번 → 3번 메뉴를 다시 실행하세요.");
                return;
            }
            Squad.RollTraitsForRun(); // 한 판 시작: 특성을 뽑는다
            RunState.BeginCampaign(Squad, campaign);
            SceneManager.LoadScene(RunState.MapSceneName);
        }

        // ── 화면 갱신 ──

        private void RefreshAll()
        {
            for (int i = 0; i < listCells.Length; i++)
            {
                var data = units != null && i < units.Length ? units[i] : null;
                listCells[i].SetSelected(i == listSelected, CanAdd(data));
            }
            if (unitHintText != null) unitHintText.gameObject.SetActive(!Squad.HasLeader);

            // 출진 / 대기 칸을 각각 위로 당겨서 보여준다
            for (int r = 0; r < rowSlot.Length; r++) rowSlot[r] = -1;
            int row = 0;
            for (int s = 0; s < SquadState.BattleSlots; s++) if (!Squad.IsEmpty(s)) rowSlot[row++] = s;
            row = SquadState.BattleSlots;
            for (int s = SquadState.BattleSlots; s < SquadState.TotalSlots; s++) if (!Squad.IsEmpty(s)) rowSlot[row++] = s;

            for (int r = 0; r < squadRows.Length; r++)
                squadRows[r].Bind(rowSlot[r] >= 0 ? Squad.slots[rowSlot[r]] : null, r == rowSelected);

            battleCountText.text = $"출진  {Squad.BattleCount} / {SquadState.BattleSlots}";
            reserveCountText.text = $"대기  {Squad.ReserveCount} / {SquadState.ReserveSlots}";
            formationButton.interactable = Squad.HasLeader;

            if (skillTestText != null)
                skillTestText.text = SquadMember.TestUnlockAllSkills ? "테스트: 스킬 전부 열림  ON" : "테스트: 스킬 전부 열림  OFF";
            if (skillTestButton != null && skillTestButton.targetGraphic != null)
                skillTestButton.targetGraphic.color = SquadMember.TestUnlockAllSkills ? new Color(0.25f, 0.55f, 0.3f) : new Color(0.32f, 0.33f, 0.4f);
            if (traitTestText != null)
                traitTestText.text = SquadMember.TestUnlockAllTraits ? "테스트: 특성 전부 열림  ON" : "테스트: 특성 전부 열림  OFF";
            if (traitTestButton != null && traitTestButton.targetGraphic != null)
                traitTestButton.targetGraphic.color = SquadMember.TestUnlockAllTraits ? new Color(0.25f, 0.55f, 0.3f) : new Color(0.32f, 0.33f, 0.4f);
            if (bossTestText != null)
                bossTestText.text = BossAwakening.TestAwakened ? "테스트: 보스 각성  ON" : "테스트: 보스 각성  OFF";
            if (bossTestButton != null && bossTestButton.targetGraphic != null)
                bossTestButton.targetGraphic.color = BossAwakening.TestAwakened ? new Color(0.6f, 0.3f, 0.25f) : new Color(0.32f, 0.33f, 0.4f);
        }

        private void OnValidate()
        {
            // 플레이 중 인스펙터에서 레벨을 바꾸면 목록에서 고른 유닛 상세에 바로 반영
            if (Application.isPlaying && detailView != null && units != null && listSelected >= 0 && listSelected < units.Length)
                detailView.Show(units[listSelected], previewLevel, previewExp);
        }
    }
}
