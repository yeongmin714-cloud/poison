# 몬스터 23종 애니메이션 업그레이드 — VARCO 클립 + 절차 폴백 구현 계획

> **For Hermes:** Use subagent-driven-development skill to implement this plan task-by-task. Unity 코드 작업은 서브에이전트 위임(정책: docs/AGENT_DELEGATION_POLICY.md), VARCO API 작업은 에이전트 직접 수행.

**Goal:** 2026-06-13 생성 몬스터 23종에 걷기·뛰기(+공격) 애니메이션 적용 — 4족·인간형은 VARCO 클립을 몬스터 자체 리그에 베이크해 배선, 기타 5종은 기존 절차 애니 시스템 확장. 추가 풍성화 애니(사망·피격·포효·idle)는 추천만 먼저 제시.

**Architecture:** VARCO `animate`는 각 몬스터의 리깅된 태스크에 직접 적용되므로 클립이 **해당 몬스터 스켈레톤에 베이크**된다(275차 플레이어 프록시 루트와 다름 — 리타깃 불필요). Unity 쪽은 `ModelAnimatorAssigner`의 단일 계약을 확장: 클립 보유 몬스터=AnimatorController 기반 신규 분기, 기타=기존 절차(QuadrupedProcedural/ProceduralAnim/SpecialCreature) 유지. 이동 주체는 `AnimalAI`가 담당하고 속도를 애니 파라미터로 전달한다.

**Tech Stack:** VARCO 3D REST API (포이즌2 계정 yeongmin714·PLUS·12,000pt·다운로드 무제한), Unity 6000.4.10f1, 기존 절차 애니 시스템, EditMode 테스트.

---

## Phase 0 — 검증된 현실 (2026-12-10 실측 완료)

- 모델 GLB 23종 **이미 프로젝트 존재**: `Assets/Resources/Models/UserProvided/` — Wolf_Rigged, Boar_Rigged, Deer_Rigged, Rabbit_Rigged, Electric_Spine_Hedgehog_Rigged, Fire_Lizard_Rigged, Salamander_Rigged, Swamp_Alligator_Rigged, Manticore_Rigged, Golem_Rigged, Wooden Forest Spirit, Wild_Troll_Rigged, Swamp_Ogre_Rigged, Banshee_Rigged, Minotaur_Rigged, Shadow_Assassin_Rigged, Ice Spider, Slime_Rigged, Monstrous Deep Clam, Bat_Rigged, Crow_Rigged (+ 프로젝트에만 있는 Bard/Big_Mouse/Griffon — 이번 범위 외)
- VARCO 포이즌2 계정: 23종 **리깅 완료**(2026-12-10 신규 AI_RIG 23건 COMPLETED — skill `varco-batch-rigging` 참조)
- 카탈로그 실측(6,380애니): `QUADRUPED_WALK` 80 / `QUADRUPED_GALLOP` 30 / `QUADRUPED_ACTION` 62 / `QUADRUPED_IDLE` 13 — **단, 종 특화(horse/deer/dog/cat)만 존재, 범용 4족 없음** / `CREATURE_MONSTER` 58 (attack100·monster_death·cautious_monster_roar 등, 휴머노이드 골격) / `LOCOMOTION_WALK` 42·`LOCOMOTION_RUN` 72 (walk_looping·jog_looping 등) / `REACTION_DEATH` 74 / `REACTION_HIT` 266 / `EMOTION_ROAR` 32 / `UNARMED_PUNCH_KICK` 34
- 프로젝트 애니 단일 계약 (ModelAnimatorAssigner.cs L1-5 주석·실코드): 4족=QuadrupedProcedural / 2족=ProceduralAnimationController / 특수형=SpecialCreatureAnimator / 휴머노이드(병사·NPC·플레이어)=HumanoidClipDriver+*_AC
- 스폰 체인: MonsterSpawner.CreateMonster(L469) → GLB 로드 `Resources/Models/UserProvided/{modelPath}`(L485-492) → ModelAnimatorAssigner(L514-515) + AnimalAI(L518-519) + MonsterSkillSystem(L526-527) + 특수형 SpecialCreatureAnimator(L532-533) 부착
- `ProceduralAnimationController` 공개 API: `ApplyMonsterProfile(monsterId)`(L152)·`TriggerAction`(L314)·`RequestAttack`(L370)·`RequestDeath`(L421)·ActionState enum{None,Attack,Gather,Roll,Climb,Stagger,Mount,Charge,Parry}(L228) — **몬스터는 이미 절차로 걷기/뛰기/공격이 가능한 상태**
- MonsterAggroSystem: `AggroState.{Alert,Combat}` + `NotifyAttack()`(L92) — 어그로/전투 상태 존재
- 클립 취득 루트 실측(275차, skill `unity-animation-system` refs/varco-animation-catalog.md): ANIMATE 10pt/클립 → `GET /tasks/{id}/model?format=fbx` → `~/.hermes/scripts/varco_clip_fetch.py` (302/303 수동 추적 필수) · VARCO FBX 클립명="Take 001" · self avatar 정책(CopyFromOther=실패)

