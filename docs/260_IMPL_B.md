# [260차] 구현 지시서 B — 룰렛 사운드 + 자동 닫힘

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수(구현 서브). 커밋/add 금지. 스펙: docs/260_ROUND_SPEC.md.

## 범위 파일
- `Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs` (위젯 배선)
- 신규 에셋: `Assets/Resources/Audio/SFX/SFX_Roulette_Tick.wav`·`SFX_Roulette_Stop.wav` + `Assets/Settings/Sounds/roulette_tick.asset`·`roulette_stop.asset` + AudioConfig asset clips 등록
- 신규 테스트(소스핀): `Assets/Scripts/Tests/EditMode/RouletteSfxAutoClose260Tests.cs`
- (핀 파생 시) 기존 룰렛 테스트 갱신 — 핀만

## 사전 스웹 필수
`grep -n "SpinDurationSeconds\|SpinStepMs\|NotifyFinishedOnce\|OnWindowClosed\|Close" Assets/Scripts/Tests/EditMode/DailyRoulette258Tests.cs` — 파손 예정 핀 갱신. SoundManager 사용 선례: CraftingWindowUTK 738행 `SoundManager.Instance?.PlaySFX("craft_success")`.

## 클립 설치 절차(순서 계약 — meta 함정 방지)
1. 감독자 생성 클립 복사: `/home/korea/tmp/sfx260/roulette_tick.wav` → `Assets/Resources/Audio/SFX/SFX_Roulette_Tick.wav`, `roulette_stop.wav` → `SFX_Roulette_Stop.wav`. **wav .meta 수기 작성 금지(113차 함정)** — 아래 배치컴파일에서 Unity 임포트로 자동 생성.
2. `bash compile_test.sh` 1회 — 임포트 유발 → `cat Assets/Resources/Audio/SFX/SFX_Roulette_Tick.wav.meta`에서 guid 판독(32hex).
3. `roulette_tick.asset`·`roulette_stop.asset` 신설 — 기존 `Assets/Settings/Sounds/ui_close.asset` YAML을 템플릿으로 복제 후 필드 교체: soundId=`roulette_tick`/`roulette_stop`, soundType=UI(SoundType.cs 확인), clip=위 guid 참조(기존 asset의 clip 참조 형식 그대로), volume 1, pitchMin=pitchMax=1, loop=false, spatialBlend=0. ScriptableObject asset YAML은 수기 허용(기존 형식 복제).
4. AudioConfig asset 위치 확인(`find Assets -name "*.asset" | xargs grep -l "AudioConfig" 2>/dev/null` 등) — `clips` 리스트에 신규 2건 guid 참조 append(YAML 편집).
5. 재컴파일 — GetSoundData 조회 성립 경로(clip 필드 존재 시 절차 생성 미사용 — SoundClipData.cs 확인).

## 위젯 배선 (DailyRouletteUTK.cs)
**현재(실측)**: SpinStep schedule(773행, 16ms)·Result 진입(800행)·NotifyFinishedOnce(808·812행)·OnWindowClosed(734행).
1. **틱**: Spinning 중 SpinStep에서 스텝 카운터 — `internal const int TickEverySteps = 8;`(≈8발/초, 튜닝 상수)마다 `SoundManager.Instance?.PlaySFX("roulette_tick")`(선례 연산자 형식 그대로 — PlayUI/PlaySFX는 등록 asset의 soundType과 일치시킬 것). Waiting/Result 상태에서 틱 없음. 카운터는 개시 시 리셋.
2. **정지음**: Result 진입 지점(800행 부근)에서 `roulette_stop` 1발 — 중복 발화 금지(상태 게이트).
3. **자동 닫힘**: Result 진입에서 1회성 지연 닫기 — `internal const float AutoCloseDelaySeconds = 3f;`(사용자 확정: 회전 연출 종료·결과 표시 후 3초). schedule.Execute 기반 1회성(StartingIn(ms)) — **UTKWindowBase 정규 닫힘 경로 사용**(OnWindowClosed→NotifyFinishedOnce 멱등 보장 재확인). 조기 닫힘 폴백(746행 부근)과 충돌 없게 — 수동 닫힘 선행 시 스케줄 무효(멱등 가드: 닫힘 1회 보장 플래그 또는 상태 게이트).
4. SoundManager 부재 씬: `Instance?.` null 조용 스킵 — 경고 스팸 금지.
5. 기존 연출/시스템 배선(OnRouletteStarted 구독·NotifyRouletteFinished) 무변경 — DailyRouletteSystem.cs 무접촉.

## 신규 소스핀 테스트 (RouletteSfxAutoClose260Tests.cs — 소스스캔 방식, CookingWindowFigmaPhase4Tests 선례)
- AutoCloseDelaySeconds=3f 상수 존재 / TickEverySteps=8 존재 / "roulette_tick"·"roulette_stop" 문자열 존재 / Result 지점 PlaySFX/PlayUI 호출 / SoundManager.Instance?. null세이프 형식 / 기존 연출 배선 문자열 무손상. NUnit 함정 주의(Within=EqualTo 계열만).
- .cs.meta: 259차 선례(수기 32hex guid, 하이픈 금지) 또는 Unity 재생성 — 컴파일 통과 기준.

## 검증
`bash compile_test.sh` → compile.log error CS=0(임포트 후 asset YAML 작성 전후 총 2회 이상 — 후속 오류 소멸 재확인).

## 산출물(필수)
수정/신설 파일 경로 전체 / wav guid·asset guid 기록 / AudioConfig 등록 확인 방법 / diff 요약 / 컴파일 증거 / 신규 테스트 명세 / 범위 준수 선언. 한국어.
