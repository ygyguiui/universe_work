using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Starforge.Tests
{
    /// <summary>End-to-end PlayMode smoke test for catalogue rules, store purchases, installation, power-on and reset.</summary>
    public class StarforgeFlowTests
    {
        private CyberForgeApp app;
        private GameUI ui;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameState.Reset();
            // Authoritative editable scene: every test starts from the real baked Main.unity, never from a runtime-generated world.
            SceneManager.LoadScene("Main", LoadSceneMode.Single);
            yield return null;
            yield return null;
            app = Object.FindObjectOfType<CyberForgeApp>();
            Assert.IsNotNull(app, "Main scene should contain the STARFORGE Runtime CyberForgeApp");
            Assert.IsTrue(Object.FindObjectsOfType<Renderer>().Length > 100, "Main scene should open with baked, editable renderers");
            ui = Object.FindObjectOfType<GameUI>();
            Assert.IsNotNull(ui, "GameUI should be created by the app");
            float until = Time.realtimeSinceStartup + 8f;
            while (!app.PlayerInputEnabled && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(app.PlayerInputEnabled, "Intro fade should release player input");
            Assert.AreEqual("studio", app.CurrentRoom);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (app != null) Object.Destroy(app.gameObject);
            yield return null;
            yield return null;
        }

        [Test]
        public void Catalogue_Follows_BrandAndQuantityRules()
        {
            Assert.AreEqual(7, Catalog.Categories.Length);
            foreach (var category in Catalog.Categories)
            {
                var list = Catalog.Parts[category];
                Assert.AreEqual(3, list.Count, category + " must offer exactly three models");
                foreach (var part in list)
                {
                    if (category == PartCategory.CPU) StringAssert.Contains("Intel", part.name);
                    if (category == PartCategory.GPU) StringAssert.Contains("NVIDIA", part.name);
                    Assert.IsFalse(string.IsNullOrEmpty(part.shortName));
                    Assert.Greater(part.score, 0f);
                }
            }
            // The two non-flagship cards use the added RTX 2060 / RTX 3080 models; every visible name and spec must describe that hardware.
            var gpus = Catalog.Parts[PartCategory.GPU];
            Assert.AreEqual("RTX 2060", gpus[0].shortName);
            Assert.AreEqual("NVIDIA GeForce RTX 2060 6GB", gpus[0].name);
            CollectionAssert.AreEqual(new[] { "6 GB GDDR6", "Turing", "1920", "1.68 GHz", "160 W" }, gpus[0].specValues);
            Assert.AreEqual("RTX 3080", gpus[1].shortName);
            Assert.AreEqual("NVIDIA GeForce RTX 3080 10GB", gpus[1].name);
            CollectionAssert.AreEqual(new[] { "10 GB GDDR6X", "Ampere", "8704", "1.71 GHz", "320 W" }, gpus[1].specValues);
            Assert.AreEqual("RTX 4090", gpus[2].shortName, "the flagship RTX 4090 stays unchanged");
            CollectionAssert.AreEqual(new[] { "24 GB GDDR6X", "Ada Lovelace", "16384", "2.52 GHz", "450 W" }, gpus[2].specValues);
        }

        [Test]
        public void AssemblyRules_RequireMotherboardFirstAndBothPowerCables()
        {
            string reason = "";
            GameState.Select(PartCategory.CPU, 0);
            GameState.Select(PartCategory.Cooler, 0);
            Assert.IsFalse(GameState.CanInstallPart(PartCategory.CPU, out reason), "CPU must wait for the motherboard");
            StringAssert.Contains("主板", reason);
            Assert.IsFalse(GameState.Install(PartCategory.CPU));
            Assert.IsFalse(GameState.CanInstallPart(PartCategory.Cooler, out reason), "the cooler must wait for the CPU");
            StringAssert.Contains("CPU", reason);
            GameState.Select(PartCategory.Motherboard, 0);
            Assert.IsTrue(GameState.Install(PartCategory.Motherboard), "motherboard is the permitted first installation");
            Assert.IsTrue(GameState.CanInstallPart(PartCategory.CPU, out reason), "CPU becomes legal after mounting the board");
            Assert.IsTrue(GameState.Install(PartCategory.CPU));
            Assert.IsTrue(GameState.CanInstallPart(PartCategory.Cooler, out reason), "cooler becomes legal once the CPU is seated");
            Assert.IsTrue(GameState.Install(PartCategory.Cooler));
            GameState.Select(PartCategory.RAM, 0);
            GameState.Select(PartCategory.Storage, 0);
            GameState.Select(PartCategory.GPU, 0);
            GameState.Select(PartCategory.PSU, 0);
            Assert.IsTrue(GameState.Install(PartCategory.RAM));
            Assert.IsTrue(GameState.Install(PartCategory.RAM), "dual channel needs both A2 and B2 sticks");
            Assert.IsFalse(GameState.Install(PartCategory.RAM), "a third memory stick is refused");
            Assert.IsTrue(GameState.Install(PartCategory.Storage));
            Assert.IsTrue(GameState.Install(PartCategory.GPU));
            Assert.IsFalse(GameState.AllHardwareInstalled, "the PSU basement bay is still empty");
            Assert.IsTrue(GameState.Install(PartCategory.PSU));
            Assert.AreEqual(8, GameState.InstalledCount);
            Assert.IsTrue(GameState.AllHardwareInstalled);
            Assert.IsFalse(GameState.AllPowerCablesConnected, "hardware alone is not enough to power on");
            Assert.IsFalse(GameState.Powered);
            Assert.IsTrue(GameState.ConnectPowerCable(true));
            Assert.IsFalse(GameState.AllPowerCablesConnected, "24-pin alone still misses CPU power");
            Assert.IsFalse(GameState.ConnectPowerCable(true), "a latched cable cannot be connected twice");
            Assert.IsTrue(GameState.ConnectPowerCable(false));
            Assert.IsTrue(GameState.AllPowerCablesConnected);
            GameState.Reset();
            Assert.IsFalse(GameState.AllPowerCablesConnected);
            Assert.IsFalse(GameState.Atx24Connected);
            Assert.IsFalse(GameState.Eps8Connected);
        }

        private static Transform DirectChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).name == name) return parent.GetChild(i);
            Assert.Fail("Missing direct child '" + name + "' under '" + parent.name + "'");
            return null;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static void Invoke(Button button, string context)
        {
            Assert.IsNotNull(button, context + " button should exist");
            Assert.IsTrue(button.interactable, context + " button should be interactable");
            button.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator FullJourney_Portal_Shopping_Assembly_And_Boot()
        {
            // 1. Walk through the studio portal using the same interaction handler as E / click.
            Interactable studioPortal = null;
            foreach (var it in app.Interactables)
                if (it.kind == InteractionKind.Portal && it.gameObject.activeInHierarchy) studioPortal = it;
            Assert.IsNotNull(studioPortal, "studio portal interactable");
            app.HandleInteract(studioPortal);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((app.Transitioning || app.CurrentRoom != "market") && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual("market", app.CurrentRoom, "portal should deliver the player to the market");
            Assert.IsTrue(app.PlayerInputEnabled, "controls should return after portal fade");
            Assert.Greater(DirectChild(app.transform, "Player // First Person Explorer").position.z, 50f, "player should stand in the larger market room");

            // 2. Visit all seven boutiques and buy a different tier in each shop through the actual card buttons.
            int[] tiers = { 1, 2, 1, 1, 2, 1, 2 };
            float expectedScore = 0f;
            long expectedPrice = 0;
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory category = Catalog.Categories[i];
                Interactable shop = null;
                foreach (var it in app.Interactables)
                    if (it.kind == InteractionKind.Shop && it.category == category && it.gameObject.activeInHierarchy) shop = it;
                Assert.IsNotNull(shop, "active shop for " + category);
                app.HandleInteract(shop);
                yield return null;
                Assert.IsTrue(ui.ShopOpen, "shop modal should open for " + category);
                Assert.IsFalse(app.PlayerInputEnabled, "player should be paused while browsing");
                Transform modal = GameObject.Find("SHOP MODAL").transform;
                Transform cards = modal.Find("Shop Panel/Cards Layer");
                Assert.IsNotNull(cards, "shop card layer");
                Transform offer = DirectChild(cards, "Offer " + (tiers[i] + 1));
                Transform choose = DirectChild(offer, "Choose Button");
                Invoke(choose.GetComponent<Button>(), "Choose " + category);
                yield return null;
                PartSpec chosen = GameState.GetSelected(category);
                Assert.IsNotNull(chosen, "selected part for " + category);
                Assert.AreEqual(Catalog.Parts[category][tiers[i]].shortName, chosen.shortName);
                expectedScore += chosen.score;
                expectedPrice += chosen.price;
                // The selected card must update its state immediately.
                Assert.IsTrue(choose.GetComponentInChildren<Text>().text.Contains("已选用"));
                app.CloseModal();
                yield return null;
                Assert.IsTrue(app.PlayerInputEnabled, "closing shop should restore controls");
            }
            Assert.AreEqual(7, GameState.SelectedCount);
            Assert.AreEqual(expectedScore, GameState.TotalScore(), 0.01f);
            Assert.AreEqual(expectedPrice, GameState.TotalPrice());

            // 3. Return through the market portal.
            Interactable marketPortal = null;
            foreach (var it in app.Interactables)
                if (it.kind == InteractionKind.Portal && it.gameObject.activeInHierarchy) marketPortal = it;
            Assert.IsNotNull(marketPortal, "market portal interactable");
            app.HandleInteract(marketPortal);
            deadline = Time.realtimeSinceStartup + 5f;
            while ((app.Transitioning || app.CurrentRoom != "studio") && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual("studio", app.CurrentRoom);

            // 4. Back in the studio the five chosen parts are real objects lying on the new staging bench.
            Assert.IsNull(GameObject.Find("WORKSHOP MODAL"), "the retired one-click assembly modal has been removed");
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            AssemblyDragController drag = Object.FindObjectOfType<AssemblyDragController>();
            CaseController rig = Object.FindObjectOfType<CaseController>();
            Assert.IsNotNull(player, "first-person player exists");
            Assert.IsNotNull(drag, "first-person assembly controller exists");
            Assert.IsNotNull(rig, "hero chassis exists");
            foreach (var category in Catalog.Categories)
            {
                Transform staged = FindDeep(app.transform, "Staged Part // " + category);
                Assert.IsNotNull(staged, category + " should be physically staged on the bench after returning");
                Assert.IsTrue(staged.gameObject.activeInHierarchy);
            }
            Transform bench = FindDeep(app.transform, "PARTS BENCH // Staging Table");
            Assert.IsNotNull(bench, "new staging bench exists");
            Transform benchItems = DirectChild(bench, "Staged Hardware Items");
            Assert.IsNotNull(benchItems);
            Vector3 benchStand = new Vector3(3.02f, 0.035f, 1.30f);
            Vector3 caseStand = new Vector3(0.40f, 0.035f, 1.10f);

            // 5. First-person, mouse-as-controller loop: aim at a staged real part -> pick it up -> walk to the chassis ->
            //    aim at the illuminated bay -> seat it. This exercises the same HandlePrimaryInput / raycast code as E and left click.
            PartCategory[] buildOrder =
            {
                PartCategory.Motherboard, PartCategory.CPU, PartCategory.Cooler, PartCategory.RAM,
                PartCategory.RAM, PartCategory.Storage, PartCategory.GPU, PartCategory.PSU
            };

            // PRD FR-07: the tempered glass side panel has to come off before anything can be seated inside.
            AimPlayer(player, caseStand, rig.SidePanelAttachWorld);
            yield return null;
            yield return null;
            Assert.IsNotNull(player.focus, "aiming at the chassis side panel should focus it");
            Assert.AreEqual(InteractionKind.SidePanel, player.focus.kind);
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsTrue(drag.IsCarryingPanel, "E / left click lifts the tempered glass side panel off the chassis");
            Assert.IsFalse(rig.IsSidePanelBlocking, "the open chassis no longer blocks the internal bays");
            // Put the glass down on the floor a step in front of the player.
            AimPlayer(player, caseStand, new Vector3(0.40f, 0.0f, 0.10f));
            yield return null;
            yield return null;
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsFalse(drag.IsCarryingPanel, "the side panel can be set down on the floor");
            Assert.IsFalse(rig.IsSidePanelBlocking);

            for (int i = 0; i < buildOrder.Length; i++)
            {
                PartCategory category = buildOrder[i];
                PartSpec chosen = GameState.GetSelected(category);
                // Transform.Find also sees inactive installed parts; only the still-uninstalled one should be active.
                Transform staged = DirectChild(benchItems, "Staged Part // " + category);
                Assert.IsNotNull(staged, "live staged model for " + category);
                Assert.IsTrue(staged.gameObject.activeInHierarchy, "staged model should be visible for " + category);
                yield return null;
                AimPlayer(player, new Vector3(staged.position.x, 0.035f, staged.position.z - 1.15f), staged.position);
                yield return null;
                app.HandlePrimaryInput();
                yield return null;
                Assert.IsTrue(drag.IsHoldingPart, "left click / E should grip the aimed " + category);
                Assert.AreEqual(category, drag.HeldCategory.Value, "the hand should hold the aimed component type");
                Assert.IsFalse(GameState.IsInstalled(category), "picking up must not install anything");

                // Clicking left again while still at the bench now puts the part back in its original slot.
                app.HandlePrimaryInput();
                yield return null;
                Assert.IsFalse(drag.IsHoldingPart, "second left click should return " + category + " to the staging bench");
                Assert.IsFalse(GameState.IsInstalled(category), "putting a part back must never install it");
                Assert.IsTrue(staged.gameObject.activeInHierarchy, "returned part model should reappear in its slot");
                Transform prompt = FindDeep(app.transform, "FIRST PERSON ASSEMBLY PROMPT");
                Assert.IsNotNull(prompt, "first-person carry feedback prompt exists");

                // Pick it up again for the actual installation checks.
                yield return null;
                AimPlayer(player, new Vector3(staged.position.x, 0.035f, staged.position.z - 1.15f), staged.position);
                yield return null;
                app.HandlePrimaryInput();
                yield return null;
                Assert.IsTrue(drag.IsHoldingPart, "the returned part can be picked up again");

                if (i == 0)
                {
                    // Standing at the chassis but aiming off-target: second click also cancels the carry and puts the part back;
                    // it must never install into the wrong place.
                    AimPlayer(player, caseStand, rig.GetBayMarkerWorld(category) + Vector3.right * 1.2f);
                    yield return null;
                    app.HandlePrimaryInput();
                    yield return null;
                    Assert.IsFalse(drag.IsHoldingPart, "a second click away from the correct bay returns the part to the bench");
                    Assert.IsFalse(GameState.IsInstalled(category), "misaligned second click must never install");
                    Assert.IsTrue(staged.gameObject.activeInHierarchy, "misaligned cancellation restores the staged model");

                    // Repick and continue to the real seating test below.
                    yield return null;
                    AimPlayer(player, new Vector3(staged.position.x, 0.035f, staged.position.z - 1.15f), staged.position);
                    yield return null;
                    app.HandlePrimaryInput();
                    yield return null;
                    Assert.IsTrue(drag.IsHoldingPart, "re-picked part is held for the correct installation");
                }

                // PRD FR-03 / FR-08: keyed parts arrive rotated and must be turned until the notch lines up.
                if (BuildFlow.IsDirectional(category))
                {
                    Assert.IsFalse(drag.HeldDirectionAligned, category + " should arrive mis-aligned on purpose");
                    drag.QaRotateHeld(-drag.HeldSpin);
                    yield return null;
                    Assert.IsTrue(drag.HeldDirectionAligned, category + " should be aligned after rotating to zero");
                }

                // Hands-on preparation on the chassis (lever up / latches open) through the same state machine a reticle click uses.
                int actionGuard = 0;
                while (AssemblyActions.CurrentPre(category) != null && actionGuard++ < 8)
                {
                    SubActionDef preAction = AssemblyActions.CurrentPre(category);
                    Assert.IsTrue(app.QaPerformSubAction(preAction.anchor), "pre-action anchor should exist: " + preAction.anchor);
                    yield return null;
                }

                // Walk position is a teleport only for headless determinism; the real input path was already used for CPU pick-up and left-click seating.
                AimPlayer(player, caseStand, rig.GetBayMarkerWorld(category));
                yield return null;
                app.HandlePrimaryInput();
                yield return null;
                Assert.IsFalse(drag.IsHoldingPart, "seated part should leave the hand for " + category + ", installed=" + GameState.InstalledCount);

                // Fixing sub-actions (screws / press-down / latch close) finish the install; the part counts as installed once its cycle closes.
                actionGuard = 0;
                while (!GameState.IsInstalled(category) && AssemblyActions.CurrentPost(category) != null && actionGuard++ < 8)
                {
                    SubActionDef postAction = AssemblyActions.CurrentPost(category);
                    Assert.IsTrue(app.QaPerformSubAction(postAction.anchor), "post-action anchor should exist: " + postAction.anchor);
                    yield return null;
                }
                if (category == PartCategory.RAM)
                {
                    // The first stick fills A2 only; the category counts as installed once both A2 and B2 are populated.
                    int sticks = i - 3 + 1;
                    Assert.AreEqual(sticks, GameState.RamSticks, "each seated memory stick fills A2 then B2");
                    Assert.AreEqual(sticks == 2, GameState.IsInstalled(category), "memory is installed once both sticks are seated");
                }
                else
                {
                    Assert.IsTrue(GameState.IsInstalled(category), "aligned first-person click should seat " + category);
                }
                Assert.AreEqual(i + 1, GameState.InstalledCount);
                Assert.IsFalse(GameState.Powered, "power stays off until the power key is pressed");
                yield return new WaitForSecondsRealtime(0.22f);
            }
            Assert.AreEqual(8, GameState.InstalledCount);
            Assert.IsTrue(GameState.AllHardwareInstalled);
            Assert.IsTrue(GameState.Powered == false);

            // 6. All eight hardware pieces are seated, but the PSU leads are still unlatched: pressing power must fail safely.
            Interactable powerInteractable = null;
            foreach (var it in app.Interactables)
                if (it.kind == InteractionKind.Power) powerInteractable = it;
            Assert.IsNotNull(powerInteractable);
            yield return null;
            Assert.IsTrue(powerInteractable.available, "power key should be armed once the hardware is physically installed");
            AimPlayer(player, caseStand, rig.PowerButtonWorld);
            yield return null;
            yield return null;
            Assert.IsNotNull(player.focus, "aiming at the red power key should focus it");
            Assert.AreEqual(InteractionKind.Power, player.focus.kind);
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsFalse(GameState.Powered, "pressing power with the 24-pin and CPU 8-pin leads disconnected must not boot");
            Assert.AreEqual(1, BuildFlow.ErrorCount, "PRD FR-11 / FR-09: an incomplete POST is recorded as one mistake");
            Transform postFailCard = FindDeep(app.transform, "POST Failure Card");
            Assert.IsNotNull(postFailCard, "POST failure card exists");
            Assert.IsTrue(postFailCard.gameObject.activeSelf, "POST failure card lists what is missing");
            ScreenDisplay screen = Object.FindObjectOfType<ScreenDisplay>();
            Assert.IsNotNull(screen, "desktop monitor boot display exists in the baked scene");
            Assert.IsFalse(screen.isOn, "no POST sequence may start before both power leads are connected");

            // Both leads are real reticle targets. Aim and click each one in first person.
            Interactable atxCable = null, epsCable = null;
            foreach (var it in app.Interactables)
            {
                if (it.kind == InteractionKind.CableAtx) atxCable = it;
                if (it.kind == InteractionKind.CableEps) epsCable = it;
            }
            Assert.IsNotNull(atxCable, "24-pin ATX socket should exist in the baked case");
            Assert.IsNotNull(epsCable, "8-pin EPS socket should exist in the baked case");
            Assert.IsTrue(atxCable.available && epsCable.available, "both power sockets become available once all hardware is installed");
            AimPlayer(player, caseStand, atxCable.FocusPoint);
            yield return null;
            yield return null;
            Assert.IsNotNull(player.focus, "aiming at the 24-pin connector should focus it");
            Assert.AreEqual(InteractionKind.CableAtx, player.focus.kind);
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsTrue(GameState.Atx24Connected, "left click / E latches the 24-pin motherboard cable");
            Assert.IsFalse(GameState.Powered);
            AimPlayer(player, caseStand, epsCable.FocusPoint);
            yield return null;
            yield return null;
            Assert.IsNotNull(player.focus, "aiming at the CPU 8-pin connector should focus it");
            Assert.AreEqual(InteractionKind.CableEps, player.focus.kind);
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsTrue(GameState.Eps8Connected, "left click / E latches the 8-pin CPU cable");
            Assert.IsTrue(GameState.AllPowerCablesConnected);
            Assert.IsFalse(GameState.Powered, "connecting cables alone must not start the machine");

            // Now the physical power key is accepted and boots straight into the live desktop.
            AimPlayer(player, caseStand, rig.PowerButtonWorld);
            yield return null;
            yield return null;
            Assert.IsNotNull(player.focus, "power key should still focus after wiring");
            Assert.AreEqual(InteractionKind.Power, player.focus.kind);
            Vector3 powerStand = player.transform.position;
            Vector3 camPositionBeforePower = player.cam.transform.position;
            Quaternion camRotationBeforePower = player.cam.transform.rotation;
            float fovBeforePower = player.cam.fieldOfView;
            app.HandlePrimaryInput();
            yield return null;
            Assert.IsTrue(GameState.Powered, "left click / E on the power key starts POST after all wiring is complete");
            Assert.IsTrue(app.PlayerInputEnabled, "control must remain active immediately after pressing power");
            yield return new WaitForSecondsRealtime(0.55f);
            Transform osOverlay = FindDeep(app.transform, "OS Overlay // Standard Desktop");
            Assert.IsNotNull(osOverlay, "monitors and OS overlay should exist");
            Transform startupMessage = FindDeep(app.transform, "Startup Message");
            Assert.IsNotNull(startupMessage, "Chinese startup message exists on the monitor");
            StringAssert.Contains("正在启动", startupMessage.GetComponent<TextMesh>().text);
            Assert.IsNotNull(FindDeep(osOverlay, "Desktop Icon Label // 此电脑"), "standard Chinese desktop keeps the '此电脑' icon label");
            Assert.IsNotNull(FindDeep(osOverlay, "Search Label"), "taskbar search field is labelled in Chinese");
            Transform sideLock = FindDeep(app.transform, "OS Overlay // Secondary Lock Screen");
            Assert.IsNotNull(sideLock, "portrait monitor has its own Chinese lock-screen overlay");
            StringAssert.Contains("星隙电脑", FindDeep(sideLock, "Secondary Brand").GetComponent<TextMesh>().text);
            Assert.IsTrue(screen.isOn, "monitor should power on when the power key is pressed");
            Assert.IsTrue(screen.CurrentBootStage == 0 || screen.CurrentBootStage == 1, "monitor should show its real POST / boot sequence first");
            Assert.IsFalse(osOverlay.gameObject.activeInHierarchy, "desktop should not appear before POST and boot logo have completed");
            Assert.IsTrue(app.PlayerInputEnabled, "WASD / look input remains enabled while POST is still playing");
            Assert.Less(Vector3.Distance(player.transform.position, powerStand), 0.15f, "pressing power must not teleport or auto-walk the player");
            Assert.Less(Quaternion.Angle(player.cam.transform.rotation, camRotationBeforePower), 1f, "pressing power must not cut or rotate the camera");
            Assert.Less(Vector3.Distance(player.cam.transform.position, camPositionBeforePower), 0.15f, "pressing power must keep the current camera position");
            Assert.AreEqual(fovBeforePower, player.cam.fieldOfView, 0.01f, "pressing power must not animate camera FOV");

            // PRD FR-12: the settlement sheet opens once POST passes and the desktop is ready; closing it returns to free inspection.
            deadline = Time.realtimeSinceStartup + 9f;
            while (!ui.ResultOpen && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(ui.ResultOpen, "settlement sheet should open after the boot sequence finishes");
            Assert.IsFalse(app.PlayerInputEnabled, "player input pauses while the settlement sheet is open");
            Assert.IsTrue(GameState.Powered, "rig stays powered behind the settlement sheet");
            app.CloseResult();
            yield return null;
            Assert.IsFalse(ui.ResultOpen, "继续查看 closes the settlement sheet");
            Assert.IsTrue(app.PlayerInputEnabled, "closing the settlement sheet restores first-person control");

            // Use the live first-person controller to walk over and face the monitors while POST/logo/welcome are still running.
            Vector3 monitorViewStand = new Vector3(-0.75f, 0.035f, 0.55f);
            Vector3 monitorCenter = new Vector3(-1.38f, 1.39f, 2.90f);
            AimPlayer(player, monitorViewStand, monitorCenter);
            yield return null;
            Vector3 inspectionPosition = player.transform.position;
            Quaternion inspectionRotation = player.cam.transform.rotation;
            deadline = Time.realtimeSinceStartup + 9f;
            while (screen.CurrentBootStage < 3 && Time.realtimeSinceStartup < deadline)
            {
                Assert.IsTrue(app.PlayerInputEnabled, "the player stays in control during the entire POST / desktop sequence");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(3, screen.CurrentBootStage, "monitor should reach the usable desktop stage after boot");
            Assert.IsTrue(osOverlay.gameObject.activeInHierarchy, "desktop wallpaper/taskbar and telemetry overlay should be lit at the end of boot");
            Assert.IsTrue(app.PlayerInputEnabled, "first-person movement remains available when the desktop is ready");
            Assert.Less(Vector3.Distance(player.transform.position, inspectionPosition), 0.2f, "the app must not pull the player away from where they walked to inspect the screen");
            Assert.Less(Quaternion.Angle(player.cam.transform.rotation, inspectionRotation), 1f, "the app must not override the player's chosen viewing angle");
            Assert.AreEqual("studio", app.CurrentRoom);
            Assert.IsTrue(GameState.Powered, "rig stays powered while exploring freely");

            // 7. F2 reset restores a fresh build.
            app.RestartDemo();
            yield return null;
            Assert.AreEqual(0, GameState.SelectedCount);
            Assert.AreEqual(0, GameState.InstalledCount);
            Assert.IsFalse(GameState.Powered);
            Assert.IsFalse(GameState.Atx24Connected);
            Assert.IsFalse(GameState.Eps8Connected);
            Assert.IsTrue(app.PlayerInputEnabled);
        }

        private static void AimPlayer(PlayerController player, Vector3 standPosition, Vector3 worldTarget)
        {
            Vector3 eye = standPosition + Vector3.up * player.eyeHeight;
            Vector3 d = worldTarget - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg;
            player.Teleport(standPosition, yaw, pitch);
        }
    }
}
