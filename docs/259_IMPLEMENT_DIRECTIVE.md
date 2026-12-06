# [259차] 잔여 구현 지시서 — 구현 서브에이전트용

> 감독자 실측 기반(2026-12-06). 상위 스펙: `docs/259_CRAFT_PANEL_SPEC.md`(전문 판독 필수).
> 정책: `docs/AGENT_DELEGATION_POLICY.md` 준수. 커밋/add 금지. 범위 외 파일 수정 금지.

## 범위 파일(화이트리스트 — 이 목록만 수정 가능)
1. `Assets/Scripts/UI/Toolkit/WeaponCraftingPanelUTK.cs`
2. `Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs`
3. `Assets/Scripts/UI/AlchemyStation.cs`
4. `Assets/Scripts/UI/CraftingStation.cs`
5. `Assets/Scripts/UI/TerritoryCraftingStation.cs`
6. `Assets/Scripts/UI/Toolkit/AlchemyBenchUTK.cs` (폐기 주석만)
7. `Assets/Scripts/UI/Toolkit/WeaponForgeUTK.cs` (폐기 주석만)
8. `Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs` (폐기 주석만)
9. `Assets/Scripts/Tests/EditMode/CraftingPanelFigma259Tests.cs` (신규)
10. (핀 충돌 시에만) 배선/폐기로 파인된 기존 테스트 파일 — 핀 갱신만, 로직 무변경, 보고에 열거

**수정 금지**: AlchemyCraftingPanelUTK.cs(완성·타입일치 확인됨), CookingWindowUTK.cs, UTKWindowBase.cs, 기타 공용 코드.

## Task 1 — WeaponCraftingPanelUTK.cs 잔여 중복 제거
1087~1103행의 두 번째 `private static bool MatchesFilter(WeaponRecipeRow row, RecipeTab tab)` 정의 + 그 doc comment(1087~1089행)를 삭제.
- 두 번째 정의는 물약 패널 복사 잔여물: `RecipeTab.Drug`·`row.IsDrug`·`row.Effect` 참조 — 이 파일의 enum은 `{All, Weapon, Armor, Tool}`(128행), `WeaponRecipeRow`에는 IsDrug/Effect 필드 없음(132~141행) → CS0117/CS1061.
- 첫 번째 정의(1071~1085행, 판정텍스트=ResultId+ResultName)가 올바른 버전 — 헤더 21행 계약과 일치. 절대 건드리지 마.
- 삭제 후 `grep -c "private static bool MatchesFilter"` = 1 확인.

## Task 2 — 배선 교체 5곳
- `ConstructionWindowUTK.cs` 256행: `case "forge": CraftingWindowUTK.Open(); break;` → `case "forge": WeaponCraftingPanelUTK.Open(); break;`
- `ConstructionWindowUTK.cs` 258행: `case "alchemy_facility": AlchemyBenchUTK.Open(); break;` → `case "alchemy_facility": AlchemyCraftingPanelUTK.Open(); break;`
- `AlchemyStation.cs` 101행: `ProjectName.UI.Toolkit.AlchemyBenchUTK.Open();` → `ProjectName.UI.Toolkit.AlchemyCraftingPanelUTK.Open();`
- `CraftingStation.cs` 81행: `ProjectName.UI.Toolkit.WeaponForgeUTK.Open();` → `ProjectName.UI.Toolkit.WeaponCraftingPanelUTK.Open();`
- `TerritoryCraftingStation.cs` 131행: `ProjectName.UI.Toolkit.WeaponForgeUTK.Open();` → `ProjectName.UI.Toolkit.WeaponCraftingPanelUTK.Open();`
- 규칙: UTK 우선 분기의 Open 호출만 교체(구 IMGUI 폴백 경로 유지). 각 교체 라인에 `[259차]` 근거 주석 1개 추가(기존 관행 스타일).

