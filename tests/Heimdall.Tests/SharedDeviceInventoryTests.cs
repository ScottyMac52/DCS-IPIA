using Heimdall.Application;
using Heimdall.Infrastructure;
using Xunit;
using Heimdall.Dcs;
using Heimdall.Domain;
using System.Text.Json;

namespace Heimdall.Tests
{
    /// <summary>Protects one shared device inventory, live-only availability and portable drawing preferences.</summary>
    public sealed class SharedDeviceInventoryTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-shared-devices-" + Guid.NewGuid().ToString("N"));
        #region BEGIN Public
        /// <summary>Exact adopted physical identities are shared; unplugging never deletes saved units or preferences.</summary>
        [Fact]
        public async Task Connected_choices_use_live_adopted_guids_and_preserve_offline_units()
        {
            var repository = await Repository();
            var one = Observation(Guid.NewGuid());
            var duplicateName = Observation(Guid.NewGuid());
            var native = new InventoryTestDiscovery { Observations = [one, duplicateName] };
            var inventory = new HardwareInventoryManager(repository, native);
            var rows = await inventory.ScanAsync();
            await inventory.SaveAsync(rows.Select(row => new HardwareInventoryEdit(row,
                row.PhysicalGuid == one.Device.PhysicalGuid, "My controller", "Pilot", false, [])).ToArray());
            var discovery = new InventoryDeviceDiscovery(inventory, native);
            Assert.Equal(one.Device.PhysicalGuid, Assert.Single(discovery.Discover()).PhysicalGuid);
            Assert.Equal(one.Device.Name, Assert.Single(discovery.Discover()).Name);
            Assert.Contains("My controller", Assert.Single(discovery.Discover()).Title, StringComparison.Ordinal);
            Assert.Equal(one.Device.FileName, Assert.Single(discovery.Discover()).FileName);
            Assert.Equal(one.Device.PhysicalGuid, Assert.Single(await discovery.DiscoverAsync()).Device.PhysicalGuid);
            var before = HardwareInventoryContract.Export(await repository.ReadAsync());
            native.Observations = [duplicateName];
            Assert.Empty(discovery.Discover());
            Assert.Empty(await discovery.DiscoverAsync());
            Assert.Equal(before, HardwareInventoryContract.Export(await repository.ReadAsync()));
            Assert.True(Assert.Single(inventory.Current.Instances).Selected);
            native.Observations = [one];
            Assert.Equal(one.Device.PhysicalGuid, Assert.Single(discovery.Discover()).PhysicalGuid);
            Assert.Equal(one.Device.PhysicalGuid, Assert.Single(await discovery.DiscoverAsync()).Device.PhysicalGuid);
        }

        /// <summary>Repeated presentation reads never enumerate hardware and explicit rescans update disconnect state.</summary>
        [Fact]
        public async Task Presentation_snapshot_does_not_call_native_discovery()
        {
            var repository = await Repository();
            var observation = Observation(Guid.NewGuid());
            var native = new InventoryTestDiscovery { Observations = [observation] };
            var manager = new HardwareInventoryManager(repository, native);
            var row = Assert.Single(await manager.ScanAsync());
            await manager.SaveAsync([new(row, true, "Panel", "Pilot", false, [])]);
            var source = new InventoryDeviceDiscovery(manager, native);
            Assert.Empty(source.Current);
            Assert.Equal(0, native.DiscoverCalls);
            source.Discover();
            for (var i = 0; i < 1000; i++) Assert.Equal(observation.Device.PhysicalGuid, Assert.Single(source.Current).PhysicalGuid);
            Assert.Equal(1, native.DiscoverCalls);
            native.Observations = [];
            Assert.Single(source.Current);
            Assert.Empty(source.Discover());
            Assert.Empty(source.Current);
            native.Observations = [observation];
            Assert.Single(source.Discover());
            native.Failure = new IOException("Native scan failed");
            Assert.Throws<IOException>(() => source.Discover());
            Assert.Empty(source.Current);
            Assert.Single(manager.Current.Instances);
        }

