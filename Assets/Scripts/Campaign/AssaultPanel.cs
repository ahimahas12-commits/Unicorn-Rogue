using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnicornRogue.Wave;

namespace UnicornRogue.Campaign
{
    /// <summary>
    /// 본거지 총공격 화면 (GDD 12.20, 12-26): 천하 지도 위를 모두 덮는다. 규칙은 CampaignAssault.cs.
    ///   왼쪽 = 서문 · 동문 · 본성 (누르면 고른다), 그 아래 보낼 부대 (HP · 상태)
    ///   오른쪽 = 고른 문의 장수 · 남은 적 · 모두 뚫으면 받는 보상, [물러나기] [가방] [○○ 부대 출진]
    ///   아직 싸우지 않았으면 [물러나기] 대신 [뒤로] (턴을 쓰지 않는다), 한 번이라도 싸웠으면 [물러나기]는 확인 창을 띄운다
    /// 싸움은 웨이브 씬에서 하고, 끝나면 이 화면으로 돌아온다 (CampaignMapController.Start).
    /// 오브젝트는 빌드 스크립트 (5. 천하 지도 씬 만들기)가 만든다.
    /// </summary>
    public class AssaultPanel : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결 — 위")]
        public Text titleText;
        public Text subText;

        [Header("빌드 스크립트가 연결 — 문 (서문 · 동문 · 본성)")]
        public Button[] gateButtons;
        [Tooltip("문 칸의 테두리 (고른 문 = 금색)")]
        public Image[] gateFrames;
        public Text[] gateNames;
        public UIFrameAnimator[] gatePortraits;
        public Text[] gateBosses;
        public Text[] gateStates;
        [Tooltip("서문 · 동문에서 본성으로 가는 길 (뚫으면 초록)")]
        public Image[] gateLinks;

        [Header("빌드 스크립트가 연결 — 보낼 부대")]
        public Button[] squadButtons;
        public UIFrameAnimator[] squadPortraits;
        public Text[] squadNames;
        public Text[] squadLeaders;
        [Tooltip("출진 칸 전체의 HP (가로 크기로 비율)")]
        public RectTransform[] squadHpFills;
        public Text[] squadStates;

        [Header("빌드 스크립트가 연결 — 고른 문")]
        public Text gateTitle;
        public Text gateLevel;
        public Text duelText;
        public EnemyUnitCell[] enemyCells;
        [Tooltip("쓰러뜨린 적 칸 위의 X 표시")]
        public GameObject[] enemyCrosses;
        [Tooltip("받을 전설 아이템 (문마다 한 줄)")]
        public Text[] gearTexts;
        public Image[] gearBars;
        public GameObject[] rewardIcons;
        public Text[] rewardNames;
        public Text[] rewardCounts;
        public Button retreatButton;
        public Text retreatLabel;
        public Button bagButton;
        public Button goButton;
        public Text goLabel;
        public BagPanel bagPanel;

        [Header("빌드 스크립트가 연결 — 물러나기 확인 창 · 게임 오버 창")]
        public GameObject confirmPanel;
        public Text confirmText;
        public GameObject overPanel;
        public Text overText;

        [Header("색")]
        public Color frameColor = new Color(0.47f, 0.38f, 0.59f);
        public Color frameSelectedColor = new Color(1f, 0.85f, 0.45f);
        public Color frameBrokenColor = new Color(0.35f, 0.43f, 0.37f);
        public Color linkColor = new Color(0.43f, 0.38f, 0.51f);
        public Color okColor = new Color(0.43f, 0.8f, 0.47f);
        public Color badColor = new Color(1f, 0.51f, 0.44f);
        public Color subColor = new Color(0.67f, 0.71f, 0.78f);
        public Color bossColor = new Color(1f, 0.85f, 0.45f);
        public Color fallenColor = new Color(0.32f, 0.32f, 0.36f);
        public Color squadOnColor = new Color(0.78f, 0.58f, 0.16f);
        public Color squadOffColor = new Color(0.27f, 0.29f, 0.37f);

        private CampaignProgress progress;
        private Assault assault;
        private int selected;
        private System.Action onBack;
        /// <summary>연 시각: 지도의 [총공격]과 [출진]이 같은 자리라, 두 번 눌러 바로 나가지 않게</summary>
        private float openedAt;
        private const float OpenGuard = 0.4f;

