using System.Collections.Generic;
using HorusMod.Economy;
using HorusMod.Interaction;
using UnityEngine;

namespace HorusMod.UI
{
    public sealed class HorusOverlay
    {
        private struct OverlayItem
        {
            public Unit Unit;
            public Rect Rect;
            public Color Color;
            public bool Hover;
        }

        private struct OrderMarker
        {
            public Vector3 Position;
            public float Started;
            public Unit[] Sources;
        }

        private const int MaxOverlayUnits = 64;
        private readonly HorusSelection selection;
        private readonly List<OverlayItem> items = new List<OverlayItem>(MaxOverlayUnits);
        private readonly OrderMarker[] markers = new OrderMarker[16];
        private int markerWrite;
        private int hiddenSelectionCount;
        private bool showHelp;
        private readonly List<GlobalPosition> patrolDraft = new List<GlobalPosition>();
        private bool patrolPlanning;
        private bool patrolCursorValid;
        private GlobalPosition patrolCursor;
        private HorusGroupOrderTargetMode groupOrderTargetMode;
        private int groupOrderUnitCount;

        public int VisibleCount => items.Count;

        public HorusOverlay(HorusSelection selection, HorusOrders orders)
        {
            this.selection = selection;
            orders.OrderIssued += AddMarker;
        }

        public void Update(bool allowShortcuts)
        {
            if (allowShortcuts && Input.GetKeyDown(KeyCode.F1)) showHelp = !showHelp;
            items.Clear();
            hiddenSelectionCount = 0;
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < selection.Units.Count && items.Count < MaxOverlayUnits; i++)
                AddUnit(selection.Units[i], false, cam);
            hiddenSelectionCount = Mathf.Max(0, selection.Units.Count - MaxOverlayUnits);
            if (selection.Hover != null && !selection.Contains(selection.Hover) && items.Count < MaxOverlayUnits)
                AddUnit(selection.Hover, true, cam);
        }

        public void SetPatrolDraft(IReadOnlyList<GlobalPosition> points, bool cursorValid, GlobalPosition cursor)
        {
            patrolDraft.Clear();
            if (points != null)
                for (int i = 0; i < points.Count; i++) patrolDraft.Add(points[i]);
            patrolPlanning = true;
            patrolCursorValid = cursorValid;
            patrolCursor = cursor;
        }

        public void ClearPatrolDraft()
        {
            patrolDraft.Clear();
            patrolPlanning = false;
            patrolCursorValid = false;
        }

        public void SetGroupOrderTargeting(HorusGroupOrderTargetMode mode, int unitCount)
        {
            groupOrderTargetMode = mode;
            groupOrderUnitCount = unitCount;
        }

        public void ClearGroupOrderTargeting()
        {
            groupOrderTargetMode = HorusGroupOrderTargetMode.None;
            groupOrderUnitCount = 0;
        }

        public void Draw(bool marqueeActive, Rect marqueeRawScreen)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D white = HorusTheme.Pixel(Color.white);
            if (DynamicMap.mapMaximized)
            {
                DrawFactoryMap(SceneSingleton<DynamicMap>.i, white);
                return; // World-space brackets and orders do not project onto the map.
            }
            foreach (OverlayItem item in items) DrawBracket(item.Rect, item.Color, item.Hover ? 1f : 2f, white);

