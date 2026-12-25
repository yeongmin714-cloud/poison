# 623차 — 그리핀·늪지악어 VARCO 신형 전환 (이미지→메시→리깅→클립→Unity 배선)

## 전제 (이미 완료된 VARCO 산출물 — 2026-12-25 실측)
- 시안: 그리핀 v2 정면/후면(v4) · 악어 v2 정면/후면 — 위협 스타일 통일 (vision 합격)
- 메시: 그리핀 231,750v · 악어 249,958v (GENERATE_TEXTURED_MESH 200pt×2)
- 리깅: **quadruped 1회 성공** — griffin=AI_RIG da765cfb-bfaf-40c6-afcb-2792cc228643,
  alligator=AI_RIG 09a5b4cf-73bb-4471-b162-4d70cf5d6bcc (0pt)
- 클립: **29본 동일 템플릿**(Root/spine.001~006/thigh.L/tail… 블렌더식) 직베이크 —
  dog_walk · dog_gallop_left_lead · dog_death_front · dog_hit_front · cat_idle_1 ×2종 = 10건 COMPLETED
  (신형 리그 = dog+cat 이중 family 실측; horse/deer는 400 family 거부 — 무과금. cat_walk 프로브 2건은 미사용 부산물)
- 원본 수납: `Assets/VARCOMonsterAnims_Raw/griffin_alligator_623/` (10 FBX + 2 GLB + manifest.json, 773MB,
  git 제외 — §213 LFS 정책) · Drive 백업 `gdrive:PoisonBackup/VARCOMonsterAnims/griffin_alligator_623` (rclone 진행)

## 목표
1. griffin — **클립 경로 전환**(현: 구형 Griffon_Rigged+절차 애니) → VARCO 신형 GLB + 클립 컨트롤러
2. swamp_croc — **모델 교체**(현: 구형 VARCO_Swamp_Alligator + deer 소스 기하 리타깃, 사용자 보고 "팔이 위로" 리깅 결함) → 신형 GLB + 직베이크 클립
3. MonsterAnimImportBatch 확장 phase로 임포트·컨트롤러 배선 (기존 파이프라인 재사용 — a~f 선례)
4. Test_11 VARCO 클립 존 자동 반영(17종) + QA(컴파일/EditMode/Play 프로브)

## 구현 범위

### 1) `Assets/Editor/MonsterAnimImportBatch.cs` — 신규 phase (기존 a~f 스타일 준수)
- Spec 2종 추가: Monster="Brown_Griffin"(FbxPrefix=griffin_) / Monster="Swamp_Alligator"(FbxPrefix=alligator_)
  — raw dir = `Assets/VARCOMonsterAnims_Raw/griffin_alligator_623/` 하위 FBX만 대상(파일명 접두 매칭)
- FBX 임포트: Generic + "Take 001" 클립 → 파일명 key로 개명 추출 → `MonsterClips/{Monster}_{key}.asset`
  (walk=dog_walk·gallop=dog_gallop_left_lead·death=dog_death_front·hit=dog_hit_front·idle=cat_idle_1 — idle만 loop.
  cat_walk_*.fbx 2건은 **미사용**(raw 보존만) — 임포트 제외 목록 명시)
- 컨트롤러: `Resources/Animation/Controllers/Brown_Griffin_AC.controller` 신설,
  `Swamp_Alligator_AC.controller` 갱신(**GUID 보존 멱등** — 기존 자산 로드 후 파라미터/상태 보완, 22차 선례)
  - 파라미터: Speed(float) 필수(클립 경로 게이트) + Attack/Hit(trigger — 4족이라 Attack 상태 없어도 파라미터는
    기존 4족 관례대로 보유; Hit는 MonsterClipAnimator.TriggerHit no-op 방지 위해 상태+트리거 배선)
  - 상태: Idle(디폴트=cat_idle_1 loop) ↔ Walk(dog_walk, Speed 0.05) ↔ Run(dog_gallop_left_lead, 임계 0.5 양방향)
    + Walk·Run→Hit(Hit 트리거)→Walk(exit time) + AnyState→Death(Death 트리거 — IsDead 폴링 무코드 활성 선례)
  - 바인딩 전수 검증: 클립 EditorCurveBinding 경로 vs GLB 스켈레톤 경로 샘플 로그(기존 e) 검증 패턴 — 29본 직베이크라
    리타깃 0 기대, 불일치 발견 시 경고 로그+보고(수리 금지)
