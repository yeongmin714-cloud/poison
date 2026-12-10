# 272차 구현 지시서 — 부모 승인 완료

## 공통 규약 (위반 금지)
- 편집은 patch 도구 + 절대 경로(`/mnt/c/Unity/code/...`), 증분 편집만(전체 재작성 금지)
- 모든 신규 주석/변경 주석에 `[272차]` 태그. 제거 코드는 패러프레이즈 주석으로 근거 승계
- 신규 파일 생성 후 .meta 생성 금지(부모가 Unity 배치로 생성), Unity 배치 실행 금지(컴파일/테스트/프로브는 부모 전담), 커밋 금지
- 파일 하단 brace 균형 자가 확인 후 마무리. 최종 요약 8~14줄(파일/줄수/핀변경 목록)

## Phase A1 — 몬스터 이름·레벨 UI 교체 (원장 371:2)
- 대상: `/mnt/c/Unity/code/Assets/Scripts/UI/Toolkit/NameplateOverlayUTK.cs` **몬스터 슬롯만**(guard/duelist/lord 현행 유지)
- 현재 몬스터 슬롯 = nameLabel(13.2px, 티어색 Lv 라벨 LvH=16 병기) → 원장으로 교체:
  - 외곽 필 91.6×25.6 r6 `#161B22` α0.90, stroke `#4F5964` α0.70 0.8px
  - Lv배지 34×18 r3 fill `#58A6FF` α0.15, 텍스트 `Lv.N` 10px bold `#8CC2FF` (N=기존 Level 값, "Lv." 이후 결합 현재 로직 대신 배지 텍스트로 이원화)
  - 이름 12px bold `#F0F6FC` — 기존 티어색 로직(EstimateTierByName 경유 몬스터 Lv 색) 폐지
  - HP바(271차 원장 통일본)는 그대로 유지 — 이름·Lv부만 교체
- 레이아웃: 배지 좌측, 이름 우측, UTK 여백 근사(좌 4/우 6, 수직 중앙 정렬)

## Phase A3 — 보스 HUD 신설 (원장 371:58)
- 신규 `/mnt/c/Unity/code/Assets/Scripts/UI/Toolkit/BossHudUTK.cs` (UTKWindowBase 계열 — DynamicEventUTK/EventVideoPanelUTK Ensure+Updater 패턴 준용)
- 원장 토큰(480×78 r10, fill `#161B22` α0.92, stroke `#6B6251` α0.80 1px):
  - BOSS칩 42×24 r4 fill `#D4B47B` α0.13 / stroke `#D4B47B` α0.35 1px, 텍스트 'BOSS' 10px bold `#E3C58F`
  - 이름 18px bold `#F0F6FC` (기본 개체명 바인딩 — '숲의 지배자·회색송곳니'는 샘플)
  - Lv칩 43×22 r4 fill `#58A6FF` α0.12, 'Lv.N' 12px bold `#8CC2FF`
  - 체력바 450×16 r8 트랙 fill `#1F242C` stroke `#4F5964` 1px / 필 r6 — fill 색은 원장 GRAD이므로 2-stop 그라디언트 `#D8ECFF→#58A6FF` 근사가 아닌 **원장 실측 요망**이나 본 라운드는 트랙-필 원장 스케일(75% → 334.5/450)만 검증하고 필 색은 `#58A6FF` 단일로 시작(체감 이탈 시 다음 라운드 튜닝) / 하단 광택 326.5×1.0 `#FFFFFF` α0.20 (필 상단)
