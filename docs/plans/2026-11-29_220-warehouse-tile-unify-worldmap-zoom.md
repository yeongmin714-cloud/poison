# 220차 계획 — 창고 타일 통일 + 월드맵 휠 줌

작성: 2026-11-29 14:43 (계획만 — 미실행, 승인 대기)
기준 baseline: 2923 중 2903 통과 / 20 실패 (219차, baseline 1:1 · 신규 회귀 0)

---

## 배경 (코드 실측)

### 요청 1 — "창고만 타일이 다르니 동일하게"
- **선례 존재**: `InteriorFurnishingPass.cs` :179 — "[무번호 15] 저장고 전용 어두운 타일 폐기 — 전 방 공통 석타일(사용자 지시 \"저장고 타일도 나머지와 동일\")". 즉 동일 지시의 1차 수리 이력이 있음 → 이번 재보고는 **잔존 경로 또는 재발**.
- 공통 바닥 단일소스: `InteriorQualityBaseline.GetCommonInteriorFloorMat()` / `CreateCommonInteriorFloorMat(w,d,owner)` — 1m 석타일, `mainTextureScale=(w,d)` 계약(InteriorQualityBaseline.cs :92-103).
- 대상 씬/빌더: 영주실내 = `PlayerCastleInteriorBuilder.cs` + `InteriorFurnishingPass.cs` (219차 작업 대상과 동일).

### 요청 2 — "맵도 마우스 스크롤로 확대/감소"
- **월드맵** `UI/Toolkit/WorldMapWindowUTK.cs` (2,383행 · M키 토글 · `_mapCanvas` + TerritoryMarker 최대 96) — **줌 기능 현재 없음** (grep 확인).
- 미니맵 `MinimapUTK.cs` — 줌 없음. / 카메라는 이미 휠 줌 존재(`IndoorCameraFollow` :83-94, `ShowcaseCameraZoom`, `CameraZoomControllerRuntime`).
- ✅ **대상 확정 (사용자 답변 11-29)**: "월드맵 키고 스크롤하면 지도가 확대" → 대상 = **월드맵(M키 창)** 확정. 미니맵/카메라는 범위 외.

---

## Task A — 창고 타일 통일

### A0 진단 (확정 전 수리 금지 원칙)
1. **코드 경로 감사** — 창고 구역 바닥에 닿는 전 경로 열거:
   - `PlayerCastleInteriorBuilder.cs` :245(공통 floorMat 생성) / :304(IndoorBuilder.CreateRoom 배선) / :337(`IndoorMaterialFactory.ApplyFloorToRoom` — 방별 오버라이드 여부)
   - `InteriorFurnishingPass.cs` 창고 섹션(북벽 선반 3·동벽 긴 선반·서벽 긴 탁자 등) — 바닥 오버레이/데칼 잔존 여부
   - `IndoorDioramaKit` / `InteriorStationPlacer` / `AddFloorWearStamps`(:1358)·`AddStrawFloorDecals`(:1267)가 창고 구역에 스탬프/데칼을 깔지 않는지
2. **RT 캡처 1런** — 영주실내 씬에서 창고 구역 vs 로비/제작소 구역 바닥을 동일 조명으로 캡처 + 창고 영역 AABB 내 바닥 렌더러의 `material.name / mainTextureScale` 전수 덤프 → "다르다"의 정체(색상·타일 크기·재질) 확정.
3. 판정 보고 → 근원 단일 지점 특정.

### A1 수리 (A0 근원에 따름 — 예상 분기)
- 분기 ① 창고 구역 오버레이 쿼드/별도 머티리얼 잔존 → 제거 또는 공통 석타일(`GetCommonInteriorFloorMat`)로 교체
- 분기 ② 공통 머티리얼 인스턴스의 `mainTextureScale` 불일치(방 크기 비정수로 타일 절단/밀도 차) → 1m 타일 정합으로 보정
- 분기 ③ 씬 정적 오브젝트(무번호15 수리 이전 잔존) → 런타임 정합 경로로 정규화
- 공통 제약: UV 0..1 전체 스팬 + `mainTextureScale=(w,d)` 계약 유지, 다른 방 머티리얼 무손상

### A2 계약테스트
- `LordInteriorDesignParityTests` 확장 또는 신규: "창고 구역 바닥 머티리얼 == 공통 석타일 단일소스" 소스핀 + (가능 시) 상수 핀

---

## Task B — 월드맵 휠 줌

### B1 구현 (`WorldMapWindowUTK.cs` 단일 파일 — 창 오픈 상태에서만 유효)
- **입력**: UTK `WheelEvent` 1차 + 폴링 루프에서 `Input.mouseScrollDelta` 폴백 — **더블 스텝 방지**(쇼케이스 4채널 선례의 "최초 수신 경로 우선" 방식, 휠 이벤트 수신 확인되면 폴백 스킵)
- **줌 대상**: `_mapCanvas` 컨테이너 `style.scale` — 마커·핀·펄스·루트가 자식이라 함께 스케일. **창 크롬(타이틀바/범례 스트립/좌우 패널)은 스케일 제외**
- **상수(트림 후보)**: MinZoom 1.0 / MaxZoom 3.0 / 스텝 1.15 per 틱 / Lerp 스무딩
- **줌 앵커**: 커서 위치 기준(커서 아래 지점 고정 확대) — 기존 정규화 산식(`WorldU/WorldV`, WORLD_SPAN 3200) 재사용
- **패닝(최소설계)**: 줌>1 상태에서 커서 앵커 줌만으로 가장자리 도달 가능하게 — 드래그 패닝은 후속(선택)
- **계약 보호**: 기본 상태(줌 1.0) 렌더 = 기존과 완전 동일(Figma 1920 단일소스 패리티 — 줌은 사용자 트리거 변위일 뿐)

### B2 계약테스트
- 줌 클램프(하한 1.0/상한 3.0) + 초기 스케일 1.0 + 마커 정규좌표(u,v) 불변 + 창 크롬 미스케일 핀

---

## 검증 (공통)
- 컴파일 error CS 0 + 전수 EditMode **baseline 1:1** (2923/2903/20) — 런 성립 3점 검증 유지
- A: 캡처 재검증(vision — 창고 vs 타 방 바닥 동일 판독)
- B: Play 체감은 **별도 승인** 게이트 (M키 → 휠 확대/축소/앵커 고정 확인)
- QAPROGRESS 220차 기록 + 커밋 없음

## 함정 / 리스크
1. 창고 타일 — "다르다"의 정체를 A0 캡처+머티리얼 덤프로 **확정 후** 수리(추정 수리 금지)
2. 월드맵 좌측 `ScrollView`(퀘스트 리스트) 위 휠은 리스트 스크롤 우선 — 줌은 **지도 캔버스 영역 한정**
3. 휠 이벤트 이중 수신 시 즉시 2스텝 점프 → 단일 경로 우선 설계
4. 220차 번호는 실행 개시 시점 기준 재확인(병행 라운드 있으면 +1)
5. 핀 substring 충돌 주의(216차 3연쇄 선례) — 신규 핀은 기존 핀 문자열과 교차 검사

## 실행 순서 (승인 시)
A0 진단·보고 → A1 수리 → B1 줌 구현 → A2/B2 테스트 → QA(컴파일+EditMode) → 캡처 보고 → QAPROGRESS 기록
