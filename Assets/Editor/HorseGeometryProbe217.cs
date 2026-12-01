using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

// [217차 P0] 리그 지오메트리 대조 — 소스 FBX(Assets/Animations/말/황마 대기.fbx)와 GLB 3품종(Resources/Models/UserProvided/말/{백마,적토마,황마})의
// 본 이름별 localPosition 벡터·그 길이 매칭 테이블 산출 → 리타깃 알고리즘 분기 확정(BRANCH_A 시퀀셜 정렬 / BRANCH_B 포지션 솔버).
// 판정 규칙: ±2cm 동치 본수 ≥ 30/40 → BRANCH_A(시퀀셜 정렬), 아니면 BRANCH_B(포지션 솔버).
// 추가: 소스 FBX 렌더러 bounds vs GLB 바인드 bounds 크기 비교(전체 스케일 비율).
// 게임 코드와 무관한 독립 프로브. 배치: -executeMethod HorseGeometryProbe217.Run -quit -batchmode
// 산출: TestOutput/retarget217/geometry_report.txt + geometry.json + DONE_GEOMETRY
public static class HorseGeometryProbe217
{
    const string OutDir = "TestOutput/retarget217";
    const string SrcFbx = "Assets/Animations/말/황마 대기.fbx";
    const string GlbRes = "Models/UserProvided/말/";
    static readonly string[] GlbBreeds = { "백마", "적토마", "황마" };
    const double EqCm = 2.0; // ±2cm 동치 기준
    const int EqNeed = 30;   // 동치 본수 임계 (≥30/40 → BRANCH_A)

    sealed class BoneRec
    {
        public string Name; public string Path;
        public Vector3 Pos; public float Len;
    }

    sealed class Rig
    {
        public string Tag;
        public Dictionary<string, BoneRec> Bones = new Dictionary<string, BoneRec>(); // 이름 → 첫 등장
        public Bounds Bounds; public bool HasBounds;
    }

