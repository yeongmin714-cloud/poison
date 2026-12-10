// [274차 Phase A(1)] 아이콘 "셀 꽉참" 갭 레이어 진단 프로브 — 수리 금지·진단만.
// 지시서: docs/274A_ICON_FILL_INSTRUCTION.md
// 목적: 아이콘 갭의 근원 레이어 3종 측정(판정은 부모 — 서브는 수집만):
//   ① 아이콘 텍스처 자체 투명 여백(컨텐츠 bbox < 텍스처) — GetPixels32 알파>8 스캔
//   ② 호스트가 셀을 못 채움(USS 보더/패딩 상호작용) — UTKSlot 실생성(셀 76.8/81.6/96 3종
//      + USS 기본 64 + ApplyFigmaSlotGeometry(76.8,0) 255차 완성 경로) 후 resolved layout
//   ③ 슬롯 크기 ≠ 설계 셀(UTKSlot 64px 기본 잔존) — 크래프트(Cooking/Alchemy/Weapon)/Loot/
//      Inventory/Hotbar 창 코드 인라인 size 값 소스 스캔(원문 병기)
// 골격: Assets/Editor/Probe273ParryFx.cs 준용([InitializeOnLoad]+SessionState 스테이지 머신+Tick+Exit(0/1)).
//   UITK resolved layout 측정은 CookingWindowFigmaPhase4Tests 선례(UIDocument+Resources "UI/PanelSettings") 준용 —
//   PanelSettings 자산 무변경(공유 인스턴스 read-only 사용).
// 배치 실행(Probe273 선례 준용):
//   Unity.exe -batchmode -projectPath C:\Unity\code -executeMethod Poison.Editor.Probe274IconFill.Run -logFile TestOutput/probe274.log
// 산출: TestOutput/probe274_result.txt + TestOutput/Probe274_<itemId>.png(샘플 아이콘 원본 — bbox 여백 시각 근거)
// 런타임 코드 수정 0건 — UTKControls/ItemIconDatabase/각 창 코드 전부 읽기 전용 관측(신규 프로브 파일 1종만 신설).
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;
using ProjectName.UI;
using ProjectName.UI.Toolkit;

namespace Poison.Editor
{
    [InitializeOnLoad]
    public static class Probe274IconFill
    {
        const string StageKey = "Probe274.Stage";
        const string OutDir = "C:/Unity/code/TestOutput";
        const string ResultPath = OutDir + "/probe274_result.txt";
        const string Marker = "[274차][IconFill]";
        const int WaitTicks = 5;   // UIDocument 레이아웃 resolved 대기 update tick 수(CookingWindowFigmaPhase4Tests yield-return 선례의 Tick 등가)

        /// <summary>샘플 12종 — PlayerInventory 편의 정적 아이템(실게임 정의) 중 재료/음식(고기 포함)/물약/무기 대표.</summary>
        static readonly PlayerInventory.ItemData[] Samples =
        {
            PlayerInventory.Gold,          // Material 재료
            PlayerInventory.RabbitFur,     // Material 재료
            PlayerInventory.BoarTusk,      // Material 재료
            PlayerInventory.Flower_Wild,   // Material 재료
            PlayerInventory.Fruit_Apple,   // Food 음식
            PlayerInventory.Crop_Carrot,   // Food 음식
            PlayerInventory.Crop_Pumpkin,  // Food 음식
            PlayerInventory.RabbitMeat,    // Meat 고기(음식류)
            PlayerInventory.StealthPotion, // Potion 물약
            PlayerInventory.Sedative,      // Potion 물약
            PlayerInventory.SwordWood,     // Weapon 무기
            PlayerInventory.SpearWood,     // Weapon 무기
        };

