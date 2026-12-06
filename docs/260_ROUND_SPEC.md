# [260차] 라운드 스펙 — 말 좌석 정합·룰렛 사운드/자동닫힘·상태이상 원형 정렬·장비 부착 진단

> 기원: 사용자 4건 요구 + 계획 승인(사운드=에이전트 생성 확정, 닫힘=연출 종료 후 3초 확정).
> 계획 원문: ~/.hermes/plans/2026-12-06_101030-round260-4fix.md / 위임 지시서: docs/260_IMPL_AC.md·260_IMPL_B.md·260_IMPL_D.md
> 진실원(실측): HorseMountSystem 448~525행(좌석/안장 부착)·StatusEffectBarUTK 236~298행(아이콘 3층)·HudGaugeRing.png(vision 실측 128px/4px 인셋/링 지름 120px)·SoundManager/SoundClipData/AudioConfig 전수 판독.

## Phase A — 말 탑승 좌석 정합 (Assets/Scripts/Systems/HorseMountSystem.cs 단일)
- 문제: 좌석 localPosition z=SeatZOffset(0.2, 말 로컬) — 말 루트 스케일(×~2.11) 상속 → 월드 ~0.42m 전방. 안장 시각물은 bounds 중심을 말 루트 x/z에 정렬(481행) → 좌석이 안장 중심보다 크게 전방(머리 방향 체감).
- 수리: 좌석 x/z를 SaddleVisual bounds 중심의 말 로컬 좌표에서 파생(단일 앵커). SeatZOffset 재정의=안장 중심 기준 전방 미세 트림(기본 0). SeatYInset(0.08)·안장 부재 폴백(기존 고정 계약) 유지. 진단 로그 [260차][Seat] 1회성.
- 핀: HorseMountSeatSnapRecoverTests 사전 스웹 필수.

## Phase B — 룰렛 사운드 + 자동 닫힘 (DailyRouletteUTK.cs + 사운드 에셋)
- 사운드: 감독자 생성 클립(/home/korea/tmp/sfx260/roulette_tick.wav 45ms·roulette_stop.wav 200ms — 44.1kHz mono 16bit -6dBFS)을 Assets/Resources/Audio/SFX/로 이관(SFX_Roulette_Tick/Stop). SoundClipData asset 2건 신설 + AudioConfig.clips 등록. 위젯에서 `SoundManager.Instance?.PlaySFX/PlayUI("roulette_tick"|"roulette_stop")` — null 조용 스킵.
- 틱: Spinning 중 SpinStep(16ms) 카운터 N=8(internal const TickEverySteps)마다 1발. 정지: Result 진입 시 roulette_stop 1발.
- 자동 닫힘: Result 진입에서 1회성 지연 닫기(3초, internal const AutoCloseDelaySeconds=3f) — UTKWindowBase 정규 닫힘 경로(OnWindowClosed 멱등 보장), 수동 닫힘 선행 시 중복 없음.
- 핀: DailyRoulette258Tests 사전 스웹 + 신규 소스핀.

## Phase C — 상태이상 원형 정렬 (Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs 단일)
- 근원(실측): 호스트 자체 border 원(지름 44 전체·r22·의미색 1.8) vs HudGaugeRing 텍스처 원(44 요소에서 지름 41.25 — 128px 텍스처 4px 인셋) — 지름 차 2.75px = "두 원 어긋난 중첩". 아크(UTKGaugeStripArc)는 HUD 선례로 링과 상호 정렬 — 무접촉.
- 수리: 장식 원을 신규 자식 StatusCircle(left/top=1.375, 지름 41.25, r≈20.625, bg #1C232C + 의미색 스트로크 1.8)로 이전, 호스트 bg/border 제거(호스트=히트 영역). 상수 단일화 RingTexInsetRatio=4f/128f. 글리프(258차 위임점)·호버 무변경.
- 핀: StatusEffectBarFigma315Tests r22/Hex(0x1C232C) 핀 파생 갱신(자식 기준) — 같은 턴.

## Phase D — 플레이어 장비 부착 진단 (수리 없음 — 증거 수집만)
- 에디터 배치 프로브 [260차][FitDump]: AVAS fit 후 슬롯별 visual world bounds vs 대상 본 위치 대조(오프셋 벡터·크기 비율) — Probe248/249 선례 패턴. 산출물=편차 리포트. 수리 방향은 리포트 후 사용자 확인.

## 공통
- 검증: 컴파일 error CS=0(Phase마다) + 전수 EditMode(baseline 19건 1:1·신규 실패 0) + 신규 핀 판정(QA 서브).
- Play 게이트(사용자 승인 대기): ①말 안장 중앙 착석 ②룰렛 틱+3초 자동 닫힘 ③상태이상 원 1개 정렬 ④장비 부착 체감(진단 리포트와 대조).
- 커밋 승인 게이트 유지. 구현/QA 서브 분리(정책).
