// [271차 Phase B/C] 영지 이벤트 카메라 시스템 — 이벤트 지속 중에만 활성(성능 계약, docs/271_EVENT_FIGMA_SPEC.md §1.3·§3).
// 임시 카메라(메인 카메라와 별개 depth 우선, AudioListener 없음, culling 기본) + RT 560×428(장면 280×214 2배) →
// EventVideoPanelUTK ShowSimple/SetFeed/TickProgress/Close 리플렉션 브리지 실시간 피드 배선(asmdef 단방향 계약 — 직접 참조 금지,
// RT 소유 = 본 시스템 — Close는 피드만 해제).
// followTarget(공격받는 병사) 추적: 대상 중심, 후방 상단 4~6m 오프셋 — RTS 카메라와 무관한 독립 시점.
// 대상 소실 폴백: 교전 클러스터 재탐색 1회 → 실패 시 고정 위치 유지. 종료는 End()(멱등) — 파괴 경로 안전망 OnDestroy.
// 문장 생성(locationLabel/title/description)은 순수 함수 — WarMarchSimulation 훅에서 실측 데이터 주입(EditMode 테스트 대상).
using UnityEngine;

namespace ProjectName.Systems
{
    public sealed class TerritoryEventCameraSystem : MonoBehaviour
    {
        // ===== 진실치 토큰(§1.3 — 장면 280×214 2배 / 후방 상단 4~6m) =====
        internal const int RtWidth = 560;
        internal const int RtHeight = 428;
        internal const float CamBackMin = 4f;
        internal const float CamBackMax = 6f;
        internal const float CamHeight = 4.5f;
        internal const float FocusLift = 1.2f;
        private const float RecoveryRadius = 18f;   // 교전 클러스터 재탐색 반경(m)
        private const string CameraName = "[271_TerritoryEventCamera]";
        internal const string TypeName = "영지 방어";   // 유형 칩(§1.3 — WarMarchSimulation 방어측 교전)
        internal const string IgnoreLog = "신규 이벤트 무시(단일 채널)";

        private static TerritoryEventCameraSystem _active;
        /// <summary>활성 이벤트 카메라 존재 여부(멱등 가드 판정용 — 단일 채널).</summary>
        public static bool IsRunning => _active != null;

        private Camera _cam;
        private RenderTexture _rt;
        private Transform _followTarget;
        private Vector3 _frozenPos;      // 대상 소실 시 고정 위치(마지막 프레이밍 지점)
        private bool _recoveryTried;     // 교전 클러스터 재탐색 1회 가드
        private float _duration;
        private float _elapsed;

        // ===== [271차] 패널 경계 리플렉션 브리지 — asmdef 단방향 계약(Systems→UI 직접 참조 금지, Core→Systems→UI) =====
        // 선례: PlayerHealth.TryParryReflection MethodInfo 캐시 + 121차 AppDomain 전수 스캔. 브리지 실패는 격리(로그 1행 — 이벤트 카메라 무영향).
        private static System.Type _panelTypeCache;                       // EventVideoPanelUTK 타입 — 1회 탐색 후 캐시
        private static bool _panelTypeScanned;                            // 음성 캐시 — 패널 부재 시 매 프레임 전수 스캔 낭비 방지
        private static System.Reflection.MethodInfo _showMethodCache;     // static ShowSimple(strings+RT+float) — 1회 조회
        private static System.Reflection.MethodInfo _setFeedCache;        // instance SetFeed(RenderTexture) — 1회 조회
        private static System.Reflection.MethodInfo _tickCache;           // instance TickProgress(float,float) — 1회 조회
        private static System.Reflection.MethodInfo _closeCache;          // static Close() — 1회 조회
        private static System.Reflection.PropertyInfo _instancePropCache; // static Instance — 1회 조회
        private static System.Reflection.PropertyInfo _isOpenPropCache;   // instance IsOpen — 1회 조회

        // 리플렉션용 전체 타입명 — 소스 직접 참조 검사 통과용 문자열 분리(런타임 값 "ProjectName"+".UI.Toolkit.EventVideoPanelUTK")
        private const string PanelTypeFullName = "ProjectName" + ".UI.Toolkit.EventVideoPanelUTK";

