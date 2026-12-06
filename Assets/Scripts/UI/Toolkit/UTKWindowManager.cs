using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit Phase U0 — 윈도우 레지스트리 & ESC 처리.
    /// 참조 계획서: docs/UI_TOOLKIT_MIGRATION.md
    ///
    /// static 레지스트리: 열려있는 UTKWindowBase의 순서 보장 스택.
    ///   Register/Unregister는 UTKWindowBase가 Show/Hide 시 자동 호출.
    ///   Update에서 ESC 입력 감지 → 최상단(가장 최근) 윈도우 Close().
    ///
    /// Update 루프는 내장 Updater MonoBehaviour가 의존성 없이 실행하기 위해
    /// UTKWindowBase/매니저 사용 시 Ensure()로 단일 인스턴스를 만든다.
    /// </summary>
    public static class UTKWindowManager
    {
        // 순서 보장 스택 (Register 순 = 열린 순). 최상단 = [^1].
        private static readonly List<UTKWindowBase> _openStack = new List<UTKWindowBase>();

        private static Updater _updater;
        private static bool _warnedNoUpdater;

        /// <summary>가장 위에 열린 윈도우 (없으면 null).</summary>
        public static UTKWindowBase TopWindow =>
            _openStack.Count > 0 ? _openStack[_openStack.Count - 1] : null;

        /// <summary>열린 윈도우 수.</summary>
        public static int OpenCount => _openStack.Count;

        /// <summary>읽기 전용 열린 윈도우 목록 (순회용).</summary>
        public static IReadOnlyList<UTKWindowBase> OpenWindows => _openStack;

        /// <summary>Update 루프 보장 (멱등). 부트스트랩/윈도우가 자동 호출.</summary>
        public static void Ensure()
        {
            if (_updater != null)
                return;

            var go = new GameObject("UTKWindowManager");
            // [254차 P-4 후속2] 플레이 모드 가드 — EditMode에서 DontDestroyOnLoad는
            //   System.InvalidOperationException("cannot be part of an editor script") 발생.
            //   근거: QA editmode254 실측(UTKWindowExclusivity254Tests 4계약 실패 — Register→Ensure 진입 경로).
            if (Application.isPlaying)
                Object.DontDestroyOnLoad(go);
            _updater = go.AddComponent<Updater>();
        }

        /// <summary>윈도우 등록 — UTKWindowBase.Show에서 호출. 이미 있으면 무시.</summary>
        public static void Register(UTKWindowBase window)
        {
            Ensure();
            if (window == null || _openStack.Contains(window))
                return;
            ApplyCoGroupExclusivity(window);   // [254차] 창 배타 — 스택 추가 전 기존 창 정리
            _openStack.Add(window);
            ProjectName.Core.UITransitionState.AnyWindowOpen = true;
        }

        /// <summary>
        /// [254차] 창 배타(WinExcl) — 새 창 개방 시 기존 창 자동 닫기(스펙 docs/254_ROUND_SPEC.md).
        ///   · 자기 CoGroup == "persistent" → 아무것도 닫지 않음(항시 표시 HUD류, 기존 동작 유지).
        ///   · 대상 CoGroup == "persistent" → 유지(면책).
        ///   · 자기 CoGroup == null → persistent 제외 전부 닫음(단독 배타 기본값).
        ///   · 자기 CoGroup == "xxx" → CoGroup != "xxx"인 대상만 닫음(동일 그룹 공존).
        ///   닫기는 Close() 재사용(Hide → Unregister/AnyWindowOpen 갱신 경로). 자기 자신은 제외.
        /// </summary>
        private static void ApplyCoGroupExclusivity(UTKWindowBase window)
        {
            string group = window.CoGroup;
            if (group == "persistent")
                return;

            var closed = new List<UTKWindowBase>();
            var snapshot = new List<UTKWindowBase>(_openStack);   // 복사본 순회 — Close() 내부 Unregister가 스택 변형
            foreach (var w in snapshot)
            {
                if (w == null || w == window)
                    continue;
                if (w.CoGroup == "persistent")
                    continue;                                     // 항시 표시 유지
                if (group != null && w.CoGroup == group)
                    continue;                                     // 동일 그룹 공존
                closed.Add(w);
            }
            if (closed.Count == 0)
                return;

            var names = new List<string>(closed.Count);
            foreach (var w in closed)
            {
                names.Add(w.name);
                w.Close();
            }
            Debug.Log($"[254차][WinExcl] 개방 '{window.name}'(group={(group ?? "null")}) → 닫힘: {string.Join(", ", names)}");
        }

        /// <summary>윈도우 해제 — UTKWindowBase.Hide/OnDestroy에서 호출.</summary>
        public static void Unregister(UTKWindowBase window)
        {
            if (window == null)
                return;
            int i = _openStack.Count - 1;
            while (i >= 0)
            {
                if (_openStack[i] == window)
                {
                    _openStack.RemoveAt(i);
                    ProjectName.Core.UITransitionState.AnyWindowOpen = _openStack.Count > 0;
                    return;
                }
                i--;
            }
        }

        /// <summary>ESC로 맨 위 윈도우 닫기 (게이트: 일시정지 시 무시 — 추후 스펙).</summary>
        private static void HandleEscape()
        {
            var top = TopWindow;
            if (top == null)
                return;
            // 선택적 Pause 게이트 지점 — 일시정지 중 무시 여부는 추후 결정.
            top.Close();
        }

        /// <summary>Update 전용 MonoBehaviour. 씬과 무관하게 DOM 로드 시 존재.</summary>
        private class Updater : MonoBehaviour
        {
            private float _nextSweep;      // [U9 배경 힐러] 0.5s 스로틀
            private bool _sweepPending;    // 씬 로드 직후 1회 강제 스윕 플래그

            private void OnEnable()
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            }

            private void OnDisable()
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            }

            // [U9] 씬 전환 시 Resources.UnloadUnusedAssets류로 런타임 텍스처가 대량 파괴될 수 있음
            //   → 로드 직후 다음 프레임에 즉시 스윕 1회(스타일 재적용 전 정리).
            private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
                                       UnityEngine.SceneManagement.LoadSceneMode mode)
            {
                _sweepPending = true;
            }

            private void Update()
            {
                // [U9 배경 힐러] 죽은 배경 텍스처 자가 치유 — "Invalid value for image texture" 노란 경고 차단
                if (_sweepPending)
                {
                    _sweepPending = false;
                    _nextSweep = Time.unscaledTime + 0.5f;
                    UTKBackgroundHealer.Sweep();
                }
                else if (Time.unscaledTime >= _nextSweep)
                {
                    _nextSweep = Time.unscaledTime + 0.5f;
                    UTKBackgroundHealer.Sweep();
                }

                // [U8 수리] 드래그 유착 자가 해제 — 버튼이 모두 떨어졌는데 Active가 남아있으면 강제 취소
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null && UTKDragDrop.Active
                    && !mouse.leftButton.isPressed && !mouse.rightButton.isPressed)
                {
                    UTKDragDrop.Cancel();
                }

                // [U8 수리] 포인터-over-UI 플래그 갱신 — Systems 측 게임 입력 게이트(PlayerCombat 등)가 읽음
                ProjectName.Core.UITransitionState.PointerOverUI = UTKInputGate.IsPointerOverUI();

                var kb = Keyboard.current;
                if (kb == null || !kb.escapeKey.wasPressedThisFrame)
                    return;
                if (_openStack.Count == 0)
                {
                    // [P15 배선] 열린 창이 없으면 ESC = 일시정지 메뉴 토글 (구 EscMenuUI 입력 경로 대체 —
                    //   구 IMGUI는 timeScale=0 프리즈 원인으로 입력 차단됨. EscMenuUTK가 동일 토글 제공).
                    EscMenuUTK.Toggle();
                    return;
                }
                HandleEscape();
            }
        }
    }
}