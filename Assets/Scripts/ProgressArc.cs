using UnityEngine;

namespace FishingGame
{
    public sealed class ProgressArc : MonoBehaviour
    {
        [SerializeField] private LineRenderer track;
        [SerializeField] private LineRenderer fill;
        [SerializeField, Min(0.01f)] private float radius = 0.75f;
        [SerializeField, Range(0f, 360f)] private float startAngle = 90f;
        [SerializeField, Range(1f, 360f)] private float sweep = 360f;

        private float lastProgress = -1f;

        private void Awake()
        {
            track.loop = Mathf.Approximately(sweep, 360f);
            Draw(track, 1f);
            Hide();
        }

        internal void Show(float progress)
        {
            progress = Mathf.Clamp01(progress);
            track.enabled = true;
            fill.enabled = progress > 0f;
            if (fill.enabled && !Mathf.Approximately(lastProgress, progress))
                Draw(fill, progress);
            lastProgress = progress;
        }

        internal void Hide()
        {
            if (track)
                track.enabled = false;
            if (fill)
                fill.enabled = false;
        }

        private void Draw(LineRenderer line, float progress)
        {
            float degrees = sweep * progress;
            int segments = Mathf.Max(1, Mathf.CeilToInt(degrees / 6f));
            line.positionCount = line.loop ? segments : segments + 1;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = (startAngle - degrees * i / segments) * Mathf.Deg2Rad;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
        }
    }
}
