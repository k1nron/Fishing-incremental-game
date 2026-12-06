using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishingGame
{
    public enum FishingPlayerState
    {
        Idle,
        Moving,
        Action
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FishingPlayer : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
        [SerializeField] private Transform viewDirection;
        [SerializeField] private Transform interactionOrigin;
        [SerializeField] private Transform pickupOrigin;
        [SerializeField, Min(0f)] private float pickupRadius = 1f;

        [Header("Starting values")]
        [SerializeField, Min(0)] private int backpackCapacity = 10;
        [SerializeField, Min(0)] private int startingCoins;
        [SerializeField, Min(0.05f)] private float fishingSeconds = 1.6f;

        [Header("Presentation")]
        [SerializeField] private Animator animator;
        [SerializeField] private FishStackView backpackView = new FishStackView();
        [SerializeField] private GameObject basicRod;
        [SerializeField] private GameObject upgradedRod;
        [SerializeField] private GameObject choppingKnife;

        [Header("Input")]
        [SerializeField] private FishingInput input = new FishingInput();

        private static readonly int StateParameter = Animator.StringToHash("State");
        private static readonly int ActionParameter = Animator.StringToHash("Action");
        private readonly List<PlayerActionZone> zones = new List<PlayerActionZone>();
        private CharacterController controller;
        private PlayerActionZone currentZone;
        private float actionCompletionUntil;
        private float verticalSpeed;
        private bool hasStateParameter;
        private bool hasActionParameter;
        private int rodLevel;

        public FishingInventory Inventory { get; private set; }
        public FishingWallet Wallet { get; private set; }
        public FishingPlayerState State { get; private set; }
        public FishingAction CurrentAction { get; private set; }
        public float FishingSeconds => Mathf.Max(0.05f, fishingSeconds / Mathf.Pow(1.2f, rodLevel));
        public int FishCaught { get; private set; }
        public event Action<FishingPlayerState, FishingAction> StateChanged;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input.Initialize();
            Inventory = new FishingInventory(backpackCapacity);
            Wallet = new FishingWallet(startingCoins);
            fishingSeconds = Mathf.Max(0.05f, fishingSeconds);

            if (!viewDirection && Camera.main)
                viewDirection = Camera.main.transform;
            if (!animator)
                animator = GetComponentInChildren<Animator>(true);

            if (animator && animator.runtimeAnimatorController)
            {
                animator.applyRootMotion = false;
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                {
                    if (parameter.type != AnimatorControllerParameterType.Int)
                        continue;

                    hasStateParameter |= parameter.nameHash == StateParameter;
                    hasActionParameter |= parameter.nameHash == ActionParameter;
                }
            }

            backpackView.Refresh(Inventory.Fish);
            UpdateHeldTools();
        }

        private void Start()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                zones.AddRange(root.GetComponentsInChildren<PlayerActionZone>(true));

            UpdateAnimator();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            Vector2 movement = input.ReadMovement();
            Move(movement, deltaTime);

            if (movement.sqrMagnitude > 0f || input.TouchHeld)
            {
                actionCompletionUntil = 0f;
                SetZone(null);
                SetState(movement.sqrMagnitude > 0f ? FishingPlayerState.Moving : FishingPlayerState.Idle);
                return;
            }

            PlayerActionZone zone = FindInteraction();
            SetZone(zone);
            if (zone)
            {
                zone.TickInteraction(this, deltaTime);
                if (!zone.isActiveAndEnabled || !zone.CanInteract(this))
                {
                    SetZone(null);
                    zone = null;
                }
            }

            if (!zone)
                SetState(FishingPlayerState.Idle);
            else
                SetState(zone.KeepsPlayerIdle ? FishingPlayerState.Idle : FishingPlayerState.Action, zone.Action);
        }

        private void LateUpdate()
        {
            backpackView.Refresh(Inventory.Fish);
        }

        private void OnDisable()
        {
            input.ReleaseTouch();
            actionCompletionUntil = 0f;
            SetZone(null);
            SetState(FishingPlayerState.Idle);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                input.ReleaseTouch();
        }

        internal bool CanCollectAt(Vector3 position)
        {
            Vector3 origin = pickupOrigin ? pickupOrigin.position : transform.position;
            return isActiveAndEnabled && (position - origin).sqrMagnitude <= pickupRadius * pickupRadius;
        }

        internal void CompleteActionStep() => actionCompletionUntil = Time.time + 0.075f;

        internal void RecordCatch(int count = 1) => FishCaught += count;

        internal bool IsInside(PlayerActionZone zone) => zone.Contains(InteractionPosition, out _);

        private Vector3 InteractionPosition => interactionOrigin ? interactionOrigin.position : transform.position;

        internal bool TryGetActionProgress(out float progress)
        {
            if (Time.time < actionCompletionUntil)
            {
                progress = 1f;
                return true;
            }

            float? zoneProgress = currentZone ? currentZone.GetProgress(this) : null;
            progress = Mathf.Clamp01(zoneProgress.GetValueOrDefault());
            return zoneProgress.HasValue;
        }

        internal void UpgradeRod()
        {
            rodLevel++;
            UpdateHeldTools();
        }

        internal void FaceTowards(Vector3 worldPosition)
        {
            Vector3 direction = Vector3.ProjectOnPlane(worldPosition - transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }

        private void Move(Vector2 movement, float deltaTime)
        {
            Vector3 right = viewDirection ? Vector3.ProjectOnPlane(viewDirection.right, Vector3.up).normalized : Vector3.right;
            if (right.sqrMagnitude < 0.001f)
                right = Vector3.right;

            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 direction = right * movement.x + forward * movement.y;

            if (controller.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * deltaTime;
            controller.Move((direction * moveSpeed + Vector3.up * verticalSpeed) * deltaTime);

            if (direction.sqrMagnitude > 0f)
                transform.rotation = Quaternion.LookRotation(direction);
        }

        private PlayerActionZone FindInteraction()
        {
            Vector3 point = InteractionPosition;
            PlayerActionZone best = null;
            float bestDistance = float.PositiveInfinity;

            foreach (PlayerActionZone zone in zones)
            {
                if (!zone || !zone.Contains(point, out float distance) || !zone.CanInteract(this))
                    continue;

                if (best && (zone.Priority < best.Priority ||
                    (zone.Priority == best.Priority && distance >= bestDistance)))
                    continue;

                best = zone;
                bestDistance = distance;
            }

            return best;
        }

        private void SetZone(PlayerActionZone zone)
        {
            if (currentZone == zone)
                return;

            if (currentZone)
                currentZone.EndInteraction();
            if (zone)
                actionCompletionUntil = 0f;
            currentZone = zone;
        }

        private void SetState(FishingPlayerState state, FishingAction action = FishingAction.None)
        {
            if (State == state && CurrentAction == action)
                return;

            State = state;
            CurrentAction = action;
            UpdateAnimator();
            UpdateHeldTools();
            StateChanged?.Invoke(State, CurrentAction);
        }

        private void UpdateHeldTools()
        {
            bool fishing = CurrentAction == FishingAction.CatchFish;
            if (basicRod)
                basicRod.SetActive(fishing && (rodLevel == 0 || !upgradedRod));
            if (upgradedRod)
                upgradedRod.SetActive(fishing && rodLevel > 0);
            if (choppingKnife)
                choppingKnife.SetActive(CurrentAction == FishingAction.CutFish);
        }

        private void UpdateAnimator()
        {
            if (!animator)
                return;

            if (hasStateParameter)
                animator.SetInteger(StateParameter, (int)State);
            if (hasActionParameter)
                animator.SetInteger(ActionParameter, (int)CurrentAction);
        }
    }
}
