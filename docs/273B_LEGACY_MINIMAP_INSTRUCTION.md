# 273차 후속 지시서 — 구식 uGUI 미니맵(MinimapUI) 은퇴 — UTK 단일 소스화

> 배경: 사용자 보고 "미니맵 UI 중 UTK가 아닌 나머지(양쪽 막대=온도·소음 게이지) 제거".
> 원인: MinimapUTK(272차 리스킨)와 구식 uGUI MinimapUI(원본 — 온도 게이지 좌측/소음 게이지 우측/날씨 아이콘 포함)가 **이중 렌더**.
> 원칙: MinimapUI.cs 원본 파일은 **수정 금지**(포팅 원본 계약 — GuardSquadHotbar 은퇴 선례 준용). 생성 경로와 씬 배치만 정리.
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 신규 .meta 금지. 범위 외 수정 금지. 차수 주석 [273차 후속].

## 수리 지시 (3개 생성 경로 전부)

### 1. Assets/GameSetup.cs — 자동 생성 차단
- L1119~1124 부근의 MinimapUI 생성 블록(`if (FindAnyObjectByType<MinimapUI>() == null) { ... AddComponent<MinimapUI>(); }`) 제거.
- 제거 자리에 근거 주석: `[273차 후속] 구식 uGUI 미니맵(MinimapUI — 온도/소음 게이지·날씨 아이콘 포함) 은퇴 — MinimapUTK(272차 리스킨) 단일 소스화, 이중 렌더 해소. GuardSquadHotbarUTK 은퇴 선례 준용.`
- L147/L193 부근 문서 주석 중 MinimapUI 언급과 실제 동작이 모순이면 그 문장만 정정(문서 정합 — 코드 로직 무변경).

### 2. Assets/Scripts/Core/GameManager.cs — Ensure 차단
- L228~229 부근 `// 14. MinimapUI (UI) — 우측 상단 원형 미니맵` + `CreateSystemIfMissing("MinimapUI");` 제거 + 동일 근거 주석 승계.
- 나머지 CreateSystemIfMissing 목록 무손상.

### 3. Assets/Scenes/MainScene.unity — 씬 배치 인스턴스 비활성
- GameObject `MinimapUI`(fileID 988092871, m_Name: MinimapUI 블록)의 `m_IsActive: 1` → `0` (1라인 YAML 수술 — 오브젝트 삭제 아님, 되돌리기 가능).
- fileID 988092871의 부모/형제 참조는 그대로 유지(비활성만). Unity 에디터 구동 중 편집 금지 — 배치 프로세스 없음 확인 후 수술.
- 씬 YAML 편집 후 brace/구조 무손상 자가 확인(파일 크기 변화 ± 수백 바이트 이내).

### 4. 검증 (사전 grep + 컴파일)
- 사전 grep: Tests/EditMode 전수에서 `MinimapUI`, `CreateSystemIfMissing` 핀 존재 확인(현재 0건 확인됐으나 재확인) — 발견 시 [273차 후속] 근거 주석으로 승계 후 부모 보고.
- 컴파일 `error CS=0` + 로그 경로 제출.

## 증거 제출
- 수정 파일 목록 + git diff --stat + 컴파일 증거 경로 + 범위 준수 선언.
- 금지: MinimapUI.cs 자체 편집, MinimapUTK.cs 편집, 그 외 범위 외 파일, EditMode 런(QA 몫), 커밋.
