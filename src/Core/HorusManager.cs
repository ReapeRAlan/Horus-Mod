using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Networking;
using Mirage;
using HorusMod.Networking;
using HorusMod.Placement;
using HorusMod.Economy;
using HorusMod.Logging;
using HorusMod.Diagnostics;
using HorusMod.Data;
using HorusMod.Interaction;
using HorusMod.UI;
using HorusMod.UI.ContextMenu;
using HorusMod.Spawning;
using HorusMod.Loadouts;
using UnityEngine.SceneManagement;

namespace HorusMod.Core
{
    [System.Serializable]
    public class CustomGroupData
    {
        public string groupName;
        public System.Collections.Generic.List<string> unitNames = new System.Collections.Generic.List<string>();
        public float spacing = 30f;
        public string formation = "Column";
        public bool stationary = false;
        public float altitude = 0f;
    }

    public partial class HorusManager : MonoBehaviour
    {
        public static HorusManager Instance { get; private set; }
        public bool IsHorusActive => horusActive;

        private bool horusActive = false;
        private Rect windowRect; // Screen dimensions are available in Awake, not during deserialization.
        
        private int selectedFactionIndex = 0;
        private int pendingFactionIndex = -1;
        private int selectedCategoryIndex = 0;
        private string armedFactoryPresetName = null;
        private int cachedFactionCount = -1;
        private string[] cachedFactionLabels;
        
        private float spawnAltitude = 0f;
        private float spawnYaw = 0f;
        private string altitudeInputText = "0";
        private string yawInputText = "0";
        private bool hideGUI = false;
        private bool isMouseOverGUI = false;
        private readonly HorusTextInputPolicy textInput = new HorusTextInputPolicy();
        internal bool IsEditingText => textInput.IsEditing;
        private bool mapSpawnMode = false;
        private bool mapOpenedByHorus = false;
        private bool snapToGround = true;
        private bool alignToSurface = false;
        private Vector3 lastSurfaceNormal = Vector3.up;

        // Ghost preview (local-only, non-networked)
        private readonly GhostPreview ghost = new GhostPreview();
        private bool ghostPreviewEnabled = true;
        private UnitDefinition ghostBuildFailedDef;

        // Units spawned by Horus this session (for safe deletion)
        private readonly HashSet<Unit> horusSpawnedUnits = new HashSet<Unit>();
        private HorusSelection worldSelection;
        private HorusOrders worldOrders;
        private HorusInputRouter inputRouter;
        private HorusOverlay worldOverlay;
        private bool cursorLockedByHorus;
        private bool cursorStateCaptured;
        private CursorLockMode savedCursorLockState;
        private bool savedCursorVisible;
        private UnitDefinition armedDefinitionOverride;
        // Catalog buttons run during IMGUI MouseUp. Applying the new definition there
        // changes the GUILayout tree after Layout was calculated and makes the UI appear
        // one selection behind. Queue it and commit from Update before the next Layout.
        private UnitDefinition pendingArmDefinition;
        private Unit lastSpawnedUnit;
        private bool lastPlacementConsumed;
        private bool lastPlacementWasLiveOrdnance;
        private readonly Dictionary<string, string> acknowledgedLookupDefinitions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private int pendingForceIncompatible = -1;
        private string pendingLookupAcknowledgement;
        // Live-ordnance launch controls. Targeted modes remain explicit/off by default so
        // an unrelated world selection can never silently redirect a dangerous spawn.
        private float missileLaunchSpeed = 250f;
        private HorusOrdnanceTargetMode ordnanceTargetMode = HorusOrdnanceTargetMode.WorldPoint;
        private float ordnanceImpactHeight = 300f;
        private readonly Queue<Action> pendingUiActions = new Queue<Action>();
        private bool scrollAxisAvailable = true;

        // Grid snapping
        private bool gridSnapEnabled = false;
        private float gridSize = 10f;
        private static readonly float[] gridSizeOptions = { 1f, 5f, 10f, 25f, 50f, 100f };
        private string gridSizeInputText = "10";

        // Rotation snapping
        private bool rotationSnapEnabled = false;
        private float rotationSnapStep = 15f;
        private static readonly float[] rotationSnapOptions = { 1f, 5f, 15f, 45f, 90f };

        // UI section foldouts
        private bool showPlacementTools = false;
        private bool showGroupTools = false;
        private bool showAircraftCustomizationTools = false;
        private Vector2 mainScroll;

        // Performance & Throttled Cleanup
        private float lastPerformanceCleanupTime = 0f;

        // Aircraft Customization (Patch 0.33.4)
        public enum AircraftLoadoutMode { Default = 0, StandardPreset = 1, RandomStandardPreset = 2 }

        private enum PresetUiAction { None, SaveNew, Update, Rename, Duplicate, Delete, Reload }

        private sealed class AircraftEditorUiState
        {
            public AircraftLiveryMode LiveryMode = AircraftLiveryMode.Default;
            public LoadoutSourceKind LoadoutSource = LoadoutSourceKind.Default;
            public int LiveryIndex;
            public int StandardIndex;
            public int SavedPresetIndex;
            public string SavedPresetId = "";
            public string PresetName = "New preset";
            public float Skill = 0.5f;
            public bool ApplyToGroups;
            public bool ApplyToFactories;
            public FactionHQ PreviewHQ;
            public int AutomaticCount = -1;
            public float RefreshPreviewAt;
            public bool MirrorSymmetry;
            public bool ShowHardpoints;
            public int PendingLoadoutSourceIndex = -1;
            public int PendingLiveryMode = -1;
            public int PendingShowHardpoints = -1;
            public LoadoutDraft Draft;
            public string Status = "";
            public PresetUiAction PendingPresetAction;
            public LoadoutDraft PendingPresetDraft;
            public string PendingPresetId;
            public string PendingPresetName;
        }

        private readonly Dictionary<string, AircraftEditorUiState> placementAircraftStates = new Dictionary<string, AircraftEditorUiState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AircraftEditorUiState> manageAircraftStates = new Dictionary<string, AircraftEditorUiState>(StringComparer.OrdinalIgnoreCase);

        public AircraftLiveryMode aircraftLiveryMode = AircraftLiveryMode.Default;
        public AircraftLoadoutMode aircraftLoadoutMode = AircraftLoadoutMode.Default;
        public bool applyCustomizationToGroups = false;
        public int selectedLiveryIndex = 0;
        public int selectedStandardLoadoutIndex = 0;
        public float selectedAircraftSkill = 0.5f;


        private float rotationX = 0f;
        private float rotationY = 0f;

        // Ocean snap settings
        private bool autoOceanSnapForShips = true;
        private bool oceanSnapActive = false;

        // Camera restore state
        private CameraBaseState savedCameraState = null;
        private Unit savedFollowingUnit = null;
        private bool savedFlightControlsEnabled = true;

        // Economy: delegated to RtsEconomyManager
        private RtsEconomyManager economyManager;

        // Deletion settings
        private float deleteRange = 50f;
        private string deleteRangeInputText = "50";
        private static readonly float[] deleteRangeOptions = { 25f, 50f, 100f };

        // Groups & Formations
        private bool enableGroupSpawn = false;
        private int pendingGroupEnabled = -1;
        private bool spawnStationary = false;
        private int selectedGroupPresetIndex = 0;
        private int pendingGroupPresetIndex = -1;
        private int cachedGroupFactionIndex = int.MinValue;
        private string[] cachedGroupPresetNames;
        
        private int groupCount = 4;
        private float groupSpacing = 30f;
        private string groupSpacingInputText = "30";
        private int selectedFormationIndex = 1; // Default to Column
        private readonly string[] formationNames = { "Line", "Column", "Grid", "Circle", "V Formation" };
        
        // Custom group state
        private string customGroupName = "New Group";
        private readonly System.Collections.Generic.List<UnitDefinition> customGroupUnits = new System.Collections.Generic.List<UnitDefinition>();
        private readonly System.Collections.Generic.List<string> savedCustomGroupNames = new System.Collections.Generic.List<string>();
        private int selectedSavedGroupIndex = 0;
        private UnitDefinition pendingCustomGroupAdd;
        private int pendingCustomGroupRemoveIndex = -1;
        private bool pendingCustomGroupClear;
        private string pendingCustomGroupSave;
        private string pendingCustomGroupLoad;
        private string pendingCustomGroupDelete;

        public static int sceneReloadCount = 0;
        public static string horusManagerInstanceId = System.Guid.NewGuid().ToString("N").Substring(0, 8);
        public static int sceneLoadedSubscriptions = 0;
        public static int sceneUnloadedSubscriptions = 0;
        public static string lastSpawnResult = "None";
        public static string lastDeleteResult = "None";
        public static string lastBlockedAction = "None";
        public static string lastLifecycleEvent = "None";

        private readonly FactionRecents recentUnits = new FactionRecents();
        internal IReadOnlyList<string> RecentUnits => recentUnits.Read(selectedFactionIndex, HorusPrefs.Recents);
        internal bool ShowCatalogPrices => economyManager?.CurrentMode == HorusMode.RtsCommander;

        private void RecordPlacement(UnitDefinition definition)
        {
            string key = UnitCatalog.FindByDefinition(definition)?.Key ?? definition.jsonKey;
            recentUnits.Record(selectedFactionIndex, key);
            HorusPrefs.AddRecent(key);
        }

        public HorusSelection WorldSelection => worldSelection;
        public HorusInputRouter InputRouter => inputRouter;
        public HorusOverlay WorldOverlay => worldOverlay;
        public IEnumerable<Unit> HorusSpawnedUnits => horusSpawnedUnits;
        public bool IsPointerOverHorusUI
        {
            get
            {
                Vector2 mouse = RawScreenToScaledGui(Input.mousePosition);
                return !hideGUI && (ContainsEditorPoint(mouse) || HorusContextMenu.ContainsPoint(mouse));
            }
        }
        public FormationKind CurrentFormation => FormationSolver.FromName(formationNames[Mathf.Clamp(selectedFormationIndex, 0, formationNames.Length - 1)]);
        public Rect WindowRect { get => windowRect; set => windowRect = value; }
        public float SpawnAltitude => spawnAltitude;
        public float SpawnYaw => spawnYaw;
        public UnitDefinition ArmedDefinition => GetSelectedDefinition();
        public bool LastPlacementConsumed => lastPlacementConsumed;
        public bool LastPlacementWasLiveOrdnance => lastPlacementWasLiveOrdnance;

        public PlacementOptions CapturePlacementOptions(UnitDefinition definition = null)
        {
            definition ??= GetSelectedDefinition();
            AircraftEditorUiState aircraftState = definition is AircraftDefinition aircraftDefinition
                ? GetAircraftEditorState(aircraftDefinition, manage: false)
                : null;
            return new PlacementOptions(
                definition,
                selectedFactionIndex,
                spawnAltitude,
                ApplyRotationSnap(spawnYaw),
                gridSnapEnabled,
                gridSize,
                snapToGround,
                alignToSurface,
                spawnStationary,
                CurrentFormation,
                groupSpacing,
                (int)(aircraftState?.LiveryMode ?? aircraftLiveryMode),
                (int)LegacyLoadoutMode(aircraftState?.LoadoutSource ?? LoadoutSourceKind.Default),
                aircraftState?.LiveryIndex ?? selectedLiveryIndex,
                aircraftState?.StandardIndex ?? selectedStandardLoadoutIndex,
                aircraftState?.Skill ?? selectedAircraftSkill,
                aircraftState?.ApplyToGroups ?? applyCustomizationToGroups,
                aircraftState?.LoadoutSource ?? LoadoutSourceKind.Default,
                aircraftState?.Draft);
        }

        private static AircraftLoadoutMode LegacyLoadoutMode(LoadoutSourceKind source)
        {
            if (source == LoadoutSourceKind.StandardPreset) return AircraftLoadoutMode.StandardPreset;
            if (source == LoadoutSourceKind.RandomStandardPreset) return AircraftLoadoutMode.RandomStandardPreset;
            return AircraftLoadoutMode.Default;
        }

        private AircraftEditorUiState GetAircraftEditorState(AircraftDefinition definition, bool manage)
        {
            if (definition == null) return null;
            CatalogEntry catalogEntry = FindCatalogEntry(definition);
            string key = !string.IsNullOrWhiteSpace(catalogEntry?.Key)
                ? catalogEntry.Key
                : !string.IsNullOrWhiteSpace(definition.jsonKey)
                    ? definition.jsonKey
                    : "instance-" + definition.GetInstanceID();
            Dictionary<string, AircraftEditorUiState> states = manage ? manageAircraftStates : placementAircraftStates;
            if (!states.TryGetValue(key, out AircraftEditorUiState state))
            {
                state = new AircraftEditorUiState
                {
                    LiveryMode = manage ? AircraftLiveryMode.Default : AircraftLiveryMode.Random,
                    LoadoutSource = manage ? LoadoutSourceKind.Default : LoadoutSourceKind.RandomStandardPreset,
                    Draft = HorusLoadoutService.CreateDefaultDraft(definition)
                };
                states.Add(key, state);
            }
            if (state.Draft == null ||
                (!string.IsNullOrWhiteSpace(state.Draft.AircraftJsonKey) &&
                 !string.Equals(state.Draft.AircraftJsonKey, definition.jsonKey, StringComparison.OrdinalIgnoreCase)))
                state.Draft = HorusLoadoutService.CreateDefaultDraft(definition);
            return state;
        }

        private void Awake()
        {
            // Singleton guard: if another instance already exists, destroy this duplicate
            if (Instance != null && Instance != this)
            {
                HorusLog.Warning("Core", $"[HORUS LIFECYCLE] Duplicate HorusManager detected (existing={HorusManager.horusManagerInstanceId}). Destroying duplicate.");
                Destroy(this.gameObject);
                return;
            }
            Instance = this;
            windowRect = HorusPrefs.LoadWindow();
            ghostPreviewEnabled = HorusPlugin.EnableGhostPreview.Value;
            autoOceanSnapForShips = HorusPlugin.AutoOceanSnapForShips.Value;
            oceanSnapActive = HorusPlugin.OceanSnapActive.Value;
            deleteRange = HorusPlugin.DeleteRange.Value;
            deleteRangeInputText = deleteRange.ToString("0");
            enableGroupSpawn = HorusPlugin.EnableGroupSpawn.Value;
            spawnStationary = HorusPlugin.SpawnGroundUnitsStationary.Value;
            
            // Initialize economy manager
            economyManager = new RtsEconomyManager();
            worldSelection = new HorusSelection();
            worldOrders = new HorusOrders(this);
            worldOverlay = new HorusOverlay(worldSelection, worldOrders);
            inputRouter = new HorusInputRouter(this, worldSelection, worldOrders, worldOverlay);

            RefreshSavedCustomGroups();
            HorusLog.Info("Core", $"HorusManager created. Instance ID: {horusManagerInstanceId}");
            HorusLog.Info("Core", "[HORUS DEBUG] HorusManager Awake");
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnMissionLoaded;
            sceneLoadedSubscriptions++;
            SceneManager.sceneUnloaded += OnMissionUnloaded;
            sceneUnloadedSubscriptions++;
            if (horusActive) CaptureGameCursorState();
        }

        private void OnDisable()
        {
            if (horusActive) ToggleHorusMode();
            textInput.RequestRelease();
            inputRouter?.CancelPointerCapture();
            RestoreGameCursorState();
            SceneManager.sceneLoaded -= OnMissionLoaded;
            sceneLoadedSubscriptions--;
            SceneManager.sceneUnloaded -= OnMissionUnloaded;
            sceneUnloadedSubscriptions--;
        }

