# 627차 — 몬스터 애니 "각자 독자적 수정" 구조 + 클립 규약 수리 원장 (2026-12-25)

> 사용자 지시: "피부가 꼬여서 나오는 애들 = VARCO 애니 적용이 잘못된 거지? 잘못된 거면 각자 독자적으로 수정할 수 있게 해줘" → "실행" 승인.
> 626차 진단(참조: qa-verification `references/round-626-clip-pose-audit.md`) — 본 문서가 수리 원장.

## 진단 원장 (확정 — 626차)

- **피부 꼬임 = 뼈대 꼬임의 결과** — 스킨은 본 웨이트를 따른다.
- 근원(최종 정정): **276차 FBX 규약 클립 vs GLB(glTF) 규약의 본 바인드 불일치** — 같은 리그라도 FBX 내보내기의 본 로컬 규약이 달라 절대 로컬 회전 적용 시 다리 접힘/전체 피치(리그 불일치 아님 — 276차 리그 GLB와 현행 GLB 골격 완전 동일 실측으로 확인).
- 부수 배선 결함(수리 완료): manticore·rabbit Idle→Walk@speed0 포즈홀더 → 정식 idle 클립+재생 계약으로 진화(핀 갱신 동반).

## 수리 방법 (확정 — 623차 패턴의 일반화, 0pt)

**VARCO animated-mesh 태스크의 GLB에는 베이크 클립이 glTF 규약으로 내장되어 있다** — 276차에 이미 과금된 베이크의 GLB 내장분을 회수해 추출하면 규약 정합 클립이 무료로 확보된다.

- 절차(모델별 독자 폐쇄 루프, 모두 스크립트화):
  ① `/nodes?parentId={디렉터}` → task/animated-mesh 전수 ② GLB 다운로드(무료 — 과금 아님) ③ 서명 식별(길이·프레임·루트Y — `~/.hermes/scripts/varco627_identify_copy.py`, 모델별 레거시 길이표) → `Assets/VARCOMonsterModels_Raw/{Model}627/{Model}627_{State}.glb` 복사 ④ `Assets/Editor/Probe627ExtractClips.cs`(범용 추출기 — 내장 AnimationClip → 독립 .asset, **루프 플래그=레거시와 동일 유지**(isLooping 읽기전용 — AnimationClipSettings.loopTime 경로)) ⑤ 컨트롤러 블록스코프 guid 스왑 ⑥ 핀 갱신 ⑦ **게이트: 컴파일 CS=0 → EditMode 전수 baseline 1:1 → Probe626 lift 표(walk |lift|<0.05) → Play 프로브**
  ⑧ 캐리어 GLB는 추출 후 삭제(.asset 자립 — 참조 없음).

## 결과 (Probe626 전종 재판정 — 2026-12-25 21:13)

- **완치(|lift|<0.05 전 상태) 6종**: minotaur(+0.003/-0.024/-0.007)·boar·deer·wild_troll·banshee·shadow_assassin — 다리 접힘/피부 꼬임 근원 소멸
- **walk 완치 추가 2종**: wolf(+0.038)·salamander(+0.044)
- **경계 근접 3종(±0.05~0.07)**: ogre(0.051)·forest_spirit(0.056)·stone_golem(0.065) — 육안 체감 미미
- **부분 개선(±0.1, 교차 적용 비례 잔존) 2종**: electric_porcupine·fire_lizard — 자체 베이크 276차 3회 실패 확정 종 — 잔여는 비례 차이(완화는 별도)
- **미처리 4종(별도 과제)**: manticore(+0.13)·rabbit(+0.29) = 리타깃 소스를 규약 정합 클립(Boar627 horse·Fawn627 deer)으로 재수행 과제 / swamp_croc(-0.30) = 623차 베이크 자체 품질(재베이크 or EDIT_ANIMATION) / griffin run(+0.13, minor)
- **과금 정산: 0pt 소모**(전부 기존 베이크 회수 — 예산 360pt 미사용)

## 배선 원장 (627차 후)

