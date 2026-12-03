using UnityEngine;

namespace ClearSky
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
    public class SimplePlayerController : MonoBehaviour
    {
        public float walkSpeed = 4f;
        public float runMultiplier = 1.8f;

        private Rigidbody2D rb;
        private Animator anim;

        // Update에서 읽은 입력을 FixedUpdate까지 보존
        private Vector2 _moveInput;
        private bool _isRunning;

        // 코드에서 이동을 잠그는 플래그 (직렬화 제외 → 도메인 리로드 시 자동 해제)
        [System.NonSerialized] private bool _lockedByCode;

        // 바라보는 방향 — Animator 의 dir 파라미터와 같은 값. 0=아래 · 1=옆 · 2=위.
        // 입력이 없으면 마지막 방향을 유지한다 (제자리 대기도 방향을 가진다).
        private int _dir;

        // ── 우편함 23 — 직접 조작 대각선 ──
        // 값 에셋 「루_대각선이동_허용」(1 = 켜짐 · 0 = 가로 · 세로로만). 켜져 있으면 대각선으로 가되 빨라지지 않고(길이 1로 맞춤),
        // 먼저 누르고 있던 키의 방향을 계속 본다. 꺼져 있으면 나중에 누른 키의 축으로만 걷는다.
        public const string DiagonalValueName = "루_대각선이동_허용";
        private int  _firstAxis = -1;   // 먼저 누른 축: 0 = 가로 · 1 = 세로 · −1 = 아무것도
        private bool _diagonal;         // 지금 대각선으로 걷는 중(그리는 위치 1px 맞춤)
        private bool _alignPending;     // 대각선이 막 시작됨 — 다음 물리 주기에 위치를 1px 격자에 맞춘다

        /// <summary>대각선 이동을 허용하는가(값 에셋 · 기본 켜짐).</summary>
        public static bool DiagonalAllowed => MoveValues.Get(DiagonalValueName, 1f) >= 0.5f;

        /// <summary>지금 이동 입력이 있는가(쿠루 따라오기 · 우편함 23).</summary>
        public bool IsMoving => _moveInput != Vector2.zero;

        /// <summary>지금 걸음 속도(유닛/초) — 걷기 walkSpeed · 달리기 × runMultiplier · 버프 반영. 멈춰 있어도 이 값(쿠루 따라오기 · 우편함 23).</summary>
        public float CurrentMoveSpeed
        {
            get
            {
                float sp = walkSpeed * (_isRunning ? runMultiplier : 1f);
                if (BuffManager.Instance != null) sp *= Mathf.Max(0f, BuffManager.Instance.SpeedMultiplier);
                return sp;
            }
        }

        void Start()
        {
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponent<Animator>();
            rb.gravityScale = 0f;
            // 물리 스텝 사이 렌더링 위치를 보간해 달릴 때 버벅임 제거
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        /// <summary>코드에서 플레이어 이동을 잠급니다.</summary>
        public void Lock()
        {
            _lockedByCode = true;
            _moveInput = Vector2.zero;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            // 걷던 중에 잠기면 걷기 그림이 제자리에서 계속 돌았다(대사 · 페이드 동안). 잠그는 순간 한 번만 끈다 —
            // 잠근 뒤 컷씬이 직접 걷기를 켜는 것(LuPose 등)은 막지 않는다.
            if (anim == null) anim = GetComponent<Animator>();
            if (anim != null && anim.isActiveAndEnabled) anim.SetBool("isRun", false);
            SetRunBoost(false);   // 달리기 배속을 컷씬에 남기지 않는다
        }

        /// <summary>코드에서 걸었던 이동 잠금을 해제합니다.</summary>
        public void Unlock()
        {
            _lockedByCode = false;
            enabled = true; // 이전 방식(enabled=false)으로 잠겼던 경우도 복구
        }

        private void Update()
        {
            // 턴제 배틀 오버레이 중(timeScale=0)이거나 코드 잠금 상태에는 입력 차단
            if (Time.timeScale == 0f || _lockedByCode)
            {
                _moveInput = Vector2.zero;
                SetDiagonal(false);
                return;
            }

            // 기절 디버프 — 이동 불가
            if (BuffManager.Instance != null && BuffManager.Instance.IsStunned)
            {
                _moveInput = Vector2.zero;
                SetDiagonal(false);
                anim.SetBool("isRun", false);
                SetRunBoost(false);
                return;
            }

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");

            // 우편함 23: 먼저 누른 축을 기억한다. 둘을 같은 프레임에 누르면 가로를 먼저로 친다.
            bool hOn = h != 0, vOn = v != 0;
            if (!hOn && !vOn) _firstAxis = -1;
            else if (hOn && !vOn) _firstAxis = 0;
            else if (vOn && !hOn) _firstAxis = 1;
            else if (_firstAxis < 0) _firstAxis = 0;
            bool both = hOn && vOn;
            if (both && !DiagonalAllowed)
            {
                // 스위치 꺼짐 — 나중에 누른 키의 축으로만 걷고 그쪽을 본다.
                if (_firstAxis == 0) h = 0f; else v = 0f;
                both = false;
            }

            _moveInput = new Vector2(h, v);
            if (_moveInput.sqrMagnitude > 1f) _moveInput.Normalize();   // 대각선으로 갈 때 빨라지지 않게(걷기 · 달리기 속도 그대로)
            SetDiagonal(both);
            _isRunning = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // 스프라이트 방향·애니메이션은 프레임 단위로 즉시 반영
            // ⚠ 크기는 건드리지 않고 부호만 뒤집는다. (-1,1,1) 을 통째로 대입하면
            //    씬에 박힌 스케일(도트 규격 전환 이후 0.5625)이 지워져, 좌/우를 처음
            //    누르는 순간 캐릭터가 1.78배로 커진 채 돌아오지 않는다.
            //    CompanionFollow 도 같은 형태로 방향만 바꾼다.
            //    방향은 0=아래 · 1=옆 · 2=위 로 Animator 의 dir 에 넘긴다. right 스프라이트는
            //    만들지 않고 left 를 flipX 로 뒤집는다(§11) — left 가 왼쪽을 보므로
            //    왼쪽이 +, 오른쪽이 - 다.
            if (both)
            {
                // 대각선 — 먼저 누르고 있던 키의 방향을 계속 본다(그림이 이리저리 바뀌지 않게).
                if (_firstAxis == 0)
                {
                    _dir = 1;
                    Vector3 s = transform.localScale;
                    s.x = Mathf.Abs(s.x) * (h > 0 ? -1f : 1f);
                    transform.localScale = s;
                }
                else
                {
                    _dir = v > 0 ? 2 : 0;
                    Vector3 s = transform.localScale;
                    s.x = Mathf.Abs(s.x);
                    transform.localScale = s;
                }
            }
            else if (h != 0)
            {
                _dir = 1;
                Vector3 s = transform.localScale;
                s.x = Mathf.Abs(s.x) * (h > 0 ? -1f : 1f);
                transform.localScale = s;
            }
            else if (v != 0)
            {
                _dir = v > 0 ? 2 : 0;
                Vector3 s = transform.localScale;
                s.x = Mathf.Abs(s.x);   // 위·아래 스프라이트는 뒤집지 않는다
                transform.localScale = s;
            }

            // 입력이 없으면 애니메이터의 방향을 따른다 — 컷씬 · 소파(LuPose.Face 등)가 돌려놓은 방향이
            // 조작이 돌아온 첫 프레임에 예전 방향으로 되돌아가던 것을 막는다.
            if (_moveInput == Vector2.zero) _dir = anim.GetInteger("dir");
            anim.SetInteger("dir", _dir);
            anim.SetBool("isRun", _moveInput != Vector2.zero);
            // 달릴 때는 걷기 그림도 그만큼 빨리 — 예전엔 1.8배로 미끄러지며 걷는 빠르기 그대로였다.
            SetRunBoost(_moveInput != Vector2.zero && _isRunning);
        }

        // 속도 적용은 물리 엔진과 동기화된 FixedUpdate에서 처리
        private void FixedUpdate()
        {
            // 우편함 23: 대각선이 막 시작된 주기에 위치를 1px 격자에 맞춘다 — 가로 · 세로 속도가 같으니 이후 두 축이 같은 프레임에 1px씩 넘어간다.
            if (_alignPending)
            {
                _alignPending = false;
                rb.position = PixelSnap.Snap(rb.position);
            }
            // 맞아서 밀리는 중 — 입력 속도로 덮어쓰지 않고 밀린 속도를 줄여 간다.
            if (Time.time < _knockbackUntil)
            {
                rb.linearVelocity *= KnockbackDamping;
                return;
            }
            float currentSpeed = walkSpeed * (_isRunning ? runMultiplier : 1f);
            // 이동속도 버프 (SpeedUp/SpeedDown) 반영
            if (BuffManager.Instance != null)
                currentSpeed *= Mathf.Max(0f, BuffManager.Instance.SpeedMultiplier);
            rb.linearVelocity = _moveInput * currentSpeed;
        }

        // 달리기 배속 — 켜질 때 곱하고 꺼질 때 나눈다. 다른 연출이 정한 재생 속도(S#04H 떨리는 다리 · 화면 정지)를 덮어쓰지 않으려고
        // 절대값을 넣지 않는다. 멈춰 있는(0) 애니메이터는 건드리지 않는다.
        bool _runBoost;
        void SetRunBoost(bool on)
        {
            if (on == _runBoost || anim == null || runMultiplier <= 0f) return;
            if (on && anim.speed == 0f) return;
            _runBoost = on;
            anim.speed = on ? anim.speed * runMultiplier : anim.speed / runMultiplier;
        }

        // ── 맞음 반응 — 필드 전투(EnemyAI)가 부른다 ──
        const float KnockbackSeconds = 0.15f;
        const float KnockbackDamping = 0.8f;     // 물리 주기마다 곱한다(0.15초 ≈ 7주기 → 처음 속도의 약 20%)
        const float HurtBlinkSeconds = 0.3f;
        const float HurtBlinkInterval = 0.05f;
        float _knockbackUntil;
        Coroutine _hurtBlink;
        readonly System.Collections.Generic.List<SpriteRenderer> _blinking = new System.Collections.Generic.List<SpriteRenderer>();

        /// <summary>맞아서 밀린다 — 0.15초 동안 입력 대신 이 속도로 밀리고 줄어든다. 그리는 그림은 0.3초 깜빡인다.</summary>
        public void Knockback(Vector2 velocity)
        {
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            _knockbackUntil = Time.time + KnockbackSeconds;
            rb.linearVelocity = velocity;
            if (_hurtBlink != null) { StopCoroutine(_hurtBlink); EndBlink(); }
            if (isActiveAndEnabled) _hurtBlink = StartCoroutine(HurtBlink());
        }

        System.Collections.IEnumerator HurtBlink()
        {
            // 지금 켜져 있는 그림만 깜빡인다 — 원래 꺼 둔 자식 그림을 끝에 켜 버리지 않게.
            _blinking.Clear();
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
                if (sr.enabled) _blinking.Add(sr);
            float t = 0f;
            bool hidden = false;
            while (t < HurtBlinkSeconds)
            {
                hidden = !hidden;
                foreach (var sr in _blinking) if (sr != null) sr.enabled = !hidden;
                yield return new WaitForSeconds(HurtBlinkInterval);
                t += HurtBlinkInterval;
            }
            EndBlink();
            _hurtBlink = null;
        }

        void EndBlink()
        {
            foreach (var sr in _blinking) if (sr != null) sr.enabled = true;
            _blinking.Clear();
        }

        /// <summary>대각선으로 걷는 동안만 그리는 위치를 1px 에 맞춘다(우편함 23 · PixelSnap). 가로 · 세로 한 축 걸음은 전과 같다.</summary>
        private void SetDiagonal(bool on)
        {
            if (on == _diagonal) return;
            _diagonal = on;
            if (on) { _alignPending = true; PixelSnap.Begin(transform); }
            else PixelSnap.End(transform);
        }

        private void OnDisable()
        {
            if (_hurtBlink != null)
            {
                StopCoroutine(_hurtBlink);
                _hurtBlink = null;
                EndBlink();
            }
            if (_diagonal) { _diagonal = false; PixelSnap.End(transform); }
        }

        // 전투 진입은 EncounterManager / EnemyEncounterTrigger 에서 처리합니다.
        // (이전 코드 제거 — 비가산 LoadScene 이 EncounterManager 와 충돌하던 원인)
    }
}
