using System.Collections;
using UnityEngine;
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
        [Tooltip("수동 모드: 차례인 아군 발밑 네모 꺽쇠 (꺼둔 상태로 둔다)")]
        public SpriteRenderer turnMarker;
        [Tooltip("수동 모드: 고를 수 있는 대상 발밑 빨간 꺽쇠 (꺼둔 상태로 둔다)")]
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

        public BattleUnit Unit { get; private set; }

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
            RestoreOrder();
            if (arrow != null) arrow.gameObject.SetActive(false);
            floatRoutine = null;
            transform.localPosition = rootHome;

            bool has = unit != null;
            body.gameObject.SetActive(has);
            hpRoot.gameObject.SetActive(has);
            nameText.gameObject.SetActive(has);
            emptyMarker.gameObject.SetActive(!has && showEmptyMarker);
            floatText.text = "";
            finishRoutine = flashRoutine = damageRoutine = null;
            if (flash != null) flash.enabled = false;
            if (damageText != null) damageText.text = "";

            if (!has) return;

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
            nameText.text = (unit.IsLeader ? "★" : "") + unit.data.unitName;
            RefreshHp();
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
            float r = maxHp <= 0 ? 0f : hp / (float)maxHp;
            var s = hpFill.localScale;
            s.x = Mathf.Clamp01(r);
            hpFill.localScale = s;
        }

        // ── 수동 모드 표시 ──────────────────────────────────

        private int targetState; // 0 꺼짐 · 1 고를 수 있음(깜빡임) · 2 마우스를 올림(진하게)

        /// <summary>차례 표시 (발밑 꺽쇠) 켜기 · 끄기.</summary>
        public void SetTurnMarker(bool on)
        {
            if (turnMarker != null) turnMarker.gameObject.SetActive(on);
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
                var c = targetMarkerColor;
                c.a = targetState >= 2 ? 1f : 0.25f + 0.5f * wave;
                targetMarker.color = c;
                float sc = targetState >= 2 ? 1.12f : 1f;
                targetMarker.transform.localScale = new Vector3(sc, sc, 1f);
            }
        }

        private void Update()
        {
            UpdateMarkers();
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
            Vector3 home = transform.parent != null ? transform.parent.TransformPoint(rootHome) : rootHome;
            yield return MoveTo(home, awayJump, speed);
            transform.localPosition = rootHome;
            away = false;
            RestoreOrder();
        }

        private IEnumerator MoveTo(Vector3 dest, bool jump, float speed)
        {
            Vector3 from = transform.position;
            float dur = (jump ? jumpSeconds : dashSeconds) / Mathf.Max(0.1f, speed);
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
                if (jump) p.y += jumpHeight * 4f * k * (1f - k);
                transform.position = p;
                yield return null;
            }
            transform.position = dest;
            body.flipX = faceLeft;
            SetWalking(wasWalking);
        }

        /// <summary>제자리 화살: 공격 그림 도중에 화살이 날아가 대상에 닿을 때까지.</summary>
        private IEnumerator Shoot(UnitSlotView target, float speed)
        {
            yield return AttackUntilHit(speed); // 타격 프레임 = 화살을 놓는 순간

            // 화살
            if (arrow != null)
            {
                Vector3 from = body.transform.position + Vector3.up * 0.3f;
                Vector3 to = target.body != null ? target.body.transform.position + Vector3.up * 0.3f : target.transform.position;
                from.z = to.z = arrow.transform.position.z;
                Vector3 d = to - from;
                arrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                arrow.gameObject.SetActive(true);
                float dur = d.magnitude / Mathf.Max(1f, arrowSpeed * speed);
                float t = 0f;
                while (t < dur)
                {
                    t += Time.deltaTime;
                    arrow.transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / dur));
                    yield return null;
                }
                arrow.gameObject.SetActive(false);
            }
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
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                body.transform.localPosition = bodyHome + back * knockDistance * Mathf.Sin(k * Mathf.PI);
                yield return null;
            }
            body.transform.localPosition = bodyHome;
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
        public void ShowDamage(string text, bool crit, float speed)
        {
            if (damageText == null) { ShowFloat(text, crit ? critNumberColor : Color.white, speed, crit); return; }
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(DamageRoutine(text, crit, speed));
        }

        private IEnumerator DamageRoutine(string text, bool crit, float speed)
        {
            var rt = damageText.rectTransform;
            Color color = crit ? critNumberColor : Color.white;
            float baseScale = crit ? critNumberScale : 1f;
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
        public IEnumerator PlayDeath(float speed)
        {
            dead = true;
            StopFinish();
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
            nameText.gameObject.SetActive(false);
            if (flash != null) flash.enabled = false;
        }

        public void ShowFloat(string text, Color color, float speed, bool big = false)
        {
            if (floatRoutine != null) StopCoroutine(floatRoutine);
            floatRoutine = StartCoroutine(FloatRoutine(text, color, speed, big));
        }

        private IEnumerator FloatRoutine(string text, Color color, float speed, bool big)
        {
            var rt = floatText.rectTransform;
            var home = new Vector2(0f, 0f);
            floatText.text = text;
            floatText.fontSize = big ? 40 : 30;
            float dur = 0.8f / speed;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = t / dur;
                rt.anchoredPosition = home + new Vector2(0f, 40f * k);
                floatText.color = new Color(color.r, color.g, color.b, 1f - k * k);
                yield return null;
            }
            floatText.text = "";
            rt.anchoredPosition = home;
            floatRoutine = null;
        }
    }
}
