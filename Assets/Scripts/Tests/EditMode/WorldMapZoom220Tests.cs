using NUnit.Framework;
using UnityEngine;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [220차] 월드맵 휠 줌 계약 — WorldMapWindowUTK의 순수 정적 헬퍼(ClampMapZoom/ComputeZoomTranslate)와
    /// WheelEvent 배선·개방 리셋·상수 정의를 소스 리터럴로 고정.
    /// 렌더 규약: rendered(p) = canvasCenter + (p − canvasCenter)·zoom + translate
    /// (UITK transform 합성과 동일 — scale은 transformOrigin=캔버스 중심 기준, translate는 부모 좌표계 오프셋이라 자기 scale 미곱).
    /// 커서 앵커: 휠 줌 시 커서 아래 지도 지점 고정 — t2 = t1 + cursorOffsetFromCenter·(oldZoom − newZoom).
    /// </summary>
    public class WorldMapZoom220Tests
    {
        private const string SrcRelPath = "Assets/Scripts/UI/Toolkit/WorldMapWindowUTK.cs";

        private static string Read(string rel) =>
            System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "..", rel));

        private static int Count(string src, string needle) =>
            src.Split(new[] { needle }, System.StringSplitOptions.None).Length - 1;

        // ── ClampMapZoom 경계: 하한 클램프·원값 유지·상한 클램프 ──

        [Test]
        public void ClampMapZoom_Bounds_220()
        {
            Assert.That(WorldMapWindowUTK.ClampMapZoom(0.5f), Is.EqualTo(1.0f).Within(1e-5f),
                "[220차] 하한 — 1.0 미만 축소 금지(기본 렌더 = 하한, Figma 1920 패리티 보호).");
            Assert.That(WorldMapWindowUTK.ClampMapZoom(1.0f), Is.EqualTo(1.0f).Within(1e-5f),
                "[220차] 하한 경계 — 1.0은 그대로(클램프 멱등).");
            Assert.That(WorldMapWindowUTK.ClampMapZoom(5.0f), Is.EqualTo(3.0f).Within(1e-5f),
                "[220차] 상한 — 3.0 초과 확대 금지.");
            Assert.That(WorldMapWindowUTK.ClampMapZoom(2.0f), Is.EqualTo(2.0f).Within(1e-5f),
                "[220차] 범위 내 — 원값 유지.");
        }

        // ── 앵커 항등성(1→2, t=0): 커서 아래 콘텐츠 좌표 불변 ──
        // 규약식 직접 검증: 줌 전 커서 아래 콘텐츠 지점 q = cursorOffset/oldZoom(중심 기준 오프셋),
        // 줌 후 t2 = ComputeZoomTranslate(...)로 rendered2(q) = q·newZoom + t2 가 cursorOffset과 동일해야 한다.

        [Test]
        public void AnchorZoom_1To2_KeepsCursorContentPoint_220()
        {
            var cursorOffset = new Vector2(137.5f, -42.25f);   // 임의 커서 오프셋(캔버스 중심 기준 design px)
            var t1 = Vector2.zero;
            float oldZoom = 1f, newZoom = 2f;
            var t2 = WorldMapWindowUTK.ComputeZoomTranslate(oldZoom, newZoom, cursorOffset, t1);

            // 줌 전 커서 아래 콘텐츠 지점(중심 기준 오프셋): q = (cursorOffset − t1)/oldZoom = (137.5, −42.25)
            var q = (cursorOffset - t1) / oldZoom;
            // 줌 후 같은 지점의 렌더 오프셋: q·newZoom + t2 — 커서 위치(cursorOffset)와 동일해야 함(앵커 고정).
            var rendered2 = q * newZoom + t2;
            Assert.That(rendered2.x, Is.EqualTo(cursorOffset.x).Within(1e-4f),
                "[220차] 앵커 X — 커서 아래 지도 지점 고정(규약식 t2 = t1 + c·(z1 − z2)).");
            Assert.That(rendered2.y, Is.EqualTo(cursorOffset.y).Within(1e-4f),
                "[220차] 앵커 Y — 커서 아래 지도 지점 고정(규약식 t2 = t1 + c·(z1 − z2)).");
        }

        // ── 앵커 항등성(일반: 비동일 줌·비영 팬): 임의 oldZoom/newZoom·t1·c에서 같은 불변식 ──

        [Test]
        public void AnchorZoom_GeneralZ1Z2_KeepsCursorContentPoint_220()
        {
            var cases = new[]
            {
                (oldZoom: 1.5f, newZoom: 2.25f, c: new Vector2(310f, -190f), t1: new Vector2(-85.5f, 63.25f)),
                (oldZoom: 3.0f, newZoom: 1.0f, c: new Vector2(-720f, 405f), t1: new Vector2(122f, -88f)),
                (oldZoom: 2.0f, newZoom: 2.4f, c: new Vector2(0f, 0f),      t1: new Vector2(47f, 19f)),
            };
            foreach (var cs in cases)
            {
                var p = (cs.c - cs.t1) / cs.oldZoom;               // 커서 c 아래 콘텐츠 지점 — 헬퍼 계약 인자(레터: 콘텐츠 지점)
                var t2 = WorldMapWindowUTK.ComputeZoomTranslate(cs.oldZoom, cs.newZoom, p, cs.t1);
                var rendered2 = p * cs.newZoom + t2;               // 줌 후 렌더 오프셋 — 콘텐츠 지점 p가 커서 c에 머무름
                Assert.That(rendered2.x, Is.EqualTo(cs.c.x).Within(1e-2f),
                    $"[220차] 앵커 X 일반항 — z {cs.oldZoom}→{cs.newZoom} 팬 {cs.t1}에서도 커서 지점 불변.");
                Assert.That(rendered2.y, Is.EqualTo(cs.c.y).Within(1e-2f),
                    $"[220차] 앵커 Y 일반항 — z {cs.oldZoom}→{cs.newZoom} 팬 {cs.t1}에서도 커서 지점 불변.");
            }
        }

        // ── 동일 줌: translate 불변(스텝 0 — 스타일 갱신 멱등의 수학적 근거) ──

        [Test]
        public void SameZoom_TranslateUnchanged_220()
        {
            var t1 = new Vector2(83.5f, -61.25f);
            var c = new Vector2(-234.75f, 190.5f);   // 임의 커서 오프셋 — 동일 줌이면 앵커 항이 0
            var t2 = WorldMapWindowUTK.ComputeZoomTranslate(2.0f, 2.0f, c, t1);
            Assert.That(t2, Is.EqualTo(t1).Within(1e-5f),
                "[220차] 동일 줌 — oldZoom == newZoom이면 translate 불변(앵커 항 소멸).");
        }

        // ── 소스핀 — 배선·리셋·상수 정의(216차 substring 충돌 교훈: 핀 문자열 전부 원문 일치로 검증) ──

        [Test]
        public void SourcePins_WheelZoomWiring_220()
        {
            string src = Read(SrcRelPath);
            // WheelEvent 콜백 등록 — 휠 위=확대/아래=축소 배선 원문.
            Assert.That(src, Does.Contain("_mapCanvas.RegisterCallback<WheelEvent>(OnMapWheel);"),
                "[220차] 휠 이벤트 콜백 등록 원문 핀.");
            // ClampMapZoom 배선 — 휠 경로 + 폴백 경로 2곳.
            Assert.That(src, Does.Contain("public static float ClampMapZoom(float zoom)"),
                "[220차] 줌 클램프 순수 정적 헬퍼 정의 핀.");
            Assert.That(src, Does.Contain("ClampMapZoom(oldZoom * Mathf.Pow(ZoomStepPerNotch, dir))"),
                "[220차] 휠 경로 클램프 배선 핀.");
            Assert.That(src, Does.Contain("ClampMapZoom(_mapZoom * Mathf.Pow(ZoomStepPerNotch, dir))"),
                "[220차] 폴백 경로 클램프 배선 핀.");
            // ComputeZoomTranslate 배선 — 앵커 translate 산출 단일 소스.
            Assert.That(src, Does.Contain("public static Vector2 ComputeZoomTranslate(float oldZoom, float newZoom, Vector2 cursorOffsetFromCenter, Vector2 oldTranslate)"),
                "[220차] 커서 앵커 translate 순수 정적 헬퍼 정의 핀.");
            Assert.That(src, Does.Contain("ComputeZoomTranslate(oldZoom, newZoom, cursorDesignOffset ?? Vector2.zero, _mapTranslate)"),
                "[220차] ApplyMapZoom 앵커 배선 핀.");
            // 캔버스 적용 — scale/translate 스타일 원문.
            Assert.That(Count(src, "_mapCanvas.style.scale = new Scale("), Is.EqualTo(2),
                "[220차] 캔버스 스케일 적용 2곳(ResetMapZoom 항등 리셋 + ApplyMapZoom 줌).");
            Assert.That(Count(src, "_mapCanvas.style.translate = new Translate("), Is.EqualTo(2),
                "[220차] 캔버스 트랜스레이트 적용 2곳(ResetMapZoom 항등 리셋 + ApplyMapZoom 앵커).");
            // Show(개방) 리셋 — 기본 1.0 복원(기본 렌더 = 기존 렌더, Figma 1920 패리티 보호).
            Assert.That(src, Does.Contain("ResetMapZoom();"),
                "[220차] 개방 시 리셋 호출 핀(OnWindowOpen 배선).");
            Assert.That(src, Does.Contain("private void ResetMapZoom()"),
                "[220차] 리셋 메서드 정의 핀.");
            Assert.That(src, Does.Contain("_mapZoom = 1f;"),
                "[220차] 리셋 기본 줌 1.0 핀 — 개방 기본 렌더가 기존 렌더와 동일.");
            // 상수 정의 — 트림 후보 명시(즉시 적용, 스무딩 없음).
            Assert.That(src, Does.Contain("private const float MinZoom = 1.0f;"),
                "[220차] 줌 하한 상수 정의 핀.");
            Assert.That(src, Does.Contain("private const float MaxZoom = 3.0f;"),
                "[220차] 줌 상한 상수 정의 핀.");
            Assert.That(src, Does.Contain("private const float ZoomStepPerNotch = 1.15f;"),
                "[220차] 노치 1회 배율 상수 정의 핀.");
            // 폴백 더블 스텝 방지 플래그 — WheelEvent 수신 1회부터 폴링 폴백 비활성.
            Assert.That(src, Does.Contain("if (!IsOpen || _wheelEventSeen) return;"),
                "[220차] 폴백 게이트 — WheelEvent 수신 1회부터 폴링 폴백 영구 비활성.");
            // 배경 아트 동기 스케일 — 지도 그림+마커 동시 확대(핀만 커지는 불일치 방지).
            Assert.That(Count(src, "_bgArtHost.style.scale = new Scale("), Is.EqualTo(2),
                "[220차] 배경 아트 호스트 스케일 동기 2곳(리셋+줌) 핀.");
            Assert.That(Count(src, "_bgArtHost.style.translate = new Translate("), Is.EqualTo(2),
                "[220차] 배경 아트 호스트 트랜스레이트 동기 2곳 핀.");
            Assert.That(src, Does.Contain("_bgArtHost.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f))"),
                "[220차] 배경 아트 원점 = 캔버스 중심 동일화 핀.");
        }
    }
}
