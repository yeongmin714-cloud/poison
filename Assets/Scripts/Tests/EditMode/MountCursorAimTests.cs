using System.Reflection;
using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [MountCursorAim-확장] 탑승 중 커서 조향(무조건 실행) 계약테스트 — 소스핀 + 상수 결정론.
    /// 근원: 정지 전용 커서 조향 구현 후 이동 중에도 커서 따라 시선 전환 요청 — 커서 조향을
    /// 무조건 경로로 확장하고 이동방향 Slerp는 폴백으로 강등(커서 1순위, 이동방향 폴백).
    /// EditMode는 소스계약만 — 커서 회전 체감 판정은 Play 영역(컴파일/Play 실행은 본 테스트 범위 외).
    ///  ① 커서 조향 무조건 경로 — FollowCamera 레이 → 말 현재 y 수평 평면 → Slerp, 이동 게이트 밖 배치
    ///  ② 이동방향 Slerp는 폴백 — 커서 경로 미확정(카메라/마우스 부재·레이 미교차) 시에만
    ///  ③ 폴백 가드 — 카메라/마우스/레이 미교차 시 커서 경로 미확정 처리(온발과 동일 경로 유지)
    ///  ④ CursorTurnSpeed 재용 — 온발 프라이빗 상수와 공유 별칭이 동일 컴파일타임 값
    /// </summary>
    public class MountCursorAimTests
    {
        private const string LocoSrcPath = "Assets/Scripts/Systems/MountLocomotion.cs";
        private const string MovementSrcPath = "Assets/Scripts/Systems/PlayerMovement.cs";

        static string Read(string p) => System.IO.File.ReadAllText(p);

        // ── ① 커서 조향 무조건 경로 ──

        [Test]
        public void MountCursor_CursorSteer_UnconditionalPath_Wired()
        {
            string src = Read(LocoSrcPath);
            Assert.That(src, Does.Contain("PlayerMovement.FollowCamera"),
                "① 커서 조향 — 렌더 팔로우 카메라 단일 진실원에서 레이 발사.");
            Assert.That(src, Does.Contain("ScreenPointToRay(cursorMouse.position.ReadValue())"),
                "① 마우스 커서 좌표 → 카메라 레이(온발 조준과 동일 좌표원).");
            Assert.That(src, Does.Contain("new Plane(Vector3.up, new Vector3(0f, horseRoot.position.y, 0f))"),
                "① 말 현재 y의 수평 평면과 교차 — 지면 기준 조향 방향 산출.");
            Assert.That(src, Does.Contain("Quaternion.LookRotation(cursorDir.normalized, Vector3.up)"),
                "① 수평 조향 방향 → 말 루트 목표 회전 구성.");
            Assert.That(src, Does.Contain("CursorTurnSpeedShared * Time.deltaTime"),
                "① Slerp 계수 = 온발과 동일 공유 상수 — 탑승/온발 동일 체감.");

            int movingGate = src.IndexOf("if (moving)", System.StringComparison.Ordinal);
            int cursorSteer = src.IndexOf("CursorTurnSpeedShared * Time.deltaTime", System.StringComparison.Ordinal);
            Assert.That(movingGate, Is.GreaterThanOrEqualTo(0), "① 이동 입력 게이트 존재(이번 틱 WASD 판정).");
            Assert.That(cursorSteer, Is.GreaterThanOrEqualTo(0), "① 커서 조향 Slerp 존재.");
            Assert.That(cursorSteer, Is.LessThan(movingGate),
                "① 커서 조향이 이동 게이트 이전(블록 밖) 배치 — 이동 유무 무관 무조건 경로.");
        }

        // ── ② 이동방향 Slerp는 폴백 — 커서 경로 미확정 시에만 ──

        [Test]
        public void MountCursor_MoveDirectionSlerp_IsFallbackOnly()
        {
            string src = Read(LocoSrcPath);
            int cursorResolve = src.IndexOf("cursorSteerResolved = true;", System.StringComparison.Ordinal);
            int fallbackGuard = src.IndexOf("if (!cursorSteerResolved)", System.StringComparison.Ordinal);
            int moveSlerp = src.IndexOf("Slerp(horseRoot.rotation, Quaternion.LookRotation(dir)", System.StringComparison.Ordinal);
            Assert.That(cursorResolve, Is.GreaterThanOrEqualTo(0),
                "② 커서 경로 확정 플래그 배선 — 레이 교차 시점(데드존 내 무회전도 폴백 아님).");
            Assert.That(fallbackGuard, Is.GreaterThanOrEqualTo(0),
                "② 폴백 가드 존재 — 커서 경로 미확정 시에만 이동방향 회전.");
            Assert.That(moveSlerp, Is.GreaterThan(fallbackGuard),
                "② 이동방향 Slerp는 폴백 가드 안 배치 — 커서 조향 1순위 계약.");
            Assert.That(src, Does.Contain("bool cursorSteerResolved = false;"),
                "② 플래그 틱 초깃값 false — 매 틱 폴백 판정 재계산.");
            Assert.That(fallbackGuard, Is.LessThan(src.IndexOf("// 접지", System.StringComparison.Ordinal)),
                "② 조향(커서+폴백)은 접지 스냅 이전 단계에서 완료 — 조향 후 접지 순서 계약.");
        }

        // ── ③ 폴백 가드 — 카메라/마우스/레이 미교차 ──

        [Test]
        public void MountCursor_FollowCamera_AndInput_NullGuards()
        {
            string src = Read(LocoSrcPath);
            Assert.That(src, Does.Contain("if (PlayerMovement.FollowCamera != null)"),
                "③ FollowCamera null 가드 — 카메라 부재 시 커서 경로 미확정(폴백 위임).");
            Assert.That(src, Does.Contain("if (cursorMouse != null)"),
                "③ 마우스 디바이스 null 가드 — 입력 장치 부재 시 커서 경로 미확정(폴백 위임).");
            Assert.That(src, Does.Contain("cursorPlane.Raycast(cursorRay, out float cursorEnter)"),
                "③ 평면 교차 판정 — 레이 미교차(수평/뒤쪽) 시 커서 경로 미확정(폴백 위임).");
            Assert.That(src, Does.Contain("cursorDir.sqrMagnitude > 0.25f"),
                "③ 근거리 데드존 — 온발 조준과 동일 임계(과회전 방지).");
        }

        // ── ④ CursorTurnSpeed 재용 — 온발 상수 별칭(값 복사 아닌 진짜 재용) ──

        [Test]
        public void MountCursor_SharedTurnSpeed_AliasesOnFootConstant()
        {
            string src = Read(MovementSrcPath);
            var shared = typeof(PlayerMovement).GetField("CursorTurnSpeedShared",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(shared, Is.Not.Null, "④ 공유 별칭 상수 존재 — MountLocomotion 소비 계약.");
            var onFoot = typeof(PlayerMovement).GetField("CursorTurnSpeed",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(onFoot, Is.Not.Null, "④ 온발 원상수 존재.");
            Assert.That(shared.GetRawConstantValue(), Is.EqualTo(onFoot.GetRawConstantValue()),
                "④ 공유 별칭 = 온발 상수(동일 컴파일타임 값 — 별도 리터럴 아닌 별칭).");
            Assert.That(shared.GetRawConstantValue(), Is.EqualTo(10f),
                "④ 온발 커서 조향 계수(10) 그대로 — Slerp 계수/초 재용.");
            Assert.That(src, Does.Contain("internal const float CursorTurnSpeedShared = CursorTurnSpeed;"),
                "④ 별칭 초기식 = 온발 상수 자체 — 재계산 없는 단일 진실원.");
            Assert.That(Read(LocoSrcPath), Does.Contain("PlayerMovement.CursorTurnSpeedShared"),
                "④ MountLocomotion이 공유 별칭 직접 소비 — 로컬 상수 중복 없음.");
        }
    }
}
