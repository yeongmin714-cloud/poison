// [626차 진단 프로브] Test_11 통일 존 몬스터 클립 포즈 감사 — 다리 꼬임/착지 이상 원인 수치화.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe626ClipPoseAudit.Run -logFile TestOutput/probe626.log
// 방법: EditMode AnimationMode 샘플링(Unity 6 = StartAnimationMode 선행 필수) — 게임 스폰 경로와 동일한
//       ModelAnimatorAssigner+ApplyControllerHint 배선으로 GLB를 세운 뒤, 컨트롤러 실제 배선 클립을
//       프레임별 샘플링해 ①루트 본 월드 Y(루트모션 적용 여부·부양) ②스켈레톤 최저 관절 Y(발 접지)를 측정.
//       게임 코드 수정 0건 — 진단 전용 산출물(TestOutput/probe626_report.txt).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectName.Systems.Animation;

public static class Probe626ClipPoseAudit
{
    // [626차] 컨트롤러 실배선 클립 원장(컨트롤러 YAML guid 역조회 결과 — 2026-12-25 실측).
    // [628차] manticore/rabbit 전 상태·swamp_croc 전 상태·griffin run → 628 규약 클립 갱신(Run628 컨트롤러 재배선 동기).
    // [629차] 교차 차용 3종 idle/walk/run(salamander는 run만)·wolf idle → 629 자기소유 클립 갱신(Run629 재배선 동기).
    // 형식: defId → (상태, 에셋경로). FBX는 LoadAllAssetsAtPath로 내장 Take를 회수한다.
    static readonly Dictionary<string, (string state, string path)[]> Wired =
        new Dictionary<string, (string, string)[]>
    {
        ["wolf"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Baby_Wolf629_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander627_Run.asset") },
        ["electric_porcupine"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Run.asset") },
        ["fire_lizard"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Run.asset") },
        ["boar"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Baby_Boar627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Baby_Boar627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Baby_Boar627_Run.asset") },
        ["deer"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Baby_Fawn627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Baby_Fawn627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Baby_Fawn627_Run.asset") },
        ["manticore"]          = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/Baby_Manticore628_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Baby_Manticore628_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Baby_Manticore628_Run.asset") },
        ["rabbit"]             = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/Fantasy_Rabbit628_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Fantasy_Rabbit628_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Fantasy_Rabbit628_Run.asset") },
        ["banshee"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Spectral_Banshee627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Spectral_Banshee627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Spectral_Banshee627_Run.asset") },
        ["minotaur"]           = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/ArmoredMinotaur627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/ArmoredMinotaur627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/ArmoredMinotaur627_Run.asset") },
        ["stone_golem"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Mossy_Stone_Golem627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Mossy_Stone_Golem627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Mossy_Stone_Golem627_Run.asset") },
        ["shadow_assassin"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Shadow_Assassin627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Shadow_Assassin627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Shadow_Assassin627_Run.asset") },
        ["wild_troll"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Wild_Troll627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Wild_Troll627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Wild_Troll627_Run.asset") },
        ["ogre"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Swamp_Ogre627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Swamp_Ogre627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Swamp_Ogre627_Run.asset") },
        ["forest_spirit"]                = new[] {
                                          ("idle", "Assets/Resources/Animation/MonsterClips/Wooden_Forest_Spirit627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Wooden_Forest_Spirit627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Wooden_Forest_Spirit627_Run.asset") },
        ["salamander"]         = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander627_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander627_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander629_Run.asset") },
        ["griffin"]            = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/Brown_Griffin_cat_idle_1.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Brown_Griffin_dog_walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Brown_Griffin628_Run.asset") },
        ["swamp_croc"]         = new[] { ("idle", "Assets/Resources/Animation/MonsterClips/Swamp_Alligator628_Idle.asset"),
                                          ("walk", "Assets/Resources/Animation/MonsterClips/Swamp_Alligator628_Walk.asset"),
                                          ("run",  "Assets/Resources/Animation/MonsterClips/Swamp_Alligator628_Run.asset") },
    };

    const string ReportPath = "TestOutput/probe626_report.txt";
    const int SamplesPerClip = 8;

    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe626 클립 포즈 감사 ({System.DateTime.Now:yyyy-MM-dd HH:mm}) — 샘플/클립={SamplesPerClip} ===");

        var paths = MonsterClipAnimator.DefIdToSpawnModelPath;
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var kv in paths)
            {
                string defId = kv.Key;
                if (!Wired.TryGetValue(defId, out var states))
                {
                    sb.AppendLine($"{defId}: 배선 원장 미포함 — 스킵");
                    continue;
                }
                var prefab = Resources.Load<GameObject>("Models/UserProvided/" + kv.Value);
                if (prefab == null) { sb.AppendLine($"{defId}: GLB 미로드 {kv.Value}"); continue; }

                var go = (GameObject)Object.Instantiate(prefab);
                go.name = "Audit_" + defId;
                try
                {
                    var assigner = go.GetComponent<ModelAnimatorAssigner>();
                    if (assigner == null) assigner = go.AddComponent<ModelAnimatorAssigner>();
                    if (MonsterClipAnimator.TryGetControllerHint(defId, out var hint))
                        assigner.ApplyControllerHint(hint);

                    // 스켈레톤 루트 노드(Root/bone_0) 하위 관절만 계측 대상(메시 정적 노드 배제)
                    Transform skelRoot = null;
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        string n = t.name;
                        if (n == "Root" || n == "bone_0") { skelRoot = t; break; }
                    }
                    if (skelRoot == null) { sb.AppendLine($"{defId}: 스켈레톤 루트(Root/bone_0) 미발견"); continue; }
                    var joints = skelRoot.GetComponentsInChildren<Transform>(true).ToList();

                    float bindJointMin = joints.Min(t => t.position.y);
                    float bindRootY = skelRoot.position.y;

                    sb.AppendLine($"--- {defId} ({kv.Value}) joints={joints.Count} bind: jointMinY={bindJointMin:F3} rootY={bindRootY:F3} ---");
                    foreach (var (state, path) in states)
                    {
                        AnimationClip clip = null;
                        if (path.EndsWith(".fbx"))
                        {
                            clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault();
                        }
                        else
                        {
                            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                        }
                        if (clip == null) { sb.AppendLine($"  [{state}] 클립 미로드: {path}"); continue; }

                        float jmin = float.MaxValue, jmax = float.MinValue;
                        float rmin = float.MaxValue, rmax = float.MinValue;
                        for (int s = 0; s < SamplesPerClip; s++)
                        {
                            float t = (s + 0.5f) / SamplesPerClip * clip.length;
                            AnimationMode.SampleAnimationClip(go, clip, t);
                            float jy = joints.Min(x => x.position.y);
                            if (jy < jmin) jmin = jy;
                            if (jy > jmax) jmax = jy;
                            float ry = skelRoot.position.y;
                            if (ry < rmin) rmin = ry;
                            if (ry > rmax) rmax = ry;
                        }
                        // 부양 = (샘플 최저 관절 Y) − (바인드 최저 관절 Y). +면 바인드 접지선보다 높게 떠 있음.
                        float lift = jmin - bindJointMin;
                        string liftTag = lift > 0.04f ? " ⚠부양" : (lift < -0.04f ? " ⚠매몰" : "");
                        bool rootMoves = (rmax - rmin) > 0.02f;
                        sb.AppendLine($"  [{state}] {System.IO.Path.GetFileName(path)} len={clip.length:F2}s jointY {jmin:F3}~{jmax:F3} lift={lift:+0.000;-0.000}{liftTag} rootY {rmin:F3}~{rmax:F3} rootMotion={rootMoves}");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }
        finally
        {
            AnimationMode.EndSampling();
            AnimationMode.StopAnimationMode();
        }

        sb.AppendLine("=== 종료 ===");
        var dir = Path.GetDirectoryName(ReportPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-626] 리포트 기록: " + ReportPath);
        EditorApplication.Exit(0);
    }
}
