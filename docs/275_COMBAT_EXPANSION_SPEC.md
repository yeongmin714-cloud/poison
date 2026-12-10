# 275차 — 플레이어 전투 확장 스펙 (5타 콤보 · 점프공격 · 막기 · 회피)

> 상태: **Phase A·B 완료(2026-12-10)** — 18/18클립 구매·다운로드·배치 배선 완료. Phase C 전수 검증 진행 중.
> 정책: docs/AGENT_DELEGATION_POLICY.md — 본 문서가 위임 지시서 상위 문서. 구현/QA는 서브에이전트, 감독은 스펙·검증.
> 1차 출처: 세션 12-10 카탈로그 조사(+varco-animation-catalog.md 참조). VARCO 파이프라인: skills/unity-harness/references/varco-3d-pipeline.md
> 구현 지시서: docs/275_IMPLEMENTATION_PLAN.md (1차 서브 리서치 확정 설계 — 2차 서브 부분 구현 + 부모 폴백 완료)

## Phase A 실측 결과 (완료)
- **프록시 타깃 = 플레이어 동일 에셋 확정**: `Stylized Adventure Boy` AI_RIG `27030954-dc76-446c-b0fa-54d156bdbdc6` (4,375정점) — Player_Rigged.glb 디퓨즈(녹색 상의·밝은 갈색 머리·가죽 소품)와 썸네일 비전 대조 100% 일치. "Stylized Village Boy"는 이 에셋의 사용자 호칭.
- ANIMATE 18건 전부 inPlace=true, **실패 0** · 180pt 소모 (11,630 → 11,450) · FBX 18개 307.6MB
- 저장: `Assets/VARCOCombatClips/` (18 FBX + manifest.json — key→taskId→파일 매핑) · **.gitignore 적용 확인(check-ignore OK)** · Drive 백업 `gdrive:PoisonBackup/VARCOCombatClips/`
- 다운로더: `~/.hermes/scripts/varco_clip_fetch.py` (DL-1 회피 — 302/303 수동 추적)

## 0. 요구사항 (사용자 확정)

1. 현 콤보(연타 3타) 유지 + **무기별 5타 콤보**로 확장 — 연속 클릭 체인 방식 그대로, 윈도우 만료 시 끊김 유지
2. 무기별 **점프 공격** 추가
3. 무기별 **막기** 추가 (패링은 기존 269차 시스템 연동)
4. **회피(구르기)** 추가 — 방향별(전/후/좌/우) 자연스러운 회피
5. 애니 소스: VARCO 카탈로그 (프록시 모델 ANIMATE → FBX → Unity 휴머노이드 리타깃 — 274차 확립 루트)

## Phase A — 클립 구매·다운로드 (부모 직접 — MCP/REST, 포인트 소모)

### 프록시 (0pt — 이미 리깅 완료, 신규 리깅 불필요)
- `efff6d05-1b7e-432d-a25e-a571697cac94` — Cartoon Soldier Character, AI_RIG COMPLETED, 3,997정점/5,000면 (후보 중 최소형·전투 휴머노이드)
- ANIMATE 1클립 = 1신규 태스크(10pt). `POST /tasks/{taskId}/animate` {workspace:"personal", animation:"<key>", inPlace:true}

### Stage 1 — 검 + 공용 인프라 (9클립 = 90pt) — **승인 대기**
| key | 카테고리 | 용도 |
|---|---|---|
| sword_swing17 | MELEE_SLASH | 검 4타 (번호계열 — 구매=미리보기, 불량 시 교체 +10pt) |
| sword_attack146 | MELEE_COMBO | 검 5타 (마무리 대타) |
| sword_jump | MELEE_CHARGE | 검 점프공격 |
| jump_stab_land | UNARMED_SKILL | 공용 점프공격 폴백 (창·둔기) |
| sword_guard03 | MELEE_BLOCK | 검 막기 (홀드형 — LoopTime on) |
| forward_roll09 | MELEE_DODGE | 회피 전방 (전 무기 공용) |
| backward_roll04 | MELEE_DODGE | 회피 후방 (공용) |
| left_roll02 | MELEE_DODGE | 회피 좌 (공용) |
| right_roll | MELEE_DODGE | 회피 우 (공용) |

