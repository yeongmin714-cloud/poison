# [260차] 구현 지시서 B2 — 룰렛 사운드/자동닫힘 잔여 (1차 위임 타임아웃 이어받기)

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수(구현 서브). 커밋/add 금지. 선행 지시서: docs/260_IMPL_B.md(절차 상세 — 함께 판독).
> **이미 착지된 것(재작업 금지)**: Assets/Resources/Audio/SFX/SFX_Roulette_Tick.wav·SFX_Roulette_Stop.wav + Unity 생성 .meta(10:45 — guid 확보 완료). compile.log error CS=0(10:45).

## 잔여 작업(이 4건만)
1. **SoundClipData asset 2건 신설**: `Assets/Settings/Sounds/roulette_tick.asset`·`roulette_stop.asset` — 기존 `ui_close.asset` YAML 템플릿 복제 후 교체: soundId=`roulette_tick`/`roulette_stop`, soundType(SoundType.cs 확인 — UI 권장), clip=SFX_Roulette_Tick/Stop.wav.meta의 guid 참조(기존 asset clip 참조 형식 그대로), volume=1, pitchMin=pitchMax=1, loop=false, spatialBlend=0.
2. **AudioConfig 등록**: AudioConfig asset 위치 확인 후 `clips` 리스트에 신규 2건 guid 참조 append.
3. **위젯 배선** (`Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs`): 260_IMPL_B.md §위젯 배선 전문 — 틱(Spinning 중 SpinStep 카운터 N=`internal const int TickEverySteps = 8`마다 `SoundManager.Instance?.PlaySFX("roulette_tick")` — PlayUI/PlaySFX는 asset soundType과 일치)·정지음(Result 진입 1발)·자동 닫힘(`internal const float AutoCloseDelaySeconds = 3f`, Result 진입 1회성 지연 닫기 — UTKWindowBase 정규 닫힘 경로, 수동 닫힘 선행 멱등 가드, SoundManager 부재 씬 조용 스킵). DailyRouletteSystem.cs 무접촉.
4. **신규 소스핀 테스트**: `Assets/Scripts/Tests/EditMode/RouletteSfxAutoClose260Tests.cs` — 260_IMPL_B.md §신규 소스핀 목록 그대로. DailyRoulette258Tests 사전 스웹(파손 핀 갱신 시 같은 턴).

## 검증
`bash compile_test.sh` → compile.log error CS=0(후속 오류 소멸까지).

## 산출물(필수)
신설/수정 파일 경로 / wav·asset guid 기록 / AudioConfig 등록 확인 / diff 요약 / 컴파일 증거 / 테스트 명세 / 범위 준수 선언. 한국어.
