using UnityEngine;
using UnityEngine.Rendering;   // [252차 P-A] RenderPipelineManager — URP 렌더 직전 폴백 콜백

namespace ProjectName.Systems
{
    /// <summary>
    /// [252차 P-A] 카메라 리셋 위상 포렌식 프로브 — 판독 전용(로직 무변경, 게임 상태 갱신 0).
    ///
    /// 배경(252차 [CameraWriterAudit] 확정 실측): PlayerMovement.LateUpdate의 카메라 대입(추적값) 직후
    /// 다음 프레임 LateUpdate 진입 시 카메라 position만 (0,0,0)/씬 생성 포즈로 리셋, rotation은 생존.
    /// → 대입 후(렌더 위상~다음 Update 구간) 외부 기록자가 position만 덮어쓴다. 유일한 PM 외
    /// 위치 기록자 후보 = CombatCameraEffects.LateUpdate(실행순서 1000, localPosition additive).
    ///
    /// 본 프로브: [CameraWriterAudit]가 리셋을 감사한 순간 PlayerMovement가 카메라 GO에 본 컴포넌트를
    /// 동적 부착한다(AddComponent 1회 — 신규 GO 생성/DontDestroyOnLoad 일절 없음. 씬 전환 시 카메라 GO와
    /// 함께 소멸하는 정상 수명). 부착 후 5초간 각 실행 위상에서 카메라 pos(월드)/localPosition/parent/
    /// parentPos/로컬→월드 재구성값(t2w)을 기록해 ①리셋 발생 위상 ②좌표계 이중 기록(로컬/월드 불일치)을 판별한다.
    ///
    /// 위상 커버:
    ///  ① Update()                         — 프레임 전반(Update 군 이후 상태)
    ///  ② LateUpdate()                     — 기본 실행순서 0(PlayerMovement와 동일 그룹, CombatCameraEffects=1000보다 선행)
    ///  ③ Camera.onPreCull                 — 렌더 직전(빌트인 파이프라인 콜백 — URP에선 무음일 수 있음)
    ///  ④ RenderPipelineManager.beginCameraRendering — 렌더 직전(URP 폴백 — Unity 6 URP에서 ③ 대역 담당)
    ///     ③/④ 공유 가드로 프레임당 최초 1회만 기록(동일 '렌더 직전' 위상 중복 방지).
    ///
    /// 스로틀: pos/parent 변화 감지 → 즉시 기록([Δ변화] = 리셋 포착 라인). 무변화 → 0.25초 심박 하트비트.
    /// 5초 경과 시 요약 1행(위상별 기록 수 + 최종 스냅샷) 출력 후 콜백 해지 → 자기 파괴(컴포넌트만).
    /// </summary>
    public sealed class CameraPhaseProbe252 : MonoBehaviour
    {
        private const string Tag = "[252차][CamPhase]";
        private const float DurationSeconds = 5f;       // 관측 창(감사 스로틀 0.5초 × 10주기 상당)
        private const float HeartbeatInterval = 0.25f;  // 무변화 심박 간격
        private const float ChangeEpsilon = 0.01f;      // 변화 판정 임계(m)

        private static bool s_attachedOnce;   // 부착 1회 보장(정적 — 감사 재발화에도 재부착 금지)

        private Transform _target;
        private Camera _targetCamera;
        private float _expireTime;
        private bool _finished;
        private float _lastLogTime = float.NegativeInfinity;
        private Vector3 _lastLoggedPos;
        private string _lastLoggedParent = "";
        private int _lastRenderLogFrame = -1;   // 렌더 직전 위상 프레임당 1회 한정(③/④ 공유)
        private int _logCount;
        private readonly int[] _phaseCounts = new int[4];   // Update/LateUpdate/onPreCull/beginRender

        /// <summary>[252차 P-A] 감사 감지 시 호출 — 카메라 GO에 프로브 동적 부착(1회 한정, 컴포넌트 추가만).</summary>
        public static void Attach(Transform cameraTransform)
        {
            if (s_attachedOnce || cameraTransform == null) return;
            s_attachedOnce = true;
            CameraPhaseProbe252 probe = cameraTransform.gameObject.AddComponent<CameraPhaseProbe252>();
            probe._target = cameraTransform;
            probe._targetCamera = cameraTransform.GetComponent<Camera>();
            probe._expireTime = Time.time + DurationSeconds;
            Camera.onPreCull += probe.OnPreCullPhase;                               // 위상 ③
            RenderPipelineManager.beginCameraRendering += probe.OnBeginRenderPhase; // 위상 ④(URP 폴백)
            probe.LogSnapshot("부착(PlayerMovement.LateUpdate 후반)");              // 부착 시점 스냅샷 즉시 기록
        }

