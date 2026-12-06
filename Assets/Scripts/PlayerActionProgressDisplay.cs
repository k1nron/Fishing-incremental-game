using UnityEngine;

namespace FishingGame
{
    public sealed class PlayerActionProgressDisplay : MonoBehaviour
    {
        [SerializeField] private FishingPlayer player;
        [SerializeField] private Camera view;
        [SerializeField] private ProgressArc arc;

        private void LateUpdate()
        {
            if (!player.isActiveAndEnabled || !player.TryGetActionProgress(out float progress))
            {
                arc.Hide();
                return;
            }

            transform.rotation = view.transform.rotation;
            arc.Show(progress);
        }

        private void OnDisable()
        {
            if (arc)
                arc.Hide();
        }
    }
}
