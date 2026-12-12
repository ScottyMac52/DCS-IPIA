using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Infrastructure;
using Heimdall.TestSupport;

namespace Heimdall.App.Smoke
{
    /// <summary>Checks rejected device additions and inventory membership through the real WPF and SQLite paths.</summary>
    internal static class DcsDeviceAddSmoke
    {
        #region BEGIN Public
        /// <summary>Verifies truthful add feedback and a selected inventory unit surviving save and reopen.</summary>
        internal static void Verify()
        {
            var previous = EditionAccess.Policy;
            using var issuer = new OwnerLicenseTestIssuer();
            EditionAccess.SetForTests(issuer.PremiumPolicy);
            var path = Path.Combine(Path.GetTempPath(), "heimdall-device-add-" + Guid.NewGuid().ToString("N") + ".db");
            DcsModuleWorkspaceWindow? window = null;
            try
            {
                var connection = "Data Source=" + path + ";Pooling=False";
                new SqliteMigrationRunner(connection).MigrateAsync().GetAwaiter().GetResult();
                var repository = new DcsSqliteEditorWorkspaceRepository(connection);
                var objects = Enumerable.Range(0, 21).Select(index => new ControllerObject(
                    Guid.Parse("a36d02f0-c9f3-11cf-bfc7-444553540000"), 12u | ((uint)index << 8), "Button " + index)).ToList();
                var axes = new[] { "a36d02e0", "a36d02e1", "a36d02e2", "a36d02f4", "a36d02f5", "a36d02e3", "a36d02e4", "a36d02e4" };
                for (var index = 0; index < axes.Length; index++)
                    objects.Add(new(Guid.Parse(axes[index] + "-c9f3-11cf-bfc7-444553540000"), 2u | ((uint)index << 8), "Axis " + index));
                objects.Add(new(Guid.Parse("a36d02f2-c9f3-11cf-bfc7-444553540000"), 16, "POV"));
                var capabilities = ControllerCapabilityMapper.Map(objects);
                var discovery = new InventorySmokeDiscovery
                {
                    Observations = [new(new(Guid.NewGuid(), "SOL-R test unit", true), capabilities)]
                };
                var inventory = new HardwareInventoryManager(new SqliteHardwareInventoryRepository(connection), discovery);
                var scanned = inventory.ScanAsync().GetAwaiter().GetResult();
                inventory.SaveAsync(scanned.Select(row => new HardwareInventoryEdit(row, true, "SOL-R test unit", "", false, [])).ToArray()).GetAwaiter().GetResult();
                var workspace = MixedSnapshotFixture.Create();
                repository.SaveAsync(workspace).GetAwaiter().GetResult();
                window = new(new DcsModuleWorkspaceViewModel(workspace), repository: repository,
                    deviceDiscovery: new EmptyDeviceDiscovery(), inventory: inventory, persistLayout: false);
                window.Show();
                var view = WorkspaceUi.Navigate(window, "Devices");
                var choices = (ComboBox)view.FindName("InventoryUnits");
                Wait(window, () => choices.Items.Count == 1);
                Require(choices.SelectedIndex == -1, "The inventory silently selected a physical unit.");
                choices.SelectedIndex = 0;
                var choice = (InventoryHardwareChoice)choices.SelectedItem;
                var devices = (DataGrid)view.FindName("ManagedDevices");
                var before = JsonSerializer.Serialize(window.DcsContext.Working);
                var count = devices.Items.Count;
                var hardware = (ComboBox)view.FindName("ManagedHardware");
                hardware.ItemsSource = new[] { GenericHardwareLayout.Create(choice.Definition) };
                hardware.SelectedIndex = 0;
                ((TextBox)view.FindName("ManagedFileName")).Text = "";
                ((Button)view.FindName("AddSharedHardwareButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var status = (TextBlock)view.FindName("StatusMessage");
                Require(status.Text.Contains("filename", StringComparison.OrdinalIgnoreCase) &&
                    !status.Text.Contains("added and staged", StringComparison.OrdinalIgnoreCase), "A rejected filename reported a successful device addition.");
                Require(JsonSerializer.Serialize(window.DcsContext.Working) == before && devices.Items.Count == count &&
                    !window.Session.HasPendingChanges, "A rejected device addition changed the workspace.");
                Require(((Expander)view.FindName("DeviceSettings")).IsExpanded, "Rejected native settings remained hidden.");
                var available = (ItemsControl)view.FindName("AvailableDeviceRows");
                Require(available.Items.Count == 1, "The unassigned device was missing from the available list.");
                var drawingChoices = (ComboBox)view.FindName("InventoryDrawing");
                Wait(window, () => ThemeControlSmoke.Children(available).OfType<Button>().Any(x => Equals(x.Tag, choice)));
                ThemeControlSmoke.Children(available).OfType<Button>().Single(x => Equals(x.Tag, choice))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(available.Items.Count == 0, "An assigned device remained in the available list.");
                Require(devices.Items.Count == count + 1 && devices.SelectedItem is DcsWorkspaceDevice added &&
                    added.PhysicalGuid == choice.Instance.PhysicalGuid && added.FileName == choice.FileName,
                    "The inventory addition was not visible and selected in the module list.");
                Require(window.Session.HasPendingChanges && status.Text.StartsWith("Inventory unit added and staged", StringComparison.Ordinal),
                    "The valid inventory addition did not report a staged change.");
                var staged = JsonSerializer.Serialize(window.DcsContext.Working);
                ((Button)view.FindName("AddInventoryUnitButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(!((Button)view.FindName("AddInventoryUnitButton")).IsEnabled &&
                    ((TextBlock)view.FindName("InventoryMembership")).Text.Contains("Already assigned", StringComparison.Ordinal) &&
                    JsonSerializer.Serialize(window.DcsContext.Working) == staged && devices.Items.Count == count + 1,
                    "Duplicate inventory addition reported success or changed the draft.");
                var addedId = ((DcsWorkspaceDevice)devices.SelectedItem).ProfileId;
                Require(drawingChoices.SelectedItem is WorkspaceHardware fallback && fallback.Diagram.GenericCapabilities is not null &&
                    drawingChoices.Items.Cast<WorkspaceHardware>().Any(x => x.DeviceId == "tm-sol-r-ava-r-pov"),
                    "The inventory flow did not default to generic controls while offering compatible SOL-R artwork.");
                Require(window.DcsContext.Working!.Diagrams.Single(x => x.ProfileId == addedId).GenericCapabilities is not null,
                    "The added inventory unit did not retain its generic controls.");
                ((Button)view.FindName("UnlinkDrawingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                drawingChoices.SelectedItem = drawingChoices.Items.Cast<WorkspaceHardware>().Single(x => x.DeviceId == "tm-sol-r-ava-r-pov");
                // Direct event invocation need not install a dispatcher synchronization context.
                // The artwork continuation must explicitly return to the owning dispatcher.
                var previousContext = System.Threading.SynchronizationContext.Current;
                try
                {
                    System.Threading.SynchronizationContext.SetSynchronizationContext(null);
                    ((Button)view.FindName("ApplyInventoryDrawingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                finally { System.Threading.SynchronizationContext.SetSynchronizationContext(previousContext); }
                Wait(window, () => window.DcsContext.Working!.Diagrams.Single(x => x.ProfileId == addedId).CustomMapping is not null ||
                    status.Text.StartsWith("Artwork was not applied", StringComparison.Ordinal));
                Require(window.DcsContext.Working!.Diagrams.Single(x => x.ProfileId == addedId).Svg.Contains("data:image/", StringComparison.Ordinal),
                    "Applying bundled SOL-R artwork to the existing generic unit failed: " + status.Text);
                VerifyKneeboardStaging(view, window);
                var save = StartSave(window);
                Wait(window, () => save.IsCompleted);
                save.GetAwaiter().GetResult();
                Require(!window.Session.HasPendingChanges, "Saving the added device left pending changes.");
                window.Close(); window = null;
                var persisted = repository.GetAsync(workspace.Configuration.Module.Id).GetAwaiter().GetResult()!;
                window = new(new DcsModuleWorkspaceViewModel(persisted), repository: repository,
                    deviceDiscovery: new EmptyDeviceDiscovery(), inventory: inventory, persistLayout: false);
                window.Show();
                var reopened = WorkspaceUi.Navigate(window, "Devices");
                var memberships = ((DataGrid)reopened.FindName("ManagedDevices")).Items.Cast<DcsWorkspaceDevice>().ToArray();
                Require(memberships.Length == count + 1 && memberships.Any(x => x.PhysicalGuid == choice.Instance.PhysicalGuid),
                    "The saved inventory device disappeared after reopening from SQLite.");
                var reopenedDevices = (DataGrid)reopened.FindName("ManagedDevices");
                reopenedDevices.SelectedItem = memberships.Single(x => x.ProfileId == addedId);
                Require(((TextBox)reopened.FindName("ManagedKneeboardTitle")).Text == "SOL-R regression title" &&
                    ((TextBox)reopened.FindName("ManagedKneeboardSubtitle")).Text == "SOL-R regression subtitle",
                    "Automatically staged kneeboard text disappeared after reopening from SQLite.");
                Require(persisted.Diagrams.Single(x => x.ProfileId == addedId).CustomMapping is not null,
                    "The selected SOL-R artwork disappeared after reopening from SQLite.");
            }
            finally
            {
                if (window is not null) { window.DcsContext.Discard(); window.Close(); }
                EditionAccess.SetForTests(previous);
                File.Delete(path);
            }
        }
        #endregion END Public
        #region BEGIN private helpers
        private static void VerifyKneeboardStaging(FrameworkElement view, DcsModuleWorkspaceWindow window)
        {
            var title = (TextBox)view.FindName("ManagedKneeboardTitle");
            var subtitle = (TextBox)view.FindName("ManagedKneeboardSubtitle");
            title.Text = "SOL-R regression title";
            title.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(
                System.Windows.Input.Keyboard.PrimaryDevice, Environment.TickCount, title, subtitle)
                { RoutedEvent = System.Windows.Input.Keyboard.LostKeyboardFocusEvent });
            subtitle.Text = "SOL-R regression subtitle";
            subtitle.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(
                System.Windows.Input.Keyboard.PrimaryDevice, Environment.TickCount, subtitle, title)
                { RoutedEvent = System.Windows.Input.Keyboard.LostKeyboardFocusEvent });
            var source = window.DcsContext.Working!.Sources!["config/kneeboard.json"];
            Require(source.Contains("SOL-R regression title", StringComparison.Ordinal) &&
                source.Contains("SOL-R regression subtitle", StringComparison.Ordinal),
                "Kneeboard text was not automatically staged without an Update click.");
        }
        private static Task<Heimdall.Application.Games.WorkspaceOperationResult> StartSave(DcsModuleWorkspaceWindow window)
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
            try { return window.SaveWorkspaceAsync(); }
            finally { SynchronizationContext.SetSynchronizationContext(previous); }
        }
        private static void Wait(Window window, Func<bool> ready)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (!ready())
            {
                if (DateTime.UtcNow >= deadline) throw new InvalidOperationException("Device-add UI or persistence timed out.");
                ThemeControlSmoke.Pump(window);
            }
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        #endregion END private helpers
    }
}
