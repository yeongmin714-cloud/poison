# 273차 라운드 스펙 — 272차 Play 피드백 수리 5건

> **위임 정책:** `docs/AGENT_DELEGATION_POLICY.md` 필수 준수. 구현·QA는 서로 다른 서브에이전트.
> **증거 요건:** 구현 = 수정 파일 목록 + diff + 컴파일 CS=0 증거(로그 경로) + 범위 준수 선언.
> QA = ①컴파일 ②EditMode ③Play 3단계 분리 표기 + 로그/리포트 경로 + 미검증 항목 명시.
> **공통 금지:** git add -A / 커밋 / 신규 .meta 생성 / 범위 외 수정 / 무관 더티 파일 손대기(현재 더티 109파일 = 269~272차 미커밋 — 보호 대상).

## 0. 배경 — 272차 Play 체감 사용자 보고(12-09)
1. 미니맵 여전히 큼 (272차 ×0.8 축소가 체감 불충분)
2. 몬스터뿐 아니라 병사도 이름·레벨 신 UI 적용
3. 몬스터 이름 짤림 → 외곽 테두리를 레벨·이름 길이에 따라 확장
4. 패링 시 원기둥 잔존 + 세로 쇼크웨이브는 여전히 가로 (272차 C3 유보건)
5. 핫바 숫자·TAB 표시 오른쪽 어긋남 체감

## 1. 진단 요약 (부모 리컨 — 12-09)
- **미니맵**: 272차 ×0.8로 지형 264→211.2px, 그러나 원장 371:6 외곽 링 체계 신설로 전체 프레임 = 320×0.8 = **256px — 구본 264px와 사실상 동일**. 추가 축소 필요. (`MinimapUTK.cs` L55 `MinimapScale=0.8f` 단일 트림 지점)
- **이름표**: 몬스터 외곽 필 고정폭 `MonsterPlateW=91.6`(`NameplateOverlayUTK.cs` L101) → 긴 이름 짤림. 병사(`BindGuard` L390)는 구 스타일(이름행 PlateW 96 + `levelBadge` 비표시, L401~405).
- **패링**: 현재 지면 FX = `TrySpawnParryShockwave`(Flat White 프리팹 — 가로 확산, `ShockwaveRingFX.cs` L409~470) + PERFECT 서드 지면 링(`ParryThirdRingRoutine`) + `ParryAssetFX.Spawn`(PERFECT: `VFX/Parry/Guard_01`+`Holy hit` / GOOD: `Hit_01`, `ParryAssetFX.cs` L19~46). **원기둥 후보 = Guard_01(Travis Guards 배리어)** — YAML 정적 판독으로 확정 불가 → 프로브 판정 필수. 세로용 팩 프리팹 존재 확인: `Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_Vertical_01_White_{Big,일반}_{500ms,1s,2s}.prefab` — 단, `Assets/Resources/FX/Shockwaves/`에는 미복사(Resources 로드 불가).
- **핫바**: 설계 수치상 숫자 배지(cell 96 내 left=36 w=24 → 중앙 48)·TAB(hint 57.6 내 badge 중앙 28.8)은 **내부 중앙 정렬이 맞음**. RT 프레임(1206×614) 픽셀 실측도 배지=슬롯 중심 일치. **체감 원인 유력 = 바 루트 앵커**: `ApplyFigmaBounds`에서 `style.left = FigmaLeft(630) × anchorX` → 16:9 화면에서 바 시각 중심이 **화면 중심보다 +121px 우측(설계 56.3%)**. 캡션(left=394 w=292)은 바 중심보다 **+88.8px 우측** — 별도 우측 쏠림.

## 2. Phase A — 미니맵 2차 축소
- 파일: `Assets/Scripts/UI/Toolkit/MinimapUTK.cs`
- `MinimapScale` 0.8f → **0.65f** (지형 171.6 / 외곽 프레임 208 / 루트 240.5 — 구본 대비 −19%).
- 주석 [272차 A2] 갱신 → [273차 A] 근거(전체 프레임 256 유지 문제) 기입.
- 연쇄: 전 상수 ×MinimapScale 구조라 단일 트림. `LocalRadius`(월드 좌표) 무손상 계약 유지.

