# 위임 지시서 — 6.13 확장: 절차 모듈 디스패치 본체 구현 (구현 서브에이전트용)

> 감독자가 작성. 이 문서가 유일한 태스크 명세다. 범위 밖 수정 필요 시 즉시 보고 후 승인 대기 (사후보고 금지).

## 0. 배경 (이미 착지된 것 — 수정 금지)

기타 6종(spider/poison_snake/slime/bat/crow/clam 계열) VARCO 신규 모델(bone_N 제네릭 스켈레톤, 클립 없음)의
절차 이동/공격 모듈 **수식 단일 소스**가 이미 커밋됨:

- `Assets/Scripts/Systems/Animation/Procedural/Locomotion/CreatureLocomotionModules.cs`
  - `CreatureLocoModule` enum: None / Crawl / Slither / Blob / Flap / Clam
  - `CreatureLocomotionRouter.Resolve(string monsterId)` — def.id → 모듈 매핑 단일 소스
  - `CreatureLocomotionMath` (순수 함수, 위상=사이클 0..1, freq=cycles/sec):
    `CrawlLegPhaseDeg(legIndex, legCount, phase, freq, ampDeg)` / `SlitherSwayDeg(segmentIndex, segmentCount, phase, freq, ampDeg, speed01)` / `BlobScaleY(phase, freq, amp)` / `BlobXZScaleY(scaleY)` / `FlapWingDeg(phase, freq, ampDeg)` / `HoverBob(phase, freq, amp)` / `ClamOpenAmount(phase, cycleFreq)`
  - IJobParallelFor 5종: CrawlGaitJob / SlitherWaveJob / BlobBounceJob / FlapPhaseJob / ClamShellJob (이번 라운드 잡 직접 스케줄은 불요 — 순수 함수 직접 호출로 충분)
- `Assets/Scripts/Systems/Animation/Procedural/Actions/CreatureAttackModules.cs`
  - `CreatureAttackMath`: `TotalDuration=0.8f`, `ChargeEnd=0.25f`, `SwingEnd=0.6875f`,
    `LungeForward(phase01)`(-0.12→+0.45m 궤적), `Crouch(phase01)`(-0.08m), `HeadSnapDeg(phase01)`, `IsStrikeMoment(phase01)`
- `Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs`
  - L66~77에 상태 필드(`_locoModule`, `_lungeTimer=-1`)와 `ApplyCreatureModule(string)` 진입점 **이미 존재**.
    `MonsterSpawner.cs` L544가 스폰 시 호출함. → 이후는 전부 미구현 상태(Update가 _locoModule을 안 봄).

## 1. 범위 파일 (화이트리스트 — 아래 2개만)

1. **수정**: `Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs`
2. **신규**: `Assets/Scripts/Tests/EditMode/SpecialCreatureModuleDispatchTests.cs`
   (동일 폴더 기존 `GuardBodyFitTests.cs` / `ProjectName.Tests.EditMode.asmdef` 참고)

AnimalAI, ProceduralAnimStateMachine, MonsterSpawner, 모듈 파일 자체 수정 금지.

## 2. 구현 요구사항

### 2-1. Update() 디스패치
- 기존 `switch (creatureType)` **앞**에 분기 신설: `_locoModule != CreatureLocoModule.None`이면 모듈 경로로 디스패치하고 기존 스위치를 건너뛴다.
- `_phase`/`_moveT`/`speed01` 진행 공통부는 기존 그대로 공유(상단 유지).
- **계약**: None이면 기존 49차 동작 100% 유지 — 기존 메서드(AnimateSlime/AnimateSpirit/AnimateClam/AnimateSpider/AnimateLargeMonster/CrawlLegs/TryFlapWings/FallbackBob)는 절대 수정 금지.