            Camera cam = Camera.main;
            if (cam != null)
            {
                DrawPatrolDraft(cam, white);
                for (int i = 0; i < markers.Length; i++)
                {
                    float age = Time.unscaledTime - markers[i].Started;
                    if (markers[i].Started <= 0f || age > 1.5f) continue;
                    Vector3 p = cam.WorldToScreenPoint(markers[i].Position);
                    if (p.z <= 0f) continue;
                    float radius = Mathf.Lerp(34f, 8f, age / 1.5f);
                    Rect ring = new Rect(p.x - radius, Screen.height - p.y - radius, radius * 2f, radius * 2f);
                    Color markerColor = new Color(HorusTheme.Accent.r, HorusTheme.Accent.g, HorusTheme.Accent.b, 1f - age / 1.5f);
                    DrawBracket(ring, markerColor, 2f, white);
                    Unit[] sources = markers[i].Sources;
                    if (sources == null) continue;
                    Vector2 targetGui = new Vector2(p.x, Screen.height - p.y);
                    for (int sourceIndex = 0; sourceIndex < sources.Length; sourceIndex++)
                    {
                        Unit source = sources[sourceIndex];
                        if (source == null || source.disabled) continue;
                        Vector3 sourceScreen = cam.WorldToScreenPoint(source.transform.position);
                        if (sourceScreen.z <= 0f) continue;
                        DrawLine(
                            new Vector2(sourceScreen.x, Screen.height - sourceScreen.y),
                            targetGui,
                            markerColor,
                            1f,
                            white);
                    }
                }
            }

            if (marqueeActive)
            {
                Rect guiRect = RawScreenToGui(marqueeRawScreen);
                Color fill = new Color(HorusTheme.Accent.r, HorusTheme.Accent.g, HorusTheme.Accent.b, 0.12f);
                GUI.color = fill;
                GUI.DrawTexture(guiRect, white);
                GUI.color = HorusTheme.Accent;
                DrawRectOutline(guiRect, 1f, white);
                GUI.color = Color.white;
            }

            if (selection.Hover != null)
            {
                Vector2 mouse = new Vector2(Input.mousePosition.x + 14f, Screen.height - Input.mousePosition.y + 14f);
                Unit unit = selection.Hover;
                string faction = unit.NetworkHQ != null && unit.NetworkHQ.faction != null ? unit.NetworkHQ.faction.factionName : "Neutral";
                GUI.Label(new Rect(mouse.x, mouse.y, 260f, 22f), $"{unit.unitName} · {faction}", HorusTheme.Pill);
            }

            if (showHelp)
            {
                GUI.Box(new Rect(Screen.width - 330f, 24f, 310f, 265f), GUIContent.none, HorusTheme.Card);
                GUI.Label(new Rect(Screen.width - 316f, 35f, 284f, 243f),
                    "<b>HORUS CONTROLS</b>\n" +
                    "WASD move · Q/E down/up · Shift boost\n" +
                    "Wheel speed · F10 camera only\n" +
                    "LMB select / place · Shift add / repeat place\n" +
                    "Drag LMB box-select · Ctrl remove\n" +
                    "RMB unit menu / world move · Alt+RMB world menu\n" +
                    "Drag RMB to look (stationary hold remains a click)\n" +
                    "MMB / Del delete · Esc cancel\n" +
                    "F focus · H hold · Ctrl+D duplicate\n" +
                    "Ctrl+A select Horus units\n" +
                    "Ctrl+1–9 assign · 1–9 recall\n" +
                    "Ctrl+Z / Ctrl+Y undo / redo",
                    HorusTheme.Label);
            }

            if (hiddenSelectionCount > 0)
                GUI.Label(new Rect(Screen.width - 130f, Screen.height - 42f, 110f, 24f), $"+{hiddenSelectionCount} more", HorusTheme.Pill);

