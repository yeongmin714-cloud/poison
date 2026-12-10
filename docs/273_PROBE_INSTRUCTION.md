# 273차 Phase C-1 지시서 — 패링 FX 원기둥 진단 프로브 (수리 금지·진단만)

> 스펙 본문: docs/273_ROUND_SPEC.md §4. 본 지시서는 그중 **C1 진단** 세부.
> **이 단계에서 런타임 코드 수정 금지** (PlayerCombat/ShockwaveRingFX/ParryAssetFX/Resources 복사 전부 다음 단계).
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 신규 .meta 금지(Unity 생성).

## 목적
사용자가 본 "패링 시 원기둥(세로 기둥형 실루엣)"의 근원 프리팹을 확정하고,
세로 파동 프리팹(VFX_Shockwave_Vertical_01_White)의 기준축/방향을 실측한다.

## Probe273ParryFx.cs 요건 (신규, Assets/Editor/)
- 배치 실행: `Unity -batchmode -projectPath C:\Unity\code -executeMethod Poison.Editor.Probe273ParryFx.Run -logFile TestOutput/probe273.log` (WSL 경로 변환 절차 준수 — 기존 Probe270SwordGrip/Probe248 패턴 grep 후 준용)
- 씬: 임시 씬(또는 편집용 빈 씬)에 카메라 1대 + 스폰 포인트. 캡처 512×512.
- **후보 6종 각각 단독 스폰 → 1프리팹당 1장 캡처** (`TestOutput/Probe273_<이름>.png`):
  1. `Guard_01` — AssetDatabase.LoadAssetAtPath("Assets/Resources/VFX/Parry/Guard_01.prefab")
  2. `Holy hit` — "Assets/Resources/VFX/Parry/Holy hit.prefab"
  3. `Hit_01` — "Assets/Resources/VFX/Parry/Hit_01.prefab"
  4. `FlatWhite` — "Assets/Resources/FX/Shockwaves/VFX_Shockwave_01_White_Big_1s.prefab"
  5. `Vertical_id` — "Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_Vertical_01_White_Big_1s.prefab" 회전 identity
  6. `Vertical_facing` — 동일 프리팹, `Quaternion.LookRotation(Vector3.forward)` (sparkDir 가설) — 캡처는 카메라를 -Z쪽에서 +Z 방향 바라보게(즉 파동 평면이 카메라 정면이 되는 각도) 배치
  7. `ProcRing` — 절차 `ShockwaveRingFX.Spawn(pos, 1.2f, white, 0.55f)` (EditMode 가드 — 156차 P5 선례: Application.isPlaying ? Destroy : DestroyImmediate 주의, RingRunner가 Update 의존이면 EditMode에서 정지 프레임 상태 캡처 + 로그에 그 사실 기록)
- 각 캡처 후 프리팹 **자식 계층/렌더러 목록/로컬 스케일을 로그에 덤프** (`TestOutput/probe273.log` + 요약 `TestOutput/probe273_result.txt`).
- 카메라 위치: 스폰 지점에서 3m 거리, 높이 1.2m, 스폰 지점 응시 (스폰 지점 y=0.9 접촉점 기준). 배경 대비를 위해 배경 오브젝트 없이(스카이박스 솔리드 컬러 #404040 권장).
- EditMode 안전: Instantiate는 에디터에서 그대로, 정리는 DestroyImmediate. ParticleSystem은 캡처 시점(스폰 직후 0.3s 유예 — 기존 Probe 300프레임 유예 선례 준용)에 잡을 것. 배치 실행 종료 후 EditorApplication.Exit(0) — 실패 시 Exit(1) + 원인 로그.

## 완료 기준
- TestOutput/Probe273_*.png 6~7장 + probe273_result.txt (후보별 스폰 성공/실패 + 자식 계층 요약)
- 런타임 코드 무변경(아래 파일 git diff 0 확인해서 보고): PlayerCombat.cs / ShockwaveRingFX.cs / ParryAssetFX.cs / Assets/Resources/FX/Shockwaves/

## 증거 제출
- 캡처 파일 경로 목록 + result.txt 전문 + git diff --stat(런타임 파일 무변경 증명)
