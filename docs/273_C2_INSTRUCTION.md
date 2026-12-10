# 273차 Phase C-2 지시서 — 패링 세로 파동 전환 + 지면 링 이원화 해소

> 스펙 본문: docs/273_ROUND_SPEC.md §4. 진단(C-1) 완료 — 아래 판정을 근거로 수리한다.
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 신규 .meta 금지. 범위 외 금지. 차수 주석 [273차].

## C-1 프로브 판정 (부모 확정 — 근거: TestOutput/probe273.log L583~760 + PNG 7종)
1. **Guard_01 = 평면 빌보드**(bounds 1.084×1.084×**0.284** 깊이 얇음) — 원기둥 아님 → **제거하지 않는다**(최소 변경).
2. Holy hit / Hit_01 / FlatWhite / 절차링 — 전부 평면 또는 구형 확산, 세로 컬럼 없음.
3. **Vertical 프리팹(VFX_Shockwave_Vertical_01_White_Big_1s)은 identity에서도 링 평면이 수직(Z축 법선)** — `Quaternion.LookRotation(dir)`로 dir 방향에 정면 수직 링이 선다(Probe273_Vertical_facing.png 판독).
4. **근원 구조 확정**: PERFECT 패링 시 지면 Flat White 쇼크웨이브가 **2회 발화**(본체 L1527 부근 + `ParryThirdRingRoutine` +0.12s L1111) — 이 지면 링(팽창하는 낮은 벽면=사용자 체감 "원기둥" + 가로 확산)이 두 불만의 공통 근원.

## 수리 지시
### 1. 프리팹 복사 (Resources 로드 가능화)
- `cp "Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_Vertical_01_White_Big_1s.prefab" Assets/Resources/FX/Shockwaves/`
- `cp ".../VFX_Shockwave_Vertical_01_White_1s.prefab" Assets/Resources/FX/Shockwaves/`
- **.meta 없이 복사**(272차 선례 — Unity가 guid 재생성, 머티리얼 참조는 원본 위치 guid로 무손상).

### 2. ShockwaveRingFX.cs — 경로 전환
- L409~410 부근: `ParryShockwaveBigPath` → `"FX/Shockwaves/VFX_Shockwave_Vertical_01_White_Big_1s"`, `ParryShockwaveSmallPath` → `"FX/Shockwaves/VFX_Shockwave_Vertical_01_White_1s"`.
- 주석 갱신 [273차 C2]: 가로(Flat)→세로(Vertical) 전환 근거 — 사용자 "패링시 방패에서 파동이 퍼져나가듯 세로"(272차 요청→273차 수리), C-1 프로브 판정 4번 인용.
- **TrySpawnParryShockwave 회전 지원**: Instantiate 시 회전 인자 추가 — 시그니처는 `TrySpawnParryShockwave(Vector3 pos, bool big, Vector3 facingDir)` 또는 기존 시그니처 유지+오버로드(선택). 회전 = `Quaternion.LookRotation(facingDir)`(기본값 Vector3.forward — EditMode 기존 테스트 무손상). 인스턴스 생성 행의 Quaternion.identity를 교체.

### 3. PlayerCombat.cs — 스폰 위치·회전·서드 링 철수
- 본체 발화(L1527 부근): `TrySpawnParryShockwave(groundP, grade == ParryGrade.Perfect)` → `TrySpawnParryShockwave(p, grade == ParryGrade.Perfect, sparkDir)` — **위치 p(접촉점: 공격자 방향 1m + up 0.9)**, 회전 sparkDir. 절차 폴백 `Spawn(groundP, ...)` 행은 지면 절차 링이므로 **groundP 그대로 유지**(로드 실패 시에만 발화).
- **C3 서드 링 철수**: `StartCoroutine(ParryThirdRingRoutine(groundP))`(L1538 부근) 행과 `ParryThirdRingRoutine` 코루틴 정의(L1104~1117 부근) 전부 제거 — 근거 주석: "[273차 C3] 트리플 링 3박 철수 — 세로 파동 전환으로 지면 링 이원화 해소(267차 '지면 FX = 팩 에셋 단독 위계' 승계). 리듬 역할은 Vertical 프리팹 자체 지속 애니로 승계. [무번호 36-PI3] 근거 승계".
- Guard_01/Holy hit/Hit_01(ParryAssetFX) **무손상** — 프로브 판정 1번.

### 4. 핀 진화 (사전 grep 필수)
- grep 대상: `ParryThirdRing`, `TrySpawnParryShockwave`, `ParryShockwaveBigPath`, `VFX_Shockwave_01_White_Big`, `GroundP`, `36-PI3` — Tests/EditMode 전수.
- 해당 문자열 핀은 [273차] 근거 주석과 함께 승계(예: 경로 핀 → Vertical 경로 문자열로, 호출 핀 → 3-arg 오버로드로). 핀-코드 사전 grep 후 편집.

## 완료 기준 / 증거
- 컴파일 `error CS=0`(로그 경로 제출).
- 수정 파일 목록 + git diff --stat + 범위 준수 선언(Whitelist: ShockwaveRingFX.cs, PlayerCombat.cs, Resources/FX/Shockwaves 프리팹 2, Tests 핀 진화 파일들).
- **금지**: Guard_01/ParryAssetFX 수정, UI 파일(Minimap/Nameplate/Hotbar) 접촉, EditMode 런(QA 몫), 커밋.
