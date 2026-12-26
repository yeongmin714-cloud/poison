# 631차 — 해골·유령 신규 몬스터 (VARCO 멀티뷰 → 이계 배선)

> 2026-12-26. VARCO 2 계정(yeongmin714@). 원장: 본 문서. 관련 스킬: varco-batch-rigging(멀티뷰 루트 절 추가).

## 산출 개요

| 자산 | 출처 | 경로 |
|---|---|---|
| 해골 GLB(리그본체) | 멀티뷰(정면c1+후면c1) → AI리깅(humanoid 23본) | `Assets/VARCOMonsterModels_Raw/Skeleton631/Skeleton631.glb` |
| 유령 GLB(무리그) | 멀티뷰(정면c1+후면c3) — 정적 계약 skins=0·nodes=1 | `Assets/VARCOMonsterModels_Raw/Ghost631/Ghost631.glb` |
| 스폰용 등록 | Resources 복사 | `Resources/Models/UserProvided/VARCO_Skeleton631.glb`·`VARCO_Ghost631.glb` |
| 클립 7종 | VARCO 직베이크(자체 리그) + 검스윙 재베이크 | `Resources/Animation/MonsterClips/Skeleton631_{Idle,Walk,Run,Attack,Hit,Death,SwordAttack}.asset` |
| 컨트롤러 | Shadow_Assassin_AC guid 스왑(8스테이트, 잔존0) | `Resources/Animation/Controllers/Skeleton631_AC.controller` |
| 절차 부양 | 유령 전용 | `Assets/Scripts/Systems/GhostFloatController.cs` (0.15m·2.4s·요±4°·이름해시 결정론) |
| 이계 배선 | 웨이브 적 2종 배정 | `AfterlifeEnemy.cs`(SetVisualKind+GLB비주얼+폴백)·`AfterlifeSurvivalSystem.cs`(i%3==2→유령) |

## 클립 원장

- 직베이크(자체 리그, 10pt/건): zombie_stiff_idle_looping→Idle(9.60s)·zombie_walk_looping→Walk(6.50s)·zombie_swiping_attack→Attack(20.70s)·hit_body_shake→Hit(6.37s)·monster_death→Death(10.07s)·jog_looping→Run(4.63s)·sword_swing17→SwordAttack(4.10s)
- **0pt 차용 경로는 실패 실측**: ShadowAssassin_jog/sword_swing17 FBX 크로스모델 바인드 → lift +0.235/+0.304 실패(바인드 높이 불일치) → VARCO 재베이크로 수리(−0.040/−0.018). "같은 인간형 템플릿"이어도 모델이 다르면 무매핑 직결 불성립 — 627 무매핑 규칙은 **동일 모델 재리깅 간에만** 성립.
- Run lift −0.040 = LiftWarn(0.04) 경계선상(태그 미발동) — Play 관찰 유지.

## 검증 기록

- GLB 리패킹 3중 버그 실측(shift 오류→정렬 파탄→재배선 유실) — 수리 스크립트 `/tmp/varco2/resize_glb_tex2.py`(세션 한정 — 프로젝트 Tools 미편입, 재사용 시 스킬 기록 참조)
- lift 감사: idle −0.016 / walk +0.003 / run −0.040 / sword −0.018 — 게이트 통과(±0.04)
- Play 캡처 17장(RT 오프스크린): walk/run/swordattack/idle/ghost — vision 전 항목 정상(스킨 붕괴·꺾임 0건)
- 이계 배선: 리소스 체인 OK·스켈레톤 컨트롤러 바인딩 OK·유령 부양 OK·Default 프리미티브 폴백 OK
- Afterlife 회귀: 75/75 통과
- 컴파일: error CS 0
- 함정 신규 실측: `visual.GetComponent<Animator>() ?? AddComponent` — fake-null 통과 후 SetController MissingComponentException. `??` 금지, 명시 null 검사.

## 잔여

1. 월드 동굴(던전) 몬스터 편입 — MonsterDatabase def 신설+던전 스폰 테이블 연계가 필요(CaveInteriorBuilder는 몬스터 스폰 미보유). 이계는 완료.
2. Drive 백업 — 신규 GLB 2종+클립 7종+컨트롤러 1종 (D 부재로 D백업 불가 — Drive만 유효 경로).
3. 커밋: 628~631 통합(코드+컨트롤러 원장) — 클립 .asset·GLB는 git 제외 유지(Drive 소관 — 사용자 확정 전략).
4. 사망 클립 10.07s vs 디스폰 2s — 가라앉기 구간만 재생 후 소멸(수용). 풀 재생 원하면 디스폰 지연 조정 별도 지시.
