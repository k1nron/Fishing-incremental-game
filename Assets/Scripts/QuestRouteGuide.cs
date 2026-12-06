using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FishingGame
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class QuestRouteGuide : MonoBehaviour
    {
        [SerializeField] private FishingPlayer player;
        [SerializeField] private FishingProgression progression;
        [SerializeField] private RiverFishingZone fishingZone;
        [SerializeField] private FishShop shop;
        [SerializeField] private Collider ground;

        private const float RefreshInterval = 0.12f;
        private const float ArrowSpacing = 1.15f;
        private const float ArrowElevation = 0.03f;
        private const int WalkableArea = 0;
        private const int NotWalkableArea = 1;

        private static readonly Vector3[] Chevron =
        {
            new Vector3(-0.31f, 0f, -0.15f),
            new Vector3(0f, 0f, 0.24f),
            new Vector3(0.31f, 0f, -0.15f),
            new Vector3(0.31f, 0f, -0.33f),
            new Vector3(0f, 0f, 0.04f),
            new Vector3(-0.31f, 0f, -0.33f)
        };

        private static readonly int[] ChevronTriangles = { 0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4 };

        private readonly List<Collider> obstacles = new List<Collider>();
        private readonly HashSet<Collider> activeObstacles = new HashSet<Collider>();
        private readonly List<UpgradeZone> upgrades = new List<UpgradeZone>();
        private readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        private readonly List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly Vector3[] corners = new Vector3[32];
        private NavMeshPath path;
        private NavMeshBuildSettings buildSettings;
        private NavMeshData navigation;
        private NavMeshDataInstance navigationInstance;
        private Mesh mesh;
        private float refreshAt;

        private void Start()
        {
            if (!player || !progression || !ground)
            {
                enabled = false;
                return;
            }

            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                upgrades.AddRange(root.GetComponentsInChildren<UpgradeZone>(true));
                foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                {
                    if (collider != ground && !collider.isTrigger && !collider.transform.IsChildOf(player.transform))
                        obstacles.Add(collider);
                }
            }

            CharacterController controller = player.GetComponent<CharacterController>();
            buildSettings = NavMesh.GetSettingsByIndex(0);
            buildSettings.agentRadius = controller.radius;
            buildSettings.agentHeight = controller.height;
            buildSettings.agentClimb = controller.stepOffset;
            buildSettings.agentSlope = controller.slopeLimit;
            buildSettings.overrideVoxelSize = true;
            buildSettings.voxelSize = controller.radius / 3f;
            path = new NavMeshPath();
            mesh = new Mesh { name = "Quest route arrows" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < refreshAt)
                return;
            refreshAt = Time.unscaledTime + RefreshInterval;

            RefreshNavigation();
            vertices.Clear();
            triangles.Clear();
            if (navigationInstance.valid && NavMesh.SamplePosition(player.transform.position, out NavMeshHit origin,
                    1.25f, NavMesh.AllAreas))
            {
                UpgradeZone currentUpgrade = progression.CurrentUpgrade;
                bool needsStartingCoins = progression.NeedsCoinsForFirstUpgrade;
                bool shouldVisitShop = needsStartingCoins && shop && ShouldSellCatch(currentUpgrade);
                if (progression.IsFirstCatchQuest || (needsStartingCoins && !shouldVisitShop))
                    AddRoute(origin.position, fishingZone);
                if (progression.IsSellQuest || shouldVisitShop)
                    AddRoute(origin.position, shop);

                foreach (UpgradeZone upgrade in upgrades)
                {
                    if (!upgrade || !upgrade.IsAvailable || (upgrade == currentUpgrade && needsStartingCoins))
                        continue;

                    if (upgrade != currentUpgrade && (upgrade == progression.RodUpgrade || upgrade == progression.BackpackUpgrade))
                        continue;

                    AddRoute(origin.position, upgrade);
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
        }

        private bool ShouldSellCatch(UpgradeZone upgrade)
        {
            FishingInventory inventory = player.Inventory;
            int fish = inventory.Fish.Count;
            return shop.HasUncollectedSales || (fish > 0 &&
                   (inventory.SpaceFor(FishKind.Whole) == 0 || player.Wallet.Balance + fish >= upgrade.Cost - upgrade.Paid));
        }

        private void RefreshNavigation()
        {
            bool geometryChanged = !navigation;
            foreach (Collider obstacle in obstacles)
            {
                bool active = obstacle && obstacle.enabled && obstacle.gameObject.activeInHierarchy;
                geometryChanged |= active ? activeObstacles.Add(obstacle) : activeObstacles.Remove(obstacle);
            }
            if (!geometryChanged)
                return;

            Physics.SyncTransforms();
            Bounds bounds = ground.bounds;
            bounds.Expand(new Vector3(0f, 8f, 0f));
            NavMeshBuilder.CollectSources(bounds, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders,
                NotWalkableArea, markups, sources);
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                NavMeshBuildSource source = sources[i];
                if (source.component == ground)
                {
                    source.area = WalkableArea;
                    sources[i] = source;
                }
                else if (!(source.component is Collider obstacle) || !activeObstacles.Contains(obstacle))
                {
                    sources.RemoveAt(i);
                }
            }

            if (!navigation)
            {
                navigation = NavMeshBuilder.BuildNavMeshData(buildSettings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (navigation)
                    navigationInstance = NavMesh.AddNavMeshData(navigation);
            }
            else
            {
                NavMeshBuilder.UpdateNavMeshData(navigation, buildSettings, sources, bounds);
            }
        }

        private void AddRoute(Vector3 origin, PlayerActionZone zone)
        {
            if (!zone || player.IsInside(zone) || !zone.TryGetInteractionArea(out Collider area))
                return;

            Bounds bounds = area.bounds;
            float groundHeight = ground.bounds.center.y;
            Vector3 nearest = area.ClosestPoint(new Vector3(origin.x, bounds.center.y, origin.z));
            nearest = Vector3.MoveTowards(nearest, bounds.center, 0.2f);
            nearest.y = groundHeight;
            Vector3 center = new Vector3(bounds.center.x, groundHeight, bounds.center.z);
            if (TryPath(origin, nearest, zone) || TryPath(origin, center, zone))
            {
                AddArrows();
                return;
            }

            // The center may be blocked by a building or a newly unlocked conveyor.
            for (int z = -1; z <= 1; z++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    Vector3 candidate = center + new Vector3(x * bounds.extents.x * 0.65f, 0f, z * bounds.extents.z * 0.65f);
                    if (TryPath(origin, candidate, zone))
                    {
                        AddArrows();
                        return;
                    }
                }
            }
        }

        private bool TryPath(Vector3 origin, Vector3 destination, PlayerActionZone zone)
        {
            return NavMesh.SamplePosition(destination, out NavMeshHit target, 0.7f, NavMesh.AllAreas) &&
                   zone.Contains(target.position, out _) &&
                   NavMesh.CalculatePath(origin, target.position, NavMesh.AllAreas, path) &&
                   path.status == NavMeshPathStatus.PathComplete;
        }

        private void AddArrows()
        {
            int count = path.GetCornersNonAlloc(corners);
            Vector3[] points = corners;
            if (count == corners.Length)
            {
                points = path.corners;
                count = points.Length;
            }

            float totalLength = 0f;
            for (int i = 1; i < count; i++)
                totalLength += Vector3.Distance(points[i - 1], points[i]);

            float nextArrow = Mathf.Min(0.85f, totalLength * 0.5f);
            float segmentStart = 0f;
            for (int i = 1; i < count; i++)
            {
                Vector3 start = points[i - 1];
                Vector3 direction = points[i] - start;
                float length = direction.magnitude;
                if (length <= 0.001f)
                    continue;

                direction /= length;
                while (nextArrow < Mathf.Min(segmentStart + length, totalLength - 0.25f))
                {
                    AddArrow(start + direction * (nextArrow - segmentStart), direction);
                    nextArrow += ArrowSpacing;
                }
                segmentStart += length;
            }
        }

        private void AddArrow(Vector3 position, Vector3 direction)
        {
            int offset = vertices.Count;
            position.y += ArrowElevation;
            Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up));
            foreach (Vector3 vertex in Chevron)
                vertices.Add(transform.InverseTransformPoint(position + rotation * vertex));
            foreach (int index in ChevronTriangles)
                triangles.Add(offset + index);
        }

        private void OnDestroy()
        {
            if (navigationInstance.valid)
                navigationInstance.Remove();
            if (navigation)
                Destroy(navigation);
            if (mesh)
                Destroy(mesh);
        }
    }
}
