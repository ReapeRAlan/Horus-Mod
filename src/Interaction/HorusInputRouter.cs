using System.Collections.Generic;
using HorusMod.Core;
using HorusMod.Logging;
using HorusMod.Placement;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HorusMod.Interaction
{
    public sealed class HorusInputRouter
    {
        private const float ClickMaxPixels = 6f;
        private const float DoubleClickSeconds = 0.32f;

        private readonly HorusManager owner;
        private readonly HorusSelection selection;
        private readonly HorusOrders orders;
        private readonly HorusOverlay overlay;
        internal readonly CameraShortcutInput CameraKeys = new CameraShortcutInput();

        private Vector2 rmbDownPos;
        private float rmbDownTime;
        private readonly RightGesture right = new RightGesture();
        private bool wasMapOpen;
        private System.Action<GlobalPosition> rallyPicked;
        private bool lmbSuppressedByMenu;
        private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>(16);
        private Vector2 lmbDownPos;
        private Unit lmbDownUnit;
        private bool lmbTracking;
        private float lastClickTime;
        private UnitDefinition lastClickDefinition;
        private readonly List<GlobalPosition> patrolDraft = new List<GlobalPosition>();
        private readonly List<Unit> patrolUnits = new List<Unit>();
        private bool patrolPlanning;
        private readonly List<Unit> groupOrderUnits = new List<Unit>();
        private HorusGroupOrderTargetMode groupOrderTargetMode;

        public HorusTool Tool { get; private set; } = HorusTool.Select;
        public WorldPick Pick { get; private set; }
        public bool MarqueeActive { get; private set; }
        public Rect MarqueeRawScreen { get; private set; }
        public bool Looking => right.Dragging && !wasMapOpen;
        public bool PatrolPlanning => patrolPlanning;
        public HorusGroupOrderTargetMode GroupOrderTargetMode => groupOrderTargetMode;

        public HorusInputRouter(HorusManager owner, HorusSelection selection, HorusOrders orders, HorusOverlay overlay)
        {
            this.owner = owner;
            this.selection = selection;
            this.orders = orders;
            this.overlay = overlay;
        }

        public void SetTool(HorusTool tool)
        {
            if (patrolPlanning) CancelPatrolRoute(showToast: false);
            if (groupOrderTargetMode != HorusGroupOrderTargetMode.None) CancelGroupOrderTargeting(showToast: false);
            rallyPicked = null;
            Tool = tool;
            if (tool == HorusTool.Select) owner.HideGhost();
        }

        public void BeginRallyPoint(System.Action<GlobalPosition> confirm)
        {
            if (confirm == null) return;
            owner.CancelPlacement();
            CancelPointerCapture();
            HorusContextMenu.Close();
            SetTool(HorusTool.Rally);
            rallyPicked = confirm;
        }

        private void ConfirmRally(GlobalPosition point)
        {
            var confirm = rallyPicked;
            SetTool(HorusTool.Select);
            confirm?.Invoke(point);
        }

        public void Update(bool cameraOnly = false)
        {
            bool mapOpen = DynamicMap.mapMaximized;
            if (mapOpen != wasMapOpen)
            {
                CancelPointerCapture();
                wasMapOpen = mapOpen;
            }
            if (owner.IsEditingText)
            {
                CancelPointerCapture();
                owner.HideGhost();
                if (!cameraOnly) overlay.Update(false);
                return;
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            CameraKeys.Update(ctrl, Input.GetKeyDown(KeyCode.A), Input.GetKeyDown(KeyCode.D),
                Input.GetKey(KeyCode.A), Input.GetKey(KeyCode.D));

            if (cameraOnly)
            {
                if (!mapOpen)
                {
                    UpdateRightMouse(false);
                    owner.UpdateFreeCamera(Looking);
                }
                return;
            }

            bool handledKey = false;
            if (groupOrderTargetMode != HorusGroupOrderTargetMode.None && Input.GetKeyDown(KeyCode.Escape))
            {
                CancelGroupOrderTargeting(showToast: true);
                handledKey = true;
            }
            else if (patrolPlanning && (!mapOpen || Input.GetKeyDown(KeyCode.Escape)))
                handledKey = HandlePatrolKeyboard();
            if (handledKey)
            {
                CancelPointerCapture();
                overlay.Update(true);
                return;
            }

            Vector2 mouse = owner.RawScreenToScaledGui(Input.mousePosition);
            var action = ContextMenuPointerPolicy.Classify(HorusContextMenu.IsOpen,
                HorusContextMenu.ContainsPoint(mouse), Input.GetMouseButtonDown(0), Input.GetMouseButtonDown(1));
            if (action != ContextMenuOutsideClickAction.None) HorusContextMenu.Close();
            if (action == ContextMenuOutsideClickAction.DismissAndConsume) lmbSuppressedByMenu = true;
            if (Input.GetMouseButtonUp(0)) lmbSuppressedByMenu = false;

            bool overHorusUi = owner.IsPointerOverHorusUI;
            bool targeting = patrolPlanning || groupOrderTargetMode != HorusGroupOrderTargetMode.None;
            if (Tool == HorusTool.Rally)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    SetTool(HorusTool.Select);
                    CancelPointerCapture();
                    overlay.Update(true);
                    return;
                }
            }
            else if (!targeting) HandleEmergencyAndShortcuts(mapOpen);

            if (mapOpen)
            {
                // Suspend the world draft until the map closes. The map is a UI
                // surface, so only the editor window blocks normal map clicks.
                owner.HideGhost();
                if (!targeting) UpdateMap(overHorusUi || lmbSuppressedByMenu);
                if (patrolPlanning) overlay.SetPatrolDraft(patrolDraft, false, default);
                overlay.Update(true);
                return;
            }

            bool inspectUi = targeting || Input.GetMouseButtonDown(1) || Input.GetMouseButtonUp(1);
            bool interactive = overHorusUi || (inspectUi && IsPointerOverInteractiveGameUi(Input.mousePosition));
            bool rightOwned = right.Tracking || Input.GetMouseButtonDown(1) || Input.GetMouseButtonUp(1);
            bool click = UpdateRightMouse(interactive);
            owner.UpdateFreeCamera(Looking);
            if (click)
            {
                if (groupOrderTargetMode != HorusGroupOrderTargetMode.None)
                    CancelGroupOrderTargeting(showToast: true);
                else if (patrolPlanning)
                    CancelPatrolRoute(showToast: true);
                else if (Tool == HorusTool.Rally)
                    SetTool(HorusTool.Select);
                else
                    HandleRightClick();
            }

            bool blocked = targeting ? interactive :
                overHorusUi || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            if (blocked || rightOwned || lmbSuppressedByMenu)
            {
                selection.SetHover(null);
                owner.HideGhost();
                if (rightOwned || !Input.GetMouseButton(0)) ClearLeftGesture();
                if (patrolPlanning) overlay.SetPatrolDraft(patrolDraft, false, default);
                overlay.Update(true);
                return;
            }

            // Pick after navigation so the preview and confirmation share a ray.
            Pick = WorldPick.FromScreen(Input.mousePosition);
            selection.SetHover(Tool == HorusTool.Select ? Pick.Unit : null);
            if (Tool == HorusTool.Rally)
            {
                if (Input.GetMouseButtonDown(0) && Pick.Valid) ConfirmRally(Pick.Point.ToGlobalPosition());
            }
            else if (groupOrderTargetMode != HorusGroupOrderTargetMode.None)
            {
                if (Input.GetMouseButtonDown(0))
                    ExecuteGroupOrderTarget(HorusGroupOrderTargetPolicy.RequiresUnit(groupOrderTargetMode)
                        ? WorldPick.WithScreenUnitFallback(Pick, Input.mousePosition) : Pick);
            }
            else if (patrolPlanning)
            {
                if (Input.GetMouseButtonDown(0) && Pick.Valid)
                {
                    patrolDraft.Add(Pick.Point.ToGlobalPosition());
                    HorusToasts.Show($"Patrol point {patrolDraft.Count} added");
                }
                overlay.SetPatrolDraft(patrolDraft, Pick.Valid, Pick.Point.ToGlobalPosition());
            }
            else
            {
                if (Tool == HorusTool.Place) owner.UpdateGhostAt(Pick);
                UpdateLeftMouse();
                if (Input.GetMouseButtonDown(2)) DeleteUnderCursor();
            }

            overlay.Update(true);
        }

        private void ClearLeftGesture()
        {
            lmbTracking = false;
            lmbDownUnit = null;
            MarqueeActive = false;
        }

        public void Deactivate()
        {
            CancelPointerCapture();
            HorusContextMenu.Close();
            if (Tool == HorusTool.Rally) SetTool(HorusTool.Select);
            CancelPatrolRoute(showToast: false);
            CancelGroupOrderTargeting(showToast: false);
        }

        public void CancelPointerCapture()
        {
            right.Reset();
            ClearLeftGesture();
            lastClickDefinition = null;
            CameraKeys.Reset();
            owner.StopCamera();
            lmbSuppressedByMenu = false;
            owner.SetHorusCursorLock(false);
        }

        public void Reset()
        {
            Deactivate();
            selection.Clear();
            Tool = HorusTool.Select;
        }

        private void UpdateLeftMouse()
        {
            if (Tool == HorusTool.Place)
            {
                if (Input.GetMouseButtonDown(0) && Pick.Valid)
                {
                    bool repeat = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    LogPickDiagnostics();
                    Unit spawned = owner.PlaceAtWorld(Pick.Point);
                    // Keep placement armed when a validation/confirmation gate rejects
                    // the click (RTS two-step, live ordnance, lookup-only content, etc.).
                    if (owner.LastPlacementConsumed && (!repeat || owner.LastPlacementWasLiveOrdnance))
                    {
                        // Keep the designated target selected after a live-ordnance shot so
                        // the operator can inspect it or arm another weapon without finding
                        // the target again. Ordinary placement still selects the new unit.
                        if (spawned != null && !owner.LastPlacementWasLiveOrdnance)
                            selection.Select(spawned, false, false);
                        owner.CancelPlacement();
                    }
                }
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                lmbDownPos = Input.mousePosition;
                lmbDownUnit = Pick.Unit;
                lmbTracking = true;
                MarqueeActive = lmbDownUnit == null;
                MarqueeRawScreen = new Rect(lmbDownPos, Vector2.zero);
            }

            if (lmbTracking && Input.GetMouseButton(0))
            {
                Vector2 current = Input.mousePosition;
                if ((current - lmbDownPos).sqrMagnitude > ClickMaxPixels * ClickMaxPixels)
                {
                    MarqueeActive = true;
                    MarqueeRawScreen = Rect.MinMaxRect(
                        Mathf.Min(lmbDownPos.x, current.x),
                        Mathf.Min(lmbDownPos.y, current.y),
                        Mathf.Max(lmbDownPos.x, current.x),
                        Mathf.Max(lmbDownPos.y, current.y));
                }
            }

            if (lmbTracking && Input.GetMouseButtonUp(0))
            {
                Vector2 current = Input.mousePosition;
                bool dragged = (current - lmbDownPos).sqrMagnitude > ClickMaxPixels * ClickMaxPixels;
                bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                bool remove = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (dragged)
                {
                    selection.SelectInScreenRect(MarqueeRawScreen, add, remove, Camera.main);
                }
                else
                {
                    Unit clicked = Pick.Unit ?? lmbDownUnit;
                    if (clicked != null && clicked.definition == lastClickDefinition && Time.unscaledTime - lastClickTime <= DoubleClickSeconds)
                    {
                        selection.SelectDefinitionOnScreen(clicked.definition, Camera.main);
                        lastClickDefinition = null;
                    }
                    else
                    {
                        selection.Select(clicked, add, remove);
                        lastClickDefinition = clicked != null ? clicked.definition : null;
                        lastClickTime = Time.unscaledTime;
                    }
                }
                lmbTracking = false;
                MarqueeActive = false;
            }
        }

        /// <summary>
        /// One-shot diagnostic for "placement lands somewhere other than the click point":
        /// dumps exactly what the pick ray found (or didn't) at the moment of the click,
        /// including whether the water-plane fallback substituted a different point.
        /// </summary>
        private void LogPickDiagnostics()
        {
            Camera cam = Camera.main;
            Vector3 mouse = Input.mousePosition;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float distCamToPoint = Vector3.Distance(camPos, Pick.Point);
            float waterEnter = 0f;
            bool waterPlaneHit = cam != null && Datum.origin != null &&
                Datum.WaterPlane().Raycast(cam.ScreenPointToRay(mouse), out waterEnter);
            HorusLog.Info("Placement",
                $"Click pick: cam={(cam != null ? cam.name : "null")} camPos={FormatV(camPos)} " +
                $"mouse={mouse.x:F0},{mouse.y:F0} pickValid={Pick.Valid} pickPoint={FormatV(Pick.Point)} " +
                $"pickDistance={Pick.Distance:F1} hitCollider={(Pick.Hit.collider != null ? Pick.Hit.collider.name : "none")} " +
                $"camToPickDistance={distCamToPoint:F1} datumOrigin={(Datum.origin != null ? FormatV(Datum.origin.position) : "null")} " +
                $"waterPlaneWouldHit={waterPlaneHit} waterEnter={(waterPlaneHit ? waterEnter.ToString("F1") : "n/a")}.");
        }

        private static string FormatV(Vector3 v) => $"({v.x:F1},{v.y:F1},{v.z:F1})";

        private bool UpdateRightMouse(bool overGui)
        {
            if (Input.GetMouseButtonDown(1))
            {
                rmbDownPos = Input.mousePosition;
                rmbDownTime = Time.unscaledTime;
                right.Begin(overGui);
            }
            if (!right.Tracking) return false;
            Vector2 delta = (Vector2)Input.mousePosition - rmbDownPos;
            if (Input.GetMouseButtonUp(1)) return right.Release(delta.x, delta.y, overGui);
            if (Input.GetMouseButton(1)) right.Move(delta.x, delta.y);
            else right.Reset(); // Focus changes can swallow MouseUp.
            return false;
        }

        private void HandleRightClick()
        {
            WorldPick pick = WorldPick.WithScreenUnitFallback(WorldPick.FromScreen(rmbDownPos), rmbDownPos);
            string outcome = OnRightClick(pick, out int itemCount);
            HorusLog.Verbose("Input", $"RMB outcome={outcome} duration={Time.unscaledTime - rmbDownTime:F3}s " +
                $"pickValid={pick.Valid} unit={(pick.Unit != null ? pick.Unit.unitName : "none")} menuItems={itemCount}.");
        }

        private string OnRightClick(WorldPick pick, out int itemCount)
        {
            itemCount = 0;
            if (Tool == HorusTool.Place)
            {
                owner.CancelPlacement();
                return "cancel-placement";
            }

            bool forceMenu = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (pick.Unit != null)
            {
                bool useAsTacticalTarget = selection.HasSelection && !selection.Contains(pick.Unit) &&
                    orders.IsTacticalTarget(selection.Units, pick.Unit);
                if (!selection.Contains(pick.Unit) && !useAsTacticalTarget) selection.Select(pick.Unit, false, false);
                List<ContextMenuItem> items;
                try
                {
                    items = HorusContextMenuBuilder.BuildForUnits(owner, selection, orders, pick);
                }
                catch (System.Exception ex)
                {
                    HorusLog.Error("Input", $"RMB menu builder failed; opening tactical fallback. {ex}");
                    items = HorusContextMenuBuilder.BuildFallbackForSelection(owner, selection, orders);
                }
                itemCount = items.Count;
                HorusContextMenu.Open(owner.RawScreenToScaledGui(rmbDownPos), items);
                HorusLog.Info("Input", $"RMB unit menu opened for '{pick.Unit.unitName}' with {itemCount} option(s).");
                return "unit-menu";
            }
            else if (forceMenu)
            {
                List<ContextMenuItem> items = HorusContextMenuBuilder.BuildForWorld(owner, selection, orders, pick);
                itemCount = items.Count;
                HorusContextMenu.Open(owner.RawScreenToScaledGui(rmbDownPos), items);
                return "world-menu";
            }
            else if (selection.HasSelection && pick.Valid)
            {
                orders.IssueMove(selection.Units, pick.Point.ToGlobalPosition(), owner.CurrentFormation);
                return "move-order";
            }
            else
            {
                List<ContextMenuItem> items = HorusContextMenuBuilder.BuildForWorld(owner, selection, orders, pick);
                itemCount = items.Count;
                HorusContextMenu.Open(owner.RawScreenToScaledGui(rmbDownPos), items);
                return "world-menu";
            }
        }

        public bool BeginPatrolRoute(IReadOnlyList<Unit> units, GlobalPosition firstPoint)
        {
            if (units == null || units.Count == 0) return false;
            patrolUnits.Clear();
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null) patrolUnits.Add(units[i]);
            if (patrolUnits.Count == 0) return false;
            patrolDraft.Clear();
            patrolDraft.Add(firstPoint);
            patrolPlanning = true;
            CancelPointerCapture();
            HorusContextMenu.Close();
            overlay.SetPatrolDraft(patrolDraft, false, default);
            HorusToasts.Show("Patrol route started: add points, then press Enter");
            return true;
        }

        public bool BeginGroupOrderTargeting(HorusGroupOrderTargetMode mode, IReadOnlyList<Unit> units)
        {
            if (mode == HorusGroupOrderTargetMode.None || units == null || units.Count == 0) return false;
            if (Tool != HorusTool.Select) owner.CancelPlacement();
            if (patrolPlanning) CancelPatrolRoute(showToast: false);
            groupOrderUnits.Clear();
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && !units[i].disabled) groupOrderUnits.Add(units[i]);
            if (groupOrderUnits.Count == 0) return false;
            groupOrderTargetMode = mode;
            lmbTracking = false;
            MarqueeActive = false;
            CancelPointerCapture();
            HorusContextMenu.Close();
            overlay.SetGroupOrderTargeting(mode, groupOrderUnits.Count);
            HorusToasts.Show(HorusGroupOrderTargetPolicy.Prompt(mode));
            HorusLog.Info("Orders", $"Group {mode} targeting armed for {groupOrderUnits.Count} unit(s).");
            return true;
        }

        private void ExecuteGroupOrderTarget(WorldPick pick)
        {
            HorusGroupOrderTargetMode mode = groupOrderTargetMode;
            if (mode == HorusGroupOrderTargetMode.None) return;
            if (HorusGroupOrderTargetPolicy.RequiresUnit(mode) && pick.Unit == null)
            {
                HorusToasts.Show(mode == HorusGroupOrderTargetMode.AttackTarget
                    ? "Select a known enemy unit"
                    : "Select a friendly unit to guard");
                return;
            }
            if (!HorusGroupOrderTargetPolicy.RequiresUnit(mode) && !pick.Valid)
            {
                HorusToasts.Show("Select a valid world destination");
                return;
            }

            var units = new List<Unit>(groupOrderUnits);
            bool accepted = false;
            switch (mode)
            {
                case HorusGroupOrderTargetMode.Move:
                    accepted = orders.IssueMove(units, pick.Point.ToGlobalPosition(), owner.CurrentFormation);
                    break;
                case HorusGroupOrderTargetMode.AttackMove:
                    accepted = orders.IssueAttackMove(units, pick.Point.ToGlobalPosition());
                    break;
                case HorusGroupOrderTargetMode.Patrol:
                    CancelGroupOrderTargeting(showToast: false);
                    BeginPatrolRoute(units, pick.Point.ToGlobalPosition());
                    return;
                case HorusGroupOrderTargetMode.AttackTarget:
                    accepted = orders.IssueAttackTarget(units, pick.Unit);
                    break;
                case HorusGroupOrderTargetMode.Guard:
                    accepted = orders.IssueGuard(units, pick.Unit);
                    break;
            }
            if (accepted) CancelGroupOrderTargeting(showToast: false);
        }

        private void CancelGroupOrderTargeting(bool showToast)
        {
            if (groupOrderTargetMode == HorusGroupOrderTargetMode.None && groupOrderUnits.Count == 0) return;
            groupOrderTargetMode = HorusGroupOrderTargetMode.None;
            groupOrderUnits.Clear();
            overlay.ClearGroupOrderTargeting();
            if (showToast) HorusToasts.Show("Group order targeting cancelled");
        }

        private bool HandlePatrolKeyboard()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelPatrolRoute(showToast: true);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                if (patrolDraft.Count > 1) patrolDraft.RemoveAt(patrolDraft.Count - 1);
                HorusToasts.Show($"Patrol route: {patrolDraft.Count} point(s)");
                return true;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (patrolDraft.Count < 2)
                {
                    HorusToasts.Show("Patrol needs at least two points");
                    return true;
                }
                orders.IssuePatrol(patrolUnits, patrolDraft);
                CancelPatrolRoute(showToast: false);
                return true;
            }
            return false;
        }

        private void CancelPatrolRoute(bool showToast)
        {
            if (!patrolPlanning && patrolDraft.Count == 0) return;
            patrolPlanning = false;
            patrolDraft.Clear();
            patrolUnits.Clear();
            overlay.ClearPatrolDraft();
            if (showToast) HorusToasts.Show("Patrol route cancelled");
        }

        internal bool IsPointerOverInteractiveGameUi(Vector2 rawScreenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            var pointer = new PointerEventData(eventSystem) { position = rawScreenPosition };
            uiRaycastResults.Clear();
            eventSystem.RaycastAll(pointer, uiRaycastResults);
            for (int i = 0; i < uiRaycastResults.Count; i++)
            {
                GameObject target = uiRaycastResults[i].gameObject;
                if (target == null) continue;
                Selectable selectable = target.GetComponentInParent<Selectable>();
                if (selectable != null && selectable.IsActive() && selectable.IsInteractable()) return true;
                if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) != null ||
                    ExecuteEvents.GetEventHandler<IBeginDragHandler>(target) != null ||
                    ExecuteEvents.GetEventHandler<IDragHandler>(target) != null ||
                    ExecuteEvents.GetEventHandler<IScrollHandler>(target) != null)
                    return true;
            }
            return false;
        }

        private void UpdateMap(bool overGui)
        {
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            GlobalPosition mapPosition = default;
            bool valid = !overGui && map != null && map.TryGetCursorCoordinates(out mapPosition);
            bool click = UpdateRightMouse(!valid);
            if (!valid || right.Tracking) return;
            if (click)
            {
                if (Tool == HorusTool.Rally) SetTool(HorusTool.Select);
                else if (Tool == HorusTool.Place || Tool == HorusTool.MapPlace) owner.CancelPlacement();
                else if (selection.HasSelection) orders.IssueMove(selection.Units, mapPosition, owner.CurrentFormation);
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (Tool == HorusTool.Rally) ConfirmRally(mapPosition);
                else if (Tool == HorusTool.Place || Tool == HorusTool.MapPlace)
                {
                    bool repeat = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    Unit spawned = owner.PlaceAtMap(mapPosition);
                    if (owner.LastPlacementConsumed && (!repeat || owner.LastPlacementWasLiveOrdnance))
                    {
                        if (spawned != null) selection.Select(spawned, false, false);
                        owner.CancelPlacement();
                    }
                }
                else
                {
                    // Resolve a visible editor contact in pixels, independent of
                    // zoom and UnitRegistry timing. Placement and rally win above.
                    bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    bool remove = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    Unit cycleAfter = !add && !remove && selection.Count == 1 ? selection.Units[0] : null;
                    Unit nearest = FactoryMapContacts.Pick(map, Input.mousePosition, cycleAfter);
                    if (nearest == null) nearest = FindNearestMapUnit(mapPosition, 500f);
                    selection.Select(nearest, add, remove);
                }
            }
        }

        private static Unit FindNearestMapUnit(GlobalPosition target, float radius)
        {
            if (UnitRegistry.allUnits == null) return null;
            Unit nearest = null;
            float best = radius * radius;
            Vector3 targetVector = target.AsVector3();
            foreach (Unit unit in UnitRegistry.allUnits)
            {
                if (unit == null || unit.disabled || unit.unitState == Unit.UnitState.Destroyed) continue;
                Vector3 p = unit.GlobalPosition().AsVector3();
                float dx = p.x - targetVector.x;
                float dz = p.z - targetVector.z;
                float distance = dx * dx + dz * dz;
                if (distance < best)
                {
                    best = distance;
                    nearest = unit;
                }
            }
            return nearest;
        }

        private void DeleteUnderCursor()
        {
            if (Pick.Unit == null) return;
            if (selection.Contains(Pick.Unit)) owner.DeleteSelection();
            else owner.DeleteUnits(new[] { Pick.Unit });
        }

        private void HandleEmergencyAndShortcuts(bool mapOpen)
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (HorusPlugin.HotkeyDeselectUnit != null && Input.GetKeyDown(HorusPlugin.HotkeyDeselectUnit.Value))
            {
                owner.CancelPlacement();
                selection.Clear();
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (HorusContextMenu.IsOpen) HorusContextMenu.Close();
                else if (MarqueeActive) { MarqueeActive = false; lmbTracking = false; }
                else if (Tool != HorusTool.Select) owner.CancelPlacement();
                else selection.Clear();
            }
            if (Input.GetKeyDown(KeyCode.Delete)) owner.DeleteSelection();
            if (Input.GetKeyDown(KeyCode.F)) owner.FocusSelection();
            if (Input.GetKeyDown(KeyCode.H)) orders.SetHold(selection.Units, true);
            if (CameraKeys.Duplicate) owner.DuplicateSelection();
            if (CameraKeys.SelectAll) selection.SelectAll(owner.HorusSpawnedUnits);
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) HorusUndo.Undo();
            if (ctrl && Input.GetKeyDown(KeyCode.Y)) HorusUndo.Redo();
            if (Input.GetKeyDown(KeyCode.R) && Tool == HorusTool.Place) owner.ResetPlacementYaw();
            if (Input.GetKeyDown(KeyCode.Tab) && Tool == HorusTool.Place) owner.CycleFormation(shift ? -1 : 1);

            for (int i = 0; i < 9; i++)
            {
                KeyCode key = (KeyCode)((int)KeyCode.Alpha1 + i);
                if (!Input.GetKeyDown(key)) continue;
                if (ctrl) selection.AssignControlGroup(i);
                else selection.RecallControlGroup(i);
            }

            if (mapOpen && Input.GetKeyDown(KeyCode.M)) owner.CancelMapPlacement();
        }
    }
}