    sealed class Row
    {
        public string Name;
        public float FbxLen; public Vector3 FbxPos;
        public float BaekLen; public Vector3 BaekPos; public bool HasBaek;
        public float JeokLen; public bool HasJeok;
        public float HwangLen; public bool HasHwang;
        public float DiffCm;          // FBX − GLB(백마)
        public float Glb3MaxDiffCm;   // 3품종 GLB 간 최대 편차
        public bool Glb3Consistent;   // 3품종 GLB 간 ≤0.2cm
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var json = new StringBuilder();
        try
        {
            bool ok = Exec(sb, json);
            sb.AppendLine("STATUS=" + (ok ? "OK" : "PARTIAL"));
            sb.AppendLine("DONE_GEOMETRY");
            var enc = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(OutDir, "geometry_report.txt"), sb.ToString(), enc);
            File.WriteAllText(Path.Combine(OutDir, "geometry.json"), json.ToString(), enc);
            File.WriteAllText(Path.Combine(OutDir, "DONE_GEOMETRY"),
                "DONE_GEOMETRY " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " status=" + (ok ? "OK" : "PARTIAL"));
            Debug.Log("[HorseGeometryProbe217] report written ok=" + ok);
        }
        catch (Exception e)
        {
            sb.AppendLine("STATUS=ERROR");
            sb.AppendLine("EXCEPTION: " + e);
            File.WriteAllText(Path.Combine(OutDir, "geometry_report.txt"), sb.ToString(), new UTF8Encoding(false));
            Debug.LogError("[HorseGeometryProbe217] failed: " + e);
        }
    }

    static Rig Capture(string tag, GameObject go)
    {
        var r = new Rig { Tag = tag };
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            if (r.Bones.ContainsKey(t.name)) continue; // 중복 이름은 첫 등장 우선(214 선례)
            r.Bones[t.name] = new BoneRec { Name = t.name, Path = BuildPath(t), Pos = t.localPosition, Len = t.localPosition.magnitude };
        }
        foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.HasBounds) { r.Bounds = rend.bounds; r.HasBounds = true; }
            else r.Bounds.Encapsulate(rend.bounds);
        }
        return r;
    }

    static string BuildPath(Transform t)
    {
        var b = new StringBuilder(t.name);
        var p = t.parent;
        while (p != null) { b.Insert(0, p.name + "/"); p = p.parent; }
        return b.ToString();
    }

    static bool Exec(StringBuilder sb, StringBuilder json)
    {
        // 1) 소스 FBX
        var srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        if (srcFbx == null) throw new Exception("FBX load fail: " + SrcFbx);
        var fbxGo = UnityEngine.Object.Instantiate(srcFbx);
        fbxGo.name = "GP217_FBX_src";
        var fbx = Capture("FBX_src(황마 대기)", fbxGo);

        // 2) 대상 GLB 3품종
        var glbs = new List<Rig>();
        foreach (var b in GlbBreeds)
        {
            var pf = Resources.Load<GameObject>(GlbRes + b);
            if (pf == null) throw new Exception("GLB load fail: " + GlbRes + b);
            var go = UnityEngine.Object.Instantiate(pf);
            go.name = "GP217_GLB_" + b;
            glbs.Add(Capture("GLB_" + b, go));
        }
        var baek = glbs[0];

        sb.AppendLine("== [0] RIG COUNTS ==");
        sb.AppendLine(Fmt("  {0}: transforms={1}", fbx.Tag, fbx.Bones.Count));
        foreach (var g in glbs) sb.AppendLine(Fmt("  {0}: transforms={1}", g.Tag, g.Bones.Count));

        // 3) bounds 비교
        sb.AppendLine("== [1] BOUNDS (renderer world bounds, identity instantiate) ==");
        sb.AppendLine("  FBX  size=" + V3(fbx.Bounds.size) + (fbx.HasBounds ? "" : "  (NO RENDERER)"));
        foreach (var g in glbs) sb.AppendLine("  " + g.Tag + " size=" + V3(g.Bounds.size) + (g.HasBounds ? "" : "  (NO RENDERER)"));
        float fbxMax = MaxDim(fbx.Bounds.size);
        var ratioAxis = new float[3];
        for (int i = 0; i < 3; i++) ratioAxis[i] = fbxMax > 0f ? glbs[0].Bounds.size[i] / fbx.Bounds.size[i] : float.NaN;
        float ratioMax = fbxMax > 0f ? MaxDim(glbs[0].Bounds.size) / fbxMax : float.NaN;
        double geo = 1.0;
        for (int i = 0; i < 3; i++) geo *= double.IsNaN(ratioAxis[i]) ? 1.0 : ratioAxis[i];
        geo = Math.Pow(geo, 1.0 / 3.0);
        sb.AppendLine("  scale ratio GLB(백마)/FBX: per-axis=(" + F(ratioAxis[0]) + ", " + F(ratioAxis[1]) + ", " + F(ratioAxis[2]) + ")"
            + "  maxdim=" + F(ratioMax) + "  geomean=" + geo.ToString("F4", CultureInfo.InvariantCulture));

        // 4) 본 매칭 테이블
        var matched = fbx.Bones.Keys.Where(k => baek.Bones.ContainsKey(k)).ToList();
        var fbxOnly = fbx.Bones.Keys.Where(k => !baek.Bones.ContainsKey(k)).ToList();
        var glbOnly = baek.Bones.Keys.Where(k => !fbx.Bones.ContainsKey(k)).ToList();

        var rows = new List<Row>();
        foreach (var n in matched)
        {
            var f = fbx.Bones[n]; var b = baek.Bones[n];
            var row = new Row { Name = n, FbxLen = f.Len, FbxPos = f.Pos, BaekLen = b.Len, BaekPos = b.Pos, HasBaek = true };
            row.DiffCm = (f.Len - b.Len) * 100f;

            BoneRec jeok;
            if (glbs[1].Bones.TryGetValue(n, out jeok)) { row.JeokLen = jeok.Len; row.HasJeok = true; }
            BoneRec hwang;
            if (glbs[2].Bones.TryGetValue(n, out hwang)) { row.HwangLen = hwang.Len; row.HasHwang = true; }

            var lens = new List<float>();
            if (row.HasBaek) lens.Add(row.BaekLen);
            if (row.HasJeok) lens.Add(row.JeokLen);
            if (row.HasHwang) lens.Add(row.HwangLen);
            if (lens.Count >= 2)
            {
                row.Glb3MaxDiffCm = (lens.Max() - lens.Min()) * 100f;
                row.Glb3Consistent = row.Glb3MaxDiffCm <= 0.2f;
            }
            rows.Add(row);
        }
        var sorted = rows.OrderByDescending(r => Math.Abs(r.DiffCm)).ToList();

        sb.AppendLine("== [2] BONE OFFSET LENGTH TABLE — TOP 15 by |diff(cm)| desc (FBX vs GLB백마) ==");
        sb.AppendLine(Fmt("  {0,-24} {1,10} {2,10} {3,9} {4,10} {5,9}", "bone", "fbx_len", "glb_len", "diff_cm", "glb3_dcm", "glb3_eq"));
        int shown = 0;
        foreach (var r in sorted)
        {
            if (shown >= 15) break;
            sb.AppendLine(Fmt("  {0,-24} {1,10} {2,10} {3,9} {4,10} {5,9}",
                r.Name, F(r.FbxLen), F(r.BaekLen), F2(r.DiffCm),
                r.HasJeok || r.HasHwang ? F2(r.Glb3MaxDiffCm) : "-",
                r.HasJeok || r.HasHwang ? (r.Glb3Consistent ? "OK" : "DIFF") : "-"));
            shown++;
        }

        // 5) 통계
        var abs = rows.Select(r => Math.Abs((double)r.DiffCm)).ToList();
        double avg = abs.Count > 0 ? abs.Average() : 0.0;
        int eq2 = abs.Count(v => v <= EqCm);
        int eq1 = abs.Count(v => v <= 1.0);
        int eq05 = abs.Count(v => v <= 0.5);
        var worst = sorted.FirstOrDefault();
        int glb3Ok = rows.Count(r => r.HasJeok || r.HasHwang ? r.Glb3Consistent : false);
        int glb3Cmp = rows.Count(r => r.HasJeok || r.HasHwang);
        int glb3Eq2 = rows.Count(r => (r.HasJeok || r.HasHwang) && r.Glb3MaxDiffCm <= EqCm);

        sb.AppendLine("== [3] STATS ==");
        sb.AppendLine(Fmt("  matched={0}  fbx_only={1}  glb_only={2}", rows.Count, fbxOnly.Count, glbOnly.Count));
        sb.AppendLine(Fmt("  avg|diff|={0}cm  eq(<=0.5cm)={1}  eq(<=1cm)={2}  eq(<=2cm)={3}", avg.ToString("F2", CultureInfo.InvariantCulture), eq05, eq1, eq2));
        if (worst != null) sb.AppendLine(Fmt("  max|diff|={0}cm @ {1}", F2(Math.Abs(worst.DiffCm)), worst.Name));
        sb.AppendLine(Fmt("  GLB 3품종 간 일치(<=0.2cm): {0}/{1}본  (<=2cm: {2}/{1}본)", glb3Ok, glb3Cmp, glb3Eq2));
        sb.AppendLine("  fbx_only bones: " + (fbxOnly.Count > 0 ? string.Join(", ", fbxOnly) : "(none)"));
        sb.AppendLine("  glb_only bones: " + (glbOnly.Count > 0 ? string.Join(", ", glbOnly) : "(none)"));

        // 6) 판정
        bool branchA = eq2 >= EqNeed;
        sb.AppendLine("== [4] VERDICT ==");
        sb.AppendLine(Fmt("  ±2cm 동치 본수 = {0} / matched {1}  (기준: ≥{2}/40)", eq2, rows.Count, EqNeed));
        sb.AppendLine(branchA
            ? "  → BRANCH_A(시퀀셜 정렬) — 길이 동치 우세, 시퀀셜 방향정렬 리타깃(경량) 채택"
            : "  → BRANCH_B(포지션 솔버) — 길이 상이, 포지션 구동 솔버 채택");
        sb.AppendLine("  VERDICT=" + (branchA ? "BRANCH_A(시퀀셜 정렬)" : "BRANCH_B(포지션 솔버)"));

        // 7) FULL DUMP (기록 요건: 이름별 localPosition 벡터 + 길이)
        sb.AppendLine("== [5] FULL DUMP — all transforms: name | localPos | len ==");
        DumpRig(sb, fbx);
        foreach (var g in glbs) DumpRig(sb, g);

        // 8) JSON
        BuildJson(json, fbx, glbs, sorted, rows, fbxOnly, glbOnly, ratioAxis, ratioMax, avg, eq2, eq1, eq05, glb3Ok, glb3Cmp, glb3Eq2, branchA);
        return true;
    }

    static void DumpRig(StringBuilder sb, Rig r)
    {
        sb.AppendLine("  -- " + r.Tag + " (" + r.Bones.Count + " transforms) --");
        foreach (var b in r.Bones.Values.OrderBy(x => x.Path, StringComparer.Ordinal))
            sb.AppendLine("    " + b.Path + " | pos=" + V3(b.Pos) + " | len=" + F(b.Len));
    }

    static void BuildJson(StringBuilder json, Rig fbx, List<Rig> glbs, List<Row> sorted, List<Row> rows,
        List<string> fbxOnly, List<string> glbOnly, float[] ratioAxis, float ratioMax,
        double avg, int eq2, int eq1, int eq05, int glb3Ok, int glb3Cmp, int glb3Eq2, bool branchA)
    {
        var baek = glbs[0];
        json.AppendLine("{");
        json.AppendLine("  \"probe\": " + JStr("HorseGeometryProbe217") + ",");
        json.AppendLine("  \"generated\": " + JStr(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) + ",");
        json.AppendLine("  \"source_fbx\": " + JStr(SrcFbx) + ",");
        json.AppendLine("  \"target_glbs\": [" + string.Join(", ", GlbBreeds.Select(x => JStr(GlbRes + x + ".glb"))) + "],");

        json.AppendLine("  \"bounds\": {");
        json.AppendLine("    \"fbx\": " + JBounds(fbx) + ",");
        json.AppendLine("    \"glb\": [");
        for (int i = 0; i < glbs.Count; i++)
            json.AppendLine("      { \"tag\": " + JStr(glbs[i].Tag) + ", " + JBoundsInner(glbs[i]) + " }" + (i < glbs.Count - 1 ? "," : ""));
        json.AppendLine("    ],");
        json.AppendLine("    \"ratio_glb_baekma_over_fbx\": { \"per_axis\": [" + F(ratioAxis[0]) + ", " + F(ratioAxis[1]) + ", " + F(ratioAxis[2]) + "], \"maxdim\": " + F(ratioMax) + " }");
        json.AppendLine("  },");

        json.AppendLine("  \"bones_matched\": [");
        for (int i = 0; i < sorted.Count; i++)
        {
            var r = sorted[i];
            json.AppendLine("    { \"name\": " + JStr(r.Name)
                + ", \"fbx_len\": " + JNum(r.FbxLen)
                + ", \"fbx_pos\": " + JV3(r.FbxPos)
                + ", \"glb_len\": " + JNum(r.BaekLen)
                + ", \"glb_pos\": " + JV3(r.BaekPos)
                + ", \"diff_cm\": " + JNum(r.DiffCm)
                + ", \"glb_len_적토마\": " + (r.HasJeok ? JNum(r.JeokLen) : "null")
                + ", \"glb_len_황마\": " + (r.HasHwang ? JNum(r.HwangLen) : "null")
                + ", \"glb3_maxdiff_cm\": " + ((r.HasJeok || r.HasHwang) ? JNum(r.Glb3MaxDiffCm) : "null")
                + " }" + (i < sorted.Count - 1 ? "," : ""));
        }
        json.AppendLine("  ],");
        json.AppendLine("  \"fbx_only\": [" + string.Join(", ", fbxOnly.Select(JStr)) + "],");
        json.AppendLine("  \"glb_only\": [" + string.Join(", ", glbOnly.Select(JStr)) + "],");

        json.AppendLine("  \"rigs\": [");
        var rigs = new List<Rig> { fbx };
        rigs.AddRange(glbs);
        for (int ri = 0; ri < rigs.Count; ri++)
        {
            var rg = rigs[ri];
            json.AppendLine("    { \"tag\": " + JStr(rg.Tag) + ", \"bones\": [");
            var list = rg.Bones.Values.OrderBy(x => x.Path, StringComparer.Ordinal).ToList();
            for (int i = 0; i < list.Count; i++)
                json.AppendLine("      { \"path\": " + JStr(list[i].Path) + ", \"name\": " + JStr(list[i].Name)
                    + ", \"pos\": " + JV3(list[i].Pos) + ", \"len\": " + JNum(list[i].Len) + " }" + (i < list.Count - 1 ? "," : ""));
            json.AppendLine("    ] }" + (ri < rigs.Count - 1 ? "," : ""));
        }
        json.AppendLine("  ],");

        var worst = sorted.FirstOrDefault();
        json.AppendLine("  \"stats\": { \"matched\": " + rows.Count + ", \"fbx_only\": " + fbxOnly.Count + ", \"glb_only\": " + glbOnly.Count
            + ", \"avg_abs_diff_cm\": " + avg.ToString("F4", CultureInfo.InvariantCulture)
            + ", \"eq_0_5cm\": " + eq05 + ", \"eq_1cm\": " + eq1 + ", \"eq_2cm\": " + eq2
            + ", \"max_abs_diff_cm\": " + (worst != null ? JNum(Math.Abs(worst.DiffCm)) : "null")
            + ", \"max_abs_diff_bone\": " + (worst != null ? JStr(worst.Name) : "null")
            + ", \"glb3_consistent_0_2cm\": " + glb3Ok + ", \"glb3_compared\": " + glb3Cmp + ", \"glb3_within_2cm\": " + glb3Eq2 + " },");
        json.AppendLine("  \"verdict\": " + JStr(branchA ? "BRANCH_A(시퀀셜 정렬)" : "BRANCH_B(포지션 솔버)")
            + ", \"verdict_rule\": " + JStr("±2cm 동치 본수 >= " + EqNeed + "/40 → BRANCH_A, else BRANCH_B") + ",");
        json.AppendLine("  \"status\": \"OK\"");
        json.AppendLine("}");
    }

    static string JBounds(Rig r)
    {
        return "{ " + JBoundsInner(r) + " }";
    }

    static string JBoundsInner(Rig r)
    {
        return "\"center\": " + JV3(r.Bounds.center) + ", \"size\": " + JV3(r.Bounds.size) + ", \"has_renderer\": " + (r.HasBounds ? "true" : "false");
    }

    static string JV3(Vector3 v)
    {
        return "[" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + "]";
    }

    static string V3(Vector3 v)
    {
        return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    }

    static float MaxDim(Vector3 v) { return Mathf.Max(v.x, Mathf.Max(v.y, v.z)); }

    static string F(float v) { return v.ToString("F4", CultureInfo.InvariantCulture); }
    static string F2(float v) { return v.ToString("F2", CultureInfo.InvariantCulture); }
    static string JNum(float v) { return float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("R", CultureInfo.InvariantCulture); }
    static string JStr(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
    static string Fmt(string f, params object[] a) { return string.Format(CultureInfo.InvariantCulture, f, a); }
}