### Stage 2 — 창·단검·둔기 (9클립 = 90pt) — Stage 1 검증 후
| key | 카테고리 | 용도 |
|---|---|---|
| stab12 | MELEE_STAB | 창 4타 |
| spear_attack10 | MELEE_COMBO | 창 5타 |
| staff_guard | MELEE_BLOCK | 창 막기 (전용 spear_guard 부재 — 양손 수평 블록 대용) |
| dagger_attack06 | MELEE_COMBO | 단검 4타 |
| dagger_attack07 | MELEE_COMBO | 단검 5타 |
| dual_guard | MELEE_BLOCK | 단검(쌍수) 막기 |
| axe_attack03 | MELEE_ATTACK | 둔기 4타 |
| two_hand_attack | MELEE_ATTACK | 둔기 5타 |
| shield_guard02 | MELEE_BLOCK | 둔기 막기 (방패형) |

### A 절차
1. animate_model(프록시 taskId, key, in_place=true) → taskId 기록 (재애니 시 원본 태스크 요구 가능성 — output taskId 추적)
2. manifest.json 생성(key→taskId→out) → `~/.hermes/scripts/varco_clip_fetch.py --batch` (DL-1 회피: 302/303 수동 추적)
3. 저장: `/mnt/c/Unity/code/Assets/VARCOCombatClips/` + `.gitignore` 추가(**LFS 798M/1G 임박 — git 금지 계약**, 274차 선례) + Drive 백업 `gdrive:PoisonBackup/VARCOCombatClips/`
4. 비전 검수: 클립별 thumbnail/Unity 임포트 후 vision 확인 — 번호계열(sword_swing17·sword_attack146·stab12 등) 불량 시 동일 장르 대체 키로 스왑(+10pt/건, 사전 보고)

## Phase B — Unity 배선 (서브에이전트 위임 — 본 문서를 지시서로 전달)

### B1. 클립 임포트 정규화
- `Assets/VARCOCombatClips/*.fbx` — 리그 **Humanoid**, 클립 추출(Take 001 계열)
- **리타깃 계약**: 플레이어 아바타 = `Resources/Models/UserProvided/fbx/Player_Rigged_Heat`의 Humanoid 아바타 — 클립은 이 아바타로 리타깃 재사용(217차 말 12클립 루트와 동일). FBX 자체 메시/텍스처는 클립 추출용이며 씬 배치 금지
- LoopTime: sword_guard03/막기류=true, 공격·점프·회피=false (현 AttackThrust 계약 동일 — non-loop)

### B2. Player_AC 상태 추가 (`Assets/Resources/Animation/Controllers/Player_AC.controller`)
- 신규 상태: `AttackCombo4`, `AttackCombo5`, `JumpAttack`, `Block`(막기 홀드), `DodgeF`·`DodgeB`·`DodgeL`·`DodgeR`
- 무기별 콤보 클립 주입: **AnimatorOverrideController 무기별 오버라이드 선호**(Player_AC 베이스 유지) — 무기 스왑 시 오버라이드 교체. 대안: 무기별 상태 그룹 분기(구현 난이도↑). 결정 근거를 구현 보고에 기록.
- 전이: AttackCombo3→(윈도우 내 클릭)→AttackCombo4→AttackCombo5→Idle. Block→Idle(해제). Dodge*→Idle. JumpAttack→Idle(착지 후).

### B3. HumanoidClipDriver (`Assets/Scripts/Systems/HumanoidClipDriver.cs`)
- `StageStateNames`(L122) 3→5개 확장, `MaxMeleeComboClicks`(L128) 2→5 — 스테이지별 스트라이크 노름(StageStrikeSyncNormT 0.32 / StageAdvanceNormT 0.90) 계약 유지
- 무기별 체인 테이블 신설(WeaponData 연계 — PlayerCombat의 무기 데이터 구조 참조), 스피어 별도 윈도우(SpearFollowupClickWindow 1.8s) 계약 보존
- 신규 트리거: `TriggerJumpAttack()`, `TriggerBlock(bool hold)`, `TriggerDodge(dir)` — 외부 진입점 패턴은 TriggerAttack(L2402) 준수
- 스폰/세이브/장비 계약 무손상 — 기존 2405 SetTrigger("Attack") 병사 경로 **건드리지 말 것**(병사 공격 별계)