- 화면 배치: 상단 중앙(top ~36px), 다른 HUD와 겹침 금지 위계 준용
- **표출 조건**: 플레이어 현재 교전 대상이 태그 `Boss` 또는 `Lord`(`StealthAssassination.cs:215` 판별 선례 — CompareTag)이면서 전투 상태일 때만 Show, 그 외 숨김(즉시). 교전 대상 소스는 NameplateOverlayUTK의 몬스터/영주 HP 바인딩이 쓰는 동일 데이터 소스(EnemyAI/영주 HP, LevelManager Lv 표시 `Lv.` 파싱 선례)를 재사용 — 조사 후 배선
- 닫기 버튼/ESC 미설치(자동 제어만) — 기존 창 위계와 무간섭
- 테스트: 신규 `/mnt/c/Unity/code/Assets/Scripts/Tests/EditMode/BossHud272Tests.cs` — 토큰 핀(필/스토어/BOSS칩/체력바 치수) + Show/Hide 조건 행동 2건(EditMode 안전 — FX와 달리 UI는 EditMode 허용 기존 선례 준용)

## Phase A2 — 미니맵 리스킨 + 전체 0.8× (원장 371:6)
- 대상: `/mnt/c/Unity/code/Assets/Scripts/UI/Toolkit/MinimapUTK.cs`
- **전역 스케일**: `MinimapScale=0.8f` 신설 상수 — 아래 원장 수치는 원본(1.0) 기준이므로 전부 ×0.8 적용. Diameter=264 계열 기존 상수는 원장 수치로 재정의 후 스케일 적용
- 원장(1.0 기준): 원형 프레임 320×320 — 반투명 외곽 300×300 fill `#161B22` α0.94 stroke `#4F5964` α0.85 1.2px / 안쪽 테두리 272×272 fill `#0F141B` stroke `#6B7D91` α0.50 1px / 지형 264×264(기존 지형 RT 재사용 — TerrainSplatBaker.LastWorldSplat 계약 무손상) / 지도 대비 보정 264×264 `#101B27` α0.16
- 방위 눈금 32선 `#4F5964` α0.85(동·서·남·북 주요 눈금 4.9는 `#8B949E` α0.85) — 기존 라인 그리기 방식 계약 유지
- 문자: N 11px bold `#8CC2FF` / E·S·W 11px `#A9B5C3`
- 유닛: 플레이어 마커 20×24(`#58A6FF` fill, stroke `#D8ECFF` 1.4) + 방향 후광 34×34 `#58A6FF` α0.15/stroke α0.30 / 아군 블립 7×7 `#58A6FF` stroke `#D8ECFF` 1px / 적 블립 6×6 `#F07178` stroke `#161B22` 1.5px / 목표 지점 12.7×12.7 `#D4B47B` + 경로선 `#D4B47B` α0.90 1.5px(MinimapRouteOverlay 계약 무손상)
- 하단 지역명 바 264×38 r8 fill `#161B22` α0.92 stroke `#4F5964` α0.65: 지역명 14px bold `#F0F6FC`(기존 영역명 소스 재사용 — 조사 후 배선, '잿빛 숲'은 샘플) + M키칩 22×20 r3 `#FFFFFF` α0.06/stroke `#6B7D91` α0.40 + '지도' 11px `#A9B5C3`
- 기존 날씨/시간 텍스트(TimeWeatherSystem 연동) 레이아웃만 신규 바 아래/내부 정합 이동, 폰트 스케일 0.8 적용
- 월드→맵 좌표 매핑(LocalRadius 120 등) 무손상 — 픽셀만 축소

## Phase C1 — 패링 쇼크웨이브 White 원본 교체
- `/mnt/c/Unity/code/Assets/Scripts/Systems/ShockwaveRingFX.cs`
- 리소스 복제(부모 사전 작업 없음 — 서브가 shell로 수행, .meta 복사 금지):
  `cp 'Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_01_White_Big_1s.prefab' 'Assets/Vefects/.../VFX_Shockwave_01_White_1s.prefab' → Assets/Resources/FX/Shockwaves/` (Big/1s 두 파일, .meta 없이 — guid 재생성 허용, 머티리얼 참조는 원본 위치 guid라 무손상)
