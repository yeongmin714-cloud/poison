# 위임 지시서 — 6.13 후속: 러지 히트 훅 + AI 공격 연동 (구현 서브에이전트용)

> 감독자가 작성. 이 문서가 유일한 명세. 범위 밖 수정 필요 시 즉시 보고 후 승인 대기.

## 0. 배경
- 6종 절차 몬스터(spider/poison_snake/slime/bat/crow/clam)에 러지 공격 모듈이 착지됨:
  `SpecialCreatureAnimator.TriggerLunge()`(public, 쿨다운 1.2s) + `UpdateLunge()`(private, Time.deltaTime 기반).
  `CreatureAttackMath.IsStrikeMoment(phase01)`(Swing 말미 한 구간)가 타격 순간 판정 함수로 존재 — 아직 소비자 없음.
- `AnimalAI.TryAttack()`(L763~829)가 몬스터 기본 공격 진입점: 애니 디스패치(rigAnim/quadAnim/경고) →
  스킬 확률 → `BeginMeleeTelegraph`(0.5s 예고 → ConcludeMeleeTelegraph에서 데미지).
  **6종은 SpecialCreatureAnimator가 있어도 TryAttack이 이를 호출하지 않아 "공격 애니메이션 미출력" 경고 경로로 떨어짐.**
- 타이밍 실측: 텔레그래프 데미지 = TryAttack 후 0.5s / 러지 타격 순간 = SwingEnd(0.6875)×0.8s = 0.55s —
  거의 일치. **데미지 파이프라인 재배선 금지(균형 계약 보존)** — 러지는 시각 전용, 히트 훅은 이벤트 계약만.

## 1. 범위 파일 (화이트리스트 — 아래 4개만)
1. **수정**: `Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs`
2. **수정**: `Assets/Scripts/Systems/AnimalAI.cs` — TryAttack의 애니 디스패치 블록(L771~789)만. 다른 메서드 무수정.
3. **수정**: `Assets/Scripts/Tests/EditMode/SpecialCreatureModuleDispatchTests.cs` — 기존 테스트 갱신 + 신규
4. **신규(필요 시)**: `Assets/Scripts/Properties/AssemblyInfo.cs` — InternalsVisibleTo(기존 파일 존재 여부 먼저 확인, 있으면 거기에 1줄 추가하고 신규 생성 금지)

## 2. 구현 요구사항

### 2-1. SpecialCreatureAnimator — 히트 훅 + 테스트 가능성 시임
- `public event System.Action LungeStrike;` 신설 — 러지 1회당 **정확히 1회**, IsStrikeMoment 구간 **진입 상승 에지**에서 발화.
- 발화 가드 필드 `_strikeFired`(러지 시작 시 false 리셋). `UpdateLunge()`에서
  `CreatureAttackMath.IsStrikeMoment(phase01) && !_strikeFired` → `_strikeFired = true; LungeStrike?.Invoke();`
- **테스트 시임 리팩터**: `UpdateLunge()` 본체를 `internal void AdvanceLunge(float deltaTime)`로 추출
  (Time 의존 제거 — deltaTime 주입), `UpdateLunge()`는 `AdvanceLunge(Time.deltaTime)` 위임만.
  internal 접근은 AssemblyInfo `InternalsVisibleTo("ProjectName.Tests.EditMode")`로 (정확한 어셈블리명은
  `Assets/Scripts/Tests/EditMode/ProjectName.Tests.EditMode.asmdef`의 name 필드에서 확인).
- `TriggerLunge()` 시그니처 변경: `public bool TriggerLunge()` — 발동 성공 true / 쿨다운·이미활성 false.
  (AI 분기 판단용 — 아래 2-2)

### 2-2. AnimalAI.TryAttack — 애니 디스패치 블록(L771~789)만 수정
- 블록 **선두**에 특수형 분기 신설:
  ```csharp
  var specialAnim = GetComponent<SpecialCreatureAnimator>(); // 캐시 필드 선호(Awake/지연) — 구현자 판단
  bool specialHandled = specialAnim != null && specialAnim.TriggerLunge();
  ```
  `specialHandled == true`면 기존 rigAnim/quadAnim/경고 분기 전부 스킵. false면 기존 분기 그대로(6종 러지 쿨다운 중 재공격 → 기존 경고 경로는 그대로 두면 스팸 — 특수형 보유 시 경고 억제 가드 추가).
- **그 외 전부 무수정**: 스킬 확률·텔레그래프·데미지 로직 건드리지 않는다. (데미지 0.5s 계약 유지 —
  러지 타격 0.55s와의 50ms 차이는 시각적으로 허용, 주석으로 근거 명기)
- 16종 클립 몬스터/기존 몬스터는 SpecialCreatureAnimator가 없어 이 분기의 영향 0 — 계약 무변경.

### 2-3. 테스트 (SpecialCreatureModuleDispatchTests.cs 갱신+신규)
- 기존 `TriggerLunge_Cooldown` 테스트를 bool 반환 계약에 맞게 갱신(첫 호출 true/쿨다운 내 false).
- 신규: `AdvanceLunge` 주입 진행으로 LungeStrike 검증 —
  TriggerLunge() → AdvanceLunge(0.1f) × 9회(총 0.9s > 0.8s 완주) → 이벤트 **정확히 1회** 발화(타격 창 통과 시점),
  완주 후 재 TriggerLunge + 반복 → 다시 1회(러지당 1회 계약). 이벤트 미발화 구간(Charge 중) 0회 확인.
- 리플렉션 금지, Play 의존 금지.

## 3. 검증 (구현 서브에이전트 범위)
- 컴파일: `bash /mnt/c/Unity/code/compile_test.sh` → 에러 0 (UnityLockfile 사전 확인)
- 신규/갱신 테스트 필터 실행 → 0 failed. EditMode 전수는 QA 서브에이전트 몫.

## 4. 완료 기준 / 보고
- 파일별 diff 요약 / 컴파일 증거 / 필터 테스트 수치 / 범위 밖 0건 문구 / 미해결 열거
