# [262차] 구현 지시서 PINS — 6건 기능 계약 소스핀 1파일 (컴파일 금지)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지(부모 배치)**.
> 신규 1파일: `Assets/Scripts/Tests/EditMode/Round262ContractsTests.cs`(+.meta — 수기 32hex guid 하이픈 금지, 충돌 검증) — 소스스캔 방식(CookingWindowFigmaPhase4Tests 선례). 스펙: docs/262_ROUND_SPEC.md.

## 핀 목록(262차 6건 — 소스 부분문자열, 각 [262차] 마커 근거)
1. 쇼크웨이브: ShockwaveRingFX에 VFX 프리팹 로드/스폰 경로 존재(`Resources/FX/Shockwaves` 또는 로드 메서드명) + LootSpawnFX의 `TrySpawnLootGoldShockwave` 호출 + 절차 폴백 잔존(SpawnGoldRing 존속 — 폴백 계약)
2. 걸음 링: `SpawnMoveTrailDust` 시그니처/TrailDust 상수 불변(CombatFxMoveRingPhaseFTests 계약 문자열 유지)+프리팹 우선 분기 존재
3. 홀로그램: ConstructionHologram `ApplyHologramToCompletedBuilding` 존재 + `[262차][HoloPersist]` 마커
4. 그립: WeaponEquipManager `desiredWorld = hand - elbow` 근거 주석/식 존재 + `[262차][Grip]` 마커
5. 저장고 필터 제거: Alchemy/Weapon/Cooking 3파일에 `IsAlchemyIngredient`/`IsWeaponMat`류(정확 식별자는 소스에서) **RefreshStoragePanel 경로에서 미사용**(Does.Not.Contain — 단, PlaceIngredient 게이트 내 사용은 존속이므로 문자열 존재 자체는 금지 아님 — RefreshStoragePanel 메서드 범위에서만 부재 검증. 구현 난도 높으면: 필터 제거 후의 신규 코드 라인(예: 전 아이템 순회 주석/마커)을 긍정 핀으로)
6. 룰렛 fit-scale: DailyRouletteUTK `style.scale = new Scale(` + `(루트 높이)/WinH` 산식 식별자 + [262차] 마커
7. 카운트 배지: CraftBenchBaseUTK `SetCount(entry.count.ToString())` + TierColorFor 호출 존재
- NUnit 함정 주의: 제약식‖bool 혼용 금지(261차 CS0019), Within은 EqualTo 계열만.

## 산출물
파일 경로 / 테스트 명세(핀 목록+건수) / 컴파일 미실행 명시 / 범위 준수 선언. 한국어.
