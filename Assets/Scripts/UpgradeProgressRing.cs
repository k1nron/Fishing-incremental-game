using System.Collections;
using UnityEngine;

namespace FishingGame
{
    [RequireComponent(typeof(UpgradeZone))]
    public sealed class UpgradeProgressRing : MonoBehaviour
    {
        [SerializeField] private ProgressArc arc;

        private UpgradeZone zone;
        private int lastLevel;
        private Coroutine completion;

        internal Vector3 Center => arc ? arc.transform.position : transform.position;

        private void OnEnable()
        {
            zone = GetComponent<UpgradeZone>();
            lastLevel = zone.Level;
            zone.ProgressChanged += Refresh;
            Refresh(zone);
        }

        private void OnDisable()
        {
            if (zone)
                zone.ProgressChanged -= Refresh;
            StopAllCoroutines();
            completion = null;
            if (arc)
                arc.Hide();
        }

        private void Refresh(UpgradeZone upgrade)
        {
            if (completion != null)
            {
                StopCoroutine(completion);
                completion = null;
            }

            bool levelPurchased = upgrade.Level > lastLevel;
            lastLevel = upgrade.Level;
            if (levelPurchased)
            {
                arc.Show(1f);
                completion = StartCoroutine(HideAfterCompletion());
            }
            else if (upgrade.Paid == 0 || upgrade.IsUnlocked)
            {
                arc.Hide();
            }
            else
            {
                arc.Show((float)upgrade.Paid / upgrade.Cost);
            }
        }

        private IEnumerator HideAfterCompletion()
        {
            yield return new WaitForSeconds(0.45f);
            arc.Hide();
            completion = null;
        }
    }
}
