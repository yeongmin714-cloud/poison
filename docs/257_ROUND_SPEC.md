# 257차 라운드 스펙 — 병사/몬스터 상태이상 일반화 + 체력바 위 미니 상태이상 인디케이터

> 사용자 확정(①): 플레이어의 가스/폭탄·독 계열 공격도 병사/몬스터에 적용. 플레이어 기존 상태이상 UI는 유지.
> 정책: docs/AGENT_DELEGATION_POLICY.md — 구현/QA 분리, 컴파일/EditMode는 별도 QA, Play 별도 승인.

## 실측 (Phase 0 완료 — 부모 판독)
- PlayerStatusEffectSystem(492행): 전체 static 싱글톤. StatusEffectId 14종(Bleeding/Poisoning/Slowness/Exhaustion/Fracture/Daze/Hunger/Burn/Hypothermia/Terror/Infection/Weaken/Drunkenness/BrittleDefense).
- StatusEffectBarUTK(560행): IconSize 44·IconGap 6 · `internal static Color EffectColor(StatusEffectId)`(:185 — 14종 hex) = 아이콘 색 어휘.
- 체력바: GuardHeadUI(69행, IMGUI OnGUI — 병사 머리 위 이름+Lv+HP바, MonsterHeadUI 패턴)·MonsterHeadUI(몬스터 동일). **UTK 아님 — OnGUI 렌더 패스**.
- 부여 경로: GasCloudLauncher(:135~ — isPlayer 게이트로 PlayerStatusEffectSystem.AddEffect)·Bomb(:188)·MonsterSkillSystem(:714 — 유지: 몬스터 스킬은 플레이어만).

## Task A — 시스템 일반화 + 부여 확장 (Systems)
1. 신규 `Assets/Scripts/Systems/StatusEffectVocabulary.cs`: EffectColor 14종 + 아이콘 시각 어휘 상수(IconSize 44/Gap 6 근거 기록) 이관 — 단일 소스. StatusEffectBarUTK.cs는 이 헬퍼로 위임(1점 수정 — 내부 EffectColor 유지 시그니처, 반환 위임. UI→Systems 참조 허용).
2. 신규 `Assets/Scripts/Systems/CombatantStatusEffectSystem.cs`(MonoBehaviour 컴포넌트, GuardPlaceholder/몬스터에 부착): 인스턴스 저장소(Dictionary<StatusEffectId, 남은시간>)·AddEffect/RemoveEffect/HasEffect/GetRemainingSeconds(static Player API와 동일 시그니처 체계)·OnChanged 이벤트·틱(Update — deltaTime)·**DoT 효과**(Burn/Poisoning = 초당 피해 → 대상 TakeDamage — 수치는 가스/폭탄 기존 계약 참조)·Daze/Slowness = 이동속도 계수(Getter로 제공 — 이동 시스템 연동은 GuardPlaceholder 속도 산식 1점 훅, 전면 리스타일 금지).
3. 부여 확장(사용자 ①확정): GasCloudLauncher/Bomb(+독류 계열 전수 grep — PotionType.Poison 등)의 대상 선별에서 병사(GuardPlaceholder)/몬스터(hit 대상 타입 판별 부)에도 CombatantStatusEffectSystem.AddEffect — 플레이어 경로 무손상(isPlayer 분기 유지). 몬스터 스킬(→플레이어)은 유지.
4. 부착: GuardPlaceholder Awake/스폰 경로 + 몬스터 엔티티(스폰 시스템 grep)에 컴포넌트 자동 부착(중복 방지 Ensure).
5. 계약테스트: Tests/EditMode/CombatantStatusEffect256... → 이름은 257차: CombatantStatusEffect257Tests.cs — AddEffect/만료/DoT 틱/부여 확장 소스핀. 기존 StatusEffectBarTests/PlayerStatusEffect 테스트 충돌 확인.
금지: PlayerStatusEffectSystem.cs 시그니처/동작 변경(위임만), StatusEffectBarUTK는 위임 1점 외 변경 금지, GuardHeadUI/MonsterHeadUI(Task B 소유) 편집 금지.

## Task B — 체력바 위 미니 인디케이터 (표시)
1. GuardHeadUI.cs/MonsterHeadUI.cs의 OnGUI에 **미니 상태이상 행** 추가 — HP바 바로 위(사용자 지시 "체력바 위"), 동일 어휘(StatusEffectVocabulary 색)·축소 크기(IconSize 44의 약 1/3 = 15~16px — "아주 작게", 정확값은 HP바 높이 대비 판정 근거 기록)·간격 축소(6→2). 활성 이펙트 있을 때만 그림(0건 = 미표기). CombatantStatusEffectSystem 구독/폴링(GetActiveEffects 목록).
2. 플레이어는 기존 StatusEffectBarUTK 유지(신규 미니 없음 — 사용자 "플레이어 상태이상 유지" 지시). 
3. 마커: [257차 P-B] + 첫 표시 로그 1행("[257차][MiniStatus] guard=<n> 표시 id=<ids>") — 다음 Play 판독.
4. 계약테스트: MiniStatusIndicator257Tests.cs — 미니 행 소스핀(OnGUI 배선/축소 상수/어휘 공유 참조)·비활성 미표기 핀.
금지: GasCloudLauncher/Bomb/PlayerStatusEffectSystem/StatusEffectBarUTK/CombatantStatusEffectSystem(Task A 소유) 편집 금지.
## 공통
- 완료 기준: 컴파일 CS0(별도 QA 런) + baseline 1:1 + 신규 테스트 GREEN. Play(머리 위 미니 표시 체감)는 별도 승인.
