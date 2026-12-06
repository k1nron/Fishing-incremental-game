using UnityEngine;

namespace FishingGame
{
    public enum FishingAction
    {
        None,
        CatchFish,
        SellFish,
        CutFish,
        BuyUpgrade
    }

    public abstract class PlayerActionZone : MonoBehaviour
    {
        [SerializeField, Tooltip("Use a box, sphere, capsule or convex mesh collider.")]
        private Collider interactionArea;
        [SerializeField, Tooltip("Higher priority wins when interaction areas overlap.")]
        private int priority;

        public abstract FishingAction Action { get; }
        internal virtual bool KeepsPlayerIdle => false;
        internal int Priority => priority;

        internal bool TryGetInteractionArea(out Collider area)
        {
            area = interactionArea ? interactionArea : GetComponent<Collider>();
            return isActiveAndEnabled && area && area.enabled && area.gameObject.activeInHierarchy;
        }

        internal bool Contains(Vector3 point, out float distanceSquared)
        {
            if (!TryGetInteractionArea(out Collider area))
            {
                distanceSquared = float.PositiveInfinity;
                return false;
            }

            distanceSquared = (area.bounds.center - point).sqrMagnitude;
            return (area.ClosestPoint(point) - point).sqrMagnitude <= 0.000625f;
        }

        internal abstract bool CanInteract(FishingPlayer player);
        internal abstract void TickInteraction(FishingPlayer player, float deltaTime);
        internal virtual float? GetProgress(FishingPlayer player) => null;
        internal virtual void EndInteraction() { }
    }
}
