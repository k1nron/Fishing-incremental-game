using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishingGame
{
    [Serializable]
    internal sealed class SceneVisualSlots
    {
        [SerializeField] private Transform[] sceneObjects = Array.Empty<Transform>();
        [SerializeField] private GameObject itemPrefab;
        [SerializeField, Min(-1), Tooltip("Maximum pooled items to display. Use -1 for no limit.")]
        private int maxSpawned = 32;

        private readonly List<Transform> spawned = new List<Transform>();
        private Transform parent;
        private int nextSlot;
        private int nextSpawned;

        public void Begin(Transform owner)
        {
            parent = owner;
            nextSlot = 0;
            nextSpawned = 0;
        }

        public bool Show(Vector3 position, Quaternion rotation)
        {
            while (nextSlot < sceneObjects.Length)
            {
                Transform item = sceneObjects[nextSlot++];
                if (!item)
                    continue;

                Place(item, position, rotation);
                return true;
            }

            if (!itemPrefab || !parent || (maxSpawned >= 0 && nextSpawned >= maxSpawned))
                return false;

            if (nextSpawned == spawned.Count)
            {
                GameObject item = UnityEngine.Object.Instantiate(itemPrefab, position, rotation, parent);
                if (item.TryGetComponent(out FishPickup pickup))
                    pickup.enabled = false;
                spawned.Add(item.transform);
            }

            Place(spawned[nextSpawned++], position, rotation);
            return true;
        }

        public void End()
        {
            for (int i = nextSlot; i < sceneObjects.Length; i++)
            {
                Transform item = sceneObjects[i];
                if (item && item.gameObject.activeSelf)
                    item.gameObject.SetActive(false);
            }

            for (int i = nextSpawned; i < spawned.Count; i++)
            {
                if (spawned[i].gameObject.activeSelf)
                    spawned[i].gameObject.SetActive(false);
            }
        }

        private static void Place(Transform item, Vector3 position, Quaternion rotation)
        {
            item.SetPositionAndRotation(position, rotation);
            if (!item.gameObject.activeSelf)
                item.gameObject.SetActive(true);
        }
    }

    [Serializable]
    internal sealed class SceneFishViews
    {
        [SerializeField] private SceneVisualSlots wholeFish = new SceneVisualSlots();
        [SerializeField] private SceneVisualSlots fillets = new SceneVisualSlots();
        [SerializeField] private Vector3 modelRotation = new Vector3(0f, 0f, 90f);

        public void Begin(Transform parent)
        {
            wholeFish.Begin(parent);
            fillets.Begin(parent);
        }

        public bool Show(FishKind kind, Vector3 position, Quaternion orientation)
        {
            SceneVisualSlots slots = kind == FishKind.Whole ? wholeFish : fillets;
            return slots.Show(position, orientation * Quaternion.Euler(modelRotation));
        }

        public void End()
        {
            wholeFish.End();
            fillets.End();
        }
    }

    [Serializable]
    internal sealed class FishStackView
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private Vector3 itemOffset = new Vector3(0f, 0.1f, 0f);
        [SerializeField] private SceneFishViews visuals = new SceneFishViews();

        public Vector3 PositionOr(Transform fallback) => (anchor ? anchor : fallback).position;

        public void Refresh(FishKind kind, int count)
        {
            visuals.Begin(anchor);
            if (anchor && count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!ShowAt(kind, i))
                        break;
                }
            }

            visuals.End();
        }

        public void Refresh(IReadOnlyList<FishKind> fish)
        {
            visuals.Begin(anchor);
            if (anchor)
            {
                int visibleCount = 0;
                foreach (FishKind kind in fish)
                {
                    if (ShowAt(kind, visibleCount))
                        visibleCount++;
                }
            }

            visuals.End();
        }

        private bool ShowAt(FishKind kind, int index)
        {
            return visuals.Show(kind, anchor.TransformPoint(itemOffset * index), anchor.rotation);
        }
    }
}
