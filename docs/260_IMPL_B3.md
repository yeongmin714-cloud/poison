# [260차] 구현 지시서 B3 — 룰렛 사운드/자동닫힘 (전 미확정 요소 해소판 — 컴파일 금지)

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수(구현 서브). 커밋/add 금지.
> ⚠ **배치컴파일(compile_test.sh) 실행 금지 — 부모가 직접 실행(64차 선승인). 너는 코드/에셋 작성만.** 이전 2회 위임이 컴파일 대기로 예산 소진돼 타임아웃됐다.

## 작업 1 — SoundClipData asset 2건 (아래 YAML을 그대로 write)

`Assets/Settings/Sounds/roulette_tick.asset`:
```yaml
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 73d6a959800ead14eaa452c71ad75ffd, type: 3}
  m_Name: roulette_tick
  m_EditorClassIdentifier: ProjectName.Core::ProjectName.Core.SoundClipData
  soundId: roulette_tick
  soundType: 2
  clip: {fileID: 11400000, guid: 4659dd0a1dae9b347a9fa1428f0704d1, type: 2}
  proceduralFrequency: 440
  waveformType: 0
  proceduralDuration: 0.045
  volume: 1
  pitchMin: 1
  pitchMax: 1
  loop: 0
  spatialBlend: 0
```

`Assets/Settings/Sounds/roulette_stop.asset`: 동일 형식 — m_Name/soundId=`roulette_stop`, clip guid=`ab2e3d76d2b4ddf499b0ed87dbc234e5`, proceduralDuration=0.2, 나머지 동일.
(출처: SFX_Roulette_Tick/Stop.wav.meta의 Unity 생성 guid 실측. soundType 2=UI — SoundType.cs 실측. 참고 템플릿: Assets/Settings/Sounds/ui_close.asset)

## 작업 2 — AudioConfig 등록
`Assets/Settings/AudioConfig.asset`의 `clips:` 리스트(현재 8건, `- {fileID: 11400000, guid: ..., type: 2}` 형식) 끝에 2행 append:
- guid `4659dd0a1dae9b347a9fa1428f0704d1`(tick), `ab2e3d76d2b4ddf499b0ed87dbc234e5`(stop)

## 작업 3 — 위젯 배선 (Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs)
판독 앵커(실측): 63~65행 상수블록 / 115행 `_state` / 770행부근 `_state = Spinning` / 773행 `schedule.Execute(SpinStep).Every(SpinStepMs)` / 778행부근 SpinStep 가드 / 800행부근 `_state = Result` / 808·812행 NotifyFinishedOnce / 734행 OnWindowClosed.

1. 상수 신설(63행 상수블록): `internal const int TickEverySteps = 8;` + `internal const float AutoCloseDelaySeconds = 3f;` — 각 [260차] 근거 주석(틱 ≈8발/초 튜닝 상수 / 사용자 확정: 연출 종료·결과 표시 후 3초).
2. 틱: SpinStep 내 — Spinning 상태에서만, 스텝 카운터(개시 시 0 리셋)가 TickEverySteps 배수마다 `SoundManager.Instance?.PlayUI("roulette_tick");` 1발. CraftingWindowUTK 738행 선례 연산자 형식 그대로.
3. 정지음: `_state = Result` 전환 지점에서 `roulette_stop` 1발(중복 발화 금지 — 상태 게이트).
4. 자동 닫힘: Result 진입에서 1회성 지연 닫기 — schedule.Execute 기반 StartingIn((long)(AutoCloseDelaySeconds*1000)), 콜백에서 UTKWindowBase 정규 닫힘 경로 호출(OnWindowClosed→NotifyFinishedOnce 멱등 재확인). **수동 닫힘 선행 시 중복 닫기 없음**(닫힘 1회 보장 플래그 또는 상태 게이트 — Close 재진입 안전 확인 후 구현). using 필요 시 추가.
5. SoundManager 부재 씬: `Instance?.` null세이프 — 경고 스팸 금지.
6. DailyRouletteSystem.cs·기존 연출 배선(OnRouletteStarted/NotifyRouletteFinished) 무변경.

## 작업 4 — 신규 소스핀 테스트
`Assets/Scripts/Tests/EditMode/RouletteSfxAutoClose260Tests.cs` — 소스스캔(CookingWindowFigmaPhase4Tests 선례): ①AutoCloseDelaySeconds=3f ②TickEverySteps=8 ③"roulette_tick"/"roulette_stop" 문자열 ④Instance?. PlayUI 형식 ⑤Result 지점 정지음 호출 ⑥지연 닫기 schedule 존재. .cs.meta는 259차 선례(수기 32hex guid 하이픈 금지). DailyRoulette258Tests 사전 스웹(`grep -n "TickEverySteps\|AutoClose\|PlayUI" Assets/Scripts/Tests/EditMode/DailyRoulette258Tests.cs`) — 파손 핀 있으면 갱신.

## 산출물(필수)
신설/수정 파일 경로 / diff 요약 / 테스트 명세 / 범위 준수 선언 / **컴파일 미실행 명시(부모 담당)**. 한국어.
