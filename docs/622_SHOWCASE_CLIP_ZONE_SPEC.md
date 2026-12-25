# 622차 — Test_11 쇼케이스 VARCO 클립 존 (몬스터 애니 Play 검증 존)

## 목표
Test_11 애니메이션 쇼케이스 씬에 **VARCO 클립 경로 몬스터 존**을 추가해
276차 VARCO 베이크 애니(walk/run/attack/hit/roar/spawn)를 Play에서 실측 검증 가능하게 한다.
기존 절차 애니 존(Z=-15, 6종)은 **전혀 건드리지 않는다** — 두 존을 나란히 비교하는 구조.

## 코드 실측 근거 (2026-12-25)
- `MonsterClipAnimator.cs` (Assets/Scripts/Systems/Animation/)
  - DefIdToSpawnModelPath = **16종 고정 계약**(56~75행, SpawnModelMapping_* 테스트 핀 — 표 수정 금지)
    wolf/boar/deer/salamander/electric_porcupine/fire_lizard/stone_golem/forest_spirit/wild_troll/
    ogre/banshee/minotaur/shadow_assassin/manticore/swamp_croc/rabbit
  - ProceduralDefIdToSpawnModelPath(102~112행) = 절차 유지 8종(spider/slime/기타) — **컨트롤러 힌트 미반환 계약**
  - Speed 피드: Update에서 `_ai = GetComponent<AnimalAI>()`의 CurrentSpeed만 읽음(157~166행) —
    **AI 부재(null) 시 Speed 피드 스킵** → 테스트 씬에서 AI를 붙이지 않으면 드라이버가 Speed 소유 가능
  - Speed 정규화: 걷기 밴드 [0,0.5] / 뛰기 밴드 (0.5,1] (126~136행 근거 주석)
  - TriggerAttack()/TriggerHit()/TriggerRoar()/TriggerDeath() = public, 컨트롤러 파라미터 부재 시 no-op 무해
  - SpawnRise = 컨트롤러 default state(코드 0) — 스폰 시 자연 재생
- 게임 스폰 경로 `MonsterSpawner.CreateMonster`(470~549행):
  Resources/Models/UserProvided/{VARCO_*} GLB 로드 → ModelAnimatorAssigner 부착 →
  TryGetControllerHint 성공 시 `assigner.ApplyControllerHint(hint)`(521~522행) →
  RemoveAllAnimationComponents + SetupAnimationSystem(ModelAnimatorAssigner.cs 186~207행)이
  절차 컴포넌트 정리 + MonsterClipAnimator/컨트롤러 재설정 → AnimalAI 부착(525~527행)
- AnimalAI는 **Player 부재 시 Update에서 Idle+속도 0으로 얼어붙는다**(AnimalAI.cs 503~514행, Test_11 주석 명시)
  → 테스트 씬에서 AnimalAI를 붙이면 Speed가 0으로 덮어져 walk/run 검증 불가
- 기존 쇼케이스: CreateShowcaseMonster(369~454행) = 절차 경로 전용(ForceQuadruped/Biped/Special +
  ShowcaseWanderDriver + ShowcaseMonitor + 접지 블록 ⑤). 절차 존은 유지.

## 구현 범위 (최소 변경 — 신규 컴포넌트 1개 + 쇼케이스 존 1개)

### 1) 신규 `Assets/Scripts/Systems/ShowcaseClipDriver.cs`
결정론 라이프사이클 드라이버(MonoBehaviour):
- 사이클: idle 2.5s(Speed=0) → walk 4.0s(Speed=0.45) → run 3.0s(Speed=0.9) →
  attack(TriggerAttack + Speed=0, 고정 2.5s 창) → hit(TriggerHit, 1.0s) → roar(TriggerRoar, 2.0s) → 반복
- 이동: walk/run 구간 transform.position 이동(ShowcaseWanderDriver kinematic 선례 — y 접지 고정),
  구간 경계에서 원점 부근으로 회귀(리시클) — 존 이탈 방지
- Speed 주입: `GetComponent<Animator>().SetFloat("Speed", v)` — MonsterClipAnimator는 AI 부재로 피드 스킵(충돌 없음)
- 트리거: MonsterClipAnimator public API 호출(GetComponent<MonsterClipAnimator> null-safe)
- 마리별 스태거: i * 0.6s (기존 CycleStaggerStep 선례)
- 로그: 단계 전환마다 1행 — `[ShowcaseClip] {def.id} → {단계}` (배치프로브 판정 근거 — 스팸 금지, 전환시만)
- 설정: Configure(float idleS, float walkS, float runS, float stagger)

