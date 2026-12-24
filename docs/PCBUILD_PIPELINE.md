# PC방 빌드 파이프라인 — 신규 데스크톱 운용 매뉴얼

> 작성: 2026-12-18 (617차 환경) · 집 데스크톱(WSL)에서 유지
> 목적: PC방(재부팅 시 전량 리셋되는 휘발성 Windows PC)에서 코드 수정 → **집에서 자동 빌드 → Drive 경유 수신 → 실행 확인** 사이클을 가능하게 하는 파이프라인.

---

## 1. 왜 이 파이프라인인가 (배경 — 새 데스크톱 에이전트도 이해할 것)

- PC방은 매 세션 재설치 전제 + 재부팅 시 전량 리셋. Unity 에디터 설치(~6GB)+라이선스+**Library 재구축 1~2시간**이 매 세션 반복되어 Play 게이트 자가검증이 비효율적.
- 라이브러리 캐시를 받아도 개인 client 기준 ~2시간 — 재구축 시간과 동일. 시간 절약 없음.
- 결론: **에디터 Play 확인은 집 몫, PC방에서는 "빌드 실행 확인"**.
  Unity 빌드(PC build)는 엔진 런타임이 포함된 독립 실행 파일이라 **Unity 설치·라이선스·Library 없이 exe 더블클릭만으로 실행**된다.
- 코드는 git commit+push로 GitHub에 보존되므로 PC방 리셋과 무관. 빌드 산출물은 Drive에 최신 1세대만 유지.

## 2. 사이클 전체 그림

```
[PC방] 코드 수정 → git push (초~분, 텍스트)
        ↓
[집] 감시 cron(30분 간격)이 원격 새 커밋 감지
     → git pull --ff-only → Unity 배치 빌드 (batchmode, 에디터 창 없음)
     → rclone sync gdrive:PoisonBackup/Build (증분 — 변경 파일만 전송)
     → 로컬 빌드 폴더 삭제 (C: 상시 점유 0)
     → 텔레그램 보고 (✅ 완료 / ❌ 실패 + 원인)
        ↓
[PC방] rclone copy gdrive:PoisonBackup/Build/ <로컬> → Poison.exe 실행
     → 유저가 조작·영상 촬영 → 영상+player.log로 에이전트 판정
```

- 첫 수신만 빌드 풀사이즈(수 GB), 이후 수정분은 **증분 수십~수백 MB** (Unity 빌드는 파일 구조가 고정적 — globalgamemanagers, Data/level0 등).
- 빌드 1회 소요: 집에서 pull→빌드→업로드 통상 10~30분.

## 3. 집 데스크톱 구성물 (이 파일이 설명하는 것)

| 구성물 | 위치 | 역할 |
|---|---|---|
| 감시자 | `~/.hermes/scripts/poison_build_watch.sh` | cron 30분 틱. 원격 새 커밋 감지 → 워커 detached 기동. 변화 없으면 침묵 |
| 워커 | `~/.hermes/scripts/poison_build_worker.sh` | pull → 빌드 → Drive sync → 로컬 삭제 → 텔레그램 보고 |
| 빌드 메서드 | `Assets/Editor/BuildPCPipeline.cs` | `BuildPCPipeline.BuildWindows` — 씬 4종(MainScene/IndoorScene/TopDownScene/WorldMap), 출력 `Builds/Windows/Poison.exe` |
| cron 잡 | hermes cron "poison-pcroom-build-watch" | no_agent watchdog — 위 감시자 스크립트 실행 |
| 락 | `/tmp/poison_build.lock` | 중복 빌드 방지. 워커 종료 시 자동 해제 |

- 원본 참조: `TempDisabledEditor/Editor/BuildTools.cs` (Assets 밖 미컴파일) — 씬 목록 동일.
- 씬 목록 수정 시 `BuildPCPipeline.cs`의 `scenes` 배열만 고침. 부트 씬 = 목록 첫 항목(MainScene).

## 4. PC방 조작 (에이전트 몫)

### 수신 (빌드 완료 텔레그램 보고를 받은 뒤)
```powershell
rclone copy gdrive:PoisonBackup/Build/ C:\Users\Administrator\PoisonBuild
```
- 첫 수신은 rclone 설치+OAuth 필요 → 아래 §6.
- 실행: `C:\Users\Administrator\PoisonBuild\Poison.exe` 더블클릭.
- player.log 위치: `%USERPROFILE%\AppData\LocalLow\<회사>\<게임>\Player.log` — 에이전트가 로그 판독 가능.

### 코드 수정 후 (세션 종료 전 필수)
```powershell
cd <프로젝트 루트> && git add -A && git commit -m "N차 — 요약" && git push origin master
```
push하면 집 감시 cron이 30분 내 빌드 시작 → 보고 오면 수신.

## 5. 집 쪽 전제·함정 (감시자·워커 유지보수 시)

1. **Unity 에디터가 열려 있으면 빌드 중단 보고** — 배치모드는 같은 프로젝트 2중 인스턴스 불가. 에디터 닫으면 다음 틱 재시도.
2. **로컬 미커밋 WIP는 빌드에 그대로 섞임** — 워커가 보고에 파일 목록을 명시(WIPNOTE). 오해 금지.
3. **git pull 실패 시 자동 수리 금지** — 보고 후 수동 확인 (로컬 WIP 충돌 의심).
4. **로컬 빌드 폴더는 업로드 확인 후 삭제** — Drive sync 실패 시 빌드 폴더 보존(재업로드 무비용).
5. **Drive는 sync(미러) 방식** — 구버전 빌드 잔존 없음. 용량 누적 안 됨.
6. **rclone 토큰 만료 시** — 업로드 실패 보고가 오면 `rclone config reconnect gdrive:` 재인증 (브라우저 승인 필요).
7. 감시자·워커 로그: `/tmp/poison_build_worker.log`, `Builds/build_log.txt`, `/tmp/poison_build_upload.log`.

## 6. rclone 개인 client (집 공통 — PC방 포함)

- 공용 client는 ~100KB/s 쓰로틀 → **개인 client_id 사용 (~5MiB/s, 약 50배)**. 213차 발급분은 기기 무관 재사용 가능.
- 재발급 열람: console.cloud.google.com → API 및 서비스 → 사용자 인증 정보 → OAuth 2.0 클라이언트 ID(데스크톱 앱).
- **보안 계약: client_secret·토큰은 rclone.conf에만 기록, 채팅/메모리 재출력·저장 금지.**
- 원격 승인 화면 "앱이 확인되지 않습니다" = 정상 → 고급 → (안전하지 않음) 이동 → 허용.

## 7. 역할 분담 요약

- **PC방**: 코드 수정·push·빌드 수신·exe 실행·영상+log 수집. Unity 에디터 작업은 세션 시간상 부적합(재구축 1~2h+리셋).
- **집**: Play 게이트 자가검증(EditMode 테스트·로그 assert)·빌드 자동 생산·Drive 관리.
- **PC방 세션 종료 전**: 결과물(코드 push·산출물) Drive 업로드 필수 — 리셋 소실 방지.
