using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [무번호 85-P1] 말 컨트롤러 배선 — 백마/적토마 각 4동작(Idle/Walk/Gallop/Rear), Generic 직결.
    /// [217차 P2] 모션 소스 전환 — 원 리그 직결 클립은 GLB 골격과 회전 채널 불호환이 프로브로 확정되어 철수하고,
    /// 대상 리그 전용 보정 클립(Retarget217 베이크 .asset)을 배선한다. 갈색말_AC는 BreedSpec 상 황마 슬롯
    /// 컨트롤러(세이브 호환 경로 유지)이므로 황마 보정 클립을 배선 — 파일명은 무관.
    /// §11-5 계약: AssetDatabase/AnimatorController API만 사용, 멱등. Speed float 전이 쌍 계약(§10-4 복귀 전이 필수).
    /// Rear(앞발 들고 서기)는 전이 없이 시스템 직접 재생(연출용).
    /// </summary>
    public static class HorseControllerWiring
    {
        const string RetargetDir = "Assets/Animations/Retarget217/";

        struct HorseSpec
        {
            public string ctrlPath, idleClip, walkClip, gallopClip, rearClip;
        }

        static readonly HorseSpec[] Specs = new HorseSpec[]
        {
            new HorseSpec
            {
                ctrlPath = "Assets/Resources/Animation/Controllers/백마_AC.controller",
                idleClip = "retarget:백마_idle.asset",
                walkClip = "retarget:백마_walk.asset",
                gallopClip = "retarget:백마_gallop.asset",
                rearClip = "retarget:백마_rear.asset",
            },
            new HorseSpec
            {
                ctrlPath = "Assets/Resources/Animation/Controllers/적토마_AC.controller",
                idleClip = "retarget:적토마_idle.asset",
                walkClip = "retarget:적토마_walk.asset",
                gallopClip = "retarget:적토마_gallop.asset",
                rearClip = "retarget:적토마_rear.asset",
            },
            new HorseSpec
            {
                ctrlPath = "Assets/Resources/Animation/Controllers/갈색말_AC.controller",
                idleClip = "retarget:황마_idle.asset",
                walkClip = "retarget:황마_walk.asset",
                gallopClip = "retarget:황마_gallop.asset",
                rearClip = "retarget:황마_rear.asset",
            },
        };

        public static void Wire()
        {
            foreach (var spec in Specs) WireOne(spec);
            AssetDatabase.SaveAssets();
            Debug.Log("[HorseWire] ✅ 전체 배선 완료");
            EditorApplication.Exit(0);
        }

        static void WireOne(HorseSpec spec)
        {
            // 1) 클립 로드 — "retarget:<파일>" → Retarget217 보정 클립. .asset 메인 오브젝트가 단일
            //    AnimationClip이므로 LoadAssetAtPath 직로드 지원(215차 .asset 등록 선례 준용).
            AnimationClip Clip(string reference)
            {
                if (!reference.StartsWith("retarget:")) return null;
                var rpath = RetargetDir + reference.Substring(9);
                var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(rpath);
                if (c == null) Debug.LogError("[HorseWire] 보정 클립 없음: " + rpath);
                return c;
            }
            var idle = Clip(spec.idleClip);
            var walk = Clip(spec.walkClip);
            var gallop = Clip(spec.gallopClip);
            var rear = Clip(spec.rearClip);
            if (idle == null || walk == null || gallop == null || rear == null)
            {
                EditorApplication.Exit(1);
                return;
            }

            // 2) 컨트롤러 생성/로드 + Speed 파라미터 + 상태/모션 배선(멱등)
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.ctrlPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(spec.ctrlPath);
                Debug.Log("[HorseWire] 컨트롤러 신설: " + spec.ctrlPath);
            }
            var root = ctrl.layers[0].stateMachine;
            if (ctrl.parameters.All(p => p.name != "Speed"))
                ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var sIdle = Ensure(ctrl, root, "Idle", idle);
            var sWalk = Ensure(ctrl, root, "Walk", walk);
            var sGallop = Ensure(ctrl, root, "Gallop", gallop);
            var sRear = Ensure(ctrl, root, "Rear", rear);

            if (root.defaultState == null || root.defaultState.name != "Idle") root.defaultState = sIdle;

            // 3) 전이 쌍 계약(§10-4) — Idle↔Walk(0.1), Walk↔Gallop(3.0). Rear는 시스템 직접 재생(전이 없음).
            Link(root, sIdle, sWalk, AnimatorConditionMode.Greater, 0.1f);
            Link(root, sWalk, sIdle, AnimatorConditionMode.Less, 0.1f);
            Link(root, sWalk, sGallop, AnimatorConditionMode.Greater, 3f);
            Link(root, sGallop, sWalk, AnimatorConditionMode.Less, 3f);

            EditorUtility.SetDirty(ctrl);
            Debug.Log("[HorseWire] ✅ " + spec.ctrlPath + " 배선 완료");
        }

        static AnimatorState Ensure(AnimatorController ctrl, AnimatorStateMachine root, string name, Motion motion)
        {
            var st = root.states.Select(s => s.state).FirstOrDefault(s => s != null && s.name == name);
            if (st == null)
            {
                st = root.AddState(name);
                Debug.Log("[HorseWire] 상태 추가: " + name);
            }
            if (st.motion != motion)
            {
                st.motion = motion;
                Debug.Log("[HorseWire] 모션 배선: " + name + " → " + motion.name);
            }
            return st;
        }

        static void Link(AnimatorStateMachine root, AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
        {
            if (from.transitions.Any(t => t.destinationState == to)) return;   // 멱등
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.conditions = new[]
            {
                new AnimatorCondition { parameter = "Speed", mode = mode, threshold = threshold },
            };
        }
    }
}
