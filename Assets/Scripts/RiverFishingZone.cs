using UnityEngine;

namespace FishingGame
{
    public sealed class RiverFishingZone : PlayerActionZone
    {
        [SerializeField] private Transform castTarget;
        [SerializeField] private bool castPerpendicularToBank;

        private float elapsed;

        public override FishingAction Action => FishingAction.CatchFish;

        internal override bool CanInteract(FishingPlayer player) => player.Inventory.SpaceFor(FishKind.Whole) > 0;

        internal override void TickInteraction(FishingPlayer player, float deltaTime)
        {
            if (castTarget)
            {
                Vector3 castPoint = castTarget.position;
                if (castPerpendicularToBank)
                {
                    Vector3 direction = Vector3.Project(castPoint - transform.position, transform.forward);
                    castPoint = player.transform.position + direction;
                }
                player.FaceTowards(castPoint);
            }

            elapsed += deltaTime;
            float duration = player.FishingSeconds;

            while (elapsed >= duration && player.Inventory.Add(FishKind.Whole) > 0)
            {
                elapsed -= duration;
                player.RecordCatch();
                player.CompleteActionStep();
            }
        }

        internal override float? GetProgress(FishingPlayer player) => elapsed / player.FishingSeconds;
        internal override void EndInteraction() => elapsed = 0f;
    }
}
