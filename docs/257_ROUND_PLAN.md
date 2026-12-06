# 257차 라운드 계획 — 병사/몬스터 상태이상 일반화 + 체력바 위 미니 상태이상 인디케이터

> 사용자 요구: ①플레이어 상태이상 UI는 현행 유지 ②병사도 상태이상에 빠질 수 있게 ③빠졌을 때 지금 상태이상 UI(StatusEffectBarUTK)와 동일 형태·아주 작은 크기로 체력바 위 표시(플레이어+몬스터).
> 계획 문서 — 실행은 승인 후 구현/QA 분리 위임(docs/AGENT_DELEGATION_POLICY.md).

## 실측 기반 (부모 판독 — 2026-12-04)
- **지금 상태이상 UI** = StatusEffectBarUTK(560행, [63-B] — HUD 시계 하단, 아이콘 호버 툴팁, 갱신 = PlayerStatusEffectSystem.GetActiveEffects()).
- **상태이상 시스템** = PlayerStatusEffectSystem(492행) — **전체 static 싱글톤**(static _effects·AddEffect/RemoveEffect/OnChanged) — 플레이어 전용. 병사/몬스터는 상태이상 보유 구조 자체가 없음(GuardPlaceholder StatusEffect 참조 0건).
- **부여 경로 3종 모두 플레이어만 대상**: GasCloudLauncher(:143 Poisoning/Daze)·Bomb(:188 Burn)·MonsterSkillSystem(:714 Slowness/Weaken).
- **체력바** = 이름표 계열: NameplateDisplay.cs·GuardHeadUI.cs·GhostHpDisplay.cs — 병사/영주 머리 위 표시 시스템 존재. 몬스터 체력바의 정확 엔티티는 Phase 0 판독(MansterPlate 계열 테스트 존재 — MonsterPlateStatsRemovedTests).

## Phase 0 — 실측 보강 (부모 판독, 위임 전)
- NameplateDisplay/GuardHeadUI 체력바 렌더 방식(UI overlay? world-space? 앵커 규약) + 몬스터 엔티티와 체력바 연결 구조.
- 플레이어 머리 위 체력바/이름표 존재 유무(사용자 지시 "플레이어 체력바 위" 대상 확정).
- StatusEffectBarUTK 아이콘 어휘(아이콘 크기·간격·색 상수) — 미니 버전 축소 스케일 산출.

## Phase 1 — 상태이상 시스템 일반화 (플레이어 유일 소스 유지)
- 신규: `CombatantStatusEffectSystem`(컴포넌트형 — GuardPlaceholder/몬스터 엔티티 부착, 인스턴스 저장소). 이펙트 정의(시간·해제·중첩 규칙)는 PlayerStatusEffectSystem의 기존 계약 재사용 — **플레이어 static 시스템·기존 UI·부여 경로 100% 무손상**(사용자 지시 "플레이어는 유지").
- 부여 경로(스코프 확인 필요 — 아래 확인 1개): 가스/폭탄·독류 공격의 대상 선별 로직에 병사/몬스터 추가(플레이어 지시가 새 계약) 또는 시스템·표시만 준비.
- 상태이상 실제 효과(이동/공격력 변화)의 병사 반영: StatusEffectId별 효과가 PlayerCombat 전용 로직이면 병사용 최소 효과(이동속도/공격력 수치 계열만) 적용 — 전면 리스타일 금지.

## Phase 2 — 체력바 위 미니 상태이상 인디케이터
- 신규: `MiniStatusIndicatorUTK`(StatusEffectBarUTK와 **동일 아이콘 어휘** — 아이콘 소스/색/간격 상수 공유, 축소 스케일 — "동일 형태·아주 작게"). 호버 툴팁은 축소본에서 생략(멱등 유지) — 표기 여부는 사용자 확인.
- 위치: 이름표/체력바 상단(머리 위 표시부) — GuardHeadUI/NameplateDisplay 앵커에 통합. 플레이어 머리 위에도(Phase 0 판정 기반).
- 표시 규칙: 활성 이펙트 있을 때만 표시(0건 = 숨김), 남은 시간 만료 시 철거(기존 StatusEffectBarUTK 218행 계약 동일).

## Phase 3 — QA/게이트
- 각 Phase 구현/QA 분리 위임. 컴파일 CS0 + EditMode 전수 baseline(19건) 1:1 + 신규 계약테스트(시스템 일반화·미니 인디케이터 배선).
- Play는 별도 승인(머리 위 미니 표시 체감).

## ⚠ 확인 1개 (스코프)
**병사/몬스터에게 상태이상을 부여하는 원이 무엇인가요?**
①플레이어의 가스/폭탄·독 계열 공격도 병사/몬스터에 적용(대상 선별 확장 배선 포함) — 기본 가정
②시스템·표시만 먼저 준비하고 부여 경로는 별도 지시
③기타(몬스터 스킬이 병사에도 발동 등)
→ 답변 주시면 그에 맞춰 Phase 1 부여 경로를 배선합니다. 미답변 시 ①로 진행하겠습니다.
