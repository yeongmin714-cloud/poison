# [262차] 구현 지시서 B — 크래프트 결과 재료가방 + 룰렛 fit-scale + 재료그리드 내부 정합 (컴파일 금지)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지(부모 배치)**. 스펙: docs/262_ROUND_SPEC.md.
> 효율 계약: 소스 판독은 대상 지점만. 총 호출 예산 ~40회.

## Phase D — 크래프트 결과 → 재료가방 표시
**범위**: `Assets/Scripts/Core/CraftingHelper.cs` + 벤치 저장고 데이터 소유(특정 필요) + 저장고 그리드 표시부(CraftBenchBaseUTK 계열).
1. 데이터 소유 특정: `grep -rn "StorageItem\|저장고\|보유재료\|benchItem" Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs | head -15` + CraftBench/CookingBench 시스템 클래스 — 저장고 아이템 리스트의 진실 소유자 판독.
2. 수리: 제작 성공(CraftAlchemy 167행/CraftWeapon 252행/Cook 결과 경로 — 소스 확인) 시 **결과 아이템을 벤치 저장고에 적재**해 재료가방 그리드에 뜨게 함.
   - **이중 지급 방지**: 플레이어 인벤 AddItem(167/252행)과 병행하면 중복 — 귀속을 어디로 바꿀지는 기존 게임 플로우 존중: **플레이어 인벤 귀속 유지 + 저장고 표시가 별도 목적(보관)이면 저장고만 추가가 아니라 귀속 변경이 정답인지 판단 필요**. 사용자 요구 원문: "합성 완료시 재료가방에 만들어진 아이템이 뜰 수 있도록" — 해석: 제작 결과가 재료가방에 나타나야 함. **정답 = 결과를 벤치 저장고에 적재(인벤 동시 지급 제거)** 로 보되, 인벤 직접 지급이 다른 시스템(퀘스트/통계)과 결합돼 있으면 보고 후 유지+저장고 복제(이중) 대신 저장고 단일로 변경 가능한지 소스 확인. 판단 근거를 보고에 명시.
   - 타입 무관: 저장고 그리드가 재료 전용 필터/타입 제약(음식/장비/약물 미표시)이 있으면 제거 — 전 아이템 표시.
3. 저장고 용량/중복 스택 로직 기존 규약 준용.

## Phase E — 룰렛 창 fit-scale (비율 유지·세로 안 짤림)
**범위**: `Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs` (위젯만 — UTKWindowBase 공용 무변경).
1. 소스 확인: UTKWindowBase 루트 요소 접근 경로(root style) — style.scale 적용 가능 지점(OnRootBuilt/빌드 완료 후).
2. 수리: 개방 시(해상도 인지 가능 지점) `scale = min(1f, (패널 가용 높이 − 마진 40) / WinH)` — `style.scale = new Scale(new Vector3(s, s, 1))`을 창 루트에 적용. **비율 유지(등가 스케일)** — WinW/WinH·내부 배치 상수 무변경. 화면 좌표 계산(737행 left)이 스케일 후에도 중앙 정렬 유지되는지 확인(left 계산은 스케일 전 크기 기준이라 스케일과 무관하게 중앙 유지 — 확인 후 보고).
3. 해상도 변화 대응은 개방 시점 계산이면 충분(모달 1회성) — 폴링 리스케일 불요(최소 변경).
4. 기존 진실원(349:99 진실원장 비율) 불변 — 스케일만 적용.

## Phase F — 재료그리드 셀 내부 피그마 정합
**범위**: `CraftBenchBaseUTK.cs`(셀 내부 상수/구현) + `AlchemyCraftingPanelUTK.cs`/`WeaponCraftingPanelUTK.cs` 재료가방 그리드 — 필요 시 CookingWindowUTK 대조.
**진실원**: ①CraftBenchStorageCellFigma242Tests 핀 전문(셀 r9.6·fill #21262D@0.60·stroke #30363D@0.50 1.2px·아이콘 81.6² 인셋0·카운트 박스 right7.6/bottom4.6/h17) ②docs/figma_truth_259/digest_64_337.txt·digest_63_5.txt의 저장고 셀 값(grep "Storage\|81.6\|60.8" 등) ③CraftingWindowFigma315Tests(StoragePanel 구조).
1. 감사: 그리드 셀 내부 4요소(프레임/아이콘 박스/카운트 배지/티어스트립) × 대상 그리드(벤치+신규 2패널) 전수 대조 — 진실원 대비 이탈 목록화(좌표/색/폰트).
2. 수리: 이탈분만 수정(진실원 값 그대로). **이탈 0이면 무수리 — "이탈 없음" 정직 보고**(항목별 실측값 표 첨부).
3. 핀 파손 시 같은 턴 갱신(핀만).

## 산출물(필수)
파일 경로+diff 요약 / Phase D 귀속 판단 근거 / Phase E 스케일 공식+적용 지점 / Phase F 감사 표(항목×그리드×진실값×실측값×판정) / 컴파일 미실행 명시 / 범위 준수 선언. 한국어.
