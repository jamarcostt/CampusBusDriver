using UnityEngine;
using UnityEngine.EventSystems;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Zona interactiva de arrastre que permite rotar manualmente el autobús 3D del garaje (INT-05).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BusShowcaseDragZone : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        [SerializeField] private GarageBusShowcaseController _showcaseController;
        [SerializeField] private float _sensitivity = 0.45f;

        /// <summary>
        /// Configura el controlador de exhibición y la sensibilidad del arrastre.
        /// </summary>
        public void Configure(GarageBusShowcaseController showcaseController, float sensitivity = 0.45f)
        {
            _showcaseController = showcaseController;
            _sensitivity = sensitivity;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_showcaseController == null || eventData == null)
            {
                return;
            }

            _showcaseController.RotateManual(-eventData.delta.x * _sensitivity);
        }
    }
}
