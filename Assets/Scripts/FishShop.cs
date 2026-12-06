using System.Collections.Generic;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace FishingGame
{
    public sealed class FishShop : PlayerActionZone
    {
        private const int MaxQuestCoinDrops = 12;
        private const float QuestCoinSpread = 0.65f;
        private const float QuestCoinStagger = 0.035f;
        private const float GoldenAngle = 2.39996323f;

        [SerializeField] private FishingPlayer player;
        [SerializeField, Min(0.05f)] private float coinDropInterval = 0.3f;

        [Header("Coin Drop")]
        [SerializeField] private Transform coinExit;
        [SerializeField] private Transform coinLanding;
        [SerializeField, Min(0f), Tooltip("Radius of the semicircle in front of the shop (local -Z).")]
        private float dropRadius = 1.75f;
        [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0.05f)] private float tossSeconds = 0.55f;
        [SerializeField, Min(0f)] private float tossHeight = 1f;
        [SerializeField, Min(0f), Tooltip("Height of the centre of a settled coin above the ground.")]
        private float hoverHeight = 0.16f;
        [SerializeField, Min(0f)] private float hoverAmplitude = 0.025f;
        [SerializeField, Min(0f)] private float hoverCyclesPerSecond = 1.6f;
        [SerializeField, Min(0f)] private float spinDegreesPerSecond = 180f;
        [SerializeField] private SceneVisualSlots coinViews = new SceneVisualSlots();

        [Header("Coin Attraction")]
        [SerializeField, Min(0.05f)] private float attractionSeconds = 0.3f;
        [SerializeField, Min(0f)] private float attractionTargetHeight = 0.9f;

        private struct CoinDrop
        {
            public Vector3 Origin;
            public Vector3 GroundPosition;
            public float StartAngle;
            public float Elapsed;
            public int QuestRewardValue;
            public bool AutoCollect;
            public bool IsAttracting;
            public Vector3 AttractionStart;
            public Vector3 AttractionTarget;
            public float AttractionElapsed;
        }

        private readonly List<CoinDrop> coins = new List<CoinDrop>();
        private readonly Queue<bool> pendingSales = new Queue<bool>();
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private float coinDropElapsed;
        private float AttractionDuration => Mathf.Max(0.05f, attractionSeconds);

        public override FishingAction Action => FishingAction.SellFish;
        public bool HasSoldFish { get; private set; }
        internal bool HasUncollectedSales => pendingSales.Count > 0 || coins.Exists(coin => coin.QuestRewardValue == 0);
        internal bool CanSell => isActiveAndEnabled && player && player.Wallet != null;

        private void Start()
        {
            if (!player)
                player = SceneConnections.FindNearest<FishingPlayer>(this);
        }

        private void Update()
        {
            float tossDuration = Mathf.Max(0.05f, tossSeconds);
            float attractionDuration = AttractionDuration;
            float deltaTime = Time.deltaTime;
            bool canCollect = player && player.isActiveAndEnabled && player.Wallet != null;
            Vector3 target = canCollect ? player.transform.position + Vector3.up * attractionTargetHeight : Vector3.zero;
            int collectedSales = 0;
            BigInteger collectedRewards = BigInteger.Zero;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                CoinDrop coin = coins[i];
                coin.Elapsed += deltaTime;
                if (canCollect && coin.IsAttracting)
                {
                    coin.AttractionTarget = target;
                    coin.AttractionElapsed += deltaTime;
                    if (coin.AttractionElapsed >= attractionDuration)
                    {
                        coins.RemoveAt(i);
                        if (coin.QuestRewardValue > 0)
                            collectedRewards += coin.QuestRewardValue;
                        else
                            collectedSales++;
                        continue;
                    }
                }
                else if (canCollect && coin.Elapsed >= tossDuration &&
                         (coin.AutoCollect || player.CanCollectAt(coin.GroundPosition)))
                {
                    coin.IsAttracting = true;
                    coin.AttractionStart = HoverPosition(coin, tossDuration);
                    coin.AttractionTarget = target;
                }

                coins[i] = coin;
            }

            if (collectedSales > 0 || collectedRewards > 0)
                player.Wallet.Add(collectedSales, collectedRewards);

            if (pendingSales.Count == 0)
                return;

            float interval = Mathf.Max(0.05f, coinDropInterval);
            coinDropElapsed += deltaTime;
            while (pendingSales.Count > 0 && coinDropElapsed >= interval)
            {
                coinDropElapsed -= interval;
                bool fromConveyor = pendingSales.Dequeue();
                DropCoin(fromConveyor && CanSell && player.Wallet.CollectConveyorSales);
            }

            if (pendingSales.Count == 0)
                coinDropElapsed = 0f;
        }

        private void LateUpdate()
        {
            coinViews.Begin(transform);
            float duration = Mathf.Max(0.05f, tossSeconds);
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                CoinDrop coin = coins[i];
                if (coin.Elapsed < 0f)
                    continue;

                float progress = Mathf.Clamp01(coin.Elapsed / duration);
                Vector3 position;
                if (coin.IsAttracting)
                {
                    float pull = Mathf.Clamp01(coin.AttractionElapsed / AttractionDuration);
                    position = Vector3.Lerp(coin.AttractionStart, coin.AttractionTarget, pull * pull);
                    position.y += 0.6f * pull * (1f - pull);
                }
                else if (progress < 1f)
                {
                    Vector3 restingPosition = coin.GroundPosition + Vector3.up * hoverHeight;
                    position = Vector3.Lerp(coin.Origin, restingPosition, progress);
                    position.y += 4f * tossHeight * progress * (1f - progress);
                }
                else
                {
                    position = HoverPosition(coin, duration);
                }

                float yaw = coin.StartAngle + coin.Elapsed * spinDegreesPerSecond;
                Quaternion rotation = Quaternion.AngleAxis(yaw, Vector3.up) *
                                      Quaternion.AngleAxis(90f + progress * 720f, Vector3.right);
                if (!coinViews.Show(position, rotation))
                    break;
            }

            coinViews.End();
        }

        private Vector3 HoverPosition(CoinDrop coin, float tossDuration)
        {
            float hoverTime = coin.Elapsed - tossDuration;
            float bob = Mathf.Sin(hoverTime * hoverCyclesPerSecond * 2f * Mathf.PI) * hoverAmplitude;
            return coin.GroundPosition + Vector3.up * (hoverHeight + bob);
        }

        private void OnDisable()
        {
            coinViews.Begin(transform);
            coinViews.End();
        }

        internal override bool CanInteract(FishingPlayer visitor)
        {
            return CanSell && player == visitor && visitor.Inventory.Fish.Count > 0;
        }

        internal override void TickInteraction(FishingPlayer visitor, float deltaTime)
        {
            QueueSale(visitor.Inventory.RemoveAllFish(), fromConveyor: false);
        }

        internal void QueueSale(int count, bool fromConveyor)
        {
            if (count <= 0)
                return;

            HasSoldFish = true;
            for (int i = 0; i < count; i++)
                pendingSales.Enqueue(fromConveyor);
        }

        internal void DropQuestReward(int amount, Vector3 circleCenter, Vector3 playerPosition)
        {
            if (amount <= 0)
                return;

            var origin = circleCenter + Vector3.up * 0.05f;
            circleCenter.y = playerPosition.y;
            // Land within reach of the spot where the player bought the upgrade.
            Vector3 landing = Vector3.MoveTowards(playerPosition, circleCenter, 0.3f);
            int dropCount = Mathf.Min(amount, MaxQuestCoinDrops);
            int coinsPerDrop = amount / dropCount;
            int extraCoins = amount % dropCount;
            float startAngle = Random.Range(0f, 2f * Mathf.PI);

            for (int i = 0; i < dropCount; i++)
            {
                float radius = QuestCoinSpread * Mathf.Sqrt((i + 0.5f) / dropCount);
                float angle = startAngle + i * GoldenAngle;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                coins.Add(new CoinDrop
                {
                    Origin = origin,
                    GroundPosition = landing + offset,
                    StartAngle = angle * Mathf.Rad2Deg,
                    Elapsed = -i * QuestCoinStagger,
                    QuestRewardValue = coinsPerDrop + (i < extraCoins ? 1 : 0)
                });
            }
        }

        private void DropCoin(bool autoCollect)
        {
            Vector3 origin = coinExit ? coinExit.position : transform.position;
            coins.Add(new CoinDrop
            {
                Origin = origin,
                GroundPosition = GetGroundPosition(origin),
                StartAngle = Random.Range(0f, 360f),
                AutoCollect = autoCollect
            });
        }

        private Vector3 GetGroundPosition(Vector3 origin)
        {
            Transform landing = coinLanding ? coinLanding : transform;
            Vector3 forward = Vector3.ProjectOnPlane(-landing.forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.back;

            Vector2 offset = Random.insideUnitCircle * dropRadius;
            Vector3 lateral = Vector3.Cross(forward, Vector3.up);
            Vector3 center = coinLanding ? coinLanding.position : origin;
            Vector3 ground = center + lateral * offset.x + forward * Mathf.Abs(offset.y);
            ground.y = transform.position.y;

            // Start near the shop's base so roofs and canopies do not catch the coins.
            Vector3 rayStart = ground + Vector3.up * 0.75f;
            int hitCount = Physics.RaycastNonAlloc(rayStart, Vector3.down, groundHits, 3f, groundLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.distance >= nearest || hit.collider is CharacterController ||
                    hit.collider.transform.IsChildOf(transform))
                    continue;

                nearest = hit.distance;
                ground.y = hit.point.y;
            }

            return ground;
        }
    }
}
