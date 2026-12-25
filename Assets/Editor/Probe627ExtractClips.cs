// [627차 — 클립 규약 수리] VARCO animated-mesh GLB 내장 클립 추출 → 독립 .asset 저장 (범용판).
// 근거: 626차 진단 — 276차 FBX 규약 클립은 GLB 리그와 바인드 규약 불일치(다리 접힘·부양·피부 꼬임).
//       623차 선례(GLB 내장 클립 = 규약 정합)를 276차 계정에 이미 과금된 animated-mesh GLB에 일반 적용.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe627ExtractClips.Run -logFile TestOutput/probe627_extract.log
// 산출: Assets/Resources/Animation/MonsterClips/{Model}627_{State}.asset + TestOutput/probe627_extract_report.txt
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class Probe627ExtractClips
{
    // 컨트롤러명(=GLB 디렉터명 접두) → 레거시 클립 접두(루프 플래그 원장 소스)
    static readonly (string dirModel, string legacyPrefix)[] Models =
    {
        ("Armored_Minotaur", "ArmoredMinotaur"),
        ("Shadow_Assassin", "ShadowAssassin"),
        ("Spectral_Banshee", "SpectralBanshee"),
        ("Wooden_Forest_Spirit", "WoodenForestSpirit"),
        ("Mossy_Stone_Golem", "MossyStoneGolem"),
        ("Wild_Troll", "WildTroll"),
        ("Swamp_Ogre", "SwampOgre"),
        ("Baby_Boar", "BabyBoar"),
        ("Baby_Fawn", "BabyFawn"),
        ("Fiery_Baby_Salamander", "FieryBabySalamander"),
    };

    const string RawRoot = "Assets/VARCOMonsterModels_Raw";
    const string ReportPath = "TestOutput/probe627_extract_report.txt";
    const string OutDir = "Assets/Resources/Animation/MonsterClips";

    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe627 클립 추출(범용) ({System.DateTime.Now:HH:mm:ss}) ===");
        Directory.CreateDirectory(OutDir);

        foreach (var (dirModel, legacyPrefix) in Models)
        {
            string dir = $"{RawRoot}/{dirModel}627";
            if (!Directory.Exists(dir)) continue;
            foreach (var glb in Directory.GetFiles(dir, "*.glb"))
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(glb).OfType<AnimationClip>().ToList();
                if (clips.Count == 0) { sb.AppendLine($"[미로드] {glb} — 내장 AnimationClip 0건"); continue; }
                var src = clips[0];

                // {Model}627_{State}.glb → {Model}627_{State}.asset
                string state = Path.GetFileNameWithoutExtension(glb);
                string outPath = $"{OutDir}/{state}.asset";
                var clone = Object.Instantiate(src);
                clone.name = state;

                // 루프 플래그 = 구 클립(레거시)과 동일 유지 — 재배선은 규약/포즈만 교체, 재생 의미론 무변경.
                //  근거: PhaseE 계약 "Idle만 루프, 나머지 1회성" + walk/jog .fbx 실측 플래그 보존.
                //  ⚠ 4족의 RAW FBX명은 휴머노이드 walk_looping/jog_looping과 다르다(626차 배선 원장 실측).
                string sem = state.Substring(state.LastIndexOf('_') + 1);
                string legacy;
                if (sem == "Walk" || sem == "Run" || sem == "Attack")
                {
                    (string w, string r, string a) fbx = dirModel switch
                    {
                        "Baby_Boar"             => ("BabyBoar_deer_walk.fbx", "BabyBoar_deer_gallop_left_lead.fbx", null),
                        "Baby_Fawn"             => ("BabyFawn_deer_walk.fbx", "BabyFawn_deer_gallop_left_lead.fbx", null),
                        "Fiery_Baby_Salamander" => ("FierySalamander_dog_walk.fbx", "FierySalamander_dog_gallop_left_lead.fbx", null),
                        _                       => ($"{legacyPrefix}_walk_looping.fbx", $"{legacyPrefix}_jog_looping.fbx", $"{legacyPrefix}_attack100.fbx"),
                    };
                    legacy = sem switch
                    {
                        "Walk"   => fbx.w != null ? $"Assets/VARCOMonsterAnims_Raw/{fbx.w}" : null,
                        "Run"    => fbx.r != null ? $"Assets/VARCOMonsterAnims_Raw/{fbx.r}" : null,
                        _        => fbx.a != null ? $"Assets/VARCOMonsterAnims_Raw/{fbx.a}" : null,
                    };
                }
                else
                {
                    legacy = $"{OutDir}/{legacyPrefix}_{sem}.asset";
                }
                var legacyClips = string.IsNullOrEmpty(legacy)
                    ? new List<AnimationClip>()
                    : AssetDatabase.LoadAllAssetsAtPath(legacy).OfType<AnimationClip>().ToList();
                if (legacyClips.Count > 0)
                {
                    // CS0200 — AnimationClip.isLooping 읽기전용(Motion) → AnimationClipSettings.loopTime 경로.
                    var settings = AnimationUtility.GetAnimationClipSettings(clone);
                    settings.loopTime = legacyClips[0].isLooping;
                    AnimationUtility.SetAnimationClipSettings(clone, settings);
                }
                else if (sem == "Idle")
                {
                    // Idle 루프 계약(§2 — Idle만 루프) 폴백: 레거시 부재 시에도 루프 보장.
                    var settings = AnimationUtility.GetAnimationClipSettings(clone);
                    settings.loopTime = true;
                    AnimationUtility.SetAnimationClipSettings(clone, settings);
                }

                AssetDatabase.CreateAsset(clone, outPath);

                var bindings = AnimationUtility.GetCurveBindings(clone);
                float ryMin = float.MaxValue, ryMax = float.MinValue;
                foreach (var b in bindings)
                {
                    if (b.path != "Root" || b.propertyName != "m_LocalPosition.y") continue;
                    var curve = AnimationUtility.GetEditorCurve(clone, b);
                    if (curve == null || curve.keys.Length == 0) continue;
                    foreach (var k in curve.keys) { ryMin = Mathf.Min(ryMin, k.value); ryMax = Mathf.Max(ryMax, k.value); }
                }
                string loopLabel = legacyClips.Count > 0 ? legacyClips[0].isLooping.ToString()
                                 : (sem == "Idle" ? "true(fallback)" : "-");
                sb.AppendLine($"[추출] {state}.asset ← {Path.GetFileName(glb)} len={clone.length:F2}s bindings={bindings.Length} rootY={(ryMin <= ryMax ? $"{ryMin:F2}~{ryMax:F2}" : "-")} loop={loopLabel}");
            }
        }

        AssetDatabase.SaveAssets();
        sb.AppendLine("=== 종료 ===");
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-627-EXTRACT] 완료 — " + ReportPath);
        EditorApplication.Exit(0);
    }
}