        /// <summary>벌이고 있는 총공격을 보인다. back = 싸우기 전에 [뒤로]를 눌렀을 때.</summary>
        public void Open(CampaignProgress p, System.Action back)
        {
            progress = p;
            assault = p.assault;
            onBack = back;
            openedAt = Time.unscaledTime;
            confirmPanel.SetActive(false);
            overPanel.SetActive(false);
            bagPanel.gameObject.SetActive(false);
            selected = Mathf.Max(0, assault.gates.FindIndex(assault.IsOpen));
            if (!assault.CanSend(assault.Of(RunState.Squad)))
            {
                int next = assault.squads.FindIndex(assault.CanSend);
                if (next >= 0) RunState.SelectSquad(next);
            }
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Refresh();
        }

        // ── 버튼 ──

        public void OnClickGate(int index)
        {
            if (index >= assault.gates.Count) return;
            selected = index;
            Refresh();
        }

        public void OnClickSquad(int index)
        {
            RunState.SelectSquad(index);
            Refresh();
        }

        public void OnClickGo()
        {
            if (Time.unscaledTime - openedAt < OpenGuard) return;
            var wave = progress.EnterGate(selected, RunState.Squad);
            if (wave == null) return;
            RunState.SetWave(wave);
            SceneManager.LoadScene(RunState.WaveSceneName);
        }

        public void OnClickBag()
        {
            progress.morale = assault.Of(RunState.Squad).morale; // 사기는 부대마다 다르다
            bagPanel.Open(progress, RunState.Squad, Refresh);
        }

        /// <summary>[뒤로] / [물러나기] · Esc</summary>
        public void OnClickRetreat()
        {
            if (progress.CancelAssault())
            {
                gameObject.SetActive(false);
                onBack?.Invoke();
                return;
            }
            confirmText.text = "뚫은 성문은 모두 닫히고 쓰러진 적도 다시 일어선다.\n이번 총공격에서 얻은 보상은 잃는다. 경험치는 남는다.\n쓰러진 유닛은 상처를 입고, 1턴이 지난다.";
            confirmPanel.transform.SetAsLastSibling();
            confirmPanel.SetActive(true);
        }

        public void OnClickKeepFighting() => confirmPanel.SetActive(false);

        public void OnClickRetreatConfirm()
        {
            confirmPanel.SetActive(false);
            var r = progress.RetreatAssault();
            if (r == null) return;
            if (!r.gameOver)
            {
                CampaignSave.Save();
                SceneManager.LoadScene(RunState.MapSceneName); // 지도를 새로 열어 전황 일지부터
                return;
            }
            CampaignSave.Delete(); // 장수의 세 번째 상처 = 캠페인 끝
            overText.text = string.Join("\n", r.lines.FindAll(l => l.Contains("게임 오버")));
            overPanel.transform.SetAsLastSibling();
            overPanel.SetActive(true);
        }

        /// <summary>게임 오버 창의 [메인으로]</summary>
        public void OnClickMainMenu()
        {
            RunState.Clear();
            SceneManager.LoadScene(RunState.MainMenuSceneName);
        }

        // ── 화면 ──

        private void Refresh()
        {
            titleText.text = $"{assault.landName} 총공격";
            subText.text = $"모두 뚫으면 {progress.OwnerFaction(assault.land).factionName} 멸망";
            for (int i = 0; i < gateButtons.Length; i++) BindGate(i);
            for (int i = 0; i < gateLinks.Length; i++) gateLinks[i].color = i < assault.gates.Count && assault.gates[i].broken ? okColor : linkColor;
            for (int i = 0; i < squadButtons.Length; i++) BindSquad(i);
            BindInfo();
        }

        private void BindGate(int i)
        {
            var g = i < assault.gates.Count ? assault.gates[i] : null;
            gateButtons[i].gameObject.SetActive(g != null);
            if (g == null) return;
            bool open = assault.IsOpen(g);
            gateFrames[i].color = i == selected ? frameSelectedColor : g.broken ? frameBrokenColor : frameColor;
            gateNames[i].text = g.name;
            gateNames[i].color = open ? Color.white : subColor;
            gatePortraits[i].SetFrames(g.boss.idleFrames, g.boss.frameRate);
            gatePortraits[i].SetPlaying(i == selected && open && !g.BossFallen);
            gatePortraits[i].target.color = g.broken || g.BossFallen ? fallenColor : Color.white;
            gateBosses[i].text = "★" + g.boss.unitName;
            gateBosses[i].color = g.broken || g.BossFallen ? subColor : bossColor;
            gateStates[i].text = g.broken ? "뚫었다!" : !open ? "두 성문을 뚫으면 열린다" : g.FallenCount == 0 ? ""
                : g.BossFallen ? "장수가 쓰러졌다" : $"부하 {g.FallenCount}명 쓰러짐";
            gateStates[i].color = g.broken ? okColor : open ? badColor : subColor;
        }

