using UnityEngine;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// C13-02/03 + G3-01: 주야간 조명 및 환경 제어 시스템.
    /// TimeManager의 DayProgress에 따라 태양/달/주변광/안개/스카이박스를 변경합니다.
    /// 
    /// [G3-01] 개선 사항:
    ///   - Moon Light 추가 (두 번째 Light, 밤에만 활성화, 차가운 청백색)
    ///   - Skybox Lerp 강화 (Procedural Skybox 파라미터 부드럽게 전환)
    ///   - WeatherManager 연동 (비 오는 날 낮/밤 전환 효과 보정)
    ///   - SmoothStep 기반 부드러운 전환 곡선
    /// </summary>
    [RequireComponent(typeof(TimeManager))]
    public class DayNightCycle : MonoBehaviour
    {
        // ================================================================
        // Sun Reference
        // ================================================================

        [Header("Sun Reference")]
        [SerializeField] private Light _sunLight;

        [Header("Sun Rotation")]
        [SerializeField] private float _longitude = 30f;

        [Header("Sun Colors")]
        // [BotW 파스텔] 낮: 따뜻하고 밝은 흰~연노랑 태양
        [SerializeField] private Color _noonColor = new Color(1f, 0.97f, 0.87f);
        [SerializeField] private Color _eveningColor = new Color(1f, 0.5f, 0.2f);
        [SerializeField] private Color _nightColor = new Color(0.1f, 0.1f, 0.3f);

        [Header("Sun Intensity")]
        // [BotW 파스텔] 낮 태양 강도 상향 (지형/캐릭터 채도 활성화)
        [SerializeField] private float _noonIntensity = 1.3f;
        [SerializeField] private float _eveningIntensity = 0.3f;
        [SerializeField] private float _nightIntensity = 0f;

        [Header("Shadow Strength")]
        // [BotW 파스텔] 그림자를 살짝 연하게 (하드 섀도 완화, 파스텔 톤 유지)
        [SerializeField] private float _noonShadowStrength = 0.85f;
        [SerializeField] private float _nightShadowStrength = 0f;

        // ================================================================
        // Moon Light (G3-01)
        // ================================================================

        [Header("Moon Light (G3-01)")]
        [SerializeField] private Light _moonLight;
        [SerializeField] private Color _moonLightColor = new Color(0.6f, 0.7f, 1.0f); // 차가운 청백색
        [SerializeField] private float _moonIntensity = 0.2f;
        [SerializeField] private float _moonShadowStrength = 0.3f;

        // ================================================================
        // Ambient / Fog
        // ================================================================

        [Header("Ambient Light")]
        // [BotW 파스텔] 낮 ambient: 밝은 연청(하늘 반사광)으로 미세 상향
        [SerializeField] private Color _dayAmbient = new Color(0.68f, 0.74f, 0.82f);
        [SerializeField] private Color _nightAmbient = new Color(0.05f, 0.05f, 0.1f);

        [Header("Fog Settings")]
        [SerializeField] private Color _dayFogColor = new Color(0.7f, 0.75f, 0.8f);
        // [125차 후속21 F2] 야간 포그색 (0.05,0.05,0.1) → (0.13,0.15,0.20) — 후속18 야간 앰비언트 톤과 동일 계열.
        //   검정 안개("하늘과 구분 불가" 원인) → 달빛 톤 안개로 원거리 지형 실루엣이 배경과 구분되게.
        [SerializeField] private Color _nightFogColor = new Color(0.13f, 0.15f, 0.20f);
        // [125차 후속21 F1] 낮 밀도 0.01 → 0.005 (100m 투과율 63%→39% — 야외 광역 뷰 탁도 개선).
        [SerializeField] private float _dayFogDensity = 0.005f;
        // [125차 후속21 F1] 야간 밀도 0.03 → 0.005 (Exponential 특성거리 33m→200m; 100m 투과율 5%→61%).
        //   원거리 아레나 실루엣 식별 가능 — "아레나가 안 보임" 직접 원인 수리.
        [SerializeField] private float _nightFogDensity = 0.005f;

        // ================================================================
        // Skybox Lerp (G3-01)
        // ================================================================

        [Header("Skybox Lerp (G3-01)")]
        [SerializeField] private Material _skyboxMaterialOverride; // 미지정 시 RenderSettings.skybox 사용
        [SerializeField] private Color _daySkyTint = new Color(0.4f, 0.6f, 0.9f);
        [SerializeField] private Color _nightSkyTint = new Color(0.05f, 0.05f, 0.15f);
        [SerializeField] private Color _dayGroundColor = new Color(0.5f, 0.5f, 0.5f);
        [SerializeField] private Color _nightGroundColor = new Color(0.1f, 0.1f, 0.12f);
        [SerializeField] private float _dayExposure = 1.0f;
        [SerializeField] private float _nightExposure = 0.5f;
        [SerializeField] private float _dayAtmoThickness = 0.8f;
        [SerializeField] private float _nightAtmoThickness = 1.2f;
        [SerializeField] private float _daySunSize = 0.04f;
        [SerializeField] private float _nightSunSize = 0.02f;

        // ================================================================
        // Weather Integration (G3-01)
        // ================================================================

        [Header("Weather Integration (G3-01)")]
        [SerializeField, Range(0f, 1f)] private float _rainLightMultiplier = 0.6f;

        // ================================================================
        // Private State
        // ================================================================

        private TimeManager _timeManager;
        private Light _resolvedSun;
        private Light _resolvedMoon;
        private bool _hasSun;
        private bool _hasMoon;
        private WeatherManager _weatherManager;
        private Material _resolvedSkybox;
        private bool _hasSkybox;
        private float _sunAngle; // 현재 태양 각도 (디버깅/참조용)

        // ================================================================
        // Cached Constants (GC 방지)
        // ================================================================

        private static readonly Color RainColorTint = new Color(0.7f, 0.75f, 0.9f);

        // ================================================================
        // Unity Lifecycle
        // ================================================================

        private void Start()
        {
            _timeManager = TimeManager.Instance;
            if (_timeManager == null)
            {
                Debug.LogError("[DayNightCycle] TimeManager.Instance가 없습니다.");
                enabled = false;
                return;
            }

            // Sun 참조 해결
            ResolveSun();

            // Moon 참조 해결
            ResolveMoon();

            // Skybox Material 참조 해결
            ResolveSkybox();

            // WeatherManager 참조 (없어도 무방)
            ResolveWeatherManager();

            // 초기 상태 즉시 적용
            ApplyImmediate();
        }

        private void Update()
        {
            if (_timeManager == null) return;

            float dayProgress = _timeManager.DayProgress; // 0.0 ~ 1.0

            // ===== 1. 태양 회전 (Cos 기반) =====
            // dayFactor: 0(자정) → 0.5(아침/저녁) → 1(정오)
            float cosValue = Mathf.Cos(dayProgress * Mathf.PI * 2f);
            float dayFactor = (1f - cosValue) / 2f;

            // SmoothStep 적용: dayFactor의 S-커브 보정
            // 자정/정오 부근에서 더 부드럽게, 중간 전환 구간에서 더 가파르게
            float smoothDayFactor = Mathf.SmoothStep(0f, 1f, dayFactor);

            // 천체 회전 적용
            UpdateCelestialRotation(smoothDayFactor);

            // ===== 2. 날씨 영향 계산 =====
            bool isRaining = IsRaining();
            float weatherMultiplier = isRaining ? _rainLightMultiplier : 1f;

            // ===== 3. SmoothStep 기반 색상/강도 보간 =====
            UpdateSunProperties(smoothDayFactor, weatherMultiplier);
            UpdateMoonProperties(smoothDayFactor);

            // ===== 4. 환경 설정 (Cos 기반 SmoothStep 보간) =====
            // ambientT: 0(자정, 완전 밤) → 1(정오, 완전 낮)
            float ambientT = (-cosValue + 1f) / 2f;
            float smoothAmbientT = Mathf.SmoothStep(0f, 1f, ambientT);

            // [270차 F] 실내 가드 — 실내 애디티브 씬 진입 시 DNC 전역 RenderSettings 기여 정지:
            // 실내 씬 자체 Flat 앰비언트가 진실이므로 주간 팔레트 Lerp 덮어쓰기(실내 급밝아짐 근원)를 차단.
            // CombatFXGate L142 IsIndoorScene 선례 동일. [270차] 사용자 지시 — 실외 동작 무손상.
            if (ConstructionManager.IsIndoorScene()) return;

            RenderSettings.ambientLight = Color.Lerp(_nightAmbient, _dayAmbient, smoothAmbientT);
            RenderSettings.fogColor = Color.Lerp(_nightFogColor, _dayFogColor, smoothAmbientT);
            RenderSettings.fogDensity = Mathf.Lerp(_nightFogDensity, _dayFogDensity, smoothAmbientT);
            RenderSettings.fog = true;
            LogFogDiagnosticsOnce();   // [125차 후속21 F3] 재발 방지 판별표 — 1회성 밀도/색 실측

            // ===== 5. Skybox Lerp =====
            UpdateSkybox(smoothAmbientT);
        }

        // ================================================================
        // Sun & Moon Rotation
        // ================================================================

        /// <summary>
        /// 태양과 달의 회전을 업데이트합니다.
        /// 태양: X축 0°(정오) ~ 180°(자정)
        /// 달: 태양의 반대 방향 (밤에만 보임)
        /// </summary>
        private void UpdateCelestialRotation(float smoothDayFactor)
        {
            // 태양 X축 회전: 0°(정오) ~ 180°(자정)
            _sunAngle = Mathf.Lerp(180f, 0f, smoothDayFactor);

            if (_hasSun && _resolvedSun != null)
            {
                _resolvedSun.transform.eulerAngles = new Vector3(
                    _sunAngle,
                    _longitude,
                    0f
                );
            }

            if (_hasMoon && _resolvedMoon != null)
            {
                // 달은 태양의 반대 방향 (180° 차이)
                float moonAngle = (_sunAngle + 180f) % 360f;
                _resolvedMoon.transform.eulerAngles = new Vector3(
                    moonAngle,
                    _longitude + 180f,
                    0f
                );
            }
        }

        // ================================================================
        // Sun Properties (SmoothStep 기반)
        // ================================================================

        /// <summary>
        /// 태양의 색상, 강도, 그림자 강도를 SmoothStep 기반으로 보간합니다.
        /// 날씨(비)에 따른 보정도 함께 적용합니다.
        /// </summary>
        private void UpdateSunProperties(float smoothDayFactor, float weatherMultiplier)
        {
            if (!_hasSun || _resolvedSun == null) return;

            Color sunColor;
            float sunIntensity;
            float shadowStrength;

            if (smoothDayFactor < 0.25f)
            {
                // 자정 → 아침 (밤 → 새벽) - SmoothStep 적용
                float t = smoothDayFactor / 0.25f;
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                sunColor = Color.Lerp(_nightColor, _eveningColor, smoothT);
                sunIntensity = Mathf.Lerp(_nightIntensity, _eveningIntensity, smoothT);
                shadowStrength = Mathf.Lerp(_nightShadowStrength, _noonShadowStrength, smoothT);
            }
            else if (smoothDayFactor < 0.5f)
            {
                // 아침 → 정오
                float t = (smoothDayFactor - 0.25f) / 0.25f;
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                sunColor = Color.Lerp(_eveningColor, _noonColor, smoothT);
                sunIntensity = Mathf.Lerp(_eveningIntensity, _noonIntensity, smoothT);
                shadowStrength = Mathf.Lerp(_nightShadowStrength, _noonShadowStrength, smoothT);
            }
            else if (smoothDayFactor < 0.75f)
            {
                // 정오 → 저녁
                float t = (smoothDayFactor - 0.5f) / 0.25f;
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                sunColor = Color.Lerp(_noonColor, _eveningColor, smoothT);
                sunIntensity = Mathf.Lerp(_noonIntensity, _eveningIntensity, smoothT);
                shadowStrength = Mathf.Lerp(_noonShadowStrength, _nightShadowStrength, smoothT);
            }
            else
            {
                // 저녁 → 자정
                float t = (smoothDayFactor - 0.75f) / 0.25f;
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                sunColor = Color.Lerp(_eveningColor, _nightColor, smoothT);
                sunIntensity = Mathf.Lerp(_eveningIntensity, _nightIntensity, smoothT);
                shadowStrength = Mathf.Lerp(_noonShadowStrength, _nightShadowStrength, smoothT);
            }

            // 비 오는 날: 강도 보정 (밤에도 영향)
            if (IsRaining())
            {
                sunIntensity *= _rainLightMultiplier;
                // 비 오는 날 태양 색상 약간 차갑게
                sunColor = Color.Lerp(sunColor, RainColorTint, 0.3f);
            }

            _resolvedSun.color = sunColor;
            _resolvedSun.intensity = sunIntensity;

            // Shadow Strength (Unity 2019+)
#if UNITY_2019_1_OR_NEWER
            _resolvedSun.shadowStrength = shadowStrength;
#endif

            // 태양이 지평선 아래(밤)면 비활성화
            // [270차 F] 실내 가드 — 실내 진입 시 태양 Directional on 금지(실내 조명이 진실,
            // 실외광 유입 차단). 실외는 기존 지평선 판정 그대로(무손상). [270차] 사용자 지시.
            if (ConstructionManager.IsIndoorScene())
                _resolvedSun.enabled = false;
            else
                _resolvedSun.enabled = _sunAngle > 5f && _sunAngle < 175f;
        }

        // ================================================================
        // Moon Properties (G3-01)
        // ================================================================

        /// <summary>
        /// Moon Light의 활성화/비활성화, 색상, 강도를 제어합니다.
        /// 밤(dayFactor 0~0.25, 0.75~1.0)에만 활성화되며 차가운 청백색을 사용합니다.
        /// </summary>
        private void UpdateMoonProperties(float smoothDayFactor)
        {
            if (!_hasMoon || _resolvedMoon == null) return;

            // 밤 판정: dayFactor 0~0.25(자정→새벽) 또는 0.75~1.0(저녁→자정)
            bool isNight = smoothDayFactor < 0.25f || smoothDayFactor > 0.75f;

            if (isNight)
            {
                _resolvedMoon.enabled = true;

                // Moon 강도: 한밤중(smoothDayFactor=0 or 1)에 최대, 새벽/저녁에 최소
                float moonFactor;
                if (smoothDayFactor < 0.25f)
                {
                    // 자정(0) → 새벽(0.25): 1 → 0
                    moonFactor = 1f - (smoothDayFactor / 0.25f);
                }
                else
                {
                    // 저녁(0.75) → 자정(1): 0 → 1
                    moonFactor = (smoothDayFactor - 0.75f) / 0.25f;
                }

                // SmoothStep으로 문 등장/퇴장 부드럽게
                float smoothMoonFactor = Mathf.SmoothStep(0f, 1f, moonFactor);

                // 비 오는 날: 달빛 약하게
                float weatherMod = IsRaining() ? _rainLightMultiplier : 1f;

                _resolvedMoon.color = _moonLightColor;
                _resolvedMoon.intensity = _moonIntensity * smoothMoonFactor * weatherMod;
                _resolvedMoon.shadowStrength = _moonShadowStrength * smoothMoonFactor;

                // Moon Light 방향: 태양 반대 방향 (UpdateCelestialRotation에서 설정)
            }
            else
            {
                // 낮: Moon 비활성화
                _resolvedMoon.enabled = false;
            }
        }

        // ================================================================
        // Skybox Lerp (G3-01)
        // ================================================================

        /// <summary>
        /// Procedural Skybox의 파라미터를 부드럽게 전환합니다.
        /// _SkyTint, _GroundColor, _Exposure, _AtmosphereThickness, _SunSize
        /// </summary>
        private void UpdateSkybox(float smoothAmbientT)
        {
            if (!_hasSkybox || _resolvedSkybox == null) return;

            string shaderName = _resolvedSkybox.shader != null ? _resolvedSkybox.shader.name : "";
            if (shaderName != "Skybox/Procedural") return;

            // SkyTint: 낮(밝은 파랑) ↔ 밤(어두운 청색)
            _resolvedSkybox.SetColor("_SkyTint",
                Color.Lerp(_nightSkyTint, _daySkyTint, smoothAmbientT));

            // GroundColor: 낮(회색) ↔ 밤(어두운 회색)
            _resolvedSkybox.SetColor("_GroundColor",
                Color.Lerp(_nightGroundColor, _dayGroundColor, smoothAmbientT));

            // Exposure: 낮(밝음) ↔ 밤(어두움)
            _resolvedSkybox.SetFloat("_Exposure",
                Mathf.Lerp(_nightExposure, _dayExposure, smoothAmbientT));

            // AtmosphereThickness: 낮(얇음) ↔ 밤(두꺼움)
            _resolvedSkybox.SetFloat("_AtmosphereThickness",
                Mathf.Lerp(_nightAtmoThickness, _dayAtmoThickness, smoothAmbientT));

            // SunSize: 낮(크게) ↔ 밤(작게)
            _resolvedSkybox.SetFloat("_SunSize",
                Mathf.Lerp(_nightSunSize, _daySunSize, smoothAmbientT));
        }

        // ================================================================
        // Weather Integration (G3-01)
        // ================================================================

        /// <summary>
        /// 현재 날씨가 Rain인지 확인합니다.
        /// WeatherManager가 없으면 false를 반환합니다.
        /// </summary>
        private bool IsRaining()
        {
            if (_weatherManager == null) return false;

            WeatherManager.WeatherType weather = _weatherManager.CurrentWeather;
            return weather == WeatherManager.WeatherType.Rain;
        }

        /// <summary>
        /// 날씨 변경 시 호출됩니다 (OnWeatherChanged 이벤트 구독).
        /// 비가 오면 낮/밤 전환 효과에 보정을 가합니다.
        /// </summary>
        private void OnWeatherChanged(WeatherManager.WeatherType weatherType)
        {
            if (weatherType == WeatherManager.WeatherType.Rain)
            {
                Debug.Log("[DayNightCycle] 비 오는 날 낮/밤 전환 보정 적용.");
            }
        }

        // ================================================================
        // 포그 진단 [F3] — 1회성 밀도/색 실측 로그 (재발 방지 판별표)
        // ================================================================

        private static bool _fogDiagnosticsLogged = false;
        /// <summary>
        /// [125차 후속21 F3] 포그 적용 지점에서 1회성 호출 — 현재 RenderSettings 실측값 덤프.
        /// </summary>
        private void LogFogDiagnosticsOnce()
        {
            if (_fogDiagnosticsLogged) return;
            _fogDiagnosticsLogged = true;
            Debug.Log($"[DayNightCycle] [125차 후속21 F3] 포그 진단: mode={RenderSettings.fogMode}, enabled={RenderSettings.fog}, " +
                      $"density={RenderSettings.fogDensity:F4}, color={RenderSettings.fogColor} — " +
                      $"Night({_nightFogColor:F2}, {_nightFogDensity:F4}) / Day({_dayFogColor:F2}, {_dayFogDensity:F4})");
        }

        // ================================================================
        // 초기 상태 즉시 적용
        // ================================================================

        /// <summary>
        /// Start()에서 초기 상태를 즉시 적용합니다.
        /// </summary>
        private void ApplyImmediate()
        {
            if (_timeManager == null) return;

            float dayProgress = _timeManager.DayProgress;
            float cosValue = Mathf.Cos(dayProgress * Mathf.PI * 2f);
            float dayFactor = (1f - cosValue) / 2f;
            float smoothDayFactor = Mathf.SmoothStep(0f, 1f, dayFactor);
            float ambientT = (-cosValue + 1f) / 2f;
            float smoothAmbientT = Mathf.SmoothStep(0f, 1f, ambientT);

            // 천체 회전
            UpdateCelestialRotation(smoothDayFactor);

            // 태양 속성
            UpdateSunProperties(smoothDayFactor, 1f);

            // Moon 속성
            UpdateMoonProperties(smoothDayFactor);

            // 환경 설정
            RenderSettings.ambientLight = Color.Lerp(_nightAmbient, _dayAmbient, smoothAmbientT);
            RenderSettings.fogColor = Color.Lerp(_nightFogColor, _dayFogColor, smoothAmbientT);
            RenderSettings.fogDensity = Mathf.Lerp(_nightFogDensity, _dayFogDensity, smoothAmbientT);
            RenderSettings.fog = true;
            LogFogDiagnosticsOnce();   // [125차 후속21 F3] 재발 방지 판별표 — 1회성 밀도/색 실측

            // Skybox
            UpdateSkybox(smoothAmbientT);
        }

        // ================================================================
        // P-2 QA: 밝은 판타지 낮 팔레트 오버라이드 (AmbianceBrightener 연동)
        // ================================================================

        /// <summary>
        /// [P-2 QA] 외부(AmbianceBrightener)가 낮(day) 팔레트를 밝은 값으로 교체할 때 호출한다.
        /// _dayAmbient/_dayFogColor/_dayFogDensity/_noonIntensity를 교체하므로
        /// 이후 Update()/ApplyImmediate()의 Lerp가 밝은 낮 기준으로 수행된다.
        /// → AmbianceBrightener의 1회성 RenderSettings 설정이 이 컴포넌트의
        ///   매 프레임 덮어쓰기로 무효화되는 충돌을, 단일 작성자(DayNightCycle)의
        ///   파라미터 교체로 근본 해결한다. 야간(_night*) 값은 그대로 유지되어
        ///   주야간 사이클도 유지된다.
        /// </summary>
        public void ApplyBrightDayPalette(Color dayAmbient, Color dayFogColor, float dayFogDensity, float noonIntensity)
        {
            _dayAmbient = dayAmbient;
            _dayFogColor = dayFogColor;
            _dayFogDensity = Mathf.Max(0.00001f, dayFogDensity);
            if (noonIntensity > 0f)
                _noonIntensity = noonIntensity;

            // 이미 Start가 지난 뒤라면 즉시 재적용(호출 순서 무관하게 밝기 보장).
            // Start 전이면 _timeManager가 null — 이후 Start()/Update()가 교체된 값을 사용.
            if (_timeManager != null)
                ApplyImmediate();
        }

        // ================================================================
        // 참조 해결
        // ================================================================

        private void ResolveSun()
        {
            if (_sunLight != null)
            {
                _resolvedSun = _sunLight;
                _hasSun = true;
            }
            else
            {
                var found = FindAnyObjectByType<Light>();
                if (found != null && found.type == LightType.Directional)
                {
                    _resolvedSun = found;
                    _hasSun = true;
                    _sunLight = found;
                }
                else
                {
                    Debug.LogWarning("[DayNightCycle] Directional Light를 찾을 수 없습니다.");
                    _hasSun = false;
                }
            }
        }

        private void ResolveMoon()
        {
            if (_moonLight != null)
            {
                _resolvedMoon = _moonLight;
                _hasMoon = true;
            }
            else
            {
                Debug.LogWarning("[DayNightCycle] Moon Light가 설정되지 않았습니다. Moon 기능이 비활성화됩니다.");
                _hasMoon = false;
            }
        }

        private void ResolveSkybox()
        {
            if (_skyboxMaterialOverride != null)
            {
                _resolvedSkybox = _skyboxMaterialOverride;
                _hasSkybox = true;
            }
            else if (RenderSettings.skybox != null)
            {
                _resolvedSkybox = RenderSettings.skybox;
                _hasSkybox = true;
            }
            else
            {
                Debug.LogWarning("[DayNightCycle] Skybox Material을 찾을 수 없습니다. Skybox Lerp가 비활성화됩니다.");
                _hasSkybox = false;
            }
        }

        private void ResolveWeatherManager()
        {
            _weatherManager = WeatherManager.Instance;
            if (_weatherManager != null)
            {
                _weatherManager.OnWeatherChanged += OnWeatherChanged;
                Debug.Log("[DayNightCycle] WeatherManager와 연동되었습니다.");
            }
            else
            {
                Debug.Log("[DayNightCycle] WeatherManager가 없습니다. 날씨 연동 없이 작동합니다.");
            }
        }

        // ================================================================
        // Cleanup
        // ================================================================

        private void OnDestroy()
        {
            // WeatherManager 이벤트 구독 해제
            if (_weatherManager != null)
            {
                _weatherManager.OnWeatherChanged -= OnWeatherChanged;
            }
        }
    }
}