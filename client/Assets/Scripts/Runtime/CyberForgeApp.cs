using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Starforge
{
    /// <summary>Scene entry point for the baked, editable static Main scene. It binds to existing scene objects, creates only transient gameplay UI/audio and owns state transitions.</summary>
    public class CyberForgeApp : MonoBehaviour
    {
        public enum UiMode { Normal, Shop }

        public readonly List<Interactable> Interactables = new List<Interactable>();
        public bool PlayerInputEnabled { get { return !introLocked && !transitioning && mode == UiMode.Normal && !resultOpen; } }
        /// <summary>Soft-target the crosshair is currently on (used by assembly to react to the chassis side panel).</summary>
        public Interactable FocusTarget { get { return player != null ? player.focus : null; } }
        public bool Transitioning { get { return transitioning; } }
        /// <summary>The AI coach panel is a non-modal overlay: it never disables player input or pauses the build.</summary>
        public bool ChatOpen { get { return chatOpen; } }
        /// <summary>True while the compact speech transcript next to Miibot is on screen (non-modal voice Q&amp;A).</summary>
        public bool VoiceBubbleVisible { get { return ui != null && ui.VoiceBubbleVisible; } }
        public GameUI Ui { get { return ui; } }
        public PlayerController Player { get { return player; } }
        public VrRig Vr { get { return vrRig; } }
        public AssistantService Assistant { get { return assistant; } }
        public GameAudio AudioFx { get { return audioFx; } }
        public bool IsCarryingPart { get { return dragController != null && dragController.IsHoldingPart; } }
        public AssemblyDragController Drag { get { return dragController; } }
        public Transform PlayerTransform { get { return player != null ? player.transform : null; } }
        public string CurrentRoom { get; private set; }

        [Header("Static World References  //  由烘焙器绑定，可在 Scene 中直接编辑子物体")]
        [SerializeField] private StudioWorld studio;
        [SerializeField] private MarketWorld market;
        [SerializeField] private Transform deepSpaceRoot;
        [SerializeField] private Light keyLight;
        [SerializeField] private Camera cam;
        [SerializeField] private PlayerController player;
        [SerializeField] private List<PortalZone> portalZones = new List<PortalZone>();
        private GameUI ui;
        private AssistantService assistant;
        private GameAudio audioFx;
        private AssemblyDragController dragController;
        private FirstPersonHands firstPersonHands;
        private FloatingCompanion companion;
        private VrRig vrRig;
        private ScrewdriverCarry screwdriverCarry;
        private bool hasScrewdriver;
        public bool HasScrewdriver { get { return hasScrewdriver; } }
        // Press-and-hold primary interaction: screws twist, levers press down, latches snap, cable plugs slide in.
        private bool desktopPrimaryHeld;
        private bool vrPrimaryHeld;
        private Interactable holdTarget;
        private string holdLabel = "";
        private float holdDuration;
        private float holdElapsed;
        private System.Action holdComplete;
        public bool HoldActive { get { return holdTarget != null && holdComplete != null; } }
        public float HoldProgress { get { return holdDuration > 0f ? Mathf.Clamp01(holdElapsed / holdDuration) : 0f; } }
        public string HoldLabel { get { return holdLabel; } }
        public bool IsPrimaryHeld { get { return desktopPrimaryHeld || vrPrimaryHeld; } }
        public void SetDesktopPrimaryHeld(bool held) { desktopPrimaryHeld = held; }
        public void SetVrPrimaryHeld(bool held) { vrPrimaryHeld = held; }
        private UiMode mode = UiMode.Normal;
        private bool chatOpen;
        private bool introLocked = true;
        private bool transitioning;
        private bool resultOpen;
        private int lastStepIndex = -1;
        private float poweredAt = -1f;
        private int powerNoticeToken;
        private float portalCooldown;
        private Vector3 studioSpawn = new Vector3(0f, 0.035f, -0.88f);
        private Vector3 marketSpawnLocal = new Vector3(0f, 0.035f, -5.8f);

        private float lastGoodDimension;

        private void Awake()
        {
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameState.Reset();
            BuildFlow.ResetAll();
            Kit.ResetCaches();
            ProceduralTextures.Reset();
            ConfigureRendering();
            if (studio == null || market == null || cam == null || player == null)
            {
                Debug.LogError("STARFORGE: Static Main scene references are missing. Run STARFORGE > Bake Static World from the editor.");
                enabled = false;
                return;
            }
            // The 3D world is already present in Main.unity as ordinary, editable scene objects.
            // Awake only collects the baked interactables and starts transient stateful systems (UI, audio, first-person logic).
            Interactables.Clear();
            Interactables.AddRange(GetComponentsInChildren<Interactable>(true));
            market.gameObject.SetActive(false);
            CurrentRoom = "studio";
            player.Initialize(this, cam);
            audioFx = GameAudio.Create(transform);
            audioFx.SetRoom("studio");
            var uiGo = new GameObject("GameUI // Runtime Interface");
            uiGo.transform.SetParent(transform, false);
            ui = uiGo.AddComponent<GameUI>();
            ui.Initialize(this, cam);
            assistant = AssistantService.Create(transform, this, ui);
            dragController = GetComponent<AssemblyDragController>();
            if (dragController == null) dragController = gameObject.AddComponent<AssemblyDragController>();
            dragController.Initialize(this, cam, studio.caseController, studio.partsBench, ui);
            firstPersonHands = GetComponent<FirstPersonHands>();
            if (firstPersonHands == null) firstPersonHands = gameObject.AddComponent<FirstPersonHands>();
            firstPersonHands.Initialize(this, cam);
            companion = GetComponent<FloatingCompanion>();
            if (companion == null) companion = gameObject.AddComponent<FloatingCompanion>();
            companion.Initialize(this, cam);
            screwdriverCarry = GetComponent<ScrewdriverCarry>();
            if (screwdriverCarry == null) screwdriverCarry = gameObject.AddComponent<ScrewdriverCarry>();
            screwdriverCarry.Initialize(this, cam);
            vrRig = GetComponent<VrRig>();
            if (vrRig == null) vrRig = gameObject.AddComponent<VrRig>();
            vrRig.Initialize(this, cam, player, firstPersonHands, screwdriverCarry);
            ui.SetTransition(1f, "ORBITAL WORKSHOP", "星隙工坊  //  STARFORGE LAB · BAY 07", UITheme.Cyan);
            ui.ShowHud(true);
            ui.SetRoomTag("ORBITAL STATION  //  SECTOR 07  ·  星隙工坊");
            ApplyRoomCamera("studio");
            RefreshEverything(false);
            UpdateObjective();
            portalCooldown = Time.time + 1.4f;
            StartCoroutine(IntroRoutine());
#if UNITY_EDITOR
            var probe = GetComponent<StarforgeQaProbe>();
            if (probe == null) probe = gameObject.AddComponent<StarforgeQaProbe>();
            probe.app = this;
#endif
        }

#if UNITY_EDITOR
        /// <summary>Called only by the editor baker on a freshly created root. Runtime Awake never generates the world.</summary>
        public void EditorBuildWorldForBaking()
        {
            ConfigureRendering();
            GameState.Reset();
            Kit.ResetCaches();
            ProceduralTextures.Reset();
            Interactables.Clear();
            portalZones.Clear();
            deepSpaceRoot = SpaceEnvironment.BuildDeepSpace(transform);
            studio = StudioWorld.Build(transform, Interactables, portalZones);
            market = MarketWorld.Build(transform, Interactables, portalZones);
            market.gameObject.SetActive(false);
            CurrentRoom = "studio";
            BuildLights();
            BuildCameraAndPlayer();
            studio.SetPowered(false);
            studio.partsBench.RefreshFromState();
            studio.caseController.RefreshFromState(false);
        }
#endif

        private void ConfigureRendering()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.37f, 0.415f, 0.55f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0.35f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            QualitySettings.shadowDistance = 26f;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.pixelLightCount = 12;
            QualitySettings.antiAliasing = 2;
        }

        private void BuildLights()
        {
            var go = new GameObject("Global // Cool Celestial Key");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(38f, -26f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.61f, 0.74f, 1f);
            light.intensity = 0.82f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.58f;
            light.shadowBias = 0.06f;
            light.shadowNormalBias = 0.45f;
            keyLight = light;
        }

        private void BuildCameraAndPlayer()
        {
            var camGo = new GameObject("Main Camera // First Person");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.004f, 0.008f, 0.022f, 1f);
            cam.allowHDR = true;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.035f;
            cam.farClipPlane = 420f;
            cam.fieldOfView = 64f;
            camGo.AddComponent<AudioListener>();
            var bloom = camGo.AddComponent<CyberBloom>();
            bloom.threshold = 0.92f;
            bloom.intensity = 0.62f;
            bloom.spread = 0.88f;

            var playerGo = new GameObject("Player // First Person Explorer");
            playerGo.transform.SetParent(transform, false);
            playerGo.transform.position = studioSpawn;
            player = playerGo.AddComponent<PlayerController>();
            player.Initialize(this, cam);
            player.Teleport(studioSpawn, 0f, -4.2f);
        }

        private void Start()
        {
            // Start() is intentionally light: Awake has already built and validated the entire demo.
        }

        private IEnumerator IntroRoutine()
        {
            yield return null;
            float t = 0f;
            float dur = 0.95f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                ui.SetTransition(1f - (p * p * (3f - 2f * p)), null, null, UITheme.Cyan);
                yield return null;
            }
            ui.SetTransition(0f, null, null, UITheme.Cyan);
            introLocked = false;
            ui.ShowToast("欢迎回来，装机师  ·  选齐 7 类配件（共 8 件），组装你的专属主机", UITheme.Cyan, 3.4f);
            portalCooldown = Time.time + 0.8f;
        }

        private void Update()
        {
            UpdateHoldInteraction();
            if (transitioning) return;
            if (Input.GetKeyDown(KeyCode.F2))
            {
                RestartDemo();
                return;
            }
            if (resultOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseResult();
                return;
            }
            if (mode == UiMode.Normal)
            {
                // PRD FR-07: the step machine owns the stopwatch and the cursor; it never talks to the network.
                BuildFlow.Tick(Time.unscaledDeltaTime);
                if (BuildFlow.CurrentIndex != lastStepIndex)
                {
                    lastStepIndex = BuildFlow.CurrentIndex;
                    if (ui != null) ui.RefreshStepHud();
                    UpdateObjective();
                }
                if (PlayerInputEnabled && CurrentRoom == "studio" && Input.GetKeyDown(KeyCode.H))
                {
                    // PRD FR-18: "为什么这么做" is a counted hint, not free text.
                    RequestHint();
                }
                if (PlayerInputEnabled && Input.GetKeyDown(KeyCode.C))
                    CallCompanion();
                if (PlayerInputEnabled && Input.GetKeyDown(KeyCode.V))
                {
                    // Non-modal voice Q&A: speak to Miibot, the robot appears with a display-only transcript beside it.
                    ToggleVoiceInput();
                }
                if (PlayerInputEnabled && Input.GetKeyDown(KeyCode.T))
                {
                    // PRD FR-30: the AI coach panel is a non-modal overlay — T opens it, T again closes it.
                    if (ChatOpen) CloseChat();
                    else OpenChat();
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (ChatOpen) { CloseChat(); return; }
                if (mode == UiMode.Shop) { CloseModal(); return; }
            }
            if (mode == UiMode.Normal && !introLocked && Time.time >= portalCooldown && !IsCarryingPart)
            {
                PortalZone zone = GetActivePortalZone();
                if (zone != null)
                {
                    Vector3 p = player.transform.position;
                    float dx = p.x - zone.center.x;
                    float dz = p.z - zone.center.z;
                    if (dx * dx + dz * dz <= zone.radius * zone.radius)
                    {
                        StartCoroutine(PortalRoutine(zone.targetRoom));
                    }
                }
            }
        }

        private PortalZone GetActivePortalZone()
        {
            string wanted = CurrentRoom == "studio" ? "market" : "studio";
            for (int i = 0; i < portalZones.Count; i++)
                if (portalZones[i].targetRoom == wanted) return portalZones[i];
            return null;
        }

        public void SetFocus(Interactable it)
        {
            if (ui != null) ui.SetFocus(it);
        }

        /// <summary>Primary input router for E / captured left click. First-person assembly gets first refusal.</summary>
        public void HandlePrimaryInput()
        {
            if (!PlayerInputEnabled) return;
            if (hasScrewdriver)
            {
                Interactable focus = player != null ? player.focus : null;
                // Aiming at the next screw drives it in; clicking anywhere else puts the screwdriver back on its bench spot.
                if (IsScrewTarget(focus)) HandleInteract(focus);
                else ReturnScrewdriver(false);
                return;
            }
            if (dragController != null && dragController.HandlePrimaryInput()) return;
            if (player != null && player.focus != null) HandleInteract(player.focus);
        }

        private static bool IsScrewTarget(Interactable it)
        {
            if (it == null || it.kind != InteractionKind.SubAction) return false;
            SubActionDef expected = AssemblyActions.Expected(it.category, it.actionKey);
            return expected != null && expected.kind == SubActionKind.Screw;
        }

        /// <summary>Puts the held screwdriver back on its resting spot on the parts bench (click again / F2 / restart).</summary>
        private void ReturnScrewdriver(bool silent)
        {
            if (!hasScrewdriver) return;
            hasScrewdriver = false;
            Transform prop = screwdriverCarry != null ? screwdriverCarry.Unequip() : null;
            if (studio != null && studio.partsBench != null) studio.partsBench.RestoreScrewdriver(prop);
            if (audioFx != null) audioFx.Click();
            if (!silent && ui != null) ui.ShowToast("已放回螺丝刀  ·  回到待装区原位", UITheme.Cyan, 2.0f);
        }

        /// <summary>Carry-prompt text while the screwdriver is in hand (driven by ScrewdriverCarry in LateUpdate).</summary>
        public void SetScrewdriverPrompt(bool visible, bool aimed)
        {
            if (ui == null) return;
            if (!visible)
            {
                ui.SetCarryPrompt(false, "", "", Color.white);
                return;
            }
            if (aimed)
                ui.SetCarryPrompt(true, "按住左键 / 扳机 · 拧紧螺丝", "松手停止  ·  移开视线后点击左键 / 按 E 可放回螺丝刀", UITheme.Cyan);
            else
                ui.SetCarryPrompt(true, "手中：十字螺丝刀  ·  再次点击可放回", "对准螺丝按住左键 / 扳机拧紧  ·  点击左键 / 按 E 放回待装区原位", UITheme.Cyan);
        }

        /// <summary>Call when a part enters or leaves the player's hand, or after it is seated.</summary>
        public void NotifyAssemblyStateChanged()
        {
            RefreshUiOnly();
            UpdateObjective();
        }

        /// <summary>Editor-QA only: place the first-person camera for repeatable close-up inspection. Never changes game state.</summary>
        public void QaPlacePlayer(float x, float y, float z, float yaw, float pitch)
        {
            if (player == null || transitioning || introLocked) return;
            player.Teleport(new Vector3(x, y, z), yaw, pitch);
        }

        public void HandleInteract(Interactable it)
        {
            if (it == null || !PlayerInputEnabled) return;
            if (holdTarget != null && holdTarget != it) CancelHold();
            switch (it.kind)
            {
                case InteractionKind.Shop:
                    OpenShop(it.category);
                    break;
                case InteractionKind.Portal:
                    PortalZone zone = GetActivePortalZone();
                    if (zone != null) StartCoroutine(PortalRoutine(zone.targetRoom));
                    break;
                case InteractionKind.Case:
                    if (dragController != null) dragController.ResetInteraction();
                    ui.ShowToast(GameState.AllHardwareInstalled ? "部件都装好了  ·  对准机箱正面的红色电源键点击开机" : "去右侧配件台，对准桌上的配件后点击左键或按 E 拿起", UITheme.Cyan, 2.4f);
                    break;
                case InteractionKind.Power:
                    HandleWorldPower();
                    break;
                case InteractionKind.CableAtx:
                    ConnectPowerCableAt(true);
                    break;
                case InteractionKind.CableEps:
                    ConnectPowerCableAt(false);
                    break;
                case InteractionKind.SidePanel:
                    HandleSidePanel();
                    break;
                case InteractionKind.SubAction:
                    BeginSubActionHold(it);
                    break;
                case InteractionKind.Tool:
                    PickUpScrewdriver();
                    break;
            }
        }

        private void PickUpScrewdriver()
        {
            if (hasScrewdriver || screwdriverCarry == null || studio == null || studio.partsBench == null) return;
            Transform prop = studio.partsBench.TakeScrewdriver();
            if (prop == null) return;
            hasScrewdriver = true;
            screwdriverCarry.Equip(prop);
            if (audioFx != null) audioFx.Click();
            if (ui != null) ui.ShowToast("拿到十字螺丝刀  ·  对准螺丝按住左键 / 手柄扳机拧紧", UITheme.Cyan, 2.4f);
        }

        /// <summary>Press-and-hold primary input: keeps the hands-on interaction going while the button is held and the reticle stays on target.</summary>
        private void StartHold(Interactable target, float duration, string label, System.Action onComplete)
        {
            if (holdTarget != null && holdTarget != target) CancelHold();
            holdTarget = target;
            holdDuration = Mathf.Max(0.05f, duration);
            holdElapsed = 0f;
            holdLabel = label;
            holdComplete = onComplete;
        }

        private void ClearHoldState()
        {
            holdTarget = null;
            holdComplete = null;
            holdDuration = 0f;
            holdElapsed = 0f;
            holdLabel = "";
        }

        private void CancelHold()
        {
            if (holdTarget == null && holdComplete == null) return;
            ClearHoldState();
        }

        private void UpdateHoldInteraction()
        {
            if (!HoldActive) return;
            bool keepAiming = player != null && player.focus == holdTarget;
            if (!IsPrimaryHeld || !PlayerInputEnabled || GameState.Powered || CurrentRoom != "studio" || !keepAiming)
            {
                CancelHold();
                return;
            }
            holdElapsed += Time.unscaledDeltaTime;
            if (holdElapsed < holdDuration) return;
            System.Action callback = holdComplete;
            ClearHoldState();
            if (callback != null) callback();
        }

        private void BeginSubActionHold(Interactable it)
        {
            if (it == null || mode != UiMode.Normal || transitioning || CurrentRoom != "studio") return;
            if (GameState.Powered || BuildFlow.Complete) return;
            if (studio == null || studio.caseController == null) return;
            SubActionDef expected = AssemblyActions.Expected(it.category, it.actionKey);
            if (expected == null) return;
            if (expected.kind != SubActionKind.Screw)
            {
                // Only screws need a held twist; levers, latches and press-downs stay single clicks.
                CancelHold();
                PerformSubAction(it);
                return;
            }
            if (!hasScrewdriver)
            {
                if (audioFx != null) audioFx.Error();
                if (ui != null) ui.ShowToast("需要先到待装区拿起十字螺丝刀，才能拧紧螺丝", UITheme.Amber, 2.4f);
                return;
            }
            string orderReason;
            if (!BuildFlow.CheckOrder(it.category, out orderReason))
            {
                if (audioFx != null) audioFx.Error();
                if (ui != null) ui.ShowToast(orderReason, UITheme.Amber, 2.4f);
                return;
            }
            if (holdTarget == it) return;
            if (audioFx != null) audioFx.Click();
            StartHold(it, 0.72f, "按住持续拧紧螺丝", () => PerformSubAction(it));
        }

        /// <summary>Player held a procedural hands-on anchor (load lever / DIMM latch / mounting screw / press point).</summary>
        private void PerformSubAction(Interactable it)
        {
            if (it == null || mode != UiMode.Normal || transitioning || CurrentRoom != "studio") return;
            if (GameState.Powered || BuildFlow.Complete) return;
            if (studio == null || studio.caseController == null) return;
            PartCategory cat = it.category;
            SubActionDef expected = AssemblyActions.Expected(cat, it.actionKey);
            if (expected == null) return;
            string orderReason;
            if (!BuildFlow.CheckOrder(cat, out orderReason))
            {
                if (audioFx != null) audioFx.Error();
                if (ui != null) ui.ShowToast(orderReason, UITheme.Amber, 2.4f);
                return;
            }
            SubActionDef performed;
            bool cycleFinished;
            if (!AssemblyActions.TryPerform(cat, it.actionKey, out performed, out cycleFinished)) return;
            switch (performed.kind)
            {
                case SubActionKind.LeverUp:
                case SubActionKind.LeverDown:
                    if (audioFx != null) audioFx.Lever();
                    break;
                case SubActionKind.Screw:
                    if (audioFx != null) audioFx.Screw();
                    break;
                default:
                    if (audioFx != null) audioFx.Latch();
                    break;
            }
            if (cycleFinished)
            {
                // The last fixing action locks the part in: hand over to the authoritative install path.
                CompleteAssemblyInstall(cat);
                if (ui != null && !string.IsNullOrEmpty(performed.doneText))
                    ui.ShowToast(performed.doneText + "  ·  " + NextStepHint(), UITheme.Good, 2.5f);
                return;
            }
            RefreshUiOnly();
            UpdateObjective();
            if (ui != null && !string.IsNullOrEmpty(performed.doneText))
                ui.ShowToast(performed.doneText, Catalog.CategoryColor(cat), 2.2f);
        }

        /// <summary>The part dropped into its bay; it stays pending in the case until its fixing sub-actions are finished.</summary>
        public bool BeginSeatedInstall(PartCategory category)
        {
            if (mode != UiMode.Normal || transitioning) return false;
            if (studio == null || studio.caseController == null) return false;
            if (!AssemblyActions.MarkSeated(category)) return false;
            studio.caseController.SetPendingSeat(category, AssemblyActions.CurrentCycle(category));
            // The bench hides the part automatically while AssemblyActions reports the seat as pending.
            if (studio.partsBench != null) studio.partsBench.RefreshFromState();
            if (audioFx != null) audioFx.Install();
            RefreshUiOnly();
            UpdateObjective();
            if (ui != null)
            {
                SubActionDef post = AssemblyActions.CurrentPost(category);
                PartSpec spec = GameState.GetSelected(category);
                string name = spec != null ? spec.shortName : Catalog.CategoryName(category);
                ui.ShowToast(name + " 已就位  ·  下一步：" + (post != null ? post.label : "固定到位"), Catalog.CategoryColor(category), 2.6f);
            }
            return true;
        }

        /// <summary>Editor-QA only: run a sub-action through the exact same state machine a reticle click uses.</summary>
        public bool QaPerformSubAction(string anchorKey)
        {
            if (studio == null || studio.caseController == null) return false;
            CaseController.ActionAnchor anchor = studio.caseController.FindAnchor(anchorKey);
            if (anchor == null || anchor.target == null) return false;
            PerformSubAction(anchor.target);
            return true;
        }

        /// <summary>Editor-QA only: seat the part of the current step without carrying it by hand.</summary>
        public bool QaSeatPending(PartCategory category)
        {
            return BeginSeatedInstall(category);
        }

        /// <summary>Real chassis side panel: it has to be lifted off before anything can be seated inside.</summary>
        public void HandleSidePanel()
        {
            if (dragController != null) dragController.HandleSidePanelInput();
        }

        /// <summary>Latching a PSU lead is a real assembly action, only possible after all five hardware bays are populated.</summary>
        public bool ConnectPowerCableAt(bool atx24)
        {
            if (mode != UiMode.Normal || transitioning || CurrentRoom != "studio") return false;
            if (!GameState.AllHardwareInstalled)
            {
                if (audioFx != null) audioFx.Error();
                ui.ShowToast("先把 8 件硬件全部装好，再连接电源供电线", UITheme.Amber, 2.4f);
                return false;
            }
            bool already = atx24 ? GameState.Atx24Connected : GameState.Eps8Connected;
            if (already) return false;
            if (!GameState.ConnectPowerCable(atx24)) return false;
            BuildFlow.AfterCable();
            if (audioFx != null) audioFx.Install();
            RefreshUiOnly();
            UpdateObjective();
            bool finished = GameState.AllPowerCablesConnected;
            ui.ShowToast(atx24 ? "24-pin 主板供电已锁定  ·  接头卡扣到位" : "8-pin CPU 供电已锁定  ·  接头卡扣到位",
                UITheme.Good, finished ? 2.8f : 2.2f);
            if (finished) ui.ShowToast("全部供电线已接通  ·  现在可以按红色电源键开机", UITheme.Good, 2.8f);
            return true;
        }

        private void OpenShop(PartCategory category)
        {
            if (mode != UiMode.Normal || transitioning) return;
            if (ChatOpen) CloseChat();
            mode = UiMode.Shop;
            player.focus = null;
            ui.ClearFocus();
            ui.ShowHud(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ui.ShowShop(category);
            if (audioFx != null) audioFx.Click();
        }

        public void CloseModal()
        {
            if (mode != UiMode.Shop) return;
            ui.HideShop();
            mode = UiMode.Normal;
            ui.ShowHud(true);
            LockCursor();
            if (audioFx != null) audioFx.Click();
            RefreshUiOnly();
            UpdateObjective();
        }

        public void ChoosePartFromShop(PartCategory category, int index)
        {
            if (mode != UiMode.Shop) return;
            PartSpec before = GameState.GetSelected(category);
            bool changed = GameState.Select(category, index);
            PartSpec after = GameState.GetSelected(category);
            // A replaced part starts its hands-on sub-actions from scratch (lever back down, latches closed, screws loose).
            if (changed)
            {
                AssemblyActions.ResetCategory(category);
                if (studio != null && studio.caseController != null) studio.caseController.CancelPendingSeat(category);
            }
            // Selecting a different part can uninstall the previous one and cut power; sync all live visuals.
            SyncState(false);
            if (audioFx != null) audioFx.Select();
            if (changed || before == null)
            {
                ui.ShowToast("已选用 " + after.shortName + "  ·  返回传送门，回工坊装入机箱", Catalog.CategoryColor(category), 2.3f);
            }
            else
            {
                ui.ShowToast("当前已经是 " + after.shortName + "  ·  可以继续比较其他方案", Catalog.CategoryColor(category), 2.0f);
            }
        }

        /// <summary>Seats a part only after the first-person reticle controller confirmed the matching highlighted bay.</summary>
        public bool CompleteAssemblyInstall(PartCategory category)
        {
            if (mode != UiMode.Normal || transitioning) return false;
            PartSpec spec = GameState.GetSelected(category);
            if (spec == null || GameState.IsInstalled(category)) return false;
            string reason;
            if (!GameState.CanInstallPart(category, out reason))
            {
                if (audioFx != null) audioFx.Error();
                ui.ShowToast(reason, UITheme.Amber, 2.6f);
                return false;
            }
            if (GameState.Install(category))
            {
                AssemblyActions.OnInstalled(category);
                if (studio.caseController != null) studio.caseController.ClearPendingSeat();
                BuildFlow.AfterInstall(category);
                studio.partsBench.RefreshFromState();
                studio.caseController.RefreshFromState(true);
                if (audioFx != null) audioFx.Install();
                RefreshUiOnly();
                UpdateObjective();
                ui.ShowToast("已装入 " + spec.shortName + "  ·  " + NextStepHint(), Catalog.CategoryColor(category), 2.15f);
                return true;
            }
            return false;
        }

        /// <summary>Optional direct power action used by the editor QA probe; normal play clicks the in-world key.</summary>
        public void TryPowerFromAssembly()
        {
            if (mode != UiMode.Normal || transitioning) return;
            HandleWorldPower();
        }

        private void HandleWorldPower()
        {
            if (GameState.Powered)
            {
                if (audioFx != null) audioFx.Click();
                ui.ShowToast("系统已经在线  ·  按 F2 可重新开始一局", UITheme.Good, 2.1f);
                return;
            }
            if (!GameState.AllHardwareInstalled || !GameState.AllPowerCablesConnected)
            {
                // PRD FR-09 ④ / FR-11: pressing the key early is itself a mistake, and POST lists everything missing.
                int errorsBefore = BuildFlow.ErrorCount;
                List<BuildErrorEntry> problems = BuildFlow.ValidatePost();
                ReportPostFailure(problems, BuildFlow.ErrorCount > errorsBefore);
                return;
            }
            PowerOnNow();
        }

        /// <summary>PRD FR-10 / FR-11: buzzer + localized list + red bay highlight, entirely local (no backend).</summary>
        private void ReportPostFailure(List<BuildErrorEntry> problems, bool freshRecord)
        {
            if (problems == null || problems.Count == 0) return;
            if (freshRecord && assistant != null)
            {
                // PRD FR-36: only the first time this POST omission is logged does the coach explain it.
                BuildErrorEntry first = problems[0];
                assistant.ExplainError(first.kind, first.category,
                    "还没装齐就按了电源键  ·  POST 自检发现 " + problems.Count + " 项缺失");
            }
            if (audioFx != null) audioFx.Error();
            if (studio != null && studio.caseController != null)
                for (int i = 0; i < problems.Count; i++)
                    studio.caseController.FlashBay(problems[i].category, 5.5f);
            if (ui != null)
            {
                ui.ShowPostFail("POST 失败  ·  自检未通过", problems, 6.5f);
                ui.RefreshStepHud();
            }
            UpdateObjective();
        }

        /// <summary>PRD FR-18: shared entry for the H key and the clickable "为什么这么做" row on the step card.</summary>
        /// <summary>Key C / dialogue entry: brings the AI buddy to the corner of the view with a greeting.</summary>
        public void CallCompanion()
        {
            if (companion != null) companion.Summon(7f);
            if (audioFx != null) audioFx.Click();
            if (ui != null) ui.ShowToast("小助手：我在，需要什么？", UITheme.Cyan, 1.6f);
        }

        public void RequestHint()
        {
            if (CurrentRoom != "studio" || GameState.Powered) return;
            if (companion != null) companion.Summon(8f);
            if (BuildFlow.RevealHint())
            {
                if (audioFx != null) audioFx.Click();
                if (ui != null) ui.RefreshStepHud();
                // PRD §4.3 ③: the step principle is enhanced asynchronously by the coach, the local copy stays readable.
                if (assistant != null) assistant.ExplainPrinciple();
            }
            else if (ui != null && !BuildFlow.HintRevealed)
            {
                ui.ShowToast("这一步暂时没有可展开的原理", UITheme.Dim, 1.6f);
            }
        }

        /// <summary>PRD FR-10: one place that turns a rejected action into sound, red flash, HUD text and a score hit.</summary>
        public void ReportBuildError(BuildErrorKind kind, PartCategory category, string message)
        {
            // PRD FR-19: the same mistake on the same part is only explained and penalised once.
            BuildErrorEntry entry = BuildFlow.RecordError(kind, category, message);
            bool repeat = entry == null;
            if (companion != null) companion.Summon(6f);
            if (audioFx != null) audioFx.Error();
            if (studio != null && studio.caseController != null) studio.caseController.FlashBay(category, 1.8f);
            if (ui != null)
            {
                ui.ShowToast(repeat ? "同类错误不重复扣分  ·  " + message : message, UITheme.Danger, repeat ? 2.1f : 2.9f);
                ui.RefreshStepHud();
            }
            // PRD FR-36: a fresh mistake also goes to the coach for a human explanation (never blocks gameplay).
            if (!repeat && assistant != null) assistant.ExplainError(kind, category, message);
        }

        /// <summary>PRD FR-30: opens the "问 AI 助教" panel (T key). Non-modal overlay: the player keeps moving, looking and building.</summary>
        public void OpenChat()
        {
            if (ChatOpen || transitioning || introLocked || resultOpen) return;
            if (mode != UiMode.Normal) return;
            chatOpen = true;
            ui.HideInsightCard();
            // The panel has its own microphone flow, so it takes over from the speech bubble (and cancels any bubble recording).
            if (assistant != null && assistant.Voice != null) assistant.Voice.CancelBubbleRecording();
            ui.HideVoiceBubble();
            // Free the pointer so the chips / 朗读 / 语音提问 buttons stay clickable; a click on the world re-captures it for FPS look.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ui.ShowChat();
            if (companion != null) companion.Summon(8f);
            if (assistant != null) assistant.RecheckHealth();
            if (audioFx != null) audioFx.Click();
        }

        /// <summary>VR Y button / floating robot shortcut: open the coach panel, or close it if already open.</summary>
        public void ToggleAssistantChat()
        {
            if (ChatOpen)
            {
                CloseChat();
                return;
            }
            OpenChat();
        }

        /// <summary>Hides the non-modal chat overlay and re-captures the pointer for first-person control.</summary>
        public void CloseChat()
        {
            if (!ChatOpen) return;
            if (assistant != null && assistant.Voice != null) assistant.Voice.CancelRecording();
            ui.HideChat();
            chatOpen = false;
            LockCursor();
            if (audioFx != null) audioFx.Click();
            RefreshUiOnly();
            UpdateObjective();
        }

        /// <summary>Entry point for the chat input box, quick-question chips and tests.</summary>
        public void SubmitAssistantQuestion(string question)
        {
            if (assistant != null) assistant.Ask(question);
        }

        /// <summary>Starts/stops microphone capture for the AI coach (chat mic button, desktop V, VR right B).</summary>
        public void ToggleVoiceInput()
        {
            if (assistant != null && assistant.Voice != null) assistant.Voice.ToggleVoiceInput();
        }

        /// <summary>Toggles spoken playback of assistant replies (“朗读” button in the chat panel).</summary>
        public void ToggleVoiceOutput()
        {
            if (assistant != null && assistant.Voice != null) assistant.Voice.ToggleVoiceOutput();
        }

        private string NextStepHint()
        {
            if (BuildFlow.Complete) return "整机已完成";
            BuildStepDef step = BuildFlow.Current;
            if (!step.isPost && step.category == PartCategory.RAM && GameState.RamSticks < GameState.RamSticksRequired)
                return "A2 / B2 还缺 " + (GameState.RamSticksRequired - GameState.RamSticks) + " 条内存，继续装第二条";
            if (!step.isPost && step.category == PartCategory.PSU)
                return "下一步把 24-pin 与 8-pin 供电线接上";
            if (step.isPost) return "下一步：按机箱电源键做 POST 自检";
            return "下一步：" + step.title;
        }

        /// <summary>Power-on is an in-place interaction: no camera cut, no auto-walk, no cursor/HUD lock. The player keeps full first-person control while the real monitor changes through POST → desktop.</summary>
        private void PowerOnNow()
        {
            if (GameState.Powered || transitioning) return;
            player.focus = null;
            ui.ClearFocus();
            if (dragController != null) dragController.ResetInteraction();
            poweredAt = Time.time;
            int token = ++powerNoticeToken;
            GameState.SetPowered(true);
            BuildFlow.CompleteBuild();
            studio.caseController.RefreshFromState(false);
            // Screens start their own timer immediately. The player stays exactly where they pressed the key and can walk straight to the monitors.
            studio.SetPowered(true);
            RefreshUiOnly();
            UpdateObjective();
            if (audioFx != null)
            {
                audioFx.PowerOn();
                audioFx.BootChime();
            }
            StartCoroutine(NotifyDesktopReady(token));
        }

        private IEnumerator NotifyDesktopReady(int token)
        {
            // Timed HUD/audio feedback only. This coroutine never touches camera, cursor, player input or player position.
            yield return new WaitForSecondsRealtime(2.50f);
            if (token != powerNoticeToken || !GameState.Powered) yield break;
            UpdateObjective();
            if (CurrentRoom == "studio")
            {
                if (audioFx != null) audioFx.Success();
                if (ui != null) ui.ShowToast("开机完成  ·  POST 自检通过，Orbital OS 已进入桌面  ·  可自由走动查看", UITheme.Good, 3.4f);
                yield return new WaitForSecondsRealtime(1.6f);
                if (token != powerNoticeToken || !GameState.Powered) yield break;
                ShowBuildResult();
            }
        }

        /// <summary>PRD §4.4 / FR-12: settlement sheet with score, stopwatch, mistake list, comment and best record.</summary>
        private void ShowBuildResult()
        {
            if (ui == null || resultOpen) return;
            if (ChatOpen) CloseChat();
            if (dragController != null) dragController.ResetInteraction();
            resultOpen = true;
            if (player != null) player.focus = null;
            ui.ClearFocus();
            ui.SetCarryPrompt(false, "", "", Color.white);
            ui.ShowHud(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            int score = BuildFlow.Score;
            string best = BuildFlow.HasBest
                ? BuildFlow.BestScore + " 分  ·  " + BuildFlow.FormatTime(BuildFlow.BestTime)
                : "暂无记录";
            ui.ShowResult(BuildFlow.Grade(score), score, BuildFlow.FormatTime(BuildFlow.Elapsed),
                BuildFlow.ErrorCount, BuildFlow.HintCount, best, BuildFlow.Comment(), BuildFlow.BuildDetails());
            if (assistant != null)
            {
                // PRD FR-37: local comment shows instantly; the coach comment replaces it when the backend answers.
                ui.SetResultCommentPending();
                assistant.Finish(score, BuildFlow.Elapsed);
            }
            if (audioFx != null) audioFx.Success();
        }

        public void CloseResult()
        {
            if (!resultOpen) return;
            resultOpen = false;
            if (ui != null)
            {
                ui.HideResult();
                ui.ShowHud(true);
                ui.RefreshStepHud();
            }
            LockCursor();
            if (audioFx != null) audioFx.Click();
        }

        public void RestartDemo()
        {
            if (transitioning || introLocked) return;
            CancelHold();
            if (resultOpen)
            {
                resultOpen = false;
                if (ui != null) ui.HideResult();
            }
            powerNoticeToken++;
            poweredAt = -1f;
            if (dragController != null) dragController.ResetInteraction();
            GameState.Reset();
            BuildFlow.ResetAll();
            lastStepIndex = 0;
            if (studio != null && studio.caseController != null)
            {
                studio.caseController.ResetSidePanel();
                studio.caseController.ResetSubActionVisuals();
            }
            ReturnScrewdriver(true);
            mode = UiMode.Normal;
            chatOpen = false;
            ui.HideShop();
            ui.HideChat();
            ui.ResetAssistantForNewSession();
            if (assistant != null) assistant.BeginSession();
            ui.ShowHud(true);
            studio.caseController.RefreshFromState(false);
            studio.SetPowered(false);
            market.RefreshSelection();
            SetActiveRoomObjects("studio");
            CurrentRoom = "studio";
            ApplyRoomCamera("studio");
            if (audioFx != null)
            {
                audioFx.SetRoom("studio");
                audioFx.Click();
            }
            portalCooldown = Time.time + 1.2f;
            LockCursor();
            RefreshEverything(false);
            UpdateObjective();
            ui.ShowToast("演示已重置  ·  搭配你的下一套装机方案", UITheme.Cyan, 2.4f);
        }

        private void SyncState(bool animate)
        {
            if (studio != null)
            {
                studio.SetPowered(GameState.Powered);
                studio.partsBench.RefreshFromState();
                studio.caseController.RefreshFromState(animate);
            }
            if (market != null) market.RefreshSelection();
            RefreshUiOnly();
            UpdateObjective();
        }

        private void RefreshUiOnly()
        {
            if (Interactables != null)
            {
                for (int i = 0; i < Interactables.Count; i++)
                {
                    var it = Interactables[i];
                    if (it != null && it.kind == InteractionKind.Power)
                        // PRD FR-09 ④ / FR-11: the key can be pressed at any time; an incomplete build fails POST with a full list.
                        it.available = !GameState.Powered && CurrentRoom == "studio";
                    else if (it != null && it.kind == InteractionKind.CableAtx)
                        it.available = GameState.AllHardwareInstalled && !GameState.Powered && !GameState.Atx24Connected && CurrentRoom == "studio";
                    else if (it != null && it.kind == InteractionKind.CableEps)
                        it.available = GameState.AllHardwareInstalled && !GameState.Powered && !GameState.Eps8Connected && CurrentRoom == "studio";
                    else if (it != null && it.kind == InteractionKind.Case)
                        it.available = false;
                }
            }
            if (studio != null && studio.caseController != null)
                studio.caseController.SetPowerCableVisuals(GameState.AllHardwareInstalled, GameState.Atx24Connected, GameState.Eps8Connected, GameState.Powered);
            if (ui != null)
            {
                ui.RefreshAll();
                ui.RefreshStepHud();
            }
        }

        private void RefreshEverything(bool animate)
        {
            SyncState(animate);
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SetActiveRoomObjects(string room)
        {
            studio.gameObject.SetActive(room == "studio");
            market.gameObject.SetActive(room == "market");
        }

        private void ApplyRoomCamera(string room)
        {
            if (room == "studio")
            {
                player.Teleport(studioSpawn, 0.0f, -4.2f);
                player.ApplyCamera(0f);
                if (ui != null) ui.SetRoomTag("ORBITAL STATION  //  SECTOR 07  ·  星隙工坊");
            }
            else
            {
                player.Teleport(new Vector3(marketSpawnLocal.x, marketSpawnLocal.y, marketSpawnLocal.z + MarketWorld.OffsetZ), 0f, 1.3f);
                player.ApplyCamera(0f);
                if (ui != null) ui.SetRoomTag("ORBITAL FREE PORT  //  SECTOR 07  ·  霓虹集市");
            }
        }

        private IEnumerator PortalRoutine(string targetRoom)
        {
            if (transitioning) yield break;
            if (ChatOpen) CloseChat();
            if (dragController != null) dragController.ResetInteraction();
            transitioning = true;
            player.focus = null;
            ui.ClearFocus();
            ui.ShowHud(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            bool toMarket = targetRoom == "market";
            Color accent = toMarket ? UITheme.Pink : UITheme.Cyan;
            string title = toMarket ? "NEON BAZAAR" : "ORBITAL WORKSHOP";
            string sub = toMarket ? "霓虹集市  //  ORBITAL FREE PORT" : "星隙工坊  //  STARFORGE LAB · BAY 07";
            if (audioFx != null) audioFx.Portal();
            ui.SetTransition(0f, title, sub, accent);
            float t = 0f;
            float fadeOut = 0.36f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / fadeOut);
                ui.SetTransition(p * p * (3f - 2f * p), title, sub, accent);
                yield return null;
            }
            ui.SetTransition(1f, title, sub, accent);
            yield return null;
            SetActiveRoomObjects(targetRoom);
            CurrentRoom = targetRoom;
            ApplyRoomCamera(targetRoom);
            if (audioFx != null) audioFx.SetRoom(targetRoom);
            portalCooldown = Time.time + 2.4f;
            yield return new WaitForSecondsRealtime(0.12f);
            t = 0f;
            float fadeIn = 0.68f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / fadeIn);
                ui.SetTransition(1f - p * p * (3f - 2f * p), title, sub, accent);
                yield return null;
            }
            ui.SetTransition(0f, title, sub, accent);
            transitioning = false;
            ui.ShowHud(true);
            LockCursor();
            RefreshEverything(false);
            UpdateObjective();
            if (toMarket)
                ui.ShowToast("已抵达霓虹集市  ·  7 家配件商店已开放，走近柜台按 E 选购", UITheme.Pink, 3.1f);
            else
                ui.ShowToast("已返回星隙工坊  ·  配件已摆在右侧待装台，走近后对准配件点击左键 / E 拿起，再走到机箱旁装入", UITheme.Cyan, 4.0f);
        }

        private void UpdateObjective()
        {
            if (ui == null) return;
            // PRD FR-16: the staging bench breathes on the part the current step asks for.
            if (studio != null && studio.partsBench != null)
            {
                PartCategory? benchTarget = null;
                if (!GameState.Powered && CurrentRoom == "studio" && !BuildFlow.Complete && !BuildFlow.Current.isPost
                    && dragController != null && !dragController.IsHoldingPart && !dragController.IsCarryingPanel)
                {
                    PartCategory stepCat = BuildFlow.Current.category;
                    if (GameState.HasSelection(stepCat) && !GameState.IsInstalled(stepCat) && !AssemblyActions.IsSeatedPending(stepCat)) benchTarget = stepCat;
                }
                studio.partsBench.SetTarget(benchTarget);
            }
            int selected = GameState.SelectedCount;
            int installed = GameState.InstalledCount;
            if (GameState.Powered)
            {
                bool starting = poweredAt >= 0f && Time.time - poweredAt < 2.45f;
                if (starting)
                {
                    ui.SetObjective("主机已通电 · Orbital OS 正在启动",
                        "屏幕正在显示 POST → 启动标志 → 欢迎 → 桌面  ·  已保持第一人称控制，可直接走到左侧双屏前查看",
                        null, UITheme.Cyan);
                }
                else
                {
                    ui.SetObjective("装机完成 · SYSTEM ONLINE", "POST 自检通过，桌面已经显示  ·  可继续自由走动 / 环顾，或按 F2 重新开始", null, UITheme.Good);
                }
                return;
            }
            if (CurrentRoom == "studio")
            {
                if (dragController != null && dragController.IsHoldingPart && dragController.HeldCategory.HasValue)
                {
                    PartCategory cat = dragController.HeldCategory.Value;
                    PartSpec spec = GameState.GetSelected(cat);
                    string blockReason;
                    string orderReason;
                    BuildStepDef step = BuildFlow.Current;
                    if (studio.caseController.IsSidePanelBlocking)
                    {
                        ui.SetObjective("先取下机箱侧板 · 手中 " + spec.shortName,
                            "把准星移到机箱侧面的玻璃侧板，按 E 把它取下来，再对准插槽装入",
                            studio.caseController.GetBayMarkerWorld(cat), UITheme.Amber);
                    }
                    else if (!BuildFlow.CheckOrder(cat, out orderReason))
                    {
                        ui.SetObjective("顺序不对 · 手中 " + spec.shortName,
                            orderReason + "  ·  当前目标是「" + step.title + "」",
                            step.isPost ? studio.caseController.PowerButtonWorld : studio.caseController.GetBayMarkerWorld(step.category), UITheme.Amber);
                    }
                    else if (!GameState.CanInstallPart(cat, out blockReason))
                    {
                        ui.SetObjective("暂时装不进去 · 手中 " + spec.shortName,
                            blockReason + "  ·  按 H 可以查看当前步骤的原理",
                            studio.caseController.GetBayMarkerWorld(PartCategory.Motherboard), UITheme.Cyan);
                    }
                    else if (!AssemblyActions.PreSatisfied(cat))
                    {
                        SubActionDef needPre = AssemblyActions.CurrentPre(cat);
                        ui.SetObjective("先完成子动作 · " + (needPre != null ? needPre.label : "准备工作"),
                            (needPre != null ? needPre.hint : "先完成插槽上的准备工作") + "  ·  也可以再点击左键把零件放回待装台",
                            needPre != null ? studio.caseController.GetActionWorld(needPre.anchor) : studio.caseController.GetBayMarkerWorld(cat), UITheme.Amber);
                    }
                    else if (!dragController.HeldDirectionAligned)
                    {
                        ui.SetObjective("先对准方向 · 手中 " + spec.shortName,
                            "按 R 旋转零件，让防呆缺口 / 三角标记对齐插槽（角度容差 ±" + Mathf.RoundToInt(BuildFlow.AngleToleranceFor(cat)) + "°）",
                            studio.caseController.GetBayMarkerWorld(cat), UITheme.Amber);
                    }
                    else
                    {
                        ui.SetObjective("步骤 " + (step.index + 1) + "/8 · 把 " + spec.shortName + " 装进机箱",
                            "已装入 " + installed + " / " + GameState.RequiredItems + "  ·  走到主机旁，将准星对准 " + Catalog.CategoryName(cat) + " 发光靶心，再点击左键 / 按 E",
                            studio.caseController.GetBayMarkerWorld(cat), Color.Lerp(Catalog.CategoryColor(cat), Color.white, 0.18f));
                    }
                }
                else if (selected < Catalog.Categories.Length)
                {
                    string main = selected == 0 ? "前往霓虹集市" : "继续选齐 7 类配件";
                    string hint = "已选 " + selected + " / " + Catalog.Categories.Length + "  ·  还需 " + (Catalog.Categories.Length - selected) + " 类配件  ·  转身穿过传送门";
                    ui.SetObjective(main, hint, new Vector3(0f, 1.64f, -4.18f), UITheme.Pink);
                }
                else if (!BuildFlow.Complete)
                {
                    BuildStepDef step = BuildFlow.Current;
                    if (step.isPost)
                    {
                        ui.SetObjective("步骤 8/8 · 开机自检 POST",
                            "8 / 8 硬件与 24-pin / 8-pin 供电都已接通  ·  对准红色实体电源键，点击左键 / 按 E 开机",
                            studio.caseController.PowerButtonWorld, new Color(1f, 0.30f, 0.42f));
                    }
                    else if (step.category == PartCategory.PSU && GameState.IsInstalled(PartCategory.PSU))
                    {
                        bool atx = !GameState.Atx24Connected;
                        string cable = atx ? "24-pin 主板供电线" : "8-pin CPU 供电线";
                        int remainingCables = (GameState.Atx24Connected ? 0 : 1) + (GameState.Eps8Connected ? 0 : 1);
                        ui.SetObjective("步骤 7/8 · 连接 " + cable,
                            "电源已入位  ·  还差 " + remainingCables + " 根供电线  ·  把准星对准对应发光接头，点击左键 / 按 E",
                            studio.caseController.GetPowerCableWorld(atx), atx ? UITheme.Cyan : UITheme.Amber);
                    }
                    else if (AssemblyActions.IsSeatedPending(step.category) && AssemblyActions.CurrentPost(step.category) != null)
                    {
                        SubActionDef post = AssemblyActions.CurrentPost(step.category);
                        ui.SetObjective("步骤 " + (step.index + 1) + "/8 · " + post.label,
                            "零件已放到位  ·  " + post.hint + "  ·  " + (AssemblyActions.ProgressTag(step.category) ?? ""),
                            studio.caseController.GetActionWorld(post.anchor), Catalog.CategoryColor(step.category));
                    }
                    else if (AssemblyActions.CurrentPre(step.category) != null)
                    {
                        SubActionDef pre = AssemblyActions.CurrentPre(step.category);
                        PartSpec preSpec = GameState.GetSelected(step.category);
                        string pname = preSpec != null ? preSpec.shortName : Catalog.CategoryName(step.category);
                        ui.SetObjective("步骤 " + (step.index + 1) + "/8 · " + pre.label,
                            pre.hint + "  ·  完成后到右侧配件台拿起 " + pname + " 装入",
                            studio.caseController.GetActionWorld(pre.anchor), Catalog.CategoryColor(step.category));
                    }
                    else
                    {
                        PartSpec nextSpec = GameState.GetSelected(step.category);
                        string name = nextSpec != null ? nextSpec.shortName : Catalog.CategoryName(step.category);
                        string hint = step.action;
                        if (step.category == PartCategory.RAM && GameState.RamSticks > 0)
                            hint = "A2 已经插好一条  ·  再拿一条内存插进 B2，缺口对齐后两端压到咔哒";
                        else if (AssemblyActions.HasAnyPre(step.category) && AssemblyActions.PreSatisfied(step.category))
                            hint = "准备工作已就绪  ·  从配件台拿起后对准靶心，缺口 / 三角标记对齐再放入";
                        ui.SetObjective("步骤 " + (step.index + 1) + "/8 · " + step.title,
                            "已装入 " + installed + " / " + GameState.RequiredItems + "  ·  从右侧配件台拿起 " + name + "  ·  " + hint,
                            studio.partsBench.GetItemModelWorldPosition(step.category), Catalog.CategoryColor(step.category));
                    }
                }
                else
                {
                    ui.SetObjective("装机完成 · SYSTEM ONLINE",
                        "POST 自检通过  ·  按 F2 可以重新开始一局", null, UITheme.Good);
                }
            }
            else
            {
                if (selected < Catalog.Categories.Length)
                {
                    Interactable nearest = null;
                    float best = float.MaxValue;
                    Vector3 p = player != null ? player.transform.position : Vector3.zero;
                    for (int i = 0; i < Interactables.Count; i++)
                    {
                        var it = Interactables[i];
                        if (it == null || it.kind != InteractionKind.Shop || GameState.HasSelection(it.category)) continue;
                        if (!it.gameObject.activeInHierarchy) continue;
                        float d = (it.FocusPoint - p).sqrMagnitude;
                        if (d < best) { best = d; nearest = it; }
                    }
                    if (nearest != null)
                    {
                        Color accent = Catalog.CategoryColor(nearest.category);
                        ui.SetObjective("探索霓虹集市", "已选 " + selected + " / " + Catalog.Categories.Length + "  ·  按导航箭头找到最近的空位：" + Catalog.CategoryName(nearest.category) + "商店", nearest.FocusPoint, accent);
                    }
                    else
                    {
                        ui.SetObjective("探索霓虹集市", "已选 " + selected + " / " + Catalog.Categories.Length + "  ·  走近任意商店柜台按 E 选购", null, UITheme.Pink);
                    }
                }
                else
                {
                    ui.SetObjective("返回传送门 · 回工坊装机", "7 / 7 配件已选齐  ·  转身返回传送门，回到星隙工坊", new Vector3(0f, 1.64f, MarketWorld.OffsetZ - 8.20f), UITheme.Pink);
                }
            }
        }
    }
}
