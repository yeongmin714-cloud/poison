using ProjectName.Core;
using UnityEngine;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// AB-05/06: 화살 발사체.
    /// 중력의 영향을 받는 포물선 궤적으로 날아가며,
    /// 적 충돌 시 데미지를 입힙니다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArrowProjectile : MonoBehaviour
    {
        /// <summary>Shared bow-flight tuning used by firing and trajectory consumers.</summary>
        public const float BaseSpeed = 100f;   // [168-P2] 사거리 상향(11-21 사용자 요구, ×1.19)
        public const float GravityScale = 0.15f;
        public const float FlightLifetime = 10f;
        public static float GetSpeedForPower(float power) => BaseSpeed * (0.7f + 0.5f * Mathf.Clamp01(power));

        /// <summary>[트레일 증강] 비행 트레일 트림 상수 — 폭/수명/선명도를 한 곳에서 조정(트림용 public const).</summary>
        public const float TrailTimeMin = 0.85f;            // [240차 증강] 0.6f→0.85f — 네온 화살 증강(사용자 요구): 잔상 궤적 길이 ↑(164차 B2 경유)
        public const float TrailTimeMax = 1.25f;            // [240차 증강] 0.9f→1.25f — 고속 잔상 상한 연장(잔상 궤적 길이 ↑)
        public const float TrailStartWidth = 0.19f;         // [240차 증강] 0.15f→0.19f — 헤드 두께감 ↑(꼬리 테이퍼 계약은 TrailEndWidth 유지)
        public const float TrailEndWidth = 0.006f;          // 꼬리 테이퍼 폭(시작 폭과 비례 유지)
        public const float TrailMinVertexDistance = 0.02f;  // 잔상 연속성 최소 정점 간격
        public const float TrailHeadAlpha = 1.0f;           // 색상 램프 헤드 알파 — 네온 완성형 풀 브라이트 헤드
        public const float TrailMidAlpha = 0.82f;           // 램프 15% 지점 알파(헤드 스케일 비례)
        public const float TrailLateAlpha = 0.46f;          // 램프 45% 지점 알파(헤드 스케일 비례)
        public const float TrailTailAlpha = 0f;             // 램프 테일 알파 — 부드러운 소멸 유지
        public const float TrailGlowAlphaMin = 0.6f;        // [240차 증강] 0.45f→0.6f — 저속에서도 네온 유지
        public const float TrailGlowAlphaMax = 1f;          // Afterglow 고속 최대 알파
        /// <summary>[240차 증강] 트레일 밝기 승수 — 트레일 머티리얼 실측: EnsureTrailRenderer가 URP 파티클
        /// 언릿 애더티브(_Blend=2·SrcAlpha/One)로 확정 — 밝기 상한은 컬러값 의존. 머티리얼 틴트에 클램프 전
        /// 컬러 곱 1.25배(HDR >1 허용)를 적용해 증광한다. 그래디언트 키는 무변경 — [163차] 런타임 핀
        /// (startColor=Lerp(TrailColor,white,0.55)·endColor=TrailColor)과 230차 색 계약(흰→옅은청 2키)·
        /// 티어 팔레트(시안/골드/마젠타) 무손상. Play 튜닝 대기.</summary>
        public const float TrailColorIntensity = 1.25f;
        /// <summary>[240차 증강] 헤드 네온 증강 승수 — EnsureHeadGlow의 헤드 구체 스케일(HeadGlowDiameter)과
        /// 발광색 밝기에 동일 적용(기존 상수 구조 존중 — 승수 const로만 상향). Play 튜닝 대기.</summary>
        public const float HeadGlowBoostMultiplier = 1.3f;
        /// <summary>[네온 완성형] 트레일 테일 컬러키 — 흰 헤드에서 이어지는 옅은청 종결색(티어 무관 단일 램프).</summary>
        public static readonly Color TrailTailColor = new Color(0.75f, 0.82f, 1f);

        /// <summary>[163차] 스폰 주입 트레일 색 — 3티어 네온 팔레트(일반 시안/강화 골드/마법 마젠타). 기본=네온 시안.</summary>
        public Color TrailColor { get; private set; } = new Color(0.2f, 0.95f, 1f);

        /// <summary>[164차 B2] 헤드 네온 트림 — 본체 선단(로컬 +Y 앞쪽) 발광 구체 지름(월드 m).</summary>
        public const float HeadGlowDiameter = 0.1f;
        /// <summary>[164차 B2] TrailColor 미지정(투명 a<=0.01) 시 헤드 폴백 — 3티어 팔레트 기본 시안.</summary>
        public static readonly Color HeadGlowFallbackColor = new Color(0.2f, 0.95f, 1f);

        private MeshRenderer _head;        // [164차 B2] 본체 헤드(앞쪽) 발광 렌더러

        private float _damage = 10f;
        private float _lifetime = FlightLifetime;
        private float _elapsed = 0f;
        private Rigidbody _rb;
        private Collider _collider;
        private TrailRenderer _trail;      // [P25-C3] 소형 밝은 트레일
        private bool _stuck = false;    // 명중/지면 꽂힘 시 true — 회전 정렬·충돌 재처리 방지
        private float _wobbleTime = -1f;   // [P22-3] 박힘 직후 미세 진동 타이머
        private Quaternion _stuckRotation;
        /// <summary>[70차 후속19/C6] 발사 파워(0~1) — ArrowManager가 세팅. 파워 풀 명중 시 크리틱 연출.</summary>
        public float _power = 1f;


        /// <summary>[C 고품질] ArrowManager가 Spawn 후 주입 — 3티어 파라미터(관통/발광/스파크). Awake 이후 호출돼도 트레일은 유지.</summary>
        public void SetArrowData(ProjectName.Core.ArrowData data)
        {
            if (data == null) return;
            _arrowData = data;
            if (data.canPierce)
                _pierceRemaining = 1;   // 마법 화살 — 적 1기 추가 관통
            ApplyArrowVisuals();
        }

        /// <summary>[C 고품질] 주입된 티어로 트레일 그래디언트/스파크 트레일을 갱신. Awake에서 기본(일반)으로 생성됐어도
        /// SetArrowData가 실제 티어를 주입하므로 여기서 재색/보강한다.</summary>
        private void ApplyArrowVisuals()
        {
            if (_head != null) ApplyHeadGlowColor();   // [164차 B2] 티어 주입 시 헤드 네온 재색 — 트레일 램프와 동일 정합
            if (_trail == null) return;
            // [163차] 3티어 네온 램프 — Lerp(TrailColor, white, 0.55) 뜨거운 헤드 → TrailColor 종결 테일.
            Color head = Color.Lerp(TrailColor, Color.white, 0.55f);
            Color tail = TrailColor;
            var tgrad = new Gradient();
            tgrad.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(TrailHeadAlpha, 0f), new GradientAlphaKey(TrailMidAlpha, 0.15f), new GradientAlphaKey(TrailLateAlpha, 0.45f), new GradientAlphaKey(TrailTailAlpha, 1f) });
            _trail.colorGradient = tgrad;

            _trail.startColor = head;
            _trail.endColor = tail;
        }

        // [C 고품질] 3티어 파라미터(ArrowManager가 주입, Spawn 오버로드 경유)
        private ProjectName.Core.ArrowData _arrowData = ProjectName.Core.ArrowData.Regular;
        private int _pierceRemaining = 0;        // 마법 화살 관통 잔여(적 1기)
        private int _piercedId = -1;             // 이미 관통한 대상 instanceId (중복 재데미지 방지)
        private float _sparkAccum = 0f;          // 강화 화살 스파크 방출 누적(초)


        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            EnsureTrailRenderer();
            EnsureHeadGlow();   // [164차 B2] 본체 헤드 네온 — 트레일과 함께 Awake 완성
        }

        private void EnsureTrailRenderer()
        {
            // Awake may not run for objects created by EditMode tooling; keep Spawn visuals complete too.
            if (_trail != null) return;

            // [163차] 티어 네온 램프 애더티브 잔상 — Lerp(TrailColor, white, 0.55) 헤드→TrailColor 테일.
            _trail = GetComponent<TrailRenderer>();
            if (_trail == null) _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = TrailTimeMin;                        // [테스트45 P3 → 증강] 발사~도착점까지 잔상 유지
            _trail.startWidth = TrailStartWidth;               // [트레일 증강] 선명한 네온 라인 시작 폭
            _trail.endWidth = TrailEndWidth;                   // 꼬리로 극미세 테이퍼
            _trail.minVertexDistance = TrailMinVertexDistance; // 고속에서도 빈틈 없이(잔상 연속성)
            _trail.generateLightingData = false;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            var trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var tmat = new Material(trailShader != null ? trailShader : Shader.Find("Sprites/Default"));
            // [참조] 흰 스트릭이 화면에서 또렷이 빛나도록 애더티브 블렌드(WeaponSwingTrail 검증 패턴).
            if (tmat.HasProperty("_Surface")) tmat.SetFloat("_Surface", 1f);              // Transparent
            if (tmat.HasProperty("_Blend")) tmat.SetFloat("_Blend", 2f);                  // Additive
            tmat.SetOverrideTag("RenderType", "Transparent");
            if (tmat.HasProperty("_SrcBlend")) tmat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (tmat.HasProperty("_DstBlend")) tmat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (tmat.HasProperty("_ZWrite")) tmat.SetFloat("_ZWrite", 0f);
            tmat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            // [240차 증강] 밝기 승수 — 애더티브(Blend One) 합산 전 머티리얼 틴트에 클램프 전 컬러 곱 1.25배.
            // 그래디언트 키(아래 램프)는 무변경 — [163차] 런타임 핀·티어 팔레트 무손상, 렌더 밝기만 증광.
            Color trailTint = Color.white * TrailColorIntensity;
            if (tmat.HasProperty("_BaseColor")) tmat.SetColor("_BaseColor", trailTint);       // URP 파티클 언릿
            else if (tmat.HasProperty("_Color")) tmat.SetColor("_Color", trailTint);          // Sprites/Default 폴백
            _trail.material = tmat;
            // [163차] 3티어 네온 램프 — Lerp(TrailColor, white, 0.55) 뜨거운 헤드 → TrailColor 종결 테일.
            Color head = Color.Lerp(TrailColor, Color.white, 0.55f);
            Color tail = TrailColor;
            var tgrad = new Gradient();
            tgrad.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(TrailHeadAlpha, 0f), new GradientAlphaKey(TrailMidAlpha, 0.15f), new GradientAlphaKey(TrailLateAlpha, 0.45f), new GradientAlphaKey(TrailTailAlpha, 1f) });
            _trail.colorGradient = tgrad;
        }

        /// <summary>[164차 B2] 화살 본체 헤드 네온 — 자식 렌더러 중 헤드(앞쪽, 로컬 +Y 선단) MeshRenderer에
        /// TrailColor 기반 발광 머티리얼을 적용한다. 자식 렌더러 부재 시(스폰 트리글 = 렌더러 무본체) 신설:
        /// SpawnStarFlare(CreatePrimitive+MeshRenderer)·tmat(URP 파티클 언릿 애더티브) 파일 내 선례 준용.
        /// TrailColor 미지정(투명 a<=0.01) 시 HeadGlowFallbackColor(기본 시안) 폴백.</summary>
        private void EnsureHeadGlow()
        {
            if (_head == null)
            {
                // 헤드 선단 로컬 Y — 캡슐 콜리이더 실측(로컬 +Y 축 = 비행 방향), 부재 시 스케일 축 절반 폴백.
                float tipLocalY = transform.localScale.y * 0.5f;
                var cap = GetComponent<CapsuleCollider>();
                if (cap != null) tipLocalY = cap.height * 0.5f * 0.98f;

                // 기존 자식 MeshRenderer 중 앞쪽(로컬 +Y 최대) 것을 헤드로 승급 — 외부 스폰 변형 대응.
                foreach (var r in GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (r.transform == transform) continue;
                    if (_head == null || r.transform.localPosition.y > _head.transform.localPosition.y)
                        _head = r;
                }

                if (_head == null)
                {
                    var headGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    headGo.name = "ArrowHead";
                    var headCol = headGo.GetComponent<Collider>();
                    if (headCol != null)
                    {
                        // [164차 수리] EditMode에서 Destroy()는 에러 로그 → 편집 모드선 DestroyImmediate 분기
                        if (Application.isEditor && !Application.isPlaying) DestroyImmediate(headCol);
                        else Destroy(headCol);   // 발사체 히트 박스 이중화 방지
                    }
                    headGo.transform.SetParent(transform, false);
                    headGo.transform.localPosition = new Vector3(0f, tipLocalY, 0f);
                    // [240차 증강] 헤드 스케일 승수 — HeadGlowDiameter에 HeadGlowBoostMultiplier(1.3배대) 적용
                    // (기존 상수 구조 존중 — 승수 const로만 상향, Play 튜닝 대기).
                    float headDiameter = HeadGlowDiameter * HeadGlowBoostMultiplier;
                    // 부모 비균질 스케일(0.12, 0.9, 0.12) 상쇄 — 헤드 구체 균일 지름 유지.
                    var ps = transform.localScale;
                    headGo.transform.localScale = new Vector3(
                        headDiameter / Mathf.Max(ps.x, 0.0001f),
                        headDiameter / Mathf.Max(ps.y, 0.0001f),
                        headDiameter / Mathf.Max(ps.z, 0.0001f));
                    _head = headGo.GetComponent<MeshRenderer>();
                }

                if (_head == null) return;

                // [tmat 선례] 애더티브 발광 — 흰 헤드가 화면에서 또렷이 빛나도록(트레일과 동일 블렌드 체계).
                var headShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                var hmat = new Material(headShader != null ? headShader : Shader.Find("Sprites/Default"));
                if (hmat.HasProperty("_Surface")) hmat.SetFloat("_Surface", 1f);              // Transparent
                if (hmat.HasProperty("_Blend")) hmat.SetFloat("_Blend", 2f);                  // Additive
                hmat.SetOverrideTag("RenderType", "Transparent");
                if (hmat.HasProperty("_SrcBlend")) hmat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (hmat.HasProperty("_DstBlend")) hmat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (hmat.HasProperty("_ZWrite")) hmat.SetFloat("_ZWrite", 0f);
                hmat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                // [164차 수리] .material 게터는 편집 모드에서 인스턴스화 에러 로그 → sharedMaterial 명시 생성(인스턴스는 자체 new).
                _head.sharedMaterial = hmat;
            }
            ApplyHeadGlowColor();
        }

        /// <summary>[164차 B2] 헤드 발광색 — 트레일 헤드 램프(Lerp(TrailColor, white, 0.55))와 동일 정합.
        /// TrailColor 미지정(투명) 시 기본 시안 폴백. _BaseColor(URP)/_Color(폴백 셰이더) 이원 대응.</summary>
        private void ApplyHeadGlowColor()
        {
            if (_head == null) return;
            Color baseColor = TrailColor.a > 0.01f ? TrailColor : HeadGlowFallbackColor;
            // [240차 증강] 헤드 밝기 승수 — 애더티브 합산 전 컬러 곱 1.3배(스케일 승수와 동일 배율, HDR >1 허용).
            Color headColor = Color.Lerp(baseColor, Color.white, 0.55f) * HeadGlowBoostMultiplier;
            var m = _head.sharedMaterial;   // [164차 수리] material 게터 인스턴스화 방지 — 자체 생성 인스턴스 조회
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", headColor);
            else m.color = headColor;
        }

        /// <summary>화살 발사</summary>
        public static ArrowProjectile Spawn(Vector3 position, Vector3 direction, float speed, float damage, Color trailColor)
        {
            var go = new GameObject("Arrow(Clone)");
            go.transform.position = position;
            Vector3 launchDirection = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : Vector3.forward;
            // The capsule's long local +Y axis follows the initial camera-ray velocity.
            go.transform.rotation = Quaternion.LookRotation(launchDirection) * Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.12f, 0.9f, 0.12f);

            // Retain the former cylinder's capsule physics shape without its procedural mesh.
            var collider = go.AddComponent<CapsuleCollider>();
            if (collider != null)
            {
                collider.isTrigger = true;
            }

            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;                 // 중력은 아래 Update에서 공유 설정값으로 수동 적용
            rb.linearVelocity = launchDirection * speed;
            rb.linearDamping = 0f;                 // 비행 중 저항 없음
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;   // [후속19/A4] 프레임 간 보간 — 트레일 끊김 완화

            var arrow = go.AddComponent<ArrowProjectile>();
            arrow._damage = damage;
            // [163차] trailColor 파라미터 활성화 — 티어 네온 팔레트 주입(투명 a<=0.01 입력은 기본 시안 유지).
            if (trailColor.a > 0.01f) arrow.TrailColor = trailColor;
            arrow.EnsureTrailRenderer();
            arrow.EnsureHeadGlow();   // [164차 B2] 티어 주입 후 헤드 네온 완성(TrailColor 폴백 정합)

            // [P20-4 진단] 스폰 회전 vs 조준 방향 정합 1회 실측 — "세워서 나감/방향 다름" 즉별
            float dot = Vector3.Dot(go.transform.up, launchDirection);
            Debug.Log($"[Arrow][P20-4] 스폰 정합 — up·dir={dot:F3}(±1이 정상), dir={launchDirection}");

            // Keep the primitive's capsule collider and rigidbody, but use only the white neon trail as a visual.
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = false;

            return arrow;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= _lifetime)
            {
                Destroy(gameObject);
            }

            // Shared scaled gravity; skip stuck arrows and any gravity-driven projectile.
            if (!_stuck && _rb != null && _rb.useGravity == false)
            {
                _rb.linearVelocity += Physics.gravity * GravityScale * Time.deltaTime;
            }

            // [P22-3] 박힌 직후 미세 진동 — 0.3s 감쇠 흔들림(임팩트 체감), 이후 고정
            if (_wobbleTime >= 0f)
            {
                _wobbleTime += Time.deltaTime;
                if (_wobbleTime < 0.3f)
                {
                    float decay = 1f - _wobbleTime / 0.3f;
                    float wob = Mathf.Sin(_wobbleTime * 40f) * 2.5f * decay;
                    transform.rotation = _stuckRotation * Quaternion.Euler(wob, 0f, 0f);
                }
                else _wobbleTime = -1f;
            }

            // 회전을 속도 방향으로 정렬 (박힌 화살은 유지).
            // The cylinder's local +Y shaft axis is aligned to velocity, matching its launch orientation.
            if (!_stuck && _rb != null && _rb.linearVelocity.magnitude > 0.1f)
            {
                // [무번호 37-G1] 속도 비례 트레일 — FXMotion.Afterglow(빠를수록 길고 선명). 네온 완성형 단일 램프(티어 무관) 정합.
                if (_trail != null)
                {
                    float glow = FXMotion.Afterglow(Mathf.Clamp01(_rb.linearVelocity.magnitude / 24f));
                    _trail.time = Mathf.Lerp(TrailTimeMin, TrailTimeMax, glow);
                    var sc = _trail.startColor;
                    _trail.startColor = new Color(sc.r, sc.g, sc.b, Mathf.Lerp(TrailGlowAlphaMin, TrailGlowAlphaMax, glow));
                }
                transform.rotation = Quaternion.LookRotation(_rb.linearVelocity.normalized) * Quaternion.Euler(90f, 0f, 0f);
            }
        }

        /// <summary>[P22-3] 지면 먼지 퍼프 — shadow_glow 소프트 텍스처 파티클 6개, 0.5s 감쇠(과장 없음).</summary>
        private void SpawnGroundPuff()
        {
            var soft = Resources.Load<Texture2D>("UI/shadow_glow");
            var go = new GameObject("ArrowGroundPuff");
            go.transform.position = new Vector3(transform.position.x, 0.05f, transform.position.z);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = 0.45f;
            main.startSpeed = 1.6f;
            main.startSize = 0.5f;
            main.startColor = new Color(0.55f, 0.48f, 0.38f, 0.8f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.12f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            var tex = soft != null ? soft : Texture2D.whiteTexture;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.mainTexture = tex;
            mat.color = new Color(0.6f, 0.52f, 0.4f, 0.7f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.material = mat;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;

            }
            var col2 = ps.colorOverLifetime;
            col2.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            col2.color = grad;
            Object.Destroy(go, 1.2f);
        }

        /// <summary>[P25-C3] 박힘 시 트레일 제거 헬퍼.</summary>
        private void DisableTrail()
        {
            if (_trail != null) _trail.enabled = false;
        }

        /// <summary>[P25-C2] 발사 머즐 퍼프 — 활 위치에서 짧고 작게(0.25s, 6입자).</summary>
        public static void SpawnMuzzlePuff(Vector3 pos)
        {
            var soft = Resources.Load<Texture2D>("UI/shadow_glow");
            var go = new GameObject("BowMuzzlePuff");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = 0.22f;
            main.startSpeed = 0.6f;
            main.startSize = 0.18f;
            main.startColor = new Color(0.85f, 0.8f, 0.7f, 0.85f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.06f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            var tex = soft != null ? soft : Texture2D.whiteTexture;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.mainTexture = tex;
            mat.color = new Color(0.9f, 0.85f, 0.75f, 0.8f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.material = mat;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
            var col2 = ps.colorOverLifetime;
            col2.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            col2.color = grad;
            Object.Destroy(go, 0.6f);
        }

        /// <summary>[P25-C4] 명중 별 섬광 — StarFlare 텍스처 Quad 빌보드, 0.15s 스케일업+페이드 후 소멸.</summary>
        public static void SpawnStarFlare(Vector3 pos)
        {
            var tex = Resources.Load<Texture2D>("UI/StarFlare");
            if (tex == null) return;
            try
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "ArrowStarFlare";
                go.transform.position = pos + new Vector3(0f, 0.7f, 0f);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 탑다운 카메라 기준 수평 빌보드
                go.transform.localScale = Vector3.one * 0.35f;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    // [무번호 16-A4 수리] 별섬광 실카메라 판독(cfx_08/09) — "검은 사각형+흰 별" 발각.
                    //   URP/Lit 불투명 머티리얼은 텍스처의 투명 배경을 검은 사각형으로 렌더(알파 블렌딩 부재).
                    //   프로젝트 표준 투명 스프라이트 셰이더 Sprites/Default(PoisonVFX·ArrowProjectile 트레일 선례).
                    var flareMat = new Material(Shader.Find("Sprites/Default"));
                    flareMat.mainTexture = tex;
                    flareMat.color = new Color(1f, 1f, 0.95f, 1f);
                    mr.material = flareMat;
                }
                go.AddComponent<StarFlareAnim>();
            }
            catch (System.Exception e)
            {
                Debug.Log("[Arrow][P25-C4] 별 섬광 생성 실패: " + e.ToString());
            }
        }

        /// <summary>별 섬광 애니 — 0.15s 스케일업(0.35→1.0) + 0.2s 알파 페이드 후 소멸.</summary>
        private class StarFlareAnim : MonoBehaviour
        {
            private float _t = 0f;
            private Material _mat;
            private void Awake()
            {
                var mr = GetComponent<MeshRenderer>();
                if (mr != null) _mat = mr.material;
            }
            private void Update()
            {
                _t += Time.deltaTime;
                float grow = Mathf.Clamp01(_t / 0.15f);          // 0.15s 스케일업
                transform.localScale = Vector3.one * (0.35f + 0.65f * grow);
                float fadeStart = 0.15f;
                if (_t > fadeStart && _mat != null)
                {
                    float f = Mathf.Clamp01((_t - fadeStart) / 0.2f);  // 0.2s 페이드
                    _mat.color = new Color(1f, 1f, 0.95f, 1f - f);
                }
                if (_t > 0.4f) { Object.Destroy(gameObject); }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            // 적 감지 — 몬스터/적 병사 + 영주. [TEST21-FOLLOWUP] Guard/DraculaLord 추가.
            // [2026-09-16 69차 후속10] RecruitedSoldier 제외 — 화살이 내 소속 병사를 관통(아군 오인 피해 차단).
            //   관통 처리: 내 병사 히트는 어느 분기에도 걸리지 않아 화살이 계속 비행한다.
            GameObject hitGO = other != null ? other.gameObject : null;
            bool isTarget = hitGO != null
                && (hitGO.CompareTag("Enemy") || hitGO.CompareTag("Monster")
                    || hitGO.CompareTag("Guard")
                    || hitGO.CompareTag("DraculaLord"));
            bool isOwnSoldier = hitGO != null && hitGO.CompareTag("RecruitedSoldier");   // 아군 — 아무 처리 없음(관통)
            if (isTarget)
            {
                // [2026-09-26 젤다 화살예시 방패 막기] 방패를 착용한 적 병사(생존·미포섭)는
                // 화살을 막아낸다 — 무피해 + 막기 VFX(별섬광/확장 링/노랑 스파크) + 화살 소멸.
                // 아군(IsRecruited)은 대상이 아니므로 여기서 제외(기존 관통 유지).
                GuardPlaceholder guardHit = hitGO != null ? hitGO.GetComponentInParent<GuardPlaceholder>() : null;
                if (guardHit != null && guardHit.IsAlive && !guardHit.IsRecruited && guardHit.ShieldItem != null)
                {
                    Vector3 blockPoint = other != null ? other.ClosestPoint(transform.position) : transform.position;
                    ArrowShieldBlockFX.Play(blockPoint);
                    DisableTrail();
                    Destroy(gameObject);
                    return;
                }

                var damageable = other.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    Vector3 hitDir = (other.transform.position - transform.position).normalized;
                    damageable.TakeDamage(_damage, hitDir, "Arrow");
                }

                // [C 고품질] 마법 화살 — 적 1기 관통. 이미 관통한 대상 재데미지/재소멸 방지.
                bool piercedThis = false;
                int thisId = hitGO != null ? hitGO.GetInstanceID() : -1;
                if (_arrowData != null && _arrowData.canPierce && _pierceRemaining > 0
                    && hitGO != null && !hitGO.CompareTag("DraculaLord"))
                {
                    if (_piercedId != thisId)
                    {
                        _piercedId = thisId;
                        _pierceRemaining--;
                        piercedThis = true;
                    }
                }


                // [70차 후속19/C2·C3] 명중 피드백 — 활 히트스톱+흔들림(파워 풀=PlayCrit 강화) + 데미지 숫자(골드)
                if (_power >= 0.95f) CombatCameraEffects.PlayCrit();
                else CombatCameraEffects.PlayHit(ProjectName.Core.WeaponType.Bow);
                // [요구] 노란 파티클 제거 — 이미 피격 이펙트가 있으므로 명중 스파크/크리틱 버스트는 뽑지 않는다.
                //   유지: 데미지 숫자(골드)·카메라 히트피드백(PlayHit/PlayCrit: 히트스톱·흔들림)·임팩트 사운드/styles 및 trail off.
                //   (CombatVFXController 파일은 다른 무기 슬래시가 공유하므로 여기서 수정 금지 — 본 파일에서만 호출 제거)
                Vector3 hitPoint = other != null ? other.ClosestPoint(transform.position) : transform.position;
                CombatVFXController.ShowDamageNumber(other.transform.position + Vector3.up * 1.0f,
                    Mathf.RoundToInt(_damage), new Color(1f, 0.85f, 0.4f));

                // [P25-C4 안1] 적 명중 = 별 섬광 + 화살 소멸(예시 소멸형 절충).
                //   기존 6초 타겟 박힘은 소멸로 대체 — 섬광/데미지 숫자/히트스톱/임팩트음이 즉각 피드백.
                // [C 고품질] 마법 화살 관통 시에는 소멸하지 않고 비행 지속(트레일 잔상 강조).
                // [테스트45 P2] 타격 별섬광(이상한 파티클) 제거 — 피격 이펙트(데미지 숫자·히트스톱)만 남긴다.
                // SpawnStarFlare(hitPoint);
                if (piercedThis)
                {
                    // 관통 — 데미지 처리는 위에서 적용, 화살은 계속 비행(한 대상만, 신규 적 재데미지).
                    return;
                }
                DisableTrail();
                Destroy(gameObject);
            }
            else if (isOwnSoldier)
            {
                // 내 소속 병사 — 피해 없이 관통(지면/벽 충돌 분기에도 걸리지 않도록 명시적 no-op)
            }
            // 지면/벽 충돌
            else if (!other.CompareTag("Player") && !other.isTrigger)
            {
                _stuck = true;                                   // 회전 정렬 스킵·일관화
                _lifetime = Mathf.Min(_lifetime, _elapsed + 2f); // 2초 후 소멸
                if (_rb != null) _rb.linearVelocity = Vector3.zero;
                if (_collider != null) _collider.enabled = false; // 중복 충돌 방지
                DisableTrail();                                  // [P25-C3] 박힘 트레일 제거

                // [P22-3] 박힘 진동 시작 (지면 먼지 퍼프 SpawnGroundPuff는 테스트47에서 제거 — 검은 파티클 요구)
                _wobbleTime = 0f;
                _stuckRotation = transform.rotation;
                // SpawnGroundPuff();
            }
        }
    }
}