        private void BindSquad(int i)
        {
            var s = i < assault.squads.Count ? assault.squads[i] : null;
            squadButtons[i].gameObject.SetActive(s != null);
            if (s == null) return;
            bool can = assault.CanSend(s), on = s.squad == RunState.Squad;
            var leader = CampaignProgress.LeaderOf(s.squad);
            squadButtons[i].interactable = can;
            squadButtons[i].targetGraphic.color = on && can ? squadOnColor : squadOffColor;
            squadPortraits[i].SetFrames(leader != null ? leader.data.idleFrames : null, leader != null ? leader.data.frameRate : 6f);
            squadPortraits[i].SetPlaying(on && can);
            squadPortraits[i].target.color = can ? Color.white : fallenColor;
            squadNames[i].text = $"부대 {i + 1}";
            squadLeaders[i].text = leader != null ? $"{leader.data.unitName} Lv.{leader.level}" : "";
            int hp = 0, max = 0;
            for (int k = 0; k < SquadState.BattleSlots; k++)
            {
                if (s.squad.IsEmpty(k)) continue;
                max += s.squad.slots[k].MaxHp;
                hp += s.squad.slots[k].CanFight ? s.squad.slots[k].CurrentHp : 0;
            }
            squadHpFills[i].localScale = new Vector3(max > 0 ? Mathf.Clamp01((float)hp / max) : 0f, 1f, 1f);
            squadStates[i].text = s.wiped ? "전멸" : leader != null && leader.IsRecovering ? "장수가 병상에 있다" : !can ? "싸울 유닛 없음"
                : s.Fought ? $"{assault.gates[s.lastGate].name}에서 싸움" : "아직 싸우지 않음";
            squadStates[i].color = can ? Color.white : badColor;
        }

        private void BindInfo()
        {
            var g = assault.gates[selected];
            gateTitle.text = g.name;
            gateLevel.text = $"적 Lv.{g.level}";
            duelText.text = g.broken ? "뚫었다!" : g.BossFallen ? "장수가 쓰러졌다. 남은 적만 물리치면 된다" : $"{Korean.With(g.boss.unitName, "과", "와")} 단판 승부";
            duelText.color = g.broken ? okColor : badColor;

            // 장수 먼저, 쓰러뜨린 적은 뒤로
            var order = new System.Collections.Generic.List<int>();
            for (int i = 0; i < SquadState.BattleSlots; i++) if (g.Enemy(i) != null) order.Add(i);
            int Rank(int i) => (g.fallen[i] ? 2 : 0) + (g.Enemy(i).unit == g.boss ? 0 : 1);
            order.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : a.CompareTo(b));
            for (int i = 0; i < enemyCells.Length; i++)
            {
                var e = i < order.Count ? g.Enemy(order[i]) : null;
                bool down = e != null && g.fallen[order[i]];
                enemyCells[i].Bind(e != null ? e.unit : null, e != null && e.elite);
                enemyCells[i].anim.target.color = down ? fallenColor : Color.white;
                enemyCrosses[i].SetActive(down);
            }

            for (int i = 0; i < gearTexts.Length; i++)
            {
                var gear = i < assault.gates.Count ? assault.gates[i].gear : null;
                gearTexts[i].text = gear != null ? gear.Name : "";
                gearBars[i].transform.parent.gameObject.SetActive(gear != null);
                if (gear == null) continue;
                gearTexts[i].color = gear.Color;
                gearBars[i].color = gear.Color;
            }
            var rewards = progress.AssaultRewards(assault.land);
            for (int i = 0; i < rewardIcons.Length; i++)
            {
                rewardIcons[i].SetActive(i < rewards.Count);
                if (i >= rewards.Count) continue;
                rewardNames[i].text = rewards[i].ShortName;
                rewardNames[i].color = Color.Lerp(rewards[i].IconColor, Color.white, 0.45f);
                rewardCounts[i].text = rewards[i].CountText;
            }

            retreatLabel.text = assault.fought ? "물러나기" : "뒤로";
            var s = assault.Of(RunState.Squad);
            var leader = CampaignProgress.LeaderOf(RunState.Squad);
            goLabel.text = leader != null ? $"{leader.data.unitName} 부대 출진" : "출진";
            goButton.interactable = assault.IsOpen(g) && assault.CanSend(s);
            bagButton.interactable = progress.bag.items.Count > 0 && assault.CanSend(s);
        }
    }
}