        private void OnMissionUnloaded(Scene scene)
        {
            lastLifecycleEvent = "Scene unloaded";
            HorusLog.Info("Core", "[HORUS LIFECYCLE] Scene unloaded");
            ResetRuntimeState();
        }

        private void OnMissionLoaded(Scene scene, LoadSceneMode mode)
        {
            sceneReloadCount++;
            lastLifecycleEvent = "Scene loaded";
            HorusLog.Info("Core", "[HORUS LIFECYCLE] Scene loaded");
            HorusLog.Info("Core", "[HORUS LIFECYCLE] Waiting for game services");
            // The actual readiness checks are naturally handled by the game logic / our updates,
            // but we can initialize mission state here.
            InitializeMissionState();
        }

        private void ResetRuntimeState()
        {
            ReleaseVehicle(false, "Scene unloaded");
            textInput.RequestRelease();
            lastLifecycleEvent = "Runtime state reset";
            HorusLog.Info("Core", "[HORUS LIFECYCLE] Runtime state reset");
            
            // Clear any old spawned units tracking
            horusSpawnedUnits.Clear();
            worldSelection?.Clear();
            inputRouter?.Reset();
            worldOrders?.Reset();
            HorusUndo.Clear();
            HorusContextMenu.Close();
            UnitBrowser.Reset();
            recentUnits.Clear();
            armedDefinitionOverride = null;
            pendingArmDefinition = null;
            armedFactoryPresetName = null;
            acknowledgedLookupDefinitions.Clear();
            HorusSpawnService.ResetAuthorizations();
            pendingUiActions.Clear();
            placementAircraftStates.Clear();
            manageAircraftStates.Clear();
            UnitCatalog.Invalidate();
            cachedFactionCount = -1;
            cachedGroupFactionIndex = int.MinValue;
            
            // Destroy ghost preview if it exists
            ghost.Clear();
            
            // Turn off active Horus mode if on
            if (horusActive)
            {
                ToggleHorusMode();
            }
            
            // Additive scenes can unload within a running mission. Its budgets,
            // live anchors and timers still belong to that mission.
            if (!MissionManager.IsRunning) economyManager?.ResetRuntimeState();
            selectedFactory = null;
            pendingFactorySelection = null;
            pendingFactoryDelete = null;
            pendingFactorySelectionSet = false;
            confirmBudgetReset = confirmRtsSwitch = false;
            factoryPage = null;
        }