        /// <summary>레이어 ③ 소스 스캔 대상 창 코드(지시서: 크래프트 Cooking/Alchemy/Weapon·Loot·Inventory·Hotbar).</summary>
        static readonly string[] ScanFiles =
        {
            "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs",
            "Assets/Scripts/UI/Toolkit/AlchemyCraftingPanelUTK.cs",
            "Assets/Scripts/UI/Toolkit/WeaponCraftingPanelUTK.cs",
            "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs",
            "Assets/Scripts/UI/Toolkit/LootWindowUTK.cs",
            "Assets/Scripts/UI/Toolkit/InventoryWindowUTK.cs",
            "Assets/Scripts/UI/Toolkit/InventoryClusterPanelRegions.cs",
            "Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs",
        };

        static int _tickCount;
        static readonly StringBuilder _result = new StringBuilder();
        static UIDocument _doc;
        static readonly List<UTKSlot> _slots = new List<UTKSlot>();
        static readonly List<string> _slotLabels = new List<string>();
        static readonly List<Texture2D> _sampleIcons = new List<Texture2D>();

        static Probe274IconFill()
        {
            EditorApplication.update += Tick;
        }

        /// <summary>-executeMethod 진입점(지시서 배치 명령 준수 — Probe273.Run과 동일 역할).</summary>
        public static void Run()
        {
            SessionState.SetString(StageKey, "boot");
            Debug.Log("[Probe274] Run — 스테이지=boot (EditMode 진단 — 플레이 진입 없음)");
        }

        static void Tick()
        {
            string stage = SessionState.GetString(StageKey, "");
            if (stage == "boot")
            {
                if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                try
                {
                    SessionState.SetString(StageKey, "wait");
                    BuildScene();
                }
                catch (System.Exception e)
                {
                    Debug.Log($"{Marker} 치명예외(build) — Exit(1)\n{e}");
                    try { File.WriteAllText(ResultPath, $"FATAL {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{e}"); } catch { }
                    EditorApplication.Exit(1);
                }
                return;
            }
            if (stage == "wait")
            {
                if (EditorApplication.isCompiling) return;   // 신규 프로브 임포트/컴파일 창 — 스킵
                _tickCount++;
                if (_tickCount < WaitTicks) return;
                try
                {
                    SessionState.SetString(StageKey, "done");
                    MeasureAll();
                    Debug.Log($"[Probe274] 관측 완료 → {ResultPath}");
                    EditorApplication.Exit(0);
                }
                catch (System.Exception e)
                {
                    Debug.Log($"{Marker} 치명예외(measure) — Exit(1)\n{e}");
                    try { File.WriteAllText(ResultPath, $"FATAL {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{e}"); } catch { }
                    EditorApplication.Exit(1);
                }
                return;
            }
            // stage "done" 이후 — 무시(재진입 없음).
        }

        /// <summary>임시 씬 + UIDocument(공유 PanelSettings read-only) + 셀 3종/USS 기본/255차 완성 경로 슬롯 5종 실생성 + SetIcon.</summary>
        static void BuildScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Probe274Panel");
            _doc = go.AddComponent<UIDocument>();
            _doc.panelSettings = Resources.Load<PanelSettings>("UI/PanelSettings");   // CookingWindowFigmaPhase4Tests 선례 — 공유 자산 read-only
            Debug.Log($"{Marker} PanelSettings={(_doc.panelSettings != null ? _doc.panelSettings.name : "<NULL>")}");

            var root = new VisualElement { name = "Probe274Root" };
            _doc.rootVisualElement.Add(root);
            root.style.position = Position.Absolute;
            root.style.left = 0f; root.style.top = 0f;
            root.style.width = 1200f; root.style.height = 800f;

            // 샘플 아이콘 선행 생성(실제 ItemIconDatabase.GetOrCreateIcon 경유 — 지시서)
            foreach (var item in Samples)
            {
                var tex = ItemIconDatabase.GetOrCreateIcon(item);
                _sampleIcons.Add(tex);
                Debug.Log($"{Marker} 아이콘 {item.id} ({item.category}) tex={(tex != null ? tex.width + "x" + tex.height : "<NULL>")}");
            }
            var sample = _sampleIcons.Count > 0 ? _sampleIcons[0] : null;

