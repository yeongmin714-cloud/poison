using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [264차c] 병사 쇼크웨이브 화이트화 + 패링 지면 링 3박 → 쇼크웨이브 에셋 교체 소스핀 1파일.
    /// 소스 스캔 방식(문자열 계약 — Round262ContractsTests 선례, ExtractMethod 조립).
    /// 컴파일/실행 금지(부모 배치 — compile_test.sh 부모 전담). 커밋/add 금지(구현 서브 정책).
    /// NUnit 함정 준수: 제약식‖bool 혼용 금지(261차 CS0019) — 문자열/인덱스 계약만 사용.
    /// 핀 목록: ①걸음 링 화이트 틴트 ②패링 쇼크웨이브 스폰+경로 상수+Resources 이동 실측 ③LootGold 무티트 ④패링 3박 교체+아우터 폐기.
    /// </summary>
    public class ShockwaveWhiteTint264Tests
    {
        private static string Read(string path) => System.IO.File.ReadAllText(path);

        /// <summary>ExtractMethod(Round262ContractsTests 선례) — 시그니처부터 균형 중괄호 끝까지 발췌.</summary>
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

        /// <summary>토큰 발생 횟수 카운트(인덱스 계약 — 중복 호출 개수 핀용).</summary>
        private static int CountOccurrences(string source, string token)
        {
            int count = 0;
            int i = 0;
            while ((i = source.IndexOf(token, i, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                i += token.Length;
            }
            return count;
        }

        // ===== 핀0 — guid 유지 이동 실측: Resources 도착 + 원본 팩 경로 소멸(mv — 복사본 금지 계약) =====
        [Test]
        public void Pin0_PrefabGuidPreservingMoveToResources()
        {
            string bigMeta = Read("Assets/Resources/FX/Shockwaves/VFX_Shockwave_06_Teal_Big_1s.prefab.meta");
            Assert.That(bigMeta, Does.Contain("guid: ae8da828e8ec44c4bb37bd7d40075f19"),
                "Big 프리팹 guid 유지 이동 실측(.meta 동반 — 이동 전 실측 guid와 동일).");
            string smallMeta = Read("Assets/Resources/FX/Shockwaves/VFX_Shockwave_06_Teal_Small_1s.prefab.meta");
            Assert.That(smallMeta, Does.Contain("guid: fe6c2dc3396c314459feb931cffa47eb"),
                "Small 프리팹 guid 유지 이동 실측(.meta 동반 — 이동 전 실측 guid와 동일).");

            Assert.That(System.IO.File.Exists("Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/Color Variation/VFX_Shockwave_06_Teal_Big_1s.prefab"), Is.False,
                "원본 팩 경로 Big 소멸 — mv 이동(복사본 생성 금지 — 262차 guid 유지 이동 계약).");
            Assert.That(System.IO.File.Exists("Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/Color Variation/VFX_Shockwave_06_Teal_Small_1s.prefab"), Is.False,
                "원본 팩 경로 Small 소멸 — mv 이동(복사본 생성 금지 계약).");
        }

        // ===== 핀1 — 걸음 링 화이트 틴트: SpawnMoveTrailDust가 tintWhite:true 호출 =====
        [Test]
        public void Pin1_MoveTrailDustCallsTintWhite()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            Assert.That(fx, Does.Contain("static bool SpawnShockwavePrefab(GameObject prefab, Vector3 position, bool tintWhite = false)"),
                "[264차c] SpawnShockwavePrefab tintWhite 옵션 파라미터 추가(기본 false — 기존 호출부 무손상).");

            string body = ExtractMethod(fx, "public static void SpawnMoveTrailDust(Vector3 groundPos)");
            Assert.That(body, Does.Contain("SpawnShockwavePrefab(prefab, groundPos, tintWhite: true)"),
                "[264차c] 걸음 링 화이트 틴트 계약 — 팩에 흰 계열 부재 → 런타임 화이트화(TintWhite).");
            Assert.That(body, Does.Not.Contain("if (SpawnShockwavePrefab(prefab, groundPos))"),
                "구형 무티트 호출 잔존 금지 — tintWhite:true 전환 완료.");
            Assert.That(body, Does.Contain("Spawn(groundPos, TrailDustRadius"),
                "폴백 — 로드 실패 시 기존 절차 링 존속(경고 1회).");
        }

        // ===== 핀2 — 패링 쇼크웨이브: TrySpawnParryShockwave 존재 + Big/Small 경로 상수 + 틴트 배선 =====
        [Test]
        public void Pin2_TrySpawnParryShockwaveAndPathConstants()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            Assert.That(fx, Does.Contain("public static bool TrySpawnParryShockwave(Vector3 groundPos, bool big)"),
                "[264차c] 패링 지면 링 팩 스폰 게이트 존재(big=true=PERFECT/Big, false=GOOD/Small).");
            Assert.That(fx, Does.Contain("internal const string ParryShockwaveBigPath = \"FX/Shockwaves/VFX_Shockwave_06_Teal_Big_1s\";"),
                "Big 경로 상수 — Resources 이동 후 경로(Footstep Teal 1s와 동일 계열).");
            Assert.That(fx, Does.Contain("internal const string ParryShockwaveSmallPath = \"FX/Shockwaves/VFX_Shockwave_06_Teal_Small_1s\";"),
                "Small 경로 상수 — Resources 이동 후 경로.");

            string body = ExtractMethod(fx, "public static bool TrySpawnParryShockwave(Vector3 groundPos, bool big)");
            Assert.That(body, Does.Contain("LoadShockwavePrefab(ParryShockwaveBigPath"),
                "big 분기 — Big 프리팹 지연 로드(캐시/warned 패턴).");
            Assert.That(body, Does.Contain("LoadShockwavePrefab(ParryShockwaveSmallPath"),
                "small 분기 — Small 프리팹 지연 로드(캐시/warned 패턴).");
            Assert.That(body, Does.Contain("SpawnShockwavePrefab(prefab, groundPos, tintWhite: true)"),
                "패링 화이트 틴트 스폰 — 로드 실패(null) 시 false 반환(폴백은 호출부).");
        }

        // ===== 핀3 — LootGold 무티트: Yellow 계약 유지(tintWhite 인자 부재) =====
        [Test]
        public void Pin3_LootGoldCallRemainsUntinted()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            string goldBody = ExtractMethod(fx, "public static bool TrySpawnLootGoldShockwave(Vector3 position)");
            Assert.That(goldBody, Does.Not.Contain("tintWhite"),
                "[264차c] LootGold Yellow 계약 무티트 — 기본 false 2인자 호출 유지(틴트 인자 없음).");
            Assert.That(goldBody, Does.Contain("SpawnShockwavePrefab(prefab, position)"),
                "전리품 골드 스폰 경로 존속(262차 계약).");
        }

        // ===== 핀4 — 패링 3박 교체: 본체/서드 링 TrySpawnParryShockwave 2곳 + PERFECT 아우터 폐기 =====
        [Test]
        public void Pin4_ParryRingReplacedAndOuterRingRetired()
        {
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(CountOccurrences(combat, "ShockwaveRingFX.TrySpawnParryShockwave(groundP"), Is.EqualTo(2),
                "[264차c] 패링 지면 링 교체 핀 — 본체 링 + 서드 링(3박) 2곳에서 TrySpawnParryShockwave 호출.");

            // 본체 링/아우터/트리플 파열은 ParryImpactRoutine(히스톱·슬로우 담당)이 아니라
            //   wave0 원형 링 계열 전담 메서드 SpawnParryImpactElements 본문에 존재(실측) — 그쪽에서 핀.
            string spawnElems = ExtractMethod(combat, "private void SpawnParryImpactElements(ParryGrade grade, Vector3 kbDir, params int[] waves)");
            Assert.That(spawnElems, Does.Not.Contain("3.3f"),
                "[264차c] PERFECT 아우터 링(Spawn 3.3m) 폐기 — 교체 팩 에셋(Big) 자체 1s 확산 애니가 잔광 역할 흡수.");
            Assert.That(spawnElems, Does.Contain("if (!ShockwaveRingFX.TrySpawnParryShockwave(groundP, grade == ParryGrade.Perfect))"),
                "본체 링 교체 게이트 — 실패(false) 시 기존 절차 Spawn 폴백 유지.");
            Assert.That(spawnElems, Does.Contain("StartCoroutine(ParryThirdRingRoutine(groundP))"),
                "3박 리듬 유지 — 서드 링 코루틴 트리거 존속(PERFECT 전용).");

            string third = ExtractMethod(combat, "private System.Collections.IEnumerator ParryThirdRingRoutine(Vector3 groundP)");
            Assert.That(third, Does.Contain("TrySpawnParryShockwave(groundP, true)"),
                "셋째 박 링도 팩 쇼크웨이브(Big, 화이트 틴트) 교체.");
            Assert.That(third, Does.Contain("ShockwaveRingFX.Spawn(groundP, 4.4f"),
                "서드 링 폴백 — 로드 실패 시 기존 절차 Spawn(4.4m) 존속(3박 리듬 유지).");
            Assert.That(third, Does.Contain("WaitForSecondsRealtime(0.12f)"),
                "서드 링 +0.12s unscaled 대기 유지(무번호 36-PI3 — 히트스톱 프리징 중 리듬).");
        }
    }
}
