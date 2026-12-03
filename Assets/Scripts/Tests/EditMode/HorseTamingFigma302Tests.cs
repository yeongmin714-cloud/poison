using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [Phase 5 Figma 302:2] HorseTamingUTK 전면 교체 계약 핀 — 소스 문자열 핀(HorseMountSeatSnapRecoverTests 관행).
    /// 단일 소스: Figma 프레임 302:2 "말 길들이기 · 타이밍 챌린지"(800×530) — REST 실측값 전량 핀.
    ///  ① 계약 무손상 — 클래스명/자가부트/OnTamingRequested 구독/Begin 정적 진입/ESC 중단
    ///  ② 게임 규칙 Figma 기준 — 신뢰 0→100(성공×20) / 목표 성공 5회 / 실패 허용 3회 / 경계심 3단 / SPACE 키+클릭 이원 입력
    ///  ③ Figma 실측 기하 핀 — 트랙 704×16 / 성공구간 156×16 / 마커 6×32 / 트러스트 바 712×8 / 창 800×530
    ///  ④ Figma 실측 색 핀 — #11151B/#192129/#0B1119/#58A6FF/#F0F6FC/#D8EAFE/#56E39F 등 임의색 금지
    ///  ⑤ 결정론 스윕 승계 — Random 금지 + 라운드 결정론 구간 변주
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class HorseTamingFigma302Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/HorseTamingUTK.cs";
        private const string MountSrcPath = "Assets/Scripts/Systems/HorseMountSystem.cs";

        static string Src(string p) => System.IO.File.ReadAllText(p);

        // ── ① 계약 무손상 ──
        [Test]
        public void C1_Class_Boot_Contract_Preserved()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("public class HorseTamingUTK : UTKWindowBase"),
                "[302:2 계약] 클래스명/베이스 유지 — UTKWindowBase 파생.");
            Assert.That(src, Does.Contain("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]"),
                "[302:2 계약] 자가부트 — AfterSceneLoad(FishingUTK 선례 승계).");
            Assert.That(src, Does.Contain("HorseMountSystem.OnTamingRequested += Begin;"),
                "[302:2 계약] 시스템 연결 지점 — OnTamingRequested 구독 유지(어셈블리 순환 방지 경로).");
            Assert.That(src, Does.Contain("public static void Begin(string breed, System.Action<bool> onComplete)"),
                "[302:2 계약] 정적 진입 시그니처 유지 — HorseMountSystem.Invoke(breed, callback)와 정합.");
            Assert.That(src, Does.Contain("cb?.Invoke(success);"),
                "[302:2 계약] 결과 콜백 반환 유지 — 창 숨김 후 직접 반환.");
            Assert.That(src, Does.Contain("public override void Show()"),
                "[302:2 계약] Show 오버라이드(UIRoot 부착) 유지.");
            // HorseMountSystem 무수정 — 연결 지점 시그니처 그대로(읽기 전용 핀)
            string mount = Src(MountSrcPath);
            Assert.That(mount, Does.Contain("public static event System.Action<string, System.Action<bool>> OnTamingRequested;"),
                "[302:2 계약] HorseMountSystem 이벤트 시그니처 무수정(수정 금지 계약).");
        }

        // ── ② 게임 규칙 Figma 기준 ──
        [Test]
        public void C2_GameRules_Figma_Based()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("const int GoalSuccesses = 5;"),
                "[302:2 규칙] 목표 성공 5회 — \"성공 3회 / 목표 5회\" 실측.");
            Assert.That(src, Does.Contain("const int MaxFailures = 3;"),
                "[302:2 규칙] 실패 허용 총 3회 — \"실패 허용 2 / 3\" 실측.");
            Assert.That(src, Does.Contain("const int TrustPerSuccess = 20;"),
                "[302:2 규칙] 신뢰 0→100 — 성공당 +20(Figma 3회=60/100 실측 정합).");
            Assert.That(src, Does.Contain("\"●  경계심 낮음\""),
                "[302:2 규칙] 경계심 3단 — 낮음(Figma 원문).");
            Assert.That(src, Does.Contain("\"●  경계심 보통\""),
                "[302:2 규칙] 경계심 3단 — 보통(Figma 묘사는 낮음만 → 3단 확장, 팔레트 재용 기록).");
            Assert.That(src, Does.Contain("\"●  경계심 높음\""),
                "[302:2 규칙] 경계심 3단 — 높음.");
            Assert.That(src, Does.Contain("if (Input.GetKeyDown(KeyCode.Escape)) { Finish(false, \"도중 포기\"); return; }"),
                "[302:2 규칙] ESC 중단 — \"ESC 길들이기 중단\" 실측(기존 중단 계약 승계).");
            Assert.That(src, Does.Contain("if (Input.GetKeyDown(KeyCode.Space) || _spaceQueued)"),
                "[302:2 규칙] SPACE 이원 입력 — 키 입력(Space) + 버튼 클릭 동일 판정 경로.");
            Assert.That(src, Does.Contain("void QueueSpace()"),
                "[302:2 규칙] SPACE 버튼 클릭 진입점 — 큐잉으로 이중 판정 방지.");
        }

        // ── ③ Figma 실측 기하 핀 ──
        [Test]
        public void C3_Figma_Geometry_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("new Vector2(800f, 530f)"),
                "[302:2 기하] 프레임 800×530 실측.");
            Assert.That(src, Does.Contain("const float TrackW = 704f, TrackH = 16f;"),
                "[302:2 기하] 트랙 704×16 — \"Long timing track\" 실측.");
            Assert.That(src, Does.Contain("const float ZoneW = 156f, ZoneH = 16f;"),
                "[302:2 기하] 성공구간 156×16 — \"Success window\" 실측.");
            Assert.That(src, Does.Contain("const float MarkerW = 6f, MarkerH = 32f;"),
                "[302:2 기하] 마커 6×32 — \"Moving timing marker\" 실측.");
            Assert.That(src, Does.Contain("const float TrustTrackW = 712f, TrustTrackH = 8f;"),
                "[302:2 기하] 트러스트 바 712×8 — \"Trust track\" 실측.");
            Assert.That(src, Does.Contain("const float ZoneHalfBase = 0.1108f;"),
                "[302:2 기하] 성공구간 반폱 = 156/704/2 실측 도출(결정론 구간 변주 기준).");
            Assert.That(src, Does.Contain("TrustTrackW * _trust / 100f"),
                "[302:2 기하] 신뢰 fill 폭 = 712 × 신뢰% — Figma 60%→427px 실측 정합.");
        }

        // ── ④ Figma 실측 색 핀(임의색 금지) ──
        [Test]
        public void C4_Figma_Color_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "[302:2 색][계약 진화 G3] 프레임 fill 핀 갱신 — #11151B 불투명 → 글래스 GlassPanelFill #161B22@0.702(V8 단일값). Figma 302:2 글래스 전환+재실측(Figma 측 #161B22@0.702 확정)에 따른 같은 차 계약 진화 — 구 핀은 삭제 아닌 글래스 진실치로 대체.");
            Assert.That(src, Does.Contain("Hex(0x192129)"), "[302:2 색] 카드 fill #192129 실측.");
            Assert.That(src, Does.Contain("Hex(0x0B1119)"), "[302:2 색] 트랙 fill #0B1119 실측.");
            Assert.That(src, Does.Contain("Hex(0x58A6FF)"), "[302:2 색] 성공구간/신뢰 fill #58A6FF 실측.");
            Assert.That(src, Does.Contain("Hex(0xF0F6FC)"), "[302:2 색] 마커/주텍스트 #F0F6FC 실측.");
            Assert.That(src, Does.Contain("Hex(0xD8EAFE)"), "[302:2 색] SPACE 키 fill #D8EAFE 실측.");
            Assert.That(src, Does.Contain("Hex(0x172A40)"), "[302:2 색] SPACE 키 텍스트 #172A40 실측.");
            Assert.That(src, Does.Contain("Hex(0x56E39F)"), "[302:2 색] 경계심 낮음/연속성공 #56E39F 실측.");
            Assert.That(src, Does.Contain("Hex(0x9AA7B5)"), "[302:2 색] 보조 텍스트 #9AA7B5 실측.");
            Assert.That(src, Does.Contain("Hex(0x30363D)"), "[302:2 색] 스트로크/divider #30363D 실측.");
            Assert.That(src, Does.Contain("Hex(0x303C49)"), "[302:2 색] 트랙 스트로크 #303C49 실측.");
            Assert.That(src, Does.Contain("Hex(0xA5D0FF)"), "[302:2 색] SPACE 키 스트로크 #A5D0FF 실측.");
            Assert.That(src, Does.Contain("Hex(0x0C131C)"), "[302:2 색] 트러스트 트랙 #0C131C 실측.");
            Assert.That(src, Does.Contain("Hex(0x242D37)"), "[302:2 색] 닫기 버튼 #242D37 실측.");
        }

        // ── ⑤ 결정론 스윕 승계 ──
        [Test]
        public void C5_Deterministic_Sweep_Succeeded()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("const float MarkerSpeed = 1.35f;"),
                "[302:2 스윕] 마커 스윕 속도 — 기존 결정론 값 승계.");
            Assert.That(src, Does.Contain("_markerT += _markerDir * MarkerSpeed * Time.deltaTime;"),
                "[302:2 스윕] 왕복 스윕 적분 — 기존 구현 승계.");
            Assert.That(src, Does.Not.Contain("UnityEngine.Random"),
                "[302:2 스윕] Random 사용 금지 — VFX 계약 승계(결정론). 주석 언급은 예외.");
            Assert.That(src, Does.Not.Contain("Random.Range"),
                "[302:2 스윕] Random.Range 호출 0건 — 결정론 스윕 계약.");
            Assert.That(src, Does.Contain("_zoneCenter = _round % 2 == 0 ? 0.35f : 0.62f;"),
                "[302:2 스윕] 라운드 결정론 구간 변주 — 기존 패턴 승계.");
        }

        // ── ⑥ Figma 패널 구조/타이포 핀 ──
        [Test]
        public void C6_Figma_Structure_Typography_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("SetChrome(UTKWindowChrome.Frameless);"),
                "[302:2 구조] 프레임리스 크롬 — Figma 프레임 자체 헤더/닫기 보유(WeeklyTaxWindowUTK 선례).");
            Assert.That(src, Does.Contain("DisableWindowShadow();"),
                "[302:2 구조] 그림자 off — Figma 프레임 drop shadow 없음(112차 F-A 계약).");
            Assert.That(src, Does.Contain("new Button(() => Finish(false, \"도중 포기\"))"),
                "[302:2 구조] 닫기 버튼 = 중단 경로(Figma Close button 실측).");
            Assert.That(src, Does.Contain("GetGeistMonoFont()"),
                "[302:2 타이포] Geist Mono 패밀리 계약 — mono 라벨(HORSE TAMING/SPACE/신뢰 수치) 적용.");
            Assert.That(src, Does.Contain("\"타이밍을 맞춰 교감하세요\""),
                "[302:2 타이포] 타이밍 카드 제목 원문 실측.");
            Assert.That(src, Does.Contain("\"움직이는 막대가 파란 구간에 들어오면 스페이스바를 누르세요.\""),
                "[302:2 타이포] 지문 원문 실측.");
            Assert.That(src, Does.Contain("\"길들이기 진행도\""),
                "[302:2 타이포] 진행도 카드 제목 원문 실측.");
            Assert.That(src, Does.Contain("\"ESC  길들이기 중단\""),
                "[302:2 타이포] ESC 힌트 원문 실측.");
        }
    }
}
