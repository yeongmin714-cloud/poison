# 625차 — Test_11 두 존 통일 스펙 (2026-12-25)

> 사용자 지시: "두 존으로 만들지 말고 최신 변경한 애니메이션으로 전부 통일". 622차의 두 존 비교 구조(절차 존 vs VARCO 클립 존)를 폐지하고 단일 통일 존으로 재계약. 진실원장 = 본 문서 + 소스(TestAnimationShowcaseSetup.cs).

## 통일 존 계약

- **단일 존 = VARCO 통일 존 Z=-25(근행 9) / Z=-35(원행 9) = 18종 9+9 대칭**
  - 클립 17종: DefIdToSpawnModelPath 전 순회(ordinal 정렬) — ShowcaseClipDriver 결정론 사이클(idle→walk→run→attack→hit→roar)
  - 슬라임 1종: 클립 미보유(리그 거부) — ProceduralDefIdToSpawnModelPath["slime"]=VARCO_Cute_Green_Slime + SpecialCreatureAnimator.Slime(스케일 펄스) + ShowcaseWanderDriver, 원행 말미 col8(8.80, -0.50, -35.00)
- **폐지**: 구 절차 존(Z=-15, 6종 구형 *_Rigged + 절차 애니) — rabbit/swamp_croc/griffin/minotaur/manticore는 클립 버전이 통일 존에 이미 존재하므로 중복 제거, slime는 위 형태로 존내 유지
- **모델 해석 동기화**: 쇼케이스 GetMonsterModelPath = 실제 스포너 3단 조회(클립 표 → 절차 표 → 레거시 *_Rigged 폴백). stale 복사본 문제 해소 — 향후 표 갱신이 쇼케이스에 자동 반영
- **F8 확대관찰**: 대상 = 통일 존 전체(클립 17종 + 슬라임) — _showcaseMonsters 양쪽 스폰 경로에서 채움
- **진단([ShowcaseDiag])**: 슬라임 1종 대상으로 축소(절차 매핑 검증 대상이 슬라임만 잔존)
- 병사 존(Z=0, 3모델)·NPC 존(Z=15)·ShowcaseMonitor(HumanoidClip)·CameraZoom — 무변경

## 금지

- CreateShowcaseMonster(절차 빌더)를 클립 보유 종에 재사용 금지(모델=VARCO·애니=절차 불일치)
- DefIdToSpawnModelPath/ProceduralDefIdToSpawnModelPath 표 수정 금지(테스트 핀 — 17종 고정)
- 절차 존 부활 금지(사용자 폐지 지시 — 재논의는 별도)

## 검증 (QA 단계)

1. 컴파일 CS=0(compile.log)
2. EditMode 전수 — baseline **3468/3450/18 1:1**(신규 핀 +1 → 3469/3451/18 기대, 신규 실패 0 게이트)
3. Test_11 배치 Play 프로브: verdict=OK · [ShowcaseClip] 17종 매트릭스 유지 · 슬라임 원행 col8 스폰 · 구 절차 존 🐾 6종 로그 소멸 · 예외 0
4. 핀: ShowcaseClipZoneTests.Showcase625_UnifiedZone_ModelPathSync_Pin(모델 해석 동기화 2건)