- 12컨트롤러 71상태 스왑: 인간형 7종(8상태씩)·boar(6)·fawn(5 — Death=Baby_Boar627_Death 39본 템플릿 공유 유지)·salamander(5) + 교차 3종(wolf·hedgehog·fire_lizard → Fiery_Baby_Salamander627_*, 자체 베이크 불가 종의 규약 정합 대체)
- 클립 소유 규약: {Model}627_{State}.asset — {Model} 컨트롤러만 참조. **타 모델 클립 차용은 교차 3종(wolf/hedgehog/fire_lizard←salamander)만 허용(자체 베이크 확정 불가 종 한정)**
- EditMode 전수 3469/3451/18 baseline 1:1 유지(핀 갱신: PhaseEHumanoids 전원·quadruped boar/fawn/salamander·교차 3종 루프)
- 14종 Idle speed=0 동결 계약 = 유지(재생 전환은 별도 지시)

## 독자 수정 구조 (각 모델이 격리된 수정 단위)

1. **컨트롤러 = 모델별 1:1 소유** (`Assets/Resources/Animation/Controllers/{Model}_AC.controller`) — 이미 구조상 격리. 모델 X의 배선/클립 수정은 Y에 무영향.
2. **클립 소유 규약**: 재베이크 산출 클립은 **{Model}_{clip명}.asset** (MonsterClips/ 기존 관례) — 해당 모델 컨트롤러만 참조. **타 모델 클립 재사용(차용) 금지** — 차용이 본 결함의 직접 원인(wolf·hedgehog·fire_lizard=도마뱀, boar·fawn·rabbit=사슴, manticore=말).
3. **모델별 수정 절차(런북 — 1모델 단위 폐쇄 루프)**:
   ① 대상 모델 GLB 업로드(varco3d upload) → ② AI 리깅(rig_model — 4족=quadruped 계열·인간형=auto, 모드 사다리는 varco-batch-rigging 스킬) → ③ ANIMATE 5~6클립(idle/walk/run/attack/hit[/roar/death] — in_place, 클립명 {Model}_{state}) → ④ GLB+FBX 다운로드 → ⑤ GLB 텍스처 2K 재팩(623차 레시피 — batchmode D3D12 업로드 버퍼 초과 방지) → ⑥ Resources 등록(신형 GLB 교체·구형 legacy/ 보존) → ⑦ 클립 추출(MonsterClips/{Model}_*.asset) → ⑧ 해당 컨트롤러만 배선 → ⑨ **검증 게이트: 컴파일 CS=0 → Probe626ClipPoseAudit 재실행(대상 종 walk |lift|<0.05) → EditMode 전수 baseline 1:1 → Play 육안**.
   - 모델 1종 = 독립 VARCO 태스크 체인 — 다른 모델 진행과 병렬 가능(큐 10병렬).
4. **Stage 1 = 0pt 파일럿**: 네이티브인데도 깨진 7종(minotaur·spectral banshee·shadow_assassin·stone_golem·wild_troll·ogre·forest_spirit)은 **재리깅만(AI_RIG=0pt)**으로도 클립 정합 가능(신GLB=AI리그 골격 → 기존 클립 바인딩 정합) — minotaur 1종 파일럿 → Probe626 판정 후 일괄.
   - 파일럿 실패 시(골격 비결정론) = 전면 재베이크(②③ 포함)로 전환.
5. **Stage 2 = 재베이크(10pt/클립)**: 차용 7종 — wolf 5·hedgehog 5·fire_lizard 5·rabbit 5·manticore 6·boar 2(walk/run)·fawn 2(death/run) = 30클립 ≈ 300pt.
6. **Stage 3 = 매몰/미세**: swamp_croc 재animate(~50pt — dog 베이크가 지면 하부 포즈 — 재요청) · griffin run(+0.13, 갤럽 재animate 10pt 선택).

## 비용 원장 (2026-12-25 잔액 4,290pt)

- AI_RIG/RIG/EDIT_RIG/EDIT_ANIMATION = **0pt** · ANIMATE = 10pt/클립.
- 전체 실행 상한: Stage1 0pt + Stage2 ~300pt + Stage3 ~60pt ≈ **360pt (잔액의 8.4%)**.

## 금지

- 타 모델 클립 차용 재발 금지(위 2). 컨트롤러 크로스 수정 금지. Probe626 게이트 미통과 모델의 쇼케이스/게임 스폰 교체 금지.
- 623차 신형(griffin·alligator GLB) 무단 재리깅 금지(현재 walk 정합 유지 자산).