### B4. PlayerCombat (`Assets/Scripts/Systems/PlayerCombat.cs`)
- 콤보 윈도우: 근접 0.85s 유지, 5타까지 체인 — 무기별 attackSpeed 계약 존중(스피어 1.5s 선례)
- 점프공격: 공중 상태 판정 + 착지 캔슬 정책 최소안(공중 입력 큐 → 착지 시 1회 발화 또는 즉시 발화 중 택일 — 구현 보고에 근거 기록)
- 막기: 홀드 입력 → Block 상태 + 피격 감산(기존 패링 시스템과 우선순위 정리 — 패링 판정이 막기 홀드 중에도 발화되는지 검증)
- 회피: 방향 입력 → Dodge* 상태 + 코드 이동(AttackThrust m_Speed 선례) + 무적프레임/쿨다운은 기존 밸런스 상수 재사용(신규 밸런스 값 신설 시 보고)

### B5. 테스트 갱신
- `Assets/Scripts/Tests/EditMode/HumanoidClipDriverComboTests.cs` — 5타 체인·무기별 체인 케이스 추가(기존 오프너 계약 테스트 보존)
- 신규: 점프공격 게이트·막기 홀드·회피 방향 매핑 EditMode 테스트

## Phase B 실측 결과 (완료 — 위임 2차 부분 구현 + 부모 폴백 수리·검증)
- 착지: `Assets/Editor/VarcoCombatClips275Wiring.cs`(배치 배선 372행) · `Tests/EditMode/VarcoCombat275Tests.cs`(9테스트 21케이스) · HumanoidClipDriver·PlayerCombat 수정
- **B3 핵심 발견(1차 서브 리서치)**: 실제 근접 콤보 권위 경로 = 단일 `WeaponCombo` 상태 클릭 분절(AcceptPlayerMeleeComboClick L1648·MonitorMeleeComboClip L1723) — StageStateNames는 등록명 계약. `MeleeComboStateMachine` maxClicks 파라미터화로 확장(무파라미터 오버로드=레거시 2클릭 계약 유지 → 기존 테스트 무플립). 체인 테이블 Fist=3/Sword=5/Spear=2(별계)/Bow=0/폴백=3, 글로벌 상한 5.
- **수리 1(CS1061 12건)**: AnimatorCondition은 파라미터명 공개 노출 없음 — 멱등 판정을 전이 이름("275_Block_On/Off") 기반으로 교체
- **수리 2(리그 오류)**: sourceAvatar=플레이어 아바타 CopyFromOther → "Invalid copied Avatar Rig Configuration" 전 건 → **셀프 아바타 방침**(휴머노이드 클립은 소스 유효 아바타만으로 런타임 리타깃 성립 — 217차 루트 동일). 클립명 "Take 001" 계열이라 스텝 매칭 폐기(FBX당 1클립 전체 적용).
- **배치 실측(wire275b.log)**: BUILDER_EXIT 0 · Rig Error 0 · 상태 8종 신설(총 87) · 클립 바인딩 8/8 · Block 조건 전이 2건+폴백 7건 · 파라미터 64(Block bool+Dodge 트리거 4) · 막기 loopTime 4/4
- 클립 길이 실측(s): 공격 4.10/5.40 · 점프 7.07 · 막기 6.40 · 회피 9.13/4.13/6.90/5.67
- 히트아바타 오염 제거 18/18 · 회피 입력은 기존 Shift+방향 롤 체계 재사용(드라이버 L1478 엣지→TriggerDodge, 레거시 트리거 문자열 보존)
- 컴파일 CS=0 · 신규 테스트 21/21 GREEN(test275_results.xml)

## Phase C — 검증 (감독 직접 / 배치프로브)
1. 컴파일 CS=0 (compile275*.log)
2. EditMode 전수 — baseline 19건 1:1 (NEW 0 · GONE 0), 신규 테스트 GREEN
3. 배치프로브 자가검증(승인 정책 범위) — Play는 **사용자 게이트**
4. QAPROGRESS 기입 + 라운드 보고(텔레그램)

## 비용 총괄
- Stage1 90pt + Stage2 90pt = **180pt** (잔액 11,630 → 11,450). 다운로드 무료(한도 미설정).
- 번호계열 불량 스왑 리스크: +10~30pt — Stage별 검증으로 흡수.
- LFS: VARCOCombatClips git 제외, Drive 백업 소관.
