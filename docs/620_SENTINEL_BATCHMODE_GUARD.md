# 620차 — MagentaSentinel 배치모드 화면 스캔 가드 (지시서)

> 이 문서가 이 라운드 구현의 유일한 요구사항 원장이다. 범위 외 편집 금지.

## 배경 (12-24 실측)

12-24 v5 MainScene 배치 Play 프로브(`C:\Unity\code\TestOutput\probeCmain_unity.log`)가 Play 진입 첫 프레임에서 에디터 크래시로 종료됐다(리포트 미착지). 크래시 리포트: `C:/Users/korea/AppData/Local/Temp/Unity/Editor/Crashes/Crash_2026-12-23_201254500`.

크래시 스택(역순 요약):
- `MagentaSentinel.cs:396 ScreenScan` → `RenderPipeline.SubmitRenderRequest` (풀 URP 렌더)
- → URP `RenderCameraStack` → 스키박스 큐브맵 VB 생성(`SkyboxGenerator::GetCubemapSkyboxVB` → `GfxDevice::CreateBuffer`)
- → **D3D12 버퍼 생성 실패**(`GfxDeviceD3D12::ReportResourceCreationError` → `CheckDeviceStatus` → 네이티브 크래시)

핵심 성질: `RaiseException` 경유의 **네이티브 크래시**라 ScreenScan 내부의 관리형 try/catch(398행)로 잡히지 않는다 — 사전 차단(렌더 요청 미발행)만이 방어법이다. 사용자 Play 세션(비배치)에서는 수개월 무사(센티널 활동 이력 정상) — 배치 QA 환경에서만 발생하는 결함이다.

## 범위 (단일 파일)

- `Assets/Scripts/Systems/MagentaSentinel.cs` — 이 파일만 편집. 다른 파일·D 드라이브(/mnt/d) 편집 금지.
- ScreenScan 외 메서드(Sweep/Update/Bootstrap/UrgentScan/BeigeCaptureTick/RegisterFxSource 등) **무변경**.
- 기존 비배치 동작(사용자 Play 세션의 센티널 계약) **무변경**.
- 주석 함정: 금지 문자열을 주석에 쓰지 말 것(문자열 계약테스트 자기 오염). "구 X 제거" 류 표현 금지.

## 변경 요구

1. `ScreenScan()`(363행) **메서드 본문 첫 문**으로 배치모드 가드 추가 — `if (_screenScanDisabled) return;`보다 앞에 배치:

```csharp
// [620차] 배치모드 화면 스캔 가드 — ScreenScan의 SubmitRenderRequest는 URP 전 파이프라인 렌더를
// 유발하고, 배치 QA 환경에서 스키박스 큐브맵 VB 생성 시 D3D12 버퍼 생성 실패
// (GfxDeviceD3D12 ReportResourceCreationError → CheckDeviceStatus → 네이티브 크래시)로 에디터가
// 강제 종료된다(12-24 v5 MainScene 프로브 probeCmain_unity.log 실측). 네이티브 크래시라 관리형
// try/catch로 불가 — 사전 차단만 가능. 배치 QA 환경에서는 화면 스캔을 스킵하고, 사용자 Play
// 세션(비배치)은 기존 계약 유지. 커버 경로: Sweep과 UrgentScan 두 호출처 모두.
if (Application.isBatchMode)
{
    if (!_batchScanSkippedLogged)
    {
        _batchScanSkippedLogged = true;
        Debug.Log("[620차] 배치모드 — 화면 픽셀 스캔 스킵(SubmitRenderRequest 기기 크래시 방지)");
    }
    return;
}
```

2. static 필드 추가(83~84행 `_renderRequestBroken`/`_blankRtLogged` 근처):

```csharp
private static bool _batchScanSkippedLogged;   // [620차] 배치모드 스킵 1회 로그 플래그
```

3. 주석·로그 문구는 위 원문을 그대로 사용(마커 `[620차]`).

## 검증 (구현 서브 컴파일 확인 실행)

1. 편집 전 잔재 락 정리: `tasklist.exe | grep Unity.exe`로 프로세스 부재 확인(부재 확인됨 — 0건) 후 `rm -f /mnt/c/Unity/code/Temp/UnityLockfile`.
2. `bash /mnt/c/Unity/code/compile_test.sh` 실행(내부: `Unity.exe -batchmode -projectPath C:\Unity\code -executeMethod TestCompile.CompileTest -quit`) — terminal timeout 300 사용.
3. 성공 기준: 스크립트 종료코드 0 + `grep -c "error CS" /mnt/c/Unity/code/compile.log` 결과 **0**.
4. 컴파일 실패 시 1회 자기 수리 후 재실행. 2회 연속 실패 시 편집을 되돌리지 말고 diff와 에러를 그대로 보고.

## 제출물 (최종 보고에 포함)

- 최종 diff (변경 전/후 대비)
- compile.log의 `error CS` 카운트와 compile_test.sh 종료코드
- 편집 후 ScreenScan 메서드 첫 12행 인용
