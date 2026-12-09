using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Stops;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del minimapa cenital mediante cámara ortográfica y RenderTexture.
    /// Sigue al autobús y proyecta marcadores de las paradas de la línea sobre el HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public class MinimapController : MonoBehaviour
    {
        [Header("Target & Camera")]
        [SerializeField] private Transform _target;
        [SerializeField] private UnityEngine.Camera _minimapCamera;
        [SerializeField] private float _cameraHeight = 160f;
        [SerializeField] private float _orthographicSize = 95f;
        [SerializeField] private bool _rotateWithTarget = true;

        [Header("UI Bindings")]
        [SerializeField] private RawImage _mapImage;
        [SerializeField] private RectTransform _playerIcon;
        [SerializeField] private RectTransform _markersContainer;
        [SerializeField] private RenderTexture _renderTexture;

        [Header("Performance")]
        [SerializeField, Min(1f)] private float _renderFrequencyHz = 18f;
        [SerializeField, Min(0f)] private float _minPositionDeltaMeters = 0.20f;
        [SerializeField, Min(0f)] private float _minYawDeltaDegrees = 0.75f;
        [SerializeField] private bool _useOnDemandRendering = true;

        private readonly List<(StopZoneTrigger trigger, RectTransform blip)> _stopBlips =
            new List<(StopZoneTrigger, RectTransform)>();

        private Texture2D _arrowTexture;
        private Sprite _arrowSprite;
        private Texture2D _blipTexture;
        private Sprite _blipSprite;
        private float _renderTimer;
        private Vector3 _lastRenderTargetPos;
        private float _lastRenderTargetYaw;
        private bool _hasRenderedOnce;

        public float RenderFrequencyHz => _renderFrequencyHz;
        public bool UseOnDemandRendering => _useOnDemandRendering;
        public int ManualRenderCount { get; private set; }

        public void RenderMinimapNow()
        {
            if (_minimapCamera == null)
            {
                return;
            }

            _minimapCamera.Render();
            ManualRenderCount++;
            _renderTimer = 0f;

            if (_target != null)
            {
                _lastRenderTargetPos = _target.position;
                _lastRenderTargetYaw = _target.eulerAngles.y;
                _hasRenderedOnce = true;
            }
        }

        private void Awake()
        {
            ResolveReferences();
            ConfigureMinimapCamera();
            EnsureRenderTexture();
            EnsurePlayerIconSprite();
            BuildStopBlips();
        }

        private void Start()
        {
            if (_useOnDemandRendering && _minimapCamera != null)
            {
                _minimapCamera.enabled = false;
                if (!_hasRenderedOnce)
                {
                    if (_target != null)
                    {
                        UpdateCameraAndPlayerTransform(_target.position, _target.eulerAngles.y);
                    }

                    RenderMinimapNow();
                }
            }
        }

        private void LateUpdate()
        {
            if (_target == null || _minimapCamera == null)
            {
                return;
            }

            Vector3 targetPos = _target.position;
            float targetYaw = _target.eulerAngles.y;
            UpdateCameraAndPlayerTransform(targetPos, targetYaw);
            UpdateStopBlips(targetPos, _rotateWithTarget ? targetYaw : 0f);

            if (_useOnDemandRendering)
            {
                if (_minimapCamera.enabled)
                {
                    _minimapCamera.enabled = false;
                }

                _renderTimer += Time.unscaledDeltaTime;
                float minInterval = 1f / Mathf.Max(1f, _renderFrequencyHz);
                if (_renderTimer >= minInterval)
                {
                    float minPosSq = _minPositionDeltaMeters * _minPositionDeltaMeters;
                    bool posChanged = (targetPos - _lastRenderTargetPos).sqrMagnitude >= minPosSq;
                    bool yawChanged = Mathf.Abs(Mathf.DeltaAngle(_lastRenderTargetYaw, targetYaw)) >= _minYawDeltaDegrees;
                    if (!_hasRenderedOnce || posChanged || yawChanged || _renderTimer >= 0.5f)
                    {
                        RenderMinimapNow();
                    }
                }
            }
        }

        private void UpdateCameraAndPlayerTransform(Vector3 targetPos, float targetYaw)
        {
            _minimapCamera.transform.position = new Vector3(targetPos.x, targetPos.y + _cameraHeight, targetPos.z);

            if (_rotateWithTarget)
            {
                _minimapCamera.transform.rotation = Quaternion.Euler(90f, targetYaw, 0f);
                if (_playerIcon != null)
                {
                    _playerIcon.localRotation = Quaternion.identity;
                }
            }
            else
            {
                _minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                if (_playerIcon != null)
                {
                    _playerIcon.localRotation = Quaternion.Euler(0f, 0f, -targetYaw);
                }
            }
        }

        private void OnDestroy()
        {
            if (_arrowSprite != null) Destroy(_arrowSprite);
            if (_arrowTexture != null) Destroy(_arrowTexture);
            if (_blipSprite != null) Destroy(_blipSprite);
            if (_blipTexture != null) Destroy(_blipTexture);
        }

        private void ResolveReferences()
        {
            if (_target == null)
            {
                BusController bus = FindFirstObjectByType<BusController>();
                if (bus != null)
                {
                    _target = bus.transform;
                }
            }

            if (_minimapCamera != null)
            {
                _minimapCamera.orthographic = true;
                _minimapCamera.orthographicSize = _orthographicSize;
            }
        }

        private void ConfigureMinimapCamera()
        {
            if (_minimapCamera == null)
            {
                return;
            }

            UniversalAdditionalCameraData additionalData = _minimapCamera.GetComponent<UniversalAdditionalCameraData>();
            if (additionalData == null)
            {
                additionalData = _minimapCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            }

            if (additionalData != null)
            {
                additionalData.renderShadows = false;
                additionalData.renderPostProcessing = false;
                additionalData.requiresDepthOption = CameraOverrideOption.Off;
                additionalData.requiresColorOption = CameraOverrideOption.Off;
            }

            if (_useOnDemandRendering)
            {
                _minimapCamera.enabled = false;
            }
        }

        private void EnsureRenderTexture()
        {
            if (_minimapCamera == null || _mapImage == null)
            {
                return;
            }

            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
                {
                    name = "MinimapRuntimeRT",
                    filterMode = FilterMode.Bilinear,
                    useMipMap = false,
                    autoGenerateMips = false
                };
            }

            if (!_renderTexture.IsCreated())
            {
                _renderTexture.Create();
            }

            _minimapCamera.targetTexture = _renderTexture;
            _mapImage.texture = _renderTexture;
        }

        private void EnsurePlayerIconSprite()
        {
            if (_playerIcon == null)
            {
                return;
            }

            Image img = _playerIcon.GetComponent<Image>();
            if (img == null || img.sprite != null)
            {
                return;
            }

            const int size = 32;
            _arrowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color fill = new Color(0.15f, 0.85f, 1f, 1f);
            Color border = new Color(0.05f, 0.15f, 0.25f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                float halfWidth = (1f - ny) * 0.44f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((float)x / (size - 1) - 0.5f);
                    if (ny >= 0.12f && nx <= halfWidth)
                    {
                        bool isEdge = nx >= halfWidth - 0.08f || ny <= 0.20f;
                        _arrowTexture.SetPixel(x, y, isEdge ? border : fill);
                    }
                    else
                    {
                        _arrowTexture.SetPixel(x, y, clear);
                    }
                }
            }

            _arrowTexture.Apply();
            _arrowSprite = Sprite.Create(_arrowTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            img.sprite = _arrowSprite;
        }

        private void BuildStopBlips()
        {
            if (_markersContainer == null)
            {
                return;
            }

            _blipTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f));
                    _blipTexture.SetPixel(x, y, d <= 6.5f ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            _blipTexture.Apply();
            _blipSprite = Sprite.Create(_blipTexture, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));

            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>(FindObjectsSortMode.None);
            for (int i = 0; i < triggers.Length; i++)
            {
                GameObject blipGo = new GameObject($"StopBlip_{triggers[i].StopId}");
                blipGo.transform.SetParent(_markersContainer, false);

                RectTransform rt = blipGo.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(10f, 10f);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                Image img = blipGo.AddComponent<Image>();
                img.sprite = _blipSprite;
                img.color = new Color(1f, 0.72f, 0.1f, 0.95f);
                img.raycastTarget = false;

                _stopBlips.Add((triggers[i], rt));
            }
        }

        private void UpdateStopBlips(Vector3 targetPos, float cameraYawDeg)
        {
            if (_markersContainer == null || _stopBlips.Count == 0)
            {
                return;
            }

            Rect rect = _markersContainer.rect;
            float halfW = rect.width * 0.5f;
            float halfH = rect.height * 0.5f;
            float worldHalfSpan = Mathf.Max(1f, _orthographicSize);

            float rad = cameraYawDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            for (int i = 0; i < _stopBlips.Count; i++)
            {
                (StopZoneTrigger trigger, RectTransform blip) = _stopBlips[i];
                if (trigger == null || blip == null)
                {
                    continue;
                }

                Vector3 delta = trigger.transform.position - targetPos;
                float rx = delta.x * cos - delta.z * sin;
                float rz = delta.x * sin + delta.z * cos;

                float nx = rx / worldHalfSpan;
                float ny = rz / worldHalfSpan;

                bool inView = Mathf.Abs(nx) <= 0.96f && Mathf.Abs(ny) <= 0.96f;
                blip.gameObject.SetActive(inView);
                if (inView)
                {
                    blip.anchoredPosition = new Vector2(nx * halfW, ny * halfH);
                }
            }
        }
    }
}
