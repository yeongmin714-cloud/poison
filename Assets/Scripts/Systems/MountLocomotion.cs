using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [무번호 85-P5] 탑승 이동 — WASD → 말 이동(카메라 수평 기준), Shift = 질주,
    /// Speed 파라미터 애니 게이트(컨트롤러 전이 임계 0.1/3.0 정합), SurfaceY 계약 접지.
    /// 플레이어는 말에 부착 상태라 카메라 팔로우가 자동 추적(무수정 계약).
    /// </summary>
    public static class MountLocomotion
    {
        static bool _groundDiagPending = true;   // [215차 P-M1] 접지 진단 1회성 플래그 — Mount()에서 리셋

        /// <summary>[215차 P-M1] 접지 진단 리셋 — 탑승 진입(Mount)마다 호출, 다음 Tick 첫 진입에서 1행 비교 로그.</summary>
        public static void ResetGroundDiag() { _groundDiagPending = true; }

        public static void Tick(Transform horseRoot, Animator anim, float walkSpeed, float gallopSpeed)
        {
            if (horseRoot == null) return;

            // [215차 P-M1] 접지 진단 1행(탑승 첫 Tick 1회) — GetHeightAt(Plains, seed 42)은 씬 무관 순수 수식이라
            //   실제 씬 지면과 어긋나면 마운트 순간 Y 스냅 위험(계획 §P-M1 수리 3). 수식값 vs 레이캐스트 실측값을
            //   비교 로그로 남겨 Play에서 어긋남 확인 시 씬 게이트로 레이캐스트 우선 전환 근거로 쓴다.
            bool firstTick = _groundDiagPending;
            _groundDiagPending = false;
            if (firstTick)
            {
                float diagFormula;
                try
                {
                    diagFormula = TerrainGenerator.GetHeightAt(horseRoot.position.x, horseRoot.position.z, ProjectName.Core.Data.BiomeType.Plains, 42);
                }
                catch (System.Exception) { diagFormula = float.NaN; }
                float diagRay = float.NaN;
                if (Physics.Raycast(horseRoot.position + Vector3.up * 10f, Vector3.down, out var diagHit, 40f, ~0, QueryTriggerInteraction.Ignore))
                    diagRay = diagHit.point.y;
                Debug.Log($"[MountGround][215차] formula={diagFormula:F2} raycast={diagRay:F2} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            }

            Vector2 input = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
            bool moving = input.sqrMagnitude > 0.001f;
            float speed = 0f;
            bool cursorSteerResolved = false;

            // [MountCursorAim-확장] 커서 조향 무조건 경로 — 이동 유무 무관 커서 방향 Slerp.
            //   온발 커서 조준(PlayerMovement 조준 블록)과 동일 체감의 탑다운 스트레이프를 탑승 중
            //   항상 적용으로 확장: 이동 중엔 이동 자체는 카메라 기준 방향으로 계속 진행되고 몸만
            //   커서를 향해 돈다(탑다운 스트레이프 체감). 회전 대상은 말 루트뿐이라 탑승 플레이어는
            //   부착 자세(Mount localRotation identity 계약) 그대로 따라온다 — 로컬 회전 무손상.
            //   커서 경로 확정 실패(카메라 부재/마우스 부재/레이 미교차) 시에만 이동방향 Slerp 폴백으로
            //   회전 위임 — 커서 1순위, 이동방향 폴백 계약.
            if (PlayerMovement.FollowCamera != null)   // 렌더 팔로우 카메라 부재 → 커서 경로 미확정(폴백)
            {
                var cursorMouse = UnityEngine.InputSystem.Mouse.current;
                if (cursorMouse != null)   // 입력 장치 부재 → 커서 경로 미확정(폴백)
                {
                    var cursorRay = PlayerMovement.FollowCamera.ScreenPointToRay(cursorMouse.position.ReadValue());
                    var cursorPlane = new Plane(Vector3.up, new Vector3(0f, horseRoot.position.y, 0f));   // 말 현재 y 수평 평면
                    if (cursorPlane.Raycast(cursorRay, out float cursorEnter))
                    {
                        cursorSteerResolved = true;   // 커서 경로 확정 — 데드존 내 무회전도 폴백 아님
                        Vector3 cursorPoint = cursorRay.GetPoint(cursorEnter);
                        Vector3 cursorDir = cursorPoint - horseRoot.position;
                        cursorDir.y = 0f;
                        if (cursorDir.sqrMagnitude > 0.25f)   // 근거리 데드존 — 온발 조준과 동일 임계
                        {
                            var cursorRot = Quaternion.LookRotation(cursorDir.normalized, Vector3.up);
                            horseRoot.rotation = Quaternion.Slerp(horseRoot.rotation, cursorRot,
                                PlayerMovement.CursorTurnSpeedShared * Time.deltaTime);   // 온발 커서 계수 공유 별칭 재용
                        }
                    }
                }
            }

            if (moving)
            {
                Vector3 fwd = Vector3.forward, right = Vector3.right;
                var cam = Camera.main;
                if (cam != null)
                {
                    var cf = cam.transform.forward; cf.y = 0f;
                    var cr = cam.transform.right; cr.y = 0f;
                    if (cf.sqrMagnitude > 0.0001f) fwd = cf.normalized;
                    if (cr.sqrMagnitude > 0.0001f) right = cr.normalized;
                }
                Vector3 dir = (fwd * input.y + right * input.x);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    dir.Normalize();
                    bool gallop = Input.GetKey(KeyCode.LeftShift);
                    speed = gallop ? gallopSpeed : walkSpeed;
                    horseRoot.position += dir * (speed * Time.deltaTime);
                    if (!cursorSteerResolved)   // 폴백 — 커서 경로 미확정 시에만 이동방향 Slerp(커서 조향 1순위 유지)
                        horseRoot.rotation = Quaternion.Slerp(horseRoot.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
                }
            }

            // 접지 — 수식 계약(TerrainGenerator) 우선, 실패 시 레이캐스트 폴백(§5 평면 바닥 금지)
            float groundY;
            try
            {
                groundY = TerrainGenerator.GetHeightAt(horseRoot.position.x, horseRoot.position.z, ProjectName.Core.Data.BiomeType.Plains, 42) + 1f;
                if (float.IsNaN(groundY) || float.IsInfinity(groundY)) throw new System.Exception("수식 비유효");
            }
            catch (System.Exception)
            {
                groundY = horseRoot.position.y;
                if (Physics.Raycast(horseRoot.position + Vector3.up * 10f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                    groundY = hit.point.y;
            }
            var p = horseRoot.position;
            horseRoot.position = new Vector3(p.x, groundY, p.z);

            if (anim != null) anim.SetFloat("Speed", speed);
        }
    }
}
