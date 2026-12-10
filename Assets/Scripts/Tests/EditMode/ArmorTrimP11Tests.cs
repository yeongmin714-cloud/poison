using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [무번호 29-P11] 사용자 Play 피드백 트림 — 헬멧 크기 +15% / 갑옷 전방 +0.05×BodyScale.
    /// 원값 잠금(0.34f×BodyScale 등) 무손상, 트림은 읽기 배수/앵커 가산 경로.
    /// </summary>
    public class ArmorTrimP11Tests
    {
        private static string ReadSystem() => System.IO.File.ReadAllText("Assets/Scripts/Systems/ArmorVisualAttachSystem.cs");

        [Test]
        public void Source_HelmetSizeTrim()
        {
            string src = ReadSystem();
            Assert.That(src, Does.Contain("[무번호 29-P11]"), "[29-P11] 마커.");
            Assert.That(src, Does.Contain("internal const float HelmetSizeTrim = 1.0f;"),
                "[269차] 29-P12 트림 승계 폐기 — 268차 skinK 정정과 이중 곱(Probe260 FitDump 0.841m=목표×1.255, vision 2/5).");
            Assert.That(src, Does.Contain("ApplySlotSizeTrim(slot, t)"),
                "[29-P11] GetTargetSize 읽기 경로 트림 적용(부착+재정규화 동시 일관).");
            Assert.That(src, Does.Contain("0.34f * BodyScale"),
                "[29-P11] 원값 잠금(105차 F3 — ArmorVisualFitGuardTests) 무손상.");
        }

        // ── [268차] 방패 트림 — Probe260 실측(방패 2.015m, 상체 전체 가림)+vision 판정("유독 크고 팔에서 떠 있는 느낌")
        //   → BackSizeTrim 0.55 적용 → 재프로브 0.794m + vision 재판정 PASS("매우 자연스러움·밀착 양호") — 루프 1회차 통과.
        //   [268차 후속 진화] skinK 정정(1.35→1.049, BakeMesh 스트레치 스팬→SMR 본봉투 스팬)으로 Back 목표가
        //   0.98→0.76m 비례 축소 — 방패 PASS 실측(0.794m) 유지 위해 트림 비율 보정 0.55→0.71(목표 0.98m 동일 유지).
        [Test]
        public void Source_BackSizeTrim_268()
        {
            string src = ReadSystem();
            Assert.That(src, Does.Contain("internal const float BackSizeTrim = 0.71f;"),
                "[268차 후속] 방패 트림 상수(0.71 배수 — skinK 정정 비율 보정, 목표 0.98m 유지).");
            Assert.That(src, Does.Contain("if (slot == EquipmentManager.EquipmentSlot.Back) return baseSize * BackSizeTrim;"),
                "[268차] GetTargetSize 읽기 경로 Back 트림 적용(헬멧 트림 동일 패턴 — 부착+재정규화 일관).");
            Assert.That(src, Does.Contain("{ EquipmentManager.EquipmentSlot.Back,   0.85f * BodyScale }"),
                "[268차] Back 원값 잠금 무손상(트림은 읽기 배수 경로 — 29-P11 규약 준수).");
        }

        // ── [268차 후속] 신발 트림 — skinK 정정 후 재프로브(좌/우 최장축 0.508/0.631m)+vision("부피감 약간 큼")
        //   → ShoesSizeTrim 0.85 → 재프로브 0.497/0.499m(좌우 정렬·목표 0.498 도달) + vision 재판정 정상 — 루프 3회차 PASS.
        [Test]
        public void Source_ShoeSizeTrim_268()
        {
            string src = ReadSystem();
            Assert.That(src, Does.Contain("internal const float ShoesSizeTrim = 0.85f;"),
                "[268차 후속] 신발 트림 상수(0.85 배수 — 부츠 부피감 미세 보정).");
            Assert.That(src, Does.Contain("if (slot == EquipmentManager.EquipmentSlot.Shoes) return baseSize * ShoesSizeTrim;"),
                "[268차 후속] GetTargetSize 읽기 경로 Shoes 트림 적용(헬멧/방패 동일 패턴).");
            Assert.That(src, Does.Contain("{ EquipmentManager.EquipmentSlot.Shoes,  0.36f * BodyScale }"),
                "[268차 후속] Shoes 원값 잠금 무손상(트림은 읽기 배수 경로 — 29-P11 규약 준수).");
        }

        [Test]
        public void Source_ArmorForwardPull()
        {
            string src = ReadSystem();
            Assert.That(src, Does.Contain("pFwd * (0.10f * BodyScale)"),
                "[29-P12 갱신] 갑옷 전방 당깨기(+0.10×BodyScale ≈ 15cm — 1차 0.05에서 승격).");
            Assert.That(src, Does.Contain("Vector3.up * (0.15f * BodyScale)"),
                "[29-P11] 수직 앵커 성분(69차 후속5) 무손상.");
        }
    }
}
