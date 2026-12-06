using UnityEngine;

namespace FishingGame
{
    [DisallowMultipleComponent]
    public sealed class FishPickup : MonoBehaviour
    {
        [SerializeField] private FishKind kind;

        private FishingPlayer player;

        private void Start() => player = SceneConnections.FindNearest<FishingPlayer>(this);

        private void Update()
        {
            if (player && player.CanCollectAt(transform.position) && player.Inventory.Add(kind) > 0)
                Destroy(gameObject);
        }
    }
}
