using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Rendering;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Separates authored artwork from native fallback inputs without modifying saved mapping evidence.</summary>
    public sealed class DeviceArtworkProjectionTests
    {
        #region BEGIN Public
        /// <summary>Native and compressed revisions retain all controls while preview and artwork pages show only authored graphics.</summary>
        [Theory]
        [InlineData(false, "ipia-drawio-1")]
        [InlineData(true, "ipia-drawio-2")]
        public void Artwork_projection_keeps_fallback_on_continuation_pages(bool compressed, string exporter)
        {
            var definition = GenericHardwareFixture.Definition();
            var source = DrawioMappingFixture.Source("data:image/png;base64," + Convert.ToBase64String(DrawioMappingFixture.Png));
            var revision = DrawioMappingImporter.Import(compressed ? DrawioMappingFixture.Compress(source) : source,
                definition, "partial.drawio", "test", exporterVersion: exporter);
            var workspace = DcsInventoryHardwareAuthoring.Add(GenericHardwareFixture.Workspace(), GenericHardwareFixture.Unit(definition, "Panel"), AssignmentLayer.Module);
            var profile = Assert.Single(workspace.Configuration.Profiles);
            workspace = DcsUserMappingAdoption.Apply(workspace, profile.Id, revision);
            var diagram = Assert.Single(workspace.Diagrams);
            var saved = JsonSerializer.Serialize(diagram);
            var artwork = DeviceArtworkProjection.Create(diagram);
            Assert.Equal(900, artwork.Width);
            Assert.Equal(600, artwork.Height);
            Assert.Equal(revision.MappedInputs.Count, artwork.Controls.Count);
            Assert.DoesNotContain("lbl-JOY_BTN2", artwork.Svg, StringComparison.Ordinal);
            Assert.Contains("User custom mapping", artwork.Svg, StringComparison.Ordinal);
            Assert.Contains("data:image/png", artwork.Svg, StringComparison.Ordinal);
            Assert.Equal(artwork.Svg, DeviceArtworkProjection.Create(artwork).Svg);
            var page = DcsKneeboardDraftProjection.CreateCombined(workspace, diagram, [], new Dictionary<string, string>());
            Assert.DoesNotContain("lbl-JOY_BTN2", CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page), StringComparison.Ordinal);
            Assert.True(DeviceKneeboardPages.Render(diagram, page).Count > 1);
            Assert.Equal(saved, JsonSerializer.Serialize(diagram));
            DrawioMappingImporter.Validate(revision);
            Assert.Equal(definition.Capabilities.DcsKeys.Count, diagram.Controls.Count);
        }

        /// <summary>Generic and fully mapped drawings keep their existing rendering.</summary>
        [Fact]
        public void Nonpartial_drawings_are_unchanged()
        {
            var generic = GenericHardwareLayout.Create(GenericHardwareFixture.Definition()).Diagram;
            Assert.Same(generic, DeviceArtworkProjection.Create(generic));
            var revision = DrawioMappingFixture.Revision();
            var allMapped = revision with { MappedInputs = revision.Definition.Capabilities.DcsKeys.ToArray() };
            var complete = generic with { CustomMapping = allMapped };
            Assert.Same(complete, DeviceArtworkProjection.Create(complete));
        }
        #endregion END Public
    }
}
