# [259차] QA 재판정 지시서 — QA 서브에이전트(2차)

> 핀 갱신(구현 2차, docs/259_PINFIX_DIRECTIVE.md 수행 완료 — 컴파일 09:42:39 error CS=0) 이후 EditMode 재런·재판정.
> 정책: `docs/AGENT_DELEGATION_POLICY.md`. 3단계 구분 필수.

## 절차
1. **재런 전 위생**: `tasklist.exe | grep -i unity` 부재 확인 + 신규 .cs가 compile.log(09:42:39)보다 최신이면 재컴파일 먼저.
2. 기동: `cd /mnt/c/Unity/code && nohup bash /mnt/c/Unity/code/run_editmode_check.sh > /home/korea/tmp/editmode259b.log 2>&1 & echo PID=$!` — terminal(background=true).
3. 런 성립 3점(XML mtime 신선 / 로그 러너 마커 / Unity.exe 소멸) + `grep -c "error CS"` 런 로그 0.
4. XML 판정(python ElementTree, fullname+result):
   - **기대: 총 3277 / 통과 3258 / 실패 19**.
   - 실패 집합 = 실효 baseline 19건(/home/korea/tmp/baseline258_results.xml 또는 기존 스냅샷) 1:1 — GONE 0·신규 실패 0.
   - 이전 런(qa259-editmode-results.xml, 22실패)에서 파손됐던 3케이스가 전부 Passed로 복귀 확인:
     `UTKSlot_ApplyFigmaSlotGeometry_IsOptInOnlyVocabulary` / `PlayerCastleBedAndAlchemyStation_AreAttachedAndRouteToTheirToolkitWindows` / `Workbench_UsesEInputAndRoutesEquipmentCraftingToWeaponForge`
   - 신규 10건(`CraftingPanelFigma259Tests` `_Figma259` 접미) 전부 Passed 유지 확인.
5. 결과 보존: `cp TestOutput/editmode-results.xml TestOutput/qa259b-editmode-results.xml`.

## 산출물
1. 3단계 구분 표기(컴파일=증거 대조 / EditMode=재런 / Play=미실행 게이트)
2. 수치+실패집합 diff+3케이스 복귀+신규 10건 판정
3. 증거 경로(XML/로그)
4. 미검증 항목 명시. 한국어 보고.
