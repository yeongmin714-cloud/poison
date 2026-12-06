# [262차] 라운드 스펙 — 쇼크웨이브 VFX 팩 적용·홀로그램 유지·검 그립 반전·크래프트 결과 재료가방·룰렛 비율·재료그리드 정합

> 기원: 사용자 6건 요구(2026-12-06). 진실원 실측 병기, 미확정 부분은 지시서에서 소스 확인 후 수리.

## Phase A — 쇼크웨이브 VFX 팩 적용 (사용자 추가 에셋)
- 에셋: `Assets/Vefects/Easy Shockwaves VFX URP` (URP VFX 프리팹 다수 — VFX_Shockwave_02~_XX_[색]_[Big/Small]_1s.prefab + WAV)
- 대상 ①전리품 스폰 링: `LootSpawnFX.SpawnGoldRing` 트리플 캐스케이드(0.8/1.4/2.2m 절차 지오메트리)+ShockwaveRingFX(110행) ②병사 걸음 원형: CombatFxMoveRing 계열(CombatFXGate/CombatVFXController — CombatFxMoveRingPhaseFTests로 구현 위치 특정)
- 방식: 절차 링을 VFX 프리팹 스폰으로 대체(로드 실패 시 기존 절차 폴백 유지 — 46차 에셋-only 계약 존중: 파티클은 에셋 프리팹). 색 배정: 전리품=골드/옐로 계열, 병사 걸음=서브틀한 흰/청 계열(팩에 없으면 무채색 계열 선택 — 선택 근거 보고). 프리팹 풀/머티리얼 인스턴스 관리 기존 관행 준용.

## Phase B — 건물 배치 후 홀로그램 유지
- 현황(실측): ConstructionHologram — 배치 확정 시 Confirmed 홀로그램 보존(166차 A), **완료 이벤트 매칭 시 ghost 파괴**(49행) → 실물 건물로 교체.
- 수리: 배치 완성된 건물이 홀로그램 형태로 남도록 — 완성 건물 렌더러에 홀로그램 틴트/머티리얼 적용(기존 홀로그램 계약색 승계) 또는 ghost 비파괴 전환. 소스에서 완성 경로 확인 후 최소 변경. ghost 유지가 기존 시공 로직과 충돌하면 "완성 건물에 홀로그램 머티리얼 적용"이 우선.

## Phase C — 검 그립 반전 (칼날이 몸 → 바깥)
- 현황(실측): WeaponEquipManager 그립 포즈 테이블(_gripTable — 타입별 localPosition/localRotation) + GLB bounds 자동 그립 정렬(최장축=그립축·최하단부=그립부 앵커). 검이 몸 방향으로 칼날이 향함 = 그립 회전 180° 역전(또는 bounds 끝점 판정 반전).
- 수리: 검(Weapon) 타입 그립 localRotation 반전(축은 bounds 최장축 기준 실측 — 축 오류 금지) 또는 tip/grip 끝점 선택 반전 중 소스 구조에 맞는 최소 변경. [262차][Grip] 실측 로그로 팁 방향 검증 가능하게.

## Phase D — 크래프트 결과 → 재료가방 표시
- 현황(실측): CraftingHelper.CraftAlchemy 167행·CraftWeapon 252행 — 결과를 `inventory.AddItem`(플레이어 인벤)로 귀속. 재료가방=크래프트벤치보유재료창(§201 — 인벤가방 별도).
- 수리: 제작 성공 시 **결과 아이템이 재료가방(벤치 저장고) 그리드에 뜨도록** — 제작 결과를 벤치 저장고에 적재 + 저장고 그리드가 음식/장비/약물 등 전 아이템 타입을 표시(현재 재료 전용 필터/제약이 있으면 제거). 데이터 소유(저장고 리스트)는 소스에서 특정 후 최소 변경. 인벤 귀속 기존 경로 유지 여부는 이중 지급 방지 관점에서 결정(둘 다면 중복 — 보고서에 명시).

## Phase E — 룰렛 창 세로 짤림 수정 (비율 유지)
- 현황(실측): DailyRouletteUTK WinW=498/WinH=757 고정 프레임리스 창, left=screenW*0.5−WinW*0.5(737행) — 세로 757이 화면 대비 과대해 하단 짤림.
- 수리: **비율 유지 fit-scale** — 개방 시(및 해상도 변화 시) 패널 가용 높이 대비 scale=min(1, fit)을 창 루트에 적용(UIElements style.scale — UTKWindowBase 구조 확인 후 최소 침투). WinW/WinH 상수·내부 배치 무변경(스케일만).

## Phase F — 재료그리드 내부 피그마 정합
- 진실원: CraftBenchStorageCellFigma242Tests 핀(셀 r9.6·#21262D@0.60·stroke #30363D@0.50 1.2·아이콘 81.6 인셋0·카운트 박스 right7.6/bottom4.6/h17) + docs/figma_truth_259/digest_64_337·digest_63_5 저장고 셀 값 + CookingWindowUTK 선례.
- 수리: 재료그리드 **셀 내부**(아이콘 박스·카운트 배지·티어스트립·패딩 간격)를 진실원과 전수 대조해 이탈분 수리 — 벤치 보유재료 그리드(CraftBenchBaseUTK 계열)와 신규 패널 재료가방(Alchemy/WeaponCraftingPanelUTK) 모두 감사. 이탈 0이면 "이탈 없음" 보고(무수리 정직 기록).

## 공통
- 검증: 컴파일 error CS=0(부모 배치) + 전수 EditMode(baseline 19건 1:1·신규 실패 0) + 신규 소스핀 + FitDump류 행위 증거는 구현 단계 로그.
- Play 게이트(사용자): ①쇼크웨이브 체감(전리품/걸음) ②배치 건물 홀로그램 유지 ③검 칼날 바깥 방향 ④제작 결과 재료가방 표시 ⑤룰렛 세로 안 짤림 ⑥재료그리드 정합 체감.
- 커밋 승인 게이트 유지.
