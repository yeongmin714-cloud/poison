using UnityEditor;
using UnityEngine;
using System.IO;

// 진단전용·에디터전용 배치 프로브 — [616차 T0.1] VARCO 롤클립 4종 임포트 유효성 실측
// 각 FBX의 AnimationClip 수·커브 바인딩 수·길이를 산출해 클립 재생 가능성 판정 근거로 삼는다.
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod ProbeRollClips616.Run -logFile C:\temp\probe_roll616.log
public static class ProbeRollClips616
{
    static readonly string[] FbxPaths =
    {
        "Assets/VARCOCombatClips/forward_roll09_57e0b6c0.fbx",
        "Assets/VARCOCombatClips/backward_roll04_7ab6ff04.fbx",
        "Assets/VARCOCombatClips/left_roll02_ac8e7f6c.fbx",
        "Assets/VARCOCombatClips/right_roll_e968ae4c.fbx",
        "Assets/Animations/MeshyUser/Weapon_Combo_2.fbx"   // [616차 T1.2 참고] 검 콤보 클립 스윙 구조 참고용
    };

    public static void Run()
    {
        foreach (string path in FbxPaths)
        {
            if (!File.Exists(Path.Combine("..", "..", path).Replace("\\..\\..\\", "")) &&
                !AssetDatabase.LoadMainAssetAtPath(path))
            {
                Debug.Log($"[ProbeRoll616] MISSING {path}");
                continue;
            }
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            int clipCount = 0;
            foreach (Object asset in assets)
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip == null) continue;
                clipCount++;
                int bindings = AnimationUtility.GetCurveBindings(clip).Length;
                Debug.Log($"[ProbeRoll616] {Path.GetFileName(path)} clip='{clip.name}' len={clip.length:F2}s bindings={bindings}");
            }
            if (clipCount == 0)
                Debug.Log($"[ProbeRoll616] {Path.GetFileName(path)} NO-CLIPS (임포트 무효 — 상태 재생 불능 근거)");
        }
        EditorApplication.Exit(0);
    }
}
