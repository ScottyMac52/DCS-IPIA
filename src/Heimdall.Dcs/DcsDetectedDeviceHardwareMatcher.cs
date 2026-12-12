using System.Text.Json;
using Heimdall.Application;
using Heimdall.Domain;

namespace Heimdall.Dcs
{
    /// <summary>Matches a native controller to pinned shared hardware without guessing attached grips.</summary>
    public static class DcsDetectedDeviceHardwareMatcher
    {
        #region BEGIN Public
        /// <summary>Uses source-ordered shared recognition rules or an exact unique default filename.</summary>
        /// <param name="workspace">Workspace containing pinned hardware and optional recognition rules.</param>
        /// <param name="device">Selected physical instance.</param>
        /// <returns>Recognized shared hardware, or null when the user must choose.</returns>
        public static WorkspaceHardware? Match(DcsEditorWorkspaceSnapshot workspace, DetectedDcsDevice device)
            => Match(workspace.Sources, DcsWorkspaceStructureEditor.Hardware(workspace), device);

        /// <summary>Uses the same shared recognition rules without requiring an open module.</summary>
        /// <param name="sources">Shared catalog metadata.</param>
        /// <param name="choices">Available drawings.</param>
        /// <param name="device">Native physical identity.</param>
        /// <returns>Recognized drawing, or null for an unknown controller.</returns>
        public static WorkspaceHardware? Match(IReadOnlyDictionary<string, string>? sources, IReadOnlyList<WorkspaceHardware> choices,
            DetectedDcsDevice device)
        {
            if (sources?.TryGetValue("config/ipia-device-map.json", out var source) == true)
            {
                var map = JsonSerializer.Deserialize<SharedDeviceMap>(source);
                var name = device.Name.Replace(" - ", " ", StringComparison.Ordinal);
                var rule = map?.Rules.FirstOrDefault(r => r.Patterns.Any(p =>
                    name.Contains(p.Replace(" - ", " ", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase)));
                if (rule is not null) return choices.SingleOrDefault(x => x.DeviceId == rule.DeviceKey);
            }
            var matches = choices.Where(x => DcsPhysicalIdentity.FromFileName(x.DefaultFileName) is not null &&
                DcsPhysicalIdentity.NameFromFileName(x.DefaultFileName).Equals(device.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }
        #endregion END Public
    }
}
