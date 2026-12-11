using CampusBusDriver.Runtime.Input;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Evita que un <see cref="TMP_InputField"/> entre en edición automática al recibir foco con mando,
    /// requiriendo Submit explícito para editar y permitiendo navegar con D-Pad/Stick fuera del campo.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_InputField))]
    public sealed class GamepadFriendlyInputField : MonoBehaviour,
        ISelectHandler,
        IDeselectHandler,
        ISubmitHandler,
        IPointerDownHandler,
        IMoveHandler
    {
        private TMP_InputField _inputField;
        private bool _explicitEditMode;

        public bool IsEditingWithGamepad => _explicitEditMode && _inputField != null && _inputField.isFocused;

        private void Awake()
        {
            EnsureInputField();
        }

        private void LateUpdate()
        {
            if (InputDeviceModeTracker.IsGamepadActive
                && !_explicitEditMode
                && _inputField != null
                && _inputField.isFocused)
            {
                _inputField.DeactivateInputField(false);
            }
        }

        private void OnDisable()
        {
            _explicitEditMode = false;
            if (_inputField != null)
            {
                _inputField.DeactivateInputField(false);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            EnsureInputField();
            if (InputDeviceModeTracker.IsGamepadActive && !_explicitEditMode && _inputField != null)
            {
                _inputField.DeactivateInputField(clearSelection: false);
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _explicitEditMode = false;
            if (_inputField != null)
            {
                _inputField.DeactivateInputField(false);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _explicitEditMode = true;
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                return;
            }

            EnsureInputField();
            _explicitEditMode = true;
            if (_inputField != null)
            {
                _inputField.ActivateInputField();
            }
        }

        public void OnMove(AxisEventData eventData)
        {
            if (!InputDeviceModeTracker.IsGamepadActive || eventData == null)
            {
                return;
            }

            if (_explicitEditMode
                && eventData.moveDir != MoveDirection.Up
                && eventData.moveDir != MoveDirection.Down)
            {
                return;
            }

            EnsureInputField();
            _explicitEditMode = false;
            if (_inputField != null)
            {
                _inputField.DeactivateInputField(false);
            }

            Selectable next = FindSelectableInDirection(eventData.moveDir);
            if (next != null && next.IsInteractable())
            {
                EventSystem.current?.SetSelectedGameObject(next.gameObject);
                eventData.Use();
            }
        }

        public bool ExitEditModeIfActive()
        {
            if (!IsEditingWithGamepad)
            {
                return false;
            }

            _explicitEditMode = false;
            _inputField.DeactivateInputField(false);
            return true;
        }

        private void EnsureInputField()
        {
            if (_inputField == null)
            {
                _inputField = GetComponent<TMP_InputField>();
            }
        }

        private Selectable FindSelectableInDirection(MoveDirection direction)
        {
            if (_inputField == null)
            {
                return null;
            }

            switch (direction)
            {
                case MoveDirection.Up:
                    return _inputField.FindSelectableOnUp();
                case MoveDirection.Down:
                    return _inputField.FindSelectableOnDown();
                case MoveDirection.Left:
                    return _inputField.FindSelectableOnLeft();
                case MoveDirection.Right:
                    return _inputField.FindSelectableOnRight();
                default:
                    return null;
            }
        }
    }
}
