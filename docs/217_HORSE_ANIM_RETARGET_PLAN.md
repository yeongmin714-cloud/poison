# 217차 계획 — 말 애니메이션 정밀 리타깃(클립 베이크) — 사용자 확정 C안

> **[P0 완료 2026-11-28 — BRANCH_A 확정]** TestOutput/retarget217/geometry_report.txt:
> - 본 오프셋 길이 동치(±2cm) **31/40**·평균차 1.57cm → **시퀀셜 방향정렬 리타깃 채택**(IK 불요)
> - 상위 길이차: f_hoof ±9.5cm·upper_arm 3.3cm·tail.001 2.8cm (앞다리 말단 집중 — 베이크 검증 시 우선 확인)
> - GLB 3품종 간은 23/40만 동치(품종별 비례 상이) → **품종별 개별 베이크**(소스 1종 → 3품종 각각)
> - 축 규약 상이(FBX +Z / GLB +Y) — 월드 델타 방식이라 무영향(아래 알고리즘)
> - bounds 스케일 비율 FBX→GLB백마 ≈0.77~0.90 비균등 — 회전만 이식(포지션 커브 미사용)이라 무영향
> - 텍스처 트랜스플랜트 기각(vision: UV 왜곡·줄무늬 — 메시 상이 4111 vs 4130 verts)
> - FBX 모델 스폰 경로(FS1~FS6 전부 STANDING)는 검증됐으나 전 품종 갈색 메시라 채택 안 함

---

## 확정 알고리즘 — 월드 델타 리타깃 (BRANCH_A)

프레임 t마다, 본 i마다(월드 기준, 양측 GO=identity):
1. δ_i = Wx_i(t) × inv(Wx_i^bind) — 소스 리그에서 본 i의 **바인드 대비 월드 회전 델타**
2. W'_i(t) = δ_i × WY_i^bind — 동일 델타를 대상 리그 바인드 월드에 적용
3. q'_i(t) = inv(W'_parent(i)(t)) × W'_i(t) — 로컬 회전 역산 → 애니메이션 커브로 기록

- **장점**: 클립의 Root 270° 아티팩트가 델타 방식에서 자동 소멸(idle이 소스 바인드 홀드면 δ=항등 → 대상 바인드 정립 유지), 본 길이/오프셋 차이에 무관(각 품종 자기 비례 유지), 품종 간 축 규약 차이 무영향.
- 루트 **position 커브 미기록**(제자리 애니 — 루트모션 이중 계 금지 계약)·scale 커브 미기록.
- 리프 본(hoof/tail.005/head)도 동일 공식(월드 회전 델타는 방향 정의 불요).

---

## P1 — 리타깃 베이커 (에디터 툴)

- `Assets/Editor/HorseRetargetBaker217.cs`:
  1. 소스: Assets/Animations/말/황마{대기,걷기,질주,앞발 들고 서기}.fbx — 모델 인스턴스에서 각 클립을 15fps 샘플링(Walk 3.47s≈52프레임 등).
  2. 프레임마다 위 알고리즘으로 대상 리그(백마/적토마/황마 GLB 각각) q' 산출 → AnimationClip 회전 커브 작성(경로=대상 상대경로 38본 — W0b 매칭 재용).
  3. 산출: `Assets/Animations/Retarget217/{백마,적토마,황마}_{idle,walk,gallop,rear}.asset` (12클립, 원본 무손상).
  4. 자체 검증: 베이크 클립을 대상 GLB에 AnimationMode 샘플링 → 판별식(idle=STANDING 필수·walk=STANDING 유지+다리 교차) + 소스 관절 월드 위치와의 오차 통계(스케일 보정 후) + PNG(대기/걷기 × 3품종).
- 산출: retarget217/bake_report.txt + bake.json.

## P2 — 배선 전환

- 컨트롤러 3건(백마_AC/적토마_AC/황마_AC)의 Idle/Walk/Gallop/Rear 모션 → 보정 클립 교체(MixamoControllerBuilder 매핑 갱신 — 재빌드 회귀 방지).
- HorseMountSystem.SpawnHorse: **품종별 Animator 재부착 복원**(214차 철수분 — 보정 클립은 대상 리그 전용이라 안전) + HorseAmbientIdle/HorseGaitSynth 부착 **제거**(LateUpdate 이중 기록 충돌 방지 — 전 품종 실애니 전환). (폴백: 베이크 실패 품종은 현행 절차 애니 유지 분기.)
- 계약테스트: 컨트롤러 모션 guid→보정 클립 귀속 핀 + 214/215/216차 핀 갱신(Animator 철수 핀 → 품종별 복원 계약 전환·GaitSynth 미부착 핀).

## P3 — QA + Play

- 컴파일 CS 0 + EditMode 전수(216차 baseline 2914/2894/20) 1:1.
- Play: 대기/걷기/질주/앞발들기 애니 발동·탑승 중 Walk/Gallop 전이·다리 정방향·접지.

## 리스크

1. 월드 델타 방식은 "양 리그 바인드가 등가 포즈(정립)"를 전제 — W0d로 양측 STANDING 확인済 ✓
2. 소스 idle이 바인드 홀드가 아닌 부분(머리 끄덕임 등)은 델타로 정상 이식.
3. bake 비용: 12클립 × ~50프레임 × 38본 — 배치 수 분.
4. stale UnityLockfile 재발 가능 — 런 전 tasklist+lock 정리 루틴 유지.

## 진행 순서
P1(베이커+검증) → P2(배선) → P3(QA) → Play 승인. 구현/QA 서브 분리 위임 유지.
