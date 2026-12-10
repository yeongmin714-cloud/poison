# 274차 — 영주딸 VARCO 캐릭터 배선 스펙 (2026-12-10)

## 0. 배경
- 126차 `LordDaughterNPC`(Assets/Scripts/Systems/LordDaughterNPC.cs)는 로직 완성(스폰·선물·호감도·프로포즈·결혼·저장) — 외형은 연분홍 **캡슐 프리미티브** 플레이스홀더, 애니메이션 전무.
- 274차에서 VARCO 3D로 리깅+애니 36종을 생성·다운로드 완료: `Assets/VARCOCharacters/` 하위 4캐릭터 × 9 FBX (각 18~20MB, 총 720MB, .meta 미생성 상태 — Unity 임포트가 생성).
- 본 스펙: 캡슐 → VARCO 캐릭터 교체 + 상호작용 애니메이션 배선. **기존 로직(호감도/프로포즈/저장) 무변경 — 비주얼·애니만 추가(최소 변경 계약).**

## 1. 소스 에셋 (4캐릭터 × 9애니, FBX 실측 완료)
```
Assets/VARCOCharacters/ChibiBluePrincess/   {9 FBX}
Assets/VARCOCharacters/GreenGownPrincess/   {9 FBX}
Assets/VARCOCharacters/AnimatedBluePrincess/{9 FBX}
Assets/VARCOCharacters/ChibiMedievalGirl/   {9 FBX}
```
9 애니 키(공통): cheer, laugh_looping, stomp_angry, social_talk100, bow_greeting, walk_looping, standing_idle_1_looping, sit_on_chair_looping, surprise

## 2. 구현 요구사항

### 2-1. 프리팹/컨트롤러 빌더 (에디터 전용 신규 파일)
- `Assets/Editor/LordDaughterPrefabBuilder.cs` — 메뉴 아이템 `Tools/LordDaughter/Build Prefabs`:
  1. 각 캐릭터 FBX에서 애니 클립 인출(FBX 서브에셋), `_looping`·`walk_looping`·`social_talk100`·`sit_on_chair_looping`·`standing_idle_1_looping` = LoopTime 설정, 나머지 원샷.
  2. AnimatorController 생성(에셋 경로 `Assets/VARCOCharacters/<Name>/<Name>.controller`): 기본 상태 = `standing_idle_1_looping`(Idle). 트리거 전환: Cheer→cheer, Laugh→laugh_looping, Angry→stomp_angry, Greet→bow_greeting, Surprise→surprise(원샷은 exit-time 후 Idle 복귀), Talk→social_talk100, Walk→walk_looping, Sit→sit_on_chair_looping(루프형은 Idle 복귀 트리거 Reset도 정의).
  3. 루트 정규화: FBX 인스턴스 높이를 렌더러 bounds 기준 **1.5m**로 스케일.
  4. 프리팹 저장: `Assets/Resources/LordDaughter/<Name>.prefab` (런타임 Resources.Load 계약). FBX 파일 자체는 이동 금지(경로 보존).
  5. 빌드 완료 로그: 캐릭터별 프리팹 경로·스테이트 수·클립 수.

### 2-2. 런타임 교체 — LordDaughterNPC.cs 최소 수정
- `TrySpawnForTerritory`의 캡슐 비주얼 블록(152~167행 대상) → `Resources.Load<GameObject>("LordDaughter/" + variantName)` 인스턴스로 교체:
  - **변형 선택(결정론)**: `variants = { ChibiBluePrincess, GreenGownPrincess, AnimatedBluePrincess, ChibiMedievalGirl }`, `variants[FNV1a(territoryKey + ":daughter-variant") % 4]` — 기존 결정론 계약(HasLordDaughter·GetDaughterName 선례)과 동일 패턴.
  - 유지: CapsuleCollider(1.75/0.38/center 0.875)·kinematic Rigidbody·NameplateDisplay(🌸/♥).
  - 로드 실패(프리팹 부재) 시 기존 캡슐 경로 폴백(로그 계약) — 기존 캡슐 생성 코드는 폴백으로 보존.
- 신규 공개 메서드 `PlayInteraction(string trigger)` — Animator.SetTrigger 래퍼(Animator 부재 시 무시·로그 1회).
- 이벤트 훅(기존 메서드 내 1줄 수준):
  - `GiftFlower` → Success 시 `PlayInteraction("Cheer")`
  - `TryPropose` → Accepted 시 `PlayInteraction("Laugh")`
  - `TrySpawnForTerritory` 스폰 직후 → `PlayInteraction("Greet")`
- **변경 금지**: 호감도/프로포즈/저장 로직, 상수, GetGreetingLine, 인벤토리 계약.

### 2-3. git 계약 (LFS 한도)
- `Assets/VARCOCharacters/` 전체를 `.gitignore` 추가(비인용 패턴 — `Assets/VARCOCharacters/`). 720MB는 git 금지(213차 LFS 계약), Drive 소관.
- 프리팹·컨트롤러(`Assets/Resources/LordDaughter/`, `.controller`)는 커밋 대상 — 단, 프리팹이 FBX를 참조하면 FBX 메타 의존… FBX가 git 제외되므로 **프리팹도 Resources 프리팹은 FBX 메타 GUID 의존으로 새 PC에서 깨짐** → 계약: 프리팹·컨트롤러도 git 제외(`Assets/Resources/LordDaughter/`)하고 Drive 소관으로 통일, 빌더로 언제든 재생성 가능(FBX만 있으면 됨). **스펙 채택: 전부 gitignore, Drive 백업.**

## 3. 검증 게이트
1. 컴파일 CS=0 (컴파일 로그 남길 것 — 기존 관례 파일명 compile274e.log)
2. 에디터 빌더 실행 → 4 프리팹 생성 확인 로그(스테이트 9 + 클립 9/캐릭터)
3. EditMode 전수: baseline 실패 19건 1:1 동일(NEW 0·GONE 0), LordDaughterSystemTests GREEN 유지
4. Play 런타임 체감(스폰·선물 애니) = 사용자 게이트 — 본 작업에 Play 포함 금지

## 4. 산출물 보고 형식
- 생성/수정 파일 목록, 컴파일 로그 경로, EditMode 결과 요약, 프리팹 4건 경로, 미완료 항목 열거