### 2-2. 모듈 모션 본체 — CreatureLocomotionMath를 단일 소스로 사용(로컬 sin 재계산 금지)
- **Crawl** → `AnimateCrawlModule()`: `_legBones` 캐시(최대 4본: L/R_Hip+Knee)가 2개 이상이면
  각 다리 각도 = `CreatureLocomotionMath.CrawlLegPhaseDeg(i, _legBones.Count, _phase, _crawlFreq, 14f)` 적용 =
  `_legBaseRots[i] * Quaternion.Euler(angle, 0, 0)`. 몸통 미세 진동은 기존 CrawlLegs()의 0.03m 패턴과 동일하게.
  `_legBones.Count < 2`면 `FallbackBob(0.06f)` 폴백.
- **Slither** → `AnimateSlitherModule()`: 뱀은 본 세그먼트 매핑이 없으므로 단일 바디 요(sw) —
  `!_bodyIsSelf`면 `_body.localRotation = _bodyBaseRot * Quaternion.Euler(0f, SlitherSwayDeg(0, 1, _phase, _crawlFreq, 진폭 * Mathf.Max(0.25f, speed01)), 0f)` (진폭 기본 18° 상수, 이동 중 강화).
  `_bodyIsSelf`면 스케일 호흡 폴백(FallbackBob 계열).
- **Blob** → `AnimateBlobModule()`: `sy = BlobScaleY(_phase, _slimePulseFreq, 0.1f)`, `sxz = BlobXZScaleY(sy)` → `ApplyBodyScale(new Vector3(sxz, sy, sxz))`.
  이동 홉은 기존 AnimateSlime의 hop 패턴과 동일 규약(`_moveT > 0.01f && !_bodyIsSelf`일 때 `_body.localPosition` 쓰기, 정지 시 base 원복).
- **Flap** → `AnimateFlapModule()`: `_lWing/_rWing` 보유 시 각도 = `FlapWingDeg(_phase, _flapFreq, 32f)` (좌 +, 우 −, z축 Euler — 기존 TryFlapWings와 동일 축),
  그리고 `!_bodyIsSelf`면 바디 Y에 `HoverBob(_phase, _spiritFloatFreq, 0.08f)` 오버레이(공중 부유감). 날개 없으면 `FallbackBob(0.06f)`.
- **Clam** → `AnimateClamModule()`: `open = ClamOpenAmount(_phase, _clamCycleFreq)` → `sy = Mathf.Lerp(0.3f, 1.0f, open)` → `ApplyBodyScale(new Vector3(1f, sy, 1f))`.
- 각 신규 메서드 헤더 주석에 "단일 소스 = CreatureLocomotionMath" 명시.

### 2-3. 러지 공격 구동부
- `public void TriggerLunge()` (public API — CreatureAttackModules.cs 헤더가 지정한 이름):
  `_lungeTimer < 0f` && 마지막 발동 경과 > 쿨다운일 때만 `_lungeTimer = 0f`. 쿨다운 상수 = `CreatureAttackMath.TotalDuration + 0.4f`(=1.2s).
  마지막 발동 시각 추적용 float 필드 추가 가능(범위 파일 내).
- `UpdateLunge()` — 모듈 모션 적용 **후** 오버레이 호출:
  - `_lungeTimer >= 0f`면 `_lungeTimer += Time.deltaTime`, `phase01 = _lungeTimer / CreatureAttackMath.TotalDuration`.
  - `!_bodyIsSelf`일 때만: 러지 전방 오프셋 = `CreatureAttackMath.LungeForward(phase01)` —
    `_body.localPosition = _bodyBasePos + (body 부모 기준 전방 벡터) * lunge + Vector3.up * CreatureAttackMath.Crouch(phase01)`.
    전방 벡터 산출: `transform.forward`를 `_body.parent` 로컬로 변환(`_body.parent.InverseTransformDirection(transform.forward)`) — **루트 transform에는 절대 쓰지 않는다**(AnimalAI 이동 충돌 규약).
  - 머리 스냅: `BoneRole.Head` 본(ProceduralBoneMap.Get — Bones 네임스페이스 enum)을 Awake/Start에서 캐시해
    `_head.localRotation = _headBaseRot * Quaternion.Euler(CreatureAttackMath.HeadSnapDeg(phase01), 0f, 0f)`. 본 없으면 생략.
  - `phase01 >= 1f` → 바디/머리 base 원복 + `_lungeTimer = -1f`.
  - `_bodyIsSelf`면 위치 쓰기 금지 규약 유지 → 러지는 머리 스냅만(가능 시) 적용.
  - `IsStrikeMoment(phase01)` 프레임: 이번 라운드는 훅 없음 — `// [후속 훅 위치] IsStrikeMoment` 주석 마킹만.