        /// <summary>Shared artwork survives SQLite reopen and label-only edits, while an explicit generic choice clears it.</summary>
        [Fact]
        public async Task Preferred_drawing_round_trips_without_a_schema_change_or_implicit_replacement()
        {
            var repository = await Repository();
            var native = new InventoryTestDiscovery { Observations = [Observation(Guid.NewGuid())] };
            var inventory = new HardwareInventoryManager(repository, native);
            var row = Assert.Single(await inventory.ScanAsync());
            await inventory.SaveAsync([new(row, true, "Left", "Pilot", false, ["drawing-a"], true)]);
            Assert.Equal("drawing-a", Assert.Single((await repository.ReadAsync()).Instances).PreferredHardwareId);
            var saved = await inventory.ReadSnapshotAsync();
            Assert.Throws<InvalidDataException>(() => HardwareInventoryContract.Validate(saved with
            {
                Instances = [saved.Instances[0] with { PreferredHardwareId = "unreviewed-drawing" }]
            }));
            var reopened = new HardwareInventoryManager(repository, native);
            Assert.Empty(reopened.Current.Instances);
            await reopened.ReadSnapshotAsync();
            Assert.Equal("drawing-a", Assert.Single(reopened.Current.Instances).PreferredHardwareId);
            row = Assert.Single(await reopened.LoadAsync());
            await reopened.SaveAsync([new(row, true, "Renamed offline", "Pilot", false, [])]);
            Assert.Equal("drawing-a", Assert.Single(reopened.Current.Instances).PreferredHardwareId);
            row = Assert.Single(await reopened.LoadAsync());
            await reopened.SaveAsync([new(row, true, "Renamed offline", "Pilot", false, [], true)]);
            Assert.Null(Assert.Single(reopened.Current.Instances).PreferredHardwareId);
            Assert.True(Assert.Single(reopened.Current.Instances).DrawingReviewed);
            var oldJson = HardwareInventoryContract.Export(reopened.Current).Replace(
                ",\"PreferredHardwareId\":null", "", StringComparison.Ordinal);
            Assert.Null(Assert.Single(HardwareInventoryContract.Import(oldJson).Instances).PreferredHardwareId);
        }

