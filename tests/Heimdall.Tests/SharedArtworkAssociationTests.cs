using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Infrastructure;
using Heimdall.Rendering;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Associates imported shared artwork with shared hardware while preserving native identity and inputs.</summary>
    public sealed class SharedArtworkAssociationTests
    {
        #region BEGIN Public
        /// <summary>Partial PTO2 artwork keeps its real hardware association across SQLite reopening without dropping extra native controls.</summary>
        [Fact]
        public async Task Bundled_artwork_pins_shared_hardware_and_preserves_native_controls()
        {
            var sources = await BundledHardwareTestFixture.LoadAsync();
            var hardware = JsonSerializer.Deserialize<WorkspaceHardware[]>(sources["config/ipia-hardware.json"])!.Single(x => x.DeviceId == "winctrl-pto2");
            var definition = BundledDrawingImportTests.Definition(hardware.Diagram.Controls.Select(x => x.InputKey).Append("JOY_BTN128"));
            var unit = GenericHardwareFixture.Unit(definition, "PTO2");
            unit = unit with { Instance = unit.Instance with { PreferredHardwareId = hardware.DeviceId, TemplateCandidates = [hardware.DeviceId] } };
            var workspace = DcsInventoryHardwareAuthoring.Add(GenericHardwareFixture.Workspace(), unit, AssignmentLayer.Module);
            var profile = Assert.Single(workspace.Configuration.Profiles);
            workspace = DcsWorkspaceStructureEditor.SetDrawingLinked(workspace, profile.Id, false);
            var source = await BundledSharedCatalog.ReadTextAsync("assets/shared/hardware/drawio/winctrl-pto2.drawio");
            var adopted = DcsInventoryHardwareAuthoring.ApplyDrawing(workspace, profile.Id, unit, hardware, source);
            var actual = Assert.Single(adopted.Configuration.Profiles);
            Assert.Equal(hardware.DeviceId, actual.DeviceId);
            Assert.Equal(profile.Id, actual.Id);
            Assert.Equal(profile.SourceName, actual.SourceName);
            Assert.Equal(workspace.Assignments, adopted.Assignments);
            Assert.Equal(workspace.Configuration.Modifiers, adopted.Configuration.Modifiers);
            var diagram = Assert.Single(adopted.Diagrams);
            Assert.Equal(hardware.Diagram.Device, diagram.Device);
            Assert.Null(diagram.GenericCapabilities);
            Assert.Contains(diagram.Controls, x => x.InputKey == "JOY_BTN128");
            Assert.Contains(DcsWorkspaceStructureEditor.Hardware(adopted), x => x.DeviceId == hardware.DeviceId);
            GenericHardwareLayout.ValidateWorkspace(adopted);
            Assert.True(DeviceArtworkProjection.Create(diagram).Height < diagram.Height);
            var path = Path.Combine(Path.GetTempPath(), "heimdall-shared-art-" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                var connection = "Data Source=" + path + ";Pooling=False";
                await new SqliteMigrationRunner(connection).MigrateAsync();
                var repository = new DcsSqliteEditorWorkspaceRepository(connection);
                await repository.SaveAsync(adopted);
                var reopened = (await repository.GetAsync(adopted.Configuration.Module.Id))!;
                Assert.Equal(hardware.DeviceId, Assert.Single(reopened.Configuration.Profiles).DeviceId);
                Assert.Equal(diagram.Svg, Assert.Single(reopened.Diagrams).Svg);
                Assert.Contains(Assert.Single(reopened.Diagrams).Controls, x => x.InputKey == "JOY_BTN128");
                if (Environment.GetEnvironmentVariable("IPIA_MAPPING_PREVIEW") is { Length: > 0 } output)
                {
                    Directory.CreateDirectory(output);
                    var artwork = DeviceArtworkProjection.Create(diagram);
                    var page = DcsKneeboardDraftProjection.CreateCombined(adopted, diagram, [], new Dictionary<string, string>());
                    await File.WriteAllBytesAsync(Path.Combine(output, "pto2-artwork.png"),
                        CanonicalSvgRenderer.RenderComplete(CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page), artwork.Width, artwork.Height));
                }
            }
            finally { File.Delete(path); }
        }
        #endregion END Public
    }
}
