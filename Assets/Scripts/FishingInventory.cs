using System;
using System.Collections.Generic;
using BigInteger = System.Numerics.BigInteger;

namespace FishingGame
{
    public enum FishKind
    {
        Whole,
        Fillet
    }

    public sealed class FishingInventory
    {
        private readonly List<FishKind> fish = new List<FishKind>();

        public FishingInventory(int capacity = 10)
        {
            Capacity = Math.Max(0, capacity);
            Fish = fish.AsReadOnly();
        }

        public IReadOnlyList<FishKind> Fish { get; }
        public int Capacity { get; private set; }
        public int UsedCapacity { get; private set; }
        public int FreeCapacity => Capacity - UsedCapacity;
        public bool HasWholeFish => fish.Contains(FishKind.Whole);
        public bool HasFillets => fish.Contains(FishKind.Fillet);

        public int SpaceFor(FishKind kind) => FreeCapacity / ItemSize(kind);

        internal int Add(FishKind kind, int count = 1)
        {
            int accepted = Math.Min(Math.Max(0, count), SpaceFor(kind));
            for (int i = 0; i < accepted; i++)
                fish.Add(kind);

            UsedCapacity += accepted * ItemSize(kind);
            return accepted;
        }

        internal int RemoveAllFish()
        {
            int removed = fish.Count;
            fish.Clear();
            UsedCapacity = 0;
            return removed;
        }

        internal int RemoveWholeFish()
        {
            int removed = fish.RemoveAll(kind => kind == FishKind.Whole);
            UsedCapacity -= removed * ItemSize(FishKind.Whole);
            return removed;
        }

        internal int SpendFish(FishKind kind, int limit)
        {
            int spent = 0;
            for (int i = fish.Count - 1; i >= 0 && spent < limit; i--)
            {
                if (fish[i] != kind)
                    continue;

                fish.RemoveAt(i);
                spent++;
            }

            UsedCapacity -= spent * ItemSize(kind);
            return spent;
        }

        internal void UpgradeBackpack() => Capacity += 2;

        private static int ItemSize(FishKind kind) => kind == FishKind.Whole ? 2 : 1;
    }

    public sealed class FishingWallet
    {
        public FishingWallet(int startingCoins = 0)
        {
            Balance = Math.Max(0, startingCoins);
        }

        public BigInteger Balance { get; private set; }
        public BigInteger CoinsEarned { get; private set; }
        internal BigInteger CoinsEarnedFromSales { get; private set; }
        public bool CollectConveyorSales { get; private set; }
        public event Action<BigInteger> BalanceChanged;

        internal void Add(BigInteger sales, BigInteger questReward = default)
        {
            sales = BigInteger.Max(BigInteger.Zero, sales);
            BigInteger coins = sales + BigInteger.Max(BigInteger.Zero, questReward);
            if (coins <= 0)
                return;

            Balance += coins;
            CoinsEarned += coins;
            CoinsEarnedFromSales += sales;
            BalanceChanged?.Invoke(Balance);
        }

        internal int SpendUpTo(int coins)
        {
            if (coins <= 0)
                return 0;

            int paid = (int)BigInteger.Min(Balance, coins);
            if (paid > 0)
            {
                Balance -= paid;
                BalanceChanged?.Invoke(Balance);
            }

            return paid;
        }

        internal void UpgradeWallet() => CollectConveyorSales = true;
    }
}
