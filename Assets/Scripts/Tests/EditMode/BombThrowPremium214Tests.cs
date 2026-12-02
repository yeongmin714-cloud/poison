using NUnit.Framework;
using System.IO;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [214차 W1-Impl-C] P5 폭탄 GLB 완전 대체 + 플루언트 투척 계약 — 소스 문자열 어서션(BombExplosionVFX205Tests 관례).
    ///  ① Hand GLB — 손 폭탄 CreateHandVisual GLB 교체(bomb_explosive→bomb 폴백 체인 공용 로더·정규화 재용) + 스피어 폴백 유지 + 성패 로그
    ///  ② Attach Logs — 투척 GLB 부착 성공/폴백 로그 1행씩(무음 폴백 폐지 — 진단 가능성 계약)
    ///  ③ Flight Spin — Rigidbody 비행 스핀(진행 방향축, BombFlightSpinDegPerSec=240°/s → rad 변환, 초기속도 직후 배선)
    ///  ④ VFX_Trail — 스토어 Trails VFX(208차 임포트) 투척 폭탄 자식 부착 + 로드 실패 1행 로그+스킵 + 기존 절차 PS/리본 공존(206차 핀 무손상)
    ///  ⑤ Launch Flash — 발사 소형 플래시(ShockwaveRingFX 공용 유틸 재용 — 신규 헤비 FX 자체 제작 금지)
    ///  ⑥ Throw Anim — 기존 TriggerThrow 배선 무손상(185차) + Toss 트리거 미배선(침대 전용 — 컨트롤러 수정 금지)
    ///  ⑦ Legacy — 물리 파이프라인(SphereCollider+Rigidbody)·착지 링/호 그라디언트/펄스 무손상
    /// </summary>
    public class BombThrowPremium214Tests
    {
        private const string ArmPath =
            "Assets/Scripts/Systems/BombArmController.cs";
        private const string DriverPath =
            "Assets/Scripts/Systems/HumanoidClipDriver.cs";

        private static string SrcArm() => File.ReadAllText(ArmPath);
        private static string SrcDriver() => File.ReadAllText(DriverPath);

        // ── ① 손 폭탄 GLB 교체(폴백 체인·정규화 재용) ──
        [Test]
        public void P214_HandBomb_GlbWithFallbackChain()
        {
            string src = SrcArm();

            // 공용 로더 — bomb_explosive → bomb 폴백 체인(투척 경로와 단일 소스화)
            Assert.That(src, Does.Contain("EnsureBombVisualPrefab()"),
                "[214] 손/투척 공용 GLB 로더 — 폴백 체인 단일 소스화");
            Assert.That(src, Does.Contain("Models/UserProvided/bomb_explosive"),
                "[214] 1순위 GLB bomb_explosive(201차 체인 무손상)");
            Assert.That(src, Does.Contain("Models/UserProvided/bomb\""),
                "[214] 폴백 GLB bomb(체인 2순위)");

            // 손 경로 배선 — CreateHandVisual에서 GLB 부착 + 공용 정규화 재용
            Assert.That(src, Does.Contain("NormalizeBombVisualScale(_handVisual, bombScale)"),
                "[214] 손 GLB 최대축 bombScale 정규화 — 공용 헬퍼 재용");
            Assert.That(src, Does.Contain("CreateHandSphereFallback(holder)"),
                "[214] GLB 부재/bounds 무효 시 기존 스피어 프리미티브 유지(폴백 계약)");
            Assert.That(src, Does.Contain("\"Bomb_InHand\""),
                "[214] 손 폭탄 시각명 Bomb_InHand 유지");

            // 성패 로그 1행씩 — 무음 폴백 폐지(진단 가능성 계약)
            Assert.That(src, Does.Contain("손 폭탄 GLB 부착 성공"),
                "[214] 손 GLB 부착 성공 로그 1행");
            Assert.That(src, Does.Contain("손 폭탄 GLB 부재"),
                "[214] 손 GLB 부재 폴백 로그 1행");
            Assert.That(src, Does.Contain("손 폭탄 GLB bounds 무효"),
                "[214] 손 GLB bounds 무효 폴백 로그 1행");
        }

        // ── ② 투척 GLB 부착 로그 ──
        [Test]
        public void P214_ThrownBomb_AttachLogs()
        {
            string src = SrcArm();

            Assert.That(src, Does.Contain("투척 폭탄 GLB 부착 성공"),
                "[214] 투척 GLB 부착 성공 로그 1행(무음 폴백 폐지)");
            Assert.That(src, Does.Contain("투척 폭탄 GLB 부재 — 구형 시각 유지(폴백)"),
                "[214] 투척 GLB 부재 폴백 로그 1행");
            Assert.That(src, Does.Contain("투척 폭탄 GLB bounds 무효"),
                "[214] 투척 GLB bounds 무효 폴백 로그 1행");

            // 201차 부착 계약 무손상 — 공용 정규화/구형 렌더 OFF(콜라이더 무손상)
            Assert.That(src, Does.Contain("NormalizeBombVisualScale(vis, bombScale)"),
                "[214] 투척 GLB 정규화 — 공용 헬퍼(투척 경로 동작 동일 유지)");
            Assert.That(src, Does.Contain("mr.enabled = false"),
                "[214] 구형 MeshRenderer만 OFF(콜라이더 무손상 — 201차)");
        }

        // ── ③ 비행 스핀 ──
        [Test]
        public void P214_FlightSpin_WiredToRigidbody()
        {
            string src = SrcArm();

            Assert.That(src, Does.Contain("BombFlightSpinDegPerSec = 240f"),
                "[214] 비행 스핀 상수 240°/s(Play 후 트림 대기)");
            Assert.That(src, Does.Contain("rb.angularVelocity = velocity.normalized * (BombFlightSpinDegPerSec * Mathf.Deg2Rad);"),
                "[214] Rigidbody 비행 스핀 배선 — 진행 방향축 rad 변환");

            // 배선 순서 — linearVelocity(초기속도) 세팅 직후(201차 물리 파이프라인 무손상)
            int lin = src.IndexOf("rb.linearVelocity = velocity;", System.StringComparison.Ordinal);
            int ang = src.IndexOf("rb.angularVelocity", System.StringComparison.Ordinal);
            Assert.That(lin, Is.GreaterThanOrEqualTo(0), "rb.linearVelocity 배선 존재(201차 핀)");
            Assert.That(ang, Is.GreaterThan(lin), "스핀은 초기속도 세팅 직후 배선");
        }

        // ── ④ VFX_Trail 스토어 리본 부착 ──
        [Test]
        public void P214_VfxTrail_AttachedWithSkipLog()
        {
            string src = SrcArm();

            Assert.That(src, Does.Contain("FX/Afterlife/TrailsVfx/VFX_Trail_Dark"),
                "[214] VFX_Trail Resources 경로(208차 임포트 — AfterlifeSpinAnchor 로드 패턴 재용)");
            Assert.That(src, Does.Contain("AttachVfxTrailRibbon(go);"),
                "[214] SpawnThrownBomb에서 VFX_Trail 부착 호출 — 기존 트레일 직후");
            Assert.That(src, Does.Contain("Resources.Load<GameObject>(BombVfxTrailResourcePath)"),
                "[214] VFX_Trail Resources 로드 — AfterlifeSpinAnchor.EnsureVfx 동일 패턴");
            Assert.That(src, Does.Contain("Bomb_VfxTrail"),
                "[214] VFX_Trail 부착 자식명 계약 핀");
            Assert.That(src, Does.Contain("VFX_Trail 부재 — 스킵"),
                "[214] VFX_Trail 로드 실패 시 1행 로그+스킵");

            // 기존 절차 PS/리본과 공존(206차 핀 무손상 — 제거 금지)
            Assert.That(src, Does.Contain("AttachThrowTrail(go);"),
                "[214] 기존 절차 PS 트레일 공존(206차 핀 무손상)");
            Assert.That(src, Does.Contain("AttachThrowTrailRibbon(bombGo);"),
                "[214] 기존 TrailRenderer 리본 공존(206차 핀 무손상)");

            // 부착 순서 — 절차 PS 트레일 직후
            int procedural = src.IndexOf("AttachThrowTrail(go);", System.StringComparison.Ordinal);
            int store = src.IndexOf("AttachVfxTrailRibbon(go);", System.StringComparison.Ordinal);
            Assert.That(store, Is.GreaterThan(procedural), "VFX_Trail은 절차 트레일 부착 직후 순서");
        }

        // ── ⑤ 발사 플래시(기존 유틸 재용) ──
        [Test]
        public void P214_LaunchFlash_ReusableUtilOnly()
        {
            string src = SrcArm();

            Assert.That(src, Does.Contain("ShockwaveRingFX.Spawn(spawnPos, BombLaunchFlashRadius, BombLaunchFlashColor, BombLaunchFlashDuration);"),
                "[214] 발사 플래시 — ShockwaveRingFX 공용 유틸 재용(신규 헤비 FX 자체 제작 금지 계약)");
            Assert.That(src, Does.Contain("BombLaunchFlashRadius = 0.3f"),
                "[214] 발사 플래시 링 반지름 0.3m(소형)");
            Assert.That(src, Does.Contain("BombLaunchFlashDuration = 0.25f"),
                "[214] 발사 플래시 지속 0.25s(소형)");
            Assert.That(src, Does.Contain("if (Application.isPlaying)"),
                "[214] 발사 플래시 런타임 가드(21-K1 선례)");
        }

        // ── ⑥ 투척 애니 — 기존 배선 무손상 + Toss 미배선(조사 결과) ──
        [Test]
        public void P214_ThrowAnim_ExistingTriggerIntact_TossNotWired()
        {
            string src = SrcArm();
            string driver = SrcDriver();

            // 기존 배선 무손상(185차 — ThrowTowardCursor → driver.TriggerThrow() → ThrowObj 상태)
            Assert.That(src, Does.Contain("driver.TriggerThrow();"),
                "[214] 투척 애니 기존 배선 무손상(185차 — Throw 트리거 → ThrowObj)");
            Assert.That(driver, Does.Contain("public void TriggerThrow() { if (_anim != null) _anim.SetTrigger(\"Throw\"); }"),
                "[214] HumanoidClipDriver.TriggerThrow API 무손상");

            // 조사 결과 핀 — Player_AC Toss 상태는 SeatInteractable 침대 전용(뒤척임 클립) → 투척 미배선
            Assert.That(src, Does.Not.Contain("TriggerToss()"),
                "[214] Toss 트리거 미배선 — Player_AC Toss 상태는 침대 뒤척임 전용(SeatInteractable), 컨트롤러 수정 금지 계약");
        }

        // ── ⑦ 기존 계약 무손상 ──
        [Test]
        public void P214_Legacy_Pins_Intact()
        {
            string src = SrcArm();

            // 물리 파이프라인(201차)
            Assert.That(src, Does.Contain("sc.isTrigger = false;"),
                "[214] SphereCollider 물리 유지(201차)");
            Assert.That(src, Does.Contain("rb.linearVelocity = velocity;"),
                "[214] Rigidbody 초기속도 유지(201차)");
            Assert.That(src, Does.Contain("go.AddComponent<BombExplosionVisual>();"),
                "[214] 폭발 시각 부착 유지(194/195/201차)");

            // 착지 링/호 그라디언트/펄스(193/195차)
            Assert.That(src, Does.Contain("ConfigureAimLine(_aimLandingLine, AimLandingSegments, 0.06f, AimPreviewWhiteRing2, loop: true)"),
                "[214][163차] 계약 진화 — 사용자 지시: 폭탄 조준 호 흰색 플루언트 (흰색 착지 링, 193차 적색 정정)");
            Assert.That(src, Does.Contain("LandingPulseHz = 2f"),
                "[214] 착지 링 스케일 펄스 유지(195차 P6)");
        }
    }
}
