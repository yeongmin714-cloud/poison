# 251차 — UI 창 틀어짐 근원 수리 + 요리/장비 크래프트 Figma 정합 (QA GREEN — Play 대기)

**사용자 지시**: "실내씬에서만 그런지 모르겠는데 UI들이 계속 형태를 유지하지 않고 이후에 창이 틀어지는 오류 / 대표적으로 건설배치 UI에서 건설배치후 내부 그리드가 오른쪽으로 이동 / 요리크래프트 재료창도 내부가 피그마와 그리드 정합 안됨 / 장비 크래프트는 피그마 형식이 아니라 제멋대로 — 확인하고 수정계획" → 승인 후 전 Phase 실행.

## 확정 사실 (실측)

1. **패널 비16:9 실측**: PanelSettings refRes=1440×900 vs panelSize=**1440×733**(Editor.log [97차 F4]) — scaleX=0.75 vs scaleY=0.679. 독립스케일(X/Y 각각) 잔존 창은 가로 +10.5% 왜곡·x 비례 우측 밀림. **씬 종속이 아니라 패널 종속** — 16:9에서는 증상 소멸.
2. **독립스케일 라이브 잔존 4파일 확정**(등배수 계약 v3 위반): ItemDescriptionWindowUTK:324(구 ApplyDetail 2-arg)·WarehouseWindowUTK:467(구 ApplyWarehouse 2-arg)·FishingUTK:195·HarvestResultUTK:328(창 통째 Apply).
3. **의도적 정상 분류(수리 제외)**: InteractionPanelUTK ScaleRect 4곳(357/796/855/857)=월드→스크린점 비례 투영(점 매핑은 독립스케일이 정답)·NPCDialoguePanelUTK ComputeBottomCenterLayout(점 투영+크기 고정 raw px — 151차 중앙하단 고정)·InventoryClusterPanelRegions Scale 2메서드=사망코드 후보(프로덕션 호출부 0 — 삭제는 별도 승인).
4. **건설창(ConstructionWindowUTK)**: 자체 ApplyCanvasFit=균일 k(min) 정합 + 내부 전부 고정 absolute(BlueprintBox @(670,30) 고정·목록 카드 420 고정폭) — 정적 드리프트 메커니즘 0건. 오전 Editor.log F3 마커: 루트 (177,13) 전 사이클 불변·k=0.679·기하0→재주입 3회 기록. "배치후 내부 그리드 이동" 보고는 **미재현 — 요소별 감사 마커 신설로 Play 판정 대기**(확정 전 수리 금지 준수).

## 수리 내역

### Phase 1 — 독립스케일 잔존 제거 (다중 창 틀어짐 근원)
- ItemDescriptionWindowUTK 324행 → v3 3-arg(4호출부 전체 v3 일원화)
- WarehouseWindowUTK 467행 → v3 3-arg
- FishingUTK ApplyCanvasBounds → `ApplyDesignSpace(this, _content, frameBounds, root)`(기존 _content가 raw px 배치라 컨테이너 재활용 — 최소 변경)
- HarvestResultUTK → `ApplyDesignSpace(this, Content, (0,0,1920,1080), root)` + 자식 수동 ×k 제거·raw px 복원(31~34차 세로 신장 제거)
- 창 Box 좌표 상수 전부 무변경(16:9 렌더 불변 가드)
- FigmaCanvasLayoutTests: 구 2-arg 단언 → v3 계약(`AssertAppliedDesignSpace` 헬퍼) 갱신

