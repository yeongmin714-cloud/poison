using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [218차] 병사 신체 착용 장비(투구/갑옷/신발/장갑) 신장 비율 정규화 계약 — GVS에 AVAS 기법 이식.
    ///  ①AttachVisuals 4신체 슬롯 정규화 호출 계약 소스 핀(GuardEquipFlow202Tests 선례)
    ///  ②201차 Weapon/Back 정규화 경로(WeaponLengthRatio/ShieldWidthRatio) 회귀 없음
    ///  ③AVAS _targetSize 원값 환산 배수 상수 양수 계약(유도식: 배수 = 원값 / NaturalBodyHeight 1.16)
    /// 실제 부착/스케일 실측은 Play 영역 — EditMode는 소스계약+상수계약만.
    /// </summary>
    public class GuardBodyFitTests
    {
        private const string GvsSrc = "Assets/Scripts/Systems/GuardVisualAttachSystem.cs";
        private static string ReadGvs() => System.IO.File.ReadAllText(GvsSrc);

        [Test]
        public void AttachVisuals_BodySlots_NormalizeCallWired()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("if (slot == VisualSlot.Helmet || slot == VisualSlot.Armor"),
                "신체 슬롯 분기 — Helmet/Armor");
            Assert.That(s, Does.Contain("|| slot == VisualSlot.Shoes || slot == VisualSlot.Gloves)"),
                "신체 슬롯 분기 — Shoes/Gloves");
            Assert.That(s, Does.Contain("NormalizeBodyGearScale(visual, body, slot);"),
                "4신체 슬롯 정규화 호출 계약");
        }

        [Test]
        public void AttachVisuals_SingleSlot_FirstBoneOnly_624()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("bool sidedSlot = slot == VisualSlot.Shoes || slot == VisualSlot.Gloves;"),
                "[624차] 슬롯 부착 정책 — Shoes/Gloves만 좌우 쌍 부착");
            Assert.That(s, Does.Contain("if (!sidedSlot) break;"),
                "[624차] 단일 슬롯(Helmet/Armor/Weapon/Back)은 첫 성공 본 1개만 — probe622 실측 Helmet×3·Armor×3·Weapon×3·Back×2 중첩 해소");
        }

        [Test]
        public void NormalizeBodyGearScale_AvasPort_ClampAndNoOpGuards()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("Mathf.Clamp(guardH * ratio / maxDim, 0.12f, 5f);"),
                "AVAS NormalizeVisualScale 선례 Clamp 0.12~5.0 포트");
            Assert.That(s, Does.Contain("if (maxDim < 0.01f) return;"),
                "bounds 무효 무동작(파손 방지)");
            Assert.That(s, Does.Contain("if (guardH <= 0.01f) return;"),
                "병사 신장 측정 실패 무동작");
            Assert.That(s, Does.Contain("if (ratio <= 0f) return;"),
                "비대상 슬롯(배수 0) 무동작");
        }

        [Test]
        public void BodyGearSizeRatios_AllPositive_ForFourBodySlots()
        {
            Assert.That(GuardVisualAttachSystem.BodyGearSizeRatio(GuardVisualAttachSystem.VisualSlot.Helmet), Is.GreaterThan(0f), "투구 배수 양수");
            Assert.That(GuardVisualAttachSystem.BodyGearSizeRatio(GuardVisualAttachSystem.VisualSlot.Armor),  Is.GreaterThan(0f), "갑옷 배수 양수");
            Assert.That(GuardVisualAttachSystem.BodyGearSizeRatio(GuardVisualAttachSystem.VisualSlot.Shoes),  Is.GreaterThan(0f), "신발 배수 양수");
            Assert.That(GuardVisualAttachSystem.BodyGearSizeRatio(GuardVisualAttachSystem.VisualSlot.Gloves), Is.GreaterThan(0f), "장갑 배수 양수");
            Assert.That(GuardVisualAttachSystem.BodyGearSizeRatio(GuardVisualAttachSystem.VisualSlot.None),   Is.EqualTo(0f), "비대상 슬롯 0(무동작 신호)");
        }

        [Test]
        public void BodyGearSizeRatios_DerivedFromAvasRawValues_ConstPinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("internal const float HelmetBodySizeRatio = 0.34f / 1.16f;"),
                "투구 배수 = AVAS 원값 0.34 / NaturalBodyHeight 1.16(유도식 핀)");
            Assert.That(s, Does.Contain("internal const float ArmorBodySizeRatio  = 0.62f / 1.16f;"),
                "갑옷 배수 = AVAS 원값 0.62 / 1.16");
            Assert.That(s, Does.Contain("internal const float ShoesBodySizeRatio  = 0.36f / 1.16f;"),
                "신발 배수 = AVAS 원값 0.36 / 1.16");
            Assert.That(s, Does.Contain("internal const float GlovesBodySizeRatio = 0.24f / 1.16f;"),
                "장갑 배수 = AVAS 원값 0.24 / 1.16");
        }

        [Test]
        public void WeaponBack_201Path_NoRegression()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("if (slot == VisualSlot.Weapon || slot == VisualSlot.Back)"),
                "201차 Weapon/Back 분기 유지(1줄도 수정 금지 계약)");
            Assert.That(s, Does.Contain("NormalizeHandItemScale(visual, body, visualId);"),
                "손에 쥐는 슬롯 정규화 경로 유지");
            Assert.That(s, Does.Contain("internal const float ShieldWidthRatio = 0.40f;"),
                "방패 폭 배수 회귀 없음");
            Assert.That(s, Does.Contain("return 0.95f;"), "창 길이 배수 회귀 없음");
            Assert.That(s, Does.Contain("return 0.75f;"), "활 길이 배수 회귀 없음");
            Assert.That(s, Does.Contain("return 0.40f;"), "단검 길이 배수 회귀 없음");
            Assert.That(s, Does.Contain("return 0.70f;"), "검 기본 길이 배수 회귀 없음");
        }

        // ────── [218차 P2] 위치 피팅(앵커 스냅+덩치 재중심화) 계약 ──────

        [Test]
        public void AttachVisuals_BodySlots_PositionFitCallWired_AfterNormalize()
        {
            string s = ReadGvs();
            int normIdx = s.IndexOf("NormalizeBodyGearScale(visual, body, slot);", System.StringComparison.Ordinal);
            int fitIdx = s.IndexOf("FitBodyGearPosition(visual, bone, body, slot);", System.StringComparison.Ordinal);
            Assert.That(normIdx, Is.GreaterThanOrEqualTo(0), "218차 크기 정규화 호출 유지(1줄도 수정 금지)");
            Assert.That(fitIdx, Is.GreaterThan(normIdx), "위치 피팅은 크기 정규화 '후' 단계 호출 계약");
            Assert.That(s, Does.Contain("void FitBodyGearPosition(GameObject visual, Transform bone, GameObject body, VisualSlot slot)"),
                "위치 피팅 헬퍼 서명(본/바디/슬롯 수신)");
            Assert.That(s, Does.Contain("if (visual == null || bone == null || body == null) return;"),
                "무효 가드 — 본/바디 null 무동작(부착 자체 유지)");
        }

        [Test]
        public void BodyGearAnchor_BranchPins_ShoesBottom_OthersCenter()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("static bool BodyGearUsesBottomAnchor(VisualSlot slot) => slot == VisualSlot.Shoes;"),
                "AVAS GetBottomAnchor 선례 분기 — Shoes만 Bottom 접지");
            Assert.That(s, Does.Contain("new Vector3(b.center.x, b.min.y, b.center.z)"),
                "Bottom 앵커 대조점 = bounds 최하단 중심(AVAS SnapVisualToBone 선례)");
            Assert.That(s, Does.Contain("desired = bone.position + Vector3.up * (HelmetAnchorUpRatio * guardH);"),
                "Helmet = Center 앵커(본+상향 배수) — AVAS :720 선례");
            Assert.That(s, Does.Contain("desired = bone.position + Vector3.up * (ArmorAnchorUpRatio * guardH)"),
                "Armor = 가슴 앵커(본+상향 배수) — AVAS :728 선례");
            Assert.That(s, Does.Contain("+ body.transform.forward * (ArmorAnchorFwdRatio * guardH);"),
                "Armor 전방 당깨기(pFwd 선례 — body forward)");
            Assert.That(s, Does.Contain("desired = bone.position - Vector3.up * (GlovesAnchorDownRatio * guardH);"),
                "Gloves = 손 본-하향 배수 — AVAS :734 선례");
            Assert.That(s, Does.Contain("desired = bone.position - Vector3.up * (ShoesAnchorDownRatio * guardH);"),
                "Shoes = 발 본-하향 접지 배수 — AVAS :750 선례");
        }

        [Test]
        public void BodyGearRecenter_AvasBulkPort_CallPinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("ArmorVisualAttachSystem.TryMeasureVisualBulk(visual, out var bulkC, out _)"),
                "렌더 덩치 측정 — AVAS TryMeasureVisualBulk(internal, 동일 어셈블리 직접 호출)");
            Assert.That(s, Does.Contain("ArmorVisualAttachSystem.AggregateVisualBounds(visual) is Bounds ab2"),
                "스냅 후 bounds 재계산(AVAS :759 선례)");
            Assert.That(s, Does.Contain("Vector3 shift = ab2.center - bulkC;"),
                "재중심화 이동량 = bounds 중심 − 덩치 중앙값 중심");
            Assert.That(s, Does.Contain("if (shift.sqrMagnitude > 0.000001f)"),
                "미세 차이 무시(AVAS :762 선례)");
            Assert.That(s, Does.Contain("visual.transform.position += shift;"),
                "재중심화 실제 이동(AVAS :763 선례)");
        }

        [Test]
        public void BodyGearAnchorRatios_AllPositive_DerivedFromAvasRaw()
        {
            Assert.That(GuardVisualAttachSystem.HelmetAnchorUpRatio,   Is.GreaterThan(0f), "투구 상향 배수 양수");
            Assert.That(GuardVisualAttachSystem.ArmorAnchorUpRatio,    Is.GreaterThan(0f), "갑옷 상향 배수 양수");
            Assert.That(GuardVisualAttachSystem.ArmorAnchorFwdRatio,   Is.GreaterThan(0f), "갑옷 전방 배수 양수");
            Assert.That(GuardVisualAttachSystem.GlovesAnchorDownRatio, Is.GreaterThan(0f), "장갑 하향 배수 양수");
            Assert.That(GuardVisualAttachSystem.ShoesAnchorDownRatio,  Is.GreaterThan(0f), "신발 하향 배수 양수");

            string s = ReadGvs();
            Assert.That(s, Does.Contain("internal const float HelmetAnchorUpRatio   = 0.26f / 1.16f;"),
                "투구 앵커 배수 = AVAS 원값 0.26 / NaturalBodyHeight 1.16(유도식 핀)");
            Assert.That(s, Does.Contain("internal const float ArmorAnchorUpRatio    = 0.15f / 1.16f;"),
                "갑옷 상향 배수 = AVAS 원값 0.15 / 1.16");
            Assert.That(s, Does.Contain("internal const float ArmorAnchorFwdRatio   = 0.10f / 1.16f;"),
                "갑옷 전방 배수 = AVAS 원값 0.10 / 1.16");
            Assert.That(s, Does.Contain("internal const float GlovesAnchorDownRatio = 0.02f / 1.16f;"),
                "장갑 배수 = AVAS 원값 0.02 / 1.16");
            Assert.That(s, Does.Contain("internal const float ShoesAnchorDownRatio  = 0.05f / 1.16f;"),
                "신발 배수 = AVAS 원값 0.05 / 1.16");
        }
    }
}