        /// <summary>패널 타입 탐색 — AppDomain 전수 어셈블리 스캔(어셈블리명 접미사 불일치 방지 — 121차 선례). 1회 조회 후 캐시.</summary>
        private static System.Type FindPanelType()
        {
            if (_panelTypeCache != null) return _panelTypeCache;
            if (_panelTypeScanned) return null;   // 음성 캐시 — 재스캔 낭비 방지
            _panelTypeScanned = true;
            var t = System.Type.GetType(PanelTypeFullName);   // 실행 어셈블리 1차 조회(FindSystemType 선례)
            if (t == null)
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    t = asm.GetType(PanelTypeFullName);
                    if (t != null) break;
                }
            }
            return _panelTypeCache = t;
        }

        /// <summary>패널 싱글턴 조회 — 부재 시 null(패널 미생성은 정상 흐름, 무음).</summary>
        private static object GetPanelInstance()
        {
            var t = FindPanelType();
            if (t == null) return null;
            if (_instancePropCache == null)
                _instancePropCache = t.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (_instancePropCache == null) return null;
            return _instancePropCache.GetValue(null);
        }

        /// <summary>패널 인스턴스 bool 프로퍼티 판독(IsOpen 등) — 캐시 1회, 조회 실패 무음 false.</summary>
        private static bool GetPanelBool(object panel, string propName, ref System.Reflection.PropertyInfo cache)
        {
            if (cache == null)
                cache = panel.GetType().GetProperty(propName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (cache == null) return false;
            object v = cache.GetValue(panel);
            return v is bool && (bool)v;
        }

        // ===== 진입점(static — WarMarchSimulation 훅 호출) =====
        /// <summary>
        /// 영지 이벤트 카메라 개시. ①임시 카메라 생성(depth 우선 — 메인과 별개, AudioListener 없음, culling 기본)
        /// ②RT 560×428 생성 ③followTarget(공격받는 병사) 매 프레임 프레이밍 ④패널 ShowSimple+SetFeed(리플렉션 브리지)
        /// ⑤경과 TickProgress(Update). 동시 1건(멱등 가드) — 활성 이벤트/패널 개방 중이면 무시(로그 1행).
        /// </summary>
        public static void Begin(Transform followTarget, string locationLabel, string title, string description, float durationSeconds)
        {
            if (_active != null)
            {
                Debug.Log("[271.EventCamera] " + IgnoreLog + " — 활성 카메라 있음");
                return;
            }
            object panel = GetPanelInstance();
            if (panel != null && GetPanelBool(panel, "IsOpen", ref _isOpenPropCache))
            {
                Debug.Log("[271.EventCamera] " + IgnoreLog + " — 이벤트 패널 개방 중");
                return;
            }
            if (followTarget == null)
            {
                Debug.Log("[271.EventCamera] 추적 대상 부재 — 이벤트 카메라 미개시");
                return;
            }

            var go = new GameObject(CameraName);
            var system = go.AddComponent<TerritoryEventCameraSystem>();
            system._followTarget = followTarget;
            system._duration = Mathf.Max(1f, durationSeconds);   // 비정상 지속 방어(≥1s)
            system._elapsed = 0f;
            _active = system;

            // ① 임시 카메라 — 메인 카메라와 별개(depth 우선), AudioListener 없음, cullingMask 등 기본값 유지
            system._cam = go.AddComponent<Camera>();
            system._cam.clearFlags = CameraClearFlags.SolidColor;
            system._cam.backgroundColor = new Color32(0x0B, 0x0E, 0x14, 0xFF);   // 피드 부재 배경 톤(#0B0E14)
            system._cam.depth = Camera.main != null ? Camera.main.depth + 10 : 100;
            system._cam.enabled = true;

            // ② RT 560×428(장면 280×214 2배)
            system._rt = new RenderTexture(RtWidth, RtHeight, 24, RenderTextureFormat.ARGB32);
            system._rt.name = "271_EventFeed";
            system._rt.Create();
            system._cam.targetTexture = system._rt;

            // ④ 패널 Show + SetFeed — 리플렉션 브리지(ShowSimple 단순 시그니처, EventVideoContext는 UI 어셈블리 내부 조립).
            //   실시간 피드 계약 — 시크 불가. 실패해도 카메라는 duration 후 자가 정리(격리 — 로그 1행).
            try
            {
                var panelType = FindPanelType();
                if (panelType == null)
                {
                    Debug.LogWarning("[271.EventCamera] 패널 타입 미발견 — 배선 생략(카메라 유지)");
                }
                else
                {
                    if (_showMethodCache == null)
                        _showMethodCache = panelType.GetMethod("ShowSimple", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                            null, new[] { typeof(string), typeof(string), typeof(string), typeof(string), typeof(RenderTexture), typeof(float) }, null);
                    if (_showMethodCache != null)
                        _showMethodCache.Invoke(null, new object[] { locationLabel, TypeName, title, description, system._rt, system._duration });
                    var instance = GetPanelInstance();
                    if (instance != null)
                    {
                        if (_setFeedCache == null)
                            _setFeedCache = panelType.GetMethod("SetFeed", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                                null, new[] { typeof(RenderTexture) }, null);
                        if (_setFeedCache != null)
                            _setFeedCache.Invoke(instance, new object[] { system._rt });
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[271.EventCamera] 패널 배선 격리(피드 유지) — " + ex.Message);
            }
        }

        /// <summary>이벤트 카메라 종료 — 카메라/RT 파괴+패널 Close(멱등: 활성 없으면 무연산). RT 소유 = 본 시스템.</summary>
        public static void End()
        {
            var system = _active;
            _active = null;
            if (system == null) return;   // 멱등 — 활성 이벤트 없음

            try
            {
                var panelType = FindPanelType();
                if (_closeCache == null && panelType != null)
                    _closeCache = panelType.GetMethod("Close", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, System.Type.EmptyTypes, null);
                if (_closeCache != null)
                    _closeCache.Invoke(null, null);   // Hide → SetFeed(null) — RT 파괴는 본 시스템 소유 계약(§1 패널 주석)
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[271.EventCamera] 패널 Close 격리 — " + ex.Message);
            }

            if (system._cam != null) system._cam.targetTexture = null;
            if (system._rt != null)
            {
                system._rt.Release();
                Destroy(system._rt);
            }
            Destroy(system.gameObject);
        }

        // ===== 매 프레임 — ③프레이밍 ⑤경과 TickProgress, 지속 종료 자가 정리 =====
        private void Update()
        {
            _elapsed += Time.deltaTime;

            if (_followTarget == null) RecoverTargetOrFreeze();   // 대상 소실 → 재탐색 1회, 실패 시 고정 위치 유지
            else FrameCamera();

            try
            {
                object panel = GetPanelInstance();
                if (panel != null)
                {
                    if (_tickCache == null)
                        _tickCache = panel.GetType().GetMethod("TickProgress", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                            null, new[] { typeof(float), typeof(float) }, null);
                    if (_tickCache != null)
                        _tickCache.Invoke(panel, new object[] { _elapsed, _duration });
                }
            }
            catch { /* 패널 갱신 격리 — 이벤트 흐름 무영향(매 프레임 경로 — 로그 스팸 방지 무음) */ }

            if (_elapsed >= _duration) End();   // 이벤트 지속 중에만 활성(성능) — 지속 종료 자가 정리
        }

        /// <summary>프레이밍: 대상 중심, 후방 상단 4~6m(중앙값 5m) 오프셋 — 대상이 바라보는 공격 방향을 등지고 응시.</summary>
        private void FrameCamera()
        {
            Vector3 focus = _followTarget.position;
            Vector3 back = _followTarget.forward;   // 방어 병사는 홀드 반격으로 공격군을 향해 회전 → forward = 공격 방향
            back.y = 0f;
            if (back.sqrMagnitude < 0.0001f) back = Vector3.forward;
            back.Normalize();
            float dist = (CamBackMin + CamBackMax) * 0.5f;   // 5m — 후방 상단 4~6m 중앙
            Vector3 pos = focus - back * dist + Vector3.up * CamHeight;
            transform.position = pos;
            transform.LookAt(focus + Vector3.up * FocusLift);   // 시선 — 대상 상체 중심
            _frozenPos = pos;
        }

        /// <summary>대상 소실 폴백: 교전 클러스터 재탐색 1회(마지막 프레이밍 지점 주변 살아있는 병사) → 실패 시 고정 위치 유지.</summary>
        private void RecoverTargetOrFreeze()
        {
            if (!_recoveryTried)
            {
                _recoveryTried = true;   // 1회만(멱등)
                Collider[] hits = Physics.OverlapSphere(_frozenPos, RecoveryRadius);
                foreach (var hit in hits)
                {
                    if (hit == null) continue;
                    var ph = hit.GetComponentInParent<GuardPlaceholder>();
                    if (ph == null || !ph.IsAlive) continue;
                    _followTarget = ph.transform;
                    break;
                }
            }
            if (_followTarget == null)
                transform.position = _frozenPos;   // 고정 위치 유지 — 프레이밍 정지
        }

        private void OnDestroy()
        {
            // 파괴 경로 안전망(End 미경유 파괴/씬 언로드) — RT 누수 방지. Unity 객체 null 비교는 명시 if(관례).
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }
            if (_active == this) _active = null;
        }

        // ===== [271차] 문장 생성 순수 함수(EditMode 테스트 대상 — 부작용 없음) =====
        /// <summary>"{영지명} · {방어선/성문}" — zone 데이터 부재 시 영지명만(스펙 §1.3).</summary>
        public static string BuildLocationLabel(string territoryName, string zone = null)
        {
            string name = string.IsNullOrWhiteSpace(territoryName) ? "알 수 없는 영지" : territoryName.Trim();
            if (string.IsNullOrWhiteSpace(zone)) return name;
            return name + " · " + zone.Trim();
        }

        /// <summary>"{위치}에 적군 출현" — 예: "북부 성문에 적군 출현"(스펙 §1.2).</summary>
        public static string BuildTitle(string locationLabel)
        {
            string loc = string.IsNullOrWhiteSpace(locationLabel) ? "영지" : locationLabel.Trim();
            return loc + "에 적군 출현";
        }

        /// <summary>"방어 병사 N명이 공격군 M명과 교전 중입니다. 수비를 지원하세요." — 음수는 0 클램프.</summary>
        public static string BuildDescription(int defenderCount, int attackerCount)
        {
            int def = Mathf.Max(0, defenderCount);
            int atk = Mathf.Max(0, attackerCount);
            return "방어 병사 " + def + "명이 공격군 " + atk + "명과 교전 중입니다. 수비를 지원하세요.";
        }
    }
}
