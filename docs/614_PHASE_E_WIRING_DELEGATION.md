# 위임 지시서 — Phase E 풍성화: 임포트·컨트롤러 확장·배선 (구현 서브에이전트용)

> 감독자가 작성. 이 문서가 유일한 명세. VARCO FBX 생산은 완료됨(44/44 COMPLETED, 다운로드 완료).
> 범위 밖 수정 필요 시 즉시 보고 후 승인 대기.

## 0. 자산 현황 (이미 착지 — 수정 금지)
- 원본 FBX 44종: `Assets/VARCOMonsterAnims_Raw/` (gitignore 등재 — 절대 커밋 금지)
  - 인간형 7종 × 5키: `monster_death` / `hit_body_shake` / `cautious_monster_roar` / `breathing_stance` / `prone_get_up`
    (ArmoredMinotaur·ShadowAssassin·SpectralBanshee·WoodenForestSpirit·MossyStoneGolem·WildTroll·SwampOgre)
  - 4족: BabyBoar(horse_death_front·horse_startled_left·horse_idle_1·horse_rear_up),
    BabyFawn(deer_idle_1·deer_startled_left), FieryBabySalamander(dog_death_front·dog_hit_front·dog_sit_idle)
- VARCO FBX 클립명 = "Take 001" — 반드시 의미명으로 리네임 후 추출(275차 함정).
- 기존 임포터: `Assets/Editor/MonsterAnimImportBatch.cs` — 1단계(Idle/Walk/Run/Attack) 임포트 경로 존재. 이걸 확장하거나 동일 패턴 신설 배치.
- 컨트롤러: `Assets/Resources/Animation/Controllers/{몬스터}_AC.controller` 17종 — 상태 Idle/Walk/Run/Attack,
  파라미터 Speed(float)·Attack·Death 트리거. **Death 트리거는 코드 계약(AnimalAI.IsDead 폴링→TriggerDeath)이 이미 있으나
  컨트롤러에 Death 상태가 없어 no-op 중 — 이번에 상태 추가 시 무코드 활성.**
- identity 리타깃 실측(276차): 29본 템플릿 = Salamander·Wolf·Hedgehog·Lizard 완전 동일(본명+체인 29/29) —
  Salamander용 dog 클립을 그대로 3종 컨트롤러에 할당 가능. 39본 템플릿 = Boar·Fawn 동일.
-bone_N 기하 리타깃 3종(manticore/swamp_croc/rabbit): 276차에 RETARGET_MAP.json 기반 파이프라인으로 완성된 전례 있음 —
  도구가 발견되면 horse/deeder 신규 클립에도 재적용, **도구가 없거나 재적용이 불안정하면 이번 라운드 제외하고 보고**(3종은 기존 walk/run 유지).

## 1. 범위 파일 (화이트리스트)
1. `Assets/Editor/MonsterAnimImportBatch.cs` (확장 — 클립 추출 카테고리 추가)
2. `Assets/Resources/Animation/Controllers/*_AC.controller` (에디터 배치로 수정 — 10종 대상, 아래 표)
3. `Assets/Resources/Animation/MonsterClips/` (신규 .asset 클립 + .meta)
4. `Assets/Scripts/Systems/Animation/MonsterClipAnimator.cs` (TriggerHit/TriggerRoar + 상수)
5. 몬스터 피격 데미지 경로 파일(조사 후 최소 1개 — AnimalAI의 IDamageable/TakeDamage 수신 지점 예상) — **발견 못 하면 보고**
6. `Assets/Scripts/Systems/MonsterAggroSystem.cs` (Alert 진입 → 포효 훅, 최소 변경)
7. 테스트: `Assets/Scripts/Tests/EditMode/MonsterClipAnimatorTests.cs` 확장(또는 인접 신규)

## 2. 클립 추출 매핑 (임포트 배치)
원본 FBX → Resources/Animation/MonsterClips/{이름}.asset:
- 인간형 7종: `_monster_death`→`{M}_Death`, `_hit_body_shake`→`{M}_Hit`, `_cautious_monster_roar`→`{M}_Roar`,
  `_breathing_stance`→`{M}_Idle`, `_prone_get_up`→`{M}_SpawnRise` ({M}=FBX 접두와 동일: ArmoredMinotaur 등)
- BabyBoar: `horse_death_front`→`BabyBoar_Death`, `horse_startled_left`→`BabyBoar_Hit`,
  `horse_idle_1`→`BabyBoar_Idle`, `horse_rear_up`→`BabyBoar_Roar`
- BabyFawn: `deer_idle_1`→`BabyFawn_Idle`, `deer_startled_left`→`BabyFawn_Hit` (사망은 Boar_Death 공유)
- FieryBabySalamander: `dog_death_front`→`FieryBabySalamander_Death`, `dog_hit_front`→`FieryBabySalamander_Hit`,
  `dog_sit_idle`→`FieryBabySalamander_Idle`
