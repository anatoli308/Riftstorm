"""Read-only checks for maintained Riftstorm docs and Copilot configuration."""

import datetime
import json
from pathlib import Path
import re
import sys
from typing import cast
from urllib.parse import unquote, urlparse

import yaml


class DocumentationChecks:
    """Validate structural claims without pretending to audit runtime semantics."""

    def __init__(self, root: Path) -> None:
        self.root = root.resolve()
        self.issues: list[str] = []

    def issue(self, path: Path, message: str) -> None:
        """Record an actionable workspace-relative failure."""
        self.issues.append(f"{path.relative_to(self.root).as_posix()}: {message}")

    def markdown(self, path: Path) -> None:
        """Check current document dates, customization metadata and local links."""
        text = path.read_text(encoding="utf-8-sig")
        reviewed = re.search(r"^Reviewed: (\d{4}-\d{2}-\d{2})", text, re.MULTILINE)
        if reviewed is None:
            self.issue(path, "missing dated content review")
        else:
            try:
                if datetime.date.fromisoformat(reviewed[1]) > datetime.date.today():
                    self.issue(path, "review date is in the future")
            except ValueError:
                self.issue(path, "invalid review date")
        if path.name.endswith((".instructions.md", ".prompt.md")):
            self.frontmatter(path, text)
        fenced = False
        for number, line in enumerate(text.splitlines(), 1):
            if line.lstrip().startswith("```"):
                fenced = not fenced
                continue
            if fenced:
                continue
            for match in re.finditer(r"\[[^\]\n]*\]\(([^)\n]+)\)", line):
                destination = match[1].strip().strip("<>")
                parsed = urlparse(destination)
                if parsed.scheme or not parsed.path:
                    continue
                target = (path.parent / unquote(parsed.path)).resolve()
                if not target.is_relative_to(self.root):
                    self.issue(path, f"line {number}: link leaves the workspace")
                elif not target.exists():
                    self.issue(path, f"line {number}: missing local link {destination}")

    def frontmatter(self, path: Path, text: str) -> None:
        """Use a YAML parser rather than treating embedded paths blocks as VS Code metadata."""
        match = re.match(r"\A---\r?\n(.*?)\r?\n---", text, re.DOTALL)
        if match is None:
            self.issue(path, "missing top-of-file YAML frontmatter")
            return
        try:
            parsed_metadata: object = yaml.safe_load(match[1])
        except yaml.YAMLError as error:
            self.issue(path, f"invalid frontmatter: {error}")
            return
        if not isinstance(parsed_metadata, dict):
            self.issue(path, "frontmatter must be a YAML mapping")
            return
        metadata = cast(dict[str, object], parsed_metadata)
        description = metadata.get("description")
        if not isinstance(description, str):
            self.issue(path, "frontmatter needs a meaningful string description")
            return
        if not description.strip():
            self.issue(path, "empty discovery description")
        if "paths" in metadata:
            self.issue(path, "use VS Code applyTo, not Claude paths")
        if path.name.endswith(".instructions.md"):
            pattern = metadata.get("applyTo")
            if not isinstance(pattern, str) or not pattern.strip():
                self.issue(path, "instructions need a nonempty applyTo string")
            elif pattern.strip() in ("**", "**/*"):
                self.issue(path, "avoid globally loading every topic instruction")

    def package_facts(self) -> None:
        """Compare README version claims with project manifests."""
        manifest = json.loads((self.root / "Packages/manifest.json").read_text(encoding="utf-8-sig"))
        locked = json.loads((self.root / "Packages/packages-lock.json").read_text(encoding="utf-8-sig"))
        readme = self.root / "README.md"
        text = readme.read_text(encoding="utf-8-sig")
        version_file = self.root / "ProjectSettings/ProjectVersion.txt"
        editor = re.search(r"^m_EditorVersion: (.+)$", version_file.read_text(), re.MULTILINE)
        if editor is None or editor[1].strip() not in text:
            self.issue(readme, "Unity version differs from ProjectVersion")
        for package in (
            "com.unity.render-pipelines.universal", "com.unity.netcode.gameobjects",
            "com.unity.dedicated-server", "com.unity.inputsystem", "com.unity.addressables",
            "com.unity.2d.tilemap", "com.unity.2d.tilemap.extras", "com.unity.test-framework",
        ):
            version = manifest["dependencies"][package]
            if version not in text:
                self.issue(readme, f"missing manifest version {package}={version}")
            if locked["dependencies"].get(package, {}).get("version") != version:
                self.issue(self.root / "Packages/packages-lock.json", f"unresolved manifest/lock difference for {package}")

    def configuration(self) -> None:
        """Validate JSON/YAML shape and the deliberately local pinned MCP connection."""
        mcp_path = self.root / ".vscode/mcp.json"
        mcp = json.loads(mcp_path.read_text(encoding="utf-8-sig"))
        server = mcp.get("servers", {}).get("unity-riftstorm", {})
        server_url = server.get("url", "")
        if not isinstance(server_url, str):
            self.issue(mcp_path, "MCP URL must be a string")
            return
        url = urlparse(server_url)
        if server.get("type") != "http" or url.hostname not in ("127.0.0.1", "localhost") or url.path != "/mcp":
            self.issue(mcp_path, "Unity MCP must use the reviewed loopback HTTP /mcp endpoint")
        tasks = json.loads((self.root / ".vscode/tasks.json").read_text(encoding="utf-8-sig"))
        starts = [task for task in tasks.get("tasks", []) if task.get("label") == "Riftstorm: Start Unity MCP"]
        if len(starts) != 1 or "mcpforunityserver==10.3.0" not in starts[0].get("args", []):
            self.issue(self.root / ".vscode/tasks.json", "missing pinned Unity MCP start task")
        for path in (self.root / ".github/workflows").glob("*.yml"):
            if not isinstance(yaml.safe_load(path.read_text(encoding="utf-8-sig")), dict):
                self.issue(path, "workflow YAML is not a mapping")

    def references(self) -> None:
        """Require indexing without reinterpreting or redating historical notes."""
        index = self.root / "referenzen/README.md"
        text = index.read_text(encoding="utf-8-sig")
        for path in (self.root / "referenzen").glob("*.md"):
            if path != index and f"({path.name})" not in text:
                self.issue(index, f"unclassified reference: {path.name}")

    def run(self) -> int:
        """Check only maintained docs; do not recurse through vendor/reference source trees."""
        maintained = [self.root / "README.md", self.root / "referenzen/README.md"]
        maintained += list((self.root / "docs").rglob("*.md"))
        maintained += list((self.root / ".github").rglob("*.instructions.md"))
        maintained += list((self.root / ".github").rglob("*.prompt.md"))
        maintained += [self.root / ".github/copilot-instructions.md"]
        for path in maintained:
            self.markdown(path)
        self.package_facts()
        self.configuration()
        self.references()
        for issue in self.issues:
            print(f"ERROR {issue}")
        if not self.issues:
            print(f"PASS: {len(maintained)} maintained documents, frontmatter, links, versions, references and MCP configuration")
        return 1 if self.issues else 0


if __name__ == "__main__":
    sys.exit(DocumentationChecks(Path(__file__).resolve().parents[3]).run())