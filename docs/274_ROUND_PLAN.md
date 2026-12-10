# 274차 라운드 계획 — 그리드 아이콘 꽉참 단일화 · 건설배치창 재구조화+GLB 프리뷰 · 스테이터스/가스분출 원장 백프로 정합

> 상태: **계획만 — 실행 대기(사용자 승인 게이트)**. 실행 시 AGENT_DELEGATION_POLICY 준수(구현/QA 서브 분리).
> 리컨 근거: 12-09 실측 (파일 구조·현재 상수·적용 흔적은 아래 각 Phase에 기록).

## Phase 0 — Figma 원장 판독 (선결, 상수 확정 근거)
- 대상: ①건설 관리 239:683 계열 **재판독** — "2개 독립 창" 기하(좌: 건설 목록 / 우: 건설 정보)·외곽 프레임 유무·우측 상단 "건설의 외부 모습" 영역 기하·내부 토큰 ②스테이터스 **83:4 / 84:4** ③가스분출 노드 **탐색**(가스/분사/스프레이 키워드 — GasSprayUTK에 Figma 토큰 부재 확인됨)
- 산출: `docs/274_FIGMA_SPEC.md` + 원시 digest 박제 — Phase B~E 상수의 단일 근거
- 도구: Figma REST(figma_token 파일 — MCP 브리지 타임아웃 시 폴백 경로)

## Phase A — 그리드 아이콘 "셀 꽉 참" 단일화
- **진단(리컨 확정)**: 224차 패턴(iconHost Absolute + inset + 셀−2×inset)이 InventoryWindowUTK/HotbarUIUTK 등 일부 창에만 사본으로 존재 → **크래프트 3창(CookingWindowUTK·AlchemyCraftingPanelUTK·WeaponCraftingPanelUTK — UTKSlot 슬롯3+결과+엔트리 그리드)·LootWindowUTK 미적용**, UTKSlot 기본값이 채움 아님
- **수리**: 공용화 — UTKSlot 레벨에 기본 fill API 신설(단일 소스). 기존 사본(Inventory/Hotbar)은 등가 잠금 블록 유지(224차 계약)
- **적용 범위**: 크래프트 3창 전 그리드 + LootWindowUTK 슬롯 그리드 + ConstructionWindowUTK 아이콘 박스(SlotCol #20262E — 원장 아이콘 박스 채움 여부 원장 대조 후)
- 테스트: UTKSlot fill 소스핀 + 창별 적용 핀 신설/진화(핀-코드 사전 grep 필수)
- 검증: 컴파일 CS=0 + UI 계열 집중 EditMode

## Phase B — 건설배치창 2독립창 재구조화 (원장 정합)
- **현재(리컨 확정)**: ConstructionWindowUTK 2983행 — **단일 1600×1040 창박스** 내 4블록(헤더 1472×18 @(64,36) / 좌=건설목록 480×882 @(64,78) / 우=건설정보 968×882 @(568,78) / 도움말 1472×20 @(64,984)) + 외곽 보더·패널 bg
- **목표**: 원장 기준 **좌/우 2개 독립 UTK 창** 분리 — 각자 글래스 크롬·원장 기하, 외곽 프레임 폐지
- **닫기 공동화**: 어느 쪽 닫기/ESC/U 토글이 **두 창 동시 닫힘**(공유 라이프사이클 컨트롤러), 개방도 공동. 기존 배선 유지: FacilityOpenRequested 구독 → 시설 창 라우팅(Bootstrap 구독-해제 패턴 — 분리 시 양쪽 창에 동일 적용)
- 테스트: Construction 관련 기존 핀(MeasureGeometryAndDefend 등) 사전 grep → 스테일 핀 진화 + "2창 공동 닫기" 행동 핀 신설
- 리스크: 2983행 대형 파일 — 증분 편집 강제, 창 분리 시 이벤트 구독/해제 누수 점검

## Phase C — 건설 GLB 프리뷰 (우측 상단 "건설의 외부 모습")
- 우측 창(건설 정보) 상단 미리보기 영역에 **선택 시설 건물 GLB 실물 렌더**
- 구현: 271차 패턴 재용 — 전용 프리뷰 카메라 + RenderTexture → `Background.FromRenderTexture`(EventVideoPanelUTK 선례)
- 세부(Phase 0 원장 확정 후 결정): RT 해상도, 프리뷰 각도(고정 vs 회전), 조명/배경 톤, 창 닫힘 시 RT Release(수명 관리 — TerritoryEventCameraSystem End() 선례), 선택 시설 교체 시 재렌더
- 계층: 프리뷰 카메라·GLB 인스턴스는 **UI(Toolkit) 측 소유** — Systems→UI 계약 준수

## Phase D — 스테이터스 창 백프로 정합
- StatusWindowUTK(1827행) — Phase 0의 83:4/84:4 digest와 전수 대조 → 기하·폰트·색 갭 수리
- 기존 계약 유지: P키 84:4 합성 라우트 vs 83:4 status-only 라우트 구조 무손상, Figma255 진실상수(StatusFigma255Tests) 핀 진화

## Phase E — 가스분출 UI 백프로 정합
- GasSprayUTK(431행 — 원본 GasSprayUI.cs 무편집 계약) — Phase 0에서 원장 노드 확정 → 기하·토큰 전수 정합 수리
- 데이터 경로(GasSprayerController 실측 폴링 400ms) 무손상 — 디자인만 교체

## Phase F — 검증 게이트
1. 컴파일 `error CS=0` → 2. 집중 EditMode(UI/건설/스테이터스/가스 계열) → 3. 전수 baseline 19건 1:1(NEW 0/GONE 0) → 4. Play 체감(유저 게이트) → 5. 커밋(유저 승인)
- 위임: Phase A/B+C/D/E를 구현 서브에 분할 위임(장문 context 유실 방지 — 지시서 파일 경유, tasks 1요소), QA는 별도 서브

## 리스크 요약
- ConstructionWindowUTK 분리 = 이번 라운드 최대 리스크(대형 파일·배선 다수) → Phase B를 원장 digest 확정 후 단일 서브가 통째로 수행하도록 분할 없이 지시(부분 수정 금지)
- GLB 프리뷰는 신규 기능 — 271차 RT 패턴이지만 "건물 GLB 로드 경로"(ConstructionManager 카탈로그) 확인이 선행 → Phase C 시작 전 1회 리컨 추가
- 원장이 2창 구조가 아니라면(Phase 0 판독 결과) Phase B는 "1창 유지 + 외곽 프레임 제거 + 내부 정합"으로 축소 — 원장이 진실
