using UnityEditor;
using UnityEngine;
using System.IO;
using System.Text;

// 진단전용·에디터전용 배치 프로브 — [616차 T0.1b] VARCO 롤클립의 실제 모션 활성 구간 측정
// 0.5초 빈별로 Hips 계열 바인딩 커브의 |Δ값|을 누산해 "구르기 동작이 클립의 어디에 있는지" 프로파일 산출.
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod ProbeRollTiming616.Run -logFile C:\temp\probe_rolltiming616.log
public static class ProbeRollTiming616
{
    static readonly string[] FbxPaths =
    {
        "Assets/VARCOCombatClips/forward_roll09_57e0b6c0.fbx",
        "Assets/VARCOCombatClips/backward_roll04_7ab6ff04.fbx",
        "Assets/VARCOCombatClips/left_roll02_ac8e7f6c.fbx",
        "Assets/VARCOCombatClips/right_roll_e968ae4c.fbx",
        "Assets/Animations/MeshyUser/Weapon_Combo_2.fbx"   // [T1.2] 스윙 분포 대조
    };

    static int _pathDump;

    public static void Run()
    {
        foreach (string path in FbxPaths)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            AnimationClip clip = null;
            foreach (Object asset in assets)
            {
                if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) { clip = c; break; }
            }
            if (clip == null) { Debug.Log($"[ProbeRollTiming616] {path} 클립 없음"); continue; }

            int bins = Mathf.Max(1, Mathf.CeilToInt(clip.length / 0.5f));
            float[] rotEnergy = new float[bins];
            float[] posEnergy = new float[bins];
            int hipsBindings = 0;

            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                bool isRot = binding.propertyName.StartsWith("m_LocalRotation") || binding.propertyName.StartsWith("RootQ");
                bool isPos = binding.propertyName.StartsWith("m_LocalPosition") || binding.propertyName.StartsWith("RootT");
                if (!isRot && !isPos) continue;
                if (isRot) hipsBindings++;
                if (_pathDump < 25)
                {
                    Debug.Log($"[ProbeRollTiming616-BIND] {Path.GetFileName(path)} path='{binding.path}' prop='{binding.propertyName}'");
                    _pathDump++;
                }

                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.keys.Length < 2) continue;

                var keys = curve.keys;
                float prev = keys[0].value;
                for (int i = 1; i < keys.Length; i++)
                {
                    float d = Mathf.Abs(keys[i].value - prev);
                    prev = keys[i].value;
                    int b = Mathf.Clamp((int)(keys[i].time / 0.5f), 0, bins - 1);
                    if (isRot) rotEnergy[b] += d; else posEnergy[b] += d;
                }
            }

            StringBuilder rp = new StringBuilder();
            StringBuilder pp = new StringBuilder();
            for (int i = 0; i < bins; i++)
            {
                rp.Append(rotEnergy[i].ToString("F2")).Append(',');
                pp.Append(posEnergy[i].ToString("F2")).Append(',');
            }
            Debug.Log($"[ProbeRollTiming616] {Path.GetFileName(path)} len={clip.length:F2}s hipsRotBindings={hipsBindings}\n  rot(0.5s)=[{rp}]\n  pos(0.5s)=[{pp}]");
        }
        EditorApplication.Exit(0);
    }
}
