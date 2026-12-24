using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectName.Systems
{
    /// <summary>
    /// G1-05: Weather System — Singleton that manages 5 weather types with
    /// random transitions, smooth fog/lighting interpolation, and wind zone control.
    /// </summary>
    public class WeatherManager : MonoBehaviour
    {
        // ================================================================
        // Singleton
        // ================================================================

        private static WeatherManager _instance;
        private static bool _instanceQuitting;

        public static WeatherManager Instance
        {
            get
            {
                if (_instanceQuitting)
                    return null;

                if (_instance == null)
                {
                    var go = new GameObject("WeatherManager");
                    _instance = go.AddComponent<WeatherManager>();
                    DontDestroyOnLoad(go);
                }

                return _instance;
            }
        }

        // ================================================================
        // Weather Type Enum
        // ================================================================

        public enum WeatherType
        {
            Clear,
            Rain,
            Snow,
            Fog,
            StrongWind
        }

        // ================================================================
        // Events
        // ================================================================

        /// <summary>Fired when weather changes. Parameter = new weather type.</summary>
        public event Action<WeatherType> OnWeatherChanged;

        // ================================================================
        // Serialized Fields
        // ================================================================

        [Header("Timing")]
        [SerializeField] private float _clearMinDuration = 60f;
        [SerializeField] private float _clearMaxDuration = 180f;
        [SerializeField] private float _rainMinDuration = 30f;
        [SerializeField] private float _rainMaxDuration = 90f;
        [SerializeField] private float _snowMinDuration = 40f;
        [SerializeField] private float _snowMaxDuration = 120f;
        [SerializeField] private float _fogMinDuration = 20f;
        [SerializeField] private float _fogMaxDuration = 60f;
        [SerializeField] private float _windMinDuration = 15f;
        [SerializeField] private float _windMaxDuration = 40f;

        [Header("References (optional)")]
        [SerializeField] private Light _directionalLight;

        [Header("Fog")]
        [SerializeField] private float _clearFogDensity = 0.0004f;
        [SerializeField] private float _foggyFogDensity = 0.003f;

        [Header("Lighting")]
        [SerializeField] private float _clearLightIntensity = 1.5f;
        [SerializeField] private float _rainLightIntensity = 0.8f;

        [Header("Wind")]
        [SerializeField] private float _windZoneStrength = 3f;

        [Header("Smooth Transition")]
        [SerializeField] private float _transitionDuration = 3f;

        [Header("Weather Weights (must sum to 100)")]
        [SerializeField] private int _clearWeight = 40;
        [SerializeField] private int _rainWeight = 25;
        [SerializeField] private int _fogWeight = 20;
        [SerializeField] private int _windWeight = 10;
        [SerializeField] private int _snowWeight = 5;

        // ================================================================
        // State
        // ================================================================

        private WeatherType _currentWeather = WeatherType.Clear;
        private float _weatherTimer;
        private float _transitionProgress = 1f; // 1 = fully transitioned
        private float _previousFogDensity;
        private float _previousLightIntensity;
        private float _targetFogDensity;
        private float _targetLightIntensity;
        private WeatherType _previousWeather;
        private WindZone _windZone;
        private bool _hasDirectionalLight;

        // URP Volume-based fog support
        private Volume _volume;
#if UNIVERSAL_RENDERING_PIPELINE
        private bool _useVolumeFog;
#endif

        // ================================================================
        // Public Properties
        // ================================================================

        public WeatherType CurrentWeather
        {
            get => _currentWeather;
            private set
            {
                if (_currentWeather == value) return;
                _previousWeather = _currentWeather;
                _currentWeather = value;
                StartTransition();
                OnWeatherChanged?.Invoke(value);
            }
        }

        public float WeatherTimer => _weatherTimer;
        public float TransitionProgress => _transitionProgress;
        public WeatherType PreviousWeather => _previousWeather;
        public bool IsTransitioning => _transitionProgress < 1f;

        // ================================================================
        // Unity Lifecycle
        // ================================================================

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void OnApplicationQuit()
        {
            _instanceQuitting = true;
        }

        private void Start()
        {
            // Resolve directional light if not set
            if (_directionalLight == null)
            {
                var lights = FindObjectsByType<Light>();
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        _directionalLight = l;
                        break;
                    }
                }
            }

            _hasDirectionalLight = _directionalLight != null;

            // Resolve wind zone
            _windZone = FindAnyObjectByType<WindZone>();

            // URP Volume-based fog: prefer Volume component over RenderSettings
            _volume = FindAnyObjectByType<Volume>();
#if UNIVERSAL_RENDERING_PIPELINE
            _useVolumeFog = _volume != null && _volume.profile != null
                && _volume.profile.Has<global::UnityEngine.Rendering.Universal.Fog>();
#endif

            // Store initial fog/light values for transition targets
            _targetFogDensity = _clearFogDensity;
            _previousFogDensity = GetFogDensity();
            if (_hasDirectionalLight && _directionalLight != null) // [619차] 참조 null 가드 병행 (Unity-null 플래그 잔존 방어)
            {
                _targetLightIntensity = _clearLightIntensity;
                _previousLightIntensity = _directionalLight.intensity;
            }

            // Start with Clear weather
            _currentWeather = WeatherType.Clear;
            _weatherTimer = GetRandomDuration(WeatherType.Clear);
            ApplyWeatherImmediate(WeatherType.Clear);
        }

        private void Update()
        {
            if (_transitionProgress < 1f)
            {
                _transitionProgress += Time.deltaTime / _transitionDuration;
                if (_transitionProgress > 1f)
                    _transitionProgress = 1f;

                // Lerp fog density
                SetFogDensity(Mathf.Lerp(
                    _previousFogDensity, _targetFogDensity, _transitionProgress));

                // Lerp light intensity
                if (_hasDirectionalLight && _directionalLight != null) // [619차] 참조 null 가드 병행
                {
                    _directionalLight.intensity = Mathf.Lerp(
                        _previousLightIntensity, _targetLightIntensity, _transitionProgress);
                }

                // Lerp wind zone strength
                if (_windZone != null)
                {
                    float targetWind = _currentWeather == WeatherType.StrongWind
                        ? _windZoneStrength
                        : 0f;
                    _windZone.windMain = Mathf.Lerp(
                        _previousWeather == WeatherType.StrongWind ? _windZoneStrength : 0f,
                        targetWind,
                        _transitionProgress);
                }
            }

            // Count down weather timer
            _weatherTimer -= Time.deltaTime;

            if (_weatherTimer <= 0f && _transitionProgress >= 1f)
            {
                TransitionToNextWeather();
            }
        }

        // ================================================================
        // Public API
        // ================================================================

        /// <summary>Force a specific weather type, skipping the timer.</summary>
        public void SetWeather(WeatherType weather)
        {
            CurrentWeather = weather;
            _weatherTimer = GetRandomDuration(weather);
        }

        /// <summary>Get the duration range for a weather type (min, max).</summary>
        public Vector2 GetDurationRange(WeatherType weather)
        {
            return weather switch
            {
                WeatherType.Clear => new Vector2(_clearMinDuration, _clearMaxDuration),
                WeatherType.Rain => new Vector2(_rainMinDuration, _rainMaxDuration),
                WeatherType.Snow => new Vector2(_snowMinDuration, _snowMaxDuration),
                WeatherType.Fog => new Vector2(_fogMinDuration, _fogMaxDuration),
                WeatherType.StrongWind => new Vector2(_windMinDuration, _windMaxDuration),
                _ => new Vector2(_clearMinDuration, _clearMaxDuration),
            };
        }

        // ================================================================
        // Internal
        // ================================================================

        private void StartTransition()
        {
            _transitionProgress = 0f;

            // Set target values
            _previousFogDensity = GetFogDensity();
            // [619차] 참조 null 가드 병행 (Unity-null 플래그 잔존 방어)
            _previousLightIntensity = _hasDirectionalLight && _directionalLight != null
                ? _directionalLight.intensity
                : 0f;

            _targetFogDensity = GetTargetFogDensity(_currentWeather);
            _targetLightIntensity = GetTargetLightIntensity(_currentWeather);
        }

        private void ApplyWeatherImmediate(WeatherType weather)
        {
            SetFogDensity(GetTargetFogDensity(weather));
            if (_hasDirectionalLight && _directionalLight != null) // [619차] 참조 null 가드 병행
                _directionalLight.intensity = GetTargetLightIntensity(weather);
            if (_windZone != null)
                _windZone.windMain = weather == WeatherType.StrongWind ? _windZoneStrength : 0f;
        }

        private float GetTargetFogDensity(WeatherType weather)
        {
            return weather switch
            {
                WeatherType.Fog => _foggyFogDensity,
                WeatherType.Rain => _clearFogDensity * 1.5f,
                _ => _clearFogDensity,
            };
        }

        private float GetTargetLightIntensity(WeatherType weather)
        {
            return weather switch
            {
                WeatherType.Rain => _rainLightIntensity,
                WeatherType.Fog => _rainLightIntensity,
                _ => _clearLightIntensity,
            };
        }

        private void TransitionToNextWeather()
        {
            WeatherType next = PickRandomWeather();

            // Store previous values for smooth transition
            _previousFogDensity = GetFogDensity();
            // [619차] 참조 null 가드 병행 (Unity-null 플래그 잔존 방어 — NRE 스팸 발화점)
            _previousLightIntensity = _hasDirectionalLight && _directionalLight != null
                ? _directionalLight.intensity
                : 0f;
            _previousWeather = _currentWeather;

            _currentWeather = next;
            _weatherTimer = GetRandomDuration(next);
            _transitionProgress = 0f;

            _targetFogDensity = GetTargetFogDensity(next);
            _targetLightIntensity = GetTargetLightIntensity(next);

            OnWeatherChanged?.Invoke(next);
        }

        private WeatherType PickRandomWeather()
        {
            int totalWeight = _clearWeight + _rainWeight + _fogWeight + _windWeight + _snowWeight;
            int roll = UnityEngine.Random.Range(0, totalWeight);

            if (roll < _clearWeight) return WeatherType.Clear;
            roll -= _clearWeight;
            if (roll < _rainWeight) return WeatherType.Rain;
            roll -= _rainWeight;
            if (roll < _fogWeight) return WeatherType.Fog;
            roll -= _fogWeight;
            if (roll < _windWeight) return WeatherType.StrongWind;

            return WeatherType.Snow;
        }

        private float GetRandomDuration(WeatherType weather)
        {
            Vector2 range = GetDurationRange(weather);
            return UnityEngine.Random.Range(range.x, range.y);
        }

        // ================================================================
        // URP Volume Fog Helpers
        // ================================================================

        /// <summary>Set fog density via Volume Fog override (URP) or fallback to RenderSettings.</summary>
        private void SetFogDensity(float density)
        {
#if UNIVERSAL_RENDERING_PIPELINE
            if (_useVolumeFog && _volume != null && _volume.profile != null
                && _volume.profile.TryGet<global::UnityEngine.Rendering.Universal.Fog>(out var fog))
            {
                fog.density.value = density;
                return;
            }
#endif
            RenderSettings.fogDensity = density;
        }

        /// <summary>Get current fog density from Volume Fog override (URP) or RenderSettings.</summary>
        private float GetFogDensity()
        {
#if UNIVERSAL_RENDERING_PIPELINE
            if (_useVolumeFog && _volume != null && _volume.profile != null
                && _volume.profile.TryGet<global::UnityEngine.Rendering.Universal.Fog>(out var fog))
            {
                return fog.density.value;
            }
#endif
            return RenderSettings.fogDensity;
        }

        // ================================================================
        // Editor helpers (accessed via reflection in tests)
        // ================================================================

        internal void SetLightReference(Light light)
        {
            _directionalLight = light;
            _hasDirectionalLight = light != null;
        }

        internal void SetWindZone(WindZone zone)
        {
            _windZone = zone;
        }

        internal void SetTimer(float value)
        {
            _weatherTimer = value;
        }

        internal void SetTransitionProgress(float value)
        {
            _transitionProgress = value;
        }
    }
}