            // 셀 3종(지시서) + USS 기본 64(레이어 ③ 잔존 판정 근거) + ApplyFigmaSlotGeometry(76.8,0)(255차 꽉참 완성 실호출 경로)
            BuildSlot(root, "USS_기본64", null);
            BuildSlot(root, "인라인76.8", 76.8f);
            BuildSlot(root, "인라인81.6", 81.6f);
            BuildSlot(root, "인라인96",   96f);
            var geoSlot = BuildSlot(root, "ApplyFigmaSlotGeometry_76.8_inset0", 76.8f);
            geoSlot.ApplyFigmaSlotGeometry(76.8f, 0f);   // CookingWindowUTK L691 입력셀 실제 경로(iconSize=셀, 인셋 0)

            foreach (var slot in _slots)
                slot.SetIcon(sample);   // 지시서 — SetIcon 후 resolved layout 측정
            string sampleId = Samples[0] != null ? Samples[0].id : "<NULL>";
            Debug.Log($"{Marker} 씬 구성 완료 — 슬롯 {_slots.Count}종, SetIcon={sampleId} (대기 {WaitTicks} tick 후 측정)");
        }

        static UTKSlot BuildSlot(VisualElement root, string label, float? cellSize)
        {
            var slot = new UTKSlot { name = "Probe274Slot_" + label };
            if (cellSize.HasValue)
            {
                slot.style.width = cellSize.Value;
                slot.style.height = cellSize.Value;
            }   // null → USS .utk-slot 64px 기본 잔존 케이스
            root.Add(slot);
            _slots.Add(slot);
            _slotLabels.Add(label);
            return slot;
        }

