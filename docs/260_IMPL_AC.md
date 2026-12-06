# [260차] 구현 지시서 A+C — 말 좌석 정합 + 상태이상 원형 정렬

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수(구현 서브). 커밋/add 금지. 스펙: docs/260_ROUND_SPEC.md.

## Phase A — 말 탑승 좌석 (범위: Assets/Scripts/Systems/HorseMountSystem.cs + 핀 갱신만)

**사전 스웹 필수**: `grep -n "SeatZOffset\|ResolveSeatY\|SeatFallbackY\|SeatYInset\|localPosition" Assets/Scripts/Tests/EditMode/HorseMountSeatSnapRecoverTests.cs` — 이 테스트가 좌석 상수/산식을 핀하면 갱신(핀만, 로직 무변경). 다른 말 테스트(MountKick 등)도 `Seat` 키워드 전수 스웹.

**현재 코드(실측)**:
- 520행: `_playerT.localPosition = new Vector3(0f, ResolveSeatY(h), SeatZOffset);` — z=SeatZOffset(0.2)는 말 로컬 → 말 스케일(×~2.11) 상속으로 월드 ~0.42m 전방. 안장 시각물은 bounds 중심을 말 루트 x/z에 정렬(481행 `desired = (root.x, backY, root.z)`).
- ResolveSeatY(489~501행): 안장 bounds 상단 → 말 로컬 y − SeatYInset. x/z 미취급.
- SeatZOffset 주석: "안장 중심(말 중심)에서 앞쪽에 앉힘"(101~104행).

**수리(최소 변경)**:
1. 좌석 x/z를 **SaddleVisual bounds 중심의 말 로컬 좌표**에서 파생 — ResolveSeatY를 확장해 Vector3 반환(예: `ResolveSeatLocal(HorseEntity h)` — x=안장중심로컬.x, y=안장상단로컬.y−SeatYInset, z=안장중심로컬.z+SeatZOffset). InverseTransformPoint(bounds.center) 사용(500행 선례).
2. `SeatZOffset` 재정의: 안장 중심 기준 전방 미세 트림 — **기본 0으로 변경** + 주석 갱신(의미: [260차] 안장 시각물 중심 기준 파생, 전방 트림용 — 부호/값은 Play 체감 후 튜닝). **부호 확정 없는 임의 트림 금지.**
3. 폴백 경로(안장 부재): 기존 계약 유지 — (0, SeatFallbackY, 기존 z값 그대로). 폴백 z 변경 금지.
4. 진단 로그: Mount에서 1회성 `Debug.Log($"[260차][Seat] saddleLocal=({x:F3},{z:F3}) seatLocal=({lp.x:F3},{lp.y:F3},{lp.z:F3}) horseScale={s:F3}")` — 실측 확인용(상시 유지, [260차] 마커).
5. localRotation=identity(521행) 무변경. 하차/스케일 복원 로직 무변경.

**검증**: `bash compile_test.sh` → compile.log error CS=0(후속 오류 소멸까지).

## Phase C — 상태이상 원형 정렬 (범위: Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs + 핀 갱신만)

**사전 스웹 필수**: StatusEffectBarFigma315Tests(48·50·53~54행 — `host.style.borderTopLeftRadius ... = 22f;` 핀은 본 수리로 파손 예정 — 자식 기준으로 갱신)·MiniStatusIndicator257Tests·HudBottomAnchorTests·DailyRoulette258Tests(BuildGlyphWithColor 사용처) — `grep -n "r22\|22f\|0x1C232C\|IconSize\|StatusRing\|StatusArc" <테스트들>`.

**현재 코드(실측, BuildIcon 236~298행)**: host 44×44(bg #1C232C + border 1.8 의미색 + r22 = 원1) + ring 텍스처(absolute 0,0 44×44 = 원2 — HudGaugeRing 128px 텍스처에 4px 인셋 → 실제 원 지름 41.25) + arc(UTKGaugeStripArc, absolute 0,0 44×44) + 글리프(중앙 20×20). **원1(44)과 원2/아크(41.25) 지름 차 2.75px = 어긋난 중첩 체감.**

**수리(최소 변경)**:
1. 신규 상수: `internal const float RingTexInsetRatio = 4f / 128f;`(HudGaugeRing 텍스처 실측 진실원 — 128px 캔버스 4px 인셋) + 파생값 `RingInsetPx = IconSize * RingTexInsetRatio`(≈1.375)·원 지름 `IconSize - 2f*RingInsetPx`(≈41.25).
2. 신규 자식 요소 `StatusCircle`(name="StatusCircle"): absolute, left/top=RingInsetPx, width/height=IconSize−2×RingInsetPx, bg Hex(0x1C232C), border 1.8 의미색(기존 c), radius=(지름/2)(≈20.625). pickingMode Ignore.
3. **host에서 bg/border/radius 제거**(투명 히트 영역 전용 — pickingMode Position 유지). margin(IconGap) 유지.
4. ring/arc/글리프/호버/툴팁 무변경. BuildGlyph/BuildGlyphWithColor(258차 위임점) 무접촉. MiniStatus(257차 GuardHeadUI/MonsterHeadUI) 무접촉.
5. 링 텍스처 부재 폴백 경로(ringTex==null 시 아크만)에서도 StatusCircle이 원 외곽을 제공 — 정렬 계약 유지 확인.

**검증**: `bash compile_test.sh` → error CS=0.

## 산출물(필수)
수정 파일 경로+diff 요약(+N/−N) / 핀 갱신 명세(파일+행) / 컴파일 증거(compile.log error CS 수) / [260차][Seat] 프로브 로그 발췌(Phase A — 컴파일 런 로그상 로그는 없으므로 산식 설명으로 대체 가능) / 범위 준수 선언. 한국어.
