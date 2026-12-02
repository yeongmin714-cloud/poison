using UnityEngine;
using UnityEngine.InputSystem;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// 폭탄 투척 시스템: 마우스 가운데 버튼(Mouse2)으로 충전 후 투척, 투척 궤도 미리보기
    /// 호 플루언트 고급화 — ①발사점 반투명(알파 0.25)→착지점 진함 흰색 그라디언트 ②폭 테이퍼 곡선(0.03→0.08)
    /// ③Tile 대시 텍스처 흐름(코드 생성 Texture2D — 절차 파티클 아님, 오프셋 스크롤로 착지 방향 흐름감).
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class BombThrower : MonoBehaviour
    {
        [Header("Bomb Settings")]
        // Bomb prefabs will be loaded from Resources/Bombs
        private GameObject[] _bombPrefabs;

        [Header("Throw Settings")]
        public float minThrowForce = 5f;
        public float maxThrowForce = 15f;
        public float chargeTime = 1f; // 최대 충전 시간
        public float aimHeight = 1f; // 발사 시작 높이 (플레이어 머리 정도)

        [Header("Trajectory Preview")]
        public int trajectoryResolution = 60;
        public float trajectoryTimeStep = 0.1f; // 각 점 사이의 시간 간격
        public Color trajectoryColor = Color.white;
        private LineRenderer _lr;
        private Camera _mainCamera;
        private float _chargeStartTime;
        private bool _isCharging;

        // ── [207차 P4-2] 호 플루언트 상수 — 전부 트림 후보(Unity 육안 확인 후 조정/삭제) ──
        private const float ArcWidthStart = 0.03f;    // 폭 테이퍼 시작(발사점)
        private const float ArcWidthEnd = 0.08f;      // 폭 테이퍼 끝(착지점 — 착지 방향으로 굵어짐)
        private const float DashScrollSpeed = 1.6f;   // 대시 흐름 속도(u/s) — 착지 방향
        private const int DashTexWidth = 32;          // 대시 텍스처 가로 해상도(U축 프로파일)
        private const int DashTexHeight = 4;          // 대시 텍스처 세로(라인 단면 — 균일 알파)
        private Texture2D _dashTex;                   // 코드 생성 대시 텍스처(Repeat 랩)
        private Material _dashMat;                    // 라인 전용 인스턴스 머티리얼(오프셋 스크롤)
        private float _dashOffset;                    // 누적 스크롤 오프셋(음수 누적 = 착지 방향 흐름)

        // ── [237차 P4c] 조준 VFX 고급화 — 절차 파티클 금지 계약 준수(LineRenderer/런타임 Material만, 에셋 파일 생성 금지) ──
        private const float GlowWidthMultiplier = 2.2f;          // 글로우 = 코어 폭의 ~2.2배(호 본체 흰색 유지 — 색 계약)
        private const float GlowAlpha = 0.22f;                   // 글로우 알파(낮음 — 코어 뒤 부드러운 후광)
        private const int LandingMarkerSegments = 32;            // 예상 착지점 마커 원형 루프 세그먼트
        private const float LandingMarkerRadius = 3f;            // 마커 반경(m) — Bomb.explosionRadius 기본값 3f 기반 상수(신규 필드는 코드 기본값 통용 — 씬 직렬화 영향 없음)
        private const float LandingMarkerPulseHz = 2.4f;         // 마커 사인 펄스 주파수(Hz)
        private const float LandingMarkerPulseAmplitude = 0.08f; // 마커 펄스 진폭(반지름 ±8%)
        private const float LandingMarkerWidth = 0.02f;          // 마커 라인 폭(m) — 착지 텔레그래프(빨간 원)보다 더 얇게(톤 구분)
        private const float LandingMarkerGroundY = 0.03f;        // 마커 y — 지면 근방(z-fight 회피, 착지 링 0.05 선례)
        // [237차 P4c] 마커 색 = 연한 빨강 — 193차 "폭발 범위=빨간색" 사용자 결정 준용(조준 프리뷰 전용 · 더 얇게 — 착지 텔레그래프와 톤 구분)
        private static readonly Color LandingMarkerColor = new Color(1f, 0.38f, 0.32f, 0.55f);
        private GameObject _glowGo;                   // 글로우 호스트(자기 자식 GameObject — 신규 자식 LineRenderer)
        private LineRenderer _glowLr;                 // 글로우 라인 — 코어와 동일 포인트 배열 공유(매 프레임 동기 갱신)
        private Material _glowMat;                    // 글로우 런타임 머티리얼(additive)
        private GameObject _markerGo;                 // 착지 마커 호스트(자기 자식 GameObject)
        private LineRenderer _markerLr;               // 마커 라인(원형 루프 — 32 세그먼트)
        private Material _markerMat;                  // 마커 런타임 머티리얼(additive)

        private void Awake()
        {
            _lr = GetComponent<LineRenderer>();
            _lr.enabled = false;
            // LineRenderer 설정 (한 번만)
            // [207차 P4-2] 폭 테이퍼 곡선 — 발사점 0.03 → 착지점 0.08(착지 방향으로 굵어지며 임팩트 유도)
            _lr.widthCurve = AnimationCurve.Linear(0f, ArcWidthStart, 1f, ArcWidthEnd);
            _lr.widthMultiplier = 1f;
            // [207차 P4-2] 대시 텍스처 타일링 — 월드 길이 기준 반복(1 u당 1 타일)
            _lr.textureMode = LineTextureMode.Tile;
            AttachDashMaterial();   // [207차 P4-2] 대시 머티리얼 부착(런타임 전용 — EditMode 가드 내부)
            _mainCamera = Camera.main;
            // Load bomb prefabs from Resources/Bombs
            _bombPrefabs = Resources.LoadAll<GameObject>("Bombs");
            if (_bombPrefabs == null || _bombPrefabs.Length == 0)
            {
                Debug.LogWarning("No bomb prefabs found in Resources/Bombs. Make sure to create them via Tools/Create Bomb Prefabs.");
            }
        }

        private void Update()
        {
            HandleInput();
            UpdateTrajectoryPreview();
        }

        private void HandleInput()
        {
            if (Mouse.current == null) return;

            // 가운데 버튼(Mouse2)으로 충전 시작
            if (Mouse.current.middleButton.wasPressedThisFrame)
            {
                StartCharge();
            }
            // 충전 중 (이미 시작됨, 단순 대기)
            // 가운데 버튼 릴리스 -> 투척
            if (Mouse.current.middleButton.wasReleasedThisFrame && _isCharging)
            {
                ReleaseThrow();
            }
        }

        private void StartCharge()
        {
            _isCharging = true;
            _chargeStartTime = Time.time;
            _lr.enabled = true;
        }

        private void ReleaseThrow()
        {
            if (!_isCharging) return;

            float chargeDuration = Time.time - _chargeStartTime;
            chargeDuration = Mathf.Clamp01(chargeDuration / chargeTime);
            float throwForce = Mathf.Lerp(minThrowForce, maxThrowForce, chargeDuration);

            // 발사 방향 계산 (마우스 커서 기준)
            Vector3 aimDirection = GetAimDirection();
            if (aimDirection == Vector3.zero)
            {
                // 유효한 방향이 아니면 기본 전방으로
                aimDirection = transform.forward;
            }

            // 현재 폭탄 종류 선택 (추후 UI로 변경 가능, 지금은 첫 번째 폭탄 사용)
            BombType currentType = BombType.Explosive; // 임시
            GameObject bombPrefab = GetBombPrefab(currentType);
            if (bombPrefab == null)
            {
                Debug.LogError("Bomb prefab not assigned for type: " + currentType);
                _isCharging = false;
                _lr.enabled = false;
                return;
            }

            // 폭탄 인스턴스화
            Vector3 spawnPos = transform.position + Vector3.up * aimHeight;
            GameObject bombObj = Instantiate(bombPrefab, spawnPos, Quaternion.identity);
            // 초기 속도 적용
            Rigidbody rb = bombObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = aimDirection * throwForce;
                // 약간의 위쪽으로 초기 속도 추가 (구르기 방지)
                rb.linearVelocity += Vector3.up * 2f;
            }
            else
            {
                Debug.LogWarning("Bomb prefab missing Rigidbody");
            }

            // 충전 상태 초기화
            _isCharging = false;
            _lr.enabled = false;
        }

        private Vector3 GetAimDirection()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null)
                    return Vector3.zero;
            }

            // 마우스 커서의 월드 위치를 지면 평면(y=0)에서 찾음
            Ray ray = _mainCamera.ScreenPointToRay(Input.mousePosition);
            Plane groundPlane = new Plane(Vector3.up, 0f); // y=0 평면
            float distance;
            if (groundPlane.Raycast(ray, out distance))
            {
                Vector3 worldPoint = ray.GetPoint(distance);
                Vector3 direction = worldPoint - transform.position;
                direction.y = 0f; // 수평 성분만 사용
                if (direction.sqrMagnitude > 0.0001f)
                {
                    return direction.normalized;
                }
            }
            return Vector3.zero;
        }

        private void UpdateTrajectoryPreview()
        {
            if (!_isCharging)
            {
                _lr.enabled = false;
                // [237차 P4c] 표시 게이트 동기 — 비활성 시 글로우/마커도 함께 숨김(IsAiming 게이트 유지)
                if (_glowLr != null) _glowLr.enabled = false;
                if (_markerLr != null) _markerLr.enabled = false;
                return;
            }

            // [237차 P4c] 글로우/마커 지연 생성 — 런타임 전용 가드 내부(EditMode 계약테스트 무영향)
            EnsureGlowAndMarker();

            // 충전 비율에 따른 힘 계산
            float chargeDuration = Time.time - _chargeStartTime;
            chargeDuration = Mathf.Clamp01(chargeDuration / chargeTime);
            float throwForce = Mathf.Lerp(minThrowForce, maxThrowForce, chargeDuration);

            // 발사 방향
            Vector3 launchDir = GetAimDirection();
            if (launchDir == Vector3.zero)
            {
                launchDir = transform.forward;
                launchDir.y = 0f;
            }

            Vector3 launchPos = transform.position + Vector3.up * aimHeight;
            Vector3 launchVelocity = launchDir * throwForce + Vector3.up * 2f; // 약간의 위쪽 속도

            // 궤도 점 계산
            _lr.positionCount = trajectoryResolution;
            // [237차 P4c] 착지점 추적 — 시뮬레이션상 지면(y<0) 진입 지점을 예상 착지점으로 마커 중심에 사용
            Vector3 landingPoint = launchPos;
            bool landingFound = false;
            for (int i = 0; i < trajectoryResolution; i++)
            {
                float t = i * trajectoryTimeStep;
                Vector3 pos = CalculateTrajectoryPoint(launchPos, launchVelocity, t);
                _lr.SetPosition(i, pos);
                // 점이 지면 아래로 떨어지면 중단
                if (pos.y < 0f)
                {
                    _lr.positionCount = i + 1;
                    landingPoint = new Vector3(pos.x, 0f, pos.z);
                    landingFound = true;
                    break;
                }
            }

            // 호 그라디언트 — 발사점 알파 0.25(유백 존재감)→착지점 알파 1(진함). 매 프레임 갱신 유지.
            _lr.startColor = new Color(trajectoryColor.r, trajectoryColor.g, trajectoryColor.b, 0.25f);
            _lr.endColor = trajectoryColor;

            // [237차 P4c] 글로우 동기 갱신 — 코어와 동일 포인트 배열 공유(기존 갱신 경로에 추가 — 매 프레임 동기),
            //   코어(흰색·기존 그라디언트/대시/스크롤 유지) 뒤에 부드러운 후광 2겹 구성.
            if (_glowLr != null)
            {
                _glowLr.enabled = true;
                _glowLr.positionCount = _lr.positionCount;
                for (int i = 0; i < _lr.positionCount; i++)
                    _glowLr.SetPosition(i, _lr.GetPosition(i));
                _glowLr.startColor = new Color(trajectoryColor.r, trajectoryColor.g, trajectoryColor.b, GlowAlpha);
                _glowLr.endColor = new Color(trajectoryColor.r, trajectoryColor.g, trajectoryColor.b,
                    Mathf.Min(1f, GlowAlpha * 1.5f));
            }

            // [237차 P4c] 예상 착지점 마커 — 궤적 시뮬레이션 결과 착지점에 얇은 원형 LineRenderer 루프
            //   + 사인 펄스(스케일/알파 — useWorldSpace 라인은 트랜스폼 스케일 무시하므로 반지름+알파 동조, 착지 링 선례).
            if (_markerLr != null)
            {
                if (landingFound)
                {
                    float pulse = 1f + LandingMarkerPulseAmplitude *
                        Mathf.Sin(Time.unscaledTime * LandingMarkerPulseHz * 2f * Mathf.PI);
                    float markerRadius = LandingMarkerRadius * pulse;
                    _markerLr.enabled = true;
                    for (int i = 0; i < LandingMarkerSegments; i++)
                    {
                        float ang = (i / (float)LandingMarkerSegments) * Mathf.PI * 2f;
                        _markerLr.SetPosition(i, new Vector3(
                            landingPoint.x + Mathf.Cos(ang) * markerRadius,
                            LandingMarkerGroundY,
                            landingPoint.z + Mathf.Sin(ang) * markerRadius));
                    }
                    if (_markerMat != null)
                        _markerMat.color = new Color(LandingMarkerColor.r, LandingMarkerColor.g, LandingMarkerColor.b,
                            Mathf.Clamp01(LandingMarkerColor.a * pulse));
                    _markerLr.startColor = LandingMarkerColor;
                    _markerLr.endColor = LandingMarkerColor;
                }
                else
                {
                    _markerLr.enabled = false;   // 상한 내 착지 미도달 — 마커 숨김
                }
            }

            // [207차 P4-2] 대시 흐름 — 텍스처 오프셋 스크롤. 오프셋 감소 = 특징점이 U+로 이동 = 발사→착지 흐름.
            if (_dashMat != null)
            {
                _dashOffset -= DashScrollSpeed * Time.deltaTime;
                _dashOffset = Mathf.Repeat(_dashOffset, 1f);   // 정밀도 위생 — 무한 누적 방지(연속 랩)
                _dashMat.mainTextureOffset = new Vector2(_dashOffset, 0f);
            }
        }

        private void OnDestroy()
        {
            // [207차 P4-2] 런타임 자원 해제(누출 금지 — TelegraphArcIndicator.OnDestroy 선례)
            if (_dashMat != null) Destroy(_dashMat);
            if (_dashTex != null) Destroy(_dashTex);
            // [237차 P4c] 글로우/마커 런타임 머티리얼 해제 — 동일 누출 0 계약(호스트 GO는 자식으로 동행 소멸, 머티리얼만 별도 Destroy)
            if (_glowMat != null) Destroy(_glowMat);
            if (_markerMat != null) Destroy(_markerMat);
        }

        /// <summary>[237차 P4c] 글로우+착지 마커 지연 생성 — 런타임 전용(Application.isPlaying 가드: AttachDashMaterial
        /// EditMode 무영향 선례). 글로우 = 신규 자식 GameObject+LineRenderer(코어 폭의 ~2.2배·낮은 알파·additive —
        /// 런타임 new Material만, 에셋 파일 생성 금지). 마커 = 원형 루프 LineRenderer(32 세그먼트·연한 빨강·얇은 폭).
        /// LineRenderer/런타임 Material만 사용 — 절차 파티클 금지 계약(BombVfxTests) 비충돌.</summary>
        private void EnsureGlowAndMarker()
        {
            if (!Application.isPlaying) return;   // EditMode 계약테스트 무영향 가드
            if (_lr == null) return;

            if (_glowGo == null)
            {
                _glowGo = new GameObject("BombAimGlow");
                _glowGo.transform.SetParent(transform, false);
                _glowLr = _glowGo.AddComponent<LineRenderer>();
                _glowLr.useWorldSpace = true;
                _glowLr.loop = false;
                // 코어 폭의 ~2.2배 — 테이퍼 곡선은 코어 승계, 배수만 확대(코어 0.03→0.08 대비 후광 느낌)
                _glowLr.widthCurve = _lr.widthCurve;
                _glowLr.widthMultiplier = ArcWidthEnd * GlowWidthMultiplier;
                _glowLr.textureMode = LineTextureMode.Tile;
                _glowLr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _glowLr.receiveShadows = false;
                _glowLr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                _glowLr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                _glowMat = CreateAdditiveGlowMaterial("BombArcGlowMat[237차 P4c]");
                if (_glowMat != null) _glowLr.material = _glowMat;
                _glowLr.enabled = false;
            }

            if (_markerGo == null)
            {
                _markerGo = new GameObject("BombAimLandingMarker");
                _markerGo.transform.SetParent(transform, false);
                _markerLr = _markerGo.AddComponent<LineRenderer>();
                _markerLr.useWorldSpace = true;
                _markerLr.loop = true;   // 원형 루프
                _markerLr.positionCount = LandingMarkerSegments;
                _markerLr.startWidth = LandingMarkerWidth;
                _markerLr.endWidth = LandingMarkerWidth;
                _markerLr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _markerLr.receiveShadows = false;
                _markerLr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                _markerLr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                _markerMat = CreateAdditiveGlowMaterial("BombLandingMarkerMat[237차 P4c]");
                if (_markerMat != null)
                {
                    _markerMat.color = LandingMarkerColor;
                    _markerLr.material = _markerMat;
                }
                _markerLr.startColor = LandingMarkerColor;   // 머티리얼 부재 시에도 정점색으로 색 계약 유지
                _markerLr.endColor = LandingMarkerColor;
                _markerLr.enabled = false;
            }
        }

        /// <summary>[237차 P4c] additive 런타임 머티리얼 — 셰이더 2단 폴백(URP Particles/Unlit → Sprites/Default,
        /// AttachDashMaterial 폴백 선례 축약). SrcAlpha/One 블렌드 직접 설정(URP 프로퍼티 존재 시만), 에셋 파일 생성 금지 —
        /// new Material 런타임 인스턴스만. 셰이더 부재 시 null 가드(기본 머티리얼 렌더 — CreateUnlitTransparentMaterial 선례).</summary>
        private Material CreateAdditiveGlowMaterial(string matName)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;   // 셰이더 부재 가드 — null 머티리얼 허용

            var mat = new Material(shader);
            mat.name = matName;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 2f);   // URP 파티클 서피스 2 = Additive
            if (mat.HasProperty("_SrcBlend"))
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        /// <summary>[207차 P4-2] 대시 머티리얼 부착 — 런타임 전용(Application.isPlaying 가드: EditMode 계약테스트
        /// 무영향). 셰이더 3단 폴백: ①URP Particles/Unlit(정점색 그라디언트+UV ST 양지원) ②URP Unlit(-ST 지원,
        /// 그라디언트 미지원 폴백) ③Sprites/Default(그라디언트 지원, ST 미지원 폴백). Play에서 사용 셰이더 로그.</summary>
        private void AttachDashMaterial()
        {
            if (!Application.isPlaying) return;   // EditMode 계약테스트 무영향 가드
            if (_lr == null) return;
            if (_dashTex == null) _dashTex = BuildDashTexture();
            if (_dashMat == null)
            {
                string[] candidates = { "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", "Sprites/Default" };
                Shader chosen = null;
                foreach (var name in candidates)
                {
                    var s = Shader.Find(name);
                    if (s != null) { chosen = s; break; }
                }
                _dashMat = new Material(chosen != null ? chosen : Shader.Find("Sprites/Default"));
                _dashMat.name = "BombArcDashMat[207차 P4-2]";
                _dashMat.mainTexture = _dashTex;
                Debug.Log($"[BombThrower][207차 P4-2] 대시 머티리얼 셰이더={_dashMat.shader.name} (그라디언트+흐름 Play 체감 후 트림)");
            }
            _lr.material = _dashMat;
        }

        /// <summary>대시 텍스처 코드 생성 — 32×4, U축 18px 대시/14px 간격, trajectoryColor 기반 RGB.
        /// ParticleSystem 아닌 텍스처 — 절차 파티클 금지 계약(BombVfxTests) 비충돌.</summary>
        private Texture2D BuildDashTexture()
        {
            var tex = new Texture2D(DashTexWidth, DashTexHeight, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            var px = new Color32[DashTexWidth * DashTexHeight];
            byte r = (byte)(trajectoryColor.r * 255f), g = (byte)(trajectoryColor.g * 255f), b = (byte)(trajectoryColor.b * 255f);
            for (int x = 0; x < DashTexWidth; x++)
            {
                byte a = x < 18 ? (byte)255 : (byte)0;   // 0~17 대시 / 18~31 간격
                for (int y = 0; y < DashTexHeight; y++)
                    px[y * DashTexWidth + x] = new Color32(r, g, b, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private Vector3 CalculateTrajectoryPoint(Vector3 start, Vector3 velocity, float time)
        {
            // 등속도 운동 + 중력
            Vector3 pos = start + velocity * time;
            pos.y += Physics.gravity.y * time * time * 0.5f;
            return pos;
        }

        private GameObject GetBombPrefab(BombType type)
        {
            int index = (int)type;
            if (_bombPrefabs != null && index >= 0 && index < _bombPrefabs.Length)
                return _bombPrefabs[index];
            return null;
        }
    }
}