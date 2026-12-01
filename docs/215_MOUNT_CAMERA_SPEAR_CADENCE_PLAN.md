# 215차 계획 — 말 탑승 카메라/이동 수리 + 창 콤보 캐던스 수리

> 작성: 2026-11-28 (계획 전용 — 승인 전 구현 0건)
> 근거: 오늘 11-28 12:44 Play 세션 Editor.log(214차 수리 반영 세션) + 정적 코드 실측
> 사용자 보고: ①말 탑승 후 이동 불가 — 탑승 시 카메라 고정+움직임 없음 ②창 2휘두르기 여전히 판정 없음

---

## 판정 요약 (2건 — 모두 근원 확정, 프로브 불요)

| # | 증상 | 근원 | 확정 근거 |
|---|------|------|-----------|
| 1 | 말 탑승 시 카메라 고정·이동 불가 체감 | Mount()가 PlayerMovement **전체 disable** → 카메라 팔로우(LateUpdate)까지 정지 | HorseMountSystem Mount():`_playerMover.enabled = false` + ApplyFollowCamera가 PlayerMovement 소속 |
| 2 | 창 2단 판정 없음(체감) | 214차 게이트 수리는 정상 작동 — 잔여 = **캐던스 불일치**(오프너 3.77s vs 팔로업 윈도우 1.8s) | 로그: 1회 시도는 end-to-end 성공(accepted=2+2단 VFX+follow-up hit resolved), 나머지 시도의 2번째 클릭은 윈도우 만료 거부 |

---

## P-M1 — 말 탑승 카메라/이동 수리

**근원 (확정)**
- `HorseMountSystem.Mount()`: `_playerMover.enabled = false` — PlayerMovement 컴포넌트 전체 비활성.
- 카메라 팔로우는 **PlayerMovement의 LateUpdate(ApplyFollowCamera)** 소속 → 컴포넌트 disable과 동시에 카메라가 동결 = "카메라가 고정되면서" 체감. 플레이어는 말에 부착돼 말이 움직여도 고정 카메라 화면에서는 아무것도 움직이지 않는 것으로 보임.
- 말 이동 자체(Tick)는 정상 호출 증거 있음 — Update의 mounted 분기에서 하차가 발화(로그: `[Horse] 하차` ← Update:345) → Tick 매 프레임 실행 중이었음.
- 기존 탑승 게이트(E침대 :616·구르기 :1243·점프 :1294)는 존재 — 단 **WASD 이동 경로에는 게이트 없음**(지금은 컴포넌트가 꺼져 있어 대신 봉합됐던 것).

**수리**
1. `Mount()`의 `_playerMover.enabled = false` 제거 + `Dismount()`의 재활성 제거(멱등 유지) — PlayerMovement 상시 enabled → 카메라 팔로우 생존.
2. PlayerMovement의 **이동/중력 갱신 경로**에 `HorseMountSystem.IsMounted` 게이트 추가(탑승 중 WASD 이동·수직속도 처리 스킵 — LateUpdate 카메라는 무영향). 기존 3게이트 무손상.
3. (진단 1행 — Play 판정용) `MountLocomotion.Tick` 접지: `TerrainGenerator.GetHeightAt(Plains, seed 42)`은 **씬 무관 순수 수식**(TerrainGenerator.cs:92) — Test_10 실지면과 어긋나면 마운트 순간 Y 스냅 위험. 탑승 첫 틱에 수식값 vs 레이캐스트값 비교 로그 1회 → Play에서 어긋남 확인 시 씬 게이트로 레이캐스트 우선 전환.
4. (위험 체크 — 구현 시 확인) 탑승 중 좌클릭=발길질이면서 BombArmController 무장 입력과 충돌 가능성 — PlayerMovement가 살아나도 BombArm은 별개 컴포넌트이므로 기존과 동일하나, mounted 중 무장 차단 게이트 필요 여부를 Play 관찰로 확인.

**범위 파일**: `Assets/Scripts/Systems/HorseMountSystem.cs`(Mount/Dismount 2행+진단 로그), `Assets/Scripts/Systems/PlayerMovement.cs`(이동 게이트 1식), `Assets/Scripts/Systems/MountLocomotion.cs`(진단 로그 1행) + 계약테스트(게이트 배선 핀 — HorseBindPose214Tests 계열에 추가).

**검증**: 컴파일 CS 0 · 신규 계약 GREEN · 전수 baseline 1:1 — Play 기대: 탑승 중 카메라가 말과 함께 이동 + WASD로 말 이동 + E 하차 정상.

---

## P-S1 — 창 콤보 캐던스 수리

