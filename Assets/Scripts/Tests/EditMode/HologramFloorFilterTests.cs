using NUnit.Framework;

namespace ProjectName.Tests
{
    /// <summary>
    /// [후속 수리] 실내 홀로그램 3점 수리 소스 계약 — EditMode 안전(소스 문자열 매칭 위주,
    /// ConstructionHologramTests 동일 패턴: QA 서브에이전트 실행 판정).
    /// ①홀로그램 지면 레이캐스트가 실내 바닥명을 지면류로 인정(커서 추적 복구)
    /// ②설계도 카드 클릭 = 선택 갱신 후 즉시 배치 진입('건설하기'와 동일 경로 재사용)
    /// ③고스트 초기 스폰 = 카메라 전방 선배치(원점 고정 체감 완화).
    /// </summary>
    public sealed class HologramFloorFilterTests
    {
        private const string HologramPath = "Assets/Scripts/Systems/ConstructionHologram.cs";
        private const string WindowPath = "Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs";

        private static string Read(string path) => System.IO.File.ReadAllText(path);

        [Test]
        public void Hologram_Source_FloorFilterAndInitialSpawnPin()
        {
            string src = Read(HologramPath);

            // ① 지면류 이름 필터 — 실내 바닥명 포함 확장(3중 OR 체인 마지막 항).
            Assert.That(src, Does.Contain("&& n.IndexOf(\"Floor\", System.StringComparison.OrdinalIgnoreCase) < 0"),
                "홀로그램 지면류 필터 — 실내 바닥명(IndoorBuilder CreateQuad 부여명) 포함.");
            // Y 접지 — 메시 지면 경로(히트 지표면 + 1f)가 바닥 히트에 재용됨(절차 지형 분기 불변 확인).
            Assert.That(src, Does.Contain("groundHit.point.y + 1f"),
                "홀로그램 Y 접지 — 메시 지면 정확 접지 경로 유지.");
            // ③ 고스트 초기 스폰 — 카메라 전방 상수 선배치(무카메라 폴백 = 원점 유지).
            Assert.That(src, Does.Contain("GhostInitialSpawnForwardDistance = 3f"),
                "홀로그램 초기 스폰 — 카메라 전방 3m 상수.");
            Assert.That(src, Does.Contain("camT.position + camT.forward * GhostInitialSpawnForwardDistance"),
                "홀로그램 초기 스폰 — 전방 거리 적용 위치식.");
            Assert.That(src, Does.Contain("if (_ghostRoot != null && Camera.main != null)"),
                "홀로그램 초기 스폰 — 무카메라 폴백 가드(원점 유지).");
        }

        [Test]
        public void Window_Source_CardClick_ImmediatePlacementPin()
        {
            string src = Read(WindowPath);

            // OnItemClicked 블록 추출 — 다음 핸들러(OnBuildButtonClicked) 경계까지.
            int itemStart = src.IndexOf("private void OnItemClicked", System.StringComparison.Ordinal);
            int buildStart = src.IndexOf("private void OnBuildButtonClicked", System.StringComparison.Ordinal);
            Assert.That(itemStart, Is.GreaterThan(0), "카드 클릭 핸들러 존재.");
            Assert.That(buildStart, Is.GreaterThan(itemStart), "블록 경계 — 다음 핸들러가 후속 정의.");

            string block = src.Substring(itemStart, buildStart - itemStart);

            // ② 카드 클릭 = 즉시 배치 진입 — 선택 세팅 → 하이라이트 갱신 → 기존 배치 경로 재사용 순서.
            int select = block.IndexOf("_selectedBlueprintId = blueprintId;", System.StringComparison.Ordinal);
            int refresh = block.IndexOf("Refresh();", System.StringComparison.Ordinal);
            int place = block.IndexOf("OnPlaceBlueprint(_selectedBlueprintId);", System.StringComparison.Ordinal);
            Assert.That(select, Is.GreaterThan(0), "카드 클릭 — 선택 설계도 세팅(기존 계약).");
            Assert.That(refresh, Is.GreaterThan(select), "카드 클릭 — 선택 하이라이트 갱신이 세팅 뒤 순서.");
            Assert.That(place, Is.GreaterThan(refresh), "카드 클릭 — 즉시 배치 진입(OnPlaceBlueprint 재사용)이 갱신 뒤 순서.");

            // 기존 '건설하기'/Enter 경로가 여전히 동일 진입을 공유하는지(중복 정의 없음 — 재사용 확인).
            Assert.That(src, Does.Contain("ConstructionHologram.BeginPlacement(blueprintId);"),
                "배치 실행 — 홀로그램 모드 전환 호출 유지(기존 경로 무손상).");
        }
    }
}