### 미검증 항목 (실행 Phase A에서 확인)
- AnimalAI의 이동 속도 노출 인터페이스(파라미터 주입 지점) — 파일 미독
- VARCO 4족 클립이 몬스터 리그에 실제 베이크되는지(작업 1건 선시험으로 확인)
- CREATURE_MONSTER 번호키(attack100 등)의 실제 동작 품질 — 미리보기 필요
- 기타 5종 중 VARCO 적용 가능성 재확인 (휴머노이드 골격 전제라 불가 판단이나 spider에 CREATURE_*가 드물게 먹힐 가능성)

---

## Phase A — 종별 클립 매핑 (2026-12-10 실측 완료 — 매트릭스 전수 시험 17회 발사)

**실측 결론:**
- **직베이크 확보 (3종, 걷기+뛰기 세트)**: Baby Fawn=deer_walk+deer_gallop_left_lead / Fiery Salamander=dog_walk+dog_gallop_left_lead / 3D Baby Boar=**horse·deer 이중 세트**(walk+gallop 각 2종)
- **불가 확정 (6종)**: Wolf(dog family만 게이트 통과, walk/gallop 3회 처리실패), Hedgehog(cat만, 2회 실패), Lizard(dog만, 3회 실패), Manticore·Alligator(모든 family 거부 — 6월·auto 리그 모두), Rabbit(non-humanoid 리그)
- **인간형 8종 가능 실증**: Armored Minotaur + walk_looping ✓ + attack100 ✓ (CREATURE_MONSTER)
- VARCO 에러 체계: `"skeleton family 불일치"`=종 미스 / `"requires a humanoid rig"`=리그 family 부적합 / 접수 후 FAILED=스켈레톤 품질 한계(재시도 무의미, 2회 재현 확인)
- gallop 키는 방향 접미사 필수: `deer_gallop_left_lead` (bare `deer_gallop`은 무효 키)
- animate는 리그 태스크(AI_RIG) 대상 — 메시 태스크 거부됨. 리깅 실패분의 animate 시도는 "Source task must be completed"로 거부

**Phase B — 생산 배치 (2026-12-10 실행 완료)**
- 인간형 8종 × 3클립 = 24/24 COMPLETED (walk_looping·jog_looping·attack100·inPlace)
- 4족 확보 3종 8클립 포함 **총 32 FBX 다운로드 완료**(283.8MB) → `Assets/VARCOMonsterAnims_Raw/`(gitignore 추가함) + `gdrive:PoisonBackup/VARCOMonsterAnims/` 백업
- 포인트 소모: 시험+생산 ≈ 410pt (잔액 ~11,590)

**아키텍처 발견(중요)**: 프로젝트 기존 몬스터 GLB(8.2k~9.5k 정점, bone_N 스켈레톤)는 **6.13 세트와 별개의 구형 세트** — 6.13 몬스터는 미투입 상태. 오늘 리그 GLB는 시맨틱 스켈레톤(인간형=Hips/Spine/LeftArm... 표준 휴머노이드명, 4족=spine.001/thigh.L/tail.001)이며 클립이 여기에 베이크됨 → **신규 리그본 GLB를 게임 모델로 투입하면 자기 클립 네이티브 바인딩(리타깃 0)**. 잔여 6종은 semantic→semantic 이름 매핑 리타깃(Boar lower_leg.L vs Wolf shin.L 등 소규모 치환표)
- **잔여 6종 루트 — 사용자 결정 완료(2026-12-10): (a) Unity 리타깃 + Rabbit은 4족으로 편입**
  - 대상: Wolf·Hedgehog·Lizard·Manticore·Alligator·**Rabbit** — Boar(horse/deer)·Fawn(deer) 베이크 클립을 소스로 Unity에서 리타깃
  - 전제 검증: VARCO 4족 리그 본 네이밍이 템플릿 일치인지 GLB 파싱으로 확인(일치=리타깃 저비용, 불일치=본 매핑 수작업)
  - Manticore/Alligator는 Unity Humanoid 아바타 매핑 가능성도 확인(스켈레톤 형태가 휴머노이드면 클립 라이브러리 전체 개방)

## Phase C — Unity 임포트·클립 추출 (서브에이전트 위임 1건)

