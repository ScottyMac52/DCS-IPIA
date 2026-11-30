# HEIMDALL v1.2.0.0

HEIMDALL — Simulation Control Manager replaces DCS-IPIA. This release brings the renamed application and the intervening workspace, controller and rendering improvements into the documented release baseline.

## Changes

- Rename the application, executable, solution, projects, installer, artwork, help and generated-document branding to HEIMDALL. Existing profile, workspace, license and installer compatibility identifiers are retained.
- Provide game selection and guarded workspace switching for DCS World, Elite Dangerous and Star Wars: Squadrons, subject to edition availability.
- Improve Elite Dangerous controller add/remove/replace reviews, unresolved-controller export reviews, native preset naming and captured-selector handling. Exports remain separate reviewed files; installing them into the game is an explicit user step.
- Improve the Squadrons workspace with compatible Flight assignments, clearer controller setup, numerically ordered captured slots, reviewed physical links and supported native joystick editing. Unsupported captured records remain preserved.
- Share exact, case-sensitive command catalog lookup across the game adapters while retaining each adapter's native command identities and independent mutable command copies.
- Improve native image decoding and artwork rendering. Validate JPEG frame component tables before native decoding and use eager, byte-backed raster decoding for artwork and custom-image verification.
- Update SkiaSharp and its Linux native assets together to 4.158.0, Svg.Skia to 5.2.4, Serilog hosting/configuration to 11.0.0 and Coverlet tools to 10.1.1.
- Retain the compact workspace, persistent layout preferences, isolated guided training, backup/recovery and reviewed native output workflows.

## Editions and compatibility

Free supports DCS World using the reviewed Thrustmaster catalog and the fixed Navy-Amber appearance. Other simulator integrations and additional Premium features require a signed Premium or Owner license. Customer Premium availability and pricing remain TBA; this release does not introduce checkout or subscriptions.

Guided training uses isolated temporary data, fictional hardware and simulated input. Existing profiles and saved preferences retain their compatibility paths. See the [edition guide](../docs/design/free-edition.md) and [branding/upgrade guide](../docs/heimdall-branding.md) for details.

## Install, update and verify

Use the Windows x64 installer or portable ZIP produced by the tested release workflow. Back up user data through **Data & recovery** before upgrading, and back up game-native controls separately. See [Fly Now and Clear](../docs/fly-now.md) before deployment: Clear removes recorded copied files and does not automatically restore earlier DCS controls.

Release publication requires the .NET quality gates, Windows solution/tests/WPF smoke, structural and inventory checks, and exact portable/installer payload verification. Independent 80% line / 80% branch coverage and method CRAP <= 50 remain enforced. Published artifacts include TEST-EVIDENCE.json, DISTRIBUTION-EVIDENCE.json and SHA256SUMS.txt.

Automated acceptance does not establish every physical controller's in-game behavior, upgrade/recovery scenario or distribution decision. See [distribution readiness](../docs/distribution-readiness.md).

## Previous release

The original [DCS-IPIA v1.1.1.0 notes](RELEASE-NOTES-1.1.1.0.md) are preserved separately. These v1.2.0.0 notes do not redefine the contents of historical releases.
