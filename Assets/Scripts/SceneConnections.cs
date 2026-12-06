using System;
using UnityEngine;

namespace FishingGame
{
    internal static class SceneConnections
    {
        public static T FindNearest<T>(Component origin, FindObjectsInactive inactive = FindObjectsInactive.Exclude,
            Func<T, Vector3> position = null) where T : Component
        {
            T nearest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (T candidate in UnityEngine.Object.FindObjectsByType<T>(inactive))
            {
                if (candidate.gameObject.scene != origin.gameObject.scene)
                    continue;

                Vector3 target = position == null ? candidate.transform.position : position(candidate);
                float distance = (target - origin.transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    nearest = candidate;
                    bestDistance = distance;
                }
            }

            return nearest;
        }
    }
}
