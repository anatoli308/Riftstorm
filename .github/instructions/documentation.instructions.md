---
description: "Use when changing project behavior, packages, architecture, documentation, reference notes or Copilot configuration. Keep evidence current."
applyTo: "**/*.md,Assets/Scripts/**/*.cs,Assets/StreamingAssets/**/*.json,Packages/*.json,ProjectSettings/*.asset,.vscode/*.json"
---
# Documentation Maintenance Contract

## One Fact, One Home

- Instructions define how to work; README introduces the project; docs/ contains
  current system/setup/status contracts. referenzen/ contains dated research and
  audits unless its index explicitly establishes current authority.
- [The documentation index](../../docs/README.md) points to each owning document.
  Link to details rather than duplicating behavior everywhere.
- New systems need a small owning document and index entry, not several parallel
  READMEs, TODO files and instruction copies.

## Same-Change Updates

- Update the owning document for changes to behavior, data flow, RPCs, coordinates,
  lifecycle, configuration, paths, packages or verification commands.
- Change an instruction when a working convention changes, not for every feature
  detail. Renamed/removed systems require index/architecture updates.
- Keep implemented, verified, planned, historical and unresolved claims distinct.
  Dates record a real content review, never a cosmetic freshness bump.
- Package/editor facts come from manifests. Runtime claims need code/data evidence;
  tests/manual checks state their limits and date.
- Never silently rewrite code to fit stale prose. Explain conflicts and fix the
  affected document, or ask when intended behavior is ambiguous.

## References And Old Notes

- Read older audits as provenance, not current specifications. Verify nearby code
  before promoting their claims into current docs.
- Preserve original audit dates and source claims. Mark superseded status in the
  reference index; do not bulk-change dates or erase evidence.
- Original sources/PDF/import examples stay read-only. Record deliberate FLARE/
  Dreadmyst deviations in the affected current system document.
- Semantic correctness cannot be automated by link checking. Automated checks
  cover structure and selected facts; human/agent review owns behavior claims.

## Writing

- Prefer concise German prose with English identifiers; preserve existing document
  language where appropriate. Use UTF-8 consistently.
- Current system docs include purpose, owning paths/classes, data/config sources,
  authority/lifecycle, known limits and dated verification evidence.
- Use real relative Markdown links; remove dead links and empty current stubs.
- Instructions use top-of-file YAML description/applyTo frontmatter. Never embed
  Claude paths/hooks blocks as VS Code metadata.
- End reviews with Reviewed: YYYY-MM-DD or established dated evidence fields.
  Do not claim all legacy notes were semantically audited today.

Reviewed: 2026-11-01