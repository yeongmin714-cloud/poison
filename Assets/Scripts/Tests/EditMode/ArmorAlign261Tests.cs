using NUnit.Framework;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [261차] Armor 슬롯 Spine 중심 정렬 — 소스핀 계약(docs/261_ROUND_SPEC.md 기준).
    /// 근거: 260차 FitDump 확정 — Armor(Spine) visual bounds 중심이 본 대비 y=−0.505m(|0.521m|) 하방(유일 이상치,
    /// 기준 5cm의 10배). 유력 근원: 갑옷 GLB 피벗이 어깨 걸이식(원점 상방) → bounds 중심이 본보다 하방.
    /// 수리: AVAS Armor 분기에서 부착·스케일핏 완료 직후 1회 — bounds 중심↔부착 본(Spine) 폐곡관계 정렬
    /// (안장 정렬 선례 HorseMountSystem 482행 — InverseTransformVector). 타 슬롯(Helmet/Shoes/Gloves/Back) 무변경.
    /// 검증은 소스 스캔(문자열 계약 — CookingWindowFigmaPhase4Tests 선례). 컴파일/런타임 실행은 부모 배치.
    /// </summary>
    public class ArmorAlign261Tests
    {
        private static string ReadSystem() => System.IO.File.ReadAllText("Assets/Scripts/Systems/ArmorVisualAttachSystem.cs");

        // ===== Pin1 — [261차][ArmorAlign] 마커 존재 =====
        [Test]
        public void Pin1_ArmorAlignMarkerExists()
        {
            string src = ReadSystem();
            Assert.That(src, Does.Contain("[261차][ArmorAlign]"),
                "[261차] Armor 정렬 증거 로그 마커 존재(Play 체감 대조용).");
            Assert.That(src, Does.Contain("slot=armor"),
                "로그에 슬롯 식별(slot=armor) 포함.");
            Assert.That(src, Does.Contain("before=("),
                "정렬 전 오프셋 좌표 기록.");
            Assert.That(src, Does.Contain("after=("),
                "정렬 후 오프셋 좌표 기록.");
            Assert.That(src, Does.Contain("|offset|="),
                "정렬 전/후 |offset| 수치 기록.");
        }

        // ===== Pin2 — InverseTransformVector(동등 역변환)가 Armor 정렬 지점에 존재 =====
        [Test]
        public void Pin2_InverseTransformAtArmorAlignPoint()
        {
            string src = ReadSystem();
            int iDef = src.IndexOf("static void AlignArmorVisualToBone(GameObject visual, Transform bone)");
            Assert.That(iDef, Is.GreaterThanOrEqualTo(0),
                "[261차] Armor 정렬 전용 메서드 정의 존재.");
            int iLog = src.IndexOf("[261차][ArmorAlign]");
            Assert.That(iLog, Is.GreaterThan(iDef),
                "증거 로그가 정렬 메서드 본문 내부(정렬 지점에서 발화).");
            string methodBody = src.Substring(iDef, iLog - iDef);
            Assert.That(methodBody, Does.Contain("InverseTransformVector"),
                "정렬 지점에 역변환(InverseTransformVector) 적용 — 안장 정렬 선례(HorseMountSystem 482행).");
            Assert.That(methodBody, Does.Contain("bone.position - beforeB.center"),
                "delta_world = 부착 본 − bounds 중심(폐곡관계 — 매직 넘버 없음).");
            Assert.That(methodBody, Does.Contain("localPosition +="),
                "localPosition 가산 적용(부모 역변환 결과).");
            Assert.That(methodBody, Does.Contain("AggregateVisualBounds"),
                "visual 렌더러 통합 world bounds 산출(GetComponentsInChildren<Renderer> Encapsulate 선례 재사용).");
        }

        // ===== Pin3 — Armor 슬롯 경로에서만 1회 호출(타 슬롯 오염 없음) =====
        [Test]
        public void Pin3_ArmorOnlySingleCall()
        {
            string src = ReadSystem();
            // 호출부 개수 검증 — "AlignArmorVisualToBone(visual, bone);" 호출은 정확히 1회
            // (정의 시그니처와 구별되는 호출 형태만 계수 — 정의부 "AlignArmorVisualToBone(GameObject visual,"와 다름)
            int count = 0;
            int idx = 0;
            while ((idx = src.IndexOf("AlignArmorVisualToBone(visual, bone);", idx)) >= 0)
            {
                count++;
                idx += 1;
            }
            Assert.That(count, Is.EqualTo(1),
                "[261차] Armor 정렬 호출은 Armor 분기 1곳뿐(부착 경로 내 1회 — 멱등).");
            // 호출부가 Armor 슬롯 분기 게이트 아래에 위치
            int iCall = src.IndexOf("AlignArmorVisualToBone(visual, bone);");
            int gateStart = System.Math.Max(0, iCall - 400);
            string gate = src.Substring(gateStart, iCall - gateStart);
            Assert.That(gate, Does.Contain("EquipmentSlot.Armor"),
                "호출부가 Armor 슬롯 분기 게이트 내부(타 슬롯 경로 오염 없음).");
            Assert.That(gate, Does.Contain("[261차]"),
                "호출부에 [261차] 근거 주석 존재.");
            // 게이트 조건 자체가 Armor 단독 분기임을 잠금 — 공용 함수 파라미터 추가가 아닌 분기 1점 방식
            // [261차 수리] CS0019 — 제약식||bool 혼용 금지. CRLF/LF 호환은 소스 정규화 후 순서 검사로.
            string normSrc = src.Replace("\r\n", "\n");
            int iArmorIf = normSrc.IndexOf("if (slot == EquipmentManager.EquipmentSlot.Armor)\n", System.StringComparison.Ordinal);
            int iAlignCall = normSrc.IndexOf("AlignArmorVisualToBone(visual, bone)", System.StringComparison.Ordinal);
            Assert.That(iArmorIf >= 0 && iAlignCall > iArmorIf && iAlignCall - iArmorIf < 200, Is.True,
                "Armor 단독 분기에서 정렬 호출(분기 판정 후 200자 내 호출 — 공용 경로 무변경).");
        }
    }
}
