using System;
using UnityEngine;

namespace FishingGame
{
    public enum UpgradeReward
    {
        ActivateSceneObjects,
        ImproveRod,
        ExpandBackpack,
        HireCutter,
        ImproveWallet,
        ImproveNet
    }

    public enum UpgradeResource
    {
        Coins,
        WholeFish,
        Fillets
    }

    public sealed class UpgradeZone : PlayerActionZone
    {
        private const int FirstUpgradePrice = 6;
        private const int OneSecondPrice = 100;
        private const float FirstUpgradePaymentSeconds = 0.75f;
        private const double PaymentTimeTolerance = 0.000001d;

        [SerializeField] private UpgradeReward reward;
        [SerializeField] private UpgradeResource resource;
        [SerializeField, Min(0)] private int cost = 5;
        [SerializeField] private int[] levelCosts = Array.Empty<int>();
        [SerializeField] private UpgradeZone[] prerequisites = Array.Empty<UpgradeZone>();

        [Header("Scene Objects")]
        [SerializeField] private GameObject availableVisual;
        [SerializeField] private GameObject lockedVisual;
        [SerializeField] private GameObject[] activateOnUnlock = Array.Empty<GameObject>();
        [SerializeField] private FishCuttingTable cuttingTable;

        [Header("Net Upgrade")]
        [SerializeField] private FishNet fishingNet;
        [SerializeField, Range(2, 3)] private int netLevel = 2;

        private double paymentElapsed;
        private bool progressionAvailable = true;
        private FishingPlayer waitingForExit;

        public override FishingAction Action => FishingAction.BuyUpgrade;
        internal override bool KeepsPlayerIdle => true;
        public UpgradeResource Resource => resource;
        public int Cost => Mathf.Max(0, IsRepeatable ? levelCosts[Mathf.Min(Level, MaxLevel - 1)] : cost);
        public int Paid { get; private set; }
        public int Level { get; private set; }
        public int MaxLevel => IsRepeatable ? levelCosts.Length : 1;
        public bool IsUnlocked => Level >= MaxLevel;
        public bool IsAvailable => IsVisible && !IsUnlocked;
        internal bool IsVisible => isActiveAndEnabled && progressionAvailable && HasPrerequisites() &&
                                   (IsRepeatable || (!IsUnlocked && HasRewardTarget()));
        internal bool IsNetUpgrade => reward == UpgradeReward.ImproveNet;
        internal int NetLevel => netLevel;
        internal bool RequiresReentry => waitingForExit;
        private bool IsRepeatable => levelCosts.Length > 0;
        public event Action<UpgradeZone> ProgressChanged;

        private void Awake()
        {
            SetVisual(lockedVisual, false);
            RefreshVisual();
        }

        private void Start()
        {
            if (reward == UpgradeReward.HireCutter && !cuttingTable)
                cuttingTable = SceneConnections.FindNearest<FishCuttingTable>(this, FindObjectsInactive.Include);
        }

        private void Update()
        {
            if (waitingForExit && !waitingForExit.IsInside(this))
                waitingForExit = null;
            RefreshVisual();
        }

        internal void SetProgressionAvailable(bool available)
        {
            progressionAvailable = available;
            RefreshVisual();
        }

        internal override bool CanInteract(FishingPlayer player)
        {
            if (!IsAvailable || waitingForExit)
                return false;
            if (Paid >= Cost)
                return true;

            return resource switch
            {
                UpgradeResource.WholeFish => player.Inventory.HasWholeFish,
                UpgradeResource.Fillets => player.Inventory.HasFillets,
                _ => player.Wallet.Balance > 0
            };
        }

        internal override void TickInteraction(FishingPlayer player, float deltaTime)
        {
            int price = Cost;
            if (Paid >= price)
            {
                Unlock(player);
                ProgressChanged?.Invoke(this);
                return;
            }

            float duration = Mathf.Lerp(FirstUpgradePaymentSeconds, 1f,
                Mathf.InverseLerp(FirstUpgradePrice, OneSecondPrice, price));
            double secondsPerUnit = (double)duration / price;
            if (paymentElapsed == 0d)
                paymentElapsed = Paid * secondsPerUnit;

            paymentElapsed += deltaTime;
            // Frame deltas are floats, so allow for roundoff at the completion boundary.
            int targetPaid = paymentElapsed >= duration - PaymentTimeTolerance
                ? price
                : (int)(paymentElapsed / secondsPerUnit);
            int request = targetPaid - Paid;
            if (request <= 0)
                return;

            int paidNow = resource switch
            {
                UpgradeResource.WholeFish => player.Inventory.SpendFish(FishKind.Whole, request),
                UpgradeResource.Fillets => player.Inventory.SpendFish(FishKind.Fillet, request),
                _ => player.Wallet.SpendUpTo(request)
            };

            Paid += paidNow;
            if (Paid >= price)
                Unlock(player);
            if (paidNow > 0)
                ProgressChanged?.Invoke(this);
        }

        internal override void EndInteraction() => paymentElapsed = 0d;

        private bool HasPrerequisites()
        {
            foreach (UpgradeZone prerequisite in prerequisites)
            {
                if (prerequisite && !prerequisite.IsUnlocked)
                    return false;
            }

            return true;
        }

        private bool HasRewardTarget()
        {
            if (IsNetUpgrade)
                return fishingNet && fishingNet.isActiveAndEnabled && fishingNet.CanUpgradeTo(netLevel);

            if (reward == UpgradeReward.HireCutter)
                return cuttingTable && !cuttingTable.WorkerHired;

            if (reward == UpgradeReward.ActivateSceneObjects)
            {
                foreach (GameObject target in activateOnUnlock)
                {
                    if (target)
                        return true;
                }

                return false;
            }

            return true;
        }

        private void Unlock(FishingPlayer player)
        {
            Level++;

            switch (reward)
            {
                case UpgradeReward.ImproveRod:
                    player.UpgradeRod();
                    break;
                case UpgradeReward.ExpandBackpack:
                    player.Inventory.UpgradeBackpack();
                    break;
                case UpgradeReward.HireCutter:
                    cuttingTable.HireWorker();
                    break;
                case UpgradeReward.ImproveWallet:
                    player.Wallet.UpgradeWallet();
                    break;
                case UpgradeReward.ImproveNet:
                    fishingNet.TryUpgrade();
                    break;
            }

            foreach (GameObject target in activateOnUnlock)
            {
                if (target)
                    target.SetActive(true);
            }

            if (!IsUnlocked)
            {
                Paid = 0;
                paymentElapsed = 0d;
                waitingForExit = player;
            }

            RefreshVisual();
        }

        private void RefreshVisual() => SetVisual(availableVisual, IsVisible);

        private void SetVisual(GameObject visual, bool visible)
        {
            if (visual && visual != gameObject && visual.activeSelf != visible)
                visual.SetActive(visible);
        }
    }
}
