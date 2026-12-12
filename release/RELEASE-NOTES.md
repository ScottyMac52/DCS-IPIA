# HEIMDALL v1.5.0.0

## Shared controllers and module setup

- Manage physical devices and preferred drawings in the shared **Devices...** window. Device names, roles, and drawing preferences are shared across games; game and module assignments remain separate.
- Use **Assigned devices** and **Available devices** in Controllers to add a connected device, open its Properties, or remove it from the selected Aircraft or UI Layer scope. Exact physical identities prevent duplicate membership while allowing distinct units with the same native name.
- New module links use the reviewed shared drawing or recognized shared hardware by default. Explicit Generic choices remain generic. Adding another scope preserves an existing imported or custom drawing pin.
- Applying bundled artwork now associates the profile with the actual shared hardware, rather than leaving it labeled Generic controller. Physical profile identity, native filenames, assignments, modifiers, and extra native inputs are retained through save/reopen.
- Properties and Remove reuse the existing ActionBar control, with shared row sizing to keep actions aligned. Advanced physical-link and drawing-replacement controls remain available in Properties.
- Kneeboard titles and subtitles are staged with the module and follow Save to database or Discard draft.

## Controller artwork and assignments

- Controllers, Assignments & Testing, and kneeboard artwork pages use the same authored-artwork projection. Generated generic input tables no longer appear below shared hardware drawings.
- Driver-reported inputs without artwork callouts remain available in the assignment input picker. Kneeboard exports retain those inputs on separate continuation pages.
- Native and compressed draw.io sources retain their authored canvas and immutable revision evidence. Displaying the artwork does not rewrite the saved mapping or discard native controls.
- Expanded regressions cover PTO2, Viper TQS, WINCTRL ICP, and VKB F-14 drawing selection, shared hardware association, input selection, row alignment, SQLite save/reopen, removal, and duplicate physical identities.

## Editions and compatibility

Free continues to support DCS World using the reviewed Thrustmaster catalog and fixed Navy-Amber appearance. Other simulator integrations and additional Premium features require a signed Premium or Owner license. Customer Premium availability and pricing remain TBA.

Existing profiles, shared inventory, licenses, and saved custom mappings retain their compatibility paths. Module edits remain staged until saved; changing shared preferences does not silently replace an existing custom module drawing.

## Install and verify

Back up user data and game-native controls before upgrading. Use the tested Windows x64 installer or portable ZIP from the same verified release. See the [release guide](../docs/application-release.md), [shared-device workflow](../README.md#shared-devices-and-controller-artwork), and [distribution readiness](../docs/distribution-readiness.md).

Automated validation includes independent 80% line and branch coverage gates, a method CRAP ceiling of 50, Windows/Linux tests, rendered WPF smoke, and exact installer/portable payload checks. Controller-specific in-game acceptance remains separate from those automated checks.

## Previous release

[HEIMDALL v1.4.0.0](RELEASE-NOTES-1.4.0.0.md)
