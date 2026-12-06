using System;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace FishingGame
{
    public sealed class FishingProgression : MonoBehaviour
    {
        private const float CoinRewardDisplaySeconds = 2.5f;

        private enum QuestKind
        {
            CatchFish,
            SellFish,
            EarnCoins,
            UnlockUpgrade
        }

        [Serializable]
        private struct Quest
        {
            public QuestKind kind;
            public string label;
            public int target;
            public UpgradeZone upgrade;
            [Min(0)] public int coinReward;
        }

        [SerializeField] private FishingPlayer player;
        [SerializeField] private FishShop shop;
        [SerializeField] private UpgradeZone rodUpgrade;
        [SerializeField] private UpgradeZone backpackUpgrade;
        [SerializeField, Min(0)] private int choiceStartsAtQuest = 1;
        [SerializeField] private Quest[] quests = Array.Empty<Quest>();

        private int currentIndex;
        private int fishAtQuestStart;
        private BigInteger coinsAtQuestStart;
        private BigInteger latestCoinReward;
        private float coinRewardVisibleUntil;

        internal UpgradeZone RodUpgrade => rodUpgrade;
        internal UpgradeZone BackpackUpgrade => backpackUpgrade;
        internal UpgradeZone CurrentUpgrade => currentIndex < quests.Length ? quests[currentIndex].upgrade : null;
        internal BigInteger RecentCoinReward =>
            Time.unscaledTime < coinRewardVisibleUntil ? latestCoinReward : BigInteger.Zero;
        internal bool IsFirstCatchQuest => currentIndex == 0 && quests.Length > 0 && quests[0].kind == QuestKind.CatchFish;
        internal bool IsSellQuest => currentIndex < quests.Length && quests[currentIndex].kind == QuestKind.SellFish;
        internal bool ShowEquipmentHint => currentIndex >= choiceStartsAtQuest && currentIndex < quests.Length &&
                                           (currentIndex == choiceStartsAtQuest ||
                                            quests[currentIndex].kind == QuestKind.CatchFish ||
                                            quests[currentIndex].kind == QuestKind.EarnCoins);

        internal bool NeedsCoinsForFirstUpgrade
        {
            get
            {
                UpgradeZone upgrade = CurrentUpgrade;
                return currentIndex == 0 && upgrade && upgrade.IsAvailable && upgrade.Resource == UpgradeResource.Coins &&
                       player && player.Wallet != null && player.Wallet.Balance < upgrade.Cost - upgrade.Paid;
            }
        }

        internal string CurrentObjective
        {
            get
            {
                if (currentIndex >= quests.Length)
                    return "All quests complete";

                Quest quest = quests[currentIndex];
                if (quest.kind == QuestKind.CatchFish || quest.kind == QuestKind.EarnCoins)
                    return $"{quest.label} ({Progress(quest)}/{quest.target})";

                return quest.label;
            }
        }

        private void Awake()
        {
            if (!shop)
                shop = SceneConnections.FindNearest<FishShop>(this, FindObjectsInactive.Include);

            foreach (Quest quest in quests)
            {
                if (quest.upgrade)
                    quest.upgrade.SetProgressionAvailable(false);
            }

            RefreshAvailableUpgrades();
        }

        private void Update()
        {
            if (!player || player.Wallet == null)
                return;

            BigInteger droppedCoins = BigInteger.Zero;
            while (currentIndex < quests.Length && IsComplete(quests[currentIndex]))
            {
                Quest quest = quests[currentIndex];
                currentIndex++;
                if (quest.coinReward > 0 && shop)
                {
                    DropCoinReward(quest);
                    droppedCoins += quest.coinReward;
                }

                fishAtQuestStart = player.FishCaught;
                coinsAtQuestStart = player.Wallet.CoinsEarnedFromSales;
                RefreshAvailableUpgrades();
            }

            if (droppedCoins > 0)
            {
                latestCoinReward = droppedCoins;
                coinRewardVisibleUntil = Time.unscaledTime + CoinRewardDisplaySeconds;
            }
        }

        private void DropCoinReward(Quest quest)
        {
            Vector3 position = player.transform.position;
            Vector3 origin = quest.upgrade ? quest.upgrade.transform.position : position;
            if (quest.upgrade && quest.upgrade.TryGetComponent(out UpgradeProgressRing ring))
                origin = ring.Center;

            shop.DropQuestReward(quest.coinReward, origin, position);
        }

        private BigInteger Progress(Quest quest)
        {
            BigInteger progress = quest.kind == QuestKind.CatchFish
                ? player.FishCaught - fishAtQuestStart
                : player.Wallet.CoinsEarnedFromSales - coinsAtQuestStart;
            return BigInteger.Min(progress, quest.target);
        }

        private bool IsComplete(Quest quest) => quest.kind switch
        {
            QuestKind.SellFish => shop && shop.HasSoldFish,
            QuestKind.UnlockUpgrade => quest.upgrade &&
                                       (quest.target > 0 ? quest.upgrade.Level >= quest.target : quest.upgrade.IsUnlocked),
            _ => Progress(quest) >= quest.target
        };

        private void RefreshAvailableUpgrades()
        {
            if (rodUpgrade)
                rodUpgrade.SetProgressionAvailable(currentIndex >= choiceStartsAtQuest);
            if (backpackUpgrade)
                backpackUpgrade.SetProgressionAvailable(currentIndex >= choiceStartsAtQuest);

            if (CurrentUpgrade)
                CurrentUpgrade.SetProgressionAvailable(true);
        }
    }
}