**Files:** Create `Assets/Editor/MonsterAnimImportPostprocessor.cs` (또는 기존 임포터 스킬 참조), 폴더 `Assets/VARCOMonsterAnims/{몬스터명}/`
- FBX 임포트: Rig=Humanoid(self avatar, sourceAvatar=null — 275차 CopyFromOther 금지 실측) / 4족이 Generic이면 Generic 유지 판단은 Phase B 선시험 결과 기준
- "Take 001" → `{Monster}_Walk` / `{Monster}_Run` / `{Monster}_Attack` 리네임
- **git 금지 — §213 LFS 정책: FBX/클립은 커밋하지 않고 Drive 백업 별도 등록** (VARCOCombatClips 선례)
- 검증: 42클립 추출 로그 + EditMode 컴파일 CS=0

## Phase D — 게임 배선 (서브에이전트 위임 2~3건 병렬)

**Objective:** 클립 기반 몬스터 분기 신설 + 기타 절차 확장.

**Task D1 — ModelAnimatorAssigner 계약 확장 + MonsterClipAnimator 신규**
- Files: Modify `Assets/Scripts/Systems/Animation/ModelAnimatorAssigner.cs`(L61-80 분기부), Create `Assets/Scripts/Systems/Animation/MonsterClipAnimator.cs`
- 설계: 클립 보유 몬스터(매니페스트 기반 테이블) → AnimatorController({몬스터}_AC: Idle/Walk/Run/Attack/Death 상태, 파라미터 Speed(float)·Attack·Death 트리거) 부착. 절차 컴포넌트는 기타 그룹에만.
- AnimalAI 속도 → `Speed` 파라미터 주입(이동=code-driven, inPlace 클립이므로 root motion 불필요)

**Task D2 — 공격/사망 훅**
- Modify `Assets/Scripts/Systems/MonsterSkillSystem.cs` (공격 시점에 Attack 트리거), `MonsterAggroSystem` Alert 진입 → 포효(Phase E 승인 시)
- `ProceduralAnimationController.RequestDeath` 경로와 정합 — 클립 몬스터는 Death 트리거로

**Task D3 — 기타 5종 절차 확장**
- Files: Modify `SpecialCreatureAnimator.cs` / `Procedural/Locomotion/` 하위 신규 모듈 (CrawlLocomotion: spider, SlitherLocomotion: cobra, BlobBounce: slime, ClamOpen: clam, HopLocomotion: rabbit)
- 기존 `ApplyMonsterProfile(monsterId)` 프로파일 테이블에 5종 등록
- 검증: 각 몬스터 Play에서 걷기/뛰기/공격 관측 (배치프로브 자가검증 허용 — 상시 승인 정책)

**공통 게이트:** `./run_tests.sh editmode` — baseline 실패 19건 기준 유지(275차), 신규 실패 0. 커밋은 Play 게이트 통과 후.

## Phase E — 풍성화 애니 추천 (사용자 승인 대기 — 이번 계획에서는 적용 안 함)

| 카테고리 | 후보 키 | 적용 대상 | 비용 |
|---|---|---|---|
| 사망 | `monster_death`(CREATURE_MONSTER), REACTION_DEATH `death/convulsion_death`, 4족 `horse_death_front/dog_death_front/deer` 계열 | 23종 | 10pt/종 |
| 피격 | REACTION_HIT (266종 — semantic 선별 미리보기) | 23종 | 10pt/종 |
| 포효/위협 | `cautious_monster_roar`, `monster_threaten02`, `ground_smash_roar` | 어그로 Alert 진입 연출 | 10pt/종 |
| idle | `QUADRUPED_IDLE` 13종 / `STANCE_STAND_IDLE` 52종 | 대기 브리딩 | 10pt/종 |
| 스폰 등장 | TRAVERSAL_LANDING / STANCE_LIE_RISE(일어나기) | 스폰 연출 | 10pt/종 |

전체 적용 시 ~23종×4클립=920pt 수준. 순서·범위 사용자 확정 후 Phase B~D 동일 루프로 추가.

## 리스크·트레이드오프

- **종 특화 게이트 위화감**: dog/deer/cat 게이트를 도마뱀·악어에 적용 시 부자연 — Phase A 게이트에서 사용자 결정 필요. 절차 유지가 디폴트 폴백.
- **절차→클립 전환의 상실**: 기존 절차 이동은 지형 적응(TerrainCache/IK)이 장점. 클립 전환 시 지형 적응 상실 — 대안: **하이브리드**(이동=절차 유지, 공격/사망/피격만 클립)를 Phase D 설계안 B로 병기, Phase A 게이트에서 함께 결정.
- 클립은 몬스터 리그별 개별 베이크라 리타깃 리스크 낮음, 단 "Take 001" 네이밍·임포트 설정 실수 주의(275차 함정 문서 참조).
- 신규 몬스터(Griffon/Big_Mouse)는 6.13 세트가 아니므로 제외 — 별도 리깅 필요 시 스킬 `varco-batch-rigging` 재사용.
- 실행 환경: 새 PC 이관 완료 후 프로젝트 루트 기준 동일 상대경로로 적용 가능하도록 계획 작성.