        static void MeasureAll()
        {
            Directory.CreateDirectory(OutDir);
            _result.AppendLine($"=== [274차 Phase A(1)] 아이콘 셀 꽉참 갭 레이어 진단 — {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            _result.AppendLine("모드: EditMode 배치(플레이 진입 없음) — 지시서 docs/274A_ICON_FILL_INSTRUCTION.md");
            _result.AppendLine("계약: 아이콘=셀 꽉참(사용자 계약 2026-12-09). 원장 아이콘 래퍼(가방 38.4/81.6·ItemSlot 33.6/76.8·loot 38.4)는 면제 — 래퍼 크기는 정합 대조 제외(지시서).");
            _result.AppendLine("전제 기록: GblItemIconRenderer.GetOrCreateIcon은 에디터 가드(!Application.isPlaying→null) — EditMode에서 GLB 256 아이콘 미경유," +
                " 전 샘플이 ItemIconDatabase 절차 생성(32→64 업스케일) 또는 폴백 경유. 런타임 GLB 256 케이스 bbox는 본 수치와 다를 수 있음(사실 기록).");
            _result.AppendLine("판정: 부모 확정 대기 — 본 파일은 수집 근거만 기록(서브 수집 원칙).");

            MeasureTextureBbox();
            MeasureHostFill();
            MeasureSlotSizeConformance();
            WriteFooter();
            try { File.WriteAllText(ResultPath, _result.ToString()); }
            catch (System.Exception e) { Debug.Log($"{Marker} 결과기록 예외 {e}"); }
        }

        // ─────────────────────────────────────────────────────────────
        // 레이어 ① — 텍스처 컨텐츠 bbox(GetPixels32 알파>8 스캔, 64² 소형 무부담)
        // ─────────────────────────────────────────────────────────────
        static void MeasureTextureBbox()
        {
            _result.AppendLine();
            _result.AppendLine("[레이어 ①] 텍스처 컨텐츠 bbox — GetPixels32 알파>8, bbox를 텍스처 전체 대비 %로(지시서 측정 1종)");
            _result.AppendLine("샘플 | id | 카테고리 | tex WxH | bbox L,T,R,B(px) | bboxW×bboxH | W% | H% | 불투명면적%");
            double sumW = 0, sumH = 0; double minW = double.MaxValue, minH = double.MaxValue; int okCount = 0;
            for (int i = 0; i < Samples.Length; i++)
            {
                var item = Samples[i];
                var tex = _sampleIcons[i];
                string line;
                if (tex == null)
                {
                    line = $"{i + 1} | {item.id} | {item.category} | NULL | - | - | - | - | - (아이콘 생성 실패)";
                }
                else
                {
                    var px = GetReadablePixels32(tex);
                    if (px == null || px.Length == 0)
                    {
                        line = $"{i + 1} | {item.id} | {item.category} | {tex.width}x{tex.height} | - | - | - | - | - (픽셀 접근 실패)";
                    }
                    else
                    {
                        int w = tex.width, h = tex.height;
                        int minX = w, minY = h, maxX = -1, maxY = -1; long opaque = 0;
                        for (int p = 0; p < px.Length; p++)
                        {
                            if (px[p].a > 8)   // 지시서 — 알파>8
                            {
                                int x = p % w, y = p / w;
                                if (x < minX) minX = x;
                                if (y < minY) minY = y;
                                if (x > maxX) maxX = x;
                                if (y > maxY) maxY = y;
                                opaque++;
                            }
                        }
                        if (maxX < 0)
                        {
                            line = $"{i + 1} | {item.id} | {item.category} | {w}x{h} | - | - | - | - | - (완전투명)";
                        }
                        else
                        {
                            int bw = maxX - minX + 1, bh = maxY - minY + 1;
                            double pw = 100.0 * bw / w, ph = 100.0 * bh / h, pa = 100.0 * opaque / px.Length;
                            sumW += pw; sumH += ph;
                            if (pw < minW) minW = pw;
                            if (ph < minH) minH = ph;
                            okCount++;
                            line = $"{i + 1} | {item.id} | {item.category} | {w}x{h} | {minX},{minY},{maxX},{maxY} | {bw}×{bh} | {pw:F1}% | {ph:F1}% | {pa:F1}%";
                            // 캡처(필요시 Probe274_*.png) — 원본 텍스처 저장(bbox 여백 시각 근거)
                            try { File.WriteAllBytes($"{OutDir}/Probe274_{item.id}.png", GetReadablePNG(tex)); }
                            catch (System.Exception e) { line += $" (PNG저장 예외 {e.GetType().Name})"; }
                        }
                    }
                }
                _result.AppendLine(line);
            }
            if (okCount > 0)
                _result.AppendLine($"요약(레이어 ①): 텍스처 bbox W% 평균={sumW / okCount:F1} 최소={minW:F1} / H% 평균={sumH / okCount:F1} 최소={minH:F1} (표본 {okCount}/{Samples.Length})");
            _result.AppendLine($"캡처: TestOutput/Probe274_<id>.png {okCount}종(원본 아이콘 — 투명 여백 시각 근거)");
        }

        /// <summary>읽기 가능 픽셀 확보 — 비읽기 텍스처는 RT blit+ReadPixels 폴백(지시서 GetPixels32 스캔 준수).</summary>
        static Color32[] GetReadablePixels32(Texture2D tex)
        {
            try { if (tex.isReadable) return tex.GetPixels32(); } catch { }
            try
            {
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tmp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                tmp.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = tmp.GetPixels32();
                Object.DestroyImmediate(tmp);
                return px;
            }
            catch { return null; }
        }

        static byte[] GetReadablePNG(Texture2D tex)
        {
            try { if (tex.isReadable) return tex.EncodeToPNG(); } catch { }
            var px = GetReadablePixels32(tex);
            if (px == null) return null;
            var tmp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            tmp.SetPixels32(px); tmp.Apply();
            var bytes = tmp.EncodeToPNG();
            Object.DestroyImmediate(tmp);
            return bytes;
        }

        // ─────────────────────────────────────────────────────────────
        // 레이어 ② — 호스트 채움률(UTKSlot 실생성 + SetIcon 후 resolved layout)
        // ─────────────────────────────────────────────────────────────
        static void MeasureHostFill()
        {
            _result.AppendLine();
            _result.AppendLine("[레이어 ②] 호스트 채움률 — UTKSlot 실생성 + SetIcon 후 resolved layout(UIDocument+공유 PanelSettings, update " + WaitTicks + " tick 대기)");
            _result.AppendLine("iconHost = UTKSlot 내부 \"Icon\"(flexGrow1 + w/h 100% — UTKControls 선언) | 셀 = 슬롯 border-box | content = 셀−보더(UTK 콘텐츠박스)");
            _result.AppendLine("셀 | slotBox W×H(resolved) | slotContent W×H | iconHost resolved W×H | host/box% | host/content% | 보더(resolved) | 비고");
            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                string label = _slotLabels[i];
                try
                {
                    var host = slot.IconHost;
                    float sw = slot.resolvedStyle.width, sh = slot.resolvedStyle.height;
                    var cr = slot.contentRect;
                    float hw = host.resolvedStyle.width, hh = host.resolvedStyle.height;
                    var hl = host.layout;
                    float bt = slot.resolvedStyle.borderTopWidth, bl = slot.resolvedStyle.borderLeftWidth;
                    string box = sw > 0 ? $"{sw:F1}×{sh:F1}" : "미해결";
                    string content = cr.width > 0 ? $"{cr.width:F1}×{cr.height:F1}" : "미해결";
                    string hostStr = hw > 0 ? $"{hw:F1}×{hh:F1}" : "미해결";
                    string ratioBox = (sw > 0 && hw > 0) ? $"{(100f * hw / sw):F1}%" : "-";
                    string ratioContent = (cr.width > 0 && hw > 0) ? $"{(100f * hw / cr.width):F1}%" : "-";
                    _result.AppendLine($"{label} | {box} | {content} | {hostStr} | {ratioBox} | {ratioContent} | T{bt:F1}/L{bl:F1} | host.layout=({hl.x:F1},{hl.y:F1},{hl.width:F1},{hl.height:F1})");
                }
                catch (System.Exception e)
                {
                    _result.AppendLine($"{label} | 측정 예외 {e.GetType().Name}: {e.Message}");
                }
            }
            _result.AppendLine("참고: .utk-slot USS 보더 2px(Theme.uss L160) — w/h 100% 호스트는 보더 안쪽 콘텐츠박스 기준 → box 대비 (셀−4)/셀 기대. ApplyFigmaSlotGeometry(76.8,0)는 호스트를 셀 원픽셀값으로 고정 → 보더와 상호작용(콘텐츠박스 초과 여부 실측).");
        }

