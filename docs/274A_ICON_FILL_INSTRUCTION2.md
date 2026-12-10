# 274차 Phase A 지시서(2) — 아이콘 셀 꽉참 수리 (프로브 판정 기반)

> 계약 [274차]: 아이콘 = 셀 꽉참(사용자 계약 2026-12-09). 원장 아이콘 래퍼(38.4/81.6·33.6/76.8·loot 38.4) 면제 — 정합 대조에서 아이콘 래퍼 크기 제외(QAPROGRESS에 본 계약 기록 예정).
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 신규 .meta 금지. 증분 편집. 차수 주석 [274차 A].

## 프로브 판정 (TestOutput/probe274_result.txt — 부모 확정)
- 레이어① 근원: **아이콘 텍스처 컨텐츠 bbox가 텍스처의 53~78%**(재료 59.4×53.1%·음식 78.1%·물약 53.1×71.9%·무기 100%) — ScaleToFit이 여백까지 포함해 축소 렌더
- 레이어② 부수: count 라벨 플로우로 **iconHost 세로 축소**(81.6셀→81×65.3) — 정사각 아이콘이 세로 기준 축소
- 호스트/셀 가로 채움 100% — 224차 인벤/핫바 패턴 정상(등가 잠금 유지)

## 수리 지시 (UTKControls.cs 단일 소스)

### 1. UTKSlot — iconHost 절대 오버레이화 (레이어②)
- 생성자에서 `_iconHost`: 플로우 배치 → **Position.Absolute + left/top/right/bottom = 4**(224차 인벤 합의 인셋 — 보더 2px 안쪽 여백) — 셀 크기 무관 4면 인셋으로 꽉 참(count 라벨과 무관하게 전면 커버).
- 기존 224차 사본(InventoryWindowUTK/HotbarUIUTK의 iconInset 블록)은 **등가 잠금으로 유지**(값 충돌 없음 확인 — 인셋 4 동일).
- count 라벨 가독성: 라벨이 iconHost 위에 오버랩되므로 기존 표기 위치(하단) 유지 — 배경 가독 필요 시 기존 어휘(그림자/배경) 유지, 신규 장식 금지.

### 2. 알파-bbox 크롭 헬퍼 (레이어① — 근원)
- `UTKSlot.SetIcon` 경로에 **컨텐츠 크롭** 추가: 텍스처 알파>8 bbox를 1회 계산해 **컨텐츠만 담은 복사본 텍스처** 생성 → 캐시(static Dictionary by instanceID — 스레드 무관 단일 스레드 UI 경로) → backgroundImage에 크롭본.
- 공유 원본 텍스처 **불변**(소유 복사본 계약 — U8 수리 선례 준수). 크롭본은 ScaleToFit로 호스트를 채움(장축 100%).
- 비정형 컨텐츠(예: 물약 34×46)는 장축 꽉참·단축 중앙 — 왜곡(Stretch) 없는 최대 채움 계약. 이 한계를 주석에 명시.
- 고스트 프리뷰(SetGhostIcon) 동일 크롭 적용(일관성). 빈셀 프레임 모드(_emptyIconHost) 무손상.
- 프로브 전제 기록 반영: 런타임 GLB 256 아이콘도 동일 경로라 컨텐츠 bbox가 런타임에 실측됨 — 소스 무관 동작.

### 3. 테스트
- 신규 `Assets/Scripts/Tests/EditMode/UTKSlotFill274Tests.cs`: ①iconHost 절대+inset4 소스핀 ②크롭 헬퍼 존재·캐시 구조 핀 ③계약 주석([274차] 꽉참·원장 래퍼 면제) 핀.
- 사전 grep 핀 전수: `HotbarIconFillTests`(224차 패턴 핀 — 무손상 확인), `ClickFxGridGate255Tests`(UTKSlot 클래스 선언 핀), UTKControls 관련 기타 핀. 스테일 시 근거 주석 승계.

### 4. 검증
- 컴파일 `error CS=0`(로그 경로 제출) + git diff --stat + 범위 준수 선언.
- 금지: QAPROGRESS 기입(부모 몫), 원본 IMGUI 편집, EditMode 런(QA 몫), 원장 문서 수정.
