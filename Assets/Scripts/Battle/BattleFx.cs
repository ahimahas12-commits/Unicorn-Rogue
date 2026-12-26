using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 전투 연출 (GDD 17장, 1차: 모든 공격 · 무너짐 · 치명타/약점). 그림을 새로 쓰지 않고 멈춤 · 흔들림 · 줌 · 글자로.
    /// 빌드 스크립트(4. 전투 씬 만들기)가 Main Camera에 붙인다. 전투 화면(WaveController · BattleTestController)은 아래 static 함수만 부른다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BattleFx : MonoBehaviour
    {
        public static BattleFx Instance { get; private set; }

        [Header("0단계 · 모든 공격")]
        [Tooltip("맞는 순간 멈춤 (초, 보통 기준)")]
        public float hitStopSeconds = 0.05f;

        [Header("모든 공격 줌인 (GDD 18.1)")]
        [Tooltip("보통 공격 줌인 정도 (치명타 · 약점보다 얕게)")]
        public float normalZoomSize = 0.92f;
        [Tooltip("보통 공격: 타격 직전 자세로 멈춰 있는 시간")]
        public float normalHoldSeconds = 0.03f;
        [Tooltip("공격 시작 때 줌인에 걸리는 시간 (기술 이름이 뜨는 순간부터)")]
        public float startZoomSeconds = 0.25f;
        [Tooltip("행동이 다 끝난 뒤 원래 화면으로 천천히 돌아오는 시간")]
        public float releaseSeconds = 0.4f;

        [Header("1단계 · 치명타 · 약점")]
        public float bigHitStopSeconds = 0.14f;
        [Tooltip("줌인 정도 (카메라 크기 배율, 작을수록 크게 당김)")]
        public float zoomSize = 0.82f;
        [Tooltip("공격자 · 대상 가운데로 얼마나 다가갈지 (0~1)")]
        public float zoomFollow = 0.6f;
        public float zoomInSeconds = 0.15f;
        public float zoomOutSeconds = 0.2f;
        [Tooltip("줌인이 끝난 뒤 타격 직전 자세로 더 멈춰 있는 시간")]
        public float windUpHoldSeconds = 0.08f;
        public Color critColor = new Color(1f, 0.85f, 0.15f, 1f);
        public Color weakColor = new Color(1f, 0.55f, 0.2f, 1f);

        [Header("관통 (방어력 무시, 12-24)")]
        public Color pierceColor = new Color(0.45f, 0.85f, 1f, 1f);
        public float pierceStopSeconds = 0.18f;
        public float pierceShake = 0.12f;

        [Header("2단계 · 무너짐")]
        public float breakShake = 0.18f;
        public float breakShakeSeconds = 0.25f;
        public float bigHitShake = 0.08f;

        private Camera cam;
        private Vector3 homePos;
        private float homeSize;
        private Vector3 zoomOffset;
        private float zoomFactor = 1f;
        private float shakeAmp, shakeLeft, shakeTotal;
        private bool dirty;
        private bool armed, armedBig;
        private bool focused, focusedBig;
        private bool pendingBig, hasPendingPoint;
        private Vector3 pendingPoint;
        private UnitSlotView pendingAttacker, pendingTarget;
        private Coroutine zoomRoutine;

        // ─────────────────────────────────────────────────────
        // 설정: 연출 보통 / 빠르게 / 끄기 (저장됨)
        // ─────────────────────────────────────────────────────

        public enum Level { Normal, Fast, Off }
        private const string PrefKey = "UR_BattleFxLevel";

        public static Level Current
        {
            get => (Level)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 2);
            set { PlayerPrefs.SetInt(PrefKey, (int)value); PlayerPrefs.Save(); }
        }

        public static string Label =>
            Current == Level.Normal ? "연출: 보통" : Current == Level.Fast ? "연출: 빠르게" : "연출: 끄기";

        public static void Cycle()
        {
            Current = (Level)(((int)Current + 1) % 3);
            if (Current == Level.Off && Instance != null) Instance.ResetCamera();
        }

        /// <summary>연출 길이 배율: 보통 1, 빠르게 0.5, 끄기 0. 자동 모드에서는 줌을 더 짧게.</summary>
        private static float Scale => Current == Level.Normal ? 1f : Current == Level.Fast ? 0.5f : 0f;
        private static float ZoomScale => Scale * (BattleMode.Manual ? 1f : 0.6f);

        /// <summary>연출 단계 사이 간격 배율 (GDD 18.1): 보통 1, 빠르게 0.6, 끄기 0.35.</summary>
        public static float BeatScale => Current == Level.Normal ? 1f : Current == Level.Fast ? 0.6f : 0.35f;

        // ─────────────────────────────────────────────────────
        // 전투 화면이 부르는 함수
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// 공격(Act) 이벤트 직전: 모든 공격(반격 제외)에 줌을 준비한다 (GDD 18.1).
        /// 치명타 · 약점으로 맞을 공격이면 더 깊이 당기고 더 오래 멈춘다.
        /// </summary>
        public static void PrepareAct(List<BattleEvent> list, int actIndex)
        {
            if (Instance == null) return;
            var e = list != null && actIndex >= 0 && actIndex < list.Count ? list[actIndex] : null;
            Instance.armed = Scale > 0f && e != null && e.type == BattleEventType.Act && !e.isCounter && e.target != null;
            Instance.armedBig = Instance.armed && IsBigHit(list, actIndex);
        }

        /// <summary>
        /// 공격 시작 (기술 이름이 뜨는 순간, 12-18): 준비된 공격이면 바로 공격자 · 대상이 함께 보이게 줌인해 둔다.
        /// 치명타 · 약점이면 맞기 직전(WindUp)에 한 번 더 깊이 당긴다. 원래 화면으로는 행동이 다 끝난 뒤 Release.
        /// </summary>
        public static void BeginAct(UnitSlotView attacker, UnitSlotView target)
        {
            var fx = Instance;
            if (fx == null) return;
            bool go = fx.armed && attacker != null && target != null && attacker != target && ZoomScale > 0f;
            fx.pendingBig = go && fx.armedBig;
            fx.armed = fx.armedBig = false;
            fx.hasPendingPoint = false;
            fx.pendingAttacker = go ? attacker : null;
            fx.pendingTarget = go ? target : null;
            fx.pendingHoldOnly = false;
            if (!go) return;
            // 궁병 (제자리에서 쏨) 치명타 · 약점: 처음부터 깊게 한 번만 줌인 (보통 줌 → 깊은 줌 2번처럼 보이지 않게, 12-20)
            if (fx.pendingBig && ShootsInPlace(attacker)) fx.FocusBig(attacker.transform.position, target.transform.position);
            else fx.FocusOn(attacker.transform.position, target.transform.position);
        }

        /// <summary>제자리에서 쏘는 공격자 (궁병): 다가가지 않으니 줌을 두 단계로 나눌 필요가 없다.</summary>
        private static bool ShootsInPlace(UnitSlotView attacker) =>
            attacker != null && attacker.Unit != null && attacker.Unit.HasClass(ClassType.Archer);

        /// <summary>처음부터 깊게 줌인 (궁병 치명타 · 약점). 타격 직전(WindUp)에는 다시 당기지 않고 그 자세로 잠깐 멈추기만.</summary>
        private void FocusBig(Vector3 a, Vector3 b)
        {
            Vector3 off = (a + b) * 0.5f - homePos;
            off.z = 0f;
            focused = true;
            focusedBig = true;
            pendingBig = false;
            pendingHoldOnly = true;
            StartZoom(off * zoomFollow, zoomSize, startZoomSeconds * ZoomScale);
        }

        /// <summary>이미 깊게 줌인해 둠 → WindUp에서는 멈추기만 (FocusBig)</summary>
        private bool pendingHoldOnly;

        /// <summary>공격자 · 대상 가운데로 보통 깊이 줌인 (공격 시작 때).</summary>
        private void FocusOn(Vector3 a, Vector3 b)
        {
            Vector3 off = (a + b) * 0.5f - homePos;
            off.z = 0f;
            focused = true;
            focusedBig = false;
            StartZoom(off * zoomFollow * 0.6f, normalZoomSize, startZoomSeconds * ZoomScale);
        }

        /// <summary>행동(기록 한 묶음)이 다 끝났을 때: 줌인 중이면 천천히 원래 화면으로.</summary>
        public static void Release()
        {
            var fx = Instance;
            if (fx == null) return;
            fx.pendingAttacker = fx.pendingTarget = null;
            fx.hasPendingPoint = false;
            fx.pendingHoldOnly = false;
            if (!fx.focused && fx.zoomFactor >= 1f) return;
            fx.focused = fx.focusedBig = false;
            fx.StartZoom(Vector3.zero, 1f, fx.releaseSeconds * Mathf.Max(0.3f, ZoomScale));
        }

        /// <summary>여러 명을 한꺼번에 치는 공격 (일제 사격): 맞는 무리 가운데로 줌 준비.</summary>
        public static void BeginGroup(UnitSlotView attacker, List<UnitSlotView> targets, bool big)
        {
            var fx = Instance;
            if (fx == null) return;
            fx.armed = fx.armedBig = false;
            fx.pendingAttacker = fx.pendingTarget = null;
            fx.hasPendingPoint = false;
            if (attacker == null || targets == null || targets.Count == 0 || ZoomScale <= 0f) return;
            Vector3 c = Vector3.zero;
            foreach (var t in targets) c += t.transform.position;
            fx.pendingPoint = c / targets.Count;
            fx.hasPendingPoint = true;
            fx.pendingAttacker = attacker;
            fx.pendingBig = big;
            fx.pendingHoldOnly = false;
            if (big && ShootsInPlace(attacker)) fx.FocusBig(attacker.transform.position, fx.pendingPoint); // 일제 사격도 한 번만
            else fx.FocusOn(attacker.transform.position, fx.pendingPoint);
        }

        /// <summary>
        /// 공격 그림이 타격 프레임 바로 앞일 때 (UnitSlotView가 부름): 큰 한 방이면 그 자세로 잠깐 멈추고
        /// 공격자 · 대상 쪽으로 줌인한 뒤 타격 (근접은 다가간 뒤, 궁병은 화살을 놓기 직전).
        /// </summary>
        public static IEnumerator WindUp(UnitSlotView attacker)
        {
            var fx = Instance;
            if (fx == null || fx.pendingAttacker == null || fx.pendingAttacker != attacker) yield break;
            var target = fx.pendingTarget;
            bool usePoint = fx.hasPendingPoint;
            Vector3 point = fx.pendingPoint;
            bool big = fx.pendingBig;
            bool holdOnly = fx.pendingHoldOnly;
            fx.pendingAttacker = fx.pendingTarget = null;
            fx.hasPendingPoint = false;
            fx.pendingHoldOnly = false;
            if ((target == null && !usePoint) || ZoomScale <= 0f) yield break;
            if (!big)
            {
                // 보통 공격: 이미 공격 시작 때 줌인해 있다. 타격 직전 자세로 아주 짧게만
                // (궁병 치명타 · 약점은 이미 깊게 줌인해 있다 → 쏘기 직전 조금 더 길게 멈춤)
                yield return new WaitForSecondsRealtime((holdOnly ? fx.windUpHoldSeconds : fx.normalHoldSeconds) * ZoomScale);
                yield break;
            }
            // 치명타 · 약점: 맞기 직전 한 번 더 깊이 (지금 자리 = 근접은 다가간 뒤)
            Vector3 aim = usePoint ? point : target.transform.position;
            Vector3 mid = (attacker.transform.position + aim) * 0.5f;
            Vector3 off = mid - fx.homePos;
            off.z = 0f;
            fx.focused = true;
            fx.focusedBig = true;
            float secs = fx.zoomInSeconds * ZoomScale;
            fx.StartZoom(off * fx.zoomFollow, fx.zoomSize, secs);
            yield return new WaitForSecondsRealtime(secs + fx.windUpHoldSeconds * ZoomScale);
        }

        /// <summary>맞는 순간: 짧게 멈춤. 줌인 중이었으면 큰 글자 + 더 길게 멈춤 + 줌아웃.</summary>
        public static IEnumerator HitFx(BattleEvent e, UnitSlotView target, float speed)
        {
            var fx = Instance;
            if (fx == null || Scale <= 0f) yield break;
            speed = Mathf.Max(0.1f, speed);
            bool big = fx.focused && fx.focusedBig && !e.isCounter;
            // 약점 (치명타 아님): 깊은 줌 없이 "약점!" 글자 + 조금 긴 멈춤만 (12-20)
            bool weakOnly = !big && !e.isCounter && e.weakness && !e.critical;
            // 관통: 갑옷 조각이 튀고 + 더 길게 멈춤 (글자는 넣지 않는다, 사용자 12-24)
            if (e.pierced && target != null)
            {
                target.ShatterArmor(fx.pierceColor);
                fx.Shake(fx.pierceShake, 0.2f * Scale);
            }
            if (big && target != null)
            {
                if (e.critical) target.ShowFloat("치명!", fx.critColor, speed, true);
                fx.Shake(fx.bigHitShake, 0.15f * Scale);
            }
            if ((big || weakOnly) && target != null && e.weakness && !e.critical && e.actor != null)
                target.ShowFloat("약점! " + UnitTextUtil.WeaponChip(e.actor.data.weaponType), fx.weakColor, speed, true);
            float stop = big || weakOnly ? fx.bigHitStopSeconds : fx.hitStopSeconds;
            if (e.pierced) stop = Mathf.Max(stop, fx.pierceStopSeconds);
            yield return fx.Stop(stop * Scale / speed);
            // 원래 화면으로는 결과(피해 숫자 · 디버프 · 사기)가 다 나온 뒤 Release에서
        }

        /// <summary>빗나감: 줌은 그대로 두고 (행동이 끝나면 Release) 남은 준비만 지운다.</summary>
        public static void MissFx()
        {
            var fx = Instance;
            if (fx == null) return;
            fx.pendingAttacker = fx.pendingTarget = null;
            fx.hasPendingPoint = false;
        }

        /// <summary>보스 입장 발소리: 아주 작은 흔들림.</summary>
        public static void Footstep()
        {
            var fx = Instance;
            if (fx == null || Scale <= 0f) return;
            fx.Shake(0.05f, 0.12f);
        }

        /// <summary>무너짐: 버팀칸이 깨져 흩어지고 화면이 흔들린다.</summary>
        public static void BreakFx(UnitSlotView view)
        {
            var fx = Instance;
            if (fx == null || Scale <= 0f) return;
            if (view != null) view.ShatterPips();
            fx.Shake(fx.breakShake, fx.breakShakeSeconds * Mathf.Max(0.6f, Scale));
        }

        /// <summary>이 Act 뒤에 오는 같은 공격자 → 같은 대상의 맞음이 치명타 · 약점인가 (반격은 제외).</summary>
        public static bool IsBigHit(List<BattleEvent> list, int actIndex)
        {
            if (list == null || actIndex < 0 || actIndex >= list.Count) return false;
            var act = list[actIndex];
            if (act.type != BattleEventType.Act || act.isCounter || act.actor == null || act.target == null) return false;
            for (int j = actIndex + 1; j < list.Count; j++)
            {
                var e = list[j];
                if (e.type == BattleEventType.Act) return false;
                if (e.actor != act.actor || e.target != act.target) continue;
                if (e.type == BattleEventType.Miss) return false;
                if (e.type == BattleEventType.Hit) return !e.isCounter && e.critical; // 한 번 더 깊은 줌은 치명타만 (12-20)
            }
            return false;
        }

        // ─────────────────────────────────────────────────────
        // 카메라
        // ─────────────────────────────────────────────────────

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            homePos = transform.position;
            homeSize = cam != null ? cam.orthographicSize : 6f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
        }

        public void ResetCamera()
        {
            if (zoomRoutine != null) { StopCoroutine(zoomRoutine); zoomRoutine = null; }
            zoomOffset = Vector3.zero;
            zoomFactor = 1f;
            shakeLeft = 0f;
            focused = focusedBig = armed = armedBig = pendingBig = hasPendingPoint = false;
            pendingAttacker = pendingTarget = null;
            Apply();
        }

        private void StartZoom(Vector3 offset, float factor, float seconds)
        {
            if (zoomRoutine != null) StopCoroutine(zoomRoutine);
            zoomRoutine = StartCoroutine(ZoomTo(offset, factor, seconds));
        }

        private IEnumerator ZoomTo(Vector3 offset, float factor, float seconds)
        {
            Vector3 o0 = zoomOffset;
            float f0 = zoomFactor;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime; // 멈춤 중에도 줌은 이어진다
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                zoomOffset = Vector3.Lerp(o0, offset, k);
                zoomFactor = Mathf.Lerp(f0, factor, k);
                dirty = true;
                yield return null;
            }
            zoomOffset = offset;
            zoomFactor = factor;
            dirty = true;
            zoomRoutine = null;
        }

        private void Shake(float amp, float seconds)
        {
            if (seconds <= 0f || amp <= 0f) return;
            shakeAmp = Mathf.Max(shakeLeft > 0f ? shakeAmp : 0f, amp);
            shakeTotal = Mathf.Max(seconds, shakeLeft);
            shakeLeft = shakeTotal;
            dirty = true;
        }

        /// <summary>멈춤 (히트스톱): 잠깐 시간을 멈춘다. 다른 멈춤과 겹쳐도 마지막에 풀린다.</summary>
        private int stopCount;
        private IEnumerator Stop(float seconds)
        {
            if (seconds <= 0f) yield break;
            stopCount++;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            stopCount--;
            if (stopCount <= 0) { stopCount = 0; Time.timeScale = 1f; }
        }

        private void LateUpdate()
        {
            if (!dirty && shakeLeft <= 0f) return;
            Apply();
        }

        private void Apply()
        {
            Vector3 shake = Vector3.zero;
            if (shakeLeft > 0f)
            {
                shakeLeft -= Time.unscaledDeltaTime;
                float k = shakeTotal > 0f ? Mathf.Clamp01(shakeLeft / shakeTotal) : 0f;
                shake = (Vector3)(Random.insideUnitCircle * shakeAmp * k);
            }
            transform.position = homePos + zoomOffset + shake;
            if (cam != null) cam.orthographicSize = homeSize * zoomFactor;
            dirty = shakeLeft > 0f || zoomRoutine != null;
        }
    }
}