- 경로 상수 변경: `ParryShockwaveBigPath` → `FX/Shockwaves/VFX_Shockwave_01_White_Big_1s`, `ParryShockwaveSmallPath` → `FX/Shockwaves/VFX_Shockwave_01_White_1s`
- `TrySpawnParryShockwave` tintWhite:true → false(원본 화이트 — 주석 근거 갱신 [272차]: Teal 플립북 텍스처 자체 청록이라 틴트 불능 원인)
- ParryThirdRingRoutine(서드 링)이 쓰는 프리팹 경로도 White 계열로 전환(grep 확인 후)
- 틴트 계약 테스트 핀은 QA 라운드에서 진화 — 구현 서브는 테스트 수정 금지(신규 파일만 허용)

## Phase C2 — V홀드 제거 3건
1. `/mnt/c/Unity/code/Assets/Scripts/Systems/PlayerCombat.cs` L682~690 V 개방 큐 FX 블록(TrySpawnParryShockwave+폴백 Spawn) 철수 — `_parryGoodTickDone` 리셋/림 부착 등 나머지 무손상
2. `NotifyBlockImpact`(L712~735) FX 스폰부 철수 — 메서드 시그니처 유지(PlayerHealth 리플렉션 호출점 존속), 본문 early-return+주석 [272차] 스팸가드/발화 잔존 코드 제거
3. `/mnt/c/Unity/code/Assets/Scripts/UI/Toolkit/HUDUTK.cs` — 패망 창 시간 UI 클러스터 제거: `_parryGauge`(UTKGaugeStripArc)+`_parryTrack`+`_parryGlowA/B/C`+`_parryGlassPanel`+`_parryRim` 및 생성/갱신/정리 경로 전부 철수(스윕 색 상수 잔존 여부는 미사용 시 함께 정리). HUD 핀 테스트는 QA 라운드 진화 — 구현 서브 테스트 수정 금지
- PlayerCombat FxRimOverlay(화면 림)는 유지 — 이번 지시와 무관

## Phase D — 은신 장비 완전 은닉
- 대상: `/mnt/c/Unity/code/Assets/Scripts/Systems/StealthSystem.cs`
- 현행: `_feedRenderers` 전체에 _BaseColor α0.45 피드 — 장비 GLB 머티리얼이 α를 반영 못 해 보임(구조 한계)
- 수리: **착용 장비 렌더러는 피드 대상에서 완전 숨김으로 분리** — 장비 비주얼 루트는 ArmorVisualAttachSystem의 부착 비주얼 추적(public getter 부재 시 같은 어셈블리이므로 getter 신설) + WeaponEquipManager 현재 무기 비주얼. 은신 ON 시 해당 Renderers `enabled=false`(원본 상태 캐시), OFF 시 복원. 재부착 장비는 기존 `RescanFeedCacheForNewAttach` 주기에 새로 캐시·숨김
- 플레이어 본체는 기존 반투명 피드 유지(α0.45) — 무손상
- EditMode 기존 파괴 경로(isPlaying 분기) 계약 유지

## Phase B — 장비 부착 진단 프로브 (수리 금지 — 측정만)
- 신규 `/mnt/c/Unity/code/Assets/Editor/Probe272GearFit.cs` — `Assets/Editor/Probe270SwordGrip.cs` 골격 준용(배치 실행 가능한 editor probe)
- 절차: 플레이어 스폰 → wood_helmet/wood_armor/wood_sword 장착(268차 계약 슬롯) → 300프레임 유예 → 측정:
  1. 각 장비 중심(world bounds) vs 플레이어 캐릭터 전방/우측/상방 축 성분별 오프셋(mm 정밀 로그)
  2. 부착 부모 본/트랜스폼 이름 + local pos/rot 덤프(ArmorVisualAttachSystem 정렬 로그 형식 준용)
  3. 플레이어 전방축 화살표 마커 포함 캡처 1건(Probe272_gear.png, 512×512)
  4. 결과 텍스트 `/mnt/c/Unity/code/Probe272_result.txt`
- 어떤 수정도 하지 말 것 — 측정 로그만