        private void InitializeMissionState()
        {
            // Log readiness of each service individually — these may be null during loading screens
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] Spawner.i: {(Spawner.i != null ? "READY" : "NOT READY")}");
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] Encyclopedia.i: {(Encyclopedia.i != null ? "READY" : "NOT READY")}");
            var factions = FactionRegistry.factions;
            bool factionsReady = factions != null && factions.Count > 0 &&
                factions.TrueForAll(f => f != null && !string.IsNullOrWhiteSpace(f.factionName));
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] FactionRegistry: {(factionsReady ? $"READY ({factions.Count} factions)" : "NOT READY")}");
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] GameManager.gameState: {GameManager.gameState}");
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] RtsEconomyManager: {(economyManager != null ? "READY" : "NOT READY")}");
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] RtsFactoryManager: {(RtsFactoryManager.Instance != null ? "READY" : "NOT READY")}");

            bool allReady = MissionManager.IsRunning && Spawner.i != null && Encyclopedia.i != null && factionsReady;
            lastLifecycleEvent = allReady ? "Mission services ready" : "Mission loaded (some services pending)";
            HorusLog.Info("Core", $"[HORUS LIFECYCLE] {lastLifecycleEvent}");
        }

        private void Start()
        {
            HorusLog.Info("Core", "[HORUS DEBUG] HorusManager Start");
        }

        private bool ToggleKeyPressed(KeyCode key)
        {
            // Keep F9/F10 available while suppressing custom bindings such as letters.
            return (!IsEditingText || key == KeyCode.F9 || key == KeyCode.F10) && Input.GetKeyDown(key);
        }

        private void Update()
        {
            HorusPerformanceTracker.BeginFrameTrace();

            if (nativePilotHandoff && horusActive)
            {
                ToggleHorusMode();
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }
            MonitorPausedFlight();
            ApplyPendingArmDefinition();
            ApplyPendingUiActions();

            // Periodic 3s cleanup & metric collection (avoids per-frame heavy scans)
            if (Time.timeSinceLevelLoad - lastPerformanceCleanupTime > 3.0f)
            {
                float t0 = Time.realtimeSinceStartup;
                horusSpawnedUnits.RemoveWhere(u => u == null);
                HorusPerformanceTracker.LastCleanupDurationMs = (Time.realtimeSinceStartup - t0) * 1000f;
                HorusPerformanceTracker.ActiveSpawnedUnitsCount = horusSpawnedUnits.Count;
                if (RtsFactoryManager.Instance != null)
                    HorusPerformanceTracker.ActiveFactoriesCount = RtsFactoryManager.Instance.activeFactories.Count;
                lastPerformanceCleanupTime = Time.timeSinceLevelLoad;
            }

            // Tick economy manager (income, cleanup) even if Horus overlay is not active
            economyManager?.Tick();
            if (HorusPermissions.InMission()) worldOrders?.Tick();

            if (!Application.isFocused)
            {
                ReleaseVehicle(reason: "Application lost focus");
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }

            if (AtHelm && ToggleKeyPressed(HorusPlugin.HotkeyToggleMode.Value))
            {
                ReleaseVehicle(reason: "Director key");
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }
            if (ToggleKeyPressed(HorusPlugin.HotkeyToggleMode.Value))
            {
                HorusLog.Verbose("Input", "Toggle Horus Mode key pressed.");
                ToggleHorusMode();
            }

            if (!horusActive)
            {
                if (cursorStateCaptured) RestoreGameCursorState();
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }

            // If the mission ended while active, tear down the preview safely.
            if (!HorusPermissions.InMission())
            {
                ghost.Clear();
                horusSpawnedUnits.Clear();
                ToggleHorusMode();
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }

            if (ToggleKeyPressed(HorusPlugin.HotkeyToggleUI.Value))
            {
                // Never return from the cockpit and hide the panel in the same frame.
                if (AtHelm)
                {
                    ReleaseVehicle(reason: "Interface key");
                    HorusPerformanceTracker.EndFrameTrace();
                    return;
                }
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                {
                    textInput.RequestRelease();
                    horusActive = true;
                    hideGUI = false;
                    StopFollowing();
                    windowRect = HorusPrefs.ResetWindow();
                    mainScroll = Vector2.zero;
                    if (HorusPlugin.UIScale != null) HorusPlugin.UIScale.Value = 1.0f;
                    inputRouter.Reset();
                    armedDefinitionOverride = null;
                    pendingArmDefinition = null;
                    armedFactoryPresetName = null;
                    pendingUiActions.Clear();
                    HorusToasts.Clear();
                    ExitMapSpawnMode();
                    HorusWindowRoot.ResetActiveTab();
                    SetHorusCursorLock(false);
                    HorusLog.Warning("Input", "Emergency UI reset performed.");
                }
                else
                {
                    ToggleUiVisibility();
                    HorusLog.Info("Core", $"UI Toggled. hideGUI = {hideGUI}");
                }
            }

            bool mapOpen = DynamicMap.mapMaximized;

            if (AtHelm)
            {
                try { UpdateVehicleControl(mapOpen); }
                catch (Exception ex)
                {
                    HorusLog.Error("Control", "Ending vehicle control: " + ex);
                    ReleaseVehicle(reason: "Control update failed");
                }
                HorusPerformanceTracker.EndFrameTrace();
                return;
            }

            // Read placement scroll shortcuts FIRST, before anything could consume the delta.
            HandleScrollShortcuts(mapOpen);

            if (mapSpawnMode && !DynamicMap.mapMaximized)
            {
                mapSpawnMode = false;
                mapOpenedByHorus = false;
            }
            bool clickedOutsideEditor = IsEditingText &&
                (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) &&
                !IsPointerOverHorusUI;
            inputRouter.Update(hideGUI);
            // A world click may never reach the window's IMGUI callback. Let the router
            // see the click with keyboard shortcuts still suppressed for this frame.
            if (clickedOutsideEditor) textInput.RequestRelease();
            // CameraFreeState.UpdateState is intentionally patched out while Horus is
            // active, so Horus must repair cursor drift itself.
            SetHorusCursorLock(inputRouter != null && inputRouter.Looking);
            HorusPerformanceTracker.EndFrameTrace();
        }

        /// <summary>
        /// IMGUI callbacks can run after Unity has already calculated the current
        /// GUILayout tree. Mutations that alter selection, queues, factories, or
        /// mode state are therefore committed from Update before the next Layout.
        /// </summary>
        private void QueueUiAction(Action action)
        {
            if (action != null) pendingUiActions.Enqueue(action);
        }

        private void ApplyPendingUiActions()
        {
            int pendingCount = pendingUiActions.Count;
            for (int i = 0; i < pendingCount; i++)
            {
                Action action = pendingUiActions.Dequeue();
                try
                {
                    action?.Invoke();
                }
                catch (Exception ex)
                {
                    HorusLog.Error("UI", "Deferred UI action failed: " + ex.Message);
                    HorusToasts.Show("Horus action failed; check the log.");
                }
            }
        }

        private void CaptureGameCursorState()
        {
            if (cursorStateCaptured) return;
            savedCursorLockState = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            cursorStateCaptured = true;
            SetHorusCursorLock(false);
        }

        private void RestoreGameCursorState()
        {
            cursorLockedByHorus = false;
            if (!cursorStateCaptured) return;
            Cursor.lockState = savedCursorLockState;
            Cursor.visible = savedCursorVisible;
            cursorStateCaptured = false;
        }

        internal Vector2 RawScreenToScaledGui(Vector2 rawScreen)
        {
            float scale = HorusTheme.UiScale;
            return new Vector2(rawScreen.x / scale, (Screen.height - rawScreen.y) / scale);
        }

        private void ToggleHorusMode()
        {
            // Entering Horus requires a mission. Exiting must always be allowed,
            // especially during scene unload after GameState has already become Menu.
            if (!horusActive &&
                GameManager.gameState != GameState.SinglePlayer &&
                GameManager.gameState != GameState.Multiplayer)
            {
                HorusLog.Warning("Core", $"Cannot activate Horus Mode. Current GameState: {GameManager.gameState}");
                return;
            }

            if (!horusActive && CameraStateManager.i == null) return;
            bool returningToPilot = horusActive && flightGuard != null;
            if (horusActive)
            {
                StopFlightGuard();
                ReleaseVehicle(reason: "Director closed");
            }
            else
            {
                try
                {
                    if (!PrepareFlightGuard()) return;
                }
                catch (Exception ex)
                {
                    StopFlightGuard();
                    HorusLog.Error("Flight", ex.ToString());
                    RejectFlight("Horus: could not engage autopilot. Keep flying.");
                    return;
                }
            }
            StopFollowing();
            horusActive = !horusActive;
            HorusLog.Info("Core", $"[HORUS DEBUG] Horus mode toggled: {horusActive}");
            ExitMapSpawnMode(returningToPilot);
            flight.Reset();
            if (horusActive)
            {
                hideGUI = false;
                HorusWindowRoot.ResetActiveTab();
                CaptureGameCursorState();
            }
            if (!horusActive)
            {
                textInput.RequestRelease();
                ghost.Clear();
                armedFactoryPresetName = null;
                armedDefinitionOverride = null;
                pendingArmDefinition = null;
                pendingUiActions.Clear();
                if (nativePilotHandoff)
                {
                    // Keep native controls, cursor and view exactly as assigned.
                    cursorStateCaptured = cursorLockedByHorus = false;
                    inputRouter.Reset();
                    savedCameraState = null;
                    savedFollowingUnit = null;
                    nativePilotHandoff = false;
                    return;
                }
                inputRouter.Reset();
                SetHorusCursorLock(false);
                
                // Restore flight controls
                if (!NativePauseActive())
                    GameManager.flightControlsEnabled = savedFlightControlsEnabled;

                // Camera / control restore when exiting Horus Mode
                if (CameraStateManager.i != null)
                {
                    bool hasValidUnit = false;
                    try
                    {
                        hasValidUnit = savedFollowingUnit != null && savedFollowingUnit.gameObject != null && !savedFollowingUnit.disabled;
                    }
                    catch { }

                    if (hasValidUnit)
                    {
                        CameraStateManager.i.SetFollowingUnit(savedFollowingUnit);
                        if (savedCameraState != null && savedCameraState != CameraStateManager.i.freeState)
                        {
                            CameraStateManager.i.SwitchState(savedCameraState);
                        }
                    }
                    else
                    {
                        if (savedFollowingUnit != null)
                        {
                            if (SceneSingleton<GameplayUI>.i != null)
                            {
                                SceneSingleton<GameplayUI>.i.GameMessage("Horus Mod: Previous unit was destroyed, camera remains free.");
                            }
                            HorusLog.Warning("Core", "Horus camera restore: Saved unit was destroyed while in Horus Mode.");
                        }
                        
                        CameraStateManager.i.SetFollowingUnit(null);
                        CameraStateManager.i.SwitchState(CameraStateManager.i.freeState);
                    }
                }
                savedCameraState = null;
                savedFollowingUnit = null;
                RestoreGameCursorState();
            }
            
            if (horusActive && CameraStateManager.i != null)
            {
                inputRouter.SetTool(HorusTool.Select);
                // Save previous controlled unit/camera state before entering Horus Mode
                savedCameraState = CameraStateManager.i.currentState;
                savedFollowingUnit = CameraStateManager.i.followingUnit;

                // Temporarily disable flight controls to prevent input fighting with the aircraft
                savedFlightControlsEnabled = GameManager.flightControlsEnabled;
                GameManager.flightControlsEnabled = false;

                CameraStateManager.i.SwitchState(CameraStateManager.i.freeState);
                CameraStateManager.i.SetFollowingUnit(null);
                rotationX = CameraStateManager.i.transform.eulerAngles.y;
                rotationY = Mathf.DeltaAngle(0f, CameraStateManager.i.transform.eulerAngles.x);
            }
            
            HorusLog.Info("Core", $"Horus Mode toggled: {horusActive}");

        }

        /// <summary>
        /// Enables map spawn mode and opens the in-game map so the user can click to place units.
        /// </summary>
        private void EnterMapSpawnMode()
        {
            mapSpawnMode = true;
            inputRouter.SetTool(HorusTool.MapPlace);
            HorusLog.Info("Core", "Map Spawn Mode: ON");

            try
            {
                var map = SceneSingleton<DynamicMap>.i;
                if (map != null && !DynamicMap.mapMaximized)
                {
                    map.Maximize();
                    mapOpenedByHorus = true;
                }
            }
            catch (Exception ex)
            {
                HorusLog.Warning("Core", $"Could not auto-open map: {ex.Message}");
            }
        }

        /// <summary>
        /// Close the map if Horus opened it or if it obscures handback to the pilot.
        /// </summary>
        private void ExitMapSpawnMode(bool returningToPilot = false)
        {
            if (mapSpawnMode)
            {
                HorusLog.Info("Core", "Map Spawn Mode: OFF");
            }

            try
            {
                if ((returningToPilot || mapOpenedByHorus) && DynamicMap.mapMaximized)
                {
                    var map = SceneSingleton<DynamicMap>.i;
                    if (map != null)
                    {
                        map.Minimize();
                    }
                }
            }
            catch (Exception ex)
            {
                HorusLog.Warning("Core", $"Could not auto-close map: {ex.Message}");
            }

            mapSpawnMode = false;
            mapOpenedByHorus = false;
            if (inputRouter != null && inputRouter.Tool == HorusTool.MapPlace)
                inputRouter.SetTool(armedDefinitionOverride != null ? HorusTool.Place : HorusTool.Select);
        }

        private bool movingDirectorWindow;

        private void OnGUI()
        {
            if (!horusActive || hideGUI) return;
            HorusTheme.EnsureBuilt();

            if (movingDirectorWindow && !Input.GetMouseButton(0) && Event.current.rawType == EventType.Layout)
            {
                HorusPrefs.SaveWindow(windowRect);
                movingDirectorWindow = false;
            }
            if (HorusPrefs.Docked && !movingDirectorWindow && !HorusWindowRoot.IsAdjusting && GUIUtility.hotControl == 0)
                windowRect = HorusPrefs.DefaultWindowRect;
            ClampWindowRect();

            float scale = HorusTheme.UiScale;
            if (scale <= 0f) scale = 1.0f;
            
            Matrix4x4 originalMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            if (!AtHelm)
            {
                worldOverlay?.Draw(inputRouter != null && inputRouter.MarqueeActive, inputRouter != null ? inputRouter.MarqueeRawScreen : default);
                ghost.DrawPlacementHint();
                if (mapSpawnMode && DynamicMap.mapMaximized) DrawMapSpawnOverlay();
            }
            Vector2 mouseScreenPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            if (Mathf.Abs(scale - 1.0f) > 0.01f)
            {
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
                mouseScreenPos /= scale;
            }

            isMouseOverGUI = ContainsEditorPoint(mouseScreenPos) || HorusContextMenu.ContainsPoint(mouseScreenPos);

            try
            {
                if (AtHelm)
                {
                    if (control.Seat == null) DrawControlStrip();
                    else if (Time.unscaledTime < control.HintUntil && !DynamicMap.mapMaximized &&
                             !GameplayUI.UIHidden && !NativePauseActive())
                    {
                        // Leave the native weapon strip clear, including on small displays.
                        GUI.Label(new Rect(16, Screen.height / scale - 50, 230, 30),
                            $"Cockpit    /    {HorusPlugin.HotkeyToggleMode.Value} return to AI", HorusTheme.Pill);
                    }
                }
                else
                {
                    if (HorusWindowRoot.Collapsed)
                    {
                        if (GUI.Button(ReopenRect, "HORUS  >", HorusTheme.ButtonPrimary)) RequestPanelToggle();
                    }
                    else
                    {
                        Rect nextWindowRect = GUI.Window(999, windowRect, DrawHorusWindow, GUIContent.none, HorusTheme.Window);
                        HorusWindowRoot.ApplyRequestedSize(ref nextWindowRect);
                        if (nextWindowRect.position != windowRect.position && Event.current.rawType == EventType.MouseDrag)
                            movingDirectorWindow = true;
                        windowRect = nextWindowRect;
                        if (movingDirectorWindow && Event.current.rawType == EventType.MouseUp)
                        {
                            HorusPrefs.SaveWindow(windowRect);
                            movingDirectorWindow = false;
                        }
                    }
                    DrawDirectorInstruments();
                    DrawContextStrip();
                    HorusContextMenu.Draw();
                }
            }
            catch (Exception ex)
            {
                HorusLog.Error("Core", $"[Horus UI] Error drawing window: {ex.Message}");
            }
            finally
            {
                HorusTheme.EndSkinScope();
                GUI.matrix = originalMatrix;
            }
        }

        private void ClampWindowRect()
        {
            float scale = HorusTheme.UiScale;
            if (scale <= 0f) scale = 1.0f;
            
            float screenW = Screen.width / scale;
            float screenH = Screen.height / scale;

            if (float.IsNaN(windowRect.x) || float.IsInfinity(windowRect.x)) windowRect.x = 20;
            if (float.IsNaN(windowRect.y) || float.IsInfinity(windowRect.y)) windowRect.y = 20;
            if (float.IsNaN(windowRect.width) || float.IsInfinity(windowRect.width)) windowRect.width = HorusPrefs.DefaultWindowRect.width;
            if (float.IsNaN(windowRect.height) || float.IsInfinity(windowRect.height)) windowRect.height = HorusPrefs.DefaultWindowRect.height;

            windowRect.width = Mathf.Clamp(windowRect.width, 360f, Mathf.Max(360f, screenW));
            windowRect.height = Mathf.Clamp(windowRect.height, 320f, Mathf.Max(320f, screenH));
            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, screenW - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, screenH - windowRect.height));
        }

        /// <summary>
        /// Draws an on-screen hint banner and a crosshair while placing units from the map.
        /// </summary>
        private void DrawMapSpawnOverlay()
        {
            Color prevColor = GUI.color;

            // Top hint banner (GUI.Box centers its text by default)
            Rect banner = new Rect(Screen.width * 0.5f - 230f, 12f, 460f, 28f);
            GUI.Box(banner, "MAP SPAWN — left-click the map to place the selected unit");

            // Crosshair at the cursor (only over the map, not the Horus window)
            if (!isMouseOverGUI)
            {
                float mx = Input.mousePosition.x;
                float my = Screen.height - Input.mousePosition.y;
                GUI.color = new Color(1f, 0.85f, 0.2f, 0.9f);
                GUI.DrawTexture(new Rect(mx - 10f, my - 1f, 20f, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(mx - 1f, my - 10f, 2f, 20f), Texture2D.whiteTexture);
            }

            GUI.color = prevColor;
        }




        private static string FactoryState(RtsFactoryManager manager, RtsFactory f, bool sandbox, string blocked)
        {
            if (blocked != null) return blocked;
            if (f.isVirtual && !string.IsNullOrEmpty(f.visualBuilding) && !RtsFactoryManager.HasLiveAnchor(f))
                return "Waiting for the site building. Check its anchor.";
            if (f.factoryType == RtsFactoryType.Economy)
                return sandbox ? "Income only in RTS. Choose Build and a production preset for units."
                    : !manager.Config.settings.factoryIncomeEnabled || !f.generateIncome ? "Income disabled."
                    : $"Income only  ·  +{f.incomePerMinute:F0}/min";
            var order = f.Reinforcements;
            if (sandbox && !order.Running)
                return order.Paused ? "Paused. Resume the order to continue."
                    : order.Complete ? "Batch complete. Start a new order to produce again."
                    : "Idle. Start an order to produce units.";
            int limit = sandbox ? order.ActiveLimit(f.maxActiveProducedUnits) : f.maxActiveProducedUnits;
            if (limit > 0 && f.activeProducedUnits?.Count >= limit)
                return $"At capacity ({limit}). Production resumes when a slot opens.";
            if (Spawner.i == null || Encyclopedia.i == null) return "Waiting for mission services.";
            string status = string.IsNullOrEmpty(f.lastStatus) ? "Ready" : f.lastStatus;
            if (sandbox ? order.Elapsed >= order.Interval : f.productionRetryDelay > 0f)
                return $"{status}  ·  Delivery pending, automatic retry.";
            return status;
        }

        private void DrawSelectedFactoryPanel(RtsFactoryManager manager, bool isHost)
        {
            var f = selectedFactory;
            if (f == null || !manager.activeFactories.Contains(f)) return;
            int activeProduced = f.activeProducedUnits?.Count ?? 0;
            bool sandbox = economyManager?.CurrentMode == HorusMode.Sandbox;
            var order = f.Reinforcements;
            int queueIndex = sandbox ? order.QueueIndex : f.currentProductionIndex;
            string rallyText = f.useRallyPoint ? $"Set ({f.rallyX:F0}, {f.rallyZ:F0})" : "Not Set";
            string blocked = ProductionBlock(manager, f);

            GUILayout.Label($"{f.displayName}  ·  {f.factionName}", HorusTheme.Hint);
            GUILayout.Label(FactoryState(manager, f, sandbox, blocked), blocked != null ? HorusTheme.Notice : HorusTheme.Hint);
            if (f.factoryType != RtsFactoryType.Economy)
            {
                int limit = sandbox ? order.ActiveLimit(f.maxActiveProducedUnits) : f.maxActiveProducedUnits;
                string next = f.productionUnitKeys != null && queueIndex >= 0 && queueIndex < f.productionUnitKeys.Count
                    ? f.productionUnitKeys[queueIndex] : "None";
                GUILayout.Label($"Active {activeProduced}/{(limit > 0 ? limit.ToString() : "unlimited")}  ·  Next: {next}", HorusTheme.Hint);
                DrawFactoryOutputRoster(f);
                if (sandbox && isHost) DrawReinforcementControls(manager, f, blocked);
                if (!sandbox)
                {
                    bool paid = f.consumeBudgetForProduction && manager.Config.settings.productionConsumesBudget;
                    GUILayout.Label($"{(paid ? "Paid" : "Free")}  ·  {Mathf.Max(0f, f.productionIntervalSeconds - f.productionTimer):F1}s remaining  ·  {f.productionIntervalSeconds:F0}s cycle", HorusTheme.Hint);
                    if (manager.Config.settings.factoryIncomeEnabled && f.generateIncome)
                        GUILayout.Label($"Income per minute: +{f.incomePerMinute:F0}", HorusTheme.Hint);
                }
            }

            if (isHost)
            {
                GUILayout.BeginHorizontal();
                if (HorusWidgets.Secondary(f.enabled ? "Disable site" : "Enable site"))
                    QueueUiAction(() => manager.SetFactoryEnabled(f, !f.enabled));
                if (f.factoryType != RtsFactoryType.Economy && HorusWidgets.Secondary(f.produceUnits ? "Stop production" : "Enable production"))
                    QueueUiAction(() => manager.SetFactoryProductionEnabled(f, !f.produceUnits));
                GUILayout.EndHorizontal();
            }

            if (!Section("Queue & site controls", ref showFactoryTools)) return;
            GUILayout.Label($"Rally point: {rallyText}", HorusTheme.Hint);
            GUILayout.Label($"Anchor: {manager.GetAnchorStatus(f)}", HorusTheme.Hint);
            if (f.isVirtual)
            {
                GUILayout.Label($"Saved site (X, Z)   {f.globalX:F1}, {f.globalZ:F1}", HorusTheme.Hint);
                bool wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && RtsFactoryManager.HasLiveAnchor(f);
                if (GUILayout.Button("Focus factory building") && f.anchorUnit != null)
                {
                    var def = f.anchorUnit.definition;
                    float distance = def == null ? 100f : Mathf.Max(50f, Mathf.Max(def.length, def.width) * 2.5f);
                    FocusAt(f.anchorUnit.transform.position, distance);
                }
                GUI.enabled = wasEnabled;
            }
            GUILayout.Label("Production queue");
            if (f.productionUnitKeys == null || f.productionUnitKeys.Count == 0)
            {
                GUILayout.Label("  [Empty]");
            }
            else
            {
                if (selectedFactoryQueueIndex >= f.productionUnitKeys.Count) selectedFactoryQueueIndex = 0;
                for (int qi = 0; qi < f.productionUnitKeys.Count; qi++)
                {
                    string current = qi == queueIndex ? "> " : "  ";
                    string selected = qi == selectedFactoryQueueIndex ? "* " : "  ";
                    string queueLabel = $"{selected}{current}{qi + 1}. {f.productionUnitKeys[qi]}";
                    if (HorusWidgets.Secondary(HorusWidgets.Ellipsize(queueLabel, HorusTheme.ButtonSecondary, windowRect.width - 80f)))
                    {
                        selectedFactoryQueueIndex = qi;
                    }
                }
            }

            if (!isHost)
            {
                DrawHostOnlyButton("Enable / Disable Factory");
                DrawHostOnlyButton("Delete Selected Factory");
                DrawHostOnlyButton("Add Selected Unit To Production Queue");
                DrawHostOnlyButton("Pick rally point");
                return;
            }

            if (!sandbox && f.factoryType != RtsFactoryType.Economy &&
                HorusWidgets.Secondary(f.consumeBudgetForProduction ? "Use free production" : "Use paid production"))
                QueueUiAction(() => manager.SetFactoryConsumesBudget(f, !f.consumeBudgetForProduction));
            if (HorusWidgets.Danger("Delete selected factory")) pendingFactoryDelete = f;

            if (GUILayout.Button("Pick rally point"))
            {
                QueueUiAction(() =>
                {
                    if (!HorusPermissions.CanSpawn() || !manager.activeFactories.Contains(f)) return;
                    inputRouter.BeginRallyPoint(point =>
                    {
                        if (!manager.TrySetRallyPoint(f, point))
                        {
                            HorusToasts.Show("Rally point cancelled. Check host permissions and the factory.");
                            return;
                        }
                        HorusToasts.Show($"Rally point set for {f.displayName}");
                    });
                    HorusToasts.Show($"Pick a destination for {f.displayName} in the world or on the map");
                });
            }

            if (GUILayout.Button("Clear Rally Point"))
            {
                if (inputRouter.Tool == HorusTool.Rally) inputRouter.SetTool(HorusTool.Select);
                manager.ClearRallyPoint(f);
            }

            if (order.Running || order.Paused)
            {
                GUILayout.Label("Cancel pending reinforcements in Sandbox before editing this queue.", HorusTheme.Hint);
                return;
            }
            UnitDefinition currentSelected = GetSelectedDefinition();
            if (currentSelected != null)
            {
                string unitName = HorusWidgets.Ellipsize(currentSelected.unitName, HorusTheme.ButtonSecondary, windowRect.width - 180f);
                if (HorusWidgets.Secondary($"Add {unitName} to queue"))
                    QueueUiAction(() => manager.AddUnitToProductionQueue(f, currentSelected));
            }

            if (f.productionUnitKeys != null && f.productionUnitKeys.Count > 0)
            {
                if (HorusWidgets.Secondary("Remove selected item"))
                {
                    int index = selectedFactoryQueueIndex;
                    QueueUiAction(() => manager.RemoveProductionQueueItem(f, index));
                }
                if (HorusWidgets.Danger("Clear queue")) QueueUiAction(() => manager.ClearProductionQueue(f));
            }
        }

        private void DrawFactoryCreationPanel(RtsFactoryManager manager, List<FactoryPreset> presets, bool isHost)
        {
            if (presets == null || presets.Count == 0)
            {
                GUILayout.Label("No presets. Review factory settings under Files.", HorusTheme.Notice);
                return;
            }

            var presetNames = GetFactoryPresetNames(presets);
            string name = presetNames[selectedPresetIndex];
            var preset = presets[selectedPresetIndex];
            bool economyOnly = preset?.type == nameof(RtsFactoryType.Economy);
            bool sandbox = economyManager?.CurrentMode == HorusMode.Sandbox;
            GUILayout.Label(HorusWidgets.Ellipsize(name, HorusTheme.TitleText, windowRect.width - 60f), HorusTheme.TitleText);
            if (economyOnly)
                GUILayout.Label("Income only in RTS. This preset cannot make units.", HorusTheme.Notice);
            else if (preset?.produceUnits != true || !(preset.productionUnitKeys?.Count > 0))
                GUILayout.Label("Check the production switch and queue after placement.", HorusTheme.Notice);
            else
                GUILayout.Label(sandbox ? "After placement, choose Start free reinforcements at the new site."
                    : $"RTS cycle {preset.productionIntervalSeconds:F0}s  ·  Check budget and site limits.", HorusTheme.Hint);

            bool usable = manager.CanUseFactoryFaction(selectedFactionIndex, out string reason);
            if (!manager.Config.settings.enableFactories)
            {
                usable = false;
                reason = "Enable factories in rts_factories.json and reload under Files.";
            }
            else if (usable && manager.activeFactories.Count(f => f != null && f.factionId == selectedFactionIndex)
                >= manager.Config.settings.maxFactoriesPerFaction)
            {
                usable = false;
                reason = "This faction has reached its site limit.";
            }
            if (!usable) GUILayout.Label(reason, HorusTheme.Notice);

            bool previous = GUI.enabled;
            bool armed = !string.IsNullOrEmpty(armedFactoryPresetName);
            GUI.enabled = previous && isHost && (usable || armed);
            if (armed)
            {
                GUILayout.Label("Click in the world or on the map to place. Hold Shift to repeat.", HorusTheme.Hint);
                if (HorusWidgets.Secondary("Cancel placement")) QueueUiAction(CancelPlacement);
            }
            else if (HorusWidgets.Primary("Place factory on world or map", GUILayout.Height(34f)))
                QueueUiAction(() =>
                {
                    if (HorusPermissions.CanSpawn() && MissionManager.IsRunning) ArmFactoryPlacement(name);
                });
            GUI.enabled = previous;

            int requested = GUILayout.SelectionGrid(selectedPresetIndex, presetNames, windowRect.width < 480f ? 1 : 2);
            if (requested != selectedPresetIndex)
                QueueUiAction(() =>
                {
                    if (!string.IsNullOrEmpty(armedFactoryPresetName)) CancelPlacement();
                    if (cachedFactoryPresetSource == presets && requested < presets.Count) selectedPresetIndex = requested;
                });

            if (!isHost) return;
            GUI.enabled = previous && usable;
            if (HorusWidgets.Secondary("Build at last aimed position") && CanRunFactoryCreateAction())
            {
                var pick = inputRouter != null ? inputRouter.Pick : default;
                if (!pick.Valid) HorusToasts.Show("Aim at a valid location in the world first.");
                else
                {
                    int faction = selectedFactionIndex;
                    float yaw = NormalizeAngle(spawnYaw);
                    QueueUiAction(() =>
                    {
                        if (!HorusPermissions.CanSpawn() || !MissionManager.IsRunning) return;
                        var position = GetFactoryPlacementPosition(pick.Point, name);
                        var created = manager.CreateFactoryAtPlacement(position, yaw, name, faction);
                        if (created == null) return;
                        if (!string.IsNullOrEmpty(armedFactoryPresetName)) CancelPlacement();
                        FactoryPlaced(created);
                    });
                }
            }
            GUI.enabled = previous;
            if (HorusWidgets.Secondary("Attach to aimed unit") && CanRunFactoryCreateAction())
            {
                Unit aimed = GetAimedUnit();
                if (aimed == null) HorusToasts.Show("Aim at a valid unit first.");
                else QueueUiAction(() =>
                {
                    if (!HorusPermissions.CanSpawn() || !MissionManager.IsRunning || aimed == null) return;
                    var created = manager.CreateFactoryFromUnit(aimed, name);
                    if (created == null) return;
                    if (!string.IsNullOrEmpty(armedFactoryPresetName)) CancelPlacement();
                    FactoryPlaced(created);
                });
            }
        }

        private void DrawFactoryBulkPanel(RtsFactoryManager manager, bool isHost)
        {
            GUILayout.Label("Enable all sites restores availability. Start each Sandbox order separately.", HorusTheme.Hint);
            if (!isHost)
            {
                DrawHostOnlyButton("Save Factories");
                DrawHostOnlyButton("Load Factories");
                DrawHostOnlyButton("Enable all sites");
                DrawHostOnlyButton("Disable all sites");
                DrawHostOnlyButton("Reload Factory Config");
                DrawHostOnlyButton("Reset Factory Presets To Defaults");
                return;
            }

            bool previousEnabled = GUI.enabled;
            bool editsEnabled = previousEnabled && !manager.PresetsReadFailed && !manager.SnapshotReadFailed;
            GUILayout.BeginHorizontal();
            GUI.enabled = editsEnabled;
            if (GUILayout.Button("Save Factories"))
            {
                bool saved = manager.SaveInstances();
                HorusToasts.Show(saved ? "Factory instances saved." : "Save failed. Check the factory files and reload.");
            }
            GUI.enabled = previousEnabled && !manager.PresetsReadFailed;
            if (GUILayout.Button("Load Factories"))
            {
                QueueUiAction(() =>
                {
                    if (!HorusPermissions.CanSpawn()) return;
                    bool loaded = manager.LoadInstances();
                    if (loaded) SelectFactory(null);
                    HorusToasts.Show(loaded ? $"Factory list ready ({manager.activeFactories.Count})." : "Load failed. Check rts_factory_instances.json and retry.");
                });
            }
            GUILayout.EndHorizontal();

            GUI.enabled = editsEnabled;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Enable all sites"))
            {
                manager.StartAllFactories();
            }
            if (GUILayout.Button("Disable all sites"))
            {
                manager.StopAllFactories();
            }
            GUILayout.EndHorizontal();

            GUI.enabled = previousEnabled;
            if (GUILayout.Button("Reload Factory Config"))
                ReloadFactoryConfig(manager);
            GUI.enabled = editsEnabled;
            if (HorusWidgets.Danger("Reset presets to defaults"))
            {
                HorusToasts.Show(manager.ResetPresetsToDefaults()
                    ? "Factory presets reset to defaults."
                    : "Preset reset failed. Check rts_factories.json and reload.");
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawHostOnlyButton(string label)
        {
            bool previous = GUI.enabled;
            GUI.enabled = false;
            GUILayout.Button(label + " (Host only)");
            GUI.enabled = previous;
        }

        private bool CanRunFactoryCreateAction()
        {
            if (Time.unscaledTime - lastFactoryCreateActionTime < 0.25f)
            {
                return false;
            }
            lastFactoryCreateActionTime = Time.unscaledTime;
            return true;
        }

        private static int IndexOf(float[] arr, float value)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (Mathf.Approximately(arr[i], value)) return i;
            }
            return -1;
        }

        // --- Selection helper ---
        private UnitDefinition GetSelectedDefinition()
        {
            return armedDefinitionOverride;
        }

        public void DeselectSelectedUnit()
        {
            pendingArmDefinition = null;
            armedDefinitionOverride = null;
            ghost?.Clear();
            lastSpawnResult = "Unit deselected.";
            HorusLog.Verbose("Selection", "Unit deselected by user.");
        }

        public void ArmDefinition(UnitDefinition definition)
        {
            if (definition == null) return;
            pendingArmDefinition = definition;
        }

        private void ApplyPendingArmDefinition()
        {
            UnitDefinition definition = pendingArmDefinition;
            if (definition == null) return;
            pendingArmDefinition = null;
            if (UnitCatalog.IsUnavailable(definition, out string reason))
            {
                CancelPlacement();
                HorusToasts.Show(reason);
                return;
            }
            armedDefinitionOverride = definition;
            showAircraftCustomizationTools = definition is AircraftDefinition;
            selectedCategoryIndex = GetUnitCategoryIndex(definition);
            SetSpawnAltitude(spawnAltitude, definition);
            armedFactoryPresetName = null;
            ghost.Clear();
            inputRouter.SetTool(HorusTool.Place);
        }

        private bool factionPicker, switchPicker;
        internal void DrawFactionSelector()
        {
            var factions = FactionRegistry.factions;
            if (factions == null || factions.Count == 0)
            {
                GUILayout.Label("No playable factions loaded.", HorusTheme.LabelMuted);
                return;
            }

            if (Event.current.type == EventType.Layout && pendingFactionIndex >= 0)
            {
                int previous = selectedFactionIndex;
                selectedFactionIndex = Mathf.Clamp(pendingFactionIndex, 0, factions.Count);
                pendingFactionIndex = -1;
                if (previous != selectedFactionIndex)
                {
                    selectedGroupPresetIndex = 0;
                    cachedGroupFactionIndex = int.MinValue;
                    ghost.Clear();
                }
            }
            if (selectedFactionIndex < 0 || selectedFactionIndex > factions.Count) selectedFactionIndex = 0;
            if (cachedFactionLabels == null || cachedFactionCount != factions.Count)
            {
                cachedFactionCount = factions.Count;
                cachedFactionLabels = new string[factions.Count + 1];
                for (int i = 0; i < factions.Count; i++)
                    cachedFactionLabels[i] = factions[i] != null ? factions[i].factionName : "Unknown";
                cachedFactionLabels[factions.Count] = "Neutral";
            }
            if (Event.current.type == EventType.Layout && switchPicker)
            {
                factionPicker = !factionPicker;
                switchPicker = false;
            }
            var metric = HorusWindowRoot.Layout;
            Rect row = GUILayoutUtility.GetRect(1f, metric.Faction, GUILayout.ExpandWidth(true));
            if (GUI.Button(row, GUIContent.none, HorusTheme.Frame)) switchPicker = true;
            DirectorArt.Draw(Mark.Flag,new Rect(row.x+13,row.center.y-10,20,20),HorusTheme.Accent);
            GUI.Label(new Rect(row.x+49,row.y,Mathf.Max(1,row.width-81),row.height),
                HorusWidgets.Ellipsize(cachedFactionLabels[selectedFactionIndex], HorusTheme.Name,row.width-81),HorusTheme.Name);
            DirectorArt.Draw(Mark.Down,new Rect(row.xMax-22,row.center.y-7,14,14),HorusTheme.TextHi);
            if (factionPicker)
            {
                int choice = GUILayout.SelectionGrid(-1,cachedFactionLabels, Math.Min(3,cachedFactionLabels.Length),HorusTheme.ButtonSecondary);
                if (choice >= 0) { pendingFactionIndex = choice; switchPicker = true; }
            }
            GUILayout.Space(metric.Gap);
        }

        private void ArmFactoryPlacement(string presetName)
        {
            pendingArmDefinition = null;
            armedDefinitionOverride = null;
            armedFactoryPresetName = presetName;
            economyManager?.DisarmDeployment();
            ghost.Clear();
            inputRouter?.SetTool(HorusTool.Place);
        }

        public void CancelPlacement()
        {
            if (mapSpawnMode) ExitMapSpawnMode();
            pendingArmDefinition = null;
            armedDefinitionOverride = null;
            armedFactoryPresetName = null;
            ghost.Clear();
            inputRouter.SetTool(HorusTool.Select);
        }

        public void CancelMapPlacement()
        {
            ExitMapSpawnMode();
            pendingArmDefinition = null;
            armedDefinitionOverride = null;
            armedFactoryPresetName = null;
            ghost.Clear();
            inputRouter.SetTool(HorusTool.Select);
        }

        public void HideGhost()
        {
            if (ghost.IsBuilt) ghost.SetVisible(false);
        }

        public void ResetPlacementYaw()
        {
            spawnYaw = 0f;
            yawInputText = "0";
        }

        public void CycleFormation(int direction)
        {
            selectedFormationIndex = (selectedFormationIndex + direction) % formationNames.Length;
            if (selectedFormationIndex < 0) selectedFormationIndex += formationNames.Length;
            ghost.Clear();
        }

        internal Vector2 GetAltitudeRange(UnitDefinition definition = null)
        {
            definition ??= GetSelectedDefinition();
            if (definition == null) return new Vector2(0f, 15000f);
            float minimum = definition.minEditorHeight;
            float maximum = Mathf.Max(minimum, definition.maxEditorHeight);
            return new Vector2(minimum, maximum);
        }

        internal void SetSpawnAltitude(float value, UnitDefinition definition = null)
        {
            Vector2 range = GetAltitudeRange(definition);
            spawnAltitude = Mathf.Clamp(value, range.x, range.y);
            altitudeInputText = spawnAltitude.ToString("0");
            ghost.Clear();
        }

        public Unit PlaceAtWorld(Vector3 rawPosition)
        {
            lastSpawnedUnit = null;
            lastPlacementConsumed = false;
            lastPlacementWasLiveOrdnance = false;
            if (!HorusPermissions.CanSpawn()) return null;
            if (!string.IsNullOrEmpty(armedFactoryPresetName))
            {
                Vector3 position = GetFactoryPlacementPosition(rawPosition, armedFactoryPresetName);
                float yaw = NormalizeAngle(GetPlacementRotation().eulerAngles.y);
                RtsFactory created = RtsFactoryManager.Instance?.CreateFactoryAtPlacement(position, yaw, armedFactoryPresetName, selectedFactionIndex);
                if (created != null)
                {
                    lastPlacementConsumed = true;
                    // The input router cancels placement on a normal click. Shift
                    // keeps this preset armed in both world and map views.
                    FactoryPlaced(created);
                    ghost.Clear();
                }
                return null;
            }

            if (enableGroupSpawn)
            {
                SpawnGroup(rawPosition);
                return null;
            }

            if (!TryResolveSingle(rawPosition, GetSelectedDefinition(), out Vector3 resolved,
                out string placementHint, out bool unknownDepth, diagnostics: true))
            {
                RejectPlacement(placementHint);
                return null;
            }
            if (unknownDepth) HorusToasts.Show("Ship depth unknown. Verify hull clearance.");
            SpawnSelectedUnit(resolved);
            lastPlacementConsumed = lastSpawnedUnit != null;
            lastPlacementWasLiveOrdnance = lastSpawnedUnit != null &&
                FindCatalogEntry(lastSpawnedUnit.definition)?.IsLiveOrdnance == true;
            return lastSpawnedUnit;
        }

        private Vector3 GetFactoryPlacementPosition(Vector3 rawPosition, string presetName)
        {
            UnitDefinition visualDefinition = null;
            RtsFactoryManager factoryManager = RtsFactoryManager.Instance;
            FactoryPreset preset = factoryManager?.Config?.factoryPresets?
                .FirstOrDefault(p => string.Equals(p?.presetName, presetName, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(preset?.visualBuilding))
                visualDefinition = factoryManager.ResolveVisualBuildingDefinition(preset.visualBuilding, out _, false);
            if (visualDefinition != null)
                return GetBasePlacementPosition(rawPosition, visualDefinition, GetUnitCategoryIndex(visualDefinition));

            Vector3 position = ApplyGridSnap(rawPosition);
            if (TrySampleGroundHeight(position, out float groundY)) position.y = groundY;
            return position;
        }

        public Unit PlaceAtMap(GlobalPosition mapPosition)
        {
            Vector3 local = new GlobalPosition(mapPosition.x, 0f, mapPosition.z).ToLocalPosition();
            return PlaceAtWorld(local);
        }

        private void FocusAt(Vector3 target, float distance)
        {
            StopFollowing();
            var camera = CameraStateManager.i;
            if (camera == null) return;

            // FocusPosition backs away along its rotation. A null rotation reuses
            // the old view, so looking up puts the camera below a ground target.
            Vector3 previous = camera.transform.eulerAngles;
            float yaw = previous.y;
            float seaY = new GlobalPosition(0f, 0f, 0f).ToLocalPosition().y;
            if (TrySampleGroundHeight(target, out float surfaceY))
                target.y = Mathf.Max(target.y, surfaceY);
            target.y = Mathf.Max(target.y, seaY) + 1.5f;

            bool Visible(float candidate)
            {
                Vector3 forward = Quaternion.Euler(candidate, yaw, 0f) * Vector3.forward;
                Vector3 eye = target - forward * distance;
                float floor = TrySampleGroundHeight(eye, out float ground) ? Mathf.Max(ground, seaY) : seaY;
                return FocusViewPolicy.ClearsSurface(eye.y, floor) &&
                       !Physics.Linecast(eye, target, 1 << 6, QueryTriggerInteraction.Ignore);
            }

            if (!FocusViewPolicy.TryPitch(Mathf.DeltaAngle(0f, previous.x), Visible, out float pitch))
            {
                HorusToasts.Show("Focus blocked by terrain. Try a different heading.");
                return;
            }

            camera.FocusPosition(target, Quaternion.Euler(pitch, yaw, 0f), distance);
            // The next right-drag uses Horus' cached angles.
            rotationX = yaw;
            rotationY = pitch;
        }

        public void DuplicateSelection()
        {
            if (!HorusPermissions.CanSpawn() || worldSelection == null || Spawner.i == null) return;
            var duplicates = new List<Unit>();
            foreach (Unit source in worldSelection.Units)
            {
                if (source == null || source.definition == null) continue;
                CatalogEntry sourceEntry = FindCatalogEntry(source.definition);
                if (sourceEntry?.IsLiveOrdnance == true)
                {
                    HorusToasts.Show("Live ordnance cannot be duplicated");
                    continue;
                }
                if (!CanAttemptCatalogSpawn(source.definition, out string duplicateDenial))
                {
                    HorusToasts.Show("Duplicate blocked: " + duplicateDenial);
                    continue;
                }
                Vector3 offset = source.transform.right * Mathf.Max(25f, source.definition.width * 1.5f);
                GlobalPosition duplicatePosition = (source.transform.position + offset).ToGlobalPosition();
                Unit duplicate;
                if (source is Ship)
                {
                    int factionIndex = FactionRegistry.factions != null && source.NetworkHQ?.faction != null
                        ? FactionRegistry.factions.IndexOf(source.NetworkHQ.faction)
                        : -1;
                    if (factionIndex < 0) factionIndex = FactionRegistry.factions?.Count ?? 0;
                    duplicate = SpawnShipSafe(source.definition, duplicatePosition, source.transform.eulerAngles.y,
                        factionIndex, false);
                }
                else
                {
                    var request = new HorusSpawnRequest
                    {
                        Definition = source.definition,
                        Position = duplicatePosition,
                        Rotation = source.transform.rotation,
                        HQ = source.NetworkHQ,
                        UniqueName = (source.definition.jsonKey ?? "unit") + "_copy_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                        Skill = source is GroundVehicle sourceGround ? sourceGround.skill : 1f
                    };
                    if (source is Aircraft sourceAircraftForSpawn)
                    {
                        request.Aircraft = new AircraftSpawnOptions
                        {
                            Loadout = sourceAircraftForSpawn.Networkloadout,
                            FuelRatio = sourceAircraftForSpawn.NetworkfuelLevel,
                            Livery = sourceAircraftForSpawn.NetworkLiveryKey,
                            Skill = sourceAircraftForSpawn.skill,
                            Bravery = sourceAircraftForSpawn.bravery
                        };
                    }
                    if (!TryAuthorizeSpawnRequest(request, false, out string authorizationError))
                    {
                        HorusToasts.Show("Duplicate blocked: " + authorizationError);
                        continue;
                    }
                    duplicate = HorusSpawnService.Spawn(request).Unit;
                }
                if (duplicate == null) continue;
                horusSpawnedUnits.Add(duplicate);
                if (source is Aircraft sourceAircraft && duplicate is Aircraft duplicateAircraft)
                {
                    // Aircraft state was supplied before the native network spawn.
                }
                else if (source is GroundVehicle sourceVehicle && duplicate is GroundVehicle duplicateVehicle)
                {
                    duplicateVehicle.skill = sourceVehicle.skill;
                }
                else if (source is Ship sourceShip && duplicate is Ship duplicateShip)
                {
                    duplicateShip.skill = sourceShip.skill;
                }
                HorusUndo.RecordSpawn(duplicate);
                duplicates.Add(duplicate);
            }
            worldSelection.SelectAll(duplicates);
            if (duplicates.Count > 0) HorusToasts.Show($"Duplicated {duplicates.Count} unit(s)");
        }

        public void DeleteSelection()
        {
            if (worldSelection == null || !worldSelection.HasSelection) return;
            DeleteUnits(worldSelection.Units);
            worldSelection.Clear();
        }

        public void DeleteUnits(IEnumerable<Unit> units)
        {
            if (!HorusPermissions.CanDelete() || units == null) return;
            var copy = new List<Unit>(units);
            int deleted = 0;
            foreach (Unit unit in copy)
            {
                if (unit == null || !IsSafeDeleteTarget(unit.gameObject)) continue;
                HorusUndo.RecordDelete(unit);
                HorusDeleteManager.DeleteUnit(unit, horusSpawnedUnits);
                deleted++;
            }
            lastDeleteResult = deleted > 0 ? $"Deleted {deleted} unit(s)." : "No deletable units.";
        }

        public void ApplyAircraftCustomizationIfApplicable(Aircraft aircraft, FactionHQ hq, PlacementOptions options = null)
        {
            if (aircraft == null || aircraft.definition == null) return;
            options ??= CapturePlacementOptions(aircraft.definition);

            AircraftDefinition acDef = aircraft.definition as AircraftDefinition;
            AircraftParameters acParams = acDef != null ? acDef.aircraftParameters : null;
            if (acParams == null) return;

            try
            {
                // Legacy callers editing a live unit use the same eligible sets.
                // Never apply a spawn fallback over a working live selection.
                var mode = (AircraftLiveryMode)options.AircraftLiveryMode;
                if (mode != AircraftLiveryMode.Default)
                {
                    var skin = AircraftSpawnPlan.SelectLivery(acParams, hq, mode, options.SelectedLiveryIndex);
                    if (skin.Warning == null) HorusUnitEditor.TrySetLivery(aircraft, skin.Index);
                    else HorusToasts.Show("Skin unchanged. No matching livery.");
                }

                var source = options.AircraftLoadoutSource;
                if (source == LoadoutSourceKind.RandomStandardPreset)
                {
                    var roll = HorusLoadoutService.ResolveRandomStandardForSpawn(acDef, hq);
                    if (roll.Success) HorusLoadoutService.ApplyToAircraft(aircraft, roll.ResolvedLoadout);
                    else HorusToasts.Show(roll.Message);
                }
                else if (source != LoadoutSourceKind.Default && options.AircraftLoadoutDraft?.Source == source)
                    HorusUnitEditor.TrySetLoadout(aircraft, options.AircraftLoadoutDraft);

                // Skill is part of the same placement preset and is applied consistently
                // to single aircraft and (when enabled) group aircraft.
                HorusUnitEditor.SetSkill(aircraft, options.Skill);
            }
            catch (Exception ex)
            {
                HorusLog.Error("UnitEditor", $"Error applying customization: {ex.Message}");
            }
        }

        // --- Placement math (applied consistently to the ghost AND the real spawn) ---

        private static float NormalizeAngle(float a)
        {
            a %= 360f;
            if (a < 0f) a += 360f;
            return a;
        }

        private float ApplyRotationSnap(float yaw)
        {
            if (!rotationSnapEnabled || rotationSnapStep <= 0f) return NormalizeAngle(yaw);
            float snapped = Mathf.Round(yaw / rotationSnapStep) * rotationSnapStep;
            return NormalizeAngle(snapped);
        }

        private Vector3 ApplyGridSnap(Vector3 position)
        {
            if (!gridSnapEnabled || gridSize <= 0f) return position;
            position.x = Mathf.Round(position.x / gridSize) * gridSize;
            position.z = Mathf.Round(position.z / gridSize) * gridSize;
            return position;
        }

        private Vector3 ApplyGroundSnap(Vector3 position, UnitDefinition unit, int category)
        {
            bool groundCategory = GetPlacementSurface(unit) == PlacementSurface.Ground;
            if (snapToGround && groundCategory && TrySampleGroundHeight(position, out float groundY))
            {
                position.y = groundY + spawnAltitude;
            }
            return position;
        }

        private Quaternion GetPlacementRotation()
        {
            Quaternion yawRot = Quaternion.Euler(0f, ApplyRotationSnap(spawnYaw), 0f);
            bool groundCategory = GetPlacementSurface(GetSelectedDefinition()) == PlacementSurface.Ground;
            // Experimental: tilt ground units to the surface. Skipped for aircraft/ships and map spawn.
            if (alignToSurface && groundCategory && !mapSpawnMode)
            {
                return Quaternion.FromToRotation(Vector3.up, lastSurfaceNormal) * yawRot;
            }
            return yawRot;
        }

        /// <summary>
        /// Default ghost/placement rotation for Live Ordnance. Targeted ordnance replaces
        /// this with its resolved launch geometry in UpdateGhostAt.
        /// </summary>
        private Quaternion GetGhostPlacementRotation()
        {
            return GetSelectedDefinition() is MissileDefinition
                ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                : GetPlacementRotation();
        }

        private Unit GetSelectedOrdnanceTarget()
        {
            if (worldSelection == null) return null;
            worldSelection.Purge();
            if (worldSelection.Count != 1) return null;
            Unit target = worldSelection.Units[0];
            return target != null && target.gameObject != null && !target.disabled &&
                target.unitState != Unit.UnitState.Destroyed ? target : null;
        }

        private static bool SupportsNativeOrdnanceTracking(MissileDefinition definition)
        {
            return definition != null && definition.unitPrefab != null &&
                definition.unitPrefab.GetComponentInChildren<MissileSeeker>(true) != null;
        }

        private static Vector3 GetUnitVelocity(Unit unit)
        {
            if (unit == null) return Vector3.zero;
            Rigidbody body = unit.GetComponent<Rigidbody>();
            if (body == null) body = unit.GetComponentInChildren<Rigidbody>();
            return body != null ? body.linearVelocity : Vector3.zero;
        }

        private static float GetTargetClearance(Unit target)
        {
            if (target == null) return 20f;
            float top = target.transform.position.y;
            Collider[] colliders = target.GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.enabled || collider.isTrigger) continue;
                top = Mathf.Max(top, collider.bounds.max.y);
            }
            return Mathf.Clamp(top - target.transform.position.y + 10f, 20f, 120f);
        }

        /// <summary>
        /// Resolves a live weapon's spawn pose without parenting it to the target. Track mode
        /// launches from the clicked point and hands a real Unit name to the native seeker.
        /// Impact mode spawns above a linearly predicted target position and preserves native
        /// weapon physics/fuzing; unguided bombs receive lead but do not become homing weapons.
        /// </summary>
        private bool TryResolveOrdnanceLaunch(
            MissileDefinition definition,
            Vector3 worldPoint,
            out Vector3 launchPosition,
            out Quaternion launchRotation,
            out string targetUnitName,
            out string error)
        {
            launchPosition = worldPoint;
            launchRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            targetUnitName = null;
            error = null;

            if (ordnanceTargetMode == HorusOrdnanceTargetMode.WorldPoint) return true;

            Unit target = GetSelectedOrdnanceTarget();
            if (target == null)
            {
                error = "Select exactly one active target unit, or choose World Point.";
                return false;
            }

            bool hasNativeSeeker = SupportsNativeOrdnanceTracking(definition);
            if (ordnanceTargetMode == HorusOrdnanceTargetMode.TrackSelected)
            {
                if (!hasNativeSeeker)
                {
                    error = "This weapon has no native seeker. Use Impact Selected for bombs and unguided ordnance.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(target.UniqueName))
                {
                    error = "The selected unit has no network target name, so native tracking cannot lock it.";
                    return false;
                }

                float speed = Mathf.Max(1f, missileLaunchSpeed);
                Vector3 targetPosition = target.transform.position;
                float leadTime = Mathf.Clamp(Vector3.Distance(worldPoint, targetPosition) / speed, 0f, 8f);
                Vector3 aimPoint = targetPosition + GetUnitVelocity(target) * leadTime;
                Vector3 direction = aimPoint - worldPoint;
                if (direction.sqrMagnitude < 0.01f) direction = Vector3.down;
                Vector3 normalizedDirection = direction.normalized;
                Vector3 upReference = Mathf.Abs(Vector3.Dot(normalizedDirection, Vector3.up)) > 0.98f
                    ? Vector3.forward
                    : Vector3.up;
                launchRotation = Quaternion.LookRotation(normalizedDirection, upReference);
                targetUnitName = target.UniqueName;
                return true;
            }

            float height = Mathf.Max(ordnanceImpactHeight, GetTargetClearance(target));
            float fallTime = (float)HorusOrdnanceTargetPolicy.EstimateFallTime(height, missileLaunchSpeed);
            Vector3 predictedTarget = target.transform.position + GetUnitVelocity(target) * Mathf.Clamp(fallTime, 0f, 5f);
            launchPosition = predictedTarget + Vector3.up * height;
            launchRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            // A guided weapon may keep correcting after the initial lead. Bombs/rockets have
            // no seeker and intentionally remain ballistic after the target-relative spawn.
            if (hasNativeSeeker && !string.IsNullOrWhiteSpace(target.UniqueName))
                targetUnitName = target.UniqueName;
            return true;
        }

        private float GetOceanLevel()
        {
            float overrideVal = HorusPlugin.OceanHeightOverride.Value;
            if (overrideVal > -9990f)
            {
                return overrideVal;
            }
            return Datum.LocalSeaY;
        }

        /// <summary>
        /// Apply grid and altitude before resolving ship separation and checking the final anchor.
        /// </summary>
        private Vector3 GetBasePlacementPosition(Vector3 rawPosition, UnitDefinition def, int cat = -1, bool logDiagnostics = false)
        {
            if (def == null) def = GetSelectedDefinition();
            if (cat < 0) cat = selectedCategoryIndex;
            PlacementOptions options = CapturePlacementOptions(def);
            CatalogEntry catalogEntry = FindCatalogEntry(def);
            PlacementSurface surface = catalogEntry != null ? catalogEntry.PlacementSurface : GetPlacementSurface(def);

            Vector3 pos = ApplyGridSnap(rawPosition);

            bool isShip = (catalogEntry != null && catalogEntry.SpawnKind == SpawnKind.Ship) || IsShipDefinition(def);
            // Dedicated safe ship placement path
            if (isShip)
            {
                float lift = HorusPlugin.ShipSpawnLift.Value;
                pos.y = GetOceanLevel() + options.Altitude + (def != null ? def.spawnOffset.y : 0f) + lift;

                return pos;
            }

            if (surface == PlacementSurface.Sea)
            {
                pos.y = GetOceanLevel() + options.Altitude + (def != null ? def.spawnOffset.y : 0f);
                return pos;
            }
            
            bool useOceanSnap = oceanSnapActive || (autoOceanSnapForShips && cat == 2);
            float preSnapY = pos.y;
            bool groundCategoryForLog = false;
            bool groundSampleHitForLog = false;
            float groundSampleYForLog = 0f;
            if (useOceanSnap)
            {
                pos.y = GetOceanLevel() + options.Altitude;
            }
            else
            {
                pos.y += options.Altitude;
                if (logDiagnostics)
                {
                    groundCategoryForLog = GetPlacementSurface(def) == PlacementSurface.Ground;
                    groundSampleHitForLog = TrySampleGroundHeight(pos, out groundSampleYForLog);
                }
                pos = ApplyGroundSnap(pos, def, cat);
            }

            // Raise position by the unit's spawnOffset so it sits correctly on the ground/water surface
            if (def != null)
            {
                pos.y += def.spawnOffset.y;
            }

            // Small vehicle clearance for ground vehicles
            if (cat == 1 && Mathf.Approximately(options.Altitude, 0f))
            {
                pos.y += 2f;
            }

            if (logDiagnostics)
            {
                HorusLog.Info("Placement",
                    $"'{def?.jsonKey}': raw=({rawPosition.x:F1},{rawPosition.y:F1},{rawPosition.z:F1}) " +
                    $"surface={surface} groundCategory={groundCategoryForLog} snapToGround={snapToGround} " +
                    $"preSnapY={preSnapY:F1} groundSample(hit={groundSampleHitForLog},y={groundSampleYForLog:F1}) " +
                    $"altitude={options.Altitude:F1} spawnOffsetY={(def != null ? def.spawnOffset.y : 0f):F1} " +
                    $"final=({pos.x:F1},{pos.y:F1},{pos.z:F1}).");
            }

            return pos;
        }

        private System.Collections.Generic.List<UnitDefinition> GetGroupUnitsToSpawn(out int category)
        {
            category = selectedCategoryIndex;
            var list = new System.Collections.Generic.List<UnitDefinition>();
            UnitDefinition currentSelected = GetSelectedDefinition();
            string[] presetNames = GetGroupPresetNames();
            int customIndex = presetNames.Length - 1;
            
            if (selectedGroupPresetIndex == 0) // Homogeneous (Selected Unit)
            {
                if (currentSelected != null)
                {
                    for (int i = 0; i < groupCount; i++) list.Add(currentSelected);
                }
            }
            else if (selectedGroupPresetIndex == customIndex) // Custom Group
            {
                list.AddRange(customGroupUnits);
                if (list.Count > 0 && list[0] != null)
                {
                    category = GetUnitCategoryIndex(list[0]);
                }
            }
            else if (TryGetSelectedConvoy(out Faction.ConvoyGroup convoy))
            {
                foreach (Faction.ConvoyUnit constituent in convoy.Constituents)
                {
                    if (constituent?.Type == null) continue;
                    for (int i = 0; i < Mathf.Max(0, constituent.Count); i++)
                        list.Add(constituent.Type);
                }
                if (list.Count > 0) category = GetUnitCategoryIndex(list[0]);
            }
            return list;
        }

        internal AircraftSpawnOptions FactoryAircraftOptions(AircraftDefinition definition)
        {
            // Factory pilots retain their original skill and bravery. Editor
            // choices are opt-in per model and never serialized to factory data.
            bool useEditor = definition != null && GetAircraftEditorState(definition, manage: false).ApplyToFactories;
            return AircraftSpawnOptions.ForSpawn(useEditor ? CapturePlacementOptions(definition) : null, 1f, 0.5f);
        }

        private static AircraftSpawnOptions PlacementAircraftOptions(PlacementOptions options, bool group)
        {
            float skill = options?.Skill ?? 0.5f;
            return AircraftSpawnOptions.ForSpawn(group && options?.ApplyAircraftToWholeGroup != true ? null : options,
                skill, Mathf.Clamp01(skill * 0.75f + 0.2f));
        }

        internal string[] GetGroupPresetNames()
        {
            if (cachedGroupPresetNames != null && cachedGroupFactionIndex == selectedFactionIndex)
                return cachedGroupPresetNames;

            var names = new List<string> { "Selected Unit" };
            Faction faction = GetFactionSafe(selectedFactionIndex);
            List<Faction.ConvoyGroup> groups = faction?.GetConvoyGroups();
            if (groups != null)
            {
                foreach (Faction.ConvoyGroup group in groups)
                {
                    if (group != null)
                        names.Add(string.IsNullOrWhiteSpace(group.Name) ? "Faction Group" : group.Name);
                }
            }
            names.Add("Custom Group");
            if (selectedGroupPresetIndex >= names.Count) selectedGroupPresetIndex = 0;
            cachedGroupFactionIndex = selectedFactionIndex;
            cachedGroupPresetNames = names.ToArray();
            return cachedGroupPresetNames;
        }

        internal bool TryGetSelectedConvoy(out Faction.ConvoyGroup convoy)
        {
            convoy = null;
            if (selectedGroupPresetIndex <= 0) return false;
            Faction faction = GetFactionSafe(selectedFactionIndex);
            List<Faction.ConvoyGroup> groups = faction?.GetConvoyGroups();
            int convoyIndex = selectedGroupPresetIndex - 1;
            return groups != null && convoyIndex >= 0 && convoyIndex < groups.Count &&
                   (convoy = groups[convoyIndex]) != null;
        }

        private int GetUnitCategoryIndex(UnitDefinition def)
        {
            if (def == null) return -1;
            CatalogEntry entry = FindCatalogEntry(def);
            if (entry != null)
            {
                switch (entry.SpawnKind)
                {
                    case SpawnKind.Aircraft: return 0;
                    case SpawnKind.Vehicle: return 1;
                    case SpawnKind.Ship: return 2;
                    case SpawnKind.Building: return 3;
                    case SpawnKind.Scenery: return 4;
                    case SpawnKind.Missile: return 5;
                    default: return 6;
                }
            }
            if (def is AircraftDefinition) return 0;
            if (def is VehicleDefinition) return 1;
            if (def is ShipDefinition) return 2;
            if (def is BuildingDefinition) return 3;
            if (def is SceneryDefinition) return 4;
            if (def is MissileDefinition) return 5;
            return 6;
        }

        internal static CatalogEntry FindCatalogEntry(UnitDefinition definition)
        {
            return UnitCatalog.FindByDefinition(definition);
        }

        private static PlacementSurface GetPlacementSurface(UnitDefinition definition)
        {
            CatalogEntry entry = FindCatalogEntry(definition);
            if (entry != null) return entry.PlacementSurface;
            if (definition is AircraftDefinition) return PlacementSurface.Air;
            if (definition is ShipDefinition) return PlacementSurface.Sea;
            if (definition is VehicleDefinition || definition is BuildingDefinition || definition is SceneryDefinition)
                return PlacementSurface.Ground;
            return PlacementSurface.Free;
        }

        private static string CatalogIdentity(CatalogEntry entry)
        {
            if (entry == null) return "";
            return !string.IsNullOrWhiteSpace(entry.Key) ? entry.Key : entry.JsonKey ?? "";
        }

        private bool CanAttemptCatalogSpawn(UnitDefinition definition, out string reason)
        {
            reason = null;
            CatalogEntry entry = FindCatalogEntry(definition);
            if (UnitCatalog.IsUnavailable(definition, out reason)) return false;
            if (entry == null) return true;
            string key = CatalogIdentity(entry);

            if (entry.IsLookupOnly)
            {
                if (HorusPlugin.AllowIncompatibleContent == null || !HorusPlugin.AllowIncompatibleContent.Value)
                {
                    reason = "Enable 'Force incompatible content' in the warning panel first.";
                    return false;
                }
                if (!acknowledgedLookupDefinitions.ContainsKey(key))
                {
                    reason = "Acknowledge this Lookup-only definition for the current session first.";
                    return false;
                }
            }

            if (entry.IsLiveOrdnance)
            {
                if (enableGroupSpawn)
                {
                    reason = "Live ordnance is restricted to individual Sandbox spawns.";
                    return false;
                }
                if (economyManager != null && economyManager.CurrentMode == HorusMode.RtsCommander)
                {
                    reason = "Live ordnance is excluded from RTS mode.";
                    return false;
                }
            }

            return true;
        }

        internal bool TryAuthorizeSpawnRequest(HorusSpawnRequest request, bool allowLiveOrdnance, out string reason)
        {
            reason = null;
            if (request == null || request.Definition == null)
            {
                reason = "Spawn request has no definition.";
                return false;
            }

            CatalogEntry entry = FindCatalogEntry(request.Definition);
            if (UnitCatalog.IsUnavailable(request.Definition, out reason)) return false;
            request.Surface = entry?.PlacementSurface ?? GetPlacementSurface(request.Definition);
            if (entry == null) return true;
            string key = CatalogIdentity(entry);

            if (entry.IsLookupOnly)
            {
                if (HorusPlugin.AllowIncompatibleContent == null || !HorusPlugin.AllowIncompatibleContent.Value ||
                    !acknowledgedLookupDefinitions.ContainsKey(key))
                {
                    reason = "Lookup-only content has not been acknowledged for this session.";
                    return false;
                }
                request.IncompatibleContentAcknowledgementKey = key;
            }

            // Missiles stay individual-only: they are excluded from group, factory,
            // duplicate and undo routes, but no longer require a launch confirmation.
            if (entry.IsLiveOrdnance && !allowLiveOrdnance)
            {
                reason = "Live ordnance is individual-only and cannot use this spawn route.";
                return false;
            }
            return true;
        }

        private static CatalogEntry FindNavalResupplyCandidate()
        {
            CatalogEntry fallback = null;
            for (int i = 0; i < UnitCatalog.CatalogEntries.Count; i++)
            {
                CatalogEntry entry = UnitCatalog.CatalogEntries[i];
                if (entry?.Supply == null || entry.Supply.CanResupplyShips != CapabilityState.Yes) continue;
                if (entry.Def == null || entry.Def.unitPrefab == null) continue;
                string identity = (entry.JsonKey + " " + entry.Display).ToLowerInvariant();
                if (identity.Contains("navalsupplycontainer1")) return entry;
                if (fallback == null || identity.Contains("navalpallet1")) fallback = entry;
            }
            return fallback;
        }

        internal bool SpawnNavalResupplyQuick()
        {
            if (!HorusPermissions.CanSpawn()) return false;
            UnitCatalog.EnsureBuilt(MissionManager.AllowEventContent);
            CatalogEntry entry = FindNavalResupplyCandidate();
            if (entry == null)
            {
                HorusToasts.Show("No component-compatible naval Rearmer definition was found");
                return false;
            }
            if (!CanAttemptCatalogSpawn(entry.Def, out string denial))
            {
                HorusToasts.Show("Naval resupply blocked: " + denial);
                return false;
            }

            Ship selectedShip = null;
            if (worldSelection != null)
            {
                for (int i = 0; i < worldSelection.Units.Count; i++)
                    if (worldSelection.Units[i] is Ship ship) { selectedShip = ship; break; }
            }

            FactionHQ hq = selectedShip != null ? selectedShip.NetworkHQ : GetHQSafe(selectedFactionIndex);
            if (hq == null)
            {
                HorusToasts.Show("Naval resupply requires a playable faction/HQ; Neutral is not supported");
                return false;
            }

            Vector3 localPosition;
            Quaternion rotation;
            if (selectedShip != null)
            {
                float range = entry.Supply.RearmRange ?? 200f;
                float offset = range > 0f
                    ? Mathf.Clamp(range * 0.35f, Mathf.Min(1f, range * 0.1f), Mathf.Max(1f, range * 0.8f))
                    : 25f;
                localPosition = selectedShip.transform.position + selectedShip.transform.right * offset;
                rotation = Quaternion.Euler(0f, selectedShip.transform.eulerAngles.y, 0f);
            }
            else if (inputRouter != null && inputRouter.Pick.Valid)
            {
                localPosition = inputRouter.Pick.Point;
                rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            }
            else
            {
                HorusToasts.Show("Aim at the water or select a ship first");
                return false;
            }
            localPosition.y = GetOceanLevel() + entry.Def.spawnOffset.y;

            var request = new HorusSpawnRequest
            {
                Definition = entry.Def,
                Position = localPosition.ToGlobalPosition(),
                Rotation = rotation,
                HQ = hq,
                UniqueName = (entry.JsonKey ?? "naval_supply") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8)
            };
            if (!TryAuthorizeSpawnRequest(request, false, out string authorizationError))
            {
                HorusToasts.Show("Naval resupply blocked: " + authorizationError);
                return false;
            }
            HorusSpawnResult result = HorusSpawnService.Spawn(request);
            if (!result.Success)
            {
                HorusToasts.Show("Naval resupply failed: " + result.Message);
                return false;
            }

            AddHorusSpawnedUnit(result.Unit);
            HorusUndo.RecordSpawn(result.Unit);
            HorusPrefs.AddRecent(entry.Key);
            if (selectedShip != null)
            {
                try { selectedShip.RequestRearm(); }
                catch (Exception ex) { HorusLog.Warning("Supply", "Could not request ship rearm: " + ex.Message); }
            }
            lastSpawnResult = "Spawned naval resupply: " + entry.Display;
            HorusToasts.Show(lastSpawnResult);
            return true;
        }

        public static Faction GetFactionSafe(int index)
        {
            return FactionSlot.Resolve(index).Faction;
        }

        public static FactionHQ GetHQSafe(int index)
        {
            return FactionSlot.Resolve(index).HQ;
        }

        private void SpawnGroup(Vector3 centerPos)
        {
            if (!HorusPermissions.CanSpawn())
            {
                HorusLog.Warning("Core", "Horus: host permission required. Cannot spawn.");
                return;
            }

            if (Spawner.i == null)
            {
                HorusLog.Error("Core", "HorusMod: Spawner.i is null. Cannot spawn unit.");
                return;
            }

            var factions = FactionRegistry.factions;
            if (factions == null || factions.Count == 0) return;

            int cat;
            var units = GetGroupUnitsToSpawn(out cat);
            if (units == null || units.Count == 0)
            {
                if (SceneSingleton<GameplayUI>.i != null)
                {
                    SceneSingleton<GameplayUI>.i.GameMessage("Horus Mod: Group is empty! Cannot spawn.");
                }
                HorusLog.Warning("Core", "Horus: Group spawn blocked because the group has 0 units.");
                return;
            }

            for (int i = 0; i < units.Count; i++)
            {
                CatalogEntry groupEntry = FindCatalogEntry(units[i]);
                if (groupEntry != null && groupEntry.IsLiveOrdnance)
                {
                    lastSpawnResult = "Blocked: live ordnance cannot be spawned in groups.";
                    HorusToasts.Show(lastSpawnResult);
                    return;
                }
                if (!CanAttemptCatalogSpawn(units[i], out string groupDenial))
                {
                    lastSpawnResult = "Blocked: " + groupDenial;
                    HorusToasts.Show(lastSpawnResult);
                    return;
                }
            }

            Quaternion rot = GetPlacementRotation();
            if (!TryResolveGroup(centerPos, rot, units, out string placementHint, out bool unknownDepth))
            {
                RejectPlacement(placementHint);
                return;
            }
            if (unknownDepth) HorusToasts.Show("Group includes ships with unknown depth. Verify hull clearance.");

            // RTS transaction validation
            RtsTransaction tx = null;
            if (economyManager != null && economyManager.CurrentMode == HorusMode.RtsCommander)
            {
                if (HorusPlugin.RequireDeploymentConfirmation.Value && !IsSameArmedGroup(units))
                {
                    economyManager.ArmGroupDeployment(units, selectedFactionIndex);
                    SceneSingleton<GameplayUI>.i?.GameMessage($"Horus: Group x{units.Count} armed. Click again to deploy.");
                    return;
                }
                tx = economyManager.CreateGroupTransaction(units, selectedFactionIndex);
                if (!tx.IsValid)
                {
                    if (SceneSingleton<GameplayUI>.i != null)
                    {
                        SceneSingleton<GameplayUI>.i.GameMessage($"Horus Mod: {tx.DenialReason}");
                    }
                    HorusLog.Warning("Core", $"Horus: group spawn blocked. {tx.DenialReason}");
                    return;
                }
            }

            FactionHQ hq = GetHQSafe(selectedFactionIndex);
            
            HorusLog.Verbose("Spawn", $"Spawning group of {units.Count} unit(s).");

            var spawnedUnits = new List<Unit>();
            string firstFallback = null;

            for (int i = 0; i < units.Count; i++)
            {
                var def = units[i];
                if (def == null) continue;
                
                GlobalPosition globalPos = groupPositions[i].ToGlobalPosition();
                Unit spawned;
                int unitCat = GetUnitCategoryIndex(def);

                if (IsShipDefinition(def) || unitCat == 2) // Ship
                {
                    float shipYaw = NormalizeAngle(rot.eulerAngles.y);
                    spawned = SpawnShipSafe(def, globalPos, shipYaw, selectedFactionIndex, spawnStationary);
                }
                else
                {
                    string uniqueName = (def.jsonKey ?? "unit") + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
                    var request = new HorusSpawnRequest
                    {
                        Definition = def,
                        Position = globalPos,
                        Rotation = rot,
                        HQ = hq,
                        UniqueName = uniqueName,
                        Stationary = spawnStationary
                    };
                    if (def is AircraftDefinition aircraftDefinition)
                    {
                        PlacementOptions aircraftOptions = CapturePlacementOptions(def);
                        request.Aircraft = PlacementAircraftOptions(aircraftOptions, group: true);
                    }
                    if (!TryAuthorizeSpawnRequest(request, false, out string authorizationError))
                    {
                        HorusLog.Warning("Spawn", $"Group member '{def.unitName}' blocked: {authorizationError}");
                        continue;
                    }
                    HorusSpawnResult result = HorusSpawnService.Spawn(request);
                    spawned = result.Unit;
                    if (result.Success && !string.IsNullOrEmpty(result.Aircraft?.Fallback))
                        firstFallback ??= def.unitName + ": " + result.Aircraft.Fallback;
                    if (spawned != null)
                    {
                        horusSpawnedUnits.Add(spawned);
                        if (spawnStationary)
                        {
                            if (spawned is GroundVehicle vehicle)
                            {
                                vehicle.SetHoldPosition(true, playerOrder: false);
                            }
                        }
                    }
                }

                if (spawned != null)
                {
                    spawnedUnits.Add(spawned);
                    HorusUndo.RecordSpawn(spawned);
                    RecordPlacement(def);
                }
            }

            // Commit RTS transaction after all units spawned
            if (tx != null && economyManager != null)
            {
                economyManager.CommitGroupTransaction(tx, spawnedUnits);
                if (HorusPlugin.AutoDisarmAfterPurchase.Value)
                {
                    economyManager.DisarmDeployment();
                }
            }
            if (spawnedUnits.Count > 0)
            {
                lastPlacementConsumed = true;
                string summary = $"Spawned group: {spawnedUnits.Count} unit(s)";
                HorusToasts.Show(firstFallback == null ? summary : summary + ". " + firstFallback);
            }
        }

        private bool IsSameArmedGroup(List<UnitDefinition> units)
        {
            List<UnitDefinition> armed = economyManager?.ArmedGroupDefinitions;
            if (armed == null || units == null || !economyManager.IsDeploymentArmed || armed.Count != units.Count)
                return false;
            for (int i = 0; i < units.Count; i++)
                if (!ReferenceEquals(armed[i], units[i])) return false;
            return true;
        }

        private void RefreshSavedCustomGroups()
        {
            savedCustomGroupNames.Clear();
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "HorusMod", "groups");
                if (System.IO.Directory.Exists(dir))
                {
                    foreach (var file in System.IO.Directory.GetFiles(dir, "*.json"))
                    {
                        savedCustomGroupNames.Add(System.IO.Path.GetFileNameWithoutExtension(file));
                    }
                }
            }
            catch (System.Exception ex)
            {
                HorusLog.Error("Core", $"Failed to list custom groups: {ex.Message}");
            }
        }

        // Cost resolution is now delegated to RtsEconomyManager.
        // These helper wrappers are kept for convenience.
        private float GetUnitCost(UnitDefinition def)
        {
            return economyManager?.GetUnitCost(def) ?? 0f;
        }

        private float GetGroupTotalCost(List<UnitDefinition> definitions)
        {
            return economyManager?.GetGroupTotalCost(definitions) ?? 0f;
        }

        private void SaveCustomGroup(string name)
        {
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "HorusMod", "groups");
                if (!CustomGroupPath.TryResolve(dir, name, out string path))
                {
                    HorusToasts.Show("Enter a valid group name without a folder or drive.");
                    return;
                }
                System.IO.Directory.CreateDirectory(dir);
                
                var data = new CustomGroupData();
                data.groupName = name;
                data.spacing = groupSpacing;
                data.formation = formationNames[selectedFormationIndex];
                data.stationary = spawnStationary;
                data.altitude = spawnAltitude;
                
                foreach (var unit in customGroupUnits)
                {
                    if (unit == null) continue;
                    CatalogEntry entry = FindCatalogEntry(unit);
                    if (unit is MissileDefinition || entry?.IsLiveOrdnance == true)
                    {
                        HorusLog.Warning("Core", $"Custom Group '{name}': live ordnance '{unit.unitName}' was not saved.");
                        continue;
                    }
                    data.unitNames.Add(!string.IsNullOrEmpty(unit.jsonKey) ? unit.jsonKey : unit.unitName);
                }
                
                string json = UnityEngine.JsonUtility.ToJson(data, true);
                System.IO.File.WriteAllText(path, json);
                HorusLog.Info("Core", $"Saved custom group '{name}' to {path}");
                RefreshSavedCustomGroups();
            }
            catch (System.Exception ex)
            {
                HorusLog.Error("Core", $"Failed to save custom group: {ex.Message}");
            }
        }

        private void LoadCustomGroup(string name)
        {
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "HorusMod", "groups");
                if (!CustomGroupPath.TryResolve(dir, name, out string path))
                {
                    HorusToasts.Show("Invalid group name. Select a file from the groups folder.");
                    return;
                }
                if (System.IO.File.Exists(path))
                {
                    string json = System.IO.File.ReadAllText(path);
                    if (string.IsNullOrEmpty(json.Trim()))
                    {
                        throw new Exception("JSON file is empty");
                    }
                    var data = UnityEngine.JsonUtility.FromJson<CustomGroupData>(json);
                    if (data == null || data.unitNames == null || data.unitNames.Count == 0)
                    {
                        throw new Exception("Invalid or empty group data");
                    }
                    
                    groupSpacing = data.spacing;
                    groupSpacingInputText = groupSpacing.ToString("0");
                    spawnStationary = data.stationary;
                    spawnAltitude = data.altitude;
                    altitudeInputText = spawnAltitude.ToString("0");
                    
                    int fi = System.Array.IndexOf(formationNames, data.formation);
                    if (fi >= 0) selectedFormationIndex = fi;
                    
                    customGroupUnits.Clear();
                    foreach (var uname in data.unitNames)
                    {
                        UnitDefinition found = FindUnitDefinitionByName(uname);
                        if (found != null)
                        {
                            CatalogEntry entry = FindCatalogEntry(found);
                            if (found is MissileDefinition || entry?.IsLiveOrdnance == true)
                            {
                                HorusLog.Warning("Core", $"Custom Group '{name}': live ordnance '{uname}' is individual-only. Skipping.");
                                continue;
                            }
                            customGroupUnits.Add(found);
                        }
                        else
                        {
                            HorusLog.Warning("Core", $"Custom Group '{name}': UnitDefinition '{uname}' not found in Encyclopedia. Skipping.");
                        }
                    }
                    groupCount = customGroupUnits.Count;
                    HorusLog.Info("Core", $"Loaded custom group '{name}' with {customGroupUnits.Count} units.");
                    
                    if (customGroupUnits.Count == 0)
                    {
                        if (SceneSingleton<GameplayUI>.i != null)
                        {
                            SceneSingleton<GameplayUI>.i.GameMessage("Horus Mod: Loaded group has 0 valid units!");
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                string errMsg = $"Failed to load custom group '{name}': {ex.Message}";
                HorusLog.Error("Core", errMsg);
                if (SceneSingleton<GameplayUI>.i != null)
                {
                    SceneSingleton<GameplayUI>.i.GameMessage($"Horus: Broken custom group JSON! ({ex.Message})");
                }
            }
        }

        private void DeleteCustomGroupFile(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "HorusMod", "groups");
                string path = System.IO.Path.Combine(dir, name + ".json");
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                    HorusLog.Info("Core", $"Deleted custom group file: {path}");
                }
            }
            catch (System.Exception ex)
            {
                HorusLog.Error("Core", $"Failed to delete custom group file: {ex.Message}");
            }
        }

        internal UnitDefinition FindUnitDefinitionByName(string name)
        {
            if (Encyclopedia.i == null) return null;
            UnitCatalog.EnsureBuilt(MissionManager.AllowEventContent);
            UnitEntry exact = UnitCatalog.Find(name);
            if (exact != null) return exact.Def;
            for (int i = 0; i < UnitCatalog.Entries.Count; i++)
            {
                UnitEntry entry = UnitCatalog.Entries[i];
                if (entry?.Def != null && string.Equals(entry.Def.unitName, name, StringComparison.OrdinalIgnoreCase))
                    return entry.Def;
            }
            return null;
        }

        public void AddHorusSpawnedUnit(Unit unit)
        {
            if (unit != null)
            {
                horusSpawnedUnits.Add(unit);
            }
        }

        public bool TryGetCurrentPlacement(out Vector3 localPos, out float yaw)
        {
            yaw = ApplyRotationSnap(spawnYaw);
            WorldPick pick = inputRouter != null && inputRouter.Pick.Valid
                ? inputRouter.Pick
                : WorldPick.FromScreen(Input.mousePosition);
            if (pick.Valid)
            {
                return TryResolveSingle(pick.Point, GetSelectedDefinition(), out localPos, out _, out _);
            }
            localPos = Vector3.zero;
            return false;
        }

        public Unit GetAimedUnit()
        {
            return inputRouter != null && inputRouter.Pick.Valid
                ? inputRouter.Pick.Unit
                : WorldPick.FromScreen(Input.mousePosition).Unit;
        }

        // --- Ghost preview ---

        internal void UpdateGhostAt(WorldPick pick)
        {
            if (!ghostPreviewEnabled || !HorusPermissions.CanSpawn() ||
                UnitCatalog.IsUnavailable(armedDefinitionOverride, out _))
            {
                if (ghost.IsBuilt) ghost.Clear();
                return;
            }

            if (!string.IsNullOrEmpty(armedFactoryPresetName))
            {
                var preset = RtsFactoryManager.Instance.Config?.factoryPresets?.FirstOrDefault(p => string.Equals(p.presetName, armedFactoryPresetName, StringComparison.OrdinalIgnoreCase));
                string visualBuildingName = preset?.visualBuilding;
                if (!string.IsNullOrEmpty(visualBuildingName))
                {
                    string resolvedVisual;
                    var def = RtsFactoryManager.Instance.ResolveVisualBuildingDefinition(visualBuildingName, out resolvedVisual, false);
                    if (def != null)
                    {
                        if (!ghost.MatchesSingle(def))
                        {
                            if (!ghost.Build(def)) return;
                        }
                        if (pick.Valid)
                        {
                            ghost.UpdateTransform(GetBasePlacementPosition(pick.Point, def, GetUnitCategoryIndex(def)), GetPlacementRotation());
                            ghost.SetVisible(true);
                        }
                        else
                        {
                            ghost.SetVisible(false);
                        }
                        return;
                    }
                }
                // A visual-less factory must not inherit the last armed group.
                if (ghost.IsBuilt) ghost.Clear();
                return;
            }

            if (enableGroupSpawn)
            {
                int cat;
                var units = GetGroupUnitsToSpawn(out cat);
                if (units == null || units.Count == 0)
                {
                    if (ghost.IsBuilt) ghost.Clear();
                    return;
                }

                if (!pick.Valid)
                {
                    ghost.SetVisible(false);
                    return;
                }
                Quaternion rot = GetPlacementRotation();
                if (!TryResolveGroup(pick.Point, rot, units, out string groupHint, out _))
                {
                    ghost.SetVisible(false);
                    ghost.SetPlacementHint(groupHint, true);
                    return;
                }
                if (!ghost.MatchesGroup(units) && !ghost.BuildGroup(units)) return;
                for (int i = 0; i < units.Count; i++)
                {
                    Quaternion pose = IsShipDefinition(units[i]) ? Quaternion.Euler(0f, rot.eulerAngles.y, 0f) : rot;
                    ghost.SetMemberPose(i, groupPositions[i], pose);
                }
                ghost.SetPlacementHint(groupHint);
                ghost.SetVisible(true);
            }
            else
            {
                UnitDefinition def = GetSelectedDefinition();
                if (def == null)
                {
                    if (ghost.IsBuilt) ghost.Clear();
                    return;
                }

                if (!ghost.MatchesSingle(def))
                {
                    if (def == ghostBuildFailedDef)
                    {
                        ghost.SetVisible(false);
                        return;
                    }
                    if (!ghost.Build(def))
                    {
                        ghostBuildFailedDef = def;
                        return;
                    }
                    ghostBuildFailedDef = null;
                }

                if (!pick.Valid)
                {
                    ghost.SetVisible(false);
                    return;
                }

                if (!TryResolveSingle(pick.Point, def, out Vector3 ghostPosition, out string hint, out _))
                {
                    ghost.SetVisible(false);
                    ghost.SetPlacementHint(hint, true);
                    return;
                }
                ghost.SetPlacementHint(hint);
                Quaternion ghostRotation = GetGhostPlacementRotation();
                if (def is MissileDefinition missileDefinition &&
                    !TryResolveOrdnanceLaunch(missileDefinition, ghostPosition, out ghostPosition,
                        out ghostRotation, out _, out _))
                {
                    ghost.SetVisible(false);
                    return;
                }
                ghost.UpdateTransform(ghostPosition, ghostRotation);
                ghost.SetVisible(true);
            }
        }

        private void OnDestroy()
        {
            StopFlightGuard();
            ReleaseVehicle(false, "Manager destroyed");
            inputRouter?.Deactivate();
            worldOrders?.Reset();
            RestoreGameCursorState();
            ghost.Dispose();
            HorusTheme.Dispose();
        }

        /// <summary>
        /// Best-effort terrain height sampling at a local x/z by raycasting straight down.
        /// Uses the terrain layer mask (layer 6) like the game's own ground checks.
        /// Returns false if no terrain collider is loaded at that location.
        /// </summary>
        internal bool TrySampleGroundHeight(Vector3 localPos, out float groundY)
        {
            const int terrainMask = 1 << 6; // layer 6 = terrain
            Vector3 origin = new Vector3(localPos.x, 30000f, localPos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 60000f, terrainMask))
            {
                groundY = hit.point.y;
                return true;
            }
            groundY = 0f;
            return false;
        }

        private void HandleDeleteClick()
        {
            HorusDeleteManager.HandleDeleteClick(mapSpawnMode, deleteRange, horusSpawnedUnits);
        }

        /// <summary>Resolves the gameplay unit through the hierarchy or damageable proxy.</summary>
        internal static Unit FindUnitRoot(GameObject target)
        {
            if (target == null) return null;
            Unit unit = target.GetComponentInParent<Unit>();
            if (unit != null) return unit;
            IDamageable damageable = target.GetComponent<IDamageable>();
            return damageable != null ? damageable.GetUnit() : null;
        }

        private bool HasGameplayUnitComponent(GameObject target)
        {
            return FindUnitRoot(target) != null;
        }

        private bool WasSpawnedByHorus(GameObject target)
        {
            Unit u = FindUnitRoot(target);
            return u != null && horusSpawnedUnits.Contains(u);
        }

        private bool IsMapOrEnvironmentObject(GameObject target)
        {
            if (target == null) return true;
            // No Unit anywhere up the hierarchy => terrain/road/static geometry/map prop.
            if (FindUnitRoot(target) == null) return true;
            // DynamicMap / map UI objects.
            if (target.GetComponentInParent<DynamicMap>() != null) return true;
            return false;
        }

        internal static bool IsBuiltinMapUnit(Unit unit)
        {
            if (unit == null) return false;
            string uniqueName = unit.UniqueName;
            return !string.IsNullOrEmpty(uniqueName)
                && uniqueName.StartsWith(Unit.BUILTIN_UNIT_PREFIX, StringComparison.Ordinal);
        }

        /// <summary>
        /// True only for objects that are safe to delete: a real gameplay unit that was either
        /// spawned by Horus, or (when explicitly allowed) any non-builtin gameplay unit. Map and
        /// environment objects can never pass this check.
        /// </summary>
        internal bool IsSafeDeleteTarget(GameObject target)
        {
            if (target == null) return false;
            if (IsMapOrEnvironmentObject(target)) return false;
            if (WasSpawnedByHorus(target)) return true;
            
            Unit u = FindUnitRoot(target);
            if (u == null) return false;

            bool isBuiltin = IsBuiltinMapUnit(u);
            if (isBuiltin)
            {
                return HorusPlugin.AllowDeletingOriginalMissionUnits.Value;
            }
            else
            {
                return HorusPlugin.AllowDeletingNonHorusUnits.Value;
            }
        }

        private void SpawnSelectedUnit(Vector3 position)
        {
            if (!HorusPermissions.CanSpawn())
            {
                HorusLog.Warning("Core", "Horus: host permission required. Cannot spawn.");
                return;
            }

            if (Spawner.i == null)
            {
                HorusLog.Error("Core", "HorusMod: Spawner.i is null. Cannot spawn unit.");
                return;
            }

            var factions = FactionRegistry.factions;
            if (factions == null || factions.Count == 0) return;

            UnitDefinition def = GetSelectedDefinition();
            if (def == null) return;
            if (!CanAttemptCatalogSpawn(def, out string catalogDenial))
            {
                lastSpawnResult = "Blocked: " + catalogDenial;
                HorusToasts.Show(lastSpawnResult);
                HorusLog.Warning("Spawn", lastSpawnResult);
                return;
            }
            PlacementOptions placementOptions = CapturePlacementOptions(def);

            // RTS Commander Mode: transaction validation
            RtsTransaction tx = null;
            bool isRtsMode = economyManager != null && economyManager.CurrentMode == HorusMode.RtsCommander;

            if (isRtsMode)
            {
                // Deployment confirmation gate
                if (HorusPlugin.RequireDeploymentConfirmation.Value)
                {
                    if (!economyManager.IsDeploymentArmed || economyManager.ArmedDefinition != def)
                    {
                        // Auto-arm on first click attempt
                        economyManager.ArmDeployment(def, selectedFactionIndex);
                        if (SceneSingleton<GameplayUI>.i != null)
                        {
                            SceneSingleton<GameplayUI>.i.GameMessage($"Horus: Deployment armed for {def.unitName}. Click again to deploy.");
                        }
                        return; // Require second click to actually deploy
                    }
                }

                tx = economyManager.CreateTransaction(def, selectedFactionIndex);
                if (!tx.IsValid)
                {
                    if (SceneSingleton<GameplayUI>.i != null)
                    {
                        SceneSingleton<GameplayUI>.i.GameMessage($"Horus Mod: {tx.DenialReason}");
                    }
                    HorusLog.Warning("Core", $"Horus: spawn blocked. {tx.DenialReason}");
                    return;
                }
            }

            Faction faction = GetFactionSafe(selectedFactionIndex);
            FactionHQ hq = GetHQSafe(selectedFactionIndex);

            CatalogEntry selectedCatalogEntry = FindCatalogEntry(def);
            if (hq == null && selectedCatalogEntry?.Supply != null &&
                (selectedCatalogEntry.Supply.HasRearmer || selectedCatalogEntry.Supply.HasRefueler))
            {
                lastSpawnResult = "Blocked: functional resupply requires a playable faction/HQ; Neutral cannot rearm units.";
                HorusToasts.Show(lastSpawnResult);
                return;
            }

            GlobalPosition globalPos = position.ToGlobalPosition();
            Quaternion rotation = GetPlacementRotation();

            Unit spawned = null;
            string aircraftFallback = null;
            if (IsShipDefinition(def) || selectedCategoryIndex == 2) // Ship
            {
                float shipYaw = NormalizeAngle(rotation.eulerAngles.y);
                spawned = SpawnShipSafe(def, globalPos, shipYaw, selectedFactionIndex, spawnStationary);
            }
            else
            {
                string uniqueName = (def.jsonKey ?? "unit") + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
                var request = new HorusSpawnRequest
                {
                    Definition = def,
                    Position = globalPos,
                    Rotation = rotation,
                    HQ = hq,
                    UniqueName = uniqueName,
                    Stationary = spawnStationary
                };
                if (def is AircraftDefinition aircraftDefinition)
                    request.Aircraft = PlacementAircraftOptions(placementOptions, group: false);
                if (def is MissileDefinition missileDefinition)
                {
                    if (!TryResolveOrdnanceLaunch(missileDefinition, position, out Vector3 launchPosition,
                        out Quaternion launchRotation, out string targetUnitName, out string targetingError))
                    {
                        lastSpawnResult = "Blocked: " + targetingError;
                        HorusToasts.Show(lastSpawnResult);
                        HorusLog.Warning("Spawn", lastSpawnResult);
                        return;
                    }
                    request.Position = launchPosition.ToGlobalPosition();
                    request.Rotation = launchRotation;
                    request.MissileLaunchSpeed = missileLaunchSpeed;
                    request.MissileLaunchElevation = 0f;
                    request.TargetUnitName = targetUnitName;
                    globalPos = request.Position;
                    HorusLog.Info("Spawn",
                        $"Live Ordnance mode={ordnanceTargetMode}, launch={request.Position}, target={(string.IsNullOrEmpty(targetUnitName) ? "none" : targetUnitName)}, impactHeight={ordnanceImpactHeight:F0}m.");
                }
                if (!TryAuthorizeSpawnRequest(request, selectedCatalogEntry?.IsLiveOrdnance == true,
                    out string authorizationError))
                {
                    lastSpawnResult = "Blocked: " + authorizationError;
                    HorusToasts.Show(lastSpawnResult);
                    return;
                }
                HorusSpawnResult spawnResult = HorusSpawnService.Spawn(request);
                spawned = spawnResult.Unit;
                aircraftFallback = spawnResult.Aircraft?.Fallback;
                if (!spawnResult.Success)
                {
                    lastSpawnResult = "Spawn failed: " + spawnResult.Message;
                    HorusToasts.Show(lastSpawnResult);
                }
                if (spawned != null)
                {
                    horusSpawnedUnits.Add(spawned);
                    if (spawnStationary)
                    {
                        if (spawned is GroundVehicle vehicle)
                        {
                            vehicle.SetHoldPosition(true, playerOrder: false);
                        }
                    }
                    // Same diagnostic for every definition type that hit the Rigidbody-desync
                    // bug (missile, pilot, container) so a regression on any of them shows up
                    // in the log the same way instead of needing another repro/report cycle.
                    bool isRigidbodyProneSpawn = def is MissileDefinition ||
                        def.unitPrefab.GetComponent<PilotDismounted>() != null ||
                        def.unitPrefab.GetComponent<Container>() != null;
                    if (isRigidbodyProneSpawn)
                        StartCoroutine(TrackSpawnTrajectory(spawned, globalPos));

                    if (HorusPlugin.CreditKillsToSpawner.Value)
                    {
                        try 
                        {
                            // Implementation removed; marked as unsafe in v1.2.1
                            HorusLog.Warning("Core", "[Horus] CreditKillsToSpawner assignment audited and skipped: unsafe memory references.");
                        }
                        catch (Exception ex)
                        {
                            HorusLog.Error("Core", $"[Horus] CreditKillsToSpawner failed: {ex.Message}");
                        }
                    }
                }
                HorusLog.Verbose("Spawn", $"Spawned {def.unitName} at {globalPos}, yaw={spawnYaw:F0}°, tracked={spawned != null}.");
            }

            // Commit RTS transaction after successful spawn
            if (spawned != null && tx != null && economyManager != null)
            {
                economyManager.CommitTransaction(tx, spawned);
                if (HorusPlugin.AutoDisarmAfterPurchase.Value)
                {
                    economyManager.DisarmDeployment();
                }
            }
            if (spawned != null)
            {
                lastSpawnedUnit = spawned;
                HorusUndo.RecordSpawn(spawned);
                RecordPlacement(def);
                lastSpawnResult = $"Spawned {def.unitName}.";
                if (!string.IsNullOrEmpty(aircraftFallback)) lastSpawnResult += " " + aircraftFallback;
                HorusToasts.Show(lastSpawnResult);
            }

        }

        /// <summary>
        /// Diagnostic-only: logs a spawned unit's actual position every 0.25s for 5s after
        /// spawn, so a post-spawn snap/drift away from the intended spawn point (Rigidbody
        /// desync, native flight/guidance behavior, etc.) is directly visible in the log
        /// instead of inferred. Used for definition types previously found susceptible to the
        /// native Rigidbody-position-desync bug: missiles, pilots, containers.
        /// </summary>
        private System.Collections.IEnumerator TrackSpawnTrajectory(Unit unit, GlobalPosition intendedPosition)
        {
            string label = unit != null ? unit.unitName : "?";
            for (int i = 0; i < 20; i++)
            {
                yield return new WaitForSeconds(0.25f);
                float elapsed = (i + 1) * 0.25f;
                if (unit == null || unit.gameObject == null || unit.disabled)
                {
                    HorusLog.Info("Placement", $"Trajectory '{label}': gone/disabled at t={elapsed:F2}s.");
                    yield break;
                }
                GlobalPosition current = unit.GlobalPosition();
                Vector3 delta = current.AsVector3() - intendedPosition.AsVector3();
                float horizDrift = new Vector2(delta.x, delta.z).magnitude;
                HorusLog.Info("Placement",
                    $"Trajectory '{label}' t={elapsed:F2}s: pos=({current.x:F1},{current.y:F1},{current.z:F1}) " +
                    $"deltaFromSpawn=({delta.x:F1},{delta.y:F1},{delta.z:F1}) horizDrift={horizDrift:F1}.");
            }
        }

        internal Unit SpawnShipSafe(UnitDefinition def, GlobalPosition globalPos, float yaw, int faction,
            bool stationary = false)
        {
            HorusLog.Trace("Spawn", "ShipSafe", "Entering safe ship spawn.", 0.25f);
            if (Spawner.i == null)
            {
                HorusLog.Error("Core", "HorusMod: Spawner.i is null. Cannot spawn ship.");
                return null;
            }

            FactionSlot slot = FactionSlot.Resolve(faction);
            if (!slot.IsValid)
            {
                HorusLog.Error("Spawn", $"Invalid faction slot {faction}.");
                return null;
            }

            FactionHQ hq = slot.HQ;

            // The unified placement solver already applied sea level, editor
            // altitude, spawn offset, and lift. Preserve that exact result.
            Vector3 localPos = globalPos.ToLocalPosition();
            float targetY = localPos.y;
            if (float.IsNaN(targetY) || float.IsInfinity(targetY))
                targetY = GetOceanLevel() + spawnAltitude + def.spawnOffset.y + HorusPlugin.ShipSpawnLift.Value;
            localPos.y = targetY;

            // Convert back to global position for the Spawner
            GlobalPosition spawnGlobalPos = localPos.ToGlobalPosition();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            HorusLog.Verbose("Spawn", $"Preparing safe ship spawn for '{def.unitName}' at ({localPos.x:F1}, {localPos.y:F1}, {localPos.z:F1}).");

            string uniqueName = (def.jsonKey ?? "ship") + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            Unit spawned = null;
            var request = new HorusSpawnRequest
            {
                Definition = def,
                Position = spawnGlobalPos,
                Rotation = rot,
                HQ = hq,
                UniqueName = uniqueName,
                Stationary = stationary
            };
            if (!TryAuthorizeSpawnRequest(request, false, out string authorizationError))
            {
                HorusLog.Warning("Spawn", $"SpawnShip blocked: {authorizationError}");
                HorusToasts.Show("Ship spawn blocked: " + authorizationError);
                return null;
            }
            HorusSpawnResult spawnResult = HorusSpawnService.Spawn(request);
            spawned = spawnResult.Unit;
            if (!spawnResult.Success)
                HorusLog.Warning("Spawn", $"SpawnShip failed: {spawnResult.Message}");

            if (spawned != null)
            {
                // Immediately correct position and rotation
                Vector3 origPos = spawned.transform.position;
                Vector3 correctedPos = new Vector3(origPos.x, targetY, origPos.z);
                spawned.transform.position = correctedPos;
                spawned.transform.rotation = rot;

                Rigidbody rb = spawned.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.MovePosition(correctedPos);
                    rb.MoveRotation(rot);
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.ResetCenterOfMass();
                    rb.ResetInertiaTensor();
                }

                HorusLog.Trace("Spawn", "ShipTransform", $"Ship transform corrected from {origPos} to {spawned.transform.position}.", 0.25f);

                // Add to tracked units
                horusSpawnedUnits.Add(spawned);

                // Handle stationary if toggled
                if (stationary && spawned is Ship ship)
                {
                    ship.SetHoldPosition(true);
                }

                // Start stabilization coroutine if enabled
                if (HorusPlugin.StabilizeShipsAfterSpawn.Value)
                {
                    StartCoroutine(StabilizeShipAfterSpawn(spawned, targetY, yaw));
                }

            }
            else
            {
                HorusLog.Error("Spawn", $"Ship spawner returned null for '{def.unitName}'.");
            }

            return spawned;
        }

        private System.Collections.IEnumerator StabilizeShipAfterSpawn(Unit ship, float targetY, float yaw)
        {
            if (ship == null) yield break;

            Quaternion targetRot = Quaternion.Euler(0f, yaw, 0f);

            Rigidbody rb = ship.GetComponent<Rigidbody>();

            HorusLog.Trace("Spawn", "ShipStabilize", $"Stabilizing '{ship.unitName}'.", 0.25f);

            // Stabilize for 3 FixedUpdate frames
            for (int frame = 0; frame < 3; frame++)
            {
                yield return new WaitForFixedUpdate();
                if (ship == null || ship.gameObject == null) yield break;

                // Keep correct sea-level height and upright rotation
                Vector3 currentPos = ship.transform.position;
                Vector3 correctedPos = new Vector3(currentPos.x, targetY, currentPos.z);
                ship.transform.position = correctedPos;
                ship.transform.rotation = targetRot;

                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.MovePosition(correctedPos);
                    rb.MoveRotation(targetRot);
                }
            }

            HorusLog.Trace("Spawn", "ShipStabilizeDone", $"Stabilization complete for '{ship.unitName}'.", 0.25f);
        }

        private void OnGroupPresetChanged(int oldVal, int newVal)
        {
            if (oldVal == newVal) return;

            if (TryGetSelectedConvoy(out Faction.ConvoyGroup convoy))
            {
                groupCount = convoy.Constituents != null
                    ? convoy.Constituents.Sum(c => c != null ? Mathf.Max(0, c.Count) : 0)
                    : 0;
                groupSpacing = 30f;
                selectedFormationIndex = 1;
                spawnStationary = false;
                spawnAltitude = 0f;
                altitudeInputText = "0";
            }
            groupSpacingInputText = groupSpacing.ToString("0");
            ghost.Clear(); // force redraw
        }

        internal bool IsShipDefinition(UnitDefinition def)
        {
            if (def == null) return false;
            CatalogEntry entry = FindCatalogEntry(def);
            if (entry != null) return entry.SpawnKind == SpawnKind.Ship;
            return def is ShipDefinition || (def.unitPrefab != null && def.unitPrefab.GetComponent<Ship>() != null);
        }

    }
}
