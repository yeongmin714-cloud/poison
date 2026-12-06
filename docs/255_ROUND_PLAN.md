# 255차 라운드 계획 — Figma 수정 배선(크래프트·건물배치) + 세이브 UI + 클릭 효과 그리드 한정 + 인벤 아이콘 꽉 참 + 스테이터스 창 정합

> 사용자 요구 5건. 본 문서 = 계획(스펙 원장). 구현은 승인 후 구현/QA 분리 위임(docs/AGENT_DELEGATION_POLICY.md).
> Figma=단일소스 — 진실치는 Phase 0 실측 파일만 인용(재실측·구차 진실치 금지, 68차/251차 규칙).

## Phase 0 — Figma 재실측 (진실치 수집) ⚠ 전제: 사용자가 Figma 데스크톱 앱에서 플러그인 실행 (Ctrl+/ → "talk to figma")
- 감독자(또는 판독 위임)가 `get_document_info` 프레임 전수 → 대상 `get_node_info` 절대좌표/색/폰트/children 회수:
  ①크래프트: 63:5(벤치 글래스)·64:337(저장고 셀)·64:36/64:38(카운트/아이콘) + 벤치 가족 상속 구조 확인
  ②건물배치: 239:683(전초기지 건설 관리 1600×1040)
  ③세이브: 프레임 전수에서 신규/수정 저장 프레임 검출(250차 수면 패널 227:262의 세이브 섹션 포함)
  ④스테이터스: 83:4(캐릭터 스테이터스 패널)·84:4(조합)·84:73
- 산출: 기존 코드 상수 vs 신규 Figma 값 diff 표 → `docs/figma_gap_255/truth-values.md` (유일 진실원) 기록 + 사용자 보고.
- 판정 규칙: 차이 0 = "정합, 수정 0"으로 보고(추측 수리 금지 — 185차 선례).

## Phase 1 — 크래프트 + 건물배치 배선 (Phase 0 diff 기반)
- CraftBenchBaseUTK.cs 진실원 상수 갱신(64:337/64:36/64:38/63:5) → 상속 창(CraftingWindowUTK/AlchemyBenchUTK/CookingBenchUTK) 전파 확인.
- ConstructionWindowUTK.cs 239:683 진실치 갱신 배선(2981행 — offset 스코프 리딩 지시).
- ⚠ 충돌 정합: 253차 그리드 수리(30셀 6행·말행 절단)와 Figma 신규 기하가 다르면 **Figma가 진실**(사용자 수정) — 수식 재정합 + CraftBenchStorageCellFigma242Tests/CraftBenchStorageGridGeometry253Tests 핀 갱신(계약 진화 근거: 사용자 Figma 수정).
- 신규/갱신 계약테스트 + focused 런.

## Phase 2 — 세이브 UI 배선
- 현황(실측): SleepPanelUTK의 세이브 섹션(⑥ (24,564) 576×403, 수동 저장 슬롯 5개)은 구현 완료 + UTKWireUp.cs:41 `SleepPanelUTK.Open(bed)` 배선 완료. "안 뜸"의 유력 원인 = 개방 경로(침대 상호작용→잠자기=**E키**) — 키보드단절(248~249차 미해결) 잔존 가능성.
- 조치: ①개방 경로 진단 로그 선심(잠자기 체인 3종 마커 — 250차 정위법: `[InteractionPanelUTK] 잠자기`/`[UTKWire] 침대 → SleepPanelUTK`/개방) → 다음 Play에서 국소화. ②**ESC 메뉴 "세이브" 버튼 추가**(불러오기 314:8 짝) — 키보드 무관 직접 개방 경로. Figma에 세이브 전용 프레임이 있으면(Phase 0 판정) 그 정합, 없으면 SleepPanelUTK 세이브 섹션 토큰 근사+Δ 주석. ③SaveManager 슬롯 바인딩 검증(수동 슬롯 5개 → SaveManager).

## Phase 3 — 클릭 효과 그리드 한정 + 사각박스 제거
- 원인(실측): UTKClickRipple(원형 빛물결)·UTKPressGlow(눌린 요소 경계 플래시 — **사각박스의 정체**) 둘 다 UIRoot TrickleDown 전역 훅(모든 UI 요소) — bootstrap 91~92행.
- 수리: 두 이펙트의 `OnRootPointerDown`에 트리거 게이트 — evt.target이 **그리드 슬롯 요소(UTKSlot 계열/셀 클래스)**일 때만 발화, 그 외(창/패널/버튼/빈 화면) 무시. 사각박스(경계 플래시)는 비슬롯에서 소멸.
- 유지: bootstrap 부착·시각 전용 오버레이(클릭 흡수 없음)·기존 상수/핀 계약. 계약테스트 갱신(트리거 게이트 소스핀).

## Phase 4 — 인벤 아이콘 그리드 꽉 참
- 대상 전수(구현 중 grep 확정): ApplyFigmaSlotGeometry 사용 창(InventoryWindowUTK 38.4²·CookingWindowUTK·CraftBenchBaseUTK) + 자체 슬롯 sizing 창(WarehouseWindowUTK) + 기타 슬롯 그리드.
- 규칙: **아이콘 = 셀 꽉 참(소 인셋)** — 사용자 명시 지시가 새 계약(Figma 단일소스의 사용자 지시 예외). 단 Phase 0에서 크래프트 관련 Figma 아이콘 값이 바뀌었으면 그 값 우선(동일 수정 의도 조정).
- 계약테스트: 기존 슬롯 지오메트리 핀 갱신 + 신규 "꽉 참" 계약.

## Phase 5 — 플레이어 스테이터스 창 정합·가독성 (StatusWindowUTK 1765행)
- Figma 83:4/84:4 재실측 vs 현행 배치/폰트/컬러 diff → 수리. 가독성 우선 판정 항목: 폰트 크기/대비/행간/섹션 간격.
- 대형 파일 — 위임 지시에 offset 스코프 리딩 + 판독 블록 앵커 명시.

## 공통 게이트
- 각 Phase 구현/QA 분리 위임. 컴파일 error CS=0 + EditMode 전수 baseline(19건) 1:1 + 신규 실패 0.
- Play/커밋은 별도 승인. Phase 0 진실치 diff 표를 사용자에게 보고 후 배선 진행(계획 승인 1회로 전 Phase 진행).
- 253+254차 미커밋 산출물 보호(범위 충돌 파일 편집 시 사전 확인).
