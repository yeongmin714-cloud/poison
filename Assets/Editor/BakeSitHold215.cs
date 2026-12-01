using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// 215차 W0: Stand_to_Sit_Transition_M.fbx 종료 프레임을 상수 커브로 고정한
// SitHold 정지 포즈 클립을 .asset 으로 베이크한다. 신규 파일 추가 전용 (기존 파일 수정 없음).
public static class BakeSitHold215
{
    const string SourceFbx = "Assets/Animations/MeshyUser/Stand_to_Sit_Transition_M.fbx";
    const string OutputPath = "Assets/Animations/MeshyUser/SitHoldLoop215.asset";

    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== SitHold215 Bake Report ===");
        sb.AppendLine("UTC: " + DateTime.UtcNow.ToString("o"));
        sb.AppendLine("UnityVersion: " + Application.unityVersion);
        string marker = "ERROR";

        try
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(SourceFbx);
            var clips = all.Where(a => a is AnimationClip).Cast<AnimationClip>()
                           .Where(c => c != null && !c.name.StartsWith("__preview"))
                           .ToArray();
            sb.AppendLine("SourceFbx: " + SourceFbx);
            sb.AppendLine("ClipCount: " + clips.Length);
            foreach (var c in clips)
                sb.AppendLine("  clip: " + c.name + " len=" + c.length.ToString("F4")
                              + " fps=" + c.frameRate + " legacy=" + c.legacy);
            if (clips.Length == 0)
                throw new Exception("No AnimationClip found in source FBX");

            var src = clips.OrderByDescending(c => c.length).First();
            sb.AppendLine("PickedClip: " + src.name + " length=" + src.length.ToString("F4"));

            var bindings = AnimationUtility.GetCurveBindings(src);
            var objBindings = AnimationUtility.GetObjectReferenceCurveBindings(src);
            sb.AppendLine("SourceFloatBindings: " + bindings.Length);
            sb.AppendLine("SourceObjectRefBindings: " + objBindings.Length);
            if (bindings.Length + objBindings.Length == 0)
                throw new Exception("Source has zero curve bindings");

            float t = Mathf.Max(0f, src.length - 0.001f);
            sb.AppendLine("SampleTime: " + t.ToString("F4"));

            var outClip = new AnimationClip();
            outClip.frameRate = src.frameRate;
            int setFloat = 0, setObj = 0, skipped = 0;

            foreach (var b in bindings)
            {
                try
                {
                    var curve = AnimationUtility.GetEditorCurve(src, b);
                    if (curve == null) { skipped++; continue; }
                    float v = curve.length > 0 ? curve.Evaluate(t) : 0f;
                    AnimationUtility.SetEditorCurve(outClip, b, AnimationCurve.Constant(0f, 1f, v));
                    setFloat++;
                }
                catch (Exception e)
                {
                    skipped++;
                    sb.AppendLine("  SKIP float " + b.path + "|" + b.propertyName + " : " + e.Message);
                }
            }

            foreach (var b in objBindings)
            {
                try
                {
                    var keys = AnimationUtility.GetObjectReferenceCurve(src, b);
                    if (keys == null || keys.Length == 0) { skipped++; continue; }
                    var last = keys[keys.Length - 1];
                    var constant = new[]
                    {
                        new ObjectReferenceKeyframe { time = 0f, value = last.value },
                        new ObjectReferenceKeyframe { time = 1f, value = last.value }
                    };
                    AnimationUtility.SetObjectReferenceCurve(outClip, b, constant);
                    setObj++;
                }
                catch (Exception e)
                {
                    skipped++;
                    sb.AppendLine("  SKIP objref " + b.path + "|" + b.propertyName + " : " + e.Message);
                }
            }

            sb.AppendLine("OutFloatCurves: " + setFloat);
            sb.AppendLine("OutObjectRefCurves: " + setObj);
            sb.AppendLine("Skipped: " + skipped);

            // 폴백 규칙: 복사된 커브가 0개이거나 일부라도 스킵(= Humanoid 머슬 커브 문제 등)이면
            // pose가 불완전해지므로 .asset 생성을 포기하고 FALLBACK_SIT_LIE_BED 마커만 기록.
            if (setFloat + setObj == 0 || skipped > 0 || setFloat + setObj != bindings.Length + objBindings.Length)
                throw new Exception("Incomplete curve copy (set=" + setFloat + "+" + setObj +
                                    " source=" + bindings.Length + "+" + objBindings.Length +
                                    " skipped=" + skipped + ") -> FALLBACK_SIT_LIE_BED");

            var settings = AnimationUtility.GetAnimationClipSettings(outClip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(outClip, settings);

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(OutputPath) != null)
                AssetDatabase.DeleteAsset(OutputPath);
            AssetDatabase.CreateAsset(outClip, OutputPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputPath);
            if (saved == null)
                throw new Exception("Saved asset failed to load back");
            var outBindings = AnimationUtility.GetCurveBindings(saved);
            var outObj = AnimationUtility.GetObjectReferenceCurveBindings(saved);
            sb.AppendLine("SavedAsset: " + OutputPath);
            sb.AppendLine("VerifyFloatBindings: " + outBindings.Length + " (source " + bindings.Length + ")");
            sb.AppendLine("VerifyObjectRefBindings: " + outObj.Length + " (source " + objBindings.Length + ")");
            sb.AppendLine("LoopTime: " + AnimationUtility.GetAnimationClipSettings(saved).loopTime);
            sb.AppendLine("SavedLength: " + saved.length.ToString("F4"));

            if (outBindings.Length != bindings.Length || outObj.Length != objBindings.Length)
                throw new Exception("Verification mismatch after save");
            sb.AppendLine("RESULT: DONE");
            marker = "DONE";
        }
        catch (Exception ex)
        {
            sb.AppendLine("EXCEPTION: " + ex.GetType().Name + ": " + ex.Message);
            sb.AppendLine(ex.StackTrace);
            sb.AppendLine("RESULT: FALLBACK_SIT_LIE_BED");
            marker = "FALLBACK_SIT_LIE_BED";
            // 부분 생성된 asset이 있다면 제거 (폴백 시 .asset 생성 포기)
            try
            {
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(OutputPath) != null)
                {
                    AssetDatabase.DeleteAsset(OutputPath);
                    AssetDatabase.SaveAssets();
                    sb.AppendLine("PartialAssetDeleted: " + OutputPath);
                }
            }
            catch (Exception e2)
            {
                sb.AppendLine("CleanupError: " + e2.Message);
            }
        }

        sb.AppendLine("MARKER: " + marker);

        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestOutput", "sithold_bake_215"));
        Directory.CreateDirectory(outDir);
        string reportPath = Path.Combine(outDir, "report.txt");
        File.WriteAllText(reportPath, sb.ToString());
        File.WriteAllText(Path.Combine(outDir, "marker.txt"), marker);
        File.WriteAllText(Path.Combine(outDir, marker), "written " + DateTime.UtcNow.ToString("o"));

        Debug.Log("[SIT215] REPORT " + reportPath.Replace('\\', '/'));
        Debug.Log("[SIT215] MARKER " + marker);
        Debug.Log("[SIT215] REPORT-BEGIN\n" + sb.ToString() + "\n[SIT215] REPORT-END");

        if (marker == "ERROR")
            throw new Exception("SitHold215 bake failed unexpectedly");
    }
}
