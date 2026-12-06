using System.IO;
using System.Reflection;
using NUnit.Framework;
using ProjectName.Systems;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [253차 P-A2] 화살 조준 추적 카메라 계약테스트 — 조준이 PlayerMovement의 추적 카메라 상태를
    /// 소비하는 경로를 EditMode에서 판정 가능한 형태로 잠근다.
    ///
    /// 근거(252차 실측): 발사/조준(Update 위상)이 live 카메라 트랜스폼을 판독해 외부 기록자 오염값
    /// (스폰 포즈 0.30,11.50,-6.00 동결 / 실내 씬 원점 0,0,0)을 소비했다. 근원 수리는 [253차 P-A1]
    /// (PlayerMovement.HandleCameraShake의 스폰 포즈 localPosition 복원 폐기)이며, 본 계약은
    /// ①근원 기록자 소멸 ②조준의 추적 스냅샷 소비 경로 ③소비 시 라이브 트랜스폰 원복(소유권 무침범)
    /// ④팔로우 억제 중 소비 금지를 소스핀 + 행위 계약으로 잠근다.
    ///
    /// 카메라 리셋의 전체 프레임 루프 재현(Update→LateUpdate 위상 교차)은 EditMode에서 불가능하므로,
    /// 스냅샷 게터의 순수 판정부와 TrySolveAim 소비 경로를 리플렉션 주입 상태로 직접 검증한다
    /// (BowAimAlignmentTests의 EditMode 실카메라 조준 선례와 동일 방식).
    /// </summary>
    public class ArrowAimTrackedCameraTests
    {
        private const string MovementPath = "Assets/Scripts/Systems/PlayerMovement.cs";
        private const string ArrowManagerPath = "Assets/Scripts/Systems/ArrowManager.cs";

        private static readonly BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        private static FieldInfo TrackedTransformField =>
            typeof(PlayerMovement).GetField("_trackedCameraTransform", StaticPrivate);
        private static FieldInfo LastWrittenPosField =>
            typeof(PlayerMovement).GetField("_lastWrittenPos", StaticPrivate);
        private static FieldInfo LastWriteFrameField =>
            typeof(PlayerMovement).GetField("_lastFollowWriteFrame", StaticPrivate);

        private sealed class MovementStaticBackup
        {
            public object TrackedTransform;
            public object LastWrittenPos;
            public object LastWriteFrame;
            public bool FollowSuppressed;
            public bool LogIgnore;
        }

        private static MovementStaticBackup BackupMovementStatics()
        {
            var backup = new MovementStaticBackup
            {
                TrackedTransform = TrackedTransformField.GetValue(null),
                LastWrittenPos = LastWrittenPosField.GetValue(null),
                LastWriteFrame = LastWriteFrameField.GetValue(null),
                FollowSuppressed = PlayerMovement.CameraFollowSuppressed,
                LogIgnore = LogAssert.ignoreFailingMessages
            };
            return backup;
        }

        private static void RestoreMovementStatics(MovementStaticBackup backup)
        {
            TrackedTransformField.SetValue(null, backup.TrackedTransform);
            LastWrittenPosField.SetValue(null, backup.LastWrittenPos);
            LastWriteFrameField.SetValue(null, backup.LastWriteFrame);
            PlayerMovement.CameraFollowSuppressed = backup.FollowSuppressed;
            LogAssert.ignoreFailingMessages = backup.LogIgnore;
        }

        /// <summary>TrySolveAim 말미 [BowAim] 진단 경고 로그 무해 처리용(파일 내 공통 전제).</summary>
        private static void SilenceBowAimDiagnosticLog()
        {
            LogAssert.ignoreFailingMessages = true;
        }

        // ───────────────────────── 행위 계약 — 스냅샷 게터 ─────────────────────────

        /// <summary>계약 1 — 스냅샷 게터는 PM이 대입한 추적 카메라+위치를 반환한다(판독 전용).</summary>
        [Test]
        public void SnapshotAccessor_ReturnsTrackedCameraAndPosition_WhenFresh()
        {
            var cameraObject = new GameObject("TrackedAimSnapshotCamera");
            MovementStaticBackup backup = null;
            try
            {
                backup = BackupMovementStatics();
                var camera = cameraObject.AddComponent<Camera>();
                Vector3 tracked = new Vector3(5f, 9f, -13f);
                TrackedTransformField.SetValue(null, cameraObject.transform);
                LastWrittenPosField.SetValue(null, tracked);
                LastWriteFrameField.SetValue(null, Time.frameCount);   // 최근성 게이트 통과 주입

                bool ok = PlayerMovement.TryGetTrackedAimCameraSnapshot(out Camera snapshotCamera, out Vector3 snapshotPos);
                Assert.That(ok, Is.True, "추적 카메라+최근 기록이 있으면 스냅샷이 성립해야 한다.");
                Assert.That(snapshotCamera, Is.EqualTo(camera), "스냅샷 카메라 = PM 추적 카메라 인스턴스.");
                Assert.That(snapshotPos, Is.EqualTo(tracked), "스냅샷 위치 = PM 최종 대입 추적값(_camSmoothPos 계열).");

                // 판독 전용 계약 — 반복 호출로 상태가 변하지 않는다(같은 결과).
                bool okAgain = PlayerMovement.TryGetTrackedAimCameraSnapshot(out Camera againCamera, out Vector3 againPos);
                Assert.That(okAgain, Is.True);
                Assert.That(againCamera, Is.EqualTo(camera));
                Assert.That(againPos, Is.EqualTo(tracked));
            }
            finally
            {
                if (backup != null) RestoreMovementStatics(backup);
                Object.DestroyImmediate(cameraObject);
            }
        }

        /// <summary>계약 2 — 기록 존재 전(미기록 센티널)엔 스냅샷이 성립하지 않는다.</summary>
        [Test]
        public void SnapshotAccessor_Fails_WhenNeverWritten()
        {
            var cameraObject = new GameObject("TrackedAimSnapshotCamera");
            MovementStaticBackup backup = null;
            try
            {
                backup = BackupMovementStatics();
                TrackedTransformField.SetValue(null, cameraObject.transform);
                LastWrittenPosField.SetValue(null, Vector3.zero);   // 미기록(0 센티널 — 감사부 선례)
                LastWriteFrameField.SetValue(null, Time.frameCount);

                bool ok = PlayerMovement.TryGetTrackedAimCameraSnapshot(out _, out Vector3 snapshotPos);
                Assert.That(ok, Is.False, "PM이 아직 한 번도 대입하지 않았으면 스냅샷을 거부한다.");
                Assert.That(snapshotPos, Is.EqualTo(Vector3.zero), "거부 시 위치는 default(소비처 폴백 유도).");
            }
            finally
            {
                if (backup != null) RestoreMovementStatics(backup);
                Object.DestroyImmediate(cameraObject);
            }
        }

        /// <summary>계약 3 — 마지막 대입이 오래된(씬 전환 직후 stale) 스냅샷은 거부한다.</summary>
        [Test]
        public void SnapshotAccessor_Fails_WhenWriteIsStale()
        {
            var cameraObject = new GameObject("TrackedAimSnapshotCamera");
            MovementStaticBackup backup = null;
            try
            {
                backup = BackupMovementStatics();
                TrackedTransformField.SetValue(null, cameraObject.transform);
                LastWrittenPosField.SetValue(null, new Vector3(1f, 2f, 3f));
                LastWriteFrameField.SetValue(null, Time.frameCount - 10);   // 2프레임 최근성 창 밖

                bool ok = PlayerMovement.TryGetTrackedAimCameraSnapshot(out _, out _);
                Assert.That(ok, Is.False, "stale 스냅샷은 소비 금지(씬 전환 직후 오염 방지).");
            }
            finally
            {
                if (backup != null) RestoreMovementStatics(backup);
                Object.DestroyImmediate(cameraObject);
            }
        }

        // ───────────────────────── 행위 계약 — TrySolveAim 소비 경로 ─────────────────────────

        /// <summary>계약 4 — 조준 레이는 PM 추적 스냅샷에서 출발하고, 라이브 트랜스폰은 원복된다.</summary>
        [Test]
        public void TrySolveAim_ConsumesTrackedSnapshot_AndRestoresLiveTransform()
        {
            Assert.That(Screen.width, Is.GreaterThan(1), "에디터 게임뷰 화면 크기 필요(BowAimAlignmentTests 선례 전제).");
            var cameraObject = new GameObject("TrackedAimSolverCamera");
            var shooter = new GameObject("TrackedAimShooter");
            MovementStaticBackup backup = null;
            try
            {
                backup = BackupMovementStatics();
                SilenceBowAimDiagnosticLog();

                var camera = cameraObject.AddComponent<Camera>();
                camera.pixelRect = new Rect(0f, 0f, Screen.width, Screen.height);
                Vector3 livePos = new Vector3(0f, 8f, -8f);          // 라이브(오염 의심) 값
                camera.transform.position = livePos;
                camera.transform.rotation = Quaternion.Euler(45f, 0f, 0f);   // 중앙 픽셀 레이 방향 고정
                camera.fieldOfView = 55f;

                Vector3 tracked = new Vector3(5f, 9f, -13f);         // PM이 LateUpdate에 대입한 추적값(주입)
                TrackedTransformField.SetValue(null, cameraObject.transform);
                LastWrittenPosField.SetValue(null, tracked);
                LastWriteFrameField.SetValue(null, Time.frameCount);

                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector3 muzzle = new Vector3(1f, 1.4f, 0f);
                Assert.That(ArrowManager.TrySolveAim(camera, center, muzzle, shooter.transform,
                    out Vector3 aimPoint, out Vector3 muzzleDirection), Is.True,
                    "화면 중앙 샘플은 조준 솔버를 통과해야 한다.");

                // 소비 계약 — 조준점이 '추적 스냅샷' 기준 중앙 레이 위에 있다(중앙 픽셀 방향 = 카메라 forward).
                Assert.That(Vector3.Dot((aimPoint - tracked).normalized, camera.transform.forward),
                    Is.GreaterThan(0.99999f),
                    "조준점은 PM 추적 스냅샷 위치에서 출발한 레이 위에 있어야 한다(추적 상태 소비).");
                Assert.That(Vector3.Dot((aimPoint - livePos).normalized, camera.transform.forward),
                    Is.LessThan(0.99999f),
                    "라이브(오염 의심) 위치 기준 레이가 아니다 — live 트랜스폼 직접 소비 금지 계약.");
                // 원복 계약 — 솔버는 카메라 트랜스폰을 호출 내 원복한다(팔로우/렌더 소유권 무침범).
                Assert.That(camera.transform.position, Is.EqualTo(livePos),
                    "TrySolveAim 후 라이브 트랜스폰이 원복돼야 한다(위상 누출 금지).");
            }
            finally
            {
                if (backup != null) RestoreMovementStatics(backup);
                Object.DestroyImmediate(shooter);
                Object.DestroyImmediate(cameraObject);
            }
        }

        /// <summary>계약 5 — 팔로우 억제(대화/관전) 중엔 추적 스냅샷을 소비하지 않는다(프레이밍 소유자 존중).</summary>
        [Test]
        public void TrySolveAim_SkipsTrackedConsumption_WhileFollowSuppressed()
        {
            Assert.That(Screen.width, Is.GreaterThan(1), "에디터 게임뷰 화면 크기 필요(BowAimAlignmentTests 선례 전제).");
            var cameraObject = new GameObject("TrackedAimSolverCamera");
            var shooter = new GameObject("TrackedAimShooter");
            MovementStaticBackup backup = null;
            try
            {
                backup = BackupMovementStatics();
                SilenceBowAimDiagnosticLog();

                var camera = cameraObject.AddComponent<Camera>();
                camera.pixelRect = new Rect(0f, 0f, Screen.width, Screen.height);
                Vector3 livePos = new Vector3(0f, 8f, -8f);          // 억제 중 소유자(대화 프레이밍 등)가 쓴 값
                camera.transform.position = livePos;
                camera.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
                camera.fieldOfView = 55f;

                TrackedTransformField.SetValue(null, cameraObject.transform);
                LastWrittenPosField.SetValue(null, new Vector3(5f, 9f, -13f));   // 스냅샷 성립 상태여도
                LastWriteFrameField.SetValue(null, Time.frameCount);
                PlayerMovement.CameraFollowSuppressed = true;        // 억제 게이트 — 소비 차단

                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector3 muzzle = new Vector3(1f, 1.4f, 0f);
                Assert.That(ArrowManager.TrySolveAim(camera, center, muzzle, shooter.transform,
                    out Vector3 aimPoint, out _), Is.True);

                Assert.That(Vector3.Dot((aimPoint - livePos).normalized, camera.transform.forward),
                    Is.GreaterThan(0.99999f),
                    "팔로우 억제 중 조준은 라이브(프레이밍 소유자) 트랜스폰 기준이어야 한다.");
                Assert.That(camera.transform.position, Is.EqualTo(livePos),
                    "미소비 경로에서도 트랜스폰 불변(무침범).");
            }
            finally
            {
                if (backup != null) RestoreMovementStatics(backup);
                Object.DestroyImmediate(shooter);
                Object.DestroyImmediate(cameraObject);
            }
        }

        // ───────────────────────── 소스계약 ─────────────────────────

        /// <summary>계약 6 — 근원 기록자(스폰 포즈 localPosition 복원) 소멸 + additive 대체 소스핀.</summary>
        [Test]
        public void MovementSource_SpawnPoseRestoreWriterRemoved_AdditiveReplacementPinned()
        {
            string src = File.ReadAllText(MovementPath);
            Assert.That(src, Does.Not.Contain("_cameraOriginalLocalPosition"),
                "[253차 P-A1] 스폰 포즈 복원 기록자(_cameraOriginalLocalPosition)는 완전 제거돼야 한다(252차 실측 근원).");
            Assert.That(src, Does.Contain("public void TriggerCameraShake(float duration, float intensity)"),
                "TriggerCameraShake 공개 API 보존(GatherFeedbackSystem 소비 + 133차 계약 테스트 공존).");

            string shakeBody = ExtractMethod(src, "private void HandleCameraShake()");
            Assert.That(shakeBody, Does.Contain("_cameraShakeLastOffset"),
                "셰이크는 strip+얹기 additive 상태 필드로 대체돼야 한다(CombatCameraEffects 80-P5 선례).");
            Assert.That(shakeBody, Does.Not.Contain("localPosition"),
                "흔들림 기록은 월드 position으로만 — local 좌표 이중 기록 재발 금지.");
            Assert.That(shakeBody, Does.Not.Contain("_cameraOriginalLocalPosition"),
                "HandleCameraShake에서 스폰 포즈 복원 금지 — 비활성 시 카메라 위치 무기록 계약.");
        }

        /// <summary>계약 7 — 추적 스냅샷 게터 소스핀(판독 전용 + 최근성 게이트).</summary>
        [Test]
        public void MovementSource_TrackedSnapshotAccessorContract()
        {
            string src = File.ReadAllText(MovementPath);
            Assert.That(src, Does.Contain(
                    "public static bool TryGetTrackedAimCameraSnapshot(out Camera camera, out Vector3 trackedPosition)"),
                "스냅샷 게터 시그니처 — ArrowManager 소비 계약의 단일 진입점.");
            Assert.That(src, Does.Contain("trackedPosition = _lastWrittenPos;"),
                "스냅샷 소스 = ApplyFollowCamera 최종 대입 추적값(_lastWrittenPos).");
            Assert.That(src, Does.Contain("Time.frameCount - _lastFollowWriteFrame > 2"),
                "stale 스냅샷 최근성 게이트(마지막 대입 2프레임 이내).");
        }

        /// <summary>계약 8 — 조준 솔버의 추적 상태 소비 + 원복 소스핀.</summary>
        [Test]
        public void ArrowManagerSource_TrySolveAimConsumesTrackedCameraState()
        {
            string src = File.ReadAllText(ArrowManagerPath);
            Assert.That(src, Does.Contain(
                    "PlayerMovement.TryGetTrackedAimCameraSnapshot(out Camera trackedCam, out trackedPos)"),
                "[253차 P-A2] 조준 레이 산출 전 PM 추적 스냅샷 소비 배선 — CS0165 수리(기선언 out) 반영, 소비 계약 동일.");
            Assert.That(src, Does.Contain("!PlayerMovement.CameraFollowSuppressed"),
                "팔로우 억제(대화/관전) 중 소비 금지 게이트.");
            Assert.That(src, Does.Contain("ReferenceEquals(camera, trackedCam)"),
                "소비 카메라 = PM 추적 카메라 인스턴스 일치 게이트(별개 인스턴스 경로 live 판독 유지).");
            Assert.That(src, Does.Contain("camera.transform.position = trackedPos;"),
                "레이 산출 직전 추적 스냅샷 반영.");
            Assert.That(src, Does.Contain("camera.transform.position = savedLivePos;"),
                "호출 내 원복 — 카메라 소유권 무침범 계약.");
        }

        /// <summary>ExtractMethod(BowAimAlignmentTests 선례) — 시그니처부터 균형 중괄호 끝까지 발췌.</summary>
        private static string ExtractMethod(string source, string signature)
        {
            int methodStart = source.IndexOf(signature, System.StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "Expected live method was not found: " + signature);

            int bodyStart = source.IndexOf('{', methodStart);
            Assert.That(bodyStart, Is.GreaterThanOrEqualTo(0), "Expected method body was not found: " + signature);

            int depth = 0;
            for (int i = bodyStart; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(methodStart, i - methodStart + 1);
            }

            Assert.Fail("Unterminated method body: " + signature);
            return string.Empty;
        }
    }
}
