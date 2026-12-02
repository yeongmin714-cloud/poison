using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [237차] 그립 뒤집힘 자동 교정 + 활 애니 진입 소스계약.
    /// ① 폴백 미러 불변 순수 단언 — SolveSwordTipAndGrip 근소 차 폴백의 합성 cross 프로파일
    ///    원본/X미러 입력이 동일 물리 끝(부호 반전 쌍)과 동일 물리 그립점(합 1)을 지칭.
    /// ② 소스핀 — 자동 교정 훅(재판정=정상 로그), 교정 1회 가드, HumanoidClipDriver BowIdle 진입
    ///    (NotifyWeaponEquipped + CrossFade 토큰), WeaponEquipManager 드라이버 통지,
    ///    PlayerCombat 신규 토큰 미유입(읽기 전용 단언 — 파일 무수정 계약).
    /// </summary>
    public class WeaponGripFlipGuard237Tests
    {
        private const int Slices = 20;
        private const string DriverPath = "Assets/Scripts/Systems/HumanoidClipDriver.cs";
        private const string ManagerPath = "Assets/Scripts/Systems/WeaponEquipManager.cs";
        private const string CombatPath = "Assets/Scripts/Systems/PlayerCombat.cs";

        private static System.Func<int, float> Indexer(float[] arr) => i => arr[i];
        private static string Read(string p) => System.IO.File.ReadAllText(p);

        // 근소 차 합성 cross 프로필 — 끝 5슬라이스 최대 단면 −쪽 0.30 vs +쪽 0.24(비 1.25 < 1.5 → 폴백 진입),
        // 전체 최대 단면(가드)은 T0.475 인근. 칼날 테이퍼는 −쪽으로 완만히 발달.
        private static float[] NearTieProfile() => new float[]
        {
            0.30f, 0.26f, 0.22f, 0.20f, 0.19f,          // s0~4  (−쪽 끝 0.30)
            0.18f, 0.20f, 0.24f, 0.26f, 0.26f,          // s5~9
            0.24f, 0.22f, 0.20f, 0.20f, 0.22f,          // s10~14
            0.20f, 0.19f, 0.20f, 0.21f, 0.24f,          // s15~19 (+쪽 끝 0.24)
        };

        [Test]
        public void NearTieFallback_MirrorInvariant_SamePhysicalEnd_237()
        {
            float[] src = NearTieProfile();
            var mirrored = new float[Slices];
            for (int i = 0; i < Slices; i++) mirrored[i] = src[Slices - 1 - i];

            // 폴백 진입 전제 단언 — 끝 5슬라이스 최대 단면 비 < 1.5(1차 판정 미트리거).
            float endMinus = 0f, endPlus = 0f;
            for (int s = 0; s < 5; s++) endMinus = System.Math.Max(endMinus, src[s]);
            for (int s = Slices - 5; s < Slices; s++) endPlus = System.Math.Max(endPlus, src[s]);
            float wideEnd = System.Math.Max(endMinus, endPlus);
            float narrowEnd = System.Math.Min(endMinus, endPlus);
            Assert.That(wideEnd, Is.LessThan(narrowEnd * 1.5f),
                "전제 — 끝 단면 비 0.30/0.24 ≈1.25 < 1.5 → 폴백 경로 진입.");

            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(src), Slices, out int tipEndO, out float gripTO);
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(mirrored), Slices, out int tipEndM, out float gripTM);

            Assert.AreEqual(-1, tipEndO,
                "[237차] 근소 차 폴백 — 끝 5슬라이스 최대 단면이 넓은 쪽(−쪽 0.30) = 칼끝.");
            Assert.AreEqual(-tipEndO, tipEndM,
                "[237차] 폴백 미러 불변 — X미러 입력도 동일 물리 끝을 지칭(부호 반전 쌍).");
            Assert.That(gripTO + gripTM, Is.EqualTo(1f).Within(0.01f),
                "[237차] 폴백 그립 거울 쌍 — 합 1: X미러에서도 동일 물리 그립점.");
        }

        [Test]
        public void SourcePins_GripFlipAutoCorrection_237()
        {
            string mgr = Read(ManagerPath);

            // 자동 교정 훅 존재 — 재판정 로그 문자열 단일 소스.
            Assert.That(mgr, Does.Contain("그립 뒤집힘 자동 교정 — 재판정=정상"),
                "[237차] 그립 뒤집힘 자동 교정 훅 부재 — 팁-끝 진단 뒤집힘 확정 시 교정 없음 계약 잔존.");
            Assert.That(mgr, Does.Contain("ComputeWeaponDataGrip(weapon, handBone, pose, out var tipFixed, true)"),
                "[237차] 자동 교정 재판정 경로(tipEnd 반전 재정렬) 미배선.");

            // 교정 1회 가드 존재 — 장착당 시도 1회 한정(무한루프 금지).
            Assert.That(mgr, Does.Contain("_gripFlipCorrectAttempted"),
                "[237차] 교정 시도 가드 필드 부재 — 장착당 1회 한정 계약 미보장.");

            // 판정 단일화 헬퍼 — 최초 판정/재판정 동일 기준.
            Assert.That(mgr, Does.Contain("static bool IsTipFarFromHand("),
                "[237차] 팁-끝 재판정 공용 헬퍼 부재.");
        }

        [Test]
        public void SourcePins_BowIdleEntryPath_237()
        {
            string driver = Read(DriverPath);
            string mgr = Read(ManagerPath);

            // HumanoidClipDriver — 활 장착 통지 수신 + BowIdle 블렌드 진입.
            Assert.That(driver, Does.Contain("public void NotifyWeaponEquipped(WeaponType type)"),
                "[237차] HumanoidClipDriver.NotifyWeaponEquipped 부재 — 활 장착 통지 수신 경로 없음.");
            Assert.That(driver, Does.Contain("CrossFade(\"BowIdle\""),
                "[237차] BowIdle 블렌드 진입 없음 — 활 겨냥 대기 애니 런타임 미재생.");
            Assert.That(driver, Does.Contain("CrossFade(\"Idle\""),
                "[237차] 활 스탠스 해제 Idle 복귀 없음.");
            Assert.That(driver, Does.Contain("public const float BowDrawHoldFreezeNorm = 0.5f;"),
                "[237차] 활 드로 홀드 프리즈 정규화 상수 부재 — 좌클릭 홀드 당김 포즈 유지 계약.");

            // WeaponEquipManager — 장착 완료 지점의 드라이버 통지.
            Assert.That(mgr, Does.Contain("clipDriver?.NotifyWeaponEquipped(type)"),
                "[237차] WeaponEquipManager의 드라이버 통지 부재 — Equip 완료 후 애니 진입 미발화.");
        }

        [Test]
        public void SourcePins_PlayerCombat_NoNewTokenLeak_237()
        {
            // [237차] PlayerCombat 무수정 계약 — 신규 토큰이 유입되면 타 서브 소관 파일 침입.
            string src = Read(CombatPath);
            Assert.That(src, Does.Not.Contain("NotifyWeaponEquipped"),
                "[237차] PlayerCombat에 활 통지 토큰 유입 — 본 라운드 범위 위반(WeaponEquipManager 전담).");
            Assert.That(src, Does.Not.Contain("_bowDrawHoldActive"),
                "[237차] PlayerCombat에 드로 홀드 플래그 유입 — 홀드 해제는 마우스 isPressed 자동 설계.");
            Assert.That(src, Does.Not.Contain("BowDrawHoldFreezeNorm"),
                "[237차] PlayerCombat에 프리즈 상수 참조 유입 — 프리즈는 드라이버 자체 완결.");
            Assert.That(src, Does.Not.Contain("_gripFlipCorrectAttempted"),
                "[237차] PlayerCombat에 교정 가드 토큰 유입 — 그립 교정은 WeaponEquipManager 전담.");
        }
    }
}
