using UnityEngine;

namespace FishingGame
{
    public sealed class FishNet : MonoBehaviour
    {
        private const int FishPerStack = 5;
        private const int MaxLevel = 3;

        [SerializeField] private FishingPlayer player;
        [SerializeField] private FishConveyor conveyor;
        [SerializeField] private GameObject frontNet;
        [SerializeField] private GameObject rearNet;
        [SerializeField] private FishStackView firstStack = new FishStackView();
        [SerializeField] private FishStackView secondStack = new FishStackView();

        private int firstCount;
        private int secondCount;
        private float elapsed;

        public int Level { get; private set; } = 1;
        public float CatchInterval => Level switch
        {
            1 => 11f,
            2 => 8f,
            _ => 6f
        };
        public int FirstStackCount => firstCount;
        public int SecondStackCount => secondCount;

        internal bool CanUpgradeTo(int level) => level == Level + 1 && level <= MaxLevel;

        public bool TryUpgrade()
        {
            if (!CanUpgradeTo(Level + 1))
                return false;

            float previousInterval = CatchInterval;
            Level++;
            elapsed *= CatchInterval / previousInterval;

            GameObject addedNet = Level == 2 ? frontNet : rearNet;
            if (addedNet)
                addedNet.SetActive(true);

            return true;
        }

        private void Awake() => RefreshStacks();

        private void Start()
        {
            if (!player)
                player = SceneConnections.FindNearest<FishingPlayer>(this);
            if (!conveyor)
                conveyor = SceneConnections.FindNearest<FishConveyor>(this, FindObjectsInactive.Include, belt => belt.InputPosition);
        }

        private void Update()
        {
            int previousFirst = firstCount;
            int previousSecond = secondCount;
            int storedFish = firstCount + secondCount;
            if (storedFish > 0 && conveyor && conveyor.TrySend(FishKind.Whole, storedFish))
                firstCount = secondCount = 0;

            Collect(firstStack, ref firstCount);
            Collect(secondStack, ref secondCount);
            Produce(Time.deltaTime);

            if (previousFirst != firstCount || previousSecond != secondCount)
                RefreshStacks();
        }

        private void Collect(FishStackView stack, ref int count)
        {
            if (count > 0 && player && player.CanCollectAt(stack.PositionOr(transform)))
            {
                int collected = player.Inventory.Add(FishKind.Whole, count);
                count -= collected;
                player.RecordCatch(collected);
            }
        }

        private void Produce(float deltaTime)
        {
            float interval = CatchInterval;
            bool canSend = conveyor && conveyor.CanReceive;
            if (!canSend && firstCount == FishPerStack && secondCount == FishPerStack)
            {
                elapsed = 0f;
                return;
            }

            elapsed += deltaTime;
            while (elapsed >= interval)
            {
                elapsed -= interval;
                if (canSend && conveyor.TrySend(FishKind.Whole))
                    continue;

                if (firstCount < FishPerStack)
                    firstCount++;
                else if (secondCount < FishPerStack)
                    secondCount++;

                if (firstCount == FishPerStack && secondCount == FishPerStack)
                {
                    elapsed = 0f;
                    break;
                }
            }
        }

        private void RefreshStacks()
        {
            firstStack.Refresh(FishKind.Whole, firstCount);
            secondStack.Refresh(FishKind.Whole, secondCount);
        }
    }
}
