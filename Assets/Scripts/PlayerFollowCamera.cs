using UnityEngine;

namespace FishingGame
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerFollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Tooltip("World-space offset from the target in units.")]
        private Vector3 positionOffset = new Vector3(0f, 6f, -5.2f);
        [SerializeField, Tooltip("World-space camera rotation in degrees.")]
        private Vector3 rotation = new Vector3(45f, 0f, 0f);

        private const float MobileAspect = 9f / 16f;
        private Camera view;

        private void Awake()
        {
            view = GetComponent<Camera>();
            if (Application.isMobilePlatform)
                view.aspect = MobileAspect;
            UpdateMobileViewport();
        }

        private void LateUpdate()
        {
            UpdateMobileViewport();
            if (!target)
                return;

            transform.SetPositionAndRotation(target.position + positionOffset, Quaternion.Euler(rotation));
        }

        private void UpdateMobileViewport()
        {
            if (!Application.isMobilePlatform)
                return;

            Rect viewport = GetMobileViewport();
            if (viewport.width > 0f && viewport.height > 0f && view.pixelRect != viewport)
                view.pixelRect = viewport;
        }

        internal static Rect GetMobileViewport()
        {
            Rect safeArea = Screen.safeArea;
            float width = Mathf.Min(safeArea.width, safeArea.height * MobileAspect);
            float height = width / MobileAspect;
            return new Rect(safeArea.center - new Vector2(width, height) * 0.5f, new Vector2(width, height));
        }
    }
}