### Phase 2 — 요리 창(CookingWindowUTK) 괴리 12건 수리
진실치: `docs/figma_truth_250/cooking-window-64.md`(루트 64:2 crafting-panel 1920×1080, 334노드 nodes API 전수).
- ④재료 그리드 8건(최우선): 스토리지 셀 fill #21262D@0.6·크롬 스트로크 1.2·r9.6·점유 오버레이 스킨 동일화·아이콘 `ApplyFigmaSlotGeometry(38.4,21.6)`(구 100%)·TierStrip 실데이터·StorageFooter 보더·문구 "가방 적재 중량"
- 셀 스킨 3종(입력/결과)·입력셀 Count 우측정렬(right 7/UpperRight, top 55.2)·Detail 헤더 폭 456→528(64:119)
- 스킵 2건: 코너 데칼(수리방향 미기재)·용량 top Δ5.8(⚠️군) — 최소 변경 원칙
- 테스트: CookingWindowFigmaPhase4Tests 충돌 2건 갱신 + 신규 계약테스트 1건

### Phase 3 — 장비 크래프트(WeaponForgeUTK) 구조 괴리 4건 수리
진실치: `docs/figma_truth_250/weaponforge-63.md`(루트 63:5 crafting-panel, 334노드 전수).
- G1 필터 탭 4개 복원: `RecipeFilters => {"전체","무기","장비","도구"}` override 1줄(MatchesFilter 무기/장비/도구 분기 기완비 — 도달만 해소). 탭 라벨 전부 fw700(G5 동시)
- G2 스토리지 헤더 "재료 가방"/"INGREDIENTS"(63:183/184) — CBB 공유 파일 무수정, WF override만
- G3 Detail/Storage 닫기 버튼 신설(W7 스킨 31.2²·✕·창 Close 경로)
- G4 3패널 코너 데칼 — `UTKTheme.AddCornerDecals` 공용 헬퍼, **inside 모드**(overflow:Hidden 클립 방지 — DynamicEventUTK 선례)
- 마이너: G7 dumbbell=Resources 아이콘 부재→생략 기록·G8 폰트=기존 GeistMono 폴백 체인 유효→불요·G9 표본차 기록만·G6 잉여 요소=폐기 보류(별도 승인)
- 신규 계약테스트: WeaponForgeFigma63StructureTests 6건(탭4/문구/CloseBtn/데칼/Bold/CBB 무변경 핀)

### Phase 0 — 건설창 요소 감사 마커 (로그 전용)
- `LogElementWorldBoundAudit()` — ApplyCanvasFit의 MeasureGeometryAndDefend 직후 호출(정상 판정 조기 return 경로 누락 방지). 마커 `[ConstructionUTK] [250차 요소감사]`: root/content+scale/OverviewCard/BlueprintBox+BlueprintGridRect/목록 상위3 worldBound/scrollOffset 양축/LeftPanel. 개방 즉시+16/120/400ms+폴링 전 경로 기록.

## 검증 (독립 QA)

- 컴파일 error CS **0**(사이클당 3회 게이트 — 서브 산출 CS 9건 부모 일괄 수리: using UnityEngine 누락·StyleLength `.value.value`/StyleFloat `.value` 혼동)
- 전수 EditMode **3073 중 3054 통과 / 19 실패 = 240차 baseline 19건 1:1(신규 0·소멸 0)** — 중간 신규 3건(단위 비교 오탈자)은 focused 재실행 6/6 GREEN 후 전수 재확정
- 진실치 문서: docs/figma_truth_250/{cooking-window-64, weaponforge-63}.md
- **Play 미실행** — 사용자 실측 대기:
  1. 건설 배치 전/후 스크린샷 2매 + `[250차 요소감사]` 로그(그리드 이동 원인 확정용)
  2. 요리/장비 크래프트·인벤 상세·낚시·수확 결과창 정합 육안(비16:9 패널 유지 상태에서)

## 범위 외 잔존 (별도 승인 대기)
- FishingUTK 277/336행 Place 기반 HUD바 내부 sx/sy·WarehouseWindowUTK 607/1007행 ApplyStorageBodyLayout 실측 sx/sy 비율(실측 기반이라 v3 하에서 sx≈sy≈k 수렴)
- InventoryClusterPanelRegions Scale 메서드 2개 사망코드 후보 폐기
- CBB 잉여 요소(_resultLabel/_status) 폐기 여부
- 커밋: 미실행(별도 승인 게이트)
