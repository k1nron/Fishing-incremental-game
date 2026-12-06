using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace FishingGame
{
    [Serializable]
    internal sealed class FishingInput
    {
        [SerializeField, Min(1f)] private float joystickRadiusPixels = 95f;
        [SerializeField, Range(0f, 0.9f)] private float joystickDeadZone = 0.12f;
        [SerializeField] private RectTransform joystickBase;
        [SerializeField] private RectTransform joystickHandle;

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private TouchControl trackedTouch;
        private int touchId;
        private Vector2 touchOrigin;
        private Vector2 handleCenter;

        public bool TouchHeld => trackedTouch != null;

        public void Initialize()
        {
            if (joystickHandle)
                handleCenter = joystickHandle.anchoredPosition;

            ReleaseTouch();
        }

        internal Vector2 ReadMovement()
        {
            Vector2 touch = ReadTouch();
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return touch;

            Vector2 keyboardMove = new Vector2(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));

            return keyboardMove.sqrMagnitude > 0f ? Vector2.ClampMagnitude(keyboardMove, 1f) : touch;
        }

        private Vector2 ReadTouch()
        {
            Touchscreen screen = Touchscreen.current;
            if (trackedTouch != null &&
                (trackedTouch.device != screen || !trackedTouch.press.isPressed ||
                 trackedTouch.touchId.ReadValue() != touchId))
            {
                ReleaseTouch();
            }

            if (trackedTouch == null && screen != null)
            {
                foreach (TouchControl touch in screen.touches)
                {
                    if (!touch.press.wasPressedThisFrame || !touch.press.isPressed)
                        continue;

                    Vector2 start = touch.startPosition.ReadValue();
                    if (Application.isMobilePlatform && !PlayerFollowCamera.GetMobileViewport().Contains(start))
                        continue;
                    if (StartsOnUI(start, touch.touchId.ReadValue()))
                        continue;

                    trackedTouch = touch;
                    touchId = touch.touchId.ReadValue();
                    touchOrigin = start;
                    ShowJoystick();
                    break;
                }
            }

            if (trackedTouch == null)
                return Vector2.zero;

            float radius = Mathf.Max(1f, joystickRadiusPixels);
            Vector2 offset = Vector2.ClampMagnitude(trackedTouch.position.ReadValue() - touchOrigin, radius);
            MoveHandle(offset);
            float strength = offset.magnitude / radius;
            if (strength <= joystickDeadZone)
                return Vector2.zero;

            return offset.normalized * Mathf.InverseLerp(joystickDeadZone, 1f, strength);
        }

        private bool StartsOnUI(Vector2 position, int id)
        {
            EventSystem events = EventSystem.current;
            if (!events)
                return false;

            var pointer = new PointerEventData(events) { position = position, pointerId = id };
            events.RaycastAll(pointer, uiHits);
            foreach (RaycastResult hit in uiHits)
            {
                if (hit.gameObject.GetComponentInParent<Selectable>() ||
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject))
                    return true;
            }

            return false;
        }

        private void ShowJoystick()
        {
            if (!joystickBase)
                return;

            joystickBase.gameObject.SetActive(true);
            if (joystickBase.parent is RectTransform parent &&
                RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    parent, touchOrigin, CanvasCamera(), out Vector3 position))
            {
                joystickBase.position = position;
            }
        }

        private void MoveHandle(Vector2 offset)
        {
            if (!joystickHandle || !(joystickHandle.parent is RectTransform parent))
                return;

            Camera camera = CanvasCamera();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, touchOrigin, camera, out Vector2 start) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, touchOrigin + offset, camera, out Vector2 end))
            {
                joystickHandle.anchoredPosition = handleCenter + end - start;
            }
        }

        private Camera CanvasCamera()
        {
            Canvas canvas = joystickBase ? joystickBase.GetComponentInParent<Canvas>() : null;
            return canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera
                : null;
        }

        public void ReleaseTouch()
        {
            trackedTouch = null;
            if (joystickHandle)
                joystickHandle.anchoredPosition = handleCenter;
            if (joystickBase)
                joystickBase.gameObject.SetActive(false);
        }
    }
}