        private void Update()
        {
            if (CheckExpiry()) return;
            LogSnapshot("Update");   // 위상 ①
        }

        private void LateUpdate()
        {
            if (CheckExpiry()) return;
            LogSnapshot("LateUpdate");   // 위상 ②
        }

        private void OnPreCullPhase(Camera cam)
        {
            if (_finished || cam != _targetCamera || Time.frameCount == _lastRenderLogFrame) return;
            _lastRenderLogFrame = Time.frameCount;
            LogSnapshot("onPreCull");   // 위상 ③
        }

        private void OnBeginRenderPhase(ScriptableRenderContext context, Camera cam)
        {
            if (_finished || cam != _targetCamera || Time.frameCount == _lastRenderLogFrame) return;
            _lastRenderLogFrame = Time.frameCount;
            LogSnapshot("beginCameraRendering");   // 위상 ④
        }

        /// <returns>true = 종료 처리 완료(이후 위상 기록 생략)</returns>
        private bool CheckExpiry()
        {
            if (_finished) return true;
            if (Time.time < _expireTime) return false;
            LogSummary("5초 만료");
            Finish();
            return true;
        }

        private void LogSnapshot(string phase)
        {
            if (_finished) return;
            if (_target == null)
            {
                Debug.LogWarning($"{Tag} 대상 카메라 상실(파괴/씬 전환) — 프로브 조기 종료");
                Finish();
                return;
            }

            Transform parent = _target.parent;
            Vector3 pos = _target.position;
            Vector3 localPos = _target.localPosition;
            string parentName = parent != null ? parent.name : "<루트>";
            string parentPosStr = parent != null
                ? $"({parent.position.x:F2},{parent.position.y:F2},{parent.position.z:F2})"
                : "-";
            Vector3 t2w = parent != null ? parent.TransformPoint(localPos) : localPos;

            bool changed = (pos - _lastLoggedPos).sqrMagnitude > ChangeEpsilon * ChangeEpsilon
                || parentName != _lastLoggedParent;
            bool heartbeat = Time.time - _lastLogTime >= HeartbeatInterval;
            if (!changed && !heartbeat) return;   // 스로틀 — 무변화 프레임은 심박 주기에만 기록

            _lastLoggedPos = pos;
            _lastLoggedParent = parentName;
            _lastLogTime = Time.time;
            _logCount++;
            switch (phase)
            {
                case "Update": _phaseCounts[0]++; break;
                case "LateUpdate": _phaseCounts[1]++; break;
                case "onPreCull": _phaseCounts[2]++; break;
                case "beginCameraRendering": _phaseCounts[3]++; break;
                // "부착(...)" 라벨은 위상 카운트 제외(부착 시점 특수 스냅샷)
            }

            Debug.Log($"{Tag} F={Time.frameCount} t={Time.time:F2} [{(changed ? "Δ변화" : "심박")}:{phase}] " +
                $"pos=({pos.x:F2},{pos.y:F2},{pos.z:F2}) localPos=({localPos.x:F2},{localPos.y:F2},{localPos.z:F2}) " +
                $"parent={parentName} parentPos={parentPosStr} t2w=({t2w.x:F2},{t2w.y:F2},{t2w.z:F2})");
        }

        private void LogSummary(string reason)
        {
            Vector3 pos = _target != null ? _target.position : Vector3.zero;
            Vector3 localPos = _target != null ? _target.localPosition : Vector3.zero;
            Transform parent = _target != null ? _target.parent : null;
            Debug.Log($"{Tag} 종료 요약({reason}) — 기록 {_logCount}행 " +
                $"(Update={_phaseCounts[0]} LateUpdate={_phaseCounts[1]} onPreCull={_phaseCounts[2]} beginRender={_phaseCounts[3]}) " +
                $"최종 pos=({pos.x:F2},{pos.y:F2},{pos.z:F2}) localPos=({localPos.x:F2},{localPos.y:F2},{localPos.z:F2}) " +
                $"parent={(parent != null ? parent.name : "<루트>")}");
        }

        private void Finish()
        {
            _finished = true;
            Camera.onPreCull -= OnPreCullPhase;
            RenderPipelineManager.beginCameraRendering -= OnBeginRenderPhase;
            Destroy(this);   // 컴포넌트만 제거 — 카메라 GO는 일절 건드리지 않는다
        }

        private void OnDestroy()
        {
            // 파괴 경로 이중 방어 — 콜백 해지 누수 방지(Finish와 중복 호출되어도 -=는 멱등)
            Camera.onPreCull -= OnPreCullPhase;
            RenderPipelineManager.beginCameraRendering -= OnBeginRenderPhase;
        }
    }
}
