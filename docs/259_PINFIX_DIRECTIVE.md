# [259차] 핀 갱신 지시서 — 구현 서브에이전트(2차)

> QA 보고(TestOutput/qa259-editmode-results.xml, 2026-12-06 09:37 런)에서 확정된 신규 실패 3건의 핀 갱신만 수행.
> 정책: `docs/AGENT_DELEGATION_POLICY.md`. 커밋/add 금지. 로직 무변경 — 핀(어서션 문자열·화이트리스트)만 갱신.

## 범위 파일(이 2개만 수정)
1. `Assets/Scripts/Tests/EditMode/CraftBenchStorageCellFigma242Tests.cs`
2. `Assets/Scripts/Tests/EditMode/PlayerCastleInteriorCollisionAndKitchenTests.cs`

## 핀 갱신 내용 (QA 특정 위치 근거)

### 1) CraftBenchStorageCellFigma242Tests.cs 102~103행
- 테스트: `UTKSlot_ApplyFigmaSlotGeometry_IsOptInOnlyVocabulary`
- 내용: UTKSlot opt-in 호출부 화이트리스트 핀 — 기대 4파일 → **6파일**로 갱신 (`AlchemyCraftingPanelUTK.cs`·`WeaponCraftingPanelUTK.cs` 추가 — [259차] 근거 주석 병기).
- 파일명 실측 후 정확한 기존 핀 형식(배열/리터럴)을 그대로 유지하며 추가.

### 2) PlayerCastleInteriorCollisionAndKitchenTests.cs 166·174행
- 테스트: `PlayerCastleBedAndAlchemyStation_AreAttachedAndRouteToTheirToolkitWindows`
- 내용: "Alchemy station must route the Toolkit path to AlchemyBenchUTK." 핀 → **AlchemyCraftingPanelUTK**로 갱신(메시지+어서션 쌍, [259차 §4] 승계 근거 주석).

### 3) PlayerCastleInteriorCollisionAndKitchenTests.cs 119·124행
- 테스트: `Workbench_UsesEInputAndRoutesEquipmentCraftingToWeaponForge`
- 내용: "…must open the equipment WeaponForgeUTK." 핀 → **WeaponCraftingPanelUTK**로 갱신(메시지+어서션 쌍, [259차 §4] 승계 근거 주석).

## 검증
- `cd /mnt/c/Unity/code && bash compile_test.sh` → compile.log `grep -c "error CS"` = 0 (후속 오류 소멸 재확인까지).
- 범위 밖 에러는 수리 금지·보고.

## 산출물
1. 수정 파일 경로 + diff 요약
2. 컴파일 증거(compile.log 경로+error CS 수)
3. 범위 준수 선언
4. 한국어 보고