- 모델 등록: GLB 2개 → `Resources/Models/UserProvided/VARCO_Brown_Griffin.glb`(신규 복사) +
  `VARCO_Swamp_Alligator.glb`(**교체 전 구형 파일을 VARCOMonsterModels_Raw/legacy/ 로 이동 보존 후 복사** — 원본 보존 원칙)
  GLB 원본 파일명: griffin_rigged_da765cfb.glb → Brown_Griffin.glb, alligator_rigged_09a5b4cf.glb → Swamp_Alligator.glb

### 2) 게임 코드 갱신 — `Assets/Scripts/Systems/Animation/MonsterClipAnimator.cs`
- DefIdToSpawnModelPath **16종→17종**: `["griffin"] = "VARCO_Brown_Griffin"` 추가 +
  `["swamp_croc"]` = "VARCO_Swamp_Alligator" 유지(GLB만 신형 교체 — path 문자열 불변)
- 표 주석에 [623차] 근거 추가. **ProceduralDefIdToSpawnModelPath·MonsterSpawner·AnimalAI·ApplyControllerHint 무변경**
  (griffin은 이제 클립 표에 들어가 ApplyControllerHint가 절차 컴포넌트를 정리·클립 분기 재설정 — 기존 게임 경로 그대로 작동)

### 3) 테스트 계약 갱신 — `MonsterClipAnimatorTests.cs`
- Count 핀(314행): 16 → **17** (SpawnModelMapping_* — [623차] 근거 주석)
- griffin 핀(329~330행 "griffin은 클립 미보유"): 반전 → ContainsKey("griffin") Is.True + "클립 경로 전환 [623차]"
  — **의도 보존 주석** 필수(계약 진화, 스냅샷 갱신 선례)
- 신규 1건: `GriffinCroc623_ControllerAndClipsWired` — Brown_Griffin_AC·Swamp_Alligator_AC 존재 + Speed 파라미터 보유 +
  MonsterClips/{Brown_Griffin|Swamp_Alligator}_{walk|gallop|death|hit|idle}.asset 존재 + 모델 GLB 2개 Resources 존재
- 기존 테스트 그 외 무수정

### 4) 금지 사항
- ProceduralDefIdToSpawnModelPath/ShowcaseClipDriver/ShowcaseWanderDriver/AnimalAI/MonsterSpawner 수정 금지
- Test_11의 절차 존(6종) 무변경 — 클립 존은 표 기반 자동(17종, 2줄 9+8 — [624차] 8+8 잔존 시 17번째 wolf가 미노타우로스와 동일 좌표 겹침 실측 → 용량 9 수리)
- RETARGET_MAP.json 사용/수정 금지(신형은 리타깃 불필요 — 직베이크 네이티브)
- VARCOMonsterAnims_Raw 내용물 이동·삭제 금지(부수적으로 Unity가 .meta 생성하는 것만 허용)
- git 커밋 금지(부모 게이트)

## QA 범위 (별도 위임)
1. 컴파일 CS=0 (C:\Unity\code, 6000.4.10f1 batchmode)
2. EditMode 전수 — baseline **3466/3448/18**(622차) → 계약 갱신 2건(갱신 후 GREEN 유지)+신규 1건 →
   기대 **3467/3449/18** 형태 보고(실패 신규 0 게이트) — stale 계약 수리 1:1 선례 형식
3. Test_11 헤드리스 Play 60~75s 프로브: [ShowcaseClip] **17종 전량**(griffin/swamp_croc 포함) walk/run/attack/hit/roar
   발화 + 예외 0 + 절차 존 병존 — 리포트 TestOutput/probe623.log (+재임포트 웨이브 감시: 신규 12 FBX/GLB 첫 임포트 분은
   정상, 이중 임포트/락 오염은 결함 보고)
4. 증거: TestOutput/editmode623.xml + probe623_report.txt

## 리스크/주의
- FBX 70MB급×10 — 첫 임포트 수 분(HDD) — 배치 런 타임예산 넉넉히
- 컨트롤러 교체 후 기존 Swamp_Alligator_AC GUID 참조(씬/테스트) 보존 필수 — 멱등 패턴 준수
- 클립 바인딩 29본 불일치 발견 시 수리 금지·보고(원인=리그 재생성 여부 판단 자료)