**근원 (확정 — 오늘 로그)**
- 214차 게이트 수리 **정상 작동 증거**: click1(:23002)→click2(:23100, 98행 간격) → `Spear segment accepted=2` → `[Combo] 스윙 트레일 방출 (stage=2)` → `[Spear] WeaponCombo follow-up hit resolved normT=0.44` — 2단 체인 end-to-end 1회 성공.
- 잔여 결함 = **캐던스**: 오프너 AttackThrust `m_Speed: 1` → 클립 3.77s(로그 `clipLen=3.77` 실측)인데 팔로업 윈도우는 1.8s(클릭1 앵커). 첫 스윙을 보고 나서 누르는 자연스러운 2번째 클릭(실측 ~2~3s 후)은 윈도우 만료 → `attack rejected ... spearFollowup=False` 거부(로그 실측) → 세션 내 더블클릭 시도 대부분이 이 경로로 빠짐(성공 1/다수).
- 참고: WeaponCombo/AttackCombo3는 m_Speed 4(206차 가속) — 오프너만 1로 남아 불균형(206차 사용자 요구 "속도 더 빨라지면"의 미적용 잔여).

**수리**
1. **AttackThrust m_Speed 1 → 4**(Player_AC 컨트롤러) — 오프너 3.77s → ~0.94s. WeaponCombo와 정합 → 클릭1(0.94s 스윙)→클릭2(윈도우 1.8s 내)가 자연 더블클릭 리듬에 들어옴.
2. 컨트롤러 1행 수정 + **RegisteredMeleeComboTests 핀 갱신**(AttackThrust 속도 정규식 포함 여부 확인 후 갱신 — 컨트롤러 현재값이 진실원인 핀 체계).
3. (선택 보강 — Play 후 결정) 1 적용에도 캐던스 미스가 남으면 팔로업 윈도우 앵커를 "1단 스윙 종료 시점" 기준으로 재앵커 — 이번 라운드는 1만 적용(최소 변경).
4. 데미지 체인 확증(Play): 몬스터 인접 상태에서 2단 히트 실데미지 — 체인은 206차 입증+오늘 resolve 로그 정상, 실대상 데미지만 Play 게이트.

**범위 파일**: `Assets/Resources/Animation/Controllers/Player_AC.controller`(m_Speed 1행), `RegisteredMeleeComboTests`(핀 갱신) — 게임 코드 무수정(속도 상수만).

**검증**: 컴파일 CS 0 · 핀 갱신 GREEN · 전수 baseline 1:1 — Play 기대: 더블클릭 리듬에서 2단 콤보(2휘두르기+2단 히트)가 상시 발화.

---

## P-M2 — 탑승 자세 애니 배선 완성 (사용자 확인 질의에서 발견)

**근원 (확정 — Player_AC 컨트롤러 실측)**
- 승마 자세 체인 = Sit 파이프라인 재용(HumanoidClipDriver.cs:535-546 — SetMounted→SetTrigger("SitDown"/"SitUp"), 컨트롤러 무수정 설계).
- Player_AC 상태 실측: `SitUp`만 모션 배선(Sit_to_Stand_Transition_M.fbx), **`SitDown`·`SitHold`는 m_Motion 없는 빈 상태** → 탑승 진입/유지 시 플레이어 앉기 자세 미발현(기본 자세로 승마).
- 가용 에셋 실존: `Assets/Animations/MeshyUser/Stand_to_Sit_Transition_M.fbx`(탑승 진입용 — 그대로 사용)·`Sit_Lie_Bed.fbx`·`Sit_to_Stand_Transition_M.fbx`(이미 SitUp에 배선).

**수리 (신규 에셋 다운로드 불요)**
1. `SitDown` 상태 모션 → **Stand_to_Sit_Transition_M.fbx**(MixamoControllerBuilder 매핑 갱신 선례 준용 — Take 001 참조).
2. `SitHold` 상태 모션 → Stand_to_Sit 클립의 **종료 프레임 정지 루프 클립 베이크**(에디터 원샷 — 클립 잘라내기 후 .asset 신설, 원본 무손상) 또는 대안=Sit_Lie_Bed.fbx 재용(베이크 불요 — 침대 앉기 포즈, 라이딩 근사). 기본안=베이크, Play 체감 후 대안 전환 가능.
3. HumanoidClipDriver의 IsMountedPose 게이트(:537)가 승마 중 다른 상태(Idle 등)로 이탈하지 않게 고정하는지 소스 확인 — 미흡 시 게이트 보강.

**범위 파일**: `Assets/Resources/Animation/Controllers/Player_AC.controller`(모션 2행 — MixamoControllerBuilder 경유), (선택) 베이크 원샷 에디터 스크립트 1건, HumanoidClipDriver.cs(게이트 확인/보강), 계약테스트(모션 guid 귀속 핀 — 195차 교차배선 정정 패턴 준용).

**검증**: 컴파일 CS 0 · 핀 GREEN — Play 기대: 탑승 시 앉기 트랜지션+승마 자세 유지, 하차 시 기존 SitUp 무손상.

---

## 공통 QA·운영 계약

- 구현/QA 서브에이전트 분리 위임 — 병렬 구현 서브는 Unity 배치 실행 금지, 전 착지 후 단일 QA 런.
- 컴파일 error CS 0 → EditMode 전수(214차 baseline: 2898 중 2878 통과 / 20 실패 1:1) → 신규 계약 GREEN.
- **Play는 별도 승인 게이트**(통합 재Play — 195~215차). 커밋도 별도 승인.

## 진행 순서 (승인 시)
P-M1(말) → P-S1(창 속도) 병렬 위임 가능(파일 소유권 분리) → 단일 QA 런 → Play 승인 대기.