            if (patrolPlanning)
                GUI.Label(new Rect(Screen.width * 0.5f - 260f, 18f, 520f, 26f),
                    $"PATROL ROUTE · {patrolDraft.Count} point(s) · LMB add · Backspace undo · Enter confirm · RMB/Esc cancel",
                    HorusTheme.Pill);
            else if (groupOrderTargetMode != HorusGroupOrderTargetMode.None)
                GUI.Label(new Rect(Screen.width * 0.5f - 310f, 18f, 620f, 26f),
                    $"{groupOrderUnitCount} UNIT(S) · {HorusGroupOrderTargetPolicy.Prompt(groupOrderTargetMode)}",
                    HorusTheme.Pill);
        }

        private void DrawFactoryMap(DynamicMap map, Texture2D white)
        {
            if (!FactoryMapContacts.Available(map)) return;
            const float r = FactoryMapContacts.HitRadius;
            Unit hover = FactoryMapContacts.Pick(map, Input.mousePosition);
            Unit labelUnit = null;
            string faction = null;
            Vector2 labelPoint = default;
            Vector2 hoverPoint = default;
            if (hover != null) FactoryMapContacts.TryProject(map, hover, out hoverPoint);
            Color previous = GUI.color;
            foreach (var site in RtsFactoryManager.Instance.activeFactories)
            {
                if (site?.activeProducedUnits == null) continue;
                foreach (Unit unit in site.activeProducedUnits)
                {
                    if (!FactoryMapContacts.TryProject(map, unit, out var point)) continue;
                    float x = point.x, y = Screen.height - point.y;
                    bool selected = selection.Contains(unit);
                    bool highlighted = selected || hover == unit;
                    Color color = selected ? HorusTheme.Accent : Color.white;
                    // Leave a visible game symbol intact. A tracked icon can also
                    // be stale or hidden, so its presence alone is insufficient.
                    if (!NativeIconVisible(map, unit, point))
                    {
                        var hq = unit.NetworkHQ;
                        Color tint = hq != null && hq.faction != null ? hq.faction.color : color;
                        GUI.color = HorusTheme.BgWindow;
                        GUI.DrawTexture(new Rect(x - 10f, y - 10f, 20f, 20f), white);
                        GUI.color = Color.white;
                        var def = unit.definition;
                        Sprite icon = def == null ? null : def.mapIcon != null ? def.mapIcon : def.friendlyIcon;
                        HorusWidgets.SpriteImage(new Rect(x - 8f, y - 8f, 16f, 16f), icon, Color.Lerp(tint, Color.white, 0.35f));
                    }
                    DrawBracket(new Rect(x - r - 1f, y - r - 1f, r * 2f + 2f, r * 2f + 2f), HorusTheme.BgWindow, 3f, white);
                    DrawBracket(new Rect(x - r, y - r, r * 2f, r * 2f), color, highlighted ? 2f : 1f, white);
                    // Paint the selected name last, including when a second
                    // contact shares its pixel at the current zoom.
                    bool selectedAtHover = selected && selection.Count == 1 &&
                        (hover == null || FactoryMapContacts.Pixel(point) == FactoryMapContacts.Pixel(hoverPoint));
                    if (selectedAtHover || (labelUnit == null && hover == unit))
                    {
                        labelUnit = unit;
                        faction = site.factionName;
                        labelPoint = new Vector2(x, y);
                    }
                }
            }
            if (labelUnit != null)
            {
                float x = labelPoint.x, y = labelPoint.y;
                if (selection.Contains(labelUnit))
                    DrawBracket(new Rect(x - r, y - r, r * 2f, r * 2f), HorusTheme.Accent, 2f, white);
                float left = Mathf.Clamp(x + r + 4f, 0f, Screen.width - 218f);
                float top = Mathf.Clamp(y - r - 26f, 0f, Screen.height - 24f);
                string label = $"Factory  ·  {labelUnit.unitName}  ·  {faction}";
                GUI.Label(new Rect(left, top, 218f, 24f),
                    HorusWidgets.Ellipsize(label, HorusTheme.Pill, 218f), HorusTheme.Pill);
            }
            GUI.color = previous;
        }

        private static bool NativeIconVisible(DynamicMap map, Unit unit, Vector2 point)
        {
            if (!map.TryGetIcon(unit, out var icon) || icon == null) return false;
            var image = icon.iconImage;
            return image != null && image.isActiveAndEnabled && image.sprite != null && image.color.a > 0.01f &&
                ((Vector2)image.transform.position - point).sqrMagnitude < 100f;
        }

        private void DrawPatrolDraft(Camera cam, Texture2D white)
        {
            if (!patrolPlanning || patrolDraft.Count == 0) return;
            Color color = HorusTheme.Accent;
            Vector2? previous = null;
            for (int i = 0; i < patrolDraft.Count; i++)
            {
                Vector3 screen = cam.WorldToScreenPoint(patrolDraft[i].ToLocalPosition());
                if (screen.z <= 0f) { previous = null; continue; }
                Vector2 point = new Vector2(screen.x, Screen.height - screen.y);
                if (previous.HasValue) DrawLine(previous.Value, point, color, 2f, white);
                GUI.color = color;
                GUI.DrawTexture(new Rect(point.x - 4f, point.y - 4f, 8f, 8f), white);
                GUI.color = Color.white;
                GUI.Label(new Rect(point.x + 7f, point.y - 11f, 36f, 22f), (i + 1).ToString(), HorusTheme.Pill);
                previous = point;
            }
            if (patrolCursorValid && previous.HasValue)
            {
                Vector3 screen = cam.WorldToScreenPoint(patrolCursor.ToLocalPosition());
                if (screen.z > 0f)
                    DrawLine(previous.Value, new Vector2(screen.x, Screen.height - screen.y), new Color(color.r, color.g, color.b, 0.55f), 1f, white);
            }
        }

        private void AddUnit(Unit unit, bool hover, Camera cam)
        {
            if (unit == null || unit.disabled || unit.definition == null) return;
            Vector3 center = cam.WorldToScreenPoint(unit.transform.position);
            if (center.z <= 0f || center.x < -100f || center.x > Screen.width + 100f || center.y < -100f || center.y > Screen.height + 100f) return;
            float half = Mathf.Max(unit.definition.length, unit.definition.width, 5f) * 0.5f;
            Vector3 edge = cam.WorldToScreenPoint(unit.transform.position + cam.transform.right * half);
            float radius = Mathf.Clamp(Vector2.Distance(center, edge), 10f, 300f);
            Color color = unit.NetworkHQ != null && unit.NetworkHQ.faction != null ? unit.NetworkHQ.faction.color : Color.gray;
            if (hover) color.a = 0.55f;
            items.Add(new OverlayItem
            {
                Unit = unit,
                Rect = new Rect(center.x - radius, Screen.height - center.y - radius, radius * 2f, radius * 2f),
                Color = color,
                Hover = hover
            });
        }

        private void AddMarker(Vector3 position, IReadOnlyList<Unit> units)
        {
            int sourceCount = units != null ? Mathf.Min(MaxOverlayUnits, units.Count) : 0;
            var sources = new Unit[sourceCount];
            for (int i = 0; i < sourceCount; i++) sources[i] = units[i];
            markers[markerWrite] = new OrderMarker { Position = position, Started = Time.unscaledTime, Sources = sources };
            markerWrite = (markerWrite + 1) % markers.Length;
        }

        private static void DrawLine(Vector2 from, Vector2 to, Color color, float thickness, Texture2D texture)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length < 1f) return;
            Matrix4x4 previous = GUI.matrix;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
            GUI.DrawTexture(new Rect(from.x, from.y - thickness * 0.5f, length, thickness), texture);
            GUI.matrix = previous;
            GUI.color = Color.white;
        }

        private static void DrawBracket(Rect rect, Color color, float thickness, Texture2D texture)
        {
            float arm = Mathf.Clamp(Mathf.Min(rect.width, rect.height) * 0.22f, 7f, 28f);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, arm, thickness), texture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, arm), texture);
            GUI.DrawTexture(new Rect(rect.xMax - arm, rect.y, arm, thickness), texture);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, arm), texture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, arm, thickness), texture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - arm, thickness, arm), texture);
            GUI.DrawTexture(new Rect(rect.xMax - arm, rect.yMax - thickness, arm, thickness), texture);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.yMax - arm, thickness, arm), texture);
            GUI.color = Color.white;
        }

        private static void DrawRectOutline(Rect rect, float thickness, Texture2D texture)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), texture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), texture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), texture);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), texture);
        }

        private static Rect RawScreenToGui(Rect raw)
        {
            return new Rect(raw.x, Screen.height - raw.yMax, raw.width, raw.height);
        }
    }
}
