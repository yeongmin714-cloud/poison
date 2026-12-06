# 256차 라운드 스펙 — 피격/공격 후 장비 위치 벗어남(플레이어+병사) 진단·수리

> 사용자 요구: 장비 장착 후 피격하거나 공격하면 장착이 벗어나는 현상 — 피격/공격 후에도 장비 위치가 유지되게. 플레이어·병사 둘 다.
> 정책: docs/AGENT_DELEGATION_POLICY.md — 구현/QA 분리 위임, 컴파일/EditMode는 별도 QA(부모 게이트), Play는 별도 승인(다음 Play에서 진단 로그 판독).

## 배경 증거 (부모 판독 실측)
- 양 시스템 모두 **본 부착** 구조: GVS `Instantiate(prefab, bone)`+`localPosition=zero`+`FitBodyGearPosition`(GVS:317, 원장:462) — desired(world) = bone.position + 고정 오프셋 → **부모 본 localOffset으로 봉인**. AVAS `Instantiate(bonePrefab, bone)`(AVAS:594) + `SnapVisualToBone`(:997).
- **구조적 결함(가설의 핵)**: 재부착/재피팅이 **애니메이션 포즈 중(피격·공격 애니)**에 실행되면 그 포즈의 bone.position 오차가 localOffset에 계산돼 봉인 → 이후 idle 포즈에서 장비가 벗어남. "공격이후에 벗어나있는" 실측 양상과 일치.
- 재부착 트리거 후보(유력): ①피격 → 내구도 감소(EquipmentDurabilitySystem) → 장비 상태 이벤트 → AVAS/GVS 동기화가 상태 변화를 슬롯 변화로 오판 → 파괴·재부착 ②공격 → 무기 경로 재부착(무기는 TransientRefitRoutine에서 제외 — AVAS:431 `slot==Weapon continue` → 무기는 별도 시스템 — 찾아야 함) ③AVAS SyncTick(watchdog 0.5s→SyncTick)/GVS SyncGuard(SyncIntervalSec 주기)의 비교 로직이 재부착 유발.
- 런타임 재피팅 경로: AVAS TransientRefitRoutine(422 — fullBody 계약 초과 1회 한정)·AttachRoutine(1575)·SyncTick / GVS Update(140 — SyncIntervalSec 주기 SyncGuard 전수).

## Task A — 플레이어(AVAS + 무기 경로)
1. 진단 선심(다음 Play 판독용): AttachRoutine 진입/완료·TransientRefitRoutine 발화·SyncTick의 재부착 판정 지점·DestroySlotVisuals 호출 시 각 1행 로그 "[256차][AVAS] <지점> slot=<s> itemId=<i> 이유=<d>". 피격→내구도→재부착 연결 확인: EquipmentDurabilitySystem의 이벤트 → EquipmentManager → AVAS 경로 grep + 로그.
2. 무기 경로 특정: 공격 시 무기 비주얼(손본 부착)을 재부착하는 시스템 특정(WeaponEquipManager/Hotbar/공격 이벤트) + 동일 선심.
3. 근원 수리: ①재피팅을 애니 포즈에서 봉인하지 않게 — 재부착/재피팅 시 피팅 기준을 포즈 독립적으로: idle 대기 프레임까지 지연 후 피팅하거나, 피팅 산식을 bone.position 현재값 대신 **바인드/기준 포즈 오프셋 상수** 기반으로(기존 [218차] 상수 계열 유지) ②불필요한 재부착 제거: 내구도 감소 같은 상태 변화가 슬롯 변화(아이템 교체)와 동일 처리되지 않게 비교 로직 수리. 판정 불가분은 선심만 + 사유 보고.
## Task B — 병사(GVS)
1. 진단 선심: SyncGuard의 재부착 판정 지점·DestroySlotVisuals/FitBodyGearPosition 재호출 시 로그 "[256차][GES] <지점> guard=<n> slot=<s> 이유=<d>".
2. 피격/공격 시 병사 장비가 재부착되는 경로 특정(GuardPlaceholder 장비 필드 변화? 데미지 이벤트? IsAlive 재스폰?) — 선심으로 국소화.
3. 근원 수리: FitBodyGearPosition의 포즈 의존 제거(동일 원칙 — 재피팅은 idle/기준 포즈에서, 또는 기준 상수 기반) + 불필요 재부착 제거. 판정 불가분은 선심만.
## 공통
- 금지: 공용 UTK 파일·255차 산출물(CraftingWindowUTK 등) 편집, git·Unity 배치.
- 계약테스트: 각 Task별 신규 1파일 — 재피팅 포즈 독립 계약(소스핀: idle 지연/기준 상수 경로) + 선심 마커 핀.
- 완료 기준: 선심 마커 배선 완료 + 판정 가능한 코드 레벨 결함은 수리 + 컴파일 CS0 + baseline 1:1(다음 QA 런).
