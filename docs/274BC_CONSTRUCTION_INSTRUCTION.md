# 274차 Phase B+C 지시서 — 건설 관리창 2독립창 재구조화 + 시설 GLB 프리뷰

> 원장: docs/274_CONSTRUCTION_FIGMA_DIGEST.txt (2026-12-09 REST 재판독 — **이 파일이 단일 진실**).
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 신규 .meta 금지. 증분 편집(전체 재작성 금지 — 2983행 대형 파일). 차수 주석 [274차 B]/[274차 C].

## 현재 상태 (리컨 확정)
- `Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs` (2983행, UTKWindowBase 파생, U키 토글/Enter 실행/Esc 닫기)
- 렌더: **단일 창박스** 1600×1040 + HeaderBar 1472×18 @(64,36) + 좌패널 480×882 @(64,78) + 우패널 968×882 @(568,78) + HelpBar 1472×20 @(64,984), 내부 4블록
- 색 토큰: PanelBg #13181F / StrokeCol #30363D@0.80 등 (L88 부근)

## 원장 변경점 (digest 대조 — 수리 항목)
1. **외곽 창박스/컨테이너 소멸**: 원장 컨테이너 '건설 목록과 시설 정보' @(64,78) 1472×882는 **fill/stroke 없는 투명 그룹** — 코드의 창박스 배경·보더 제거
2. **HeaderBar/HelpBar 소멸** — 원장에 없음(코드 렌더 철수 + 근거 주석 승계)
3. **좌/우 2패널이 각자 독립 창 크롬**: fill #13181F@1.00 · stroke #30363D@1.00/w1.0 · r14 — 패널 간 88px 간격(64+480=544 → 568)으로 배치
4. 패널 내부 섹션 기하 전수 digest 준수(좌: 패널 제목 432×48 @(88,102)·필터 3칩 140×36 @(88,166)·시설 목록 432×565 @(88,218)·보유 재료 요약 432×110 @(88,826) / 우: 패널 제목 @(592,102)·개요 920×158 @(592,168)·조건 요약 920×60 @(592,344)·재료 관리 920×322 @(592,422)·실행 920×106 @(592,796)·유의사항 920×16 @(592,920))

## Phase B 수리 지시
- **242차 CraftBenchBaseUTK 프레임리스 다중루트 패턴 준용**("One frameless UTK window owns three sibling Figma panel roots"): UTKWindowBase 인프라 유지 + 창박스 크롬 폐지 + 좌/우 2패널 루트를 형제로 렌더(각자 크롬 #13181F/#30363D@1.0/w1.0/r14)
- HeaderBar/HelpBar 렌더 철수 — 근거 주석 `[274차 B] 원장 239:683 재판독: 헤더바/도움말바 소멸(컨테이너 투명 프레임 — 2독립창 구조)`
- **공동 라이프사이클**: Esc/U 토글/닫기 → 좌·우 동시 닫힘/개방(기존 단일 상태 공유라 자동 — 창 분리가 아닌 루트 분리이므로). 닫기 버튼이 패널별로 있으면 둘 다 동일 동작
- 기하 상수 갱신: HeaderX/HelpX 등 소멸 상수 정리(근거 주석), 좌/우 패널 내부 섹션 좌표 digest 전수 적용
- 기존 기능 무손상: 시설 선택·필터·재료 요약·건설 실행(Enter)·도움말 로직 — 렌더만 재배치
- 테스트: Construction 관련 기존 핀 사전 grep(MeasureGeometryAndDefend 등) → 스테일 핀 근거 주석 승계, 신규 "2독립창+공동닫기" 소스핀 테스트 신설

## Phase C 수리 지시 — 시설 GLB 프리뷰
- 대상 박스: 우패널 "시설 설계도" @(1262,198) 234×98 (fill #0F141B · 설계 그리드 스트로크 #58A6FF/w1.0 · 설계도 표기/부지 표기 텍스트) — digest 참조
- **건물 GLB 실물 렌더**로 교체: 선택 시설의 건물 GLB를 프리뷰 카메라로 RT 렌더 → `Background.FromRenderTexture`(EventVideoPanelUTK 271차 패턴 준용)
- 구현 요건:
  1. 시설→건물 GLB 해석 경로 재사용: ConstructionManager/카탈로그의 실제 건설 프리팹/GLB 로드 경로를 grep해 동일 소스 사용(하드코딩 금지). 미선택/로드 실패 시 기존 설계 그리드 벡터 유지(폴백)
  2. 프리뷰 카메라: 전용 카메라(depth 분리·AudioListener 없음 — TerritoryEventCameraSystem 선례), GLB 인스턴스 조명 1본(간접 헤드라이트), 배경 투명 또는 #0F141B
  3. RT 크기 468×196(박스 2배 선명도), `Background.FromRenderTexture` 주입
  4. 수명 관리: 창 개방 시 1벌만 생성, 창 닫힘 시 RT Release+카메라/GLB 인스턴스 파괴(TerritoryEventCameraSystem End() 선례), **선택 시설 교체 시 재렌더**(이전 인스턴스 파괴)
  5. 계층: 프리뷰 카메라·인스턴스는 UI(Toolkit) 측 소유 — Systems→UI 직접 참조 금지(리플렉션 브리지 필요 시 271차 패턴)
- 테스트: 프리뷰 경로 소스핀(카메라 생성/RT 해제/재렌더 훅) 신설

## 검증 / 증거
- 컴파일 `error CS=0`(로그 경로) + git diff --stat + 범위 준수 선언
- 금지: EditMode 런(QA 몫), 커밋, 범위 외 파일(UTKControls 공용부 수정 필요 시 사전 보고)
