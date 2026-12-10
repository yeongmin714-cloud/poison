using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [무번호 36-2R] 패망 임팩트/반격/위계 계약 — PI3 트리플 링 3박 / PS2 반격 식별 링 / PG1 GOOD 톤 보강.
    /// 기각 기록: PI2(기존 디플렉트 팬/스윕 스트릭과 중복), PS1(반격 큐 = ParryImpactRoutine 내 즉시 해방 — 대기 상태 부재, 실측).
    /// </summary>
    public class ParryCounterPhasePIPGTests
    {
        private static string Read(string p) => System.IO.File.ReadAllText(p);

        // ── PI3: 트리플 링 3박 — [273차 C3] 철수(핀 진화: 존재 핀 → 철수 핀) ──
        [Test]
        public void Source_36PI3_TripleRing()
        {
            string src = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            // [273차 핀 진화] 트리플 링 3박 철수 — 세로 파동 전환(Vertical)으로 지면 링 이원화 해소
            //   (267차 '지면 FX = 팩 에셋 단독 위계' 승계). 리듬 역할은 Vertical 프리팹 자체 지속 애니로 승계.
            Assert.That(src, Does.Not.Contain("ParryThirdRingRoutine"),
                "[273차 C3] 서드 링 루틴 완전 철수(정의+호출부) — 구 36-PI3 존재 핀 소멸.");
            Assert.That(src, Does.Not.Contain("[무번호 36-PI3] 트리플 링 3박"),
                "[273차 C3] 36-PI3 훅 마커 철수(철수 주석에 근거 승계 표기만 잔존).");
            Assert.That(src, Does.Contain("[273차 C3] 트리플 링 3박 철수"),
                "[273차 C3] 철수 근거 주석 존재 — 이력 추적성.");
            Assert.That(src, Does.Not.Contain("ShockwaveRingFX.Spawn(groundP, 3.3f"),
                "[264차c 승계] PERFECT 아우터 링(3.3m) 폐기 유지.");
        }

        // ── PS2: 반격 식별 링 — 배율 적용 타 한정 ──
        [Test]
        public void Source_36PS2_CounterIdentRing()
        {
            string src = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(src, Does.Contain("[무번호 36-PS2] 반격 식별 링 — 큐 해방 1타(반격 배율 적용 타)에 한해 타겟 지점 흰 링(일반 타격과 구분)."),
                "[36-PS2] 훅 마커.");
            Assert.That(src, Does.Contain("if (counterMultiplier != 1f && LastHitValid && Application.isPlaying)"),
                "[36-PS2] 반격 타 한정 + 유효 히트점 가드 + EditMode 가드.");
            Assert.That(src, Does.Contain("ShockwaveRingFX.Spawn(LastHitPoint, 0.8f, new Color(FXPalette.ParryWhite.r, FXPalette.ParryWhite.g, FXPalette.ParryWhite.b, 0.7f), 0.3f);"),
                "[36-PS2] 타겟 지점 흰 링(ParryGold 단일 소스).");
            int iTake = src.IndexOf("target.TakeDamage(damage, hitDirection, _currentWeapon?.weaponType.ToString() ?? \"melee\");");
            int iRing = src.IndexOf("[무번호 36-PS2] 반격 식별 링");
            Assert.That(iRing, Is.GreaterThan(iTake), "[36-PS2] 데미지 적용 후 발화(순서 계약).");
        }

        // ── PG1: GOOD 톤 보강 — 금-청 이중(PERFECT 위계 무손상) ──
        [Test]
        public void Source_36PG1_GoodTone()
        {
            string src = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            // [267차 핀 진화] 구 PG1 미니 링 + 172c 수렴 링 폐기 — 사용자 지시 "패링시 완벽패링이 아니더라도
            //   쇼크웨이브가 지금 현재의 원형 파동을 대체". 지면 FX = 팩 에셋(Big/Small, 264차c) 단독 위계.
            Assert.That(src, Does.Not.Contain("ShockwaveRingFX.Spawn(p, 0.9f"),
                "[267차] GOOD 미니 링 폐기 — GOOD 지면 FX = Small 에셋 단독.");
            Assert.That(src, Does.Not.Contain("ShockwaveRingFX.SpawnParryConvergeRing"),
                "[267차] 수렴-역전 링 폐기 — 원형 파동 이원화 해소(에셋 단독 위계).");
        }

        // ── 기각 기록 — 중복/전제 불성실 재유입 방지 ──
        [Test]
        public void Source_36_Rejections_Documented()
        {
            // PI2 기각 근거: 디플렉트 팬(FanRunner 스트릭)·스윕 스윕 스트릭이 이미 메시 스트릭 계층 — 신규 스트릭은 중복.
            string fx = Read("Assets/Scripts/Systems/ShockwaveRingFX.cs");
            Assert.That(fx, Does.Contain("public static void SpawnParryDeflectFan(Vector3 origin, Vector3 attackerDir, Color color, float duration = 0.25f)"),
                "[36-기각:PI2] 기존 디플렉트 팬(스트릭 계열) 존재 — 방향성 스트릭 신규 구현 금지.");
            // PS1 기각 근거: 반격 큐는 ParryImpactRoutine 내 즉시 해방(L821~) — "대기 펄스" 전제 불성실.
            string pc = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(pc, Does.Contain("float counter = ConsumeQueuedCounterAttack();"),
                "[36-기각:PS1] 큐 즉시 해방 구조 존재 — 대기 상태 펄스 신규 구현 금지.");
        }
    }
}
