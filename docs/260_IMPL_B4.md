# [260차] 구현 지시서 B4 — 룰렛 사운드 최종 4건 (기계적 적용 — 컴파일 금지)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지(부모 담당 — 64차 선승인).**
> 선행: docs/260_IMPL_B3.md 수행 완료 — .asset 2건 착지✅, meta/등록/배선/테스트 잔여. B3 서브의 guid 정정(AudioConfig는 .asset meta guid 참조 — wav guid 아님)을 아래에 반영함.

## 작업 1 — .asset.meta 2건 신설 (ui_close.asset.meta 동형 — 실측 템플릿)
`Assets/Settings/Sounds/roulette_tick.asset.meta`:
```
fileFormatVersion: 2
guid: c2df51edf8484a3bb928f3158efc2fe2
NativeFormatImporter:
  externalObjects: {}
  mainObjectFileID: 11400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
```
`Assets/Settings/Sounds/roulette_stop.asset.meta`: guid만 `f1874a11a7c749aa840d6b9362a09ccf`로 교체, 나머지 동일.
(이 guid 2건은 B3 서브가 충돌 검증 완료한 신규값 — 변경 금지.)

## 작업 2 — AudioConfig 등록 (정정 guid)
`Assets/Settings/AudioConfig.asset`의 clips 리스트(8행) 뒤에 append:
- `- {fileID: 11400000, guid: c2df51edf8484a3bb928f3158efc2fe2, type: 2}`
- `- {fileID: 11400000, guid: f1874a11a7c749aa840d6b9362a09ccf, type: 2}`

## 작업 3 — DailyRouletteUTK.cs 배선 (B3 설계 확정본 그대로)
1. usings: `using ProjectName.Core;` 추가(SoundManager — asmdef 참조 실측 완료).
2. 81행(SpinStepMs) 뒤 상수 신설: `internal const int TickEverySteps = 8;` + `internal const float AutoCloseDelaySeconds = 3f;` — 각 [260차] 근거 주석(틱≈8발/초 튜닝 상수 / 사용자 확정: 연출 종료·결과 표시 후 3초).
3. 필드(118행 `_spinStartRealtime` 근처): `private int _spinSteps;` + `private bool _autoCloseScheduled;`.
4. StartSpin(772행부근): `_spinSteps = 0;` 리셋.
5. SpinStep 가드 뒤: `_spinSteps++; if (_spinSteps % TickEverySteps == 0) SoundManager.Instance?.PlayUI("roulette_tick");` — CraftingWindowUTK 738행 선례 연산자 형식.
6. FinishSpin(798~809행): 최상단 상태 게이트 `if (_state != SpinState.Result) SoundManager.Instance?.PlayUI("roulette_stop");` 후 기존 `_state = SpinState.Result;` 유지 / `NotifyFinishedOnce();` 뒤에 `ScheduleAutoClose();` 추가.
7. 신설 메서드: `ScheduleAutoClose()` — `_autoCloseScheduled` 가드 후 `schedule.Execute(AutoCloseCallback).StartingIn((long)(AutoCloseDelaySeconds * 1000));` + `AutoCloseCallback()` — `_autoCloseScheduled = false; if (!IsOpen || _state != SpinState.Result) return; Close();` (UTKWindowBase.Close 멱등 — B3 실측 `if (!_isOpen) return;`).
8. PrepareSpin(756행부근 `_state = Waiting` 지점): `_autoCloseScheduled = false;` 리셋 1행.
9. DailyRouletteSystem.cs·기존 배선 무변경.

## 작업 4 — 소스핀 테스트
`Assets/Scripts/Tests/EditMode/RouletteSfxAutoClose260Tests.cs` — 소스스캔(CookingWindowFigmaPhase4Tests 선례): ①`AutoCloseDelaySeconds = 3f` ②`TickEverySteps = 8` ③"roulette_tick"+"roulette_stop" 문자열 ④`SoundManager.Instance?.PlayUI(` 형식 ⑤`StartingIn((long)(AutoCloseDelaySeconds * 1000))` ⑥`IsOpen` 게이트 존재. NUnit 함정 주의. `.cs.meta` 2행 최소형(신규 32hex guid — 충돌 검증 후). DailyRoulette258Tests 파손 핀 0건(B3 실측) — 갱신 불요.

## 산출물(필수)
파일 경로 전체 / diff 요약 / 테스트 명세 / 범위 준수 선언 / 컴파일 미실행 명시. 한국어.
