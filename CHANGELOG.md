# Changelog

All notable changes to TreeUsage. Versions follow [Semantic Versioning](https://semver.org/).

## [0.9.0] - unreleased

First release.

- Parallel disk scan with allocated and logical size, hard link detection, no following of links,
  unreadable folders marked; pseudo file systems excluded on Linux
- Directory tree, drive list, path bar with scan and stop
- Pie, bar and treemap charts with drilldown, treemap coloring by folder or file type
- Back / forward / up navigation, chart export as PNG
- Options: theme, text size, chart settings, scan parallelism, excluded folders, history
- Move to trash with confirmation and protection of system folders; on Windows, items that do not fit
  into the recycle bin are refused instead of being deleted permanently
- Tabs: Details, Extensions, Age of Files, Top Files, History (scans saved in SQLite and compared)
- Error log file and an error dialog for unexpected errors instead of a crash
- Large folders (hundreds of thousands of entries) expand without freezing the tree
- Windows paths: forward slashes, `\\?\` prefixes, `..` segments and trailing dots can no longer
  bypass the protection of system folders; bare drives like `C:` are scanned as `C:\`
- Packages: self-contained `.deb` (amd64, arm64), Windows installer and ZIP (x64)