### 2) `TestAnimationShowcaseSetup.cs` — 클립 존 추가(절차 존 무변경)
- 새 존: **2줄 배치 Z=-25 / Z=-35**, 8+8, 간격=_monsterSpacing 동일
- 스폰 재현 `CreateShowcaseClipMonster(def, pos)`:
  ① `Resources.Load<GameObject>("Models/UserProvided/{path}")` — path = MonsterClipAnimator.DefIdToSpawnModelPath[def.id]
  ② ModelAnimatorAssigner AddComponent + `ApplyControllerHint(hint)`(TryGetControllerHint 성공분만)
  ③ **AnimalAI 부착 금지** — Speed 소유권=ShowcaseClipDriver (위 근거: AI 얼어붙기+피드 덮어쓰기)
  ④ 접지 블록 ⑤ 동일 적용: 루트 rb kinematic+중력 off, 자식 콜라이더 제거, GroundModelToY
  ⑤ ShowcaseMonitor **부착하지 않음** — 폴백 호흡이 클립 재생을 가리지 않게(클립 존은 컨트롤러 자체 재생이 관측 대상)
  ⑥ 라벨: `{displayName} · VARCO클립`
  ⑦ 실패 대응: GLB/컨트롤러 부재 종은 스킵+경고 로그 1행(전 종 스킵 시도 존 자체 생략)
- MonsterDatabase 등록분(=Get(id) 실패 스킵)만 스폰 — ogre/banshee 등 def 미등록분은 자동 제외
- Start()의 존 빌드 순서: 기존 몬스터 존 → 신규 클립 존 (기존 호출부 변경 최소화)

### 3) 금지 사항
- DefIdToSpawnModelPath/ProceduralDefIdToSpawnModelPath 표·계약 수정 금지(16종 고정 테스트 핀)
- MonsterClipAnimator/MonsterSpawner/AnimalAI/ModelAnimatorAssigner **코어 파일 수정 금지**
- 절차 존(기존 6종) 코드·동작 변경 금지
- 신규 컴포넌트에 DontDestroyOnLoad·static 상태 금지

### 4) 테스트 (신규 1건만 — 파일: Tests/EditMode/ShowcaseClipZoneTests.cs)
- `ShowcaseClipZone622_SpawnContract`:
  - DefIdToSpawnModelPath 전 순회 — TryGetControllerHint 성공 분의 Resources GLB 존재 어서션
    (Resources.Load non-null), MonsterDatabase 등록분(id→def non-null) 목록화
- 기존 테스트 무수정 — Test_11 관련 핀(RabbitCrocodileAnimationMappingTests 등) 유지 확인

## 검증 범위 (QA 단계)
1. 컴파일 CS=0 (Unity 6000.4.10f1 batchmode, C:\Unity\code)
2. EditMode 전수 — baseline **3465/3447/18 1:1**(신규 +1은 3466/… 형태로 보고 — 신규 실패 0 게이트)
3. Test_11 헤드리스 Play 60s 배치프로브: `[ShowcaseClip]` 로그 수집 →
   판정: 클립 존 스폰 N종 ≥1 · walk/run/attack/hit/roar 각 ≥1회 발화 · 절차 존 기존 로그 정상 병존
4. 리포트: TestOutput/probe622.log + 종별 발화 매트릭스

## 사용자 Play 안내 (완료 후)
- Unity Hub Locate: C:\Unity\Editor\6000.4.10f1 — D 부재일 C로 열기
- 씬: Test_11(애니메이션 쇼케이스) Play → Z=-15 절차 존 vs Z=-25/-35 VARCO 클립 존 비교
- 클립 존은 idle→walk→run→공격→피격→포효가 반복 재생됨(마리별 시차 스타터)

## [624차 개정 2026-12-25] 클립 존 용량 8+8 → 9+8=17
- 근원: DefIdToSpawnModelPath 17종([623차] griffin 추가)에 ClipRowCapacity=8(8+8=16슬롯) 잔존 → 17번째(ordinal 마지막 wolf)가 원행 col0(미노타우로스)과 동일 좌표(-7.70,-0.50,-35.00) 겹침(probe622 실측: 9번째/17번째 동일 좌표 스폰).
- 수리: ClipRowCapacity 8→9(9+8 배치 — 근행 9종 Z=-25, 원행 8종 Z=-35). 검증: EditMode 전수 3468/3450/18(baseline 18건 1:1·신규 핀 +1 Passed).

## [625차 개정 2026-12-25] 두 존 폐지 → 단일 통일 존(사용자 지시)
- "두 존으로 만들지 말고 최신 변경한 애니메이션으로 전부 통일" — 구 절차 존(Z=-15·6종 구형 *_Rigged+절차 애니) 폐지.
- 통일 존 = VARCO 클립 17종(9+8) + 슬라임 1종(클립 미보유 — ProceduralDefIdToSpawnModelPath VARCO_Cute_Green_Slime + 절차 모듈, 원행 말미 col8) = 18종 9+9 대칭(Z=-25/-35).
- 근원 수리 동반: 쇼케이스 GetMonsterModelPath 복사본 stale(클립/절차 표 조회 누락) → 실제 스포너 3단 조회 동기화(클립표→절차표→레거시 폴백).
- F8 확대관찰 대상 = 통일 존 전체 확장. _monsterRowZ 필드 제거(씬 직렬화 잔존분 무해).
