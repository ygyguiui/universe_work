using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// First-person, VR-hand style assembly. The mouse locks the player's view like a controller:
    /// aim at a staged part and click to grip it, walk over to the chassis with WASD while it floats in your hand,
    /// then line the centre reticle up with the glowing bay and click to seat it. No modal and no one-click installer.
    /// </summary>
    public class AssemblyDragController : MonoBehaviour
    {
        private CyberForgeApp app;
        private Camera cam;
        private CaseController caseController;
        private PartsBenchController bench;
        private GameUI ui;

        private PartCategory? held;
        private GameObject heldRoot;
        private GameObject heldLight;
        /// <summary>PRD FR-03 / FR-08: the in-hand roll of the part, in 90° clicks, used for orientation validation.</summary>
        private float heldSpin;
        private PartCategory? hoveredBenchCategory;
        private bool aimedAtCorrectBay;
        private bool closeEnoughToCase;
        private Transform heldPanel;

        private float BenchPickRange = 2.50f;
        private float BayInsertRange = 2.50f;

        public bool IsHoldingPart { get { return held.HasValue && heldRoot != null; } }
        public bool IsCarryingPanel { get { return heldPanel != null; } }
        public PartCategory? HeldCategory { get { return held; } }
        /// <summary>Bench part under the crosshair while nothing is carried (drives the PRD FR-17 info card).</summary>
        public PartCategory? HoveredBenchCategory { get { return hoveredBenchCategory; } }
        /// <summary>PRD FR-08: true while the carried part's keying notch lines up with the socket.</summary>
        public bool HeldDirectionAligned { get { return DirectionAligned; } }
        public float HeldSpin { get { return heldSpin; } }
        /// <summary>Editor-QA only: rotate the carried part without going through keyboard input.</summary>
        public void QaRotateHeld(float degrees)
        {
            heldSpin = Mathf.Repeat(heldSpin + degrees, 360f);
            if (app != null) app.NotifyAssemblyStateChanged();
        }
        public void QaSeatHeld() { if (held.HasValue) TrySeatHeldPart(); }

        public void Initialize(CyberForgeApp application, Camera camera, CaseController rig, PartsBenchController stagingBench, GameUI gameUi)
        {
            app = application;
            cam = camera;
            caseController = rig;
            bench = stagingBench;
            ui = gameUi;
        }

        // Unified aim: the VR controller ray while it is tracked, otherwise the desktop camera ray.
        private Ray AimRay { get { return app != null && app.Player != null ? app.Player.AimRay : new Ray(cam.transform.position, cam.transform.forward); } }
        private bool UsingControllerRay { get { return app != null && app.Player != null && app.Player.UsingControllerRay; } }
        private Vector3 AimOrigin { get { return AimRay.origin; } }

        private bool TryGetVrHandPose(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return app != null && app.Vr != null && app.Vr.IsVrActive && app.Vr.TryGetHandPose(out position, out rotation);
        }

        private bool VrActive { get { return app != null && app.Vr != null && app.Vr.IsVrActive; } }

        // VR hand-held presentation: the installed-scale motherboard is ~0.6 m across; held at arm's length it would
        // fill the whole view. Only the carried preview is shrunk, seated parts still use the full install scale.
        private static float VrHeldScale(PartCategory cat)
        {
            switch (cat)
            {
                case PartCategory.Motherboard: return 0.52f;
                case PartCategory.GPU: return 0.72f;
                case PartCategory.PSU: return 0.82f;
                case PartCategory.Cooler: return 0.86f;
                default: return 1f;
            }
        }

        /// <summary>Large parts in VR are held in a view-slot at the lower right (camera-relative, like the desktop pose)
        /// instead of riding the controller, so they neither cover the view nor block the aiming ray at the bay.</summary>
        private static bool VrUsesViewSlot(PartCategory cat)
        {
            return cat == PartCategory.Motherboard || cat == PartCategory.GPU || cat == PartCategory.PSU || cat == PartCategory.Cooler;
        }

        public void ResetInteraction()
        {
            if (heldRoot != null) Destroy(heldRoot);
            heldRoot = null;
            if (heldLight != null) Destroy(heldLight);
            heldLight = null;
            held = null;
            heldSpin = 0f;
            PutPanelBack();
            hoveredBenchCategory = null;
            aimedAtCorrectBay = false;
            closeEnoughToCase = false;
            if (bench != null)
            {
                bench.ClearAllPicks();
                bench.SetHover(null);
                bench.SetInteractionEnabled(false);
            }
            if (caseController != null) caseController.SetAssemblyVisuals(false, -1, -1, false);
            if (ui != null) ui.SetCarryPrompt(false, "", "", Color.white);
        }

        private void OnDisable()
        {
            PutPanelBack();
            if (bench != null)
            {
                bench.ClearAllPicks();
                bench.SetHover(null);
                bench.SetInteractionEnabled(false);
            }
            if (caseController != null) caseController.SetAssemblyVisuals(false, -1, -1, false);
            if (ui != null) ui.SetCarryPrompt(false, "", "", Color.white);
        }

        private void Update()
        {
            if (app == null || cam == null) return;
            if (!app.PlayerInputEnabled || app.CurrentRoom != "studio")
            {
                if (held.HasValue || heldRoot != null || heldPanel != null) ResetInteraction();
                else
                {
                    if (bench != null) { bench.SetHover(null); bench.SetInteractionEnabled(false); }
                    if (caseController != null) caseController.SetAssemblyVisuals(false, -1, -1, false);
                    if (ui != null) ui.SetCarryPrompt(false, "", "", Color.white);
                }
                return;
            }

            if (GameState.Powered) { if (ui != null) ui.SetCarryPrompt(false, "", "", Color.white); return; }

            if (heldPanel != null)
            {
                // Carrying the tempered glass cover: clip it back on the chassis, or set it down wherever you aim.
                UpdateHeldPanelInHand();
                bench.SetInteractionEnabled(false);
                bench.SetHover(null);
                caseController.SetAssemblyVisuals(false, -1, -1, false);
                float dist = Vector3.Distance(cam.transform.position, caseController.SidePanelAttachWorld);
                Vector3 dropPos;
                Quaternion dropRot;
                if (dist <= BayInsertRange && AimAtPanelMount())
                    ui.SetCarryPrompt(true, "装回侧板", "点击左键 / 按 E，把侧板扣回机箱", UITheme.Good);
                else if (EvaluatePanelDrop(out dropPos, out dropRot))
                    ui.SetCarryPrompt(true, "放下侧板", "点击左键 / 按 E，把侧板立在准星指向的位置", UITheme.Cyan);
                else
                    ui.SetCarryPrompt(true, "手中：机箱侧板", "走到机箱旁装回，或对着桌面 / 地面点击放下", UITheme.Cyan);
                return;
            }

            if (held.HasValue)
            {
                bench.SetInteractionEnabled(false);
                HandleHeldRotation();
                UpdateHeldInHand();
                bool bayAligned;
                EvaluateBayAim(out bayAligned, out closeEnoughToCase);
                string blockReason = null;
                string orderReason = null;
                bool orderOk = BuildFlow.CheckOrder(held.Value, out orderReason);
                bool prerequisiteOk = orderOk && GameState.CanInstallPart(held.Value, out blockReason);
                bool panelBlocking = caseController.IsSidePanelBlocking;
                bool directionOk = DirectionAligned;
                bool preOk = AssemblyActions.PreSatisfied(held.Value);
                SubActionDef needPre = AssemblyActions.CurrentPre(held.Value);
                bool readyToSeat = bayAligned && prerequisiteOk && !panelBlocking && directionOk && preOk;
                aimedAtCorrectBay = readyToSeat;
                caseController.SetAssemblyVisuals(true, (int)held.Value, bayAligned ? (int)held.Value : -1, readyToSeat);
                if (readyToSeat) ShowCarryPrompt(true, true);
                else if (bayAligned && closeEnoughToCase && !directionOk)
                    ui.SetCarryPrompt(true, "方向不对 · " + GameState.GetSelected(held.Value).shortName + " · 按 R 旋转",
                        DirectionBlockMessage(held.Value) + "  ·  对准后点击左键 / 按 E 装入", UITheme.Amber);
                else if (bayAligned && closeEnoughToCase && panelBlocking)
                    ui.SetCarryPrompt(true, "侧板还没取下 · " + GameState.GetSelected(held.Value).shortName,
                        "把准星移到机箱侧面的玻璃侧板，按 E 取下后再装入  ·  再次点击左键可放回", UITheme.Amber);
                else if (bayAligned && closeEnoughToCase && !preOk && needPre != null)
                    ui.SetCarryPrompt(true, "还差一步 · " + needPre.label,
                        needPre.hint + "  ·  手中零件可再次点击左键 / 按 E 放回待装台", UITheme.Amber);
                else if (bayAligned && closeEnoughToCase && !prerequisiteOk)
                    ui.SetCarryPrompt(true, "还装不进去 · " + GameState.GetSelected(held.Value).shortName + " · 再次点击左键放回",
                        (orderOk ? blockReason : orderReason) + "  ·  按 H 查看当前步骤", UITheme.Amber);
                else ShowHeldReturnPrompt(held.Value);
                return;
            }

            // No part in hand: offer bench pick-up when the crosshair touches a staged component.
            aimedAtCorrectBay = false;
            closeEnoughToCase = false;
            caseController.SetAssemblyVisuals(false, -1, -1, false);
            if (GameState.SelectedCount == 0 || GameState.AllHardwareInstalled || AssemblyActions.AnySeatedPending())
            {
                bench.SetHover(null);
                bench.SetInteractionEnabled(false);
                ui.SetCarryPrompt(false, "", "", Color.white);
                return;
            }
            bool allowPick = true;
            bench.SetInteractionEnabled(allowPick);
            PartCategory aimed;
            float distance;
            bool hitsBench = EvaluateBenchAim(out aimed, out distance);
            if (hitsBench)
            {
                PartSpec spec = GameState.GetSelected(aimed);
                Color accent = Catalog.CategoryColor(aimed);
                if (distance <= BenchPickRange)
                {
                    hoveredBenchCategory = aimed;
                    bench.SetHover(aimed);
                    ui.SetCarryPrompt(true, "拿起  ·  " + spec.name,
                        "在配件台前选中了 " + Catalog.CategoryName(aimed) + "  ·  点击左键或按 E 拿在手里", accent);
                }
                else
                {
                    hoveredBenchCategory = null;
                    bench.SetHover(null);
                    ui.SetCarryPrompt(true, "配件台还有 " + (distance - BenchPickRange).ToString("0.0") + " m",
                        "准星已看见 " + spec.shortName + "  ·  再走近一步，就能把它拿起来", UITheme.Amber);
                }
            }
            else
            {
                hoveredBenchCategory = null;
                bench.SetHover(null);
                ui.SetCarryPrompt(false, "", "", Color.white);
            }
        }

        private bool EvaluateBenchAim(out PartCategory cat, out float eyeDistance)
        {
            cat = default(PartCategory);
            eyeDistance = 0f;
            Ray ray = AimRay;
            RaycastHit[] hits = Physics.RaycastAll(ray, 8f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                // Standing right against the bench puts the camera inside the player's own capsule; skip it so
                // close-range pick-ups still reach the part behind it.
                if (app != null && app.PlayerTransform != null && hit.collider.transform.IsChildOf(app.PlayerTransform)) continue;
                BenchPartTag tag = hit.collider.GetComponent<BenchPartTag>();
                if (tag == null) return false;
                if (!GameState.HasSelection(tag.category) || GameState.IsInstalled(tag.category)) return false;
                cat = tag.category;
                eyeDistance = Vector3.Distance(ray.origin, hit.point);
                return true;
            }
            return false;
        }

        /// <summary>Called by PlayerController for E / captured left-click before normal Interactable handling.</summary>
        public bool HandlePrimaryInput()
        {
            if (app == null || !app.PlayerInputEnabled || app.CurrentRoom != "studio") return false;
            if (heldPanel != null)
            {
                ResolvePanelAction();
                return true;
            }
            if (held.HasValue)
            {
                // Second click is a real take/drop toggle. If the reticle is already on the valid bay, seat it;
                // otherwise return it to its original staging slot instead of leaving it stuck in-hand.
                bool bayAligned;
                bool bayNear;
                EvaluateBayAim(out bayAligned, out bayNear);
                // Any click while the reticle is on the bay is a seat attempt, so the flow can report the exact
                // reason (方向反 / 顺序错 / 插错槽) instead of silently dumping the part back on the bench.
                if (bayAligned && bayNear) TrySeatHeldPart();
                else ReturnHeldPartToBench(null);
                return true;
            }
            Interactable focus = app.FocusTarget;
            if (focus != null && focus.kind == InteractionKind.SidePanel)
            {
                HandleSidePanelInput();
                return true;
            }
            PartCategory aimed;
            float distance;
            if (!EvaluateBenchAim(out aimed, out distance)) return false;
            PartSpec spec = GameState.GetSelected(aimed);
            if (distance > BenchPickRange)
            {
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("再走近一点  ·  距离配件台还有 " + (distance - BenchPickRange + 0.25f).ToString("0.0") + " m", UITheme.Amber, 1.8f);
                return true;
            }
            BeginPickup(aimed);
            return true;
        }

        /// <summary>E on the chassis side panel: lift it into your hand, or pick it back up from wherever it rests.</summary>
        public void HandleSidePanelInput()
        {
            if (app == null || !app.PlayerInputEnabled || app.CurrentRoom != "studio") return;
            if (heldPanel != null) { ResolvePanelAction(); return; }
            if (held.HasValue)
            {
                ui.ShowToast("手里还拿着配件  ·  先把它装好或放回待装台，再动侧板", UITheme.Amber, 2f);
                return;
            }
            if (caseController.IsSidePanelOff) { BeginPanelPickup(); return; }
            if (!caseController.DetachSidePanel()) return;
            Transform panel = caseController.GrabSidePanel();
            if (panel != null) HoldPanelInHand(panel);
            if (app.AudioFx != null) app.AudioFx.Click();
            ui.ShowToast("取下侧板  ·  可放到桌面或地上，装好配件后再拿回来合上", UITheme.Cyan, 2.5f);
        }

        /// <summary>Grips the detached cover from wherever it rests and floats it in hand, like the staged parts.</summary>
        private bool BeginPanelPickup()
        {
            if (caseController == null || heldPanel != null || held.HasValue) return false;
            Transform parked = caseController.SidePanelRoot;
            if (parked == null) return false;
            if (Vector3.Distance(AimOrigin, parked.position) > BenchPickRange)
            {
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("再走近一点  ·  走到侧板旁边才能把它拿起来", UITheme.Amber, 1.9f);
                return true;
            }
            Transform panel = caseController.GrabSidePanel();
            if (panel == null) return false;
            HoldPanelInHand(panel);
            if (app.AudioFx != null) app.AudioFx.Click();
            ui.ShowToast("拿起侧板  ·  走到机箱旁装回，或找个地方放下", UITheme.Cyan, 2.2f);
            return true;
        }

        private void HoldPanelInHand(Transform panel)
        {
            heldPanel = panel;
            panel.SetParent(cam.transform, true);
            panel.localScale = Vector3.one * PanelHandScale;
            panel.localPosition = new Vector3(0.52f, -0.42f, 0.78f);
            panel.localRotation = Quaternion.Euler(-2f, 132f, -8f);
            UpdateHeldPanelInHand();
            hoveredBenchCategory = null;
            bench.SetHover(null);
            bench.SetInteractionEnabled(false);
        }

        /// <summary>VR: the carried cover rides with the right controller instead of staying glued to the head.</summary>
        private void UpdateHeldPanelInHand()
        {
            if (heldPanel == null) return;
            Vector3 handPos;
            Quaternion handRot;
            if (!TryGetVrHandPose(out handPos, out handRot)) return;
            heldPanel.position = handPos + handRot * new Vector3(0f, 0.10f, 0.22f);
            heldPanel.rotation = cam.transform.rotation * Quaternion.Euler(-2f, 132f, -8f);
        }

        /// <summary>One input for the carried cover: clip it back on the chassis, or set it down on the aimed surface.</summary>
        private void ResolvePanelAction()
        {
            if (heldPanel == null) return;
            bool nearCase = Vector3.Distance(AimOrigin, caseController.SidePanelAttachWorld) <= BayInsertRange;
            if (nearCase && AimAtPanelMount()) { AttachHeldPanel(); return; }
            Vector3 pos;
            Quaternion rot;
            if (EvaluatePanelDrop(out pos, out rot)) { PlaceHeldPanel(pos, rot); return; }
            if (app.AudioFx != null) app.AudioFx.Error();
            ui.ShowToast(nearCase
                ? "把准星对准机箱侧面装回去，或对着桌面 / 地面点击把侧板放下"
                : "对着桌面或地面，点击左键把侧板放下  ·  配件台上不能放", UITheme.Amber, 2.3f);
        }

        private void AttachHeldPanel()
        {
            caseController.AttachSidePanel(heldPanel);
            heldPanel = null;
            if (app.AudioFx != null) app.AudioFx.Install();
            ui.ShowToast("侧板已装回  ·  机箱重新封闭", UITheme.Cyan, 2.2f);
            ui.SetCarryPrompt(false, "", "", Color.white);
        }

        /// <summary>Sets the cover down upright on the surface under the reticle, so it can be grabbed again later.</summary>
        private void PlaceHeldPanel(Vector3 pos, Quaternion rot)
        {
            caseController.PlaceSidePanel(heldPanel, pos, rot);
            heldPanel = null;
            if (app.AudioFx != null) app.AudioFx.Click();
            ui.ShowToast("侧板已放下  ·  之后对着它按 E 就能重新拿起来", UITheme.Cyan, 2.4f);
            ui.SetCarryPrompt(false, "", "", Color.white);
        }

        /// <summary>Picks the spot where the cover gets set down: whatever the reticle is over, else the floor a step ahead.</summary>
        private bool EvaluatePanelDrop(out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            if (heldPanel == null) return false;
            Ray ray = AimRay;
            Vector3 target = ray.origin + ray.direction * 1.1f;
            bool found = false;
            RaycastHit[] hits = Physics.RaycastAll(ray, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Transform caseRoot = caseController.CaseTransform;
            foreach (RaycastHit hit in hits)
            {
                Transform t = hit.collider.transform;
                if (t == cam.transform || t.IsChildOf(cam.transform)) continue; // the cover in hand
                if (t == caseRoot || t.IsChildOf(caseRoot)) return false;       // reticle is on the chassis: hang it back
                if (bench != null && t.IsChildOf(bench.transform)) return false; // never bury staged parts under the glass
                if (hit.point.y > 1.15f) continue;
                target = hit.point;
                found = true;
                break;
            }
            if (!found)
            {
                // Nothing solid under the reticle: set it on the deck a step in front of the player.
                Vector3 flat = ray.direction;
                flat.y = 0f;
                if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
                target = ray.origin + flat.normalized * 1.1f;
                target.y = 0f;
            }
            Vector3 toward = cam.transform.position - target;
            toward.y = 0f;
            if (toward.sqrMagnitude < 0.01f) toward = -cam.transform.forward;
            // Local +X is the panel normal, so this keeps the glass face turned towards the player.
            rot = Quaternion.LookRotation(toward.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, -8f);
            pos = target + Vector3.up * 0.205f + toward.normalized * 0.03f;
            return true;
        }

        /// <summary>Safety net for room changes / resets: never leave the cover floating in the player's hand.</summary>
        private void PutPanelBack()
        {
            if (heldPanel == null) return;
            if (caseController != null) caseController.AttachSidePanel(heldPanel);
            heldPanel = null;
        }

        private const float PanelHandScale = 0.75f;

        /// <summary>The reticle has to be sitting on the chassis side, otherwise the click means "put it down here".</summary>
        private bool AimAtPanelMount()
        {
            Ray aim = AimRay;
            Vector3 attach = caseController.SidePanelAttachWorld;
            Vector3 toPanel = attach - aim.origin;
            float dist = toPanel.magnitude;
            if (dist > BayInsertRange) return false;
            if (UsingControllerRay)
            {
                if (dist < 0.08f) return true;
                return Vector3.Angle(aim.direction, toPanel / dist) <= 12f;
            }
            Vector3 sp = cam.WorldToScreenPoint(attach);
            if (sp.z <= 0.05f) return false;
            float dx = sp.x - Screen.width * 0.5f;
            float dy = sp.y - Screen.height * 0.5f;
            float r = Mathf.Min(Screen.width, Screen.height) * 0.13f;
            return dx * dx + dy * dy <= r * r;
        }

        private void BeginPickup(PartCategory category)
        {
            int tier = GameState.GetSelectedIndex(category);
            if (tier < 0) return;
            held = category;
            hoveredBenchCategory = null;
            bench.SetHover(null);
            bench.SetPicked(category, true);
            bench.SetInteractionEnabled(false);

            heldRoot = HardwareModels.InstantiateHardware(category, tier, cam.transform);
            if (heldRoot == null)
            {
                held = null;
                bench.SetPicked(category, false);
                return;
            }
            heldRoot.name = "Hand-held Hardware // " + category + " // " + heldRoot.name;
            // Same steel tone as the installed board: the near-white imported armour would otherwise clip under the hand fill light.
            if (category == PartCategory.Motherboard) CaseController.ToneDownBrightSurfaces(heldRoot.transform, 0.42f);
            heldRoot.transform.localScale = caseController.GetInstallScaleVector(category) * (VrActive ? VrHeldScale(category) : 1f);
            // Directional parts start mis-aligned on purpose: the player has to rotate them (R) before they can seat.
            heldSpin = BuildFlow.IsDirectional(category) ? (float)(Random.Range(1, 4) * 90) : 0f;
            Vector3 localPos;
            Vector3 localEuler;
            HoldPose(category, out localPos, out localEuler);
            heldRoot.transform.localPosition = localPos;
            heldRoot.transform.localRotation = Quaternion.Euler(localEuler);
            var dyn = heldRoot.GetComponent<HardwareDynamic>();
            if (dyn == null) dyn = heldRoot.AddComponent<HardwareDynamic>();
            dyn.allowSpin = false;
            dyn.pulseEmissive = false;
            dyn.powerRiseSpeed = 4.5f;
            dyn.targetPower = 0.80f;
            dyn.power = 0.30f;
            dyn.spinLevel = 0f;

            // A tiny camera-attached fill so the held face reads clearly in the dim studio.
            heldLight = new GameObject("Held Hardware Fill Light");
            heldLight.transform.SetParent(cam.transform, false);
            heldLight.transform.localPosition = new Vector3(0.16f, 0.02f, 0.32f);
            var light = heldLight.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.84f, 0.93f, 1f);
            light.intensity = 1.15f;
            light.range = 1.65f;
            light.shadows = LightShadows.None;

            if (app.AudioFx != null) app.AudioFx.Click();
            app.NotifyAssemblyStateChanged();
        }

        private static void HoldPose(PartCategory category, out Vector3 pos, out Vector3 euler)
        {
            switch (category)
            {
                case PartCategory.CPU:
                    pos = new Vector3(0.265f, -0.185f, 0.49f); euler = new Vector3(10f, 164f, -8f); break;
                case PartCategory.GPU:
                    pos = new Vector3(0.300f, -0.165f, 0.83f); euler = new Vector3(8f, 158f, -6f); break;
                case PartCategory.RAM:
                    pos = new Vector3(0.255f, -0.105f, 0.52f); euler = new Vector3(8f, 160f, -12f); break;
                case PartCategory.Storage:
                    pos = new Vector3(0.260f, -0.175f, 0.49f); euler = new Vector3(8f, 162f, -8f); break;
                case PartCategory.Cooler:
                    pos = new Vector3(0.285f, -0.205f, 0.62f); euler = new Vector3(10f, 160f, -8f); break;
                case PartCategory.PSU:
                    pos = new Vector3(0.300f, -0.245f, 0.86f); euler = new Vector3(6f, 158f, -4f); break;
                default:
                    pos = new Vector3(0.255f, -0.205f, 1.02f); euler = new Vector3(5f, 158f, -5f); break;
            }
        }

        private void UpdateHeldInHand()
        {
            if (heldRoot == null || !held.HasValue) return;
            Vector3 basePos;
            Vector3 euler;
            HoldPose(held.Value, out basePos, out euler);
            float t = Time.unscaledTime;
            // Gentle breathing sway: enough to feel alive without fighting the player's aim.
            Vector3 swayPos = basePos + new Vector3(Mathf.Sin(t * 1.65f) * 0.0065f, Mathf.Cos(t * 1.33f) * 0.0060f, 0f);
            Quaternion sway = Quaternion.Euler(euler + new Vector3(Mathf.Sin(t * 1.15f) * 1.8f, Mathf.Sin(t * 0.92f) * 2.4f, Mathf.Cos(t * 1.08f) * 1.6f));
            Quaternion spin = Quaternion.Euler(0f, 0f, heldSpin);
            Vector3 handPos;
            Quaternion handRot;
            if (TryGetVrHandPose(out handPos, out handRot) && !VrUsesViewSlot(held.Value))
            {
                // VR small parts ride just above the controller so they travel with your hand; their readable
                // orientation stays camera-facing and the 90° roll stays on grip / A so aiming never jitters with
                // wrist roll. Large parts fall through to the camera-relative view-slot pose below.
                Vector3 wrist = handRot * new Vector3(0f, 0.05f, 0.16f);
                heldRoot.transform.position = handPos + wrist;
                heldRoot.transform.rotation = cam.transform.rotation * sway * spin;
                return;
            }
            // Camera-relative slot (desktop hold pose, also used for large parts in VR): lower right, well ahead of
            // the eyes, leaving the centre of the view and the aiming reticle clear.
            heldRoot.transform.localPosition = swayPos;
            heldRoot.transform.localRotation = sway * spin;
        }

        /// <summary>PRD FR-03: R rotates the carried part in 90° clicks until the keying notch lines up.</summary>
        private void HandleHeldRotation()
        {
            if (!Input.GetKeyDown(KeyCode.R)) return;
            heldSpin = Mathf.Repeat(heldSpin + 90f, 360f);
            if (app.AudioFx != null) app.AudioFx.Click();
            // Keep the objective card and carry prompt in sync the moment the notch lines up.
            app.NotifyAssemblyStateChanged();
        }

        private bool DirectionAligned
        {
            get
            {
                if (!held.HasValue) return true;
                PartCategory cat = held.Value;
                if (!BuildFlow.IsDirectional(cat)) return true;
                return Mathf.Abs(Mathf.DeltaAngle(0f, heldSpin)) <= BuildFlow.AngleToleranceFor(cat);
            }
        }

        private string DirectionBlockMessage(PartCategory cat)
        {
            float angle = Mathf.Abs(Mathf.DeltaAngle(0f, heldSpin));
            if (angle >= 165f) return "装反了（旋转了 180°）· 按 R 让防呆缺口 / 三角标记朝正确方向";
            return "方向偏了 " + Mathf.RoundToInt(angle) + "°（容差 ±" + Mathf.RoundToInt(BuildFlow.AngleToleranceFor(cat)) + "°）· 按 R 继续旋转";
        }

        /// <summary>Screen-space hint that the reticle is over a different bay than the part in hand.</summary>
        private bool TryFindWrongBay(out PartCategory other)
        {
            other = default(PartCategory);
            if (!held.HasValue) return false;
            if (Vector3.Distance(AimOrigin, caseController.InteriorWorld) > BayInsertRange) return false;
            if (UsingControllerRay)
            {
                Ray aim = AimRay;
                float bestAngle = 7.5f;
                bool foundVr = false;
                for (int i = 0; i < Catalog.Categories.Length; i++)
                {
                    PartCategory cat = Catalog.Categories[i];
                    if (cat == held.Value) continue;
                    Vector3 to = caseController.GetBayMarkerWorld(cat) - aim.origin;
                    float d = to.magnitude;
                    if (d < 0.05f) continue;
                    float angle = Vector3.Angle(aim.direction, to / d);
                    if (angle > bestAngle) continue;
                    bestAngle = angle;
                    other = cat;
                    foundVr = true;
                }
                return foundVr;
            }
            float best = float.MaxValue;
            bool found = false;
            float radius = Mathf.Min(Screen.width, Screen.height) * 0.105f;
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                if (cat == held.Value) continue;
                Vector3 sp = cam.WorldToScreenPoint(caseController.GetBayMarkerWorld(cat));
                if (sp.z <= 0.05f) continue;
                float dx = sp.x - Screen.width * 0.5f;
                float dy = sp.y - Screen.height * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > radius) continue;
                if (d < best) { best = d; other = cat; found = true; }
            }
            return found;
        }

        private void EvaluateBayAim(out bool aligned, out bool near)
        {
            aligned = false;
            near = false;
            if (!held.HasValue) return;
            PartCategory cat = held.Value;
            Vector3 marker = caseController.GetBayMarkerWorld(cat);
            Ray aim = AimRay;
            float originDistance = Vector3.Distance(aim.origin, caseController.InteriorWorld);
            near = originDistance <= BayInsertRange;
            if (!near) return;
            float tol = BuildFlow.PositionToleranceFor(cat);
            if (UsingControllerRay)
            {
                // VR: the controller ray has to fall inside the same alignment cone the desktop reticle uses.
                Vector3 to = marker - aim.origin;
                float d = to.magnitude;
                if (d < 0.05f) return;
                float angle = Vector3.Angle(aim.direction, to / d);
                float allowed = Mathf.Clamp(8.5f * (tol / 0.03f), 4.5f, 18f);
                aligned = angle <= allowed;
                return;
            }
            Vector3 sp = cam.WorldToScreenPoint(marker);
            if (sp.z <= 0.05f) return;
            float dx = sp.x - Screen.width * 0.5f;
            float dy = sp.y - Screen.height * 0.5f;
            float threshold = Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) * 0.13f * (tol / 0.03f), 48f, 190f);
            aligned = dx * dx + dy * dy <= threshold * threshold;
        }

        private void ShowCarryPrompt(bool aligned, bool near)
        {
            if (!held.HasValue) return;
            PartCategory cat = held.Value;
            PartSpec spec = GameState.GetSelected(cat);
            Color accent = Catalog.CategoryColor(cat);
            if (aligned)
            {
                ui.SetCarryPrompt(true, "对准完成  ·  " + spec.shortName,
                    Catalog.CategoryName(cat) + "插槽已锁定 —— 点击左键或按 E，把它按进机箱", Color.Lerp(accent, UITheme.Good, 0.65f));
            }
            else if (!near)
            {
                float m = Vector3.Distance(AimOrigin, caseController.InteriorWorld);
                ui.SetCarryPrompt(true, "手中：" + spec.shortName,
                    "沿导航箭头走向机箱，再找准星里的 " + Catalog.CategoryName(cat) + " 发光靶心  ·  距离 " + m.ToString("0.0") + " m" + DirectionTip(cat), accent);
            }
            else
            {
                ui.SetCarryPrompt(true, "正在瞄准  ·  " + spec.shortName,
                    "用屏幕中央准星瞄准机箱玻璃内的 " + Catalog.CategoryName(cat) + " 发光靶心，再点击 / 按 E 装入" + DirectionTip(cat), accent);
            }
        }

        private string DirectionTip(PartCategory cat)
        {
            if (!BuildFlow.IsDirectional(cat) || DirectionAligned) return "";
            return "  ·  按 R 旋转，对准防呆缺口 / 三角标记";
        }

        private void ShowHeldReturnPrompt(PartCategory cat)
        {
            PartSpec spec = GameState.GetSelected(cat);
            if (spec == null) return;
            ui.SetCarryPrompt(true, "手中：" + spec.shortName + "  ·  再次点击左键可放回",
                "点击左键 / 按 E 放回待装台原位  ·  也可以走到机箱旁，对准 " + Catalog.CategoryName(cat) + " 发光靶心后再点击装入" + DirectionTip(cat),
                Catalog.CategoryColor(cat));
        }

        private void ReturnHeldPartToBench(string note = null)
        {
            if (!held.HasValue || heldRoot == null) return;
            PartCategory cat = held.Value;
            PartSpec spec = GameState.GetSelected(cat);
            ResetInteraction();
            if (app.AudioFx != null) app.AudioFx.Click();
            app.NotifyAssemblyStateChanged();
            ui.ShowToast("已放回待装台  ·  " + spec.shortName + " 回到原位" + (string.IsNullOrEmpty(note) ? "" : "  ·  " + note), Catalog.CategoryColor(cat), 2.3f);
        }

        private void TrySeatHeldPart()
        {
            if (!held.HasValue || heldRoot == null) return;
            PartCategory cat = held.Value;
            PartSpec spec = GameState.GetSelected(cat);
            bool aligned;
            bool near;
            EvaluateBayAim(out aligned, out near);
            if (!near)
            {
                float m = Vector3.Distance(AimOrigin, caseController.InteriorWorld);
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("离机箱还有 " + m.ToString("0.0") + " m  ·  走到机箱旁再装入", UITheme.Amber, 2.0f);
                return;
            }
            if (!aligned)
            {
                PartCategory wrongBay;
                if (TryFindWrongBay(out wrongBay))
                {
                    // PRD FR-09 ①: clicking a different bay with a part in hand is a real, teachable mistake.
                    app.ReportBuildError(BuildErrorKind.WrongBay, cat,
                        Catalog.CategoryName(cat) + "装不进「" + Catalog.CategoryName(wrongBay) + "」插槽  ·  对准 " + Catalog.CategoryName(cat) + " 发光靶心再装入");
                    return;
                }
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("还没对准插槽  ·  把中央准星移到机箱玻璃内的 " + Catalog.CategoryName(cat) + " 发光靶心再点击", UITheme.Amber, 2.4f);
                return;
            }
            if (!DirectionAligned)
            {
                // PRD FR-08 / FR-10: wrong keying direction refuses to snap.
                app.ReportBuildError(BuildErrorKind.WrongOrientation, cat,
                    DirectionBlockMessage(cat) + "  ·  " + Catalog.CategoryName(cat) + "还没装入");
                return;
            }
            string orderReason;
            if (!BuildFlow.CheckOrder(cat, out orderReason))
            {
                app.ReportBuildError(BuildErrorKind.WrongOrder, cat, orderReason);
                return;
            }
            string blockReason;
            if (caseController.IsSidePanelBlocking)
            {
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("侧板还没取下  ·  先按 E 把机箱侧板取下来，再装入内部配件", UITheme.Amber, 2.4f);
                return;
            }
            if (!GameState.CanInstallPart(cat, out blockReason))
            {
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast(blockReason + "  ·  配件仍在手中", UITheme.Amber, 2.6f);
                return;
            }
            // The mechanical preparation for this part (lift lever / open latches / twist clip) has to happen first.
            if (!AssemblyActions.PreSatisfied(cat))
            {
                SubActionDef needPre = AssemblyActions.CurrentPre(cat);
                if (app.AudioFx != null) app.AudioFx.Error();
                ui.ShowToast("还差一步  ·  " + (needPre != null ? needPre.label + " —— " + needPre.hint : "先完成准备工作再装入"), UITheme.Amber, 2.9f);
                return;
            }
            held = null;
            aimedAtCorrectBay = false;
            if (heldRoot != null) Destroy(heldRoot);
            heldRoot = null;
            if (heldLight != null) Destroy(heldLight);
            heldLight = null;
            bench.SetPicked(cat, false);
            bench.SetInteractionEnabled(false);
            caseController.SetAssemblyVisuals(false, -1, -1, false);
            ui.SetCarryPrompt(false, "", "", Color.white);
            if (AssemblyActions.HasPostActions(cat))
            {
                // The part drops into its bay but stays pending until the player finishes the fixing actions.
                app.BeginSeatedInstall(cat);
            }
            else
            {
                bool ok = app.CompleteAssemblyInstall(cat);
                if (!ok) bench.RefreshFromState();
            }
        }

        public void NotifyBenched() { app.NotifyAssemblyStateChanged(); }
    }
}
