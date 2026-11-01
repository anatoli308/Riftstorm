"""Focused regression tests for documentation metadata and link checks."""

from pathlib import Path
import tempfile
import unittest

from check_project_docs import DocumentationChecks


class DocumentationChecksTests(unittest.TestCase):
    """Exercise observable failures without a Unity editor or project fixture."""

    def check_document(self, text: str, filename: str = "README.md") -> list[str]:
        """Run a document check in a disposable workspace."""
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / filename
            path.write_text(text, encoding="utf-8")
            checks = DocumentationChecks(root)
            checks.markdown(path)
            return checks.issues

    def test_valid_scoped_frontmatter_passes(self) -> None:
        """A discoverable narrowly scoped VS Code instruction is accepted."""
        issues = self.check_document('---\ndescription: "Unity code"\napplyTo: "Assets/**/*.cs"\n---\nReviewed: 2026-01-01\n', "unity.instructions.md")
        self.assertEqual([], issues)

    def test_embedded_frontmatter_is_rejected(self) -> None:
        """A paths block below a heading is not treated as real instruction metadata."""
        issues = self.check_document('# Topic\n---\npaths: "Assets/**"\n---\nReviewed: 2026-01-01\n', "unity.instructions.md")
        self.assertTrue(any("top-of-file" in issue for issue in issues))

    def test_dead_local_link_is_rejected(self) -> None:
        """Broken maintained links fail instead of being silently retained."""
        issues = self.check_document('[Missing](missing.md)\nReviewed: 2026-01-01\n')
        self.assertTrue(any("missing local link" in issue for issue in issues))

    def test_example_links_in_fences_are_not_checked(self) -> None:
        """Example code is not mistaken for an actual maintained documentation link."""
        issues = self.check_document('```markdown\n[Example](missing.md)\n```\nReviewed: 2026-01-01\n')
        self.assertEqual([], issues)

    def test_non_string_description_is_rejected(self) -> None:
        """Valid YAML with the wrong discovery-field type is rejected safely."""
        issues = self.check_document('---\ndescription: 42\napplyTo: "Assets/**/*.cs"\n---\nReviewed: 2026-01-01\n', "unity.instructions.md")
        self.assertTrue(any("string description" in issue for issue in issues))


if __name__ == "__main__":
    unittest.main()