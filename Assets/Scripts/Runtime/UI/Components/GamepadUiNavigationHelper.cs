using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Utilidades compartidas para navegación UI con mando (EventSystem, ScrollRect y botones Cancel/Start).
    /// </summary>
    public static class GamepadUiNavigationHelper
    {
        private static readonly List<Selectable> s_selectableBuffer = new List<Selectable>(32);

        public static bool SelectFirstInteractable(Selectable c1)
        {
            return EventSystem.current != null && TrySelect(c1);
        }

        public static bool SelectFirstInteractable(Selectable c1, Selectable c2)
        {
            return EventSystem.current != null && (TrySelect(c1) || TrySelect(c2));
        }

        public static bool SelectFirstInteractable(Selectable c1, Selectable c2, Selectable c3)
        {
            return EventSystem.current != null && (TrySelect(c1) || TrySelect(c2) || TrySelect(c3));
        }

        public static bool SelectFirstInteractable(Selectable c1, Selectable c2, Selectable c3, Selectable c4)
        {
            return EventSystem.current != null && (TrySelect(c1) || TrySelect(c2) || TrySelect(c3) || TrySelect(c4));
        }

        public static bool SelectFirstInteractable(params Selectable[] candidates)
        {
            if (EventSystem.current == null || candidates == null)
            {
                return false;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (TrySelect(candidates[i]))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool SelectFirstInteractableInRoot(Transform root)
        {
            if (EventSystem.current == null || root == null || !root.gameObject.activeInHierarchy)
            {
                return false;
            }

            s_selectableBuffer.Clear();
            root.GetComponentsInChildren(false, s_selectableBuffer);
            for (int i = 0; i < s_selectableBuffer.Count; i++)
            {
                if (TrySelect(s_selectableBuffer[i]))
                {
                    s_selectableBuffer.Clear();
                    return true;
                }
            }

            s_selectableBuffer.Clear();
            return false;
        }

        public static void ClearSelectionUnlessInputFieldFocused()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected == null)
            {
                return;
            }

            TMP_InputField inputField = selected.GetComponent<TMP_InputField>();
            if (inputField != null && inputField.isFocused)
            {
                return;
            }

            eventSystem.SetSelectedGameObject(null);
        }

        private static bool TrySelect(Selectable candidate)
        {
            if (candidate != null && candidate.gameObject.activeInHierarchy && candidate.IsInteractable())
            {
                EventSystem.current.SetSelectedGameObject(candidate.gameObject);
                return true;
            }

            return false;
        }

        public static void EnsureSelectedVisibleInScrollRect(GameObject selected, float padding = 28f)
        {
            if (selected == null)
            {
                return;
            }

            ScrollRect scrollRect = selected.GetComponentInParent<ScrollRect>();
            if (scrollRect == null || scrollRect.content == null)
            {
                return;
            }

            RectTransform viewport = scrollRect.viewport != null
                ? scrollRect.viewport
                : scrollRect.GetComponent<RectTransform>();
            RectTransform selectedRect = selected.GetComponent<RectTransform>();
            if (viewport == null || selectedRect == null)
            {
                return;
            }

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selectedRect);
            Rect viewportRect = viewport.rect;

            if (scrollRect.vertical)
            {
                float contentHeight = scrollRect.content.rect.height;
                float viewportHeight = viewportRect.height;
                if (contentHeight > viewportHeight + 0.01f)
                {
                    float scrollableHeight = contentHeight - viewportHeight;
                    float deltaY = 0f;
                    if (bounds.max.y + padding > viewportRect.yMax)
                    {
                        deltaY = (bounds.max.y + padding) - viewportRect.yMax;
                    }
                    else if (bounds.min.y - padding < viewportRect.yMin)
                    {
                        deltaY = (bounds.min.y - padding) - viewportRect.yMin;
                    }

                    if (!Mathf.Approximately(deltaY, 0f))
                    {
                        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                            scrollRect.verticalNormalizedPosition + (deltaY / scrollableHeight));
                    }
                }
            }

            if (scrollRect.horizontal)
            {
                float contentWidth = scrollRect.content.rect.width;
                float viewportWidth = viewportRect.width;
                if (contentWidth > viewportWidth + 0.01f)
                {
                    float scrollableWidth = contentWidth - viewportWidth;
                    float deltaX = 0f;
                    if (bounds.max.x + padding > viewportRect.xMax)
                    {
                        deltaX = (bounds.max.x + padding) - viewportRect.xMax;
                    }
                    else if (bounds.min.x - padding < viewportRect.xMin)
                    {
                        deltaX = (bounds.min.x - padding) - viewportRect.xMin;
                    }

                    if (!Mathf.Approximately(deltaX, 0f))
                    {
                        scrollRect.horizontalNormalizedPosition = Mathf.Clamp01(
                            scrollRect.horizontalNormalizedPosition + (deltaX / scrollableWidth));
                    }
                }
            }
        }

        public static bool IsGamepadNavigationActiveThisFrame()
        {
            Gamepad gamepad = Gamepad.current;
            if (gamepad == null)
            {
                return false;
            }

            return gamepad.dpad.up.wasPressedThisFrame ||
                   gamepad.dpad.down.wasPressedThisFrame ||
                   gamepad.dpad.left.wasPressedThisFrame ||
                   gamepad.dpad.right.wasPressedThisFrame ||
                   gamepad.leftStick.ReadValue().sqrMagnitude > 0.09f ||
                   gamepad.buttonSouth.wasPressedThisFrame ||
                   gamepad.buttonEast.wasPressedThisFrame ||
                   gamepad.buttonWest.wasPressedThisFrame ||
                   gamepad.buttonNorth.wasPressedThisFrame ||
                   gamepad.leftShoulder.wasPressedThisFrame ||
                   gamepad.rightShoulder.wasPressedThisFrame ||
                   gamepad.startButton.wasPressedThisFrame;
        }

        public static bool WasCancelPressedThisFrame()
        {
            return Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
        }

        public static bool WasStartPressedThisFrame()
        {
            return Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
        }
    }
}
