"""Exercise documentation failures that must prevent mismatched release publication."""

import importlib.util
from pathlib import Path, PureWindowsPath
import tempfile
import unittest
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location("documentation", Path(__file__).resolve().parents[2] / "scripts/check_documentation.py")
documentation = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(documentation)


class DocumentationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        for name, value in {
            "release/version.json": '{"version":"1.1.1.0"}',
            "release/RELEASE-NOTES.md": "# DCS-IPIA v1.1.1.0\n\nCurrent behavior.\n",
            "README.md": "[Start](docs/start.md)\n",
            "CONTRIBUTING.md": "Contributing\n",
            "SECURITY.md": "Security\n",
            "tests/README.md": "Tests\n",
            "docs/start.md": "[Root](../README.md)\n",
        }.items():
            path = self.root / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(value, encoding="utf-8")

    def test_matching_release_and_relative_links_pass(self):
        self.assertEqual([], documentation.check(self.root, "1.1.1.0"))

    def test_tag_cannot_reuse_notes_from_another_version(self):
        errors = documentation.check(self.root, "1.1.2.0")
        self.assertTrue(any("Requested release 1.1.2.0" in error for error in errors))

    def test_new_version_cannot_keep_old_release_heading(self):
        (self.root / "release/version.json").write_text('{"version":"1.1.2.0"}', encoding="utf-8")
        self.assertTrue(any("heading must be '# HEIMDALL v1.1.2.0'" in error for error in documentation.check(self.root)))

    def test_future_release_uses_heimdall_heading(self):
        (self.root / "release/version.json").write_text('{"version":"1.1.2.0"}', encoding="utf-8")
        (self.root / "release/RELEASE-NOTES.md").write_text("# HEIMDALL v1.1.2.0\n", encoding="utf-8")
        self.assertEqual([], documentation.check(self.root))

    def test_future_release_rejects_legacy_brand(self):
        (self.root / "release/version.json").write_text('{"version":"1.1.2.0"}', encoding="utf-8")
        (self.root / "release/RELEASE-NOTES.md").write_text("# DCS-IPIA v1.1.2.0\n", encoding="utf-8")
        self.assertTrue(any("heading must be '# HEIMDALL" in error for error in documentation.check(self.root)))

    def test_release_workflow_gates_expensive_jobs_on_preflight(self):
        workflow = (Path(__file__).resolve().parents[2] / ".github/workflows/release.yml").read_text(encoding="utf-8")
        for job in ("quality", "windows", "inventory"):
            self.assertIn(f"  {job}:\n    needs: preflight\n    if: needs.preflight.outputs.publish == 'true'", workflow)
        self.assertIn("needs: [preflight, quality, windows, inventory]", workflow)
        self.assertEqual(1, workflow.count("python scripts/check_documentation.py --version"))
        for job in ("preflight", "quality", "windows", "inventory", "release"):
            self.assertEqual(1, workflow.splitlines().count(f"  {job}:"))
        self.assertIn(r"if ($tag -notmatch '^v\d+\.\d+\.\d+\.\d+$')", workflow)
        self.assertNotIn("\n) {", workflow)
        self.assertNotIn("      - .github/workflows/release.yml", workflow)
        self.assertIn("      - release/RELEASE-NOTES.md", workflow)
        self.assertIn("$existingTag.object.sha -ne $env:GITHUB_SHA", workflow)

    def test_publication_uses_verified_tag_and_built_in_token(self):
        workflow = (Path(__file__).resolve().parents[2] / ".github/workflows/release.yml").read_text(encoding="utf-8")
        self.assertEqual(1, workflow.splitlines().count("  publish:"))
        publish = workflow.split("\n  publish:\n", 1)[1]
        self.assertIn("needs: [preflight, release]", publish)
        self.assertIn("actions/download-artifact@v8", publish)
        self.assertIn('git push origin "$GITHUB_SHA:refs/tags/$RELEASE_TAG"', publish)
        self.assertIn('"$actual" != "$GITHUB_SHA"', publish)
        self.assertIn("gh api --paginate", publish)
        self.assertIn("softprops/action-gh-release@v3", publish)
        self.assertIn("GITHUB_TOKEN: ${{ github.token }}", publish)
        self.assertIn("overwrite_files: false", publish)
        self.assertNotIn("target_commitish:", workflow)
        self.assertLess(publish.index("Verify or create exact release tag"), publish.index("Publish tested artifacts"))

    def test_invalid_version_fails(self):
        (self.root / "release/version.json").write_text('{"version":"1.1.1"}', encoding="utf-8")
        self.assertTrue(any("four-component" in error for error in documentation.check(self.root)))

    def test_missing_guide_link_reports_source_and_target(self):
        (self.root / "docs/start.md").write_text("[Recovery](missing.md#restore)", encoding="utf-8")
        self.assertIn("docs/start.md: missing local link target missing.md#restore", documentation.check(self.root))

    def test_examples_external_links_fragments_and_encoded_paths(self):
        (self.root / "docs/image name.png").write_bytes(b"example")
        (self.root / "docs/start.md").write_text(
            '[Image](image%20name.png)\n[Web](https://example.org/unavailable)\n[Topic](#local)\n'
            '```markdown\n[Example](not-a-real-file.md)\n```\n', encoding="utf-8")
        self.assertEqual([], documentation.check(self.root))

    def test_windows_relative_paths_use_portable_diagnostics(self):
        (self.root / "docs/start.md").write_text("[Recovery](missing.md#restore)", encoding="utf-8")
        original = Path.relative_to

        def windows_relative(path, *args, **kwargs):
            return PureWindowsPath(original(path, *args, **kwargs))

        with patch.object(Path, "relative_to", autospec=True, side_effect=windows_relative):
            self.assertIn("docs/start.md: missing local link target missing.md#restore", documentation.check(self.root))


if __name__ == "__main__":
    unittest.main()
