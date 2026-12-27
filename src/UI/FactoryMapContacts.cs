using HorusMod.Economy;
using HorusMod.Networking;
using UnityEngine;

namespace HorusMod.UI
{
    // Editor-only contacts. Never create a game icon, alter tracking data or
    // add a marker to the combat HUD. Only the solo director can see all sides.
    internal static class FactoryMapContacts
    {
        internal const float HitRadius = 13f;

        internal static bool Available(DynamicMap map) =>
            HorusPermissions.IsLocalSinglePlayer() && DynamicMap.mapMaximized &&
            map != null && map.mapImage != null && map.mapImage.activeInHierarchy &&
            map.mapBackground != null && map.mapDisplayFactor > 0f &&
            RtsFactoryManager.Instance?.activeFactories != null;

        internal static bool TryProject(DynamicMap map, Unit unit, out Vector2 screen)
        {
            screen = default;
            if (RtsFactoryManager.IsDeadUnit(unit)) return false;
            // Mirror DynamicMap.UpdateIcons / UnitMapIcon.UpdateIcon, using
            // global X/Z even when Unity rebases the floating origin in flight.
            GlobalPosition p = unit.GlobalPosition();
            screen = map.mapImage.transform.TransformPoint(
                new Vector3(p.x * map.mapDisplayFactor, p.z * map.mapDisplayFactor, 0f));
            return screen.x >= 0f && screen.x < Screen.width && screen.y >= 0f && screen.y < Screen.height &&
                RectTransformUtility.RectangleContainsScreenPoint(map.mapBackground.rectTransform, screen, null);
        }

        internal static Vector2 Pixel(Vector2 point) => new Vector2(Mathf.Round(point.x), Mathf.Round(point.y));

        internal static Unit Pick(DynamicMap map, Vector2 pointer, Unit cycleAfter = null)
        {
            if (!Available(map)) return null;
            float best = float.PositiveInfinity;
            Vector2 closest = default;
            bool takeNext = false;
            Unit result = null;
            foreach (var site in RtsFactoryManager.Instance.activeFactories)
            {
                if (site?.activeProducedUnits == null) continue;
                foreach (Unit unit in site.activeProducedUnits)
                {
                    if (!TryProject(map, unit, out var point)) continue;
                    // Include the four painted corners of the square bracket.
                    Vector2 delta = point - pointer;
                    if (delta.x < -HitRadius || delta.x > HitRadius ||
                        delta.y < -HitRadius || delta.y > HitRadius) continue;
                    Vector2 pixel = Pixel(point);
                    float d = (pixel - pointer).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        closest = pixel;
                        result = unit;
                        takeNext = unit == cycleAfter;
                    }
                    else if (cycleAfter != null && pixel == closest)
                    {
                        // At low zoom several outputs can be on the same pixel.
                        // Wrap to the first if the selected one was last.
                        if (takeNext) result = unit;
                        takeNext = unit == cycleAfter;
                    }
                }
            }
            return result;
        }
    }
}
