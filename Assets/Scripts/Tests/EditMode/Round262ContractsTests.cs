using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [262차] 6건 기능 계약 소스핀 1파일 — docs/262_ROUND_SPEC.md 기준(docs/262_IMPL_PINS.md 지시).
    /// 소스 스캔 방식(문자열 계약 — CookingWindowFigmaPhase4Tests 선례, ArmorAlign261Tests 조립).
    /// 컴파일/실행 금지(부모 배치 — compile_test.sh 부모 전담). 커밋/add 금지(구현 서브 정책).
    /// NUnit 함정 준수: 제약식‖bool 혼용 금지(261차 CS0019), Within은 EqualTo 계열만 — 본 파일은 문자열/인덱스 계약만 사용.
    /// 핀 목록(7핀 = 6건 기능): ①쇼크웨이브 ②걸음 링 ③홀로그램 유지 ④검 그립 반전 ⑤저장고 필터 제거 ⑥룰렛 fit-scale ⑦카운트 배지.
    /// </summary>
    public class Round262ContractsTests
    {
        private static string Read(string path) => System.IO.File.ReadAllText(path);

        /// <summary>ExtractMethod(ArrowAimTrackedCameraTests/BowAimAlignmentTests 선례) — 시그니처부터 균형 중괄호 끝까지 발췌.</summary>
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

        // ===== Pin1 — 쇼크웨이브: ShockwaveRingFX 팩 VFX 프리팹 로드/스폰 + LootSpawnFX 배선 + 절차 폴백 잔존 =====
        [Test]
        public void Pin1_ShockwaveVfxPrefabLoadSpawnAndLootFallback()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            Assert.That(fx, Does.Contain("LoadShockwavePrefab"),
                "[262차] 팩 VFX 프리팹 로드 메서드 존재(로드 실패 경고 1회 — 폴백 계약).");
            Assert.That(fx, Does.Contain("FX/Shockwaves/VFX_Shockwave_04_Yellow_1s"),
                "전리품 골드 팩 프리팹 Resources 경로(Assets/Resources/FX/Shockwaves guid 유지 이동 계약).");
            Assert.That(fx, Does.Contain("SpawnShockwavePrefab"),
                "팩 VFX 프리팹 스폰 경로 존재(전 PS 명시 재생 + loop 강제 해제 + 자가 파괴).");

            string loot = Read("Assets/Scripts/Systems/LootSpawnFX.cs");
            Assert.That(loot, Does.Contain("ShockwaveRingFX.TrySpawnLootGoldShockwave"),
                "LootSpawnFX → 팩 쇼크웨이브 1회 스폰 호출 배선([262차 Phase A]).");
            int iGate = loot.IndexOf("if (!ShockwaveRingFX.TrySpawnLootGoldShockwave(position))");
            Assert.That(iGate, Is.GreaterThanOrEqualTo(0),
                "팩 스폰 실패 게이트 존재 — 폴백 분기 진입점.");
            string fallback = loot.Substring(iGate, System.Math.Min(400, loot.Length - iGate));
            Assert.That(fallback, Does.Contain("SpawnGoldRing(position, 0.8f"),
                "절차 폴백 잔존 — SpawnGoldRing 트리플 캐스케이드(0.8/1.4/2.2m)가 실패 게이트 내부에 존속(46차 에셋-only 계약 존중).");
        }

        // ===== Pin2 — 걸음 링: SpawnMoveTrailDust 시그니처/TrailDust 상수 불변 + 프리팹 우선 분기 존재 =====
        [Test]
        public void Pin2_MoveTrailDustSignatureConstantsAndPrefabFirstBranch()
        {
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            Assert.That(fx, Does.Contain("public static void SpawnMoveTrailDust(Vector3 groundPos)"),
                "시그니처 불변 — CombatFxMoveRingPhaseFTests 계약 문자열 유지(무번호 19-F1).");
            Assert.That(fx, Does.Contain("TrailDustRadius = 0.55f"),
                "TrailDust 상수 불변 — 반지름 0.55m(발밑 미세 먼지 계약).");
            Assert.That(fx, Does.Contain("TrailDustDuration = 0.9f"),
                "TrailDust 상수 불변 — 지속 0.9s.");
            Assert.That(fx, Does.Contain("TrailDustColor = new Color(0.78f, 0.72f, 0.62f, 0.30f)"),
                "TrailDust 상수 불변 — 흙색 먼지(25-IN1 날씨 틴트 경유 원형 유지).");

            string body = ExtractMethod(fx, "public static void SpawnMoveTrailDust(Vector3 groundPos)");
            Assert.That(body, Does.Contain("LoadShockwavePrefab(FootstepShockwavePrefabPath"),
                "프리팹 우선 분기 존재 — 팩 프리팹(Teal) 우선 로드.");
            Assert.That(body, Does.Contain("if (SpawnShockwavePrefab(prefab, groundPos, tintWhite: true)) return;"),
                "프리팹 스폰 성공 시 절차 링 생략(우선 분기 — FX 종류만 교체).");
            Assert.That(body, Does.Contain("Spawn(groundPos, TrailDustRadius"),
                "폴백 — 로드 실패 시 기존 절차 링 존속(경고 1회).");
        }

        // ===== Pin3 — 홀로그램: ConstructionHologram ApplyHologramToCompletedBuilding + [262차][HoloPersist] 마커 =====
        [Test]
        public void Pin3_HologramPersistMarkerAndCompletedBuildingApply()
        {
            string src = Read("Assets/Scripts/Systems/ConstructionHologram.cs");
            int iDef = src.IndexOf("private void ApplyHologramToCompletedBuilding(ConfirmedRecord record, ConstructionManager.StructureEntry entry)");
            Assert.That(iDef, Is.GreaterThanOrEqualTo(0),
                "완성 건물 홀로그램 적용 메서드 정의 존재(배치 완성 건물이 홀로그램 형태로 잔존).");
            Assert.That(src.IndexOf("[262차][HoloPersist]"), Is.GreaterThan(iDef),
                "[262차][HoloPersist] 마커가 적용 메서드 본문 내부(적용 지점에서 발화 — 유지 렌더러 수 로그).");
            Assert.That(src, Does.Contain("ApplyHologramToCompletedBuilding(record, entry);"),
                "완성 이벤트 경로에서 홀로그램 유지 적용 호출 배선.");
        }

        // ===== Pin4 — 그립: WeaponEquipManager desiredWorld = hand - elbow 근거 주석/식 + [262차][Grip] 마커 =====
        [Test]
        public void Pin4_GripHandMinusElbowAndMarker()
        {
            string src = Read("Assets/Scripts/Systems/WeaponEquipManager.cs");
            Assert.That(src, Does.Contain("[262차][Grip]"),
                "[262차][Grip] 마커 존재 — 검 팁 방향 실측 로그(칼날 바깥 방향 Play 검증 가능).");
            Assert.That(src, Does.Contain("(handBone.position - elbow.position).normalized"),
                "desiredWorld = hand - elbow 근거 식 — 손−팔꿈치 방향(=팔뚝 반대)으로 칼날 반전.");
            Assert.That(src, Does.Contain("팔뚝 반대 방향으로 반전"),
                "근거 주석 존재 — elbow 방향(손→팔뚝)은 몸 쪽이므로 반전(그립 회전 180° 역전 해소) 근거 기록.");
        }

        // ===== Pin5 — 저장고 필터 제거: Alchemy/Weapon/Cooking 3파일 RefreshStoragePanel 범위에서 재료 필터 미사용 =====
        [Test]
        public void Pin5_StoragePanelRefresh_AllItemsNoIngredientFilter()
        {
            // RefreshStoragePanel 메서드 범위에서만 부재 검증(Does.Not.Contain) —
            // PlaceIngredient 배치 게이트 내 사용은 존속이므로 문자열 존재 자체는 금지 아님(지시서 단서 조항).
            string alch = Read("Assets/Scripts/UI/Toolkit/AlchemyCraftingPanelUTK.cs");
            string alchBody = ExtractMethod(alch, "private void RefreshStoragePanel()");
            Assert.That(alchBody, Does.Not.Contain("IsAlchemyIngredient"),
                "[262차 Phase D] 연금 저장고 갱신 경로에서 재료 필터 미사용(전 아이템 표시 — 음식/장비/약물 포함).");
            Assert.That(alchBody, Does.Contain("[262차 Phase D] 재료 전용 필터 제거"),
                "전 아이템 순회 전환 근거 마커(긍정 핀).");
            Assert.That(alch, Does.Contain("IsAlchemyIngredient"),
                "필터 식별자 자체는 존속 허용 — PlaceIngredient 배치 게이트 전용.");

            string wpn = Read("Assets/Scripts/UI/Toolkit/WeaponCraftingPanelUTK.cs");
            string wpnBody = ExtractMethod(wpn, "private void RefreshStoragePanel()");
            Assert.That(wpnBody, Does.Not.Contain("IsWeaponIngredient"),
                "[262차 Phase D] 무기 저장고 갱신 경로에서 재료 필터 미사용(무기/장비 포함 전 아이템 표시).");
            Assert.That(wpnBody, Does.Contain("[262차 Phase D] 재료 전용 필터 제거"),
                "전 아이템 순회 전환 근거 마커(긍정 핀).");
            Assert.That(wpn, Does.Contain("IsWeaponIngredient"),
                "필터 식별자 자체는 존속 허용 — PlaceIngredient 배치 게이트 전용.");

            string cook = Read("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            string cookBody = ExtractMethod(cook, "private void RefreshStoragePanel()");
            Assert.That(cookBody, Does.Not.Contain("IsCookingIngredient"),
                "[262차 Phase D] 요리 저장고 갱신 경로에서 재료 필터 미사용(요리 결과 포함 전 아이템 표시).");
            Assert.That(cookBody, Does.Contain("[262차 Phase D] 재료 전용 필터 제거"),
                "전 아이템 순회 전환 근거 마커(긍정 핀).");
            Assert.That(cook, Does.Contain("IsCookingIngredient"),
                "필터 식별자 자체는 존속 허용 — RefreshIngredientGrid 재료 그리드 전용.");
        }

        // ===== Pin6 — 룰렛 fit-scale: DailyRouletteUTK style.scale 적용 + (루트 높이)/WinH 산식 + [262차] 마커 =====
        [Test]
        public void Pin6_RouletteFitScaleStyleAndFormula()
        {
            string src = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(src, Does.Contain("private const float WinW = 498f"),
                "WinW 상수 불변 — 비율 유지 계약(내부 배치 무변경, 스케일만).");
            Assert.That(src, Does.Contain("private const float WinH = 757f"),
                "WinH 상수 불변 — 세로 짤림 수리는 스케일로만(349:99 진실원 불변).");
            string showBody = ExtractMethod(src, "public override void Show()");
            Assert.That(showBody, Does.Contain("style.scale = new Scale("),
                "UIElements style.scale 적용 — 개방 시 창 루트 등가 스케일.");
            Assert.That(showBody, Does.Contain("(rh - 40f) / WinH"),
                "fit 산식 식별자 — min(1, (루트 가용 높이 − 마진 40)/WinH) 비율 유지 등가 스케일.");
            Assert.That(showBody, Does.Contain("[262차 Phase E] fit-scale"),
                "[262차] 근거 마커 존재(개방 시점 1회 계약 — 폴링 리스케일 불요).");
        }

        // ===== Pin7 — 카운트 배지: CraftBenchBaseUTK SetCount(entry.count.ToString()) + TierColorFor 호출 존재 =====
        [Test]
        public void Pin7_CraftBenchCountBadgeAndTierColor()
        {
            string src = Read("Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs");
            string body = ExtractMethod(src, "private void RefreshStorage()");
            Assert.That(body, Does.Contain("SetCount(entry.count.ToString())"),
                "카운트 배지 string 계약 — 진실원 digest 64:337 Count fs13.2/600 #8B949E = SetCount(string)(구 SetCount(int) 이탈 수리).");
            Assert.That(body, Does.Contain("TierColorFor((int)entry.item.rarity)"),
                "티어스트립 등급색 호출 존재 — TierColorFor(진실원 64:337 스트립 색, 미호출 이탈 수리).");
            Assert.That(body, Does.Contain("[262차 Phase F] 카운트 배지"),
                "[262차 Phase F] 근거 마커 존재.");
        }
    }
}
