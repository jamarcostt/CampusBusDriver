using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;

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

        [Header("Cooperative Split-Screen")]
        [SerializeField] private bool _isCoopMode;
        [SerializeField] private CoopPlayerSlot _coopSlot;
        [SerializeField] private int _renderFrameParity = -1;
        [SerializeField] private bool _ownsRuntimeRenderTexture;

        [Header("GPS")]
        [SerializeField] private ShiftSessionController _sessionController;
        [SerializeField] private TrafficNetworkSceneAnchor _trafficAnchor;
        [SerializeField] private MinimapGpsLineGraphic _gpsLineGraphic;
        [SerializeField] private Color _gpsLineColor = new Color(1f, 0.86f, 0.12f, 0.96f);
        [SerializeField, Min(1f)] private float _gpsLineWidthPx = 4.2f;
        [SerializeField, Min(0.5f)] private float _gpsRecomputeDistanceMeters = 8.0f;
        [SerializeField, Min(1f)] private float _gpsArrivalClearDistanceMeters = 14.0f;

        private readonly List<(StopZoneTrigger trigger, RectTransform blip)> _stopBlips =
            new List<(StopZoneTrigger, RectTransform)>();
        private readonly Dictionary<int, StopZoneTrigger> _stopTriggersByIndex =
            new Dictionary<int, StopZoneTrigger>();
        private readonly TrafficGpsRoutePlanner _gpsPlanner = new TrafficGpsRoutePlanner();
        private readonly List<TrafficPoint3> _gpsWorldWaypoints = new List<TrafficPoint3>(128);
        private readonly List<Vector2> _gpsUiPoints = new List<Vector2>(128);

        private TrafficNetworkGraph _cachedTrafficGraph;
        private int _lastGpsStopIndex = int.MinValue;
        private Vector3 _lastGpsComputePos;
        private bool _hasGpsRoute;
        private bool _hasGpsUiPoints;
        private Vector3 _lastGpsUiPos;
        private float _lastGpsUiYaw;
        private Vector2 _lastGpsUiRectSize;
        private bool _hasUpdatedBlipsOnce;
        private Vector3 _lastBlipsPos;
        private float _lastBlipsYaw;
        private Vector2 _lastBlipsRectSize;

        private Transform _lanPartnerTransform;
        private RectTransform _lanPartnerBlip;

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

        /// <summary>Indica si el minimapa esta configurado para un jugador cooperativo.</summary>
        public bool IsCoopMode => _isCoopMode;

        /// <summary>Franja de jugador cooperativo asociada al minimapa.</summary>
        public CoopPlayerSlot CoopSlot => _coopSlot;

        /// <summary>Paridad de frame exigida para renderizar (-1 desactivada).</summary>
        public int RenderFrameParity => _renderFrameParity;

        /// <summary>Transform seguido por la camara del minimapa.</summary>
        public Transform TargetTransform => _target;

        /// <summary>Blip del autobus remoto proyectado sobre el minimapa en modo LAN.</summary>
        public RectTransform LanPartnerBlip => _lanPartnerBlip;

        /// <summary>Camara ortografica del minimapa.</summary>
        public UnityEngine.Camera MinimapCamera => _minimapCamera;

        /// <summary>
        /// Reconfigura el minimapa para seguir a un jugador cooperativo alternando su render con el otro jugador.
        /// </summary>
        public void ConfigureForCoopPlayer(
            CoopPlayerSlot slot,
            Transform target,
            UnityEngine.Camera minimapCamera,
            RenderTexture renderTexture,
            float renderFrequencyHz = 14f,
            int renderFrameParity = -1,
            bool ownsRenderTexture = false)
        {
            _isCoopMode = true;
            _coopSlot = slot;
            _target = target;
            _minimapCamera = minimapCamera;
            _renderFrequencyHz = Mathf.Max(1f, renderFrequencyHz);
            _renderFrameParity = renderFrameParity;
            _ownsRuntimeRenderTexture = ownsRenderTexture;
            _useOnDemandRendering = true;

            if (renderTexture != null)
            {
                _renderTexture = renderTexture;
                if (!_renderTexture.IsCreated())
                {
                    _renderTexture.Create();
                }

                if (_minimapCamera != null)
                {
                    _minimapCamera.targetTexture = _renderTexture;
                }

                if (_mapImage != null)
                {
                    _mapImage.texture = _renderTexture;
                }
            }

            _hasRenderedOnce = false;
            _lastGpsStopIndex = int.MinValue;
            _hasGpsRoute = false;
            _hasGpsUiPoints = false;
            _hasUpdatedBlipsOnce = false;
            _renderTimer = 0f;
            _lastRenderTargetPos = Vector3.positiveInfinity;
            _lastRenderTargetYaw = float.PositiveInfinity;
            _lastGpsComputePos = Vector3.positiveInfinity;
            _lastGpsUiPos = Vector3.positiveInfinity;
            _lastGpsUiYaw = float.PositiveInfinity;
            _lastBlipsPos = Vector3.positiveInfinity;
            _lastBlipsYaw = float.PositiveInfinity;

            if (_renderTexture != null && _mapImage != null)
            {
                _mapImage.texture = _renderTexture;
            }

            ConfigureMinimapCamera();
            EnsureGpsLineGraphic();

            if (_target != null)
            {
                UpdateCameraAndPlayerTransform(_target.position, _target.eulerAngles.y);
                RenderMinimapNow();
            }
        }

        /// <summary>
        /// Configura el minimapa para seguir al autobus local y proyectar el autobus remoto en modo LAN.
        /// </summary>
        public void ConfigureForLanPlayer(
            CoopPlayerSlot localSlot,
            Transform localBus,
            Transform partnerBus)
        {
            _isCoopMode = true;
            _coopSlot = localSlot;
            _target = localBus;
            _renderFrequencyHz = 18f;
            _renderFrameParity = -1;
            _useOnDemandRendering = true;

            SetLanPartnerTransform(partnerBus);

            _hasRenderedOnce = false;
            _lastGpsStopIndex = int.MinValue;
            _hasGpsRoute = false;
            _hasGpsUiPoints = false;
            _hasUpdatedBlipsOnce = false;
            _renderTimer = 0f;
            _lastRenderTargetPos = Vector3.positiveInfinity;
            _lastRenderTargetYaw = float.PositiveInfinity;
            _lastGpsComputePos = Vector3.positiveInfinity;
            _lastGpsUiPos = Vector3.positiveInfinity;
            _lastGpsUiYaw = float.PositiveInfinity;
            _lastBlipsPos = Vector3.positiveInfinity;
            _lastBlipsYaw = float.PositiveInfinity;

            ConfigureMinimapCamera();
            EnsureGpsLineGraphic();

            if (_target != null)
            {
                UpdateCameraAndPlayerTransform(_target.position, _target.eulerAngles.y);
                RenderMinimapNow();
            }
        }

        /// <summary>
        /// Crea o reutiliza el blip del autobus remoto y lo enlaza al transform indicado.
        /// </summary>
        public void SetLanPartnerTransform(Transform partnerBus)
        {
            _lanPartnerTransform = partnerBus;

            if (_lanPartnerBlip == null && _markersContainer != null)
            {
                Transform existing = _markersContainer.Find("LanPartnerBlip");
                if (existing != null)
                {
                    _lanPartnerBlip = existing as RectTransform;
                }
            }

            if (_lanPartnerBlip == null && _markersContainer != null)
            {
                GameObject blipGo = new GameObject("LanPartnerBlip", typeof(RectTransform));
                blipGo.transform.SetParent(_markersContainer, false);

                RectTransform rect = blipGo.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(12f, 12f);
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                Image image = blipGo.AddComponent<Image>();
                image.color = new Color(0.22f, 0.74f, 0.97f, 1f);
                image.raycastTarget = false;

                _lanPartnerBlip = rect;
            }

            if (_lanPartnerBlip != null && partnerBus == null)
            {
                _lanPartnerBlip.gameObject.SetActive(false);
            }
        }

        private void UpdateLanPartnerBlipProjection(Vector3 targetPos, float cameraYawDeg)
        {
            if (_lanPartnerBlip == null || _markersContainer == null)
            {
                return;
            }

            bool visible = _lanPartnerTransform != null;
            if (visible)
            {
                Rect rect = _markersContainer.rect;
                Vector2 rectSize = rect.size;
                float halfW = rectSize.x * 0.5f;
                float halfH = rectSize.y * 0.5f;
                float worldHalfSpan = Mathf.Max(1f, _orthographicSize);

                float rad = cameraYawDeg * Mathf.Deg2Rad;
                float cos = Mathf.Cos(rad);
                float sin = Mathf.Sin(rad);

                Vector3 delta = _lanPartnerTransform.position - targetPos;
                float rx = delta.x * cos - delta.z * sin;
                float rz = delta.x * sin + delta.z * cos;
                float nx = rx / worldHalfSpan;
                float ny = rz / worldHalfSpan;

                visible = Mathf.Abs(nx) <= 0.96f && Mathf.Abs(ny) <= 0.96f;
                if (visible)
                {
                    _lanPartnerBlip.anchoredPosition = new Vector2(nx * halfW, ny * halfH);
                }
            }

            if (_lanPartnerBlip.gameObject.activeSelf != visible)
            {
                _lanPartnerBlip.gameObject.SetActive(visible);
            }
        }

        /// <summary>Reconstruye los blips de parada eliminando cualquier duplicado previo.</summary>
        public void RebuildStopBlips()
        {
            BuildStopBlips();
        }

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
            EnsureGpsLineGraphic();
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
            float yawForOverlay = _rotateWithTarget ? targetYaw : 0f;
            UpdateStopBlips(targetPos, yawForOverlay);
            UpdateGpsRoute(targetPos, _target.forward, yawForOverlay);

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
                    bool parityMismatch = _hasRenderedOnce &&
                                          _renderFrameParity >= 0 &&
                                          (Time.frameCount & 1) != (_renderFrameParity & 1);
                    if (!parityMismatch)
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

            if (_ownsRuntimeRenderTexture && _renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }

        private void ResolveReferences()
        {
            if (_target == null)
            {
                BusController bus = FindAnyObjectByType<BusController>();
                if (bus != null)
                {
                    _target = bus.transform;
                }
            }

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_trafficAnchor == null)
            {
                _trafficAnchor = FindAnyObjectByType<TrafficNetworkSceneAnchor>();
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

            for (int i = _markersContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = _markersContainer.GetChild(i);
                if (child != null && child.name.StartsWith("StopBlip_", StringComparison.Ordinal))
                {
                    Destroy(child.gameObject);
                }
            }

            _stopBlips.Clear();
            _stopTriggersByIndex.Clear();
            if (_blipSprite != null)
            {
                Destroy(_blipSprite);
                _blipSprite = null;
            }

            if (_blipTexture != null)
            {
                Destroy(_blipTexture);
                _blipTexture = null;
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

            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>();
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
                _stopTriggersByIndex[triggers[i].StopIndex] = triggers[i];
            }
        }

        private void EnsureGpsLineGraphic()
        {
            if (_markersContainer == null)
            {
                return;
            }

            if (_markersContainer.GetComponent<RectMask2D>() == null &&
                _markersContainer.GetComponent<Mask>() == null)
            {
                _markersContainer.gameObject.AddComponent<RectMask2D>();
            }

            if (_gpsLineGraphic == null)
            {
                Transform existing = _markersContainer.Find("GpsRouteLine");
                if (existing != null)
                {
                    _gpsLineGraphic = existing.GetComponent<MinimapGpsLineGraphic>();
                }
            }

            if (_gpsLineGraphic == null)
            {
                GameObject lineGo = new GameObject("GpsRouteLine", typeof(RectTransform), typeof(MinimapGpsLineGraphic));
                lineGo.transform.SetParent(_markersContainer, false);
                lineGo.transform.SetAsFirstSibling();

                RectTransform rt = lineGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;

                _gpsLineGraphic = lineGo.GetComponent<MinimapGpsLineGraphic>();
            }

            _gpsLineGraphic.color = _gpsLineColor;
            _gpsLineGraphic.LineWidth = _gpsLineWidthPx;
            _gpsLineGraphic.raycastTarget = false;
        }

        private void UpdateGpsRoute(Vector3 targetPos, Vector3 targetForward, float cameraYawDeg)
        {
            if (_gpsLineGraphic == null || _markersContainer == null)
            {
                return;
            }

            if (_sessionController == null || _trafficAnchor == null)
            {
                if (_hasGpsUiPoints)
                {
                    _hasGpsUiPoints = false;
                    _gpsLineGraphic.ClearPoints();
                }
                return;
            }

            int nextStopIndex = _isCoopMode
                ? _sessionController.GetPlayerNextExpectedStopIndex(_coopSlot)
                : _sessionController.NextExpectedStopIndex;
            if (!_stopTriggersByIndex.TryGetValue(nextStopIndex, out StopZoneTrigger stopTrigger) || stopTrigger == null)
            {
                if (_hasGpsUiPoints)
                {
                    _hasGpsUiPoints = false;
                    _gpsLineGraphic.ClearPoints();
                }
                return;
            }

            Vector3 stopPos = stopTrigger.transform.position;
            float dxStop = stopPos.x - targetPos.x;
            float dzStop = stopPos.z - targetPos.z;
            float distSqToStop = dxStop * dxStop + dzStop * dzStop;
            bool inTargetStopZone = _isCoopMode
                ? _sessionController.IsPlayerInAnyStopZone(_coopSlot) &&
                  _sessionController.GetPlayerCurrentStopIndex(_coopSlot) == nextStopIndex
                : _sessionController.IsBusInAnyStopZone && _sessionController.CurrentStopIndex == nextStopIndex;
            if (inTargetStopZone || distSqToStop <= _gpsArrivalClearDistanceMeters * _gpsArrivalClearDistanceMeters)
            {
                _lastGpsStopIndex = nextStopIndex;
                _hasGpsRoute = false;
                _gpsWorldWaypoints.Clear();
                if (_hasGpsUiPoints)
                {
                    _hasGpsUiPoints = false;
                    _gpsLineGraphic.ClearPoints();
                }
                return;
            }

            if (_cachedTrafficGraph == null)
            {
                _cachedTrafficGraph = _trafficAnchor.GetOrBuildGraph();
            }

            if (_cachedTrafficGraph == null || _cachedTrafficGraph.Lanes.Count == 0)
            {
                if (_hasGpsUiPoints)
                {
                    _hasGpsUiPoints = false;
                    _gpsLineGraphic.ClearPoints();
                }
                return;
            }

            float recomputeDistSq = _gpsRecomputeDistanceMeters * _gpsRecomputeDistanceMeters;
            bool stopChanged = nextStopIndex != _lastGpsStopIndex;
            bool movedEnough = !_hasGpsRoute || (targetPos - _lastGpsComputePos).sqrMagnitude >= recomputeDistSq;
            bool routeRecomputed = false;

            if (stopChanged || movedEnough)
            {
                _lastGpsStopIndex = nextStopIndex;
                _lastGpsComputePos = targetPos;
                _hasGpsRoute = _gpsPlanner.TryFindRouteWithMainCorridorFallback(
                    _cachedTrafficGraph,
                    new TrafficPoint3(targetPos.x, targetPos.y, targetPos.z),
                    new TrafficPoint3(targetForward.x, 0f, targetForward.z),
                    new TrafficPoint3(stopTrigger.transform.position.x, stopTrigger.transform.position.y, stopTrigger.transform.position.z),
                    _sessionController.IsReturnLegActive,
                    _gpsWorldWaypoints);
                routeRecomputed = true;
            }

            if (!_hasGpsRoute || _gpsWorldWaypoints.Count < 2)
            {
                if (_hasGpsUiPoints)
                {
                    _hasGpsUiPoints = false;
                    _gpsLineGraphic.ClearPoints();
                }
                return;
            }

            Rect rect = _markersContainer.rect;
            Vector2 rectSize = rect.size;
            if (!routeRecomputed &&
                _hasGpsUiPoints &&
                (targetPos - _lastGpsUiPos).sqrMagnitude < 0.0225f &&
                Mathf.Abs(Mathf.DeltaAngle(cameraYawDeg, _lastGpsUiYaw)) < 0.4f &&
                rectSize == _lastGpsUiRectSize)
            {
                return;
            }

            float halfW = rect.width * 0.5f;
            float halfH = rect.height * 0.5f;
            float worldHalfSpan = Mathf.Max(1f, _orthographicSize);

            float rad = cameraYawDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            _gpsUiPoints.Clear();
            for (int i = 0; i < _gpsWorldWaypoints.Count; i++)
            {
                TrafficPoint3 wp = _gpsWorldWaypoints[i];
                float dx = wp.X - targetPos.x;
                float dz = wp.Z - targetPos.z;
                float rx = dx * cos - dz * sin;
                float rz = dx * sin + dz * cos;

                _gpsUiPoints.Add(new Vector2((rx / worldHalfSpan) * halfW, (rz / worldHalfSpan) * halfH));
            }

            _hasGpsUiPoints = true;
            _lastGpsUiPos = targetPos;
            _lastGpsUiYaw = cameraYawDeg;
            _lastGpsUiRectSize = rectSize;
            _gpsLineGraphic.SetPoints(_gpsUiPoints);
        }

        private void UpdateStopBlips(Vector3 targetPos, float cameraYawDeg)
        {
            if (_markersContainer == null)
            {
                return;
            }

            UpdateLanPartnerBlipProjection(targetPos, cameraYawDeg);

            if (_stopBlips.Count == 0)
            {
                return;
            }

            Rect rect = _markersContainer.rect;
            Vector2 rectSize = rect.size;
            if (_hasUpdatedBlipsOnce &&
                (targetPos - _lastBlipsPos).sqrMagnitude < 0.0225f &&
                Mathf.Abs(Mathf.DeltaAngle(cameraYawDeg, _lastBlipsYaw)) < 0.4f &&
                rectSize == _lastBlipsRectSize)
            {
                return;
            }

            _hasUpdatedBlipsOnce = true;
            _lastBlipsPos = targetPos;
            _lastBlipsYaw = cameraYawDeg;
            _lastBlipsRectSize = rectSize;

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
                if (blip.gameObject.activeSelf != inView)
                {
                    blip.gameObject.SetActive(inView);
                }
                if (inView)
                {
                    blip.anchoredPosition = new Vector2(nx * halfW, ny * halfH);
                }
            }
        }
    }
}
