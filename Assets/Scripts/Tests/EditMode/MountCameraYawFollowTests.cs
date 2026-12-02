using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [163차] 계약 진화 — 사용자 지시: 말도 온발처럼 커서 따라 시야 회전.
    /// 구 계약(탑승 카메라 추종 — 탑승 중 카메라 오빗 yaw를 말 조향 yaw에 직접 대입하는 탑승 전용 블록)은 철수한다.
    /// 직접 대입은 탑승 중 마우스 회전을 덮어써 시야 고정 체감의 원인이었고, 철수 후에는 탑승 중에도
    /// 기록자의 마우스 자유 yaw 회전을 온발과 동일하게 소비하는 단일 오빗 경로로 통일된다.
    /// [164차 H1] 계약 진화 — 마우스 델타(GetAxis "Mouse X")를 온발·탑승 무관 항상 기록자에 반영하는
    /// 살아있는 갱신점(MouseYawSensitivity)을 신설 — 유일 갱신점이 CameraEdgePan(false 봉인) 블록 내부에만
    /// 존재해 시야 회전 경로 0이던 근원 수리. 에지팬 봉인과 조향 데드존(sqrMagnitude 0.25)은 무손상.
    /// [237차] 계약 진화 — 사용자 지시(2026-12-02): 탑승 시 말+플레이어 시야가 커서에 따라 이동 — 재도입 승인.
    /// 탑승 추종 블록을 지수 평활 보간 방식으로 재도입한다(말은 MountLocomotion 커서 조향으로 회전하므로
    /// 카메라가 말 yaw를 부드럽게 추종해야 시야가 커서 방향으로 스윙한다). 구 계약의 직접 대입·조향 각
    /// 역산은 계속 금지 — 재도입 경로는 보간이며, 게이트 방식만 허용(컴포넌트 disable 금지).
    /// [239차] 계약 진화 — 사용자 피드백(2026-12-02): 탑승 회전 버벅거림 — 델타/추종 이중 경로 정리.
    /// 마우스 델타 기록 경로는 온발 전용 게이트(IsMounted 부정)로 전환하고, 탑승 중엔 커서→말 조향→
    /// 카메라 추종 단일 경로만 사용한다(델타 가산+추종 되돌림 충돌 제거). 추종 계수는 온발 조향 대역 상향.
    /// EditMode는 소스계약만 — 체감 판정은 Play 영역(컴파일/Play 실행은 본 테스트 범위 외).
    /// </summary>
    public class MountCameraYawFollowTests
    {
        private const string MovementSrcPath = "Assets/Scripts/Systems/PlayerMovement.cs";
        private const string MountSrcPath = "Assets/Scripts/Systems/HorseMountSystem.cs";
        private const string LocomotionSrcPath = "Assets/Scripts/Systems/MountLocomotion.cs";

        static string Read(string p) => System.IO.File.ReadAllText(p);

        // ── ① [163차→237차] 조향 yaw 직접 대입·역산 금지 유지 + 탑승 추종 블록(지수 평활) 존재 ──

        [Test]
        public void MountedYawDirectSteerAssignment_Banned_MountFollowBlock_Present()
        {
            string src = Read(MovementSrcPath);
            int method = src.IndexOf("private void ApplyFollowCamera()", System.StringComparison.Ordinal);
            Assert.That(method, Is.GreaterThan(0), "ApplyFollowCamera 메서드 존재.");

            int orbit = src.IndexOf("Quaternion.Euler(_camPitch, _camYaw, 0f)", method, System.StringComparison.Ordinal);
            Assert.That(orbit, Is.GreaterThan(method), "오빗 yaw 소비점이 ApplyFollowCamera 내부 존재.");

            Assert.That(src, Does.Not.Contain("_camYaw = horseYaw"),
                "[163차] 계약 진화 — 사용자 지시: 말도 온발처럼 커서 따라 시야 회전. 조향 yaw 직접 대입 재도입 금지(탑승 중 마우스 회전 덮어쓰기 봉인). " +
                "[237차] 재도입 추종도 직접 대입이 아닌 보간 경로 — 금지 계속 유효.");

            Assert.That(src, Does.Not.Contain("Mathf.Atan2(horseFwd"),
                "[163차] 계약 진화 — 사용자 지시: 말도 온발처럼 커서 따라 시야 회전. 조향 각 역산 유틸 잔존 금지(유지).");

            // [237차] 부정계약 → 존재계약 진화 — 사용자 지시(2026-12-02): 탑승 시 말+플레이어 시야가 커서에
            // 따라 이동 — 재도입 승인. 말 루트 소비는 ApplyFollowCamera 본문의 탑승 추종 블록에서 정당화된다.
            string body = src.Substring(method, orbit - method);
            Assert.That(body, Does.Contain("HorseMountSystem.IsMounted"),
                "[237차] 탑승 추종 게이트 존재 — 본문(시그니처→오빗 소비점)에서 탑승 중에만 추종이 개입(하차 시 무개입 — 오빗 연속성).");
            Assert.That(body, Does.Contain("HorseMountSystem.MountedHorseRoot"),
                "[237차] 말 루트 소비 존재 — 카메라 yaw 추종 대상(탑승 개체 단일 진실원 접근자 재용, 상태 이중화 금지).");
        }

        // ── ② [163차→237차] 기록자 자체 재스무딩(마우스 경로) 금지 유지 + 탑승 추종 계수 신규 존재 ──

        [Test]
        public void YawRecorder_NoResmoothing_MountFollowRateApproved()
        {
            string src = Read(MovementSrcPath);
            Assert.That(src, Does.Not.Contain("MountYawFollowSpeed"),
                "추종 계수 구명 상수 잔존 금지 — fallback 보간 강등 없이 근원 제거(이중 스무딩 재도입 차단). [163차] 계약 진화 — 사용자 지시: 말도 온발처럼 커서 따라 시야 회전(유지). " +
                "[237차] 재도입 상수는 신규명으로만 승인 — 구명 재도입 금지 계속 유효.");

            var c = typeof(ProjectName.Systems.PlayerMovement).GetField("MountYawFollowSpeed",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(c, Is.Null,
                "추종 계수 구명 컴파일 결과 부재 — 소스 제거와 일치(재도입 시 본 테스트 갱신으로 승인 기록).");

            // [237차] 신규 존재핀 — 탑승 추종 계수는 신규 상수명으로 존재(지수 평활율 1/초, Play 튜닝 대기).
            Assert.That(src, Does.Contain("MountCamYawFollowRate"),
                "[237차] 탑승 추종 계수 상수 소스 존재 — 추종 강도의 단일 진실원.");
            var rate = typeof(ProjectName.Systems.PlayerMovement).GetField("MountCamYawFollowRate",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(rate, Is.Not.Null,
                "[237차] 탑승 추종 계수 컴파일 결과 존재 — 소스 핀과 일치(삭제/개명 시 본 테스트 갱신으로 승인 기록).");

            // [237차] 부정계약 → 존재계약 전환 — 재도입 경로가 이 보간 패턴이다(직접 대입과 구별되는 근거).
            Assert.That(src, Does.Contain("Mathf.LerpAngle(_camYaw"),
                "[237차] 탑승 추종은 지수 평활 보간 경로 존재 — 사용자 지시(2026-12-02) 재도입 승인으로 부정계약 진화. " +
                "보간 방식은 시야 고정 체감(직접 대입)의 재발을 막는 완충이다.");

            string locomotionSrc = Read(LocomotionSrcPath);
            Assert.That(locomotionSrc, Does.Contain("Quaternion.Slerp(horseRoot.rotation"),
                "단일 스무딩 원은 MountLocomotion의 말 루트 회전 Slerp — 말 회전 보간 원 중복 신설 금지(유지).");
        }

        // ── ③ [163차→164차 H1→239차] 마우스 델타 yaw 경로 존재 + 온발 전용(탑승은 커서 조향+추종 단일 경로) ──

        [Test]
        public void OnFootMouseYawPath_OnFootOnly_MountDeltaGated()
        {
            string src = Read(MovementSrcPath);

            // 온발 마우스 yaw 기록 경로 존재 — HandleCameraInput의 커서 좌우 → yaw 기록자 갱신.
            int input = src.IndexOf("private void HandleCameraInput()", System.StringComparison.Ordinal);
            Assert.That(input, Is.GreaterThan(0), "HandleCameraInput 메서드 존재.");

            // [164차 H1] 살아있는 기록 경로 — 마우스 델타(Mouse X) × 감도 상수를 기록자에 반영.
            //   [239차] 계약 진화 — 사용자 피드백(2026-12-02): 탑승 회전 버벅거림 — 델타/추종 이중 경로 정리.
            //   기록 라인 자체는 원형 유지(소스핀) — 온발/탑승 소비 조건은 아래 게이트 핀이 결정한다.
            int liveYawWrite = src.IndexOf("_camYaw += mouseX * MouseYawSensitivity", input, System.StringComparison.Ordinal);
            Assert.That(liveYawWrite, Is.GreaterThan(input),
                "[164차 H1] 마우스 델타 시야 회전 경로 존재 — CameraEdgePan 봉인과 무관한 별도 살아있는 갱신점.");

            // 구 에지팬 기록자 갱신점은 봉인 블록 내부에 원형 유지 — 신설 경로가 메서드 선두에 선행(살아있는 경로 단일성).
            int legacyYawWrite = src.IndexOf("_camYaw += Mathf.Sign(nx)", input, System.StringComparison.Ordinal);
            Assert.That(legacyYawWrite, Is.GreaterThan(liveYawWrite),
                "[164차 H1] 구 에지팬 갱신점(CameraEdgePan=false 봉인) 원형 유지 + 신설 경로 선행 배치 계약.");

            // [164차 H1] 감도 상수 — 축단위당 기록자 증분(도). 값 변경 시 본 핀 동시 갱신으로 승인 기록(Play 튜닝 대기).
            Assert.That(src, Does.Contain("private const float MouseYawSensitivity = 2.5f;"),
                "[164차 H1] 감도 상수 정확값 핀 — GetAxis(\"Mouse X\") 축단위당 도 증분(Play 튜닝 대기 초안 2.5).");

            // [239차] 기록 경로는 온발 전용 — 메서드 선두→살아있는 갱신점 구간에 탑승 게이트(부정 조건)가
            // 델타 기록을 감싸야 한다. 탑승 중엔 커서→말 조향→카메라 추종 단일 경로(델타 가산+추종 되돌림
            // 충돌 제거 — 승인 기록: [239차] 사용자 피드백(2026-12-02): 탑승 회전 버벅거림 — 이중 경로 정리).
            // 휠 줌 등 같은 메서드의 다른 입력 경로는 게이트 밖 유지.
            string liveBody = src.Substring(input, liveYawWrite - input);
            Assert.That(liveBody, Does.Contain("if (!HorseMountSystem.IsMounted)"),
                "[239차] 마우스 델타 기록 경로의 온발 전용 게이트 존재 — 탑승 중 델타 가산 금지(커서 조향+추종 단일 경로).");
            Assert.That(liveBody, Does.Contain("HorseMountSystem.IsMounted"),
                "[239차] 탑승 상태 접근자 게이트 배선 — 델타 기록이 탑승 여부에 종속됨을 고정.");

            // 말 루트 접근자 자체는 이동·하차 계약용으로 유지(카메라 오빗 경로와 무관). [237차] 카메라 추종
            // 블록도 이 접근자를 재용 — 접근자 단일 진실원 계약은 유지된다.
            string mountSrc = Read(MountSrcPath);
            Assert.That(mountSrc, Does.Contain("internal static Transform MountedHorseRoot"),
                "말 루트 접근자 정의 — 탑승 개체 단일 진실원에서 산출(상태 이중화 금지).");
            Assert.That(mountSrc, Does.Contain("_mounted = null;"),
                "하차 시 탑승 개체 기록 해제 — 접근자가 자동 null로 수렴(별도 동기 코드 불요 계약).");
        }

        // ── ④ 기록자 충돌 없음 — 에지 팬 비활성 유지 + 접근자 null 안전 ──

        [Test]
        public void Recorder_NoConflict_EdgePanDisabled_AccessorNullSafe()
        {
            string src = Read(MovementSrcPath);
            Assert.That(src, Does.Contain("private const bool CameraEdgePan = false;"),
                "커서 에지 팬 비활성 유지 — yaw 기록자 갱신점 충돌 없음(이중 반응 루프 차단 계약 보존).");

            var prop = typeof(ProjectName.Systems.HorseMountSystem).GetProperty("MountedHorseRoot",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(prop, Is.Not.Null, "말 루트 접근자 정적 프로퍼티 존재(리플렉션).");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(UnityEngine.Transform)), "반환형 Transform 계약.");
            Assert.DoesNotThrow(() => prop.GetValue(null),
                "접근자 getter는 인스턴스/탑승 부재 상태에서도 예외 없이 수렴(부작용 0 — 매 프레임 소비 안전).");
        }
    }
}
