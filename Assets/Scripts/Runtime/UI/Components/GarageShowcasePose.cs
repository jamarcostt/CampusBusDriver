using UnityEngine;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Alterna entre la pose de cámara de Inicio (autobús a la derecha) y la del Garaje
    /// (autobús a la izquierda) sin tocar la rotación del autobús, por lo que el giro
    /// automático y el arrastre manual siguen funcionando con normalidad.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GarageShowcasePose : MonoBehaviour
    {
        [SerializeField] private MainMenuUIController _menuController;
        [SerializeField] private Transform _cameraTransform;
        [SerializeField] private Vector3 _startPosition;
        [SerializeField] private Quaternion _startRotation;
        [SerializeField] private Vector3 _hubPosition;
        [SerializeField] private Quaternion _hubRotation;

        private bool _isSubscribed;

        /// <summary>
        /// Configura las poses de cámara y aplica la correspondiente a la sección actual.
        /// </summary>
        public void Configure(
            MainMenuUIController menuController,
            Transform cameraTransform,
            Vector3 startPosition,
            Quaternion startRotation,
            Vector3 hubPosition,
            Quaternion hubRotation)
        {
            Unsubscribe();
            _menuController = menuController;
            _cameraTransform = cameraTransform;
            _startPosition = startPosition;
            _startRotation = startRotation;
            _hubPosition = hubPosition;
            _hubRotation = hubRotation;

            Subscribe();
            ApplyForSection(menuController != null ? menuController.CurrentSection : MainMenuSection.Start);
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_isSubscribed || _menuController == null)
            {
                return;
            }

            _menuController.OnSectionChanged += HandleSectionChanged;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_menuController != null)
            {
                _menuController.OnSectionChanged -= HandleSectionChanged;
            }

            _isSubscribed = false;
        }

        private void HandleSectionChanged(MainMenuSection section)
        {
            ApplyForSection(section);
        }

        private void ApplyForSection(MainMenuSection section)
        {
            if (_cameraTransform == null)
            {
                return;
            }

            if (section == MainMenuSection.Start)
            {
                _cameraTransform.SetPositionAndRotation(_startPosition, _startRotation);
            }
            else
            {
                _cameraTransform.SetPositionAndRotation(_hubPosition, _hubRotation);
            }
        }
    }
}
