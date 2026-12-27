using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 진형 한 칸의 그림. 오브젝트는 빌드 스크립트가 미리 만들어 두고,
    /// 여기서는 그림 프레임·HP 바·글자 내용만 바꾼다.
    /// </summary>
    public class UnitSlotView : MonoBehaviour
    {
        [Header("빌드 스크립트가 연결")]
        public SpriteRenderer body;
        public SpriteRenderer emptyMarker;
        public Transform hpRoot;
        public Transform hpFill;
        public Text nameText;
        public Text floatText;
        public bool faceLeft;
        [Tooltip("빈 칸 표시를 보일지 (웨이브 화면에서는 끔)")]
        public bool showEmptyMarker = true;
        [Tooltip("궁병이 쏘는 화살 그림 (꺼둔 상태로 둔다)")]
        public SpriteRenderer arrow;
        [Tooltip("피격 번쩍임 — 몸 그림 모양 그대로 한 색으로 칠하는 덮개 (UR/SpriteSilhouette 재질)")]
        public SpriteRenderer flash;
        [Tooltip("데미지 숫자 (크게 튀어나왔다 떠오름)")]
        public Text damageText;
        [Tooltip("수동 모드: 차례인 아군 발밑 고리 (꺼둔 상태로 둔다)")]
        public SpriteRenderer turnMarker;
        [Tooltip("수동 모드: 고를 수 있는 대상 발밑 빨간 고리 (꺼둔 상태로 둔다)")]
        public SpriteRenderer targetMarker;
        public Color turnMarkerColor = new Color(1f, 0.85f, 0.25f, 1f);
        public Color targetMarkerColor = new Color(1f, 0.3f, 0.25f, 1f);
        [Tooltip("마우스로 고를 때 이 칸으로 보는 범위 (칸 중심 기준, 월드 단위: 가로 반폭 · 아래 · 위)")]
        public Vector3 pickArea = new Vector3(0.9f, 1.4f, 1.5f);

        [Header("공격 연출")]
        [Tooltip("근접 공격 때 대상 앞 얼마나 떨어진 곳에 서나 (월드 단위)")]
        public float strikeGap = 1.6f;
        [Tooltip("보병 점프 높이")]
        public float jumpHeight = 1.6f;
        public float jumpSeconds = 0.4f;
        public float dashSeconds = 0.28f;
        [Tooltip("화살 속도 (초당 월드 단위)")]
        public float arrowSpeed = 26f;
        [Tooltip("맞았을 때 밀리는 거리")]
        public float knockDistance = 0.25f;
        [Tooltip("피격 번쩍임 색 · 시간 (Ninetails TB: 흰색 0.85)")]
        public Color flashColor = new Color(1f, 1f, 1f, 0.85f);
        public float flashSeconds = 0.12f;
        [Tooltip("필살(치명타) 숫자 색 · 크기 배율")]
        public Color critNumberColor = new Color(1f, 0.85f, 0.15f, 1f);
        public float critNumberScale = 1.5f;

        [Header("차례 · 대상 강조 (빌드 스크립트가 연결)")]
        [Tooltip("차례 고리 밑 빛나는 타원")]
        public SpriteRenderer turnGlow;
        [Tooltip("대상 고리 밑 빛나는 타원")]
        public SpriteRenderer targetGlow;
        [Tooltip("발밑 바닥 그림자 (빈 칸에도 깔린다)")]
        public SpriteRenderer floorShadow;
        [Tooltip("몸 가장자리 빛 (차례 = 노랑, 겨눈 적 · 앞이 뚫린 뒷열 = 주황, 고를 아군 = 초록). 몸 그림을 사방으로 밀어 그린 8장")]
        public SpriteRenderer[] glowOutline;
        public Color aimGlowColor = new Color(1f, 0.48f, 0.3f, 1f);
        [Tooltip("지금 기술이 닿지 않는 적: 몸 색 · 머리 위 방패 (앞이 막힌 뒷열) · HP 바를 덮는 그늘")]
        public Color blockedTint = new Color(0.42f, 0.42f, 0.46f, 1f);
        public SpriteRenderer blockedMark;
        public SpriteRenderer blockedShade;
        [Tooltip("겨눈 유닛 옆 큰 예상 피해 (회복 · 회유 확률) · 그 아래 작은 글자 (명중)")]
        public Text aimText;
        public Text aimSubText;
        public Color aimDamageColor = new Color(1f, 0.42f, 0.31f, 1f);
        [Tooltip("아군을 고르는 기술 (응급 처치)의 대상 표시 색")]
        public Color allyTargetColor = new Color(0.35f, 1f, 0.5f, 1f);
        private bool IsAllyTarget => Unit != null && Unit.team == Team.Ally;
        private Color TargetColor => IsAllyTarget ? allyTargetColor : targetMarkerColor;

        [Header("떠오르는 글자 (패시브 · 디버프 이름) — 겹치면 위로 쌓인다")]
        [Tooltip("floatText 포함, 동시에 떠 있을 수 있는 글자들")]
        public Text[] floatPool;
        [Tooltip("글자 하나가 떠 있는 시간 (초)")]
        public float floatSeconds = 1.2f;
        [Tooltip("다음 글자가 나오기까지 간격 (초)")]
        public float floatInterval = 0.4f;
        [Tooltip("떠오르는 높이 (캔버스 단위)")]
        public float floatRise = 70f;

        [Header("여러 대상에게 한꺼번에 쏘는 화살 (arrow 포함 3개)")]
        public SpriteRenderer[] volleyArrows;

        [Header("무너짐 (빌드 스크립트가 연결)")]
        [Tooltip("HP 바 아래 버팀칸 (왼쪽부터, 최대 8칸)")]
        public SpriteRenderer[] breakPips;
        [Tooltip("버팀칸 아래 기력 (아군만, 왼쪽부터 3개)")]
        public SpriteRenderer[] energyPips;
        [Tooltip("이름 아래 '약점 [창][활]' (적에게 마우스를 올리거나 Tab을 누를 때만)")]
        public Text weaknessText;
        [Tooltip("머리 위 무너짐 표시")]
        public Text brokenText;
        [Tooltip("보스 버프 '부하 뒤에 숨기' (산적두목): 몸 뒤 금빛. 부하가 살아 있는 동안만")]
        public SpriteRenderer guardAura;
        [Tooltip("회유 대상 고르기: 유닛 밑 '회유 45%' / '회유 불가' (GDD 19장)")]
        public Text persuadeText;
        [Tooltip("정예 (12-25): 몸 그림 가장자리 금색 테두리 (몸 그림을 사방으로 조금씩 밀어 그린 4장, 평소엔 꺼둠)")]
        public SpriteRenderer[] eliteOutline;
        public Color eliteColor = new Color(1f, 0.8f, 0.2f, 1f);
        public Color pipColor = new Color(1f, 0.85f, 0.3f, 1f);
        public Color pipEmptyColor = new Color(0.25f, 0.25f, 0.25f, 0.9f);
        public Color pipBrokenColor = new Color(1f, 0.3f, 0.2f, 1f);
        public Color energyColor = new Color(0.4f, 0.82f, 1f, 1f);
        [Tooltip("마우스를 올리면 (또는 Tab) 이름 · HP 숫자 · 기력을 보여주는 범위 (칸 중심 기준: 가로 반폭 · 아래 · 위)")]
        public Vector3 infoArea = new Vector3(0.9f, 1.3f, 0.8f);

        [Header("HP 잔상 · 예상 피해 (빌드 스크립트가 연결, GDD 18.1 · 18.2)")]
        [Tooltip("맞으면 흰 잔상이 남았다가 천천히 줄어드는 막대 (FillPivot과 같은 방식: scale.x = 비율)")]
        public Transform hpGhost;
        [Tooltip("예상 피해만큼 깜빡이는 칸 (pivot: 위치 x · 폭 scale.x를 여기서 정함)")]
        public Transform hpPreview;
        public SpriteRenderer hpPreviewSprite;
        [Tooltip("예상 피해로 쓰러질 수 있으면 예상 피해 위 해골")]
        public SpriteRenderer killMark;
        public Vector2 killMarkPosition = new Vector2(1.3f, 0.75f);
        [Tooltip("HP 바 왼쪽 끝 x · 전체 폭 (빌드 스크립트 값과 같게)")]
        public float hpBarLeft = -0.72f;
        public float hpBarWidth = 1.44f;
        public Color previewColor = new Color(1f, 0.15f, 0.1f, 1f);

        [Header("상태 칸 (12-18): HP 바 위 색 네모 + 한 글자, 마우스를 올리면 설명 (빌드 스크립트가 연결)")]
        [Header("PR 모드: 전투 뒤 경험치 막대 (HP 바 밑, 버팀칸 자리) · 레벨업 화살표")]
        public Transform expRoot;
        public Transform expFill;
        public SpriteRenderer levelUpArrow;
        public float levelUpArrowY = 1.75f;
        public GameObject[] statusChips;
        public Image[] statusChipImages;
        public Text[] statusChipTexts;
        [Tooltip("상태 네모에 마우스를 올리면 뜨는 설명 상자 (꺼둔 상태로 둔다)")]
        public GameObject statusTip;
        public Text statusTipText;
        public Color bindChipColor = new Color(0.88f, 0.54f, 0.24f, 1f);
        public Color stunChipColor = new Color(0.95f, 0.8f, 0.2f, 1f);
        public Color tauntChipColor = new Color(0.9f, 0.3f, 0.25f, 1f);
        public Color markChipColor = new Color(0.7f, 0.4f, 0.95f, 1f);
        public Color downChipColor = new Color(0.3f, 0.55f, 0.95f, 1f);
        [Tooltip("[방어] 명령 중 (12-21)")]
        public Color defendChipColor = new Color(0.35f, 0.75f, 0.45f, 1f);
        [Tooltip("보스 버프 '부하 뒤에 숨기' (12-24): 네모 · 몸 뒤 금빛")]
        public Color followerGuardColor = new Color(1f, 0.72f, 0.15f, 1f);
        [Tooltip("버프 (방어↑ · 회피↑ · 속도↑, 12-22)")]
        public Color buffChipColor = new Color(0.25f, 0.68f, 0.3f, 1f);

        public BattleUnit Unit { get; private set; }

        private readonly List<string> statusLines = new List<string>();

        private Sprite[] idle;
        private Sprite[] attack;
        private Sprite[] walk;
        private bool walking;
        private Vector3 rootHome;
        private float frameRate = 10f;
        private float frameTimer;
        private int frame;
        private bool playingAttack;
        private Vector3 bodyHome;
        private Coroutine floatRoutine;
        private bool away;          // 근접 공격하러 나가 있음
        private bool awayJump;      // 나갈 때 점프였나 (돌아올 때도 같은 방식)
        private int[] baseOrders;   // 이동 중 다른 유닛 위에 그리기 위해 올렸던 그리기 순서
        private Coroutine finishRoutine; // 타격 프레임 뒤 남은 공격 그림
        private Coroutine flashRoutine;
        private Coroutine damageRoutine;

        /// <summary>대상 앞까지 나가 있는 중 (돌아와야 함).</summary>
        public bool IsAway => away;

        private void Awake()
        {
            if (body != null) bodyHome = body.transform.localPosition;
            rootHome = transform.localPosition;
        }

        public void Bind(BattleUnit unit)
        {
            Unit = unit;
            SetTurnMarker(false);
            SetTargetMarker(0);
            StopAllCoroutines();
            playingAttack = false;
            walking = false;
            away = false;
            dead = false;
            comboPush = 0f;
            RestoreOrder();
            if (arrow != null) arrow.gameObject.SetActive(false);
            floatRoutine = null;
            brokenRoutine = null;
            floatQueue.Clear();
            floatsAlive = 0;
            if (floatPool != null) foreach (var ft in floatPool) if (ft != null) { ft.text = ""; ft.gameObject.SetActive(ft == floatText); }
            if (volleyArrows != null) foreach (var va in volleyArrows) if (va != null) va.gameObject.SetActive(false);
            SetBlocked(false, false);
            if (expRoot != null) expRoot.gameObject.SetActive(false);
            if (levelUpArrow != null) levelUpArrow.gameObject.SetActive(false);
            blockedTinted = false;
            transform.localPosition = rootHome;

            bool has = unit != null;
            body.gameObject.SetActive(has);
            hpRoot.gameObject.SetActive(has);
            ShowEmptyFloor(true);
            ShowInfo(false);
            emptyMarker.gameObject.SetActive(!has && showEmptyMarker);
            floatText.text = "";
            finishRoutine = flashRoutine = damageRoutine = null;
            if (flash != null) flash.enabled = false;
            if (damageText != null) damageText.text = "";

            RefreshStatus();
            if (!has)
            {
                ClearPreview();
                if (weaknessText != null) weaknessText.gameObject.SetActive(false);
                if (brokenText != null) brokenText.gameObject.SetActive(false);
                if (breakPips != null) foreach (var bp in breakPips) if (bp != null) bp.gameObject.SetActive(false);
                return;
            }

            idle = unit.data.idleFrames;
            attack = unit.data.attackFrames;
            walk = unit.data.walkFrames != null && unit.data.walkFrames.Length > 0 ? unit.data.walkFrames : unit.data.idleFrames;
            frameRate = Mathf.Max(1f, unit.data.frameRate);
            frame = 0;
            frameTimer = 0f;
            body.flipX = faceLeft;
            body.color = Color.white;
            body.transform.localPosition = bodyHome;
            if (idle != null && idle.Length > 0) body.sprite = idle[0];
            RefreshHp();
            SetGhost(Unit.maxHp > 0 ? Unit.hp / (float)Unit.maxHp : 0f);
            ClearPreview();
            if (weaknessText != null)
            {
                weaknessText.gameObject.SetActive(false);
                weaknessText.text = WeaknessLabel(unit.data);
            }
            SetBreak(unit.breakSlots, unit.broken);
            SetEnergy(unit.energy);
        }

        /// <summary>이름 옆 레벨 (부대원 · 적 모두, 12-20)</summary>
        private static string LevelTag(BattleUnit u)
        {
            int lv = u.member != null ? u.member.level : u.level;
            return $" <size=18><color=#cccccc>Lv{lv}</color></size>";
        }

        /// <summary>이름 줄: 정예는 이름이 금색.</summary>
        private string NameLine(BattleUnit u) =>
            (u.elite ? $"<color=#{ColorUtility.ToHtmlStringRGB(eliteColor)}>{u.DisplayName}</color>" : u.DisplayName) + LevelTag(u);

        /// <summary>이름 줄 다시 쓰기 (레벨업 뒤)</summary>
        public void RefreshName()
        {
            if (Unit == null || nameText == null) return;
            nameText.text = $"{NameLine(Unit)}\n<size=20>HP {shownHp} / {shownMaxHp}</size>";
        }

        /// <summary>서 있는 유닛이 없는 칸의 바닥 그림자 켜기 · 끄기 (행군 중에는 끈다). 유닛이 있으면 늘 켜 둔다.</summary>
        public void ShowEmptyFloor(bool on)
        {
            if (floorShadow != null) floorShadow.gameObject.SetActive(on || (Unit != null && !dead));
        }

        // ── 마우스를 올리면 보이는 정보 (12-27): 이름 · HP 숫자 · 기력. 평소에는 전장에 글자가 없다 ──

        private bool infoOn;
        private int shownHp, shownMaxHp; // HP 바에 보이는 값 (연출 중에는 전투 계산보다 늦다)

        private void ShowInfo(bool on)
        {
            infoOn = on;
            if (on) RefreshName();
            if (nameText != null) nameText.gameObject.SetActive(on);
            if (energyPips != null) foreach (var ep in energyPips) if (ep != null) ep.gameObject.SetActive(on && Unit != null && Unit.UsesEnergy);
        }

        private void UpdateInfo()
        {
            bool on = Unit != null && !dead && !walking && !away
                && ((Keyboard.current != null && Keyboard.current.tabKey.isPressed) || MouseOver());
            if (on != infoOn) ShowInfo(on);
        }

        private bool MouseOver()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return false;
            var sp = mouse.position.ReadValue();
            var d = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z)) - transform.position;
            return Mathf.Abs(d.x) <= infoArea.x && d.y >= -infoArea.y && d.y <= infoArea.z;
        }

        // ── 경험치 막대 · 레벨업 화살표 (PR 모드) ──────────────────────────────────

        /// <summary>경험치 막대 켜기 (버팀칸 자리에 뜬다) · 끄기 (버팀칸 다시 보임).</summary>
        public void ShowExp(bool on, float ratio = 0f)
        {
            if (expRoot == null || Unit == null) return;
            expRoot.gameObject.SetActive(on);
            if (on)
            {
                SetExpFill(ratio);
                if (breakPips != null) foreach (var bp in breakPips) if (bp != null) bp.gameObject.SetActive(false);
            }
            else SetBreak(Unit.breakSlots, Unit.broken);
        }

        private void SetExpFill(float r)
        {
            if (expFill == null) return;
            var sc = expFill.localScale;
            sc.x = Mathf.Clamp01(r);
            expFill.localScale = sc;
        }

        /// <summary>경험치 막대가 차오른다: from → (꽉 참 → 0) × wraps → to.</summary>
        public IEnumerator FillExp(float from, int wraps, float to, float seconds)
        {
            if (expRoot == null) yield break;
            // 진행도를 이어진 수 하나로: from → wraps + to (정수를 지날 때마다 한 번 꽉 찼다가 0부터)
            float start = Mathf.Clamp01(from), end = Mathf.Max(0, wraps) + Mathf.Clamp01(to);
            if (end < start) end = start;
            seconds = Mathf.Max(0.05f, seconds);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float p = Mathf.Lerp(start, end, Mathf.Clamp01(t / seconds));
                float v = p - Mathf.Floor(p);
                SetExpFill(v < 0.001f && p > start ? 1f : v);
                yield return null;
            }
            SetExpFill(Mathf.Clamp01(to));
        }

        /// <summary>레벨업 화살표 (머리 위 ▲, 위아래로 통통) 켜기 · 끄기.</summary>
        public void SetLevelUpArrow(bool on)
        {
            if (levelUpArrow != null) levelUpArrow.gameObject.SetActive(on && Unit != null);
        }

        // ── 무너짐 표시 ──────────────────────────────────

        /// <summary>약점 글자 켜기 · 끄기 (빨간 선을 볼 때 IntentLines가 부른다).</summary>
        public void ShowWeakness(bool on)
        {
            if (weaknessText == null) return;
            bool show = on && Unit != null && Unit.IsAlive && !dead;
            if (weaknessText.gameObject.activeSelf != show) weaknessText.gameObject.SetActive(show);
        }

        /// <summary>무기 글자 한 칸 (검 · 창 · 도 · 활), 무기마다 색.</summary>
        public static string WeaponChip(WeaponType w) => UnitTextUtil.WeaponChip(w);

        private static string WeaknessLabel(UnitData d)
        {
            if (d.weaknesses == null || d.weaknesses.Length == 0) return "<color=#AAAAAA>약점 없음</color>";
            string s = "약점 ";
            foreach (var w in d.weaknesses) s += WeaponChip(w);
            return s;
        }

        /// <summary>기력 표시 갱신 (그 순간 값: 전투 기록에 적힌 값). 적 칸에는 기력 그림이 없다.</summary>
        public void SetEnergy(int energy)
        {
            if (Unit == null || energyPips == null) return;
            for (int i = 0; i < energyPips.Length; i++)
            {
                if (energyPips[i] == null) continue;
                energyPips[i].color = i < energy ? energyColor : pipEmptyColor;
            }
        }

        /// <summary>버팀칸 · 무너짐 표시 갱신 (그 순간 값: 전투 기록에 적힌 값).</summary>
        public void SetBreak(int remaining, bool broken)
        {
            if (Unit == null) return;
            shownBreak = remaining;
            shownBroken = broken;
            int max = breakPips != null ? Mathf.Min(Unit.breakMax, breakPips.Length) : Unit.breakMax;
            if (breakPips != null)
            {
                // HP 바 폭 안에 가운데 정렬 (보스 8칸은 칸을 좁게)
                float gap = 0.05f;
                float w = Mathf.Min(0.2f, (hpBarWidth - (max - 1) * gap) / Mathf.Max(1, max));
                float x0 = -(max * w + (max - 1) * gap) / 2f + w / 2f;
                for (int i = 0; i < breakPips.Length; i++)
                {
                    var p = breakPips[i];
                    if (p == null) continue;
                    bool on = i < max;
                    p.gameObject.SetActive(on);
                    if (!on) continue;
                    var lp = p.transform.localPosition;
                    lp.x = x0 + i * (w + gap);
                    p.transform.localPosition = lp;
                    var ps = p.transform.localScale;
                    ps.x = w;
                    p.transform.localScale = ps;
                    p.color = PipColor(i);
                }
            }
            if (brokenText == null) return;
            if (brokenRoutine != null) { StopCoroutine(brokenRoutine); brokenRoutine = null; }
            if (!broken || dead || !isActiveAndEnabled) { brokenText.gameObject.SetActive(false); return; }
            if (brokenText.gameObject.activeSelf) return; // 이미 보이는 중
            brokenRoutine = StartCoroutine(ShowBrokenAfterTexts());
        }

        private Coroutine brokenRoutine;

        /// <summary>피해 숫자와 '무너짐!' 글자가 다 사라진 뒤에 머리 위 무너짐 표시를 켠다.</summary>
        private IEnumerator ShowBrokenAfterTexts()
        {
            yield return null; // 같은 순간에 띄우는 '무너짐!' 글자가 시작되기를 기다림
            while (FloatBusy || damageRoutine != null) yield return null;
            brokenRoutine = null;
            if (!dead && Unit != null && Unit.IsAlive) brokenText.gameObject.SetActive(true);
        }

        /// <summary>지금(전투 계산이 끝난 뒤) HP로 바 갱신. 라운드 재생 중에는 이벤트의 HP를 쓰는 아래 버전을 쓴다.</summary>
        public void RefreshHp()
        {
            if (Unit == null) return;
            RefreshHp(Unit.hp, Unit.maxHp);
        }

        /// <summary>그 순간의 HP로 바 갱신 (전투 기록에 적힌 값).</summary>
        public void RefreshHp(int hp, int maxHp)
        {
            if (Unit == null) return;
            StopHealFill();
            shownHp = hp;
            shownMaxHp = maxHp;
            if (infoOn) RefreshName();
            float r = Mathf.Clamp01(maxHp <= 0 ? 0f : hp / (float)maxHp);
            var s = hpFill.localScale;
            s.x = r;
            hpFill.localScale = s;
            // 흰 잔상: 줄어들 때만 잠깐 남았다가 천천히 따라 내려온다 (회복은 바로)
            if (hpGhost == null) return;
            if (r >= ghostRatio || !isActiveAndEnabled) { SetGhost(r); return; }
            if (ghostRoutine != null) StopCoroutine(ghostRoutine);
            ghostRoutine = StartCoroutine(GhostDrain(r));
        }

        private float ghostRatio = 1f;
        private Coroutine ghostRoutine;
        [Tooltip("흰 잔상이 남아 있는 시간 · 줄어드는 시간 (초)")]
        public float ghostHold = 0.3f;
        public float ghostDrain = 0.45f;

        private void SetGhost(float r)
        {
            if (ghostRoutine != null) { StopCoroutine(ghostRoutine); ghostRoutine = null; }
            ghostRatio = r;
            if (hpGhost == null) return;
            var s = hpGhost.localScale;
            s.x = r;
            hpGhost.localScale = s;
        }

        [Header("회복 연출 (12-24)")]
        [Tooltip("회복될 자리까지 먼저 보이는 막대 색 · 회복 숫자 색")]
        public Color healGhostColor = new Color(0.75f, 1f, 0.35f, 1f);
        public Color healNumberColor = new Color(0.4f, 1f, 0.5f, 1f);
        [Tooltip("회복될 자리를 보여주는 시간 · 차오르는 시간 (초)")]
        public float healHold = 0.3f;
        public float healFill = 0.5f;

        private SpriteRenderer ghostSprite;
        private Color ghostBaseColor;
        private bool healing;
        private int healId; // 회복이 겹치면 (긴급 구조 뒤 바로 다른 회복) 나중 것만 끝까지 간다

        /// <summary>회복: 회복될 자리까지 다른 색으로 먼저 보여주고 HP 바가 거기까지 차오른다. hpAfter = 회복한 뒤 HP.</summary>
        public IEnumerator PlayHeal(int hpAfter, int maxHp, float speed)
        {
            if (Unit == null) yield break;
            StopHealFill();
            float from = hpFill.localScale.x;
            float to = Mathf.Clamp01(maxHp <= 0 ? 0f : hpAfter / (float)maxHp);
            if (hpGhost == null || to <= from || !isActiveAndEnabled) { RefreshHp(hpAfter, maxHp); yield break; }
            if (ghostSprite == null)
            {
                ghostSprite = hpGhost.GetComponentInChildren<SpriteRenderer>(true);
                if (ghostSprite != null) ghostBaseColor = ghostSprite.color;
            }
            healing = true;
            int id = ++healId;
            SetGhost(to);
            if (ghostSprite != null) ghostSprite.color = healGhostColor;
            float hold = healHold / Mathf.Max(0.1f, speed), dur = healFill / Mathf.Max(0.1f, speed);
            float t = 0f;
            while (healing && id == healId && t < hold + dur)
            {
                t += Time.deltaTime;
                var s = hpFill.localScale;
                s.x = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - hold) / dur)));
                hpFill.localScale = s;
                yield return null;
            }
            if (healing && id == healId) RefreshHp(hpAfter, maxHp); // 색을 되돌리고 정확한 값으로 (도중에 다른 일로 HP 바가 바뀌었으면 그 값을 둔다)
        }

        private void StopHealFill()
        {
            if (!healing) return;
            healing = false;
            if (ghostSprite != null) ghostSprite.color = ghostBaseColor;
        }

        private IEnumerator GhostDrain(float to)
        {
            float from = ghostRatio;
            yield return new WaitForSeconds(ghostHold);
            float t = 0f;
            while (t < ghostDrain)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / ghostDrain));
                ghostRatio = Mathf.Lerp(from, to, k);
                var s = hpGhost.localScale;
                s.x = ghostRatio;
                hpGhost.localScale = s;
                yield return null;
            }
            ghostRoutine = null;
            SetGhost(to);
        }

        // ── 예상 피해 (GDD 18.2) ─────────────────────────────

        private bool previewOn;

        // 예상 피해로 깎일 버팀칸 (깜빡임)
        private int previewChip;
        private int shownBreak;
        private bool shownBroken;
        // 옆에 뜨는 큰 글자: 켜고 끄기는 LateUpdate에서 한 번만 (매 프레임 지웠다 다시 정하므로)
        private bool aimOn;

        /// <summary>유닛 옆 큰 글자 (예상 피해 · 회복 · 회유 확률)와 그 아래 작은 글자. ClearPreview로 끈다.</summary>
        public void ShowAim(string big, Color color, string small)
        {
            aimOn = Unit != null && !dead && Unit.IsAlive;
            if (!aimOn) return;
            if (aimText != null) { if (aimText.text != big) aimText.text = big; aimText.color = color; }
            if (aimSubText != null && aimSubText.text != small) aimSubText.text = small;
        }

        /// <summary>
        /// HP 바에 예상 피해만큼 빨간 칸을 깜빡이고, 옆에 큰 피해 숫자, 쓰러질 수 있으면 그 위 해골. damage ≤ 0이면 끈다.
        /// small = 숫자 아래 작은 글자 (명중), chip = 깎일 버팀칸 수.
        /// </summary>
        public void ShowPreview(int damage, string small = "", int chip = 0)
        {
            if (Unit == null || dead || !Unit.IsAlive || damage <= 0) { ClearPreview(); return; }
            int max = Mathf.Max(1, Unit.maxHp);
            int hp = Mathf.Clamp(Unit.hp, 0, max);
            int after = Mathf.Max(0, hp - damage);
            if (hpPreview != null)
            {
                hpPreview.gameObject.SetActive(true);
                var lp = hpPreview.localPosition;
                lp.x = hpBarLeft + hpBarWidth * after / max;
                hpPreview.localPosition = lp;
                var sc = hpPreview.localScale;
                sc.x = (hp - after) / (float)max;
                hpPreview.localScale = sc;
            }
            if (killMark != null) killMark.gameObject.SetActive(after <= 0);
            previewOn = true;
            previewChip = chip;
            ShowAim(damage.ToString(), aimDamageColor, small);
        }

        /// <summary>지금 예상 피해로 쓰러질 수 있다고 보이는 중인가 (피해 숫자 위 해골, 순서 바 카드의 해골도 이것을 따른다).</summary>
        public bool ShowsKillMark => previewOn && killMark != null && killMark.gameObject.activeSelf;

        public void ClearPreview()
        {
            previewOn = false;
            aimOn = false;
            if (previewChip > 0)
            {
                previewChip = 0;
                for (int i = 0; breakPips != null && Unit != null && i < breakPips.Length && i < Unit.breakMax; i++)
                    if (breakPips[i] != null) breakPips[i].color = PipColor(i);
            }
            if (persuadeText != null) persuadeText.gameObject.SetActive(false);
            if (hpPreview != null) hpPreview.gameObject.SetActive(false);
            if (killMark != null) killMark.gameObject.SetActive(false);
        }

        private Color PipColor(int i) => shownBroken ? pipBrokenColor : i < shownBreak ? pipColor : pipEmptyColor;

        private void UpdatePreview()
        {
            if (aimText != null && aimText.gameObject.activeSelf != aimOn) aimText.gameObject.SetActive(aimOn);
            if (aimSubText != null && aimSubText.gameObject.activeSelf != aimOn) aimSubText.gameObject.SetActive(aimOn);
            if (!previewOn) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
            if (hpPreviewSprite != null)
            {
                var c = Color.Lerp(previewColor, Color.white, 0.55f * wave);
                hpPreviewSprite.color = c;
            }
            if (killMark != null && killMark.gameObject.activeSelf)
            {
                var c = killMark.color;
                c.a = 0.6f + 0.4f * wave;
                killMark.color = c;
                killMark.transform.localPosition = new Vector3(killMarkPosition.x, killMarkPosition.y + 0.06f * Mathf.Sin(Time.unscaledTime * 5f), 0f);
            }
            if (breakPips != null && !shownBroken)
                for (int i = Mathf.Max(0, shownBreak - previewChip); i < shownBreak && i < breakPips.Length; i++)
                    if (breakPips[i] != null) breakPips[i].color = Color.Lerp(pipColor, pipEmptyColor, wave);
        }

        /// <summary>회유 대상 고르기: 유닛 밑에 확률 (또는 '회유 불가'). ClearPreview로 끈다.</summary>
        public void ShowPersuade(string text, Color color)
        {
            if (persuadeText == null) return;
            bool on = Unit != null && !dead && Unit.IsAlive && !string.IsNullOrEmpty(text);
            persuadeText.gameObject.SetActive(on);
            if (!on) return;
            persuadeText.text = text;
            persuadeText.color = color;
        }

        // ── 수동 모드 표시 ──────────────────────────────────

        private int targetState; // 0 꺼짐 · 1 고를 수 있음(깜빡임) · 2 마우스를 올림(진하게)

        private bool blocked; // 지금 고른 기술이 닿지 않는 적

        /// <summary>차례 표시 (발밑 노란 고리 + 몸 가장자리 빛) 켜기 · 끄기.</summary>
        public void SetTurnMarker(bool on)
        {
            if (turnMarker != null) turnMarker.gameObject.SetActive(on);
        }

        /// <summary>지금 기술이 닿지 않는 적: 어둡게. shield = 앞이 막힌 뒷열이라 머리 위에 방패도.</summary>
        public void SetBlocked(bool on, bool shield)
        {
            blocked = on;
            if (blockedMark != null) blockedMark.gameObject.SetActive(on && shield);
            if (blockedShade != null) blockedShade.gameObject.SetActive(on);
        }

        /// <summary>대상 표시: 0 꺼짐 · 1 고를 수 있음 (깜빡임) · 2 마우스를 올림 (진하게).</summary>
        public void SetTargetMarker(int state)
        {
            targetState = state;
            if (targetMarker != null) targetMarker.gameObject.SetActive(state > 0);
        }

        /// <summary>월드 좌표가 이 칸의 유닛 위인가 (마우스로 대상 고르기).</summary>
        public bool ContainsPoint(Vector3 world)
        {
            if (Unit == null || dead) return false;
            var d = world - transform.position;
            return Mathf.Abs(d.x) <= pickArea.x && d.y >= -pickArea.y && d.y <= pickArea.z;
        }

        private void UpdateMarkers()
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            if (turnMarker != null && turnMarker.gameObject.activeSelf)
            {
                var c = turnMarkerColor;
                c.a = 0.7f + 0.3f * wave;
                turnMarker.color = c;
            }
            if (targetMarker != null && targetMarker.gameObject.activeSelf)
            {
                var c = TargetColor;
                c.a = targetState >= 2 ? 1f : 0.25f + 0.5f * wave;
                targetMarker.color = c;
                float sc = targetState >= 2 ? 1.08f : 1f;
                targetMarker.transform.localScale = new Vector3(sc, sc, 1f);
                if (targetGlow != null)
                {
                    var g = TargetColor;
                    g.a = targetState >= 2 ? 0.75f + 0.25f * wave : 0.2f + 0.3f * wave;
                    targetGlow.color = g;
                }
            }
            if (turnMarker != null && turnMarker.gameObject.activeSelf && turnGlow != null)
            {
                var g = turnMarkerColor;
                g.a = 0.4f + 0.35f * wave;
                turnGlow.color = g;
            }
            // 지금 기술이 닿지 않는 적은 어둡게
            if (blocked && !dead && body != null && body.gameObject.activeSelf)
            {
                var c = blockedTint;
                c.a = body.color.a;
                body.color = c;
                blockedTinted = true;
            }
            else if (blockedTinted)
            {
                blockedTinted = false;
                if (body != null && !dead) body.color = new Color(1f, 1f, 1f, body.color.a);
            }
        }

        /// <summary>몸 가장자리 빛: 차례인 아군 · 겨눈 유닛 · 고를 수 있는 뒷열 적 (앞이 뚫림). 몸 그림의 지금 장면을 따라 그린다.</summary>
        private void UpdateGlow()
        {
            if (glowOutline == null) return;
            bool turn = turnMarker != null && turnMarker.gameObject.activeSelf;
            bool aimed = targetState >= 2;
            bool open = targetState == 1 && Unit != null && Unit.team == Team.Enemy && Unit.row == Row.Back;
            bool on = Unit != null && !dead && (turn || aimed || open);
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            var c = aimed || open ? (IsAllyTarget ? allyTargetColor : aimGlowColor) : turnMarkerColor;
            c.a = (open ? 0.25f + 0.35f * wave : 0.65f + 0.25f * wave) * (body != null ? body.color.a : 1f);
            foreach (var o in glowOutline)
            {
                if (o == null) continue;
                if (o.enabled != on) o.enabled = on;
                if (!on) continue;
                o.sprite = body.sprite;
                o.flipX = body.flipX;
                o.color = c;
            }
        }

        private bool blockedTinted;

        // ── 상태 칸 (기절 · 도발 · 표식 · 능력↓) ─────────────────

        /// <summary>
        /// 지금 걸린 상태로 HP 바 위 칸을 다시 그린다. 전투 계산 값(BattleUnit)을 바로 읽으므로
        /// 재생 중간이 아니라 한 행동의 재생이 끝난 뒤 (또는 그 상태 이름이 뜰 때) 부른다.
        /// </summary>
        public void RefreshStatus()
        {
            statusLines.Clear();
            int n = 0;
            var u = Unit;
            guardOn = u != null && u.IsAlive && (u.followerGuardPercent > 0 || u.rideGuardPercent > 0);
            UpdateGuardMark();
            if (u != null && u.IsAlive && !dead)
            {
                // 정예의 리더 효과 (무너져 있는 동안은 꺼진다)
                if (u.EliteEffect != null && !u.broken)
                    AddChip(ref n, "정", followerGuardColor, $"<color=#ffc84a>{u.EliteEffect.effectName}</color>: {u.EliteEffect.description}", -1);
                // 보스 기믹 (산적두목): 부하 가림막
                if (u.followerGuardPercent > 0) AddChip(ref n, "숨", followerGuardColor, $"<color=#ffc84a>{BattleSimulator.FollowerGuardName}</color>: 받는 피해 −{u.followerGuardPercent}%. 부하가 모두 쓰러지면 사라진다", -1);
                // 보스 기믹 (진응): 말 + 팽팽한 줄 수
                if (u.rideGuardPercent > 0) AddChip(ref n, "말", followerGuardColor, $"<color=#ffc84a>{BattleSimulator.RideGuardName}</color>: "
                    + (u.IsLeader ? $"받는 피해 −{u.rideGuardPercent}%. 팽팽한 줄이 {u.ropeNeed}개면 말에서 떨어진다" : $"대장이 말을 타고 있는 동안 받는 피해 −{u.rideGuardPercent}%"), -1, u.ropeTaut);
                if (u.mobStack > 0) AddChip(ref n, "몰", buffChipColor, $"<color=#ffc84a>몰매</color>: 두목의 마지막 한 방 공격 배율 +{u.mobStackPower}%", -1, u.mobStack);
                if (u.defending) AddChip(ref n, "수", defendChipColor, $"방어: 받는 피해 −{BattleSimulator.DefendDamageCutPercent}%, 버팀칸이 깎이지 않는다", 0);
                if (u.stunned) AddChip(ref n, "기", stunChipColor, "기절: 다음 행동을 건너뛴다", u.stunExtra);
                if (u.tauntedBy != null && u.tauntedBy.IsAlive)
                    AddChip(ref n, "도", tauntChipColor, $"도발당함: {u.tauntedBy.DisplayName}만 노린다", u.tauntExtra);
                if (u.marked)
                    AddChip(ref n, "표", markChipColor, $"표식: 이 유닛을 칠 때 명중 +{BattleSimulator.MarkAccuracyBonus}%p, 받는 피해 +{BattleSimulator.MarkDamagePercent}%", u.markExtra);
                if (u.mobTarget) AddChip(ref n, "몰", markChipColor, $"<color=#c98cff>{BattleSimulator.MobTargetName}</color>: 1턴 뒤 산적들에게 몰매를 맞는다", -1);
                if (u.ropeStage == BattleSimulator.RopeNet) AddChip(ref n, "그", bindChipColor, "<color=#e08a3c>그물</color>: 공격하면 줄이 팽팽해진다", -1);
                if (u.ropeStage == BattleSimulator.RopeTaut) AddChip(ref n, "팽", tauntChipColor, "<color=#e6504a>팽팽</color>: 또 공격하면 말에 끌려간다. [방어]하면 그대로 버틴다", -1);
                if (u.bound) AddChip(ref n, "묶", bindChipColor, $"묶임: 회피할 수 없고 속도 -{BattleSimulator.BindSpeedDownPercent}%" + (u.BindPassivesOff ? ", 패시브가 발동하지 않는다" : ""), u.boundExtra);
                if (u.delayed) AddChip(ref n, "지", stunChipColor, u.actedThisRound ? "지연: 다음 라운드 차례가 맨 뒤로" : "지연: 이번 라운드 차례가 맨 뒤로", 0);
                if (u.attackDownPercent > 0) AddChip(ref n, "공", downChipColor, $"공격↓ {u.attackDownPercent}%", u.attackDownExtra);
                if (u.defenseDownPercent > 0) AddChip(ref n, "방", downChipColor, $"방어↓ {u.defenseDownPercent}%", u.defenseDownExtra);
                if (u.accuracyDown > 0) AddChip(ref n, "명", downChipColor, $"명중률 -{u.accuracyDown}%p", u.accuracyDownExtra);
                if (u.speedDownPercent > 0) AddChip(ref n, "속", downChipColor, $"속도↓ {u.speedDownPercent}%", u.speedDownExtra);
                if (u.guardBroken) AddChip(ref n, "가", downChipColor, "가드 불가", 0);
                // 버프 (초록)
                if (u.defenseUpPercent > 0) AddChip(ref n, "방", buffChipColor, $"방어↑ {u.defenseUpPercent}%", u.defenseUpExtra);
                if (u.evasionUp > 0) AddChip(ref n, "회", buffChipColor, $"회피↑ +{u.evasionUp}", u.evasionUpExtra);
                if (u.speedUpPercent > 0) AddChip(ref n, "속", buffChipColor, $"속도↑ {u.speedUpPercent}%", u.speedUpExtra);
                if (u.sureCrit) AddChip(ref n, "치", buffChipColor, "다음에 맞히는 공격은 반드시 치명타", -1);
                if (u.attackUpPercent > 0) AddChip(ref n, "공", buffChipColor, $"다음 공격 +{u.attackUpPercent}%", -1);
            }
            if (statusChips != null)
                for (int i = n; i < statusChips.Length; i++) if (statusChips[i] != null) statusChips[i].SetActive(false);
            if (statusLines.Count == 0 && statusTip != null) statusTip.SetActive(false);
        }

        /// <summary>걸린 상태를 짧은 색 글자 한 줄로 (겨눈 적 자세히 창). 없으면 "".</summary>
        public static string StatusShort(BattleUnit u)
        {
            if (u == null || !u.IsAlive) return "";
            var list = new List<string>();
            if (u.broken) list.Add("<color=#ff8040>무너짐</color>");
            if (u.followerGuardPercent > 0) list.Add($"<color=#ffc84a>{BattleSimulator.FollowerGuardName}</color>");
            if (u.mobStack > 0) list.Add($"<color=#ffc84a>몰매 {u.mobStack}</color>");
            if (u.defending) list.Add("<color=#7dd87d>방어</color>");
            if (u.stunned) list.Add("<color=#f2cc33>기절</color>");
            if (u.tauntedBy != null && u.tauntedBy.IsAlive) list.Add("<color=#e6504a>도발당함</color>");
            if (u.marked) list.Add("<color=#b366f2>표식</color>");
            if (u.mobTarget) list.Add($"<color=#b366f2>{BattleSimulator.MobTargetName}</color>");
            if (u.rideGuardPercent > 0) list.Add($"<color=#ffc84a>{BattleSimulator.RideGuardName}</color>");
            if (u.ropeStage > 0) list.Add(u.ropeStage == BattleSimulator.RopeNet ? "<color=#e08a3c>그물</color>" : "<color=#e6504a>팽팽</color>");
            if (u.bound) list.Add("<color=#e08a3c>묶임</color>");
            if (u.delayed) list.Add("<color=#f2cc33>지연</color>");
            if (u.attackDownPercent > 0) list.Add("<color=#4d8cf2>공격↓</color>");
            if (u.defenseDownPercent > 0) list.Add("<color=#4d8cf2>방어↓</color>");
            if (u.accuracyDown > 0) list.Add("<color=#4d8cf2>명중↓</color>");
            if (u.speedDownPercent > 0) list.Add("<color=#4d8cf2>속도↓</color>");
            return string.Join(" · ", list);
        }

        /// <param name="extra">다음 행동 뒤에 행동 몇 번 더 남나 (0 = 다음 행동까지, -1 = 횟수와 상관없는 상태)</param>
        /// <param name="count">네모에 적을 숫자 (0 = 남은 행동이 2번 이상일 때만 그 횟수)</param>
        private void AddChip(ref int n, string letter, Color color, string tip, int extra, int count = 0)
        {
            string time = extra > 0 ? $"행동 {extra + 1}번 남음" : "다음 행동까지";
            statusLines.Add(extra < 0 ? tip : $"{tip}  <color=#aaaaaa>({time})</color>");
            if (count == 0 && extra > 0) count = extra + 1;
            if (count > 0) letter += $"<size=16>{count}</size>";
            if (statusChips == null || n >= statusChips.Length || statusChips[n] == null) { n++; return; }
            statusChips[n].SetActive(true);
            if (statusChipImages != null && n < statusChipImages.Length && statusChipImages[n] != null) statusChipImages[n].color = color;
            if (statusChipTexts != null && n < statusChipTexts.Length && statusChipTexts[n] != null) statusChipTexts[n].text = letter;
            n++;
        }

        /// <summary>정예 금색 테두리: 몸 그림의 지금 장면을 그대로 따라 그린다 (Body의 자식이라 자리 · 켜짐은 몸과 같다).</summary>
        private void UpdateEliteOutline()
        {
            if (eliteOutline == null) return;
            bool on = Unit != null && Unit.elite && !dead;
            foreach (var o in eliteOutline)
            {
                if (o == null) continue;
                if (o.enabled != on) o.enabled = on;
                if (!on) continue;
                o.sprite = body.sprite;
                o.flipX = body.flipX;
                var c = eliteColor;
                c.a *= body.color.a;
                o.color = c;
            }
        }

        // 명령 칸 (코루틴)이 이번 프레임의 표시를 다 정한 뒤에 그린다
        private void LateUpdate()
        {
            UpdateEliteOutline();
            UpdateGlow();
            UpdatePreview();
        }

        private bool guardOn;

        /// <summary>'부하 뒤에 숨기' 표시: 몸 뒤 금빛 (설명은 상태 네모에 마우스를 올리면).</summary>
        private void UpdateGuardMark()
        {
            bool on = guardOn && !dead;
            if (guardAura != null)
            {
                if (guardAura.gameObject.activeSelf != on) guardAura.gameObject.SetActive(on);
                if (on)
                {
                    var c = followerGuardColor;
                    c.a = 0.45f + 0.25f * Mathf.Sin(Time.time * 3f);
                    guardAura.color = c;
                }
            }
        }

        /// <summary>아군의 기술 · 대상을 고르는 중에만: 상태 네모 하나에 마우스를 올리면 그 상태의 설명만 띄운다 (12-24). 공격 연출 중에는 안 뜬다.</summary>
        private void UpdateStatusTip()
        {
            if (statusTip == null) return;
            int chip = Unit != null && !dead && BattleCommandPanel.PlayerChoosing ? HoveredChip() : -1;
            if (chip >= 0 && statusTipText != null)
            {
                // 네모가 모자라 못 그린 상태는 마지막 네모에 함께
                string text = chip == statusChips.Length - 1 ? string.Join("\n", statusLines.GetRange(chip, statusLines.Count - chip)) : statusLines[chip];
                if (statusTipText.text != text) statusTipText.text = text;
            }
            if (statusTip.activeSelf != (chip >= 0)) statusTip.SetActive(chip >= 0);
        }

        /// <summary>마우스가 올라가 있는 상태 네모 번호 (없으면 -1).</summary>
        private int HoveredChip()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null || statusChips == null) return -1;
            var sp = mouse.position.ReadValue();
            for (int i = 0; i < statusChips.Length && i < statusLines.Count; i++)
                if (statusChips[i] != null && statusChips[i].activeInHierarchy
                    && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)statusChips[i].transform, sp, cam)) return i;
            return -1;
        }

        private void Update()
        {
            UpdateMarkers();
            UpdateInfo();
            UpdateStatusTip();
            UpdateGuardMark();
            if (levelUpArrow != null && levelUpArrow.gameObject.activeSelf)
                levelUpArrow.transform.localPosition = new Vector3(0f, levelUpArrowY + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 6f)), 0f);
            if (brokenText != null && brokenText.gameObject.activeSelf) // 무너짐 표시: 머리 위에서 살짝 흔들림
                brokenText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(Time.time * 6f));
            var frames = walking ? walk : idle;
            if (Unit == null || playingAttack || frames == null || frames.Length == 0) return;
            if (dead) return;
            frameTimer += Time.deltaTime;
            if (frameTimer >= 1f / frameRate)
            {
                frameTimer = 0f;
                frame = (frame + 1) % frames.Length;
                body.sprite = frames[frame];
            }
        }

        private bool dead; // 쓰러짐 연출을 본 뒤 (전투 계산 결과가 아니라 화면 기준)

        /// <summary>행군 그림으로 바꾸기 (켜면 걷기, 끄면 대기).</summary>
        public void SetWalking(bool on)
        {
            if (walking == on) return;
            walking = on;
            frame = 0;
            frameTimer = 0f;
            var frames = walking ? walk : idle;
            if (Unit != null && !dead && frames != null && frames.Length > 0) body.sprite = frames[0];
        }

        /// <summary>원래 자리에서 offset만큼 떨어진 곳에서 걸어 들어온다.</summary>
        public IEnumerator WalkIn(Vector3 offset, float duration)
        {
            if (Unit == null) yield break;
            SetWalking(true);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                transform.localPosition = Vector3.Lerp(rootHome + offset, rootHome, Mathf.Clamp01(t / duration));
                yield return null;
            }
            transform.localPosition = rootHome;
            SetWalking(false);
        }

        /// <summary>걸어 들어오기 전에 화면 밖에 세워둔다.</summary>
        public void PlaceAt(Vector3 offset)
        {
            transform.localPosition = rootHome + offset;
        }

        // ─────────────────────────────────────────────────────
        // 공격 연출
        //   궁병 = 제자리에서 화살 / 기병 = 대상 앞까지 직선 돌진 / 그 외(보병) = 대상 앞까지 포물선 점프
        //   근접은 Strike 뒤 대상 앞에 머물고, ReturnHome으로 돌아온다 (그 사이 피격 · 패시브가 재생된다).
        // ─────────────────────────────────────────────────────

        /// <summary>대상에게 공격 (근접이면 다가가서 때리고 그 자리에 머문다).</summary>
        public IEnumerator Strike(UnitSlotView target, float speed)
        {
            if (Unit == null) yield break;
            if (target == null || target == this) { yield return PlayAttack(speed); yield break; }

            if (Unit.HasClass(ClassType.Archer))
            {
                yield return Shoot(target, speed);
                yield break;
            }

            bool jump = !Unit.HasClass(ClassType.Cavalry);
            Vector3 dir = faceLeft ? Vector3.left : Vector3.right;
            Vector3 dest = target.transform.position - dir * strikeGap;
            dest.z = transform.position.z;

            if (!away || awayJump != jump || (transform.position - dest).sqrMagnitude > 0.01f)
            {
                awayJump = jump;
                away = true;
                RaiseOrder();
                yield return MoveTo(dest, jump, speed);
            }
            yield return AttackUntilHit(speed);
        }

        [Tooltip("대신 맞기: 지켜 줄 아군보다 얼마나 앞에 서나")]
        public float guardGap = 0.9f;

        /// <summary>대신 맞기: 지켜 줄 아군 바로 앞으로 뛰어가 선다. 맞은 뒤 ReturnHome으로 돌아온다.</summary>
        public IEnumerator GuardInFront(UnitSlotView ally, float speed)
        {
            if (Unit == null || dead || ally == null || ally == this) yield break;
            Vector3 dir = faceLeft ? Vector3.left : Vector3.right;
            Vector3 dest = ally.transform.position + dir * guardGap;
            dest.z = transform.position.z;
            if (away && (transform.position - dest).sqrMagnitude <= 0.01f) yield break; // 이미 그 앞에 서 있음
            awayJump = true;
            away = true;
            RaiseOrder();
            yield return MoveTo(dest, true, speed);
        }

        /// <summary>회유: 기병처럼 대상 앞까지 달려가 멈춘다 (공격하지 않음). ReturnHome으로 돌아온다.</summary>
        public IEnumerator DashTo(UnitSlotView target, float speed)
        {
            if (Unit == null || target == null || target == this) yield break;
            Vector3 dir = faceLeft ? Vector3.left : Vector3.right;
            Vector3 dest = target.transform.position - dir * strikeGap;
            dest.z = transform.position.z;
            awayJump = false;
            away = true;
            RaiseOrder();
            yield return MoveTo(dest, false, speed);
        }

        /// <summary>공격 그림을 타격 프레임까지 재생하고 돌아온다 (나머지 프레임은 뒤에서 이어서). → 바로 피격이 재생된다.</summary>
        private IEnumerator AttackUntilHit(float speed)
        {
            StopFinish();
            playingAttack = true;
            var frames = (attack != null && attack.Length > 0) ? attack : idle;
            int count = frames != null ? frames.Length : 0;
            if (count == 0) { playingAttack = false; yield break; }
            float step = 1f / (frameRate * speed);
            int hit = HitFrame(count);
            for (int i = 0; i <= hit; i++)
            {
                // 치명타 · 약점: 타격 프레임 바로 앞 자세에서 멈추고 줌인 (연출 1단계)
                if (i == hit) yield return BattleFx.WindUp(this);
                body.sprite = frames[i];
                yield return new WaitForSeconds(step);
            }
            finishRoutine = StartCoroutine(FinishAttack(frames, hit + 1, step));
        }

        private IEnumerator FinishAttack(Sprite[] frames, int from, float step)
        {
            for (int i = from; i < frames.Length; i++)
            {
                body.sprite = frames[i];
                yield return new WaitForSeconds(step);
            }
            if (idle != null && idle.Length > 0 && !dead) body.sprite = idle[0];
            playingAttack = false;
            finishRoutine = null;
        }

        private void StopFinish()
        {
            if (finishRoutine != null) StopCoroutine(finishRoutine);
            finishRoutine = null;
        }

        /// <summary>타격 프레임 번호. UnitData.attackHitFrame (-1 = 자동: 공격 그림의 60% 지점).</summary>
        private int HitFrame(int count)
        {
            int h = Unit != null && Unit.data.attackHitFrame >= 0 ? Unit.data.attackHitFrame : Mathf.RoundToInt(count * 0.6f) - 1;
            return Mathf.Clamp(h, 0, count - 1);
        }

        /// <summary>나가 있었다면 원래 자리로 돌아온다.</summary>
        public IEnumerator ReturnHome(float speed)
        {
            if (!away) yield break;
            StopFinish();
            playingAttack = false;
            if (dead)
            {
                // 나가 있는 동안 쓰러졌으면 걸어오지 않고 자리만 되돌린다
                transform.localPosition = rootHome;
                away = false;
                RestoreOrder();
                yield break;
            }
            Vector3 home = transform.parent != null ? transform.parent.TransformPoint(rootHome) : rootHome;
            yield return MoveTo(home, awayJump, speed);
            transform.localPosition = rootHome;
            away = false;
            RestoreOrder();
        }

        private IEnumerator MoveTo(Vector3 dest, bool jump, float speed) =>
            MoveTo(dest, jump ? jumpHeight : 0f, (jump ? jumpSeconds : dashSeconds) / Mathf.Max(0.1f, speed));

        /// <param name="height">뛰는 높이 (0 = 땅으로 돌진)</param>
        private IEnumerator MoveTo(Vector3 dest, float height, float dur)
        {
            bool jump = height > 0f;
            Vector3 from = transform.position;
            bool wasWalking = walking;
            SetWalking(true);
            body.flipX = Mathf.Abs(dest.x - from.x) < 0.01f ? faceLeft : dest.x < from.x; // 가는 쪽을 본다
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = jump ? k : 1f - (1f - k) * (1f - k); // 돌진은 처음 빠르게
                Vector3 p = Vector3.Lerp(from, dest, e);
                if (jump) p.y += height * 4f * k * (1f - k);
                transform.position = p;
                yield return null;
            }
            transform.position = dest;
            body.flipX = faceLeft;
            SetWalking(wasWalking);
        }

        [Header("교대 (12-27): 자기편 화면 바깥으로 뛰어 나가고 들어온다")]
        public float swapSeconds = 0.55f;
        public float swapHeight = 3f;

        /// <summary>자기편 바깥 (아군 왼쪽 · 적 오른쪽), 화면 끝을 막 벗어난 자리.</summary>
        private Vector3 OffScreen()
        {
            Vector3 home = transform.parent != null ? transform.parent.TransformPoint(rootHome) : rootHome;
            var cam = Camera.main;
            float side = faceLeft ? 1f : -1f;
            float edge = cam != null ? cam.transform.position.x + side * (cam.orthographicSize * cam.aspect + 1.5f) : home.x + side * 10f;
            return new Vector3(edge, home.y, home.z);
        }

        /// <summary>교대: 등을 돌려 화면 바깥으로 포물선을 그리며 물러난다.</summary>
        public IEnumerator LeapAway(float speed)
        {
            if (Unit == null) yield break;
            StopFinish();
            playingAttack = false;
            hpRoot.gameObject.SetActive(false);
            if (statusChips != null) foreach (var c in statusChips) if (c != null) c.SetActive(false);
            away = true;
            RaiseOrder();
            yield return Leap(transform.position, OffScreen(), speed);
        }

        /// <summary>교대: 화면 바깥에서 포물선을 그리며 제자리로 들어온다 (새 유닛을 Bind한 뒤에).</summary>
        public IEnumerator LeapIn(float speed)
        {
            if (Unit == null) yield break;
            Vector3 home = transform.position;
            away = true;
            RaiseOrder();
            yield return Leap(OffScreen(), home, speed);
            transform.localPosition = rootHome;
            away = false;
            RestoreOrder();
        }

        private IEnumerator Leap(Vector3 from, Vector3 dest, float speed)
        {
            transform.position = from; // 첫 프레임부터 화면 밖
            SetWalking(true);
            body.flipX = dest.x < from.x;
            Vector3 shadow = floorShadow != null ? floorShadow.transform.localPosition : Vector3.zero;
            float dur = swapSeconds / Mathf.Max(0.1f, speed);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                Vector3 p = Vector3.Lerp(from, dest, k);
                float up = swapHeight * 4f * k * (1f - k);
                p.y += up;
                transform.position = p;
                if (floorShadow != null) floorShadow.transform.localPosition = shadow + Vector3.down * up; // 그림자는 땅에 남는다
                yield return null;
            }
            transform.position = dest;
            if (floorShadow != null) floorShadow.transform.localPosition = shadow;
            body.flipX = faceLeft;
            SetWalking(false);
        }

        /// <summary>제자리 화살: 공격 그림 도중에 화살이 날아가 대상에 닿을 때까지.</summary>
        private IEnumerator Shoot(UnitSlotView target, float speed)
        {
            yield return AttackUntilHit(speed); // 타격 프레임 = 화살을 놓는 순간

            yield return FlyArrow(target, speed);
        }

        /// <summary>화살이 날아가 대상에 닿을 때까지.</summary>
        private IEnumerator FlyArrow(UnitSlotView target, float speed)
        {
            if (arrow == null) yield break;
            ArrowPath(target, out var from, out var to);
            Vector3 d = to - from;
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            arrow.gameObject.SetActive(true);
            float dur = ArrowSeconds(target, speed);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                arrow.transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / dur));
                yield return null;
            }
            arrow.gameObject.SetActive(false);
        }

        private void ArrowPath(UnitSlotView target, out Vector3 from, out Vector3 to)
        {
            from = body.transform.position + Vector3.up * 0.3f;
            to = target.body != null ? target.body.transform.position + Vector3.up * 0.3f : target.transform.position;
            from.z = to.z = arrow.transform.position.z;
        }

        private float ArrowSeconds(UnitSlotView target, float speed)
        {
            if (arrow == null) return 0f;
            ArrowPath(target, out var from, out var to);
            return (to - from).magnitude / Mathf.Max(1f, arrowSpeed * speed);
        }

        /// <summary>
        /// 여러 대상에게 한꺼번에 쏘기 (화살비 등): 공격 동작 한 번, 화살이 대상마다 동시에 날아가 모두 닿을 때까지.
        /// </summary>
        public IEnumerator ShootVolley(List<UnitSlotView> targets, float speed)
        {
            if (Unit == null) yield break;
            yield return AttackUntilHit(speed); // 타격 프레임 = 화살을 놓는 순간
            var arrows = volleyArrows != null && volleyArrows.Length > 0 ? volleyArrows : new[] { arrow };
            int n = Mathf.Min(targets.Count, arrows.Length);
            var froms = new Vector3[n];
            var tos = new Vector3[n];
            float dur = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = arrows[i];
                var tg = targets[i];
                if (a == null || tg == null) continue;
                Vector3 from = body.transform.position + Vector3.up * 0.3f;
                Vector3 to = tg.body != null ? tg.body.transform.position + Vector3.up * 0.3f : tg.transform.position;
                from.z = to.z = a.transform.position.z;
                Vector3 d = to - from;
                a.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                a.transform.position = from;
                a.gameObject.SetActive(true);
                froms[i] = from;
                tos[i] = to;
                dur = Mathf.Max(dur, d.magnitude / Mathf.Max(1f, arrowSpeed * speed));
            }
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                for (int i = 0; i < n; i++) if (arrows[i] != null) arrows[i].transform.position = Vector3.Lerp(froms[i], tos[i], k);
                yield return null;
            }
            for (int i = 0; i < n; i++) if (arrows[i] != null) arrows[i].gameObject.SetActive(false);
        }

        /// <summary>제자리 공격 동작 (대상이 없을 때). 앞으로 살짝 나갔다가 돌아온다.</summary>
        public IEnumerator PlayAttack(float speed)
        {
            if (Unit == null) yield break;
            playingAttack = true;
            Vector3 dir = faceLeft ? Vector3.left : Vector3.right;
            var frames = (attack != null && attack.Length > 0) ? attack : idle;
            float step = 1f / (frameRate * speed);
            int count = frames != null ? frames.Length : 0;

            for (int i = 0; i < count; i++)
            {
                body.sprite = frames[i];
                float t = count <= 1 ? 1f : i / (float)(count - 1);
                body.transform.localPosition = bodyHome + dir * (0.4f * Mathf.Sin(t * Mathf.PI));
                yield return new WaitForSeconds(step);
            }
            body.transform.localPosition = bodyHome;
            if (idle != null && idle.Length > 0) body.sprite = idle[0];
            playingAttack = false;
        }

        /// <summary>맞음: 잠깐 빨갛게 + 공격받은 반대쪽으로 살짝 밀림. hpAfter = 이 공격 뒤 HP.</summary>
        public IEnumerator PlayHit(float speed, int hpAfter, int maxHp)
        {
            if (Unit == null) yield break;
            RefreshHp(hpAfter, maxHp);
            Flash();
            Vector3 back = faceLeft ? Vector3.right : Vector3.left; // 바라보는 반대쪽
            float dur = 0.18f / speed;
            float t = 0f;
            int mine = ++bodyMove; // 콤보에서 겹쳐 맞으면 마지막 것만 몸을 움직인다
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                // 밀림 + 살짝 떨림 (연출 0단계)
                float jitter = BattleFx.Current == BattleFx.Level.Off ? 0f : Mathf.Sin(t * speed * 90f) * 0.05f * (1f - k);
                body.transform.localPosition = bodyHome + back * (comboPush + knockDistance * Mathf.Sin(k * Mathf.PI)) + Vector3.right * jitter;
                yield return null;
                if (mine != bodyMove) yield break;
            }
            body.transform.localPosition = bodyHome + back * comboPush;
        }

        // ── 콤보 (GDD 17.1). 빠르기 · 거리 값은 모두 BattleFx.Combo에 있다 ──────────────

        private float comboPush; // 연타에 밀려난 거리 (콤보가 끝나면 EndCombo로 제자리)
        private int bodyMove;    // 몸을 움직이는 연출 번호 (새 것이 시작되면 앞의 것은 멈춘다)

        /// <summary>근접으로 이어 칠 때 설 자리. 이미 대상 앞에 있으면 지금 자리.</summary>
        public Vector3 ComboSpot(UnitSlotView target)
        {
            if (target == null || target == this || Unit == null || Unit.HasClass(ClassType.Archer)) return transform.position;
            Vector3 dest = target.transform.position - (faceLeft ? Vector3.left : Vector3.right) * strikeGap;
            dest.z = transform.position.z;
            return (transform.position - dest).sqrMagnitude <= 0.1f ? transform.position : dest;
        }

        /// <summary>이어 치기가 대상에 닿기까지 걸리는 시간 (연타 간격을 고르게 맞추는 데 쓴다).</summary>
        public float ComboStrikeSeconds(UnitSlotView target, Vector3 spot, float speed)
        {
            var c = BattleFx.Combo;
            float s = BattleFx.ComboTime(c.drawSeconds, speed);
            if (target == null || target == this || Unit == null) return s;
            if (Unit.HasClass(ClassType.Archer)) return s + ArrowSeconds(target, speed * c.arrowSpeedUp);
            return (transform.position - spot).sqrMagnitude > 0.0001f ? s + BattleFx.ComboTime(c.dashSeconds, speed) : s;
        }

        /// <summary>빠르게 이어 치기: 무기나 화살이 대상에 닿는 순간 끝난다. 근접은 spot으로 달려들고, 돌아오는 것은 ReturnHome.</summary>
        public IEnumerator ComboStrike(UnitSlotView target, Vector3 spot, float speed)
        {
            if (Unit == null) yield break;
            var c = BattleFx.Combo;
            bool shoot = Unit.HasClass(ClassType.Archer);
            if (!shoot && (transform.position - spot).sqrMagnitude > 0.0001f)
            {
                awayJump = !Unit.HasClass(ClassType.Cavalry);
                away = true;
                RaiseOrder();
                yield return MoveTo(spot, awayJump ? jumpHeight * 0.4f : 0f, BattleFx.ComboTime(c.dashSeconds, speed));
            }
            StopFinish();
            var frames = (attack != null && attack.Length > 0) ? attack : idle;
            if (frames != null && frames.Length > 0)
            {
                playingAttack = true;
                int hit = HitFrame(frames.Length);
                float draw = BattleFx.ComboTime(c.drawSeconds, speed);
                float t = 0f;
                while (t < draw)
                {
                    body.sprite = frames[Mathf.Min(hit, (int)(t / draw * (hit + 1)))];
                    yield return null;
                    t += Time.deltaTime;
                }
                body.sprite = frames[hit];
                finishRoutine = StartCoroutine(FinishAttack(frames, hit + 1, 1f / (frameRate * speed)));
            }
            if (shoot && target != null && target != this) yield return FlyArrow(target, speed * c.arrowSpeedUp);
        }

        /// <summary>연타에 한 발 맞음: 조금 더 밀려난 자리에서 떨린다. 콤보가 끝날 때까지 돌아가지 않는다.</summary>
        public void AddComboPush()
        {
            comboPush = Mathf.Min(BattleFx.Combo.pushMax, comboPush + BattleFx.Combo.pushStep);
        }

        /// <summary>콤보가 끝남: 밀려난 몸을 제자리로.</summary>
        public void EndCombo(float speed)
        {
            if (comboPush <= 0f) return;
            float from = comboPush;
            comboPush = 0f;
            if (Unit != null && isActiveAndEnabled) StartCoroutine(SlideBody(from, 0f, 0.15f / Mathf.Max(0.1f, speed)));
            else body.transform.localPosition = bodyHome;
        }

        /// <summary>피함: 뒤로 살짝 비켰다가 돌아온다.</summary>
        public void Dodge(float speed)
        {
            if (Unit == null || !isActiveAndEnabled || BattleFx.Current == BattleFx.Level.Off) return;
            StartCoroutine(SlideBody(BattleFx.Combo.dodgeDistance, 0f, 0.3f / Mathf.Max(0.1f, speed)));
        }

        // ── 보스 기믹의 박자 (GDD 17.2). 값은 BattleFx.Mob · BattleFx.Rope에 있다 ──────────────

        /// <summary>그 자리로 달려간다. 돌아오는 것은 ReturnHome.</summary>
        public IEnumerator RushTo(Vector3 spot, float seconds)
        {
            if (Unit == null || dead) yield break;
            spot.z = transform.position.z;
            if ((transform.position - spot).sqrMagnitude <= 0.01f) yield break;
            awayJump = false;
            away = true;
            RaiseOrder();
            yield return MoveTo(spot, 0f, Mathf.Max(0.01f, seconds));
        }

        /// <summary>보던 쪽을 그대로 보며 걸어간다. steps = 발소리 (작은 흔들림) 수. 돌아오는 것은 ReturnHome.</summary>
        public IEnumerator PaceTo(Vector3 spot, float seconds, int steps = 0)
        {
            if (Unit == null || dead) yield break;
            spot.z = transform.position.z;
            awayJump = false;
            away = true;
            RaiseOrder();
            Vector3 from = transform.position;
            SetWalking(true);
            int stepped = 0;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                transform.position = Vector3.Lerp(from, spot, k);
                if (stepped < steps && k >= (stepped + 1f) / steps) { stepped++; BattleFx.Footstep(); }
                yield return null;
            }
            transform.position = spot;
            SetWalking(false);
        }

        /// <summary>무기를 치켜들고 (raise초) 멈춰 있다가 내려친다. 닿는 순간 끝난다.</summary>
        public IEnumerator HeavyStrike(float raise, float speed)
        {
            if (Unit == null) yield break;
            StopFinish();
            var frames = (attack != null && attack.Length > 0) ? attack : idle;
            if (frames == null || frames.Length == 0) yield break;
            playingAttack = true;
            int hit = HitFrame(frames.Length);
            float step = 1f / (frameRate * speed);
            for (int i = 0; i < hit; i++)
            {
                body.sprite = frames[i];
                yield return new WaitForSeconds(i == hit - 1 ? raise : step);
            }
            body.sprite = frames[hit];
            finishRoutine = StartCoroutine(FinishAttack(frames, hit + 1, step));
        }

        /// <summary>버티며 부들부들 떤다.</summary>
        public IEnumerator Tremble(float seconds, float amount = 0.05f)
        {
            if (Unit == null || BattleFx.Current == BattleFx.Level.Off) yield break;
            int mine = ++bodyMove;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                body.transform.localPosition = bodyHome + Vector3.right * (Mathf.Sin(t * 85f) * amount * (0.4f + 0.6f * k)); // 갈수록 세게
                yield return null;
                if (mine != bodyMove) yield break;
            }
            body.transform.localPosition = bodyHome;
        }

        /// <summary>몸이 앞 (바라보는 쪽, 양수) · 뒤 (음수)로 덜컥 당겨졌다가 돌아온다.</summary>
        public void Jerk(float distance, float seconds)
        {
            if (Unit == null || !isActiveAndEnabled || BattleFx.Current == BattleFx.Level.Off) return;
            StartCoroutine(SlideBody(-distance, 0f, seconds));
        }

        /// <summary>붕 떴다가 바닥에 처박힌다. 닿는 순간 끝난다.</summary>
        public IEnumerator Topple(float height, float seconds)
        {
            if (Unit == null) yield break;
            int mine = ++bodyMove;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                // 천천히 떠오르고 빠르게 떨어진다
                float h = k < 0.6f ? Mathf.Sin(k / 0.6f * Mathf.PI * 0.5f) : 1f - (k - 0.6f) / 0.4f * ((k - 0.6f) / 0.4f);
                body.transform.localPosition = bodyHome + Vector3.up * (height * h);
                yield return null;
                if (mine != bodyMove) yield break;
            }
            body.transform.localPosition = bodyHome;
        }

        private IEnumerator SlideBody(float from, float to, float dur)
        {
            Vector3 back = faceLeft ? Vector3.right : Vector3.left;
            int mine = ++bodyMove;
            float t = 0f;
            while (t < dur)
            {
                body.transform.localPosition = bodyHome + back * Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / dur));
                yield return null;
                if (mine != bodyMove) yield break;
                t += Time.deltaTime;
            }
            body.transform.localPosition = bodyHome + back * to;
        }

        /// <summary>연타 한 발의 피해 숫자: 앞 숫자를 지우지 않고 좌우로 번갈아 쌓인다.</summary>
        public void ShowComboNumber(string text, bool crit, int index, float speed)
        {
            var ft = FreeFloatText();
            if (!isActiveAndEnabled) return;
            if (ft == null) { ShowDamage(text, crit, speed); return; } // 글자 칸이 모자라면 보통 피해 숫자 자리에
            floatsAlive++;
            StartCoroutine(ComboNumberRoutine(ft, text, crit ? critNumberColor : Color.white,
                new Vector2(index % 2 == 0 ? -60f : 60f, -30f + 18f * index), Mathf.Max(0.1f, speed)));
        }

        private IEnumerator ComboNumberRoutine(Text ft, string text, Color color, Vector2 pos, float speed)
        {
            var rt = ft.rectTransform;
            ft.gameObject.SetActive(true);
            ft.text = text;
            ft.fontSize = 36;
            rt.anchoredPosition = pos;
            float dur = 0.8f / speed, pop = 0.08f / speed, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                rt.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(t / pop));
                color.a = Mathf.Clamp01((dur - t) / (dur * 0.3f));
                ft.color = color;
                yield return null;
            }
            ft.text = "";
            rt.localScale = Vector3.one;
            rt.anchoredPosition = Vector2.zero;
            floatsAlive = Mathf.Max(0, floatsAlive - 1);
        }

        /// <summary>무너짐 연출: 버팀칸 조각이 유리처럼 깨져 흩어진다 (잠깐 쓰는 복제본, 끝나면 지운다).</summary>
        public void ShatterPips()
        {
            if (breakPips == null || !isActiveAndEnabled) return;
            foreach (var p in breakPips)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var shard = Instantiate(p.gameObject, p.transform.position, p.transform.rotation);
                shard.transform.localScale = p.transform.lossyScale;
                var sr = shard.GetComponent<SpriteRenderer>();
                if (sr != null) { sr.sortingOrder = p.sortingOrder + 80; sr.color = pipBrokenColor; }
                StartCoroutine(ShardRoutine(shard.transform, sr));
            }
        }

        /// <summary>관통 연출: 몸에서 갑옷 조각이 튀어 흩어진다 (버팀칸 그림을 잠깐 복제, 끝나면 지운다).</summary>
        public void ShatterArmor(Color color)
        {
            if (breakPips == null || body == null || !isActiveAndEnabled) return;
            SpriteRenderer src = null;
            foreach (var p in breakPips) if (p != null) { src = p; break; }
            if (src == null) return;
            const int count = 10;
            Vector3 center = body.bounds.center;
            for (int i = 0; i < count; i++)
            {
                var pos = center + (Vector3)(Random.insideUnitCircle * 0.35f);
                var shard = Instantiate(src.gameObject, pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                shard.SetActive(true);
                shard.transform.localScale = src.transform.lossyScale * Random.Range(1f, 1.8f);
                var sr = shard.GetComponent<SpriteRenderer>();
                if (sr != null) { sr.enabled = true; sr.sortingOrder = src.sortingOrder + 80; sr.color = i % 2 == 0 ? color : Color.white; }
                StartCoroutine(ShardRoutine(shard.transform, sr));
            }
        }

        private IEnumerator ShardRoutine(Transform shard, SpriteRenderer sr)
        {
            Vector3 v = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(1.2f, 3f), 0f);
            float spin = Random.Range(-720f, 720f);
            float dur = 0.55f, t = 0f;
            Color c0 = sr != null ? sr.color : Color.white;
            while (t < dur && shard != null)
            {
                float dt = Time.deltaTime;
                t += dt;
                v.y -= 9f * dt;
                shard.position += v * dt;
                shard.Rotate(0f, 0f, spin * dt);
                if (sr != null) { var c = c0; c.a = 1f - Mathf.Clamp01(t / dur); sr.color = c; }
                yield return null;
            }
            if (shard != null) Destroy(shard.gameObject);
        }

        /// <summary>피격 번쩍임 — 몸 그림 모양 그대로 흰색으로 번쩍 (Ninetails TB 피격 번쩍임).</summary>
        public void Flash()
        {
            if (flash == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            float t = 0f;
            flash.enabled = true;
            while (t < flashSeconds)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / flashSeconds); // 처음 가장 세고 줄어듦
                flash.sprite = body.sprite;
                flash.flipX = body.flipX;
                flash.transform.localPosition = body.transform.localPosition;
                var c = flashColor;
                c.a *= k;
                flash.color = c;
                yield return null;
            }
            flash.enabled = false;
            flashRoutine = null;
        }

        /// <summary>데미지 숫자 — 크게 튀어나왔다가 줄어들며 떠오른다. 필살은 노란색으로 더 크게.</summary>
        /// <param name="scale">크기 배율 (콤보 마지막 한 방 · 준비해 둔 것을 터뜨리는 한 방)</param>
        public void ShowDamage(string text, bool crit, float speed, float scale = 1f)
        {
            if (damageText == null) { ShowFloat(text, crit ? critNumberColor : Color.white, speed, crit); return; }
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(DamageRoutine(text, crit ? critNumberColor : Color.white, (crit ? critNumberScale : 1f) * scale, speed));
        }

        /// <summary>회복 숫자 — 보통 피해 숫자와 같은 크기 · 움직임, 초록색.</summary>
        public void ShowHeal(string text, float speed)
        {
            if (damageText == null) { ShowFloat(text, healNumberColor, speed, true); return; }
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(DamageRoutine(text, healNumberColor, 1f, speed));
        }

        private IEnumerator DamageRoutine(string text, Color color, float baseScale, float speed)
        {
            var rt = damageText.rectTransform;
            damageText.text = text;
            float dur = 0.9f / speed;
            float pop = 0.12f / speed;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                // 튀어나옴: 1.8배 → 1배, 그 뒤 위로 떠오르며 사라짐
                float s = t < pop ? Mathf.Lerp(1.8f, 1f, t / pop) : 1f;
                rt.localScale = Vector3.one * baseScale * s;
                float k = Mathf.Clamp01((t - pop) / (dur - pop));
                rt.anchoredPosition = new Vector2(0f, 50f * k);
                color.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                damageText.color = color;
                yield return null;
            }
            damageText.text = "";
            rt.localScale = Vector3.one;
            rt.anchoredPosition = Vector2.zero;
            damageRoutine = null;
        }

        /// <summary>예전 방식 (HP를 지금 값으로).</summary>
        public IEnumerator PlayHit(float speed)
        {
            if (Unit == null) yield break;
            yield return PlayHit(speed, Unit.hp, Unit.maxHp);
        }

        private void RaiseOrder()
        {
            var rs = GetComponentsInChildren<SpriteRenderer>(true);
            if (baseOrders == null || baseOrders.Length != rs.Length)
            {
                baseOrders = new int[rs.Length];
                for (int i = 0; i < rs.Length; i++) baseOrders[i] = rs[i].sortingOrder;
            }
            for (int i = 0; i < rs.Length; i++) rs[i].sortingOrder = baseOrders[i] + 60;
        }

        private void RestoreOrder()
        {
            if (baseOrders == null) return;
            var rs = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < rs.Length && i < baseOrders.Length; i++) rs[i].sortingOrder = baseOrders[i];
        }

        /// <summary>쓰러짐 — 그림이 사라지고 이름 · HP 바도 지운다.</summary>
        /// <summary>쓰러졌던 유닛이 되살아남 (유순 '성문을 열어라'): 다시 나타나고 HP 바를 채운다.</summary>
        public IEnumerator PlayRevive(int hp, int maxHp, float speed, string label = null)
        {
            dead = false;
            body.gameObject.SetActive(true);
            hpRoot.gameObject.SetActive(true);
            var c = body.color;
            c.a = 0f;
            body.color = c;
            RefreshHp(hp, maxHp);
            RefreshStatus();
            ShowFloat(string.IsNullOrEmpty(label) ? "부활!" : label, new Color(0.75f, 0.55f, 1f), speed);
            float t = 0f;
            float dur = 0.4f / speed;
            while (t < dur)
            {
                t += Time.deltaTime;
                c.a = Mathf.Clamp01(t / dur);
                body.color = c;
                yield return null;
            }
            c.a = 1f;
            body.color = c;
        }

        public IEnumerator PlayDeath(float speed)
        {
            dead = true;
            RefreshStatus();
            StopFinish();
            ClearPreview();
            float t = 0f;
            float dur = 0.4f / speed;
            var c0 = body.color;
            while (t < dur)
            {
                t += Time.deltaTime;
                var c = c0;
                c.a = Mathf.Lerp(c0.a, 0f, t / dur);
                body.color = c;
                yield return null;
            }
            body.gameObject.SetActive(false);
            hpRoot.gameObject.SetActive(false);
            ShowInfo(false);
            SetBlocked(false, false);
            if (weaknessText != null) weaknessText.gameObject.SetActive(false);
            if (brokenText != null) brokenText.gameObject.SetActive(false);
            if (flash != null) flash.enabled = false;
        }

        private struct FloatItem { public string text; public Color color; public float speed; public bool big; }
        private readonly Queue<FloatItem> floatQueue = new Queue<FloatItem>();
        private int floatsAlive;

        /// <summary>떠오르는 글자가 아직 남아 있나 (줄 서 있는 것 포함).</summary>
        public bool FloatBusy => floatRoutine != null || floatsAlive > 0 || floatQueue.Count > 0;

        /// <summary>머리 위로 떠오르는 글자. 겹치면 앞 글자를 지우지 않고 floatInterval 간격으로 줄 서서 위로 쌓인다.</summary>
        public void ShowFloat(string text, Color color, float speed, bool big = false)
        {
            floatQueue.Enqueue(new FloatItem { text = text, color = color, speed = Mathf.Max(0.1f, speed), big = big });
            if (floatRoutine == null && isActiveAndEnabled) floatRoutine = StartCoroutine(FloatRunner());
        }

        private IEnumerator FloatRunner()
        {
            while (floatQueue.Count > 0)
            {
                var item = floatQueue.Dequeue();
                var ft = FreeFloatText();
                if (ft != null)
                {
                    floatsAlive++;
                    StartCoroutine(FloatOne(ft, item));
                }
                yield return new WaitForSeconds(floatInterval / item.speed);
            }
            floatRoutine = null;
        }

        private Text FreeFloatText()
        {
            if (floatPool == null || floatPool.Length == 0) return floatText;
            foreach (var ft in floatPool) if (ft != null && string.IsNullOrEmpty(ft.text)) return ft;
            return null; // 전부 쓰는 중이면 건너뜀 (아주 드묾)
        }

        private IEnumerator FloatOne(Text ft, FloatItem item)
        {
            var rt = ft.rectTransform;
            ft.gameObject.SetActive(true);
            ft.text = item.text;
            ft.fontSize = item.big ? 40 : 30;
            float dur = floatSeconds / item.speed;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float rise = 1f - (1f - k) * (1f - k); // 처음 빠르게 올라가 다음 글자와 겹치지 않게
                rt.anchoredPosition = new Vector2(0f, floatRise * rise);
                float a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                ft.color = new Color(item.color.r, item.color.g, item.color.b, a);
                yield return null;
            }
            ft.text = "";
            rt.anchoredPosition = Vector2.zero;
            floatsAlive = Mathf.Max(0, floatsAlive - 1);
        }
    }
}
