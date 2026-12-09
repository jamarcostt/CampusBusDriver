using UnityEngine;
using UnityEngine.EventSystems;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Zona interactiva de arrastre que permite rotar manualmente el autobús 3D del garaje (INT-05).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BusShowcaseDragZone : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private GarageBusShowcaseController _showcaseController;
        [SerializeField] private float _sensitivity = 0.20f;
        [SerializeField] private float _smoothingSpeed = 14f;
        [SerializeField] private float _maxDeltaDegreesPerDrag = 24f;
        [SerializeField] private float _maxInertiaSpeedDegPerSec = 240f;

        private float _pendingDeltaYaw;
        private float _dragVelocityDegPerSec;
        private float _lastDragUnscaledTime;

        /// <summary>
        /// Configura el controlador de exhibición y la sensibilidad del arrastre.
        /// </summary>
        public void Configure(GarageBusShowcaseController showcaseController, float sensitivity = 0.20f)
        {
            _showcaseController = showcaseController;
            _sensitivity = sensitivity;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragVelocityDegPerSec = 0f;
            _lastDragUnscaledTime = Time.unscaledTime;

            if (_showcaseController != null)
            {
                _showcaseController.SetManualDragActive(true);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_showcaseController == null || eventData == null)
            {
                return;
            }

            float deltaYaw = Mathf.Clamp(
                -eventData.delta.x * _sensitivity,
                -_maxDeltaDegreesPerDrag,
                _maxDeltaDegreesPerDrag);

            if (Application.isPlaying)
            {
                _pendingDeltaYaw += deltaYaw;

                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.008f);
                float instantVelocity = Mathf.Clamp(
                    deltaYaw / dt,
                    -_maxInertiaSpeedDegPerSec,
                    _maxInertiaSpeedDegPerSec);
                float blend = 1f - Mathf.Exp(-12f * dt);
                _dragVelocityDegPerSec = Mathf.Lerp(_dragVelocityDegPerSec, instantVelocity, blend);
                _lastDragUnscaledTime = Time.unscaledTime;
            }
            else
            {
                _showcaseController.RotateManual(deltaYaw);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            float releaseVelocity = 0f;
            if (Application.isPlaying && (Time.unscaledTime - _lastDragUnscaledTime) <= 0.08f)
            {
                releaseVelocity = _dragVelocityDegPerSec;
            }

            _dragVelocityDegPerSec = 0f;

            if (_showcaseController != null)
            {
                _showcaseController.ReleaseManualDragWithInertia(releaseVelocity);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || Mathf.Abs(_pendingDeltaYaw) <= 0.0001f)
            {
                return;
            }

            float step = _pendingDeltaYaw * (1f - Mathf.Exp(-_smoothingSpeed * Time.unscaledDeltaTime));
            if (_showcaseController != null)
            {
                _showcaseController.RotateManual(step);
            }

            _pendingDeltaYaw -= step;
        }
    }
}
