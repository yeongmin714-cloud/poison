using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [말 시트/회복] 탑승 좌석 스냅 + 애니 리셋 + Rear 회복 계약 — 소스 문자열 핀(MountKickTests 관행).
    ///  ① 탑승 좌석 = 안장 상면 bounds 스냅(부재 시 기존 고정 높이 폴백) + 상면 트림 SeatYInset + 전방 오프셋 SeatZOffset [164차 H2]
    ///  ② 탑승 진입 애니 리셋 — Rear 잔존 상태로 탑승 차단(CrossFade "Idle")
    ///  ③ 길들이기 실패 Rear 회복 스케줄 — 무한 앞들기 방지(출구 전이 0건+클립 루프 보정)
    ///  ④ 발길질 후 직전 로코모션 복귀 — Speed 임계(질주/걷기/정지) 재개
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class HorseMountSeatSnapRecoverTests
    {
        static string Read(string p) => System.IO.File.ReadAllText(p);

        [Test]
        public void C1_SeatSnap_SaddleTop_With_Fallback()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("public const float SeatYInset = 0.08f;"),
                "[164차 H2] 상면 트림 상수 — 안장 파묻힘 접합 강화(0→0.08, Play 튜닝 대기). 값 변경 시 본 핀 동시 갱신.");
            Assert.That(src, Does.Contain("new Vector3(0f, ResolveSeatY(h), SeatZOffset)"),
                "[164차 H2] 탑승 좌석 — 안장 상면 스냅 산출값 사용(x는 말 중심 유지, z는 전방 오프셋 SeatZOffset — 말 중심 고정 체감 수리).");
            Assert.That(src, Does.Contain("public const float SeatZOffset = 0.2f;"),
                "[164차 H2] 좌석 전방 오프셋 상수 — 말 로컬 +Z(전방) 안장 중심보다 앞쪽 착석(체장 2.6m 기준 0.15~0.25m 제안 대역 초안, Play 튜닝 대기).");
            Assert.That(src, Does.Contain("InverseTransformPoint(sb.center.x, sb.max.y, sb.center.z)"),
                "[말 시트/회복] 안장 bounds 상단(월드) → 말 로컬 Y 환산 — 회전/스케일 반영 역변환.");
            Assert.That(src, Does.Contain("return SeatFallbackY;"),
                "[말 시트/회복] 안장 부재 폴백 — 기존 고정 높이 배치 유지(계약).");
            Assert.That(src, Does.Contain("return topLocal.y - SeatYInset;"),
                "[말 시트/회복] 상면 트림 적용 — 상면에서 SeatYInset만큼 내려 앉힘.");
        }

        [Test]
        public void C2_Mount_AnimReset_Idle()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            int mountIdx = src.IndexOf("void Mount(HorseEntity h)", System.StringComparison.Ordinal);
            Assert.That(mountIdx, Is.GreaterThanOrEqualTo(0), "[말 시트/회복] Mount 정의 존재");
            int dismountIdx = src.IndexOf("void Dismount()", System.StringComparison.Ordinal);
            Assert.That(dismountIdx, Is.GreaterThan(mountIdx), "[말 시트/회복] Mount 본문 경계(Dismount 직전) 존재");
            string body = src.Substring(mountIdx, dismountIdx - mountIdx);
            Assert.That(body, Does.Contain("SetFloat(\"Speed\", 0f)"),
                "[말 시트/회복] 탑승 진입 Speed 0 리셋 유지(기존 계약).");
            Assert.That(body, Does.Contain("h.anim.CrossFade(\"Idle\", 0.15f);"),
                "[말 시트/회복] 탑승 진입 애니 리셋 — Rear 잔존 상태로 탑승 차단(전이 조건 무관 CrossFade).");
        }

        [Test]
        public void C3_TamingFailure_Rear_Recovery()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("internal const float TamingRearRecoverDelay = 1.5f;"),
                "[말 시트/회복] 길들이기 실패 Rear 복귀 대기시간 상수 — Rear 1사이클 근사(Play 튜닝 대상).");
            int idx = src.IndexOf("void CompleteTaming(HorseEntity h, bool success)", System.StringComparison.Ordinal);
            Assert.That(idx, Is.GreaterThanOrEqualTo(0), "[말 시트/회복] CompleteTaming 정의 존재");
            int endIdx = src.IndexOf("static void AttachSaddleVisual(HorseEntity h)", System.StringComparison.Ordinal);
            Assert.That(endIdx, Is.GreaterThan(idx), "[말 시트/회복] CompleteTaming 본문 경계 존재");
            string body = src.Substring(idx, endIdx - idx);
            Assert.That(body, Does.Contain("Play(\"Rear\")"),
                "[말 시트/회복] 실패 리액션 Rear 발화 유지(연출 계약 — 무손상).");
            Assert.That(body, Does.Contain("_tamingRecoverHorse = h;"),
                "[말 시트/회복] 실패 Rear 회복 스케줄링 — 무한 앞들기 방지.");
            Assert.That(body, Does.Contain("Time.time + TamingRearRecoverDelay"),
                "[말 시트/회복] 회복 대기시간 배선 — 쿨다운 후 정지 복귀 패턴 확장.");
            Assert.That(src, Does.Contain("if (_tamingRecoverHorse.anim != null) _tamingRecoverHorse.anim.CrossFade(\"Idle\", 0.15f);"),
                "[말 시트/회복] 회복 경로 — 대기 경과 후 정지 강제 복귀(애니 null 가드 유지).");
        }

        [Test]
        public void C4_Kick_Restore_Locomotion()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("RestoreLocomotionAfterKick(_kickRecoverHorse)"),
                "[말 시트/회복] 발길질 복귀 경로에 직전 로코모션 복귀 헬퍼 배선.");
            int idx = src.IndexOf("static void RestoreLocomotionAfterKick(HorseEntity h)", System.StringComparison.Ordinal);
            Assert.That(idx, Is.GreaterThanOrEqualTo(0), "[말 시트/회복] 복귀 헬퍼 정의 존재");
            int endIdx = src.IndexOf("static float ResolveKickDamage()", System.StringComparison.Ordinal);
            Assert.That(endIdx, Is.GreaterThan(idx), "[말 시트/회복] 복귀 헬퍼 본문 경계 존재");
            string body = src.Substring(idx, endIdx - idx);
            Assert.That(body, Does.Contain("CrossFade(\"Gallop\", 0.15f)"),
                "[말 시트/회복] 질주 중 발길질 → 즉시 질주 재개(Speed 임계 ≥3 — 컨트롤러 전이와 정합).");
            Assert.That(body, Does.Contain("CrossFade(\"Walk\", 0.15f)"),
                "[말 시트/회복] 걷기 중 발길질 → 걷기 재개(Speed 임계 >0.1).");
            Assert.That(body, Does.Contain("CrossFade(\"Idle\", 0.15f)"),
                "[말 시트/회복] 정지 중 발길질 → 정지 복귀.");
            // 회복 경로 null 가드 핀 유지(HorseArrowCamera207Tests H3 재핀 — 회귀 감시)
            Assert.That(src, Does.Contain("_kickRecoverHorse.anim != null"),
                "[말 시트/회복] 발길질 복귀 애니 참조 null 가드 유지 — anim=null 시 NRE 금지.");
            // 발길질 Rear 발화 유지(연출 계약 — MountKickTests 재핀)
            Assert.That(src, Does.Contain("Play(\"Rear\")"),
                "[말 시트/회복] 발길질/실패 Rear 발화 유지.");
        }
    }
}