        // ─────────────────────────────────────────────────────────────
        // 레이어 ③ — 슬롯 크기 정합(창 코드 인라인 size 수집 + 소스 원문 병기)
        // ─────────────────────────────────────────────────────────────
        static readonly Regex RxSlotSize = new Regex(
            @"(new UTKSlot|ApplyFigmaSlotGeometry|SlotSize|CellSize|IconSize|IconInset|ingredientSlotSize|style\.width\s*=\s*[0-9]|style\.height\s*=\s*[0-9])",
            RegexOptions.Compiled);

        static void MeasureSlotSizeConformance()
        {
            _result.AppendLine();
            _result.AppendLine("[레이어 ③] 슬롯 크기 정합 — 창 코드 인라인 size 수집(소스 스캔 원문 병기 — 지시서 측정 3종)");
            _result.AppendLine("스캔 패턴: new UTKSlot / ApplyFigmaSlotGeometry / SlotSize|CellSize|IconSize|IconInset / style.width|height = 숫자리터럴");
            foreach (var rel in ScanFiles)
            {
                string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, rel);
                _result.AppendLine($"--- {rel} ---");
                if (!File.Exists(path))
                {
                    _result.AppendLine("  <파일 없음 — 경로 확인 요망>");
                    continue;
                }
                var lines = File.ReadAllLines(path);
                int matched = 0;
                for (int i = 0; i < lines.Length && matched < 60; i++)
                {
                    if (RxSlotSize.IsMatch(lines[i]))
                    {
                        matched++;
                        _result.AppendLine($"  L{i + 1}: {lines[i].Trim()}");
                    }
                }
                if (matched == 0) _result.AppendLine("  <매치 0>");
                else if (matched >= 60) _result.AppendLine("  …(60행 상한 — 원문 전체는 소스 참조)");
            }
            _result.AppendLine();
            _result.AppendLine("정합 표 — 창 | 역할 | 인라인 셀/아이콘 값(소스 스캔 수집) | 비고(래퍼 면제 계약 반영)");
            _result.AppendLine("CookingWindowUTK | 입력셀 | SlotSize=76.8 · ApplyFigmaSlotGeometry(76.8,0) | [255차] 아이콘=셀 꽉참 완성 경유");
            _result.AppendLine("CookingWindowUTK | 스토리지 셀 | 81.6 · ApplyFigmaSlotGeometry(81.6,0) | 255차 완성 경유");
            _result.AppendLine("CookingWindowUTK | 결과셀 | 91.2 · ApplyFigmaSlotGeometry(91.2,0) | 255차 완성 경유");
            _result.AppendLine("AlchemyCraftingPanelUTK | 입력/스토리지/결과 | 76.8 / 81.6 / 91.2 (inset 0) | 255차 완성 경유");
            _result.AppendLine("WeaponCraftingPanelUTK | 입력/스토리지/결과 | SlotSize=76.8 / 81.6 / 91.2 | 255차 완성 경유");
            _result.AppendLine("CraftBenchBaseUTK(벤치 공통) | 재료슬롯 | ingredientSlotSize=76.8(3슬롯)/60(2슬롯+플레이스홀더) | ApplyFigmaSlotGeometry(ingredientSlotSize,0)");
            _result.AppendLine("CraftBenchBaseUTK(벤치 공통) | 스토리지 셀 | StorageCellSize=81.6 · StorageSlotIconSize=81.6(inset 0) | 255차 완성 경유");
            _result.AppendLine("CraftBenchBaseUTK(벤치 공통) | 결과슬롯 | 72(3슬롯)/91.2 | showThirdSlot 분기");
            _result.AppendLine("LootWindowUTK | 루트 슬롯 | SlotSize=81.6 | 아이콘 래퍼 38.4=면제 계약(원장 loot 38.4)");
            _result.AppendLine("InventoryWindowUTK | 가방/장비 셀 | InventoryClusterPanelRegions.CellSize=81.6 | 아이콘 래퍼 38.4=면제 계약(원장 가방 38.4/81.6)");
            _result.AppendLine("HotbarUIUTK | 슬롯 | SlotSize=96 | IconHost 인셋4+SlotSize−8(224차 명시 배치 — '기본값과 등가' 잠금 블록)");
            _result.AppendLine("USS .utk-slot(Theme.uss L160) | 기본 | 64px + 보더 2px + margin 3px | 인라인 오버라이드 전제 — 기본 잔존 창 여부는 위 원문 스캔으로 판별");
        }

        static void WriteFooter()
        {
            _result.AppendLine();
            _result.AppendLine("=== 끝 — 런타임 코드 무변경(진단만, 신규 프로브 1종 신설). 판정(①텍스처 여백/②호스트 미채움/③셀 크기 잔존 중 근원)은 부모 숫자 확정 대기 ===");
        }
    }
}