- Update 흐름: 모듈/기존 모션 적용 → `UpdateLunge()` 오버레이(러지 활성 시 몸 위치는 러지가 최종 소유 — 모듈이 same-frame에 _body.localPosition을 쓰는 경우 충돌 주의: Blob/Flap의 hop과 러지가 겹치면 러지 우선, 모듈 쪽 hop은 러지 활성 중 스킵).

### 2-4. 테스트 (신규 파일 — NUnit, EditMode)
1. **Router 매핑**: `spider`/`ice_spider`→Crawl, `poison_snake`/`cobra`→Slither, `slime`→Blob, `bat`/`crow`→Flap, `clam`/`deep_clam`→Clam, 미등록 id(예: "wolf", "")→None.
2. **Math 경계/계약**:
   - `CrawlLegPhaseDeg` legCount=0 → 유한값(NaN 금지 계약), 6/8다리 위상 간격 검증(예: 같은쪽 인접 다리 위상차 = 1/(legCount/2) 사이클).
   - `BlobScaleY` amp=0 → 항상 1, xz = BlobXZScaleY(sy) = 1/sy 관계(구현 주석의 부피보존 정의 확인 후 고정).
   - `LungeForward` 경계 연속성: phase01 ∈ {0, 0.25, 0.6875, 1} 좌우 ±1e-4 값 차 < 1e-3, 궤적 최대값 ≈ +0.45, 최소 ≈ -0.12.
   - `IsStrikeMoment`는 Swing 중간 한 구간에서만 true(구현 정의에 맞게 고정 테스트).
   - `ClamOpenAmount` 주기 경계(0과 1에서 동일 개방량 — 순환 연속).
3. **컴포넌트 계약**(리플렉션 금지, public 계약만):
   - `new GameObject` + `AddComponent<SpecialCreatureAnimator>()` (Animator/ProceduralBoneMap은 RequireComponent로 자동 부착 — EditMode에서 GameObject 생성 허용).
   - `ApplyCreatureModule("poison_snake")` → 예외 없음. `TriggerLunge()` → 예외 없음.
   - `TriggerLunge()` 직후 짧은 대기 불가한 EditMode 제약 고려: 러지 **활성 플래그**는 private이므로, 대신
     `CreatureAttackMath` 위상 수식(2와 동일 계산)으로 총 진행시간이 TotalDuration 이하임을 상수 계약으로 검증하거나,
     public API 호출 2연속(쿨다운 내) 시 두 번째 호출이 상태를 변경하지 않는 것을 관찰 가능한 범위에서 검증.
     (가능한 최소 검증 — 무리한 리플렉션/Play 모드 의존 금지.)

## 3. 검증 (구현 서브에이전트 범위)
- 컴파일: `bash /mnt/c/Unity/code/compile_test.sh` (Unity batchmode, 수 분 소요. 실행 전 다른 Unity 인스턴스가 프로젝트를 열고 있지 않은지 — UnityLockfile 존재 시 대기/보고). 결과: 에러 0.
- 신규 테스트만 필터 실행 가능(예: `-testFilter` 또는 테스트 CLI 절차). **EditMode 전체 게이트는 QA 서브에이전트가 별도 실행** — 구현자가 전체를 돌려 판정하지 말 것.
- Play 모드 검증: 이번 라운드 불요(사용자 게이트).

## 4. 완료 기준 / 보고 양식
- 파일별 diff 요약(추가/변경 라인 수 + 메서드 목록)
- 컴파일 결과(에러 0 증거 — 로그 말미 복사)
- 신규 테스트 실행 결과(passed/failed 수치)
- 범위 밖 수정 0건 확인 문구
- 미해결/보류 사항 열거
