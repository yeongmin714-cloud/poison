using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [256차 P-B] 병사 장비(GVS) 재피팅 포즈 독립 계약 — 피격/공격 후 장비 벗어남 진단·수리.
    ///  ①선심 마커 소스핀 — [256차][GES] 로그 5지점(재부착판정/파괴/부착/Fit유예/Fit재개) + 피격 1점(GuardPlaceholder.TakeDamage)
    ///  ②수리 핀 — FitBodyGearPosition 포즈 게이트(비-idle에서 스냅 봉인 금지) + 유예 큐(idle 도달 시 재피팅, 유예 상한 폴백)
    ///  ③회귀 없음 — 기존 스냅 기하(앵커 대조점·desired 산식)·덩치 재중심화·아이템 id 기준 재부착 비교 유지
    /// 실제 포즈 실측은 Play 영역 — EditMode는 소스계약만.
    /// </summary>
    public class GuardRefitPose256Tests
    {
        private const string GvsSrc = "Assets/Scripts/Systems/GuardVisualAttachSystem.cs";
        private const string GvpSrc = "Assets/Scripts/Systems/GuardPlaceholder.cs";
        private static string ReadGvs() => System.IO.File.ReadAllText(GvsSrc);
        private static string ReadGvp() => System.IO.File.ReadAllText(GvpSrc);

        // ────── ① 선심 마커 소스핀 ──────

        [Test]
        public void Probe_SyncGuard_ReattachJudgment_MarkerPinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("[256차][GES] 재부착판정 guard={guard.name} slot={kv.Key} itemId={kv.Value} 이유={why}"),
                "SyncGuard 재부착 판정 지점 선심 — 판정 사유(신규/itemId불일치/비주얼소멸) 1행 로그");
            Assert.That(s, Does.Contain("else if (!AllAlive(st.visuals)) why = \"비주얼소멸(AllAlive=false)\";"),
                "판정 사유 1 — 비주얼 소멸(파괴된 부착물)");
            Assert.That(s, Does.Contain("why = \"신규(상태없음)\";"), "판정 사유 2 — 신규(상태 없음)");
            Assert.That(s, Does.Contain("why = $\"itemId불일치({st.itemId}→{kv.Value})\";"),
                "판정 사유 3 — itemId 불일치(아이템 교체만 슬롯 변화)");
        }

        [Test]
        public void Probe_DestroySlot_Attach_MarkersPinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("[256차][GES] 파괴 guard={guardName} slot={slot} itemId={st.itemId} 이유={reason}"),
                "DestroySlot 파괴 지점 선심 — 이유(재부착/미요청슬롯) 1행 로그");
            Assert.That(s, Does.Contain("[256차][GES] 부착 guard={body.name} slot={slot} itemId={visualId} 이유=Instantiate({boneName})"),
                "AttachVisuals GLB 인스턴스 생성 지점 선심 — InstantiateVisual 상당");
        }

        [Test]
        public void Probe_FitDeferAndResume_MarkersPinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("[256차][GES] Fit유예 guard={body.name} slot={slot} itemId={visual.name} 이유=비기준포즈({poseState})"),
                "FitBodyGearPosition 비-idle 포즈 진입 시 유예 선심 1행 로그");
            Assert.That(s, Does.Contain("FitBodyGearPositionCore(p.visual, p.bone, p.body, p.slot, forceFit: true);"),
                "FitBodyGearPosition 재호출 경로(유예 큐 소화) 존재");
            Assert.That(s, Does.Contain("[256차][GES] Fit재개 guard={p.body.name} slot={p.slot} itemId={p.visual.name}"),
                "FitBodyGearPosition 재호출 시 선심 1행 로그");
        }

        [Test]
        public void Probe_TakeDamage_HitProbe_SinglePoint()
        {
            string s = ReadGvp();
            Assert.That(s, Does.Contain("[256차][GES] 피격 guard={guardName} hp={_currentHP}"),
                "데미지→병사 시스템 선심 1점 — TakeDamage(피격) 경로 국소화(장비 무변경 기록)");
        }

        // ────── ② 수리 핀 — 포즈 독립 피팅 ──────

        [Test]
        public void Fix_FitBodyGearPosition_PoseGate_Wired()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("void FitBodyGearPosition(GameObject visual, Transform bone, GameObject body, VisualSlot slot)"),
                "기존 시그니처 유지(호출부·기존 계약테스트 호환) — 게이트는 Core에서");
            Assert.That(s, Does.Contain("FitBodyGearPositionCore(visual, bone, body, slot, forceFit: false);"),
                "진입부는 Core(포즈 게이트 포함)로 위임");
            Assert.That(s, Does.Contain("if (!forceFit && !IsReferencePose(body, out var poseState))"),
                "포즈 게이트 — 비강제(재진입이 아닌) 경로만 유예");
            Assert.That(s, Does.Contain("static bool IsReferencePose(GameObject body, out string poseState)"),
                "기준 포즈 판정 헬퍼 존재");
            Assert.That(s, Does.Contain("return st == AnimationState.Idle;"),
                "기준 포즈 = Idle(공격/피격 애니 중 스냅 봉인 금지)");
            Assert.That(s, Does.Contain("if (rig == null) { poseState = \"리그부재(절차바디)\"; return true; }"),
                "리그 부재(절차 폴백 바디)는 포즈 편차 없음으로 간주 — 즉시 피팅");
        }

        [Test]
        public void Fix_PendingFitQueue_GraceAndDrain_Pinned()
        {
            string s = ReadGvs();
            Assert.That(s, Does.Contain("const float FitGraceSeconds = 2f;"),
                "유예 상한 2s — 무한 미피팅 방지 폴백(영원히 이동/전투 중인 병사)");
            Assert.That(s, Does.Contain("readonly List<PendingFit> _pendingFits = new List<PendingFit>();"),
                "유예 큐 저장소");
            Assert.That(s, Does.Contain("EnqueuePendingFit(new PendingFit { visual = visual, body = body, bone = bone, slot = slot, queuedAt = Time.time });"),
                "비-idle 포즈에서 유예 큐 적재");
            Assert.That(s, Does.Contain("ProcessPendingFits();"),
                "Update 폴링에서 유예 큐 소화 배선");
            Assert.That(s, Does.Contain("bool expired = Time.time - p.queuedAt >= FitGraceSeconds;"),
                "유예 초과 판정 — 초과분 강제 피팅");
            Assert.That(s, Does.Contain("if (_pendingFits[i].visual == p.visual) return;"),
                "동일 비주얼 중복 적재 방지(멱등)");
        }

        [Test]
        public void Fix_SnapOnlySeals_ReferencePoseAnchor_GeometryUnchanged()
        {
            string s = ReadGvs();
            // 게이트 이후 스냅/재중심화 기하는 [218차] 원안 유지 — 산식 회귀 없음
            Assert.That(s, Does.Contain("desired = bone.position + Vector3.up * (HelmetAnchorUpRatio * guardH);"),
                "투구 앵커 산식 유지([218차] 원값 배수)");
            Assert.That(s, Does.Contain("desired = bone.position + Vector3.up * (ArmorAnchorUpRatio * guardH)"),
                "갑옷 앵커 산식 유지");
            Assert.That(s, Does.Contain("desired = bone.position - Vector3.up * (ShoesAnchorDownRatio * guardH);"),
                "신발 접지 앵커 산식 유지");
            Assert.That(s, Does.Contain("visual.transform.position += desired - anchorPoint;"),
                "스냅 실제 이동 유지(AVAS SnapVisualToBone 기하) — 유예 통과 시점에만 실행");
            Assert.That(s, Does.Contain("Vector3 anchorPoint = BodyGearUsesBottomAnchor(slot)"),
                "앵커 모드 분기(Shoes=Bottom) 유지");
            Assert.That(s, Does.Contain("if (ArmorVisualAttachSystem.TryMeasureVisualBulk(visual, out var bulkC, out _)"),
                "덩치 재중심화(AVAS :756 포트) 유지");
        }

        // ────── ③ 재부착 비교 로직 — 아이템 id 기준 확인(불필요 재부착 제거 판정) ──────

        [Test]
        public void Fix_ReattachComparison_ItemIdBasis_DurabilityNotSlotChange()
        {
            string s = ReadGvs();
            int itemIdIdx = s.IndexOf("else if (st.itemId != kv.Value) why", System.StringComparison.Ordinal);
            int aliveIdx = s.IndexOf("else if (!AllAlive(st.visuals)) why", System.StringComparison.Ordinal);
            Assert.That(itemIdIdx, Is.GreaterThanOrEqualTo(0), "재부착 비교는 아이템 id 기준(상태/내구도 변화와 무관)");
            Assert.That(aliveIdx, Is.GreaterThan(itemIdIdx), "itemId 불일치 판정이 비주얼 소멸 판정보다 선행(교체 우선 국소화)");
            Assert.That(s.ToLowerInvariant(), Does.Not.Contain("durability"),
                "내구도 등 상태 개념이 재부착 비교에 개입하지 않음 — 동일 아이템 불필요 재부착 없음");
        }

        // ────── 범위 준수 ──────

        [Test]
        public void Scope_NoTaskA_Markers_InGvs()
        {
            var gvs = System.IO.File.ReadAllText(GvsSrc);
            Assert.That(gvs, Does.Not.Contain("[256차][AVAS]"),
                "[256차 P-B] 범위 준수 — GVS는 Task A(AVAS) 마커를 포함하지 않는다.");
            Assert.That(gvs, Does.Contain("[256차 P-B]"),
                "[256차 P-B] 마커 소스 존재(본 Task B 수정 파일).");
        }
    }
}
