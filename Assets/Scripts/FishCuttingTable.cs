using UnityEngine;

namespace FishingGame
{
    public sealed class FishCuttingTable : PlayerActionZone
    {
        private const int FilletsPerFish = 2;

        [SerializeField] private FishingPlayer player;
        [SerializeField] private FishConveyor conveyor;
        [SerializeField, Min(0.05f)] private float secondsPerFish = 2f;
        [SerializeField] private FishStackView wholeFishStack = new FishStackView();
        [SerializeField] private FishStackView filletStack = new FishStackView();

        [Header("Worker")]
        [SerializeField] private GameObject workerObject;
        [SerializeField] private Animator workerAnimator;

        private static readonly int ProcessingParameter = Animator.StringToHash("Processing");
        private bool hasProcessingParameter;
        private float manualElapsed;
        private float workerElapsed;
        private float CutDuration => Mathf.Max(0.05f, secondsPerFish);

        public override FishingAction Action => FishingAction.CutFish;
        public bool WorkerHired { get; private set; }
        public bool WorkerIsProcessing { get; private set; }
        public int FishWaiting { get; private set; }
        public int FilletsWaiting { get; private set; }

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
            if (FilletsWaiting > 0 && conveyor && conveyor.TrySend(FishKind.Fillet, FilletsWaiting))
            {
                FilletsWaiting = 0;
                filletStack.Refresh(FishKind.Fillet, FilletsWaiting);
            }

            if (FilletsWaiting > 0 && player && player.CanCollectAt(filletStack.PositionOr(transform)))
            {
                int pickedUp = player.Inventory.Add(FishKind.Fillet, FilletsWaiting);
                if (pickedUp > 0)
                {
                    FilletsWaiting -= pickedUp;
                    filletStack.Refresh(FishKind.Fillet, FilletsWaiting);
                }
            }

            if (!WorkerHired || FishWaiting == 0)
            {
                workerElapsed = 0f;
                SetWorkerProcessing(false);
                return;
            }

            SetWorkerProcessing(true);
            workerElapsed += Time.deltaTime;
            float duration = CutDuration;
            while (workerElapsed >= duration && FishWaiting > 0)
            {
                workerElapsed -= duration;
                FishWaiting--;
                if (!conveyor || !conveyor.TrySend(FishKind.Fillet, FilletsPerFish))
                    FilletsWaiting += FilletsPerFish;

                RefreshStacks();
            }

            if (FishWaiting == 0)
            {
                workerElapsed = 0f;
                SetWorkerProcessing(false);
            }
        }

        private void OnDisable()
        {
            manualElapsed = 0f;
            workerElapsed = 0f;
            SetWorkerProcessing(false);
        }

        internal override bool CanInteract(FishingPlayer visitor)
        {
            return visitor.Inventory.HasWholeFish ||
                   (!WorkerHired && FishWaiting > 0 && CanFinishManualCut(visitor));
        }

        internal override void TickInteraction(FishingPlayer visitor, float deltaTime)
        {
            int deposited = visitor.Inventory.RemoveWholeFish();
            if (deposited > 0)
                ReceiveWholeFish(deposited);

            if (WorkerHired || FishWaiting == 0 || !CanFinishManualCut(visitor))
            {
                manualElapsed = 0f;
                return;
            }

            manualElapsed += deltaTime;
            float duration = CutDuration;
            while (manualElapsed >= duration && FishWaiting > 0 && CanFinishManualCut(visitor))
            {
                manualElapsed -= duration;
                FishWaiting--;
                if (!conveyor || !conveyor.TrySend(FishKind.Fillet, FilletsPerFish))
                    visitor.Inventory.Add(FishKind.Fillet, FilletsPerFish);

                wholeFishStack.Refresh(FishKind.Whole, FishWaiting);
                visitor.CompleteActionStep();
            }
        }

        internal override float? GetProgress(FishingPlayer player) => manualElapsed / CutDuration;
        internal override void EndInteraction() => manualElapsed = 0f;

        internal void ReceiveWholeFish(int count)
        {
            FishWaiting += count;
            wholeFishStack.Refresh(FishKind.Whole, FishWaiting);
        }

        internal void HireWorker()
        {
            if (WorkerHired)
                return;

            WorkerHired = true;
            manualElapsed = 0f;

            if (workerObject)
            {
                workerObject.SetActive(true);
                if (!workerAnimator)
                    workerAnimator = workerObject.GetComponentInChildren<Animator>(true);
            }

            if (workerAnimator && workerAnimator.runtimeAnimatorController)
            {
                foreach (AnimatorControllerParameter parameter in workerAnimator.parameters)
                    hasProcessingParameter |= parameter.nameHash == ProcessingParameter &&
                                              parameter.type == AnimatorControllerParameterType.Bool;
            }
        }

        private bool CanFinishManualCut(FishingPlayer visitor)
        {
            return (conveyor && conveyor.CanReceive) ||
                   visitor.Inventory.SpaceFor(FishKind.Fillet) >= FilletsPerFish;
        }

        private void RefreshStacks()
        {
            wholeFishStack.Refresh(FishKind.Whole, FishWaiting);
            filletStack.Refresh(FishKind.Fillet, FilletsWaiting);
        }

        private void SetWorkerProcessing(bool processing)
        {
            if (WorkerIsProcessing == processing)
                return;

            WorkerIsProcessing = processing;
            if (workerAnimator && hasProcessingParameter)
                workerAnimator.SetBool(ProcessingParameter, processing);
        }
    }
}
