using UnityEngine;

namespace FishingGame
{
    public sealed class FishingPrototypeHud : MonoBehaviour
    {
        [SerializeField] private FishingPlayer player;
        [SerializeField] private Camera view;
        [SerializeField] private Texture2D coinIcon;
        [SerializeField] private FishingProgression progression;
        [SerializeField] private FishShop shop;
        [SerializeField] private Renderer shopBuilding;

        private readonly Plane[] shopFrustum = new Plane[6];
        private GUIStyle panel;
        private GUIStyle balanceLabel;
        private GUIStyle balanceShadow;
        private GUIStyle objectivePanel;
        private GUIStyle shopMarker;
        private GUIStyle paymentMarker;
        private GUIStyle paymentShadow;

        private void OnGUI()
        {
            if (!view || Event.current.type != EventType.Repaint)
                return;

            Rect viewport = view.pixelRect;
            var guiViewport = new Rect(viewport.x, Screen.height - viewport.yMax, viewport.width, viewport.height);
            if (Application.isMobilePlatform)
                DrawViewportBars(guiViewport);

            if (!player || player.Wallet == null)
                return;

            panel ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
            if (balanceLabel == null)
            {
                balanceLabel = new GUIStyle
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
                balanceShadow = new GUIStyle(balanceLabel)
                {
                    normal = { textColor = new Color(0.06f, 0.1f, 0.14f, 0.9f) }
                };
            }

            objectivePanel ??= new GUIStyle(panel) { wordWrap = true };
            shopMarker ??= new GUIStyle(panel) { fontSize = 14 };
            if (paymentMarker == null)
            {
                paymentMarker = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 26,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
                paymentShadow = new GUIStyle(paymentMarker)
                {
                    normal = { textColor = new Color(0.06f, 0.1f, 0.14f, 0.9f) }
                };
            }

            float scale = Mathf.Clamp(viewport.width / 720f, 0.75f, 1.25f);
            Matrix4x4 originalMatrix = GUI.matrix;
            GUI.BeginGroup(guiViewport);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = viewport.width / scale;
            float height = viewport.height / scale;

            DrawShopMarker(width, height);

            if (coinIcon)
                GUI.DrawTexture(new Rect(12f, 10f, 36f, 36f), coinIcon, ScaleMode.ScaleToFit);

            string balance = player.Wallet.Balance.ToString();
            const float balanceLeft = 51f;
            float balanceWidth = width - balanceLeft - 12f;
            GUI.Label(new Rect(balanceLeft + 1f, 11.5f, balanceWidth, 36f), balance, balanceShadow);
            GUI.Label(new Rect(balanceLeft, 10f, balanceWidth, 36f), balance, balanceLabel);

            if (progression)
            {
                string objectiveText = progression.CurrentObjective;
                if (progression.ShowEquipmentHint)
                    objectiveText += "\nRod and backpack upgrades are at the shop";

                var coinReward = progression.RecentCoinReward;
                if (coinReward > 0)
                    objectiveText += $"\nQuest complete · {coinReward} coins dropped";

                var objective = new GUIContent(objectiveText);
                float objectiveWidth = Mathf.Min(width - 24f, Mathf.Max(270f, objectivePanel.CalcSize(objective).x + 12f));
                float objectiveHeight = Mathf.Max(33f, objectivePanel.CalcHeight(objective, objectiveWidth));
                GUI.Box(new Rect(12f, 50f, objectiveWidth, objectiveHeight), objective, objectivePanel);

                UpgradeZone next = progression.CurrentUpgrade;
                if (next && next != progression.RodUpgrade && next != progression.BackpackUpgrade && next.IsAvailable)
                {
                    string payment = $"{next.Paid}/{next.Cost}";
                    if (next.IsNetUpgrade)
                        payment = $"Lv. {next.NetLevel} · {payment}";
                    DrawPaymentMarker(next.transform.position + Vector3.up * 1.9f, payment, width, height);
                }

                DrawEquipmentMarker(progression.RodUpgrade, "Rod", width, height);
                DrawEquipmentMarker(progression.BackpackUpgrade, "Backpack", width, height);
            }

            string hint;
            if (progression && (progression.RodUpgrade && progression.RodUpgrade.RequiresReentry ||
                                progression.BackpackUpgrade && progression.BackpackUpgrade.RequiresReentry))
            {
                hint = "Step off and back to buy the next level";
            }
            else
            {
                hint = player.CurrentAction switch
                {
                    FishingAction.CatchFish => "Fishing…",
                    FishingAction.CutFish => "Cutting fish…",
                    FishingAction.BuyUpgrade => "Buying upgrade…",
                    _ when progression && progression.NeedsCoinsForFirstUpgrade => "Catch and sell fish to earn coins",
                    _ => "Stop to fish, sell, or buy upgrades"
                };
            }
            GUI.Box(new Rect(12f, height - 46f, Mathf.Min(470f, width - 24f), 34f), hint, panel);
            GUI.matrix = originalMatrix;
            GUI.EndGroup();
        }

