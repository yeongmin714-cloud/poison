using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [264차c] 병사 쇼크웨이브 화이트화 + 패링 지면 링 3박 → 쇼크웨이브 에셋 교체 소스핀 1파일.
    /// 소스 스캔 방식(문자열 계약 — Round262ContractsTests 선례, ExtractMethod 조립).
    /// 컴파일/실행 금지(부모 배치 — compile_test.sh 부모 전담). 커밋/add 금지(구현 서브 정책).
    /// NUnit 함정 준수: 제약식‖bool 혼용 금지(261차 CS0019) — 문자열/인덱스 계약만 사용.
    /// 핀 목록: ①걸음 링 화이트 틴트 ②패링 쇼크웨이브 스폰+경로 상수+Resources 이동 실측 ③LootGold 무티트 ④패링 3박 교체+아우터 폐기.
    /// [272차] 핀 진화 — ②패링 쇼크웨이브 원본 Teal→White 교체(경로 상수 2건·tintWhite:false 호출형, 틴트 불요).
    /// [273차] 핀 진화 — ①SpawnShockwavePrefab 회전 옵션 ②Vertical 경로 전환+3인자 회전 오버로드
    ///   ④서드 링 철수(존재 핀→철수 핀, [273차 C2/C3] — 세로 파동 전환으로 지면 링 이원화 해소).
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
            // [273차 핀 진화] 회전 옵션 추가 — 세로 파동 LookRotation 배선(기본 null=identity — 기존 호출부 무손상).
            Assert.That(fx, Does.Contain("static bool SpawnShockwavePrefab(GameObject prefab, Vector3 position, bool tintWhite = false, Quaternion? rotation = null)"),
                "[264차c→273차] SpawnShockwavePrefab tintWhite+rotation 옵션 파라미터(기본 false/null — 기존 호출부 무손상).");

            string body = ExtractMethod(fx, "public static void SpawnMoveTrailDust(Vector3 groundPos)");
            Assert.That(body, Does.Contain("SpawnShockwavePrefab(prefab, groundPos, tintWhite: true)"),
                "[264차c] 걸음 링 화이트 틴트 계약 — 팩에 흰 계열 부재 → 런타임 화이트화(TintWhite).");
            Assert.That(body, Does.Not.Contain("if (SpawnShockwavePrefab(prefab, groundPos))"),
                "구형 무티트 호출 잔존 금지 — tintWhite:true 전환 완료.");
            Assert.That(body, Does.Contain("Spawn(groundPos, TrailDustRadius"),
                "폴백 — 로드 실패 시 기존 절차 링 존속(경고 1회).");
        }

        // ===== 핀2 — 패링 쇼크웨이브: TrySpawnParryShockwave 존재 + Big/Small 경로 상수 + 틴트/회전 배선 =====
        [Test]
        public void Pin2_TrySpawnParryShockwaveAndPathConstants()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            // [273차 핀 진화] 2인자 구형 유지(Vector3.forward 위임 — 에디터 프로브/구호출부 무손상) + 3인자 회전 오버로드 추가.
            Assert.That(fx, Does.Contain("public static bool TrySpawnParryShockwave(Vector3 groundPos, bool big)"),
                "[264차c] 패링 지면 링 팩 스폰 게이트 존재(big=true=PERFECT/Big, false=GOOD/Small) — 2인자 구형 유지.");
            Assert.That(fx, Does.Contain("public static bool TrySpawnParryShockwave(Vector3 pos, bool big, Vector3 facingDir)"),
                "[273차 C2] 3인자 회전 오버로드 — facingDir LookRotation 배선(세로 파동 기립).");
            Assert.That(fx, Does.Contain("internal const string ParryShockwaveBigPath = \"FX/Shockwaves/VFX_Shockwave_Vertical_01_White_Big_1s\";"),
                "[273차 C2] Big 경로 상수 — 가로(Flat)→세로(Vertical) 전환(사용자 '방패에서 파동이 퍼져나가듯 세로', C-1 판정 3·4번).");
            Assert.That(fx, Does.Contain("internal const string ParryShockwaveSmallPath = \"FX/Shockwaves/VFX_Shockwave_Vertical_01_White_1s\";"),
                "[273차 C2] Small 경로 상수 — Vertical 전환(Resources 복사, .meta 미동반 — 272차 선례).");
            Assert.That(fx, Does.Not.Contain("ParryShockwaveBigPath = \"FX/Shockwaves/VFX_Shockwave_01_White_Big_1s\""),
                "[273차 C2] 구 Flat 경로 상수 소멸(세로 전환 완료).");

            string body = ExtractMethod(fx, "public static bool TrySpawnParryShockwave(Vector3 pos, bool big, Vector3 facingDir)");
            Assert.That(body, Does.Contain("LoadShockwavePrefab(ParryShockwaveBigPath"),
                "big 분기 — Big 프리팹 지연 로드(캐시/warned 패턴).");
            Assert.That(body, Does.Contain("LoadShockwavePrefab(ParryShockwaveSmallPath"),
                "small 분기 — Small 프리팹 지연 로드(캐시/warned 패턴).");
            Assert.That(body, Does.Contain("SpawnShockwavePrefab(prefab, pos, tintWhite: false, rotation: Quaternion.LookRotation(facingDir))"),
                "[273차 C2] White 원본 틴트 불요 + 회전 배선(LookRotation — 정면 수직 링).");

            string legacy = ExtractMethod(fx, "public static bool TrySpawnParryShockwave(Vector3 groundPos, bool big)");
            Assert.That(legacy, Does.Contain("TrySpawnParryShockwave(groundPos, big, Vector3.forward)"),
                "[273차 C2] 2인자 구형 → 3인자 위임(Vector3.forward 기본 정면 — 기존 무회전 동작 승계).");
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

        // ===== 핀4 — 패링 지면 링: 본체 단일 발화(세로 파동 p·sparkDir) + 서드 링 철수 + 아우터 폐기 승계 =====
        [Test]
        public void Pin4_ParryRingReplacedAndOuterRingRetired()
        {
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            // [273차 핀 진화] [264차c→273차] 본체 링 1곳만(p·sparkDir 3인자) — 서드 링(3박) 철수로 2곳→1곳.
            Assert.That(CountOccurrences(combat, "ShockwaveRingFX.TrySpawnParryShockwave("), Is.EqualTo(1),
                "[273차 C2/C3] 패링 지면 링 발화 1곳(본체) — 서드 링 철수.");

            // 본체 링/아우터/트리플 파열은 ParryImpactRoutine(히스톱·슬로우 담당)이 아니라
            //   wave0 원형 링 계열 전담 메서드 SpawnParryImpactElements 본문에 존재(실측) — 그쪽에서 핀.
            string spawnElems = ExtractMethod(combat, "private void SpawnParryImpactElements(ParryGrade grade, Vector3 kbDir, params int[] waves)");
            Assert.That(spawnElems, Does.Not.Contain("3.3f"),
                "[264차c 승계] PERFECT 아우터 링(Spawn 3.3m) 폐기 유지 — Vertical(Big) 자체 확산 애니가 잔광 흡수.");
            Assert.That(spawnElems, Does.Contain("if (!ShockwaveRingFX.TrySpawnParryShockwave(p, grade == ParryGrade.Perfect, sparkDir))"),
                "[273차 C2] 본체 링 게이트 — 위치 p(접촉점: 공격자 방향 1m + up 0.9)·회전 sparkDir.");
            Assert.That(spawnElems, Does.Contain("ShockwaveRingFX.Spawn(groundP"),
                "[264차c 승계] 절차 폴백 Spawn(groundP...) 존속 — 지면 절차 링(로드 실패 시에만 발화).");
            Assert.That(spawnElems, Does.Not.Contain("ParryThirdRingRoutine"),
                "[273차 C3] 서드 링 코루틴 트리거 철수 — 지면 링 이원화 해소(Vertical 자체 지속 애니 승계).");
            Assert.That(spawnElems, Does.Contain("[273차 C3] 트리플 링 3박 철수"),
                "[273차 C3] 철수 근거 주석 존재 — 이력 추적성.");
            Assert.That(combat, Does.Not.Contain("private System.Collections.IEnumerator ParryThirdRingRoutine"),
                "[273차 C3] 서드 링 루틴 정의 철수(전 파일) — [무번호 36-PI3] 근거 승계.");
        }
    }
}
