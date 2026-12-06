using System.Collections.Generic;
using UnityEngine;

namespace FishingGame
{
    public sealed class FishConveyor : MonoBehaviour
    {
        [SerializeField] private FishShop shop;
        [SerializeField] private FishCuttingTable cuttingTable;
        [SerializeField] private Transform startPoint;
        [SerializeField] private Transform endPoint;
        [SerializeField, Min(0.05f)] private float travelSeconds = 2f;
        [SerializeField, Min(0f)] private float launchInterval = 0.15f;
        [SerializeField] private SceneFishViews fishViews = new SceneFishViews();

        private struct Delivery
        {
            public FishKind Kind;
            public float Elapsed;
        }

        private readonly Queue<FishKind> pending = new Queue<FishKind>();
        private readonly List<Delivery> moving = new List<Delivery>();
        private float launchCooldown;

        internal bool CanReceive => isActiveAndEnabled && startPoint && endPoint &&
            (cuttingTable ? cuttingTable.isActiveAndEnabled : shop && shop.CanSell);
        internal Vector3 InputPosition => startPoint ? startPoint.position : transform.position;
        public int FishInTransit => pending.Count + moving.Count;

        private void Start()
        {
            if (!shop && !cuttingTable)
                shop = SceneConnections.FindNearest<FishShop>(endPoint ? endPoint : transform, FindObjectsInactive.Include);
        }

        internal bool TrySend(FishKind kind, int count = 1)
        {
            if (count <= 0 || !CanReceive || (cuttingTable && kind != FishKind.Whole))
                return false;

            for (int i = 0; i < count; i++)
                pending.Enqueue(kind);

            return true;
        }

        private void Update()
        {
            if (!CanReceive)
                return;

            float deltaTime = Time.deltaTime;
            float duration = Mathf.Max(0.05f, travelSeconds);
            int delivered = 0;

            for (int i = 0; i < moving.Count; i++)
            {
                Delivery fish = moving[i];
                fish.Elapsed += deltaTime;
                moving[i] = fish;
                if (fish.Elapsed >= duration)
                    delivered++;
            }

            // New fish are appended after older fish and travel at the same speed.
            if (delivered > 0)
            {
                moving.RemoveRange(0, delivered);
                if (cuttingTable)
                    cuttingTable.ReceiveWholeFish(delivered);
                else
                    shop.QueueSale(delivered, fromConveyor: true);
            }

            launchCooldown = Mathf.Max(0f, launchCooldown - deltaTime);
            while (pending.Count > 0 && launchCooldown == 0f)
            {
                moving.Add(new Delivery { Kind = pending.Dequeue() });
                launchCooldown = launchInterval;
            }
        }

        private void LateUpdate()
        {
            fishViews.Begin(transform);
            if (startPoint && endPoint)
            {
                float duration = Mathf.Max(0.05f, travelSeconds);
                foreach (Delivery fish in moving)
                {
                    Vector3 position = Vector3.Lerp(startPoint.position, endPoint.position, fish.Elapsed / duration);
                    fishViews.Show(fish.Kind, position, startPoint.rotation);
                }
            }

            fishViews.End();
        }

        private void OnDisable()
        {
            fishViews.Begin(transform);
            fishViews.End();
        }
    }
}