        private void DrawEquipmentMarker(UpgradeZone zone, string name, float width, float height)
        {
            if (!zone || !zone.IsVisible)
                return;

            Vector3 position = zone.transform.position + Vector3.up * 1.5f;
            Vector3 viewport = view.WorldToViewportPoint(position);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
                return;

            string label = $"{name} Lv. {zone.Level}/{zone.MaxLevel}";
            if (!zone.IsUnlocked)
                label += $" · {zone.Paid}/{zone.Cost}";

            Vector2 point = new Vector2(viewport.x * width, (1f - viewport.y) * height);
            GUI.Box(GetEdgeMarkerRect(point, label, shopMarker, 26f, width, height), label, shopMarker);
        }

        private static void DrawViewportBars(Rect viewport)
        {
            Texture2D black = Texture2D.blackTexture;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, viewport.yMin), black);
            GUI.DrawTexture(new Rect(0f, viewport.yMax, Screen.width, Screen.height - viewport.yMax), black);
            GUI.DrawTexture(new Rect(0f, viewport.yMin, viewport.xMin, viewport.height), black);
            GUI.DrawTexture(new Rect(viewport.xMax, viewport.yMin, Screen.width - viewport.xMax, viewport.height), black);
        }

        private void DrawShopMarker(float width, float height)
        {
            if (!shopBuilding)
                return;

            Bounds bounds = shopBuilding.bounds;
            GeometryUtility.CalculateFrustumPlanes(view, shopFrustum);
            const float labelHeight = 24f;
            if (GeometryUtility.TestPlanesAABB(shopFrustum, bounds))
            {
                Vector3 roof = bounds.center;
                roof.y = bounds.max.y + 0.35f;
                Vector3 viewportPoint = view.WorldToViewportPoint(roof);
                if (viewportPoint.z <= view.nearClipPlane)
                    return;

                const string label = "Shop";
                float labelWidth = shopMarker.CalcSize(new GUIContent(label)).x + 14f;
                var rect = new Rect(viewportPoint.x * width - labelWidth / 2f,
                    (1f - viewportPoint.y) * height - labelHeight, labelWidth, labelHeight);
                GUI.Box(rect, label, shopMarker);
                return;
            }

            if (!shop || shop.HasSoldFish)
                return;

            Vector3 viewport = view.WorldToViewportPoint(bounds.center);
            var direction = new Vector2(viewport.x - 0.5f, 0.5f - viewport.y);
            if (viewport.z < 0f && !view.orthographic)
                direction = -direction;

            var point = new Vector2((0.5f + direction.x) * width, (0.5f + direction.y) * height);
            string arrowLabel;
            if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
            {
                arrowLabel = direction.x < 0f ? "← Shop" : "Shop →";
                point.x = direction.x < 0f ? 0f : width;
            }
            else
            {
                arrowLabel = direction.y < 0f ? "↑ Shop" : "↓ Shop";
                point.y = direction.y < 0f ? 0f : height;
            }

            Rect edgeRect = GetEdgeMarkerRect(point, arrowLabel, shopMarker, labelHeight, width, height);
            GUI.Box(edgeRect, arrowLabel, shopMarker);
        }

        private void DrawPaymentMarker(Vector3 position, string label, float width, float height)
        {
            Vector3 viewportPoint = view.WorldToViewportPoint(position);
            if (viewportPoint.z <= 0f)
                return;
            var point = new Vector2(viewportPoint.x * width, (1f - viewportPoint.y) * height);

            if (point.x < 0f)
                label = "← " + label;
            else if (point.x > width)
                label += " →";
            else if (point.y < 0f)
                label = "↑ " + label;
            else if (point.y > height)
                label = "↓ " + label;

            Rect rect = GetEdgeMarkerRect(point, label, paymentMarker, 34f, width, height);
            var shadow = new Rect(rect.x + 1f, rect.y + 1.5f, rect.width, rect.height);
            GUI.Label(shadow, label, paymentShadow);
            GUI.Label(rect, label, paymentMarker);
        }

        private static Rect GetEdgeMarkerRect(Vector2 point, string label, GUIStyle style, float labelHeight,
            float width, float height)
        {
            float labelWidth = style.CalcSize(new GUIContent(label)).x + 14f;
            float left = Mathf.Clamp(point.x - labelWidth / 2f, 8f, width - labelWidth - 8f);
            float top = Mathf.Clamp(point.y - labelHeight + 4f, 110f, height - 51f - labelHeight);
            return new Rect(left, top, labelWidth, labelHeight);
        }
    }
}
