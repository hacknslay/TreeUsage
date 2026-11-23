# TreeUsage

TreeUsage is an open-source desktop application that visualizes disk usage
(similar to TreeSize or WinDirStat). It runs on Windows and Linux (primary target: Debian).

Status: early development.

## Features (planned)

- Fast parallel scan with logical size and allocated size
- Directory tree with size, bar and percentage
- Pie chart, bar chart and treemap views
- Extensions, users, file age and top files statistics
- Scan history (SQLite)

## Build

Requires the .NET 8 SDK.

```
dotnet restore
dotnet build -c Release
dotnet test
dotnet run --project src/TreeUsage.App
```

## License

MIT, see [LICENSE](LICENSE).
