using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using ProjectName.Systems;
using ProjectName.Core;
using UnityEngine;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [163차 Phase 0] 화살 발사체인/말 탑승 시야/폭탄 조준호 배치 진단 프로브.
    /// 목적: ①화살 — 활 장착 여부·발사 실제 스폰·트레일 렌더 실측(TryBowShot 리플렉션 1회) ②말 — Mount 후
    /// MountLocomotion 커서 조향 회전 델타 실측(말 원격 배치) ③폭탄 — Arm+BeginAim 후 조준 프리뷰 색 실측.
    /// 구조 선례: AttackPremiumProbe(펌프/런너/Finish-Exit). -quit/-nographics 금지(Play 모드 배치 계약).
    /// 산출: TestOutput/probe163.log + Screenshots/probe163_arrow.png, probe163_mounted.png, probe163_bomb.png
    /// 진단 전용 — 프로덕션 수정 0건.
    /// </summary>
    public static class HorseArrowBombProbe163
    {
        internal const string Tag = "[Probe163]";
        private const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
        internal const string SessionKey = "probe163_active";

        private enum Phase { WaitingPlay, WaitingSetup, StartingRunner, WaitingRunner, Finished }
        private static Phase _phase = Phase.WaitingPlay;
        private static float _phaseStart;
        private static float _runStart = -1f;
        private static bool _pumpSubscribed;
        private static ProbeRunner163 _runner;

        public static void Run()
        {
            Debug.Log($"{Tag} === Phase 0 진단 프로브 시작 ===");
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(SessionKey, true);
                EditorApplication.isPlaying = true;
                SubscribePump();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void SubscribePump()
        {
            if (_pumpSubscribed) return;
            _pumpSubscribed = true;
            EditorApplication.update += Pump;
        }

        [InitializeOnLoadMethod]
        private static void ResubscribeAfterReload()
        {
            if (!SessionState.GetBool(SessionKey, false)) return;
            SubscribePump();
            Debug.Log($"{Tag} 펌프 재구독(리로드 후)");
        }

        private static void Pump()
        {
            try
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if (_runStart < 0f) _runStart = (float)EditorApplication.timeSinceStartup;
                float now = (float)EditorApplication.timeSinceStartup;
                if (now - _runStart > 240f) { Fatal("전체 감시 초과(240s)"); return; }

                switch (_phase)
                {
                    case Phase.WaitingPlay:
                        if (!EditorApplication.isPlaying) return;
                        _phase = Phase.WaitingSetup; _phaseStart = now;
                        break;
                    case Phase.WaitingSetup:
                        if (GameObject.FindGameObjectWithTag("Player") != null) { _phase = Phase.StartingRunner; break; }
                        if (now - _phaseStart > 40f) { Fatal("부트 타임아웃 — Player 미발견"); }
                        break;
                    case Phase.StartingRunner:
                        var go = new GameObject("ProbeRunner163");
                        _runner = go.AddComponent<ProbeRunner163>();
                        _phase = Phase.WaitingRunner; _phaseStart = now;
                        break;
                    case Phase.WaitingRunner:
                        if (_runner == null) { Fatal("런너 소실"); return; }
                        if (_runner.Began) _phase = Phase.Finished;
                        break;
                    case Phase.Finished:
                        break;
                }
            }
            catch (Exception e) { Fatal("펌프 예외: " + e); }
        }

        private static void Fatal(string reason)
        {
            Debug.LogError($"{Tag} FAIL — {reason}");
            EditorApplication.isPlaying = false;
            SessionState.SetBool(SessionKey, false);
            EditorApplication.Exit(1);
        }

        internal static void RunnerDone()
        {
            Debug.Log($"{Tag} DONE — 진단 완료, 종료");
            EditorApplication.isPlaying = false;
            SessionState.SetBool(SessionKey, false);
            EditorApplication.Exit(0);
        }
    }

    public class ProbeRunner163 : MonoBehaviour
    {
        public bool Began { get; private set; }
        private bool _started;

        private float _camTraceUntil = -1f;
        private void LateUpdate()
        {
            if (_camTraceUntil > 0f && Time.time <= _camTraceUntil)
            {
                var c = Camera.main;
                var tr = c != null ? c.transform : null;
                if (tr != null)
                    Debug.Log($"[Probe163] TRACE LateUpdate t={Time.time:F2} camPos={tr.position} rot={tr.eulerAngles}");
                else
                    Debug.Log("[Probe163] TRACE LateUpdate cam=<무>");
            }
        }

        private void Update()
        {
            if (_started) return;
            _started = true;
            Began = true;
            StartCoroutine(Run());
        }


        private static void DumpCameras(string stage)
        {
            var cams = GameObject.FindObjectsOfType<Camera>(true);   // inactive 포함 — 원점 매몰/비활성 탈취 판별
            foreach (var c in cams)
            {
                var act = (c.enabled ? "E" : "e") + (c.gameObject.activeInHierarchy ? "A" : "a");
                Debug.Log($"[Probe163] CAM[{stage}] {c.name} id={c.GetInstanceID()} pos={c.transform.position} state={act} depth={c.depth} tag={c.tag}");
            }
            var allPm = GameObject.FindObjectsOfType<PlayerMovement>();
            Debug.Log($"[Probe163] PMCOUNT[{stage}] PlayerMovement 인스턴스={allPm.Length}");
            var pm = GameObject.FindGameObjectWithTag("Player") != null
                ? GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerMovement>() : null;
            if (pm != null)
            {
                var bt = typeof(PlayerMovement).GetField("_cameraTransform", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var bc = typeof(PlayerMovement).GetField("_camera", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var t = bt != null ? bt.GetValue(pm) as Transform : null;
                var cc = bc != null ? bc.GetValue(pm) as Camera : null;
                var tName = t != null ? t.name : "<무>";
                var tState = t != null ? (t.gameObject.activeInHierarchy ? "A" : "a") : "-";
                var tPos = t != null ? t.position.ToString() : "-";
                var cName = cc != null ? cc.name : "<무>";
                var parentPath = t != null ? (t.parent != null ? t.parent.name : "<루트>") : "-";
                Debug.Log($"[Probe163] PM[{stage}] 이동대상 t={tName} pos={tPos} state={tState} cam={cName} parent={parentPath}");
                foreach (var tr2 in GameObject.FindObjectsOfType<Transform>())
                {
                    if (tr2.name.Contains("Main Camera") || tr2.name.Contains("Player Camera"))
                    {
                        var parName = tr2.parent != null ? tr2.parent.name : "<루트>";
                        var hasCam = tr2.GetComponentInChildren<Camera>() != null;
                        Debug.Log($"[Probe163] CAMOBJ[{stage}] {tr2.name} id={tr2.gameObject.GetInstanceID()} pos={tr2.position} parent={parName} childCam={hasCam}");
                    }
                }

            }
        }

        private static T ReflectGet<T>(object obj, string field)
        {
            var t = obj.GetType();
            var f = t.GetField(field, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            if (f == null) { Debug.Log($"[Probe163] 미발견 필드 {t.Name}.{field}"); return default; }
            return (T)f.GetValue(obj);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);   // 부트 안정화

            var player = GameObject.FindGameObjectWithTag("Player");
            Debug.Log($"[Probe163] player={(player != null ? player.name : "<무>")}");

            // ── Step A: 화살 발사 체인 ──
            var curType = WeaponEquipManager.CurrentType;
            Debug.Log($"[Probe163] A0 장착 무기={curType} equipped={WeaponEquipManager.IsEquipped}");
            Debug.Log($"[Probe163] A0 FollowCamera={(PlayerMovement.FollowCamera != null ? PlayerMovement.FollowCamera.name : "<무>")}");
            DumpCameras("A0-탑승전");
            Debug.Log($"[Probe163] A0 ArrowManager.Instance={(ArrowManager.Instance != null ? "OK" : "<무>")}");

            var inv = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inv != null)
            {
                foreach (var id in new[] { "arrow_regular", "arrow_reinforced", "arrow_magic" })
                    Debug.Log($"[Probe163] A0 화살[{id}] count={inv.GetItemCount(id)}");
            }
            else Debug.Log("[Probe163] A0 PlayerInventory 무");

            if (curType != WeaponType.Bow)
            {
                try
                {
                    WeaponEquipManager.Equip("wood", player.transform, WeaponType.Bow);
                    Debug.Log($"[Probe163] A1 활 강제장착(3인자 규약) 결과 CurrentType={WeaponEquipManager.CurrentType}");
                }
                catch (Exception e) { Debug.Log("[Probe163] A1 장착 예외: " + e.Message); }
            }

            int arrowsBefore = inv != null ? inv.GetItemCount("arrow_regular") : -1;
            bool fired = false;
            try
            {
                var pc = player.GetComponent<PlayerCombat>();
                var m = typeof(PlayerCombat).GetMethod("TryBowShot", BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null)
                {
                    m.Invoke(pc, new object[] { 1f, true });
                    fired = true;
                    Debug.Log("[Probe163] A2 TryBowShot(1.0) 발사 시도 완료");
                }
                else Debug.Log("[Probe163] A2 TryBowShot 메서드 미발견");
            }
            catch (Exception e) { Debug.Log("[Probe163] A2 TryBowShot 예외: " + e.Message); }

            yield return new WaitForSeconds(0.5f);
            var arrows = GameObject.FindObjectsOfType<GameObject>();
            int arrowCount = 0;
            foreach (var a in arrows)
            {
                if (a.name.StartsWith("Arrow(Clone)"))
                {
                    arrowCount++;
                    var tr = a.GetComponent<TrailRenderer>();
                    if (tr != null)
                    {
                        var cks = tr.colorGradient.colorKeys;
                        Debug.Log($"[Probe163] A3 화살 트레일 head={cks[0].color} tail={cks[cks.Length - 1].color} startW={tr.startWidth:F3} mat={tr.material?.shader?.name}");
                    }
                    else Debug.Log("[Probe163] A3 화살에 TrailRenderer 없음");
                    Debug.Log($"[Probe163] A3 화살 pos={a.transform.position} velocity가정 카메라폴백은 Spawn 내부");
                }
            }
            int arrowsAfter = inv != null ? inv.GetItemCount("arrow_regular") : -1;
            Debug.Log($"[Probe163] A4 발사스폰={arrowCount}개 fired={fired} 화살소모 {arrowsBefore}→{arrowsAfter}");
            ScreenCapture.CaptureScreenshot("Screenshots/probe163_arrow.png");

            // ── Step B: 말 탑승 + 커서 조향 실측 ──
            yield return new WaitForSeconds(1f);
            var ms = HorseMountSystem.Instance;
            HorseMountSystem.HorseEntity horse = null;
            try
            {
                Transform bestRoot = null; float best = float.MaxValue;
                foreach (var tr in GameObject.FindObjectsOfType<Transform>())
                {
                    if (tr.name.StartsWith("WildHorse_"))
                    {
                        float d = Vector3.Distance(tr.position, player.transform.position);
                        if (d < best) { best = d; bestRoot = tr; }
                    }
                }
                if (bestRoot != null)
                {
                    horse = new HorseMountSystem.HorseEntity { root = bestRoot.gameObject, breed = bestRoot.name };
                    Debug.Log($"[Probe163] B0 말 발견={bestRoot.name} dist={best:F1}");
                }
                else Debug.Log("[Probe163] B0 말 미발견");
            }
            catch (Exception e) { Debug.Log("[Probe163] B0 탐색 예외: " + e.Message); }

            Transform horseRoot = null;
            if (horse != null && ms != null)
            {
                var mountM = typeof(HorseMountSystem).GetMethod("Mount", BindingFlags.NonPublic | BindingFlags.Instance);
                try { mountM.Invoke(ms, new object[] { horse }); Debug.Log("[Probe163] B1 Mount 호출 완료"); }
                catch (Exception e) { Debug.Log("[Probe163] B1 Mount 예외: " + e.Message); }
            }
            yield return new WaitForSeconds(0.8f);
            Debug.Log($"[Probe163] B2 IsMounted={HorseMountSystem.IsMounted}");
            var fRoot = typeof(HorseMountSystem).GetProperty("MountedHorseRoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
            horseRoot = fRoot != null ? fRoot.GetValue(null) as Transform : null;
            if (horseRoot == null)
            {
                // MountedHorseRoot 무효 → 반사로 근사
                Debug.Log("[Probe163] B2 MountedHorseRoot 무효 — 회전 실측 생략");
            }
            else
            {
                // 말을 커서 지점에서 25m 떨어진 곳으로 텔레포트 → 커서 조향이 회전을 만들어야 함
                var cam = PlayerMovement.FollowCamera != null ? PlayerMovement.FollowCamera : Camera.main;
                float yawBefore = horseRoot.eulerAngles.y;
                horseRoot.position = player.transform.position + new Vector3(25f, 0f, 0f);
                var p = horseRoot.position;
                horseRoot.position = new Vector3(p.x, player.transform.position.y, p.z);
                Debug.Log($"[Probe163] B3 말 원격 배치(25m) yawBefore={yawBefore:F1}");
                _camTraceUntil = Time.time + 1.6f;
                for (int i = 0; i < 3; i++)
                {
                    yield return new WaitForSeconds(0.5f);
                    float yawNow = horseRoot.eulerAngles.y;
                    Debug.Log($"[Probe163] B3 yaw[{i}]={yawNow:F1} (델타={Mathf.DeltaAngle(yawBefore, yawNow):F1})");
                    yawBefore = yawNow;
                }
                var camName = PlayerMovement.FollowCamera != null ? PlayerMovement.FollowCamera.name : "<무>";
                var camPos = Camera.main != null ? Camera.main.transform.position.ToString() : "<무>";
                Debug.Log($"[Probe163] B3 FollowCamera={camName} camPos={camPos}");
                DumpCameras("B3-탑승후");
            }
            ScreenCapture.CaptureScreenshot("Screenshots/probe163_mounted.png");

            // ── Step C: 폭탄 조준 호 색 실측 ──
            yield return new WaitForSeconds(1f);
            var dism = typeof(HorseMountSystem).GetMethod("Dismount", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            try { dism.Invoke(ms, null); Debug.Log("[Probe163] C- Dismount 완료"); }
            catch (Exception e) { Debug.Log("[Probe163] C- Dismount 예외: " + e.Message); }
            yield return new WaitForSeconds(0.5f);
            var bac = player.GetComponent<BombArmController>();
            if (bac == null) bac = player.gameObject.AddComponent<BombArmController>();
            var bombItem = new PlayerInventory.ItemData { id = "bomb_explosive", displayName = "폭탄", category = PlayerInventory.ItemCategory.Bomb };
            try
            {
                bac.Arm(bombItem);
                Debug.Log("[Probe163] C0 Arm 완료");
            }
            catch (Exception e) { Debug.Log("[Probe163] C0 Arm 예외: " + e.Message); }
            yield return new WaitForSeconds(0.3f);
            try { bac.BeginAim(); Debug.Log("[Probe163] C1 BeginAim 완료"); }
            catch (Exception e) { Debug.Log("[Probe163] C1 BeginAim 예외: " + e.Message); }
            yield return new WaitForSeconds(0.5f);
            try
            {
                var arc = ReflectGet<LineRenderer>(bac, "_aimArcLine");
                var land = ReflectGet<LineRenderer>(bac, "_aimLandingLine");
                var fill = ReflectGet<GameObject>(bac, "_aimLandingFill");
                Debug.Log($"[Probe163] C2 arc={(arc != null ? arc.startColor + "→" + arc.endColor + " mat=" + (arc.material != null ? arc.material.mainTexture != null ? "dashTex" : "none" : "<무>") : "<무>")}");
                Debug.Log($"[Probe163] C2 landing={(land != null ? land.startColor + "→" + land.endColor : "<무>")}");
                Debug.Log($"[Probe163] C2 landingFill={(fill != null ? fill.GetComponent<Renderer>()?.sharedMaterial?.name : "<무>")}");
                var dots = ReflectGet<GameObject[]>(bac, "_aimDots");
                Debug.Log($"[Probe163] C2 aimDots={(dots != null ? dots.Length : -1)}개");
            }
            catch (Exception e) { Debug.Log("[Probe163] C2 반사 예외: " + e.Message); }
            ScreenCapture.CaptureScreenshot("Screenshots/probe163_bomb.png");
            yield return new WaitForSeconds(1.5f);

            HorseArrowBombProbe163.RunnerDone();
        }
    }
}
