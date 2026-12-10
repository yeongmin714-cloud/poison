using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [271차 Phase A] 이벤트 발생 영상 패널 EventVideoPanelUTK — Figma 246:141 전수 진실치 회귀.
    /// 원장: docs/271_EVENT_FIGMA_SPEC.md §1(판독 2026-12-08, 312×396 r14.4).
    /// 창 토큰은 소스계약 핀(File.ReadAllText — PoisonSelectWindow270Tests 선례)으로 고정하고,
    /// 행동 검증은 EditMode 안전 영역인 순수 시간 포맷 정적 함수(FormatTime/ElapsedRatio)에 집중한다
    /// (UI Toolkit 개방은 런타임 UIRoot 의존 — 개방하지 않는다).
    /// </summary>
    public class EventVideoPanel271Tests
    {
        private const string PanelSource = "Assets/Scripts/UI/Toolkit/EventVideoPanelUTK.cs";

        // ── (a) 소스계약 핀 — 246:141 창 토큰(312×396 / r14.4 / #13181F / #2F363C@0.50) ──
        [Test]
        public void Window246Tokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(PanelSource);
            Assert.That(src, Does.Contain("WinW = 312f"), "창 폭 312(246:141)");
            Assert.That(src, Does.Contain("WinH = 396f"), "창 높이 396(246:141)");
            Assert.That(src, Does.Contain("WinRadius = 14.4f"), "창 r14.4(246:141)");
            Assert.That(src, Does.Contain("0x13, 0x18, 0x1F"), "창 fill #13181F@1.00(246:141)");
            Assert.That(src, Does.Contain("0x2F, 0x36, 0x3C"), "창 stroke #2F363C(246:141)");
            Assert.That(src, Does.Contain("0x80"), "창 stroke 알파 0.50(=0x80/255)");
        }

        // ── (b) 소스계약 핀 — 플레이어/장면 토큰(280×256 r7.2 / 장면 280×214 / #0B0E14) ──
        [Test]
        public void PlayerSceneTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(PanelSource);
            Assert.That(src, Does.Contain("PlayerW = 280f"), "플레이어 폭 280(246:160)");
            Assert.That(src, Does.Contain("PlayerH = 256f"), "플레이어 높이 256(246:160)");
            Assert.That(src, Does.Contain("SetRadius(player, 7.2f)"), "플레이어 r7.2(246:160)");
            Assert.That(src, Does.Contain("SceneH = 214f"), "장면 영역 높이 214(246:161)");
            Assert.That(src, Does.Contain("0x0B, 0x0E, 0x14"), "플레이어 fill #0B0E14(246:160)");
            Assert.That(src, Does.Contain("UTKWindowBase"), "UTKWindowBase 상속(DynamicEventUTK 골격 선례)");
        }

        // ── (c) 소스계약 핀 — 유형 칩 토큰(58×19 r4 / #58A6FF@0.08 + stroke@0.25) ──
        [Test]
        public void TypeChipTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(PanelSource);
            Assert.That(src, Does.Contain("0x58, 0xA6, 0xFF"), "Accent #58A6FF(246:186 칩 stroke/기록 점)");
            Assert.That(src, Does.Contain("0.08f"), "유형 칩 fill 알파 0.08(246:186)");
            Assert.That(src, Does.Contain("0.25f"), "유형 칩 stroke 알파 0.25(246:186)");
            Assert.That(src, Does.Contain("58f, 19f"), "유형 칩 58×19(246:186)");
            Assert.That(src, Does.Contain("\"영지 방어\""), "유형 칩 기본 라벨 '영지 방어'(§1.2)");
            Assert.That(src, Does.Contain("\"이벤트 기록\""), "기록 칩 라벨 '이벤트 기록'(246:163)");
            Assert.That(src, Does.Contain("\"방금 발생\""), "우측 경과 표기 '방금 발생'(246:188)");
        }

        // ── (d) 소스계약 핀 — 시간 포맷 함수 + 'MM:SS / MM:SS' 계약 ──
        [Test]
        public void TimeFormatFunctions_SourcePin()
        {
            string src = System.IO.File.ReadAllText(PanelSource);
            Assert.That(src, Does.Contain("public static string FormatTime(float seconds)"), "순수 MM:SS 변환 함수");
            Assert.That(src, Does.Contain("public static string FormatClockPair(float elapsed, float total)"), "'MM:SS / MM:SS' 쌍 함수");
            Assert.That(src, Does.Contain("public static float ElapsedRatio(float elapsed, float total)"), "경과율 계산 함수");
            Assert.That(src, Does.Contain("FormatClockPair(elapsed, total)"), "시간 라벨 = 쌍 포맷(좌=경과/우=총지속)");
            Assert.That(src, Does.Contain("ratio * TrackW"), "진행 폭=경과율(246:173)");
            Assert.That(src, Does.Contain("ratio * (TrackW - 6f)"), "위치 점 x=경과율×254(246:174)");
        }

        // ── (e) 소스계약 핀 — 클릭 무기능 재생 버튼(실시간 피드 계약 — 위조 금지) ──
        [Test]
        public void PlayButtonClickDisabled_SourcePin()
        {
            string src = System.IO.File.ReadAllText(PanelSource);
            Assert.That(src, Does.Contain("PlayButtonHost"), "재생 버튼 호스트 존재(246:166)");
            Assert.That(src, Does.Contain("PlaySize = 44f"), "재생 버튼 44²(246:166)");
            Assert.That(src, Does.Contain("PlayRadius = 22f"), "재생 버튼 r22(246:166)");
            Assert.That(src, Does.Contain("playButton.pickingMode = PickingMode.Ignore"), "재생 버튼 클릭 무기능(PickingMode.Ignore)");
            Assert.That(src, Does.Not.Contain("new Button("), "전체 패널에 Button 조작부 재 없음 — 전면 장식(실시간 피드 계약)");
        }

        // ── (f) 행동 — 순수 MM:SS 변환(+ 쌍 포맷) ──
        [Test]
        public void FormatTime_MapsSecondsToMMSS()
        {
            Assert.That(EventVideoPanelUTK.FormatTime(0f), Is.EqualTo("00:00"), "0초 → 00:00");
            Assert.That(EventVideoPanelUTK.FormatTime(8f), Is.EqualTo("00:08"), "8초 → 00:08(246:180 진실 예시)");
            Assert.That(EventVideoPanelUTK.FormatTime(32f), Is.EqualTo("00:32"), "32초 → 00:32(246:180 진실 예시)");
            Assert.That(EventVideoPanelUTK.FormatTime(95f), Is.EqualTo("01:35"), "95초 → 01:35(분 자리 반올림 아님 — 내림)");
            Assert.That(EventVideoPanelUTK.FormatTime(-3f), Is.EqualTo("00:00"), "음수 가드 → 00:00");
            Assert.That(EventVideoPanelUTK.FormatClockPair(8f, 32f), Is.EqualTo("00:08 / 00:32"), "'MM:SS / MM:SS' 쌍 형식");
        }

        // ── (g) 행동 — 순수 경과율 계산(클램프) ──
        [Test]
        public void ElapsedRatio_ComputesAndClamps()
        {
            Assert.That(EventVideoPanelUTK.ElapsedRatio(8f, 32f), Is.EqualTo(0.25f).Within(1e-4), "8/32 = 0.25");
            Assert.That(EventVideoPanelUTK.ElapsedRatio(16f, 32f), Is.EqualTo(0.5f).Within(1e-4), "16/32 = 0.5");
            Assert.That(EventVideoPanelUTK.ElapsedRatio(40f, 32f), Is.EqualTo(1f), "초과 경과 → 1.0 클램프");
            Assert.That(EventVideoPanelUTK.ElapsedRatio(-5f, 32f), Is.EqualTo(0f), "음수 경과 → 0 클램프");
            Assert.That(EventVideoPanelUTK.ElapsedRatio(10f, 0f), Is.EqualTo(0f), "총지속 0 가드 → 0(0 division 방지)");
        }
    }
}