- 루프 설정: Idle만 loop=true, Death/Hit/Roar/SpawnRise는 loop=false(1회 재생).

## 3. 컨트롤러 확장 (10종 — 위 7인간형+Boar/Fawn/Salamander)
각 {M}_AC에:
- **Idle 상태 모션 교체**: 기존 Idle 상태가 참조하는 모션을 `{M}_Idle`로(기존 모션이 없었다면 신규 할당).
- **Death 상태 + Death 트리거 추가**: `{M}_Death`, loop=false, exit 전이 없음(최종 상태). 기존 Death 트리거 계약과 이름 일치(MonsterClipAnimator.DeathParam="Death").
- **Hit 트리거 + Hit 상태**: `{M}_Hit` 재생 후 exit time으로 Idle 복귀. 어떤 상태에서도 Hit 트리거 수용(전이 소스=Idle/Walk/Run).
- **Roar 트리거 + Roar 상태**: `{M}_Roar` 후 Idle 볼귀. 소스=Idle/Walk/Run.
- **SpawnRise**: 컨트롤러 default state를 `{M}_SpawnRise`로 하고 exit time→Idle 전이(스폰 즉시 1회 재생 — 코드 0 계약).
  Walk/Run/Attack 트리거는 SpawnRise에서도 즉시 탈출 가능하게 전이 추가(스폰 직후 전투 개시 지연 방지).
- 기존 Speed·Attack 계약 무변경. 컨트롤러 YAML fileID/서브에셋 등록 함정(276차 실측: 빈 껍데기 금지) 준수.

### identity 공유 컨트롤러 (추가 3종 — 무료)
- `Wolf_AC`/`Electric_Spine_Hedgehog_AC`/`Molten_Fire_Lizard_AC` ← FieryBabySalamander의 Death/Hit/Idle 클립 직결(29/29).
- `BabyFawn_AC` Death ← `BabyBoar_Death`(39/39).
- 위 3종 bone_N 리타깃(manticore/swamp_croc/rabbit)은 §0 기준 판단 — 불가 시 제외 보고.

## 4. 배선 (MonsterClipAnimator + 피격/어그로 훅)
- 상수 신설: `HitParam="Hit"`, `RoarParam="Roar"`(기존 Speed/Attack/Death 계약과 동일 스타일).
- `TriggerHit()`/`TriggerRoar()` public 추가 — 기존 TriggerAttack 패턴 준용(파라미터 부재 컨트롤러 no-op, LastTriggerRequested 계약 확장).
- **피격 훅**: 몬스터가 데미지를 받는 경로(AnimalAI의 IDamageable 구현/TakeDamage 수신 — 조사)에서
  TriggerHit 호출. **스팸 방지: 몬스터별 최소 간격 1.5s**(인스턴스 필드, 정적 금지). 사망 중(IsDead)엔 발화 금지.
- **포효 훅**: MonsterAggroSystem의 Alert 진입 지점에서 해당 몬스터의 MonsterClipAnimator.TriggerRoar() 1회.
  (Combat 재진입엔 재발화 허용 — Alert '진입' 에지만). 컴포넌트 부재 종은 조용히 no-op.
- Death는 코드 추가 없음(기존 폴링이 컨트롤러 상태만으로 동작). SpawnRise도 코드 추가 없음(default state).
- 절차 6종(SpecialCreatureAnimator 경로)에는 영향 0 — 컨트롤러 미보유로 Trigger no-op 계약이 지킨다.

## 5. 테스트
- 컨트롤러 10종(+공유 3종) YAML 파싱: Death/Hit/Roar 파라미터 존재, Death 상태 존재, default state=SpawnRise 확인.
- MonsterClipAnimator: TriggerHit/TriggerRoar no-op(컨트롤러 부재)·LastTriggerRequested 기록·HitParam/RoarParam 상수.
- 피격 스팸 방지: 1.5s 내 2회 데미지 → TriggerHit SetTrigger 1회만(가능한 public 계약 관찰로).
- 기존 테스트 전부 유지 — SpawnModelMapping_* 등 계약 무수정.

## 6. 검증 (구현 서브에이전트 범위)
- 컴파일: `bash /mnt/c/Unity/code/compile_test.sh` 에러 0 (UnityLockfile 사전 확인)
- 신규/확장 테스트 필터 실행 0 failed. EditMode 전수는 QA 몫. Play 검증 불요(사용자 게이트).

## 7. 완료 기준 / 보고
- 임포트 로그(추출 클립 수/리네임 목록) / 컨트롤러별 상태·트리거 추가 요약 / diff 요약 /
  컴파일·테스트 증거 / 범위 밖 0건 문구 / bone_N 3종 처리 결과(적용 or 제외 사유) / 미해결 열거