        /// <summary>Changed or failed capability discovery never supplies unreviewed controls or rewrites inventory.</summary>
        [Fact]
        public async Task Failed_or_changed_discovery_keeps_saved_definitions_and_does_not_adopt_controls()
        {
            var repository = await Repository();
            var observed = Observation(Guid.NewGuid());
            var native = new InventoryTestDiscovery { Observations = [observed] };
            var inventory = new HardwareInventoryManager(repository, native);
            var row = Assert.Single(await inventory.ScanAsync());
            await inventory.SaveAsync([new(row, true, "Controller", "", false, [])]);
            var before = HardwareInventoryContract.Export(await inventory.ReadSnapshotAsync());
            var discovery = new InventoryDeviceDiscovery(inventory, native);
            native.Observations = [observed with { Capabilities = ControllerCapabilityMapper.Map([
                new(Guid.NewGuid(), 12, "Changed button"), new(Guid.NewGuid(), 268, "Extra button")]) }];
            Assert.Empty(await discovery.DiscoverAsync());
            Assert.Equal(before, HardwareInventoryContract.Export(inventory.Current));
            native.Failure = new IOException("Native scan failed.");
            await Assert.ThrowsAsync<IOException>(() => discovery.DiscoverAsync());
            Assert.Equal(before, HardwareInventoryContract.Export(await repository.ReadAsync()));
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => discovery.DiscoverAsync(cancellation.Token));
        }

        /// <summary>Unspecified devices follow shared recognition while reviewed generic and incompatible choices remain generic.</summary>
        [Fact]
        public void Shared_drawing_resolution_honors_review_and_native_controls()
        {
            var observed = Observation(Guid.NewGuid());
            var definition = new HardwareDefinition(ControllerCapabilityMapper.Fingerprint(observed.Capabilities!), observed.Capabilities!);
            var generic = GenericHardwareLayout.Create(definition);
            var artwork = generic with { DeviceId = "panel", Diagram = generic.Diagram with { GenericCapabilities = null } };
            var instance = new HardwareInventoryInstance(observed.Device.PhysicalGuid, observed.Device.Name, definition.Id, "Panel", "", true, []);
            var choice = new InventoryHardwareChoice(instance, definition);
            var sources = new Dictionary<string, string>
            {
                ["config/ipia-hardware.json"] = JsonSerializer.Serialize(new[] { artwork }),
                ["config/ipia-device-map.json"] = JsonSerializer.Serialize(new SharedDeviceMap([new("panel", ["Identical panel"], null, null)],
                    new Dictionary<string, IReadOnlyDictionary<string, string>>(), []))
            };
            Assert.Equal("panel", DcsInventoryHardwareAuthoring.SharedDrawing(choice, [artwork], sources)?.DeviceId);
            Assert.Null(DcsInventoryHardwareAuthoring.SharedDrawing(choice with { Instance = instance with { DrawingReviewed = true } }, [artwork], sources));
            Assert.Equal("panel", DcsInventoryHardwareAuthoring.SharedDrawing(choice with { Instance = instance with { PreferredHardwareId = "panel", DrawingReviewed = true } }, [artwork], sources)?.DeviceId);
            Assert.Equal("panel", DcsInventoryHardwareAuthoring.SharedDrawing(choice with { Instance = instance with { TemplateCandidates = ["panel"] } }, [artwork], sources)?.DeviceId);
            Assert.Null(DcsInventoryHardwareAuthoring.SharedDrawing(choice with { Instance = instance with { NativeName = "Unknown device" } }, [artwork], sources));
            Assert.Null(DcsInventoryHardwareAuthoring.SharedDrawing(choice with { Instance = instance with { PreferredHardwareId = "missing" } }, [artwork], sources));
        }

        /// <summary>Changed native controls preserve a reviewed drawing until capability adoption is explicitly accepted.</summary>
        [Theory]
        [InlineData(false, false, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(true, false, false, true)]
        [InlineData(true, false, true, true)]
        [InlineData(false, true, false, false)]
        [InlineData(false, true, true, true)]
        [InlineData(true, true, false, false)]
        [InlineData(true, true, true, true)]
        public async Task Drawing_review_tracks_explicit_capability_adoption(bool reviewed, bool adopt, bool review, bool expected)
        {
            var repository = await Repository();
            var observed = Observation(Guid.NewGuid());
            var native = new InventoryTestDiscovery { Observations = [observed] };
            var manager = new HardwareInventoryManager(repository, native);
            var row = Assert.Single(await manager.ScanAsync());
            await manager.SaveAsync([new(row, true, "Panel", "", false, [], reviewed)]);
            var originalDefinition = Assert.Single(manager.Current.Instances).DefinitionId;
            native.Observations = [observed with { Capabilities = ControllerCapabilityMapper.Map([
                new(Guid.NewGuid(), 12, "Button"), new(Guid.NewGuid(), 268, "Added button")]) }];
            row = Assert.Single(await manager.ScanAsync());
            Assert.True(row.Changed);
            await manager.SaveAsync([new(row, true, "Panel", "", adopt, [], review)]);
            var unit = Assert.Single((await repository.ReadAsync()).Instances);
            Assert.Equal(expected, unit.DrawingReviewed);
            Assert.Equal(!adopt, unit.DefinitionId == originalDefinition);
        }

        /// <summary>Releases the isolated inventory database.</summary>
        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }
        #endregion END Public
        #region BEGIN private helpers
        private async Task<SqliteHardwareInventoryRepository> Repository()
        {
            Directory.CreateDirectory(_root);
            var connection = "Data Source=" + Path.Combine(_root, "inventory.db") + ";Pooling=False";
            await new SqliteMigrationRunner(connection).MigrateAsync();
            return new(connection);
        }
        private static ControllerObservation Observation(Guid id) => new(new(id, "Identical panel", true),
            ControllerCapabilityMapper.Map([new(Guid.NewGuid(), 12, "Button")]));
        #endregion END private helpers
    }
}