## 3. Phase B — 이름표(병사 승계 + 동적 폭)
- 파일: `Assets/Scripts/UI/Toolkit/NameplateOverlayUTK.cs`
- **B1 병사 승계**: `BindGuard`(L390)에서 `slot.monsterPlate`를 병사에도 표시 — 이름=`g.GuardName`, Lv=`g.Level`, 톤/사망 처리는 기존 병사 계약 승계(HP비율 채움은 271차 원장 #FF0000 단일 유지). 몬스터 전용 비표시 로직(L403 등 4곳) 재판정. 구 이름행(nameRow)/levelBadge는 몬스터와 동일하게 병사도 비표시 유지.
- **B2 동적 폭(외곽 필 확장)**: `monsterPlate` 고정폭 91.6 제거 → **HUG(auto) 행** + `minWidth=91.6`(원장 기본값) + `maxWidth=160` 가드. 구성 [Lv배지][이름] — Lv배지도 텍스트 HUG + min 34. 이름 라벨 nowrap. HP바(barWrap 78, 271차 원장 101:5) 무손상 — plate 확장 시 HP바 중앙 정렬 유지.
- 몬스터·병사 공용 plate. 영주/NPC/결투 슬롯은 최소 변경(무손상).
- **핀 진화 필수(사전 grep)**: `NameplatePlateAlignTests`(PlateW 96 핀 — 병사 경로 변경 승계 근거 주석), `MonsterPlateStatsRemovedTests`(L40 핀), `LordNameplateHealthBarTests`(271차 #FF0000 핀 — 무손상 확인). 핀-코드 사전 grep 후 승계.
- 레이아웃 검증 테스트: 기존 UTK 레이아웃 테스트 선례(§258 룰렛 슬롯 등)를 grep해 동일 패턴으로 "긴 이름 → plate 폭 확장 / 짧은 이름 → 91.6 유지" 순수 판정 추가.

## 4. Phase C — 패링 FX(원기둥 제거 + 세로 파동)
- 파일: `PlayerCombat.cs`, `ShockwaveRingFX.cs`, `ParryAssetFX.cs`, `Assets/Resources/FX/Shockwaves/`(프리팹 복사 2종), `Assets/Editor/Probe273ParryFx.cs`(신규 진단 프로브)
- **C1 진단(수리 전 필수)** — Probe273 배치 프로브(§248~249 배치프로브 자가검증 승인 범위):
  - 후보 4종을 별개 오브젝트로 스폰+캡처: `Guard_01` / `Holy hit` / `VFX_Shockwave_01_White_Big_1s` / 절차 확산링(`ShockwaveRingFX.Spawn` 폴백형) → `TestOutput/Probe273_*.png`.
  - 판정 기준: 세로 기둥형("원기둥") 실루엣을 내는 프리팹 특정. 부모가 vision으로 재판정하므로 **캡처 1프리팹당 1장 + 로그(스폰 좌표/자식 목록) 남길 것**.
  - **유력 가설: Guard_01**(`ParryAssetFX` PERFECT 경로) — 확정 시 `SpawnOne(GuardPath, ...)` 행 철수 + 근거 주석 승계 [273차]. Holy hit(플래시/글로우)·Sparks 유지. 가설이 틀리면 프로브 근거의 실제 원인 수리(사후 보고 금지 — 발견 즉시 부모 보고 경로로 diff 주석 남김).
- **C2 세로 파동**:
  - 복사: `VFX_Shockwave_Vertical_01_White_Big_1s.prefab`, `VFX_Shockwave_Vertical_01_White_1s.prefab` → `Assets/Resources/FX/Shockwaves/` (**.meta 없이 복사 — 272차 선례, guid 재생성 허용**).
  - 경로 전환(`ShockwaveRingFX.cs` L409~410): `ParryShockwaveBigPath` → `FX/Shockwaves/VFX_Shockwave_Vertical_01_White_Big_1s`, `ParryShockwaveSmallPath` → `FX/Shockwaves/VFX_Shockwave_Vertical_01_White_1s`.
  - 스폰 위치: 지면 `groundP`가 아니라 **접촉점 `p`**(공격자 방향 1m + up 0.9 — 방패 높이에서 퍼지는 파동). 회전: `sparkDir` 기준 `Quaternion.LookRotation(sparkDir)` 가설 — 프리팹 기준축은 Probe273 캡처(Vertical 프리팹도 함께 스폰)로 확인 후 확정.
  - 절차 폴백(`Spawn`)은 로드 실패 시에만 — 기존 위계 유지.
- **C3 서드 링**: `ParryThirdRingRoutine`(PERFECT +0.12s 지면 절차 링) — 세로 파동 도입 후 "가로 링 잔존" 체감의 원인이면 철수 또는 세로 2차 발화로 승계. **프로브/정적 근거로 판정 후 결정, 근거 주석 필수.**
- **사전 grep 핀 목록**: `ParryShockwaveBigPath`, `VFX_Shockwave_01_White`, `Guard_01`, `TrySpawnParryShockwave`, `NotifyBlockImpact`, `ParryThirdRing` — `ShockwaveWhiteTint264Tests`, `ParryWhite205Tests`, `ParryWindowVFXPhasePWTests`, `Round269StealthParryHotbarTests`, `CombatFxMissingLayersPhaseUVWXTests` 등. 스테일 핀은 근거 주석과 함께 승계.

## 5. Phase D — 핫바 정렬
- 파일: `Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs`
- **D1 루트 수평 중앙 고정**: `ApplyFigmaBounds`에서 `style.left = (rootSize.x - FigmaWidth * k) * 0.5f` (원장 23:68 ax=630 좌표 계약은 사용자 지시 "핫바 가운데 정렬"로 면제 — 근거 주석 [273차, 270차 패리티 면제 선례]). scale/하단 앵커(Y) 로직 무손상.
- **D2 캡션 중앙 정정**: `caption.style.left` 394 → `(FigmaWidth - 292f) * 0.5f` = 305.2. (ApplyFigmaBounds 매 프레임 경로에도 동일 적용 — 생성자 1회뿐이라면 상수 트림 + 주석)
- **D3 숫자 배지·TAB**: 설계·RT 실측 모두 내부 중앙 확인(수치 수정 없음). 단, C와 무관하게 QA 프로브에서 worldBound 덤프로 배지중심=슬롯중심 ±1px 재확인 — 어긋남이 실측되면 그 값 트림 후 보고.

## 6. 검증 게이트 (QA 서브 — 구현과 별개)
- ① 컴파일: `error CS=0` + 로그 경로
- ② EditMode 집중: Nameplate/Minimap/Hotbar/Parry/Shockwave 관련 전부 + 신규·진화 핀
- ③ EditMode 전수: baseline 19건 1:1 (NEW 0 / GONE 0)
- ④ Play 체감: **사용자 게이트 — 실행 금지**(진단 목적 배치 프로브는 구현 서브 허용 — §248~249 승인 범위)
- 최종 보고서 필수 선언란(정책 §8 템플릿) 준수.

## 7. 범위 파일 (화이트리스트)
```
Assets/Scripts/UI/Toolkit/MinimapUTK.cs
Assets/Scripts/UI/Toolkit/NameplateOverlayUTK.cs
Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs
Assets/Scripts/Systems/PlayerCombat.cs
Assets/Scripts/Systems/ShockwaveRingFX.cs
Assets/Scripts/Systems/ParryAssetFX.cs
Assets/Resources/FX/Shockwaves/VFX_Shockwave_Vertical_01_White_Big_1s.prefab   (신규 복사)
Assets/Resources/FX/Shockwaves/VFX_Shockwave_Vertical_01_White_1s.prefab      (신규 복사)
Assets/Editor/Probe273ParryFx.cs                                              (신규 진단 프로브)
Assets/Scripts/Tests/EditMode/NameplatePlateAlignTests.cs      (핀 진화 시)
Assets/Scripts/Tests/EditMode/MonsterPlateStatsRemovedTests.cs (핀 진화 시)
Assets/Scripts/Tests/EditMode/ (그 외 스테일 핀 진화 — 근거 주석 필수)
```
- 범위 외 발견 사항은 **수리 전 부모 보고**. 커밋은 사용자 게이트 후(서브 커밋 금지).
