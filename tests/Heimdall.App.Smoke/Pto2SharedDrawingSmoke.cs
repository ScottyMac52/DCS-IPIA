using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Infrastructure;
using Heimdall.Rendering;
using Heimdall.TestSupport;

namespace Heimdall.App.Smoke
{
    /// <summary>Exercises issue 427 through shared inventory, real device UI, kneeboards and SQLite.</summary>
    internal static class Pto2SharedDrawingSmoke
    {
        #region BEGIN Public
        /// <summary>Uses the saved PTO2 artwork without a second drawing selection and keeps exact physical identity.</summary>
        internal static void Verify()
        {
            VerifyCase(false);
            VerifyCase(true);
            VerifyCase(false, legacyPreference: true);
            VerifyCase(true, legacyPreference: true);
            VerifyCase(false, genericPreference: true);
            VerifyCase(false, unreviewedPreference: true);
            VerifyCase(false, unreviewedPreference: true, nativeName: "Viper TQS", drawingId: "viper-tqs-mission-pack");
            VerifyCase(false, unreviewedPreference: true, nativeName: "WINCTRL ViperAce ICP", drawingId: "winctrl-icp");
            VerifyCase(false, unreviewedPreference: true, nativeName: "VKBSim Gunfighter F14", drawingId: "vkb-f14-gunfighter");
        }
        #endregion END Public
        #region BEGIN private helpers
        private static void VerifyCase(bool existingGenericUiLayer, bool legacyPreference = false, bool genericPreference = false, bool unreviewedPreference = false, string nativeName = "WINCTRL CarrierAce PTO2", string drawingId = "winctrl-pto2")
        {
            Console.WriteLine(nativeName + " shared drawing: " + (existingGenericUiLayer ? "existing generic UI Layer" : "new physical profile"));
            var previous = EditionAccess.Policy;
            using var issuer = new OwnerLicenseTestIssuer();
            EditionAccess.SetForTests(issuer.PremiumPolicy);
            var path = Path.Combine(Path.GetTempPath(), "heimdall-427-" + Guid.NewGuid().ToString("N") + ".db");
            DcsModuleWorkspaceWindow? window = null;
            try
            {
                var connection = "Data Source=" + path + ";Pooling=False";
                new SqliteMigrationRunner(connection).MigrateAsync().GetAwaiter().GetResult();
                var repository = new DcsSqliteEditorWorkspaceRepository(connection);
                var discovery = new InventorySmokeDiscovery { Observations = Observations(nativeName) };
                var inventory = new HardwareInventoryManager(new SqliteHardwareInventoryRepository(connection), discovery);
                var scanned = inventory.ScanAsync().GetAwaiter().GetResult();
                inventory.SaveAsync(scanned.Select(row => new HardwareInventoryEdit(row, true, "PTO2", "Panel", false,
                    genericPreference || unreviewedPreference ? [] : [drawingId], ReviewMapping: !legacyPreference && !unreviewedPreference)).ToArray()).GetAwaiter().GetResult();
                using (var hardwareWindow = new HardwareInventoryWindow(inventory, false))
                {
                    hardwareWindow.Show();
                    var grid = (DataGrid)hardwareWindow.FindName("HardwareInventoryGrid")!;
                    Wait(hardwareWindow, () => grid.Items.Count == 2 && ((Button)hardwareWindow.FindName("HardwareInventorySave")!).IsEnabled);
                    Require(grid.Items.Cast<HardwareInventoryRow>().All(row => genericPreference
                        ? row.MappingChoice == row.MappingChoices[0] : row.MappingChoice == drawingId),
                        "Shared hardware editor and module disagree on the default drawing: " + string.Join("; ", grid.Items.Cast<HardwareInventoryRow>().Select(row => row.MappingChoice)));
                    hardwareWindow.Close();
                }
                var workspace = MixedSnapshotFixture.Create();
                if (existingGenericUiLayer)
                {
                    var saved = inventory.ReadSnapshotAsync().GetAwaiter().GetResult();
                    var unit = DcsInventoryHardwareAuthoring.Choices(saved)[0];
                    workspace = DcsInventoryHardwareAuthoring.Add(workspace, unit, AssignmentLayer.UiLayer);
                }
                repository.SaveAsync(workspace).GetAwaiter().GetResult();
                var shared = new InventoryDeviceDiscovery(inventory, discovery);
                shared.Discover();
                window = new(new DcsModuleWorkspaceViewModel(workspace), repository: repository,
                    deviceDiscovery: shared, inventory: inventory, persistLayout: false);
                window.Show();
                var view = WorkspaceUi.Navigate(window, "Devices");
                var choices = (ComboBox)view.FindName("InventoryUnits");
                Wait(window, () => choices.Items.Count == 2);
                var choice = choices.Items.Cast<InventoryHardwareChoice>().First();
                if (genericPreference)
                {
                    choices.SelectedItem = choice;
                    var selection = (ComboBox)view.FindName("InventoryDrawing");
                    Require(selection.SelectedItem is WorkspaceHardware hardware && hardware.Diagram.GenericCapabilities is not null,
                        "Explicit generic shared drawing was replaced with artwork.");
                    return;
                }
                Require(legacyPreference || unreviewedPreference ? choice.Instance.PreferredHardwareId is null : choice.Instance.PreferredHardwareId == drawingId, "Shared PTO2 preference was not saved.");
                var available = (ItemsControl)view.FindName("AvailableDeviceRows");
                Wait(window, () => ThemeControlSmoke.Children(available).OfType<Button>().Count() == 2);
                Click(window, ThemeControlSmoke.Children(available).OfType<Button>().Single(x => Equals(x.Tag, choice)));
                view.UpdateLayout();
                var assignedRows = (ItemsControl)view.FindName("AssignedDeviceRows");
                var properties = ThemeControlSmoke.Children(assignedRows).OfType<Button>().Where(x => Equals(x.Content, "Properties")).ToArray();
                Require(properties.Length > 1 && properties.All(x => x.Parent is ActionBar bar &&
                    bar.Children.OfType<Button>().Any(button => Equals(button.Content, "Remove"))),
                    "Assigned row actions do not reuse the shared ActionBar control.");
                var actionX = properties[0].TranslatePoint(new Point(), view).X;
                Require(properties.All(x => Math.Abs(x.TranslatePoint(new Point(), view).X - actionX) < 1),
                    "Properties buttons are not aligned across assigned device rows.");
                var status = (TextBlock)view.FindName("StatusMessage");
                Wait(window, () => status.Text.StartsWith("Inventory unit added", StringComparison.Ordinal) ||
                    status.Text.StartsWith("Device was not added", StringComparison.Ordinal));
                var device = DcsWorkspaceStructureEditor.Describe(window.DcsContext.Working!).Devices.Single(x =>
                    x.PhysicalGuid == choice.Instance.PhysicalGuid && x.Layer == AssignmentLayer.Module);
                var profileId = device.ProfileId;
                var drawing = window.DcsContext.Working!.Diagrams.Single(x => x.ProfileId == profileId);
                Require(window.DcsContext.Working!.Configuration.Profiles.Single(x => x.Id == profileId).DeviceId == drawingId,
                    "Shared artwork still belongs to a generic hardware profile.");
                var sharedHardware = (ComboBox)view.FindName("ManagedHardware");
                Require(sharedHardware.SelectedItem is WorkspaceHardware selectedHardware && selectedHardware.DeviceId == drawingId,
                    "Shared hardware selector does not identify the applied controller.");
                var artwork = DeviceArtworkProjection.Create(drawing);
                Require(artwork.Height < drawing.Height && artwork.Controls.All(x => drawing.CustomMapping!.MappedInputs.Contains(x.InputKey)),
                    "The controller artwork preview still includes the generated generic table.");
                Require(drawing.Controls.Count == choice.Definition.Capabilities.DcsKeys.Count,
                    "Separating the artwork discarded native controller inputs.");
                Require(drawing.CustomMapping is not null && drawing.Svg.Contains("data:image/", StringComparison.Ordinal),
                    "Issue 427: adding PTO2 did not use its saved hardware artwork: " + status.Text);
                Require(DcsSnapshotDeviceKneeboardRenderer.Generate(window.DcsContext.Working!).Count > 0,
                    "PTO2 drawing did not produce kneeboard output.");
                Require(available.Items.Cast<InventoryHardwareChoice>().All(x => x.Instance.PhysicalGuid != choice.Instance.PhysicalGuid) &&
                    available.Items.Count == 1, "Duplicate physical GUID was offered, or the same-name second unit was removed.");
                var staged = JsonSerializer.Serialize(window.DcsContext.Working);
                ((Button)view.FindName("AddInventoryUnitButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(JsonSerializer.Serialize(window.DcsContext.Working) == staged, "Duplicate PTO2 addition changed the workspace.");
                ((Button)view.FindName("UnlinkDrawingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(((Button)view.FindName("ApplyCustomDrawingButton")).IsEnabled,
                    "PTO2 drawing cannot be replaced with an explicit custom drawing.");
                ((Button)view.FindName("UseRetainedDrawingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var previousContext = SynchronizationContext.Current;
                Task<Heimdall.Application.Games.WorkspaceOperationResult> save;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
                try { save = window.SaveWorkspaceAsync(); }
                finally { SynchronizationContext.SetSynchronizationContext(previousContext); }
                Wait(window, () => save.IsCompleted);
                save.GetAwaiter().GetResult();
                window.Close(); window = null;
                var reopened = repository.GetAsync(workspace.Configuration.Module.Id).GetAwaiter().GetResult()!;
                Require(reopened.Configuration.Profiles.Single(x => x.Id == profileId).DeviceId == drawingId,
                    "Shared hardware association was lost after save/reopen.");
                Require(reopened.Diagrams.Single(x => x.ProfileId == profileId).Svg == drawing.Svg,
                    "PTO2 artwork changed after save/reopen.");
                Require(DcsWorkspaceStructureEditor.Describe(reopened).Devices.Single(x => x.ProfileId == profileId && x.Layer == AssignmentLayer.Module).PhysicalGuid ==
                    choice.Instance.PhysicalGuid, "PTO2 physical GUID changed after save/reopen.");
                window = new(new DcsModuleWorkspaceViewModel(reopened), repository: repository,
                    deviceDiscovery: shared, inventory: inventory, persistLayout: false);
                window.Show();
                VerifyAssignmentArtwork(window, profileId, drawing);
                var reopenedView = WorkspaceUi.Navigate(window, "Devices");
                var reopenedAssignedRows = (ItemsControl)reopenedView.FindName("AssignedDeviceRows");
                Wait(window, () => ThemeControlSmoke.Children(reopenedAssignedRows).OfType<Button>().Any(x =>
                    Equals(x.Content, "Remove") && x.Tag is DcsWorkspaceDevice row && row.ProfileId == profileId));
                Click(window, ThemeControlSmoke.Children(reopenedAssignedRows).OfType<Button>().Single(x =>
                    Equals(x.Content, "Remove") && x.Tag is DcsWorkspaceDevice row && row.ProfileId == profileId));
                Require(!DcsWorkspaceStructureEditor.Describe(window.DcsContext.Working!).Devices.Any(x =>
                    x.ProfileId == profileId && x.Layer == AssignmentLayer.Module), "An assigned PTO2 could not be removed.");
                var availableAgain = (ItemsControl)reopenedView.FindName("AvailableDeviceRows");
                Wait(window, () => availableAgain.Items.Cast<InventoryHardwareChoice>().Any(x =>
                    x.Instance.PhysicalGuid == choice.Instance.PhysicalGuid));
                Require(availableAgain.Items.Count == 2, "Removing one PTO2 lost the other same-name physical unit.");
            }
            finally
            {
                if (window is not null) { window.DcsContext.Discard(); window.Close(); }
                EditionAccess.SetForTests(previous);
                File.Delete(path);
            }
        }
        private static void VerifyAssignmentArtwork(DcsModuleWorkspaceWindow window, Guid profileId, UiLayerDiagram drawing)
        {
            var view = WorkspaceUi.Navigate(window, "Assignments");
            var devices = (ComboBox)view.FindName("DeviceChoice");
            devices.SelectedValue = profileId;
            var canvas = (Canvas)view.FindName("Diagram");
            Wait(window, () => canvas.Children.OfType<Canvas>().Any());
            var artwork = DeviceArtworkProjection.Create(drawing);
            Require(canvas.Width == artwork.Width && canvas.Height == artwork.Height,
                "Assignments still displays the full generic fallback canvas instead of the shared artwork canvas.");
            var surface = canvas.Children.OfType<Canvas>().Single();
            var callouts = surface.Children.OfType<Border>().Select(x => x.Tag).OfType<HardwareGraphicControl>().ToArray();
            Require(callouts.Length > 0 && callouts.All(x => drawing.CustomMapping!.MappedInputs.Contains(x.InputKey)),
                "Generic fallback callouts are still drawn below the shared controller artwork.");
            var picker = (ComboBox)view.FindName("InputPicker");
            Require(picker.Items.Cast<KeyValuePair<string, string>>().Any(x => x.Key == "JOY_BTN128"),
                "Extra native inputs disappeared from the assignment input picker.");
            picker.SelectedValue = "JOY_BTN128";
            Require(((TextBlock)view.FindName("SelectedCallout")).Text.Contains("JOY_BTN128", StringComparison.Ordinal),
                "An input without an artwork callout cannot be selected for assignment.");
        }

        private static ControllerObservation[] Observations(string nativeName)
        {
            var objects = Enumerable.Range(0, 128).Select(index => new ControllerObject(
                Guid.Parse("a36d02f0-c9f3-11cf-bfc7-444553540000"), 12u | ((uint)index << 8), "Button " + index)).ToList();
            var axes = new[] { "a36d02e0", "a36d02e1", "a36d02e2", "a36d02f4", "a36d02f5", "a36d02e3", "a36d02e4", "a36d02e4" };
            for (var index = 0; index < axes.Length; index++)
                objects.Add(new(Guid.Parse(axes[index] + "-c9f3-11cf-bfc7-444553540000"), 2u | ((uint)index << 8), "Axis " + index));
            for (var index = 0; index < 4; index++)
                objects.Add(new(Guid.Parse("a36d02f2-c9f3-11cf-bfc7-444553540000"), 16u | ((uint)index << 8), "POV " + index));
            var capabilities = ControllerCapabilityMapper.Map(objects);
            return [new(new(Guid.NewGuid(), nativeName, true), capabilities),
                new(new(Guid.NewGuid(), nativeName, true), capabilities)];
        }
        private static void Wait(Window window, Func<bool> ready)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (!ready())
            {
                if (DateTime.UtcNow >= deadline) throw new InvalidOperationException("PTO2 shared-artwork regression timed out.");
                ThemeControlSmoke.Pump(window);
            }
        }
        private static void Click(Window window, Button button)
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
            try { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            finally { SynchronizationContext.SetSynchronizationContext(previous); }
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        #endregion END private helpers
    }
}