## Task 3 — 폐기 주석 3파일
파일 최상단(1행 위)에 주석 prepend (파일별 승계 대상 맞게):
- AlchemyBenchUTK.cs: `// [259차] 폐기 — Open 호출처 소멸(도달 불가). 파일·기존 테스트 존속(삭제 금지). 승계: AlchemyCraftingPanelUTK(Figma 64:337) — docs/259_CRAFT_PANEL_SPEC.md §4.`
- WeaponForgeUTK.cs: `// [259차] 폐기 — Open 호출처 소멸(도달 불가). 파일·기존 테스트 존속(삭제 금지). 승계: WeaponCraftingPanelUTK(Figma 63:5) — docs/259_CRAFT_PANEL_SPEC.md §4.`
- CraftingWindowUTK.cs: `// [259차] 폐기 — Open 호출처 소멸(도달 불가). 파일·기존 테스트 존속(삭제 금지). 승계: WeaponCraftingPanelUTK(Figma 63:5) — docs/259_CRAFT_PANEL_SPEC.md §4.`

## Task 4 — 사전 핀 스윕(필수, 수리 전 실행)
`grep -rn "AlchemyBenchUTK.Open\|WeaponForgeUTK.Open\|CraftingWindowUTK.Open" Assets/Scripts/Tests/EditMode/`
- 배선을 핀하는 기존 테스트가 있으면 같은 턴에 갱신(핀 갱신만).
- 폐기 주석 prepend가 1행 기준 소스핀 테스트에 영향 없는지 AlchemyBenchUTK/WeaponForgeUTK/CraftingWindowUTK를 Tests에서 grep해 확인.

## Task 5 — 신규 계약테스트 `Assets/Scripts/Tests/EditMode/CraftingPanelFigma259Tests.cs`
소스스캔 방식 — `CookingWindowFigmaPhase4Tests.cs` 선례 정독 후 동일 기법(File.ReadAllText 기반 Contains/Does.Not.Contain).
핀 목록(스펙 진실치 문자열 그대로 — 임의 발명 금지):
1. 양 패널 글래스: #161B22@0.702·r14.4 (CookingWindowUTK 선례 상수/토큰 형태 준용 — 두 신규 파일 각각)
2. 물약 6탭: 전체·공격성·회복성·마약성·정신성·물리성 (폭 70/72.4, fs14.4, 컨테이너 h36.2)
3. 장비 4탭: 전체·무기·장비·도구 (폭 108.6/111, fs15.6, h37.2)
4. 조합 라벨: `연금 레시피 슬롯`(물약) / `조합 레시피 슬롯`(장비)
5. 성공률 라벨: `제조 성공 확률`(물약) / `제작 성공 확률`(장비)
6. 푸터 버튼: `물약 제조하기 (BREW)` / `아이템 제작하기 (CRAFT)`
7. 디테일 헤딩: `물약 성분 및 제조 정보` / `무기 사양 및 제작 정보`
8. 배선 5곳: Task 2 교체 후 문자열 (ConstructionWindowUTK 2케이스 + Station 3곳 — 신규 Open 존재 + 구 Open 부재)
9. 폐기 주석 3파일 존재: `[259차] 폐기` 포함
10. 탭 필터 키워드 부록 문자열: AlchemyCraftingPanelUTK 1115~1119행 5셋 + WeaponCraftingPanelUTK 1056~1058행 3셋 — 파일의 문자열 그대로
- NUnit 함정: `Is.LessThan(x).Within(t)`은 CS1061(258차 실측) — Within은 EqualTo 계열만.

## Task 6 — 컴파일 검증
`cd /mnt/c/Unity/code && bash compile_test.sh`
- 판정: `/mnt/c/Unity/code/compile.log`의 `grep -c "error CS"` = 0 + 래퍼 로그 "completed successfully" 쌍. (래퍼 로그에 CS 상세가 없는 것은 정상 — 실제 진단은 compile.log)
- 실패 시 수리→재런, **후속 오류 소멸 재확인까지**. 범위 밖 파일의 에러면 수리 금지·보고.

## 산출물(증거 표준 — 전부 필수)
1. 수정 파일 전체 경로 목록
2. 파일별 diff 요약(+N/−N)
3. 컴파일 증거: compile.log 경로 + error CS 수
4. 신규 테스트 명세: 경로 + 테스트 항목 목록 + 건수
5. 범위 준수 선언: "범위 외 파일 수정 없음" 또는 "있음: 파일+사유"
6. 한국어 보고
