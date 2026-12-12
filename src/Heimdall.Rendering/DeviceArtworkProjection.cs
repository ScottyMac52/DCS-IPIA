using System.Xml.Linq;
using System.Globalization;
using Heimdall.Application;

namespace Heimdall.Rendering
{
    /// <summary>Projects verified artwork without its generated fallback table; native controls remain in the saved revision.</summary>
    public static class DeviceArtworkProjection
    {
        #region BEGIN Public
        /// <summary>Creates a rendering-only view of the authored canvas, retaining the immutable source revision.</summary>
        /// <param name="diagram">Complete saved controller drawing.</param>
        /// <returns>Authored artwork and mapped controls, or the unchanged noncustom drawing.</returns>
        public static UiLayerDiagram Create(UiLayerDiagram diagram)
        {
            if (diagram.CustomMapping is not { } revision || revision.MappedInputs.Count == revision.Definition.Capabilities.DcsKeys.Count)
                return diagram;
            var (width, height) = DrawioMappingImporter.Canvas(revision.Source);
            var root = XElement.Parse(diagram.Svg);
            var fallback = root.Elements().FirstOrDefault(element => element.Name.LocalName == "rect" &&
                (double?)element.Attribute("x") == 0 && (double?)element.Attribute("y") == height &&
                (double?)element.Attribute("width") == revision.Width && (double?)element.Attribute("height") == revision.Height - height);
            if (fallback is null) return diagram;
            fallback.ElementsAfterSelf().Remove();
            fallback.Remove();
            root.SetAttributeValue("width", width);
            root.SetAttributeValue("height", height);
            root.SetAttributeValue("viewBox", string.Create(CultureInfo.InvariantCulture, $"0 0 {width} {height}"));
            return diagram with
            {
                Svg = root.ToString(SaveOptions.DisableFormatting), Width = width, Height = height,
                Controls = diagram.Controls.Where(control => revision.MappedInputs.Contains(control.InputKey, StringComparer.Ordinal)).ToArray()
            };
        }
        #endregion END Public
    }
}
