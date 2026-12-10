using System.IO;
using NUnit.Framework;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// [G2-239:683] 전초기지 건설 관리 창(ConstructionWindowUTK) — 창 본체(루트) 글래스 크롬 소스계약테스트.
//  소스 어서션 방식: 컴파일/실행 없이 소스 텍스트의 정확 API 토큰 존재만 긍정 확인.
//  낱 단어 토큰·금지 어서션(Not)은 사용하지 않는다(주석 오탐 방지 계약).
// ─────────────────────────────────────────────────────────────────────────────
public class FigmaG2_ConstructionGlassTests
{
    private static string FindProjectRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "프로젝트 루트(Assets 포함)를 찾지 못했습니다");
        return dir.FullName;
    }

    private static string ReadSource(string relativePath)
    {
        var path = Path.Combine(FindProjectRoot(), relativePath);
        Assert.IsTrue(File.Exists(path), $"소스 파일 부재: {relativePath}");
        return File.ReadAllText(path);
    }

    [Test]
    public void ConstructionWindow_본체_글래스크롬_신설_계약()
    {
        var src = ReadSource("Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs");
        // [274차 B] 프레임리스 2독립창 재구조화로 승계 — ApplyGlassChrome 소멸 계약(투명 컨테이너 프레임으로 크롬 철수).
        StringAssert.DoesNotContain("private void ApplyGlassChrome()", src);
        StringAssert.DoesNotContain("UTKTheme.ApplyFigmaGlass(this)", src);
        StringAssert.DoesNotContain("ApplyGlassChrome();", src);
        StringAssert.Contains("[274차 B] ApplyGlassChrome() 호출 철수", src);
    }

    [Test]
    public void ConstructionWindow_글래스진실원_공용상수_참조_계약()
    {
        // [G2-239:683] 글래스 진실원은 UTKTheme 공용 상수만 — 창당 새 하드코딩 없음(토큰 존재 확인).
        var src = ReadSource("Assets/Scripts/UI/Toolkit/UTKTheme.cs");
        StringAssert.Contains("GlassPanelFill = new Color32(0x16, 0x1B, 0x22, 0xB3)", src);
        StringAssert.Contains("GlassPanelStroke = new Color32(0x30, 0x36, 0x3D, 0x80)", src);
        StringAssert.Contains("GlassStrokeWidth = 1.2f", src);
        StringAssert.Contains("GlassRadius = 14.4f", src);
        StringAssert.Contains("public static void ApplyFigmaGlass(VisualElement panel)", src);
    }

    [Test]
    public void ConstructionWindow_투명루트역전_이력_주석_승계_계약()
    {
        // [274차 B] 프레임리스 2독립창 재구조화로 승계 — 투명 루트 재전환 계약(투명루트 역전 이력 승계 + FigmaRootBg 소멸).
        var src = ReadSource("Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs");
        StringAssert.Contains("[274차 B] 원장 239:683 재판독: 헤더바/도움말바 소멸(컨테이너 투명 프레임 — 2독립창)", src);
        StringAssert.Contains("style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));", src);
        StringAssert.DoesNotContain("private static readonly Color FigmaRootBg", src);
    }
}
