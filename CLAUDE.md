# TreeUsage

Open-Source-Desktop-App (MIT), die die **Festplattenbelegung** visualisiert (wie TreeSize/WinDirStat).
Läuft auf **Windows und Linux (Hauptziel: Debian)**. Entwicklung durch eine einzelne Person.
Sprache: Kommunikation auf Deutsch, Code, Bezeichner, Kommentare und Commit-Messages auf Englisch.

## Stack
- .NET 8 (LTS), C# mit `Nullable` aktiviert, `TreatWarningsAsErrors`
- UI: Avalonia UI, MVVM mit CommunityToolkit.Mvvm, DI über Microsoft.Extensions.DependencyInjection
- Charts: eigenes Rendering ohne Chart-Bibliothek (entschieden in M3). Layout-Logik in `TreeUsage.Charts` (z. B. `PieLayout`), Zeichnen als Avalonia-Controls in `App/Controls` (`PieChart`, `BarFill`, `ChartSwatch`). Chart-ViewModels erben von `DirectoryChartViewModel` (Ordner, Metrik, Drilldown/Hoch); Umschalten der Ansicht über `MainWindowViewModel.ChartView`. Treemap ebenso: `TreemapLayout` (Squarified, verschachtelt, Mindestgröße/Zell-Limit) und `TreemapChart`, das die Kacheln in ein Bitmap rendert und beim Hover nur den Rahmen neu zeichnet. Färbung nach Ordner der ersten Ebene oder nach Dateiendung (je 8 Farben, Rest „Others“). ScottPlot ab 5.1 braucht Avalonia 12, daher nicht genutzt.
- Chart-Farben: `ThemePalette.ChartSeries` (8 Farben je Theme, ≥ 3:1 gegen Panel/Karte), Ressourcen `ChartSeries{n}Brush`, `ChartOthersBrush`, `ChartFreeBrush`.
- Persistenz: SQLite (Microsoft.Data.Sqlite) für die History
- Tests: xUnit, FluentAssertions, System.IO.Abstractions

## Solution-Struktur
```
TreeUsage.sln
src/
  TreeUsage.Core      Modelle (DirectoryNode, FileNode, DriveModel, ScanResult), IDiskScanner, Aggregation. Keine UI- oder OS-Abhängigkeit.
  TreeUsage.Platform  OS-spezifisch hinter Interfaces: Allocated Size, Laufwerke, Papierkorb/Löschen, Datei im Dateimanager öffnen.
  TreeUsage.Charts    Layout-Logik ohne UI: PieLayout, BarLayout, TreemapLayout.
  TreeUsage.Data      SQLite, History-Repository.
  TreeUsage.App       Avalonia: Views, ViewModels, Toolbar, Theming/ (Farbthemes), Settings/ (Benutzereinstellungen).
tests/
  TreeUsage.Tests
```
Abhängigkeitsrichtung: App -> Charts/Data/Platform -> Core. Core hängt von nichts ab.

## Funktionsumfang
- Ansichten: Pie Chart, Bar Chart, Treemap Chart (Wechsel ohne neuen Scan, alle lesen dasselbe Datenmodell)
- Layout: schlanke Toolbar (kein Ribbon), Verzeichnisbaum links mit Größe/Balken/Prozent, Laufwerksliste unten links, Diagramm rechts
- Tabs: Chart, Details, Extensions, Age of Files, Top Files, History (Users-Tab gestrichen). Alle Tabs zeigen den im Baum gewählten Ordner; Berechnung nur für den sichtbaren Tab, im Hintergrund und abbrechbar (`AnalysisTabViewModel`), Auswertungen in `Core/Analysis/FileStatistics`.
- History (M8): `TreeUsage.Data/History/SqliteHistoryRepository` (Microsoft.Data.Sqlite 8.0.34, MIT; SQLitePCLRaw Apache-2.0), Datei `~/.local/share/TreeUsage/history.db` (Windows `%LOCALAPPDATA%\TreeUsage`). Jeder Scan wird automatisch im Hintergrund gespeichert (abschaltbar, O4), nur Ordner ab 1 MiB (Pfade relativ zum Scan-Ordner mit `/`), pro Pfad die letzten N Scans (Standard 30). Schema-Version in `PRAGMA user_version`; neuere Schemas werden abgelehnt. Tests verwenden eine eigene Datenbank im Temp-Ordner, nie die echte.
- Tabellen mit `Avalonia.Controls.DataGrid` (MIT, 11.3.13 – eigene Versionierung, letzte 11.x); Farben über `DataGrid…Brush`-Schlüssel in `ThemeResources`. Feste Spalten mit `MinWidth = Width`, sonst quetscht das DataGrid sie statt horizontal zu scrollen.
- Dateien/Ordner löschen: nur in den Papierkorb, mit Bestätigungsdialog, Systempfade gesperrt
  - Pfadprüfung über `DeletionGuard` (Core) mit `PlatformProtectedPaths`; Pfade werden vorher mit `Core/Paths/PathNormalizer` vereinheitlicht (`/` → `\`, `\\?\`-Präfix, `..`, Punkte/Leerzeichen am Segmentende unter Windows): Wurzeln, Scan-Wurzel, `/home`, Home-Ordner, Systembäume (`/usr`, `/etc`, `/var`, … bzw. `C:\Windows`, Program Files, ProgramData) gesperrt.
  - Linux: eigene Freedesktop-Trash-Umsetzung (`FreedesktopTrash`), nie über Dateisystemgrenzen kopieren. Windows: `IFileOperation` (COM, eigener STA-Thread) ohne Dialoge; `PreDeleteItem` bricht ab, wenn das Objekt nicht in den Papierkorb ginge (scheitert statt endgültig zu löschen). Darauf allein ist kein Verlass: Bei einzelnen Dateien über dem Papierkorb-Limit kündigt die Shell den Papierkorb an, löscht endgültig und meldet Erfolg. Deshalb prüft `RecycleBinCapacity` die Größe vorher (unbekanntes Limit → ablehnen), und Erfolg gilt nur, wenn das Objekt im Papierkorb existiert.
  - Tests dürfen nie den echten Papierkorb des Benutzers verwenden (Fake-`ITrashEnvironment` bzw. eigener Trash im Temp-Ordner).
- Navigation: Zurück/Vor/Hoch über `NavigationHistory` (Alt+←/→/↑). Export: sichtbares Diagramm als PNG (2x).
- Bekannte Avalonia-Fallen beim Rendern in `RenderTargetBitmap` mit DPI ≠ 96: `DrawImage`-Quellrechteck ist in Pixeln (`TreemapChart.DrawBitmap` nutzen), `PushClip` wird in Pixeln angewendet (in Bitmaps nicht clippen), Text im Bitmap kann auf dem Desktop verrutschen (Text direkt im `Render` zeichnen). Headless-Tests laufen mit Skalierung 1 und sehen das nicht.
- Scan: zuerst normaler paralleler Scan; Windows-MFT-Direktzugriff erst in einer späteren Phase
- Referenz-UI: `TreeUsage_UI.png` (im Claude-Projekt „Software TreeUsage"), Nachbau nur sinngemäß

## UI-Bereiche (gemeinsame Begriffe)
- Verbindliche Bezeichnungen mit Kürzeln und Bildern: `docs/ui-bereiche.md`. Der Benutzer benennt Änderungswünsche mit diesen Kürzeln; in Antworten dieselben Kürzel verwenden.
- Kurzfassung: **A** Werkzeugleiste (A1 Pfadfeld, A2 Scan/Stop, A3 Größen-Schalter, A4 Refresh drives, A5 Options) · **B** Verzeichnisbaum (B1 Spaltenkopf, B2 Baumliste) · **C** Laufwerksliste · **S1** Laufwerks-Trenner, **S2** Haupttrenner · **D** Analysebereich (D1 Tab-Leiste; D2 Chart-Tab mit D2a Ansichts-Umschalter, D2b Export/Up, D2c Treemap-Färbung, D2d Diagrammfläche, D2e Hover-Zeile, D2f Legende; D3 Details mit D3a Kennzahlen, D3b Tabelle; D4 Extensions; D5 Age of Files; D6 Top Files; D7 History mit D7a Pfad, D7b Scan-Liste, D7c Vergleichsauswahl, D7d Änderungstabelle) · **E** Statusleiste · **O** Optionsdialog (O1–O4) · **L** Lösch-Bestätigung · **F** Fehlerdialog.
- Neue oder umgebaute Bereiche: `x:Name` vergeben, `docs/ui-bereiche.md` und die Bilder in `docs/images/` mitpflegen.

## Themes und Einstellungen
- Vier Farbthemes: Graphite & Emerald, Midnight & Azure, Nordic Light (einziges helles), Charcoal & Copper.
- Default ist `AppTheme.System`: folgt dem Dark Mode des Betriebssystems (dunkel → Graphite & Emerald, hell → Nordic Light) und reagiert auf Änderungen zur Laufzeit. Erkennung über Avalonias `PlatformSettings` (Linux: Freedesktop-Portal `color-scheme`).
- Farben stehen nur in `Theming/ThemePalette.cs`. `ThemeResources` erzeugt daraus die App-Brushes (`AppBackgroundBrush`, `TextPrimaryBrush`, `AccentBrush` …) und überschreibt die Fluent-Ressourcen (Buttons, TextBox, ToggleSwitch, ComboBox, ToolTip, `SystemAccentColor`). `ThemeService` setzt das Theme zur Laufzeit.
- In XAML keine festen Farben: immer `{DynamicResource …Brush}`. Neue Farbe = Feld in `ThemePalette` für alle vier Themes + Eintrag in `ThemeResources` (+ `AppBrushKeys`).
- Textgröße: eine Grundgröße (11–18 px, Standard 13) in O1, gespeichert als `FontSize`. `FontSizes` leitet daraus alle Größen ab (List = Basis, Control = +1, Header = −2, Small = −1, Title = +3, Large ≈ ×1,7, ChartLabel = −2,5, ListRowHeight = ×2); `FontService` setzt sie als Ressourcen. In XAML keine festen Schriftgrößen: immer `{DynamicResource …FontSize}`. Spaltenbreiten in Pixeln wachsen mit (`TreeColumns.Scale`, DataGrid-Spalten in `MainWindow.ApplyTextScale`, Tabellen nur wachsend).
- Kontraste werden in `ThemingTests` geprüft (Text ≥ 7:1, Sekundärtext/Warnung ≥ 4.5:1, Text auf Akzent ≥ 4.5:1); neue Paletten müssen das bestehen.
- Theme-Wahl im Optionsdialog (Toolbar „Options“), gespeichert als JSON über `JsonSettingsStore` in `~/.config/TreeUsage/settings.json` (Windows: `%APPDATA%\TreeUsage`). Fehlende oder kaputte Datei → Defaults, Speicherfehler brechen die App nicht ab.

## Fachliche Regeln
- Es gibt `Size` (logisch) und `Allocated` (auf dem Datenträger belegt). Windows: GetCompressedFileSize/Clustergröße. Linux: `st_blocks * 512`.
- Hardlinks nicht doppelt zählen. Symlinks, Junctions und Reparse Points nicht folgen (keine Endlosschleifen).
- Gesperrte Ordner überspringen und im Ergebnis markieren, nie abstürzen.
- Linux: Pseudo-Dateisysteme (`/proc`, `/sys`, `/dev`, `/run`) standardmäßig ausschließen.
- Scanner: `async`, mit `CancellationToken` und `IProgress<T>`, begrenzte Parallelität, UI-Updates gebündelt (ca. alle 100 ms).
- Pie: kleine Segmente zu „Others“ gruppieren, Schwellwert konfigurierbar. Freier Speicher als eigenes Segment.
- Dateisystemzugriff im Core nur über `System.IO.Abstractions`, damit alles testbar ist.

## Meilensteine (immer einzeln abarbeiten, je Meilenstein ein Commit/Branch)
- M0 Setup: Solution, Git, `.gitignore`, MIT-`LICENSE`, `.editorconfig`, CI (GitHub Actions, Matrix Windows+Ubuntu), DI-Gerüst
- M1 Scanner-Core: Modell, Scan mit Abbruch/Fortschritt, Size+Allocated, Hardlinks/Symlinks, Unit-Tests, kleiner CLI-Test
- M2 UI-Grundgerüst: Hauptfenster, Laufwerksliste, Pfadleiste, Scan-Button, Baum mit Balken/Prozent
- M3 Pie Chart (Others, Free Space, Drilldown per Klick)
- M4 Bar Chart (Top-N pro Ebene)
- M5 Treemap (SkiaSharp, Hover-Tooltip, Drilldown, Farbe nach Ordner oder Dateityp)
- M6 Komfort: Zurück/Vor/Hoch, Export (PNG), Einstellungen (ausgeschlossene Ordner, Scan-Parallelität, Ansicht merken), Löschen (Papierkorb). Zoom wurde gestrichen.
- M7 Tabs: Details, Extensions, Age of Files, Top Files (Users gestrichen)
- M8 History mit SQLite (Scans speichern und vergleichen): automatisch gespeichert, Ordner ab 1 MiB, Vergleich im History-Tab D7
- M9 Härtung, Windows-Installer, `.deb`, Doku: Fehler-Log + Fehlerdialog **F**, große Ordner im Baum (Sammel-Benachrichtigung), Windows-Pfade (`PathNormalizer`), Pakete (siehe „Release und Pakete“), Version 0.9.0
- Später: Windows-MFT-Turbo-Modus

MVP = M0 bis M5.

## Release und Pakete (M9)
- Version nur in `Directory.Build.props` (`<Version>`); Skripte und Workflow lesen sie dort. Änderungen in `CHANGELOG.md` pflegen (Abschnitt je Version, daraus entstehen die Release-Notizen).
- Alle Pakete self-contained (eigene .NET-Laufzeit), Ausgabe nach `artifacts/` (ignoriert).
  - `.deb` amd64 + arm64: `packaging/linux/build-deb.sh` (dpkg-deb, nach `/opt/treeusage`, Link `/usr/bin/treeusage`, `treeusage.desktop`, hicolor-Icons). Maintainer: Torsten Wöbke (überschreibbar mit `DEB_MAINTAINER`).
  - Windows x64: Inno Setup (`packaging/windows/treeusage.iss`, `build-windows.ps1`, nur unter Windows), Installation pro Benutzer ohne Adminrechte; die `AppId` nie ändern. Portables ZIP auch unter Linux: `packaging/windows/build-zip.sh`.
  - Icon: `packaging/icon/make-icons.py` (Pillow) erzeugt SVG/PNGs/ICO; die erzeugten Dateien liegen im Repo.
- Workflow `.github/workflows/release.yml`: manuell oder für Tags `v<version>`, baut alle Pakete mit Installations-Smoke-Tests und legt beim Tag ein GitHub-Release an.
- Fehler-Log: `Diagnostics/FileLog` (`~/.local/share/TreeUsage/logs/treeusage.log` bzw. `%LOCALAPPDATA%\TreeUsage\logs`), erst `Program.Main` schaltet es ein (Tests schreiben nie ins echte Log). `CrashHandler` fängt ungefangene Ausnahmen (UI-Thread: Fehlerdialog **F**, App läuft weiter). Gefangene Fehler, die der Benutzer sieht, zusätzlich mit `FileLog.Current.Warning` protokollieren.
- Windows-Code ist bisher nur kompiliert, nicht ausgeführt: Erst mit GitHub-Remote laufen CI und Release-Workflow auf Windows.

## Arbeitsweise
- Vor größeren Änderungen kurz den Ansatz nennen, bei echten Alternativen nachfragen.
- Nach jeder Änderung: `dotnet build` und `dotnet test` ausführen, Fehler beheben, bevor es weitergeht.
- Neue Logik bekommt Unit-Tests (Aggregation, Treemap-Layout: Flächensumme/Seitenverhältnisse, Scanner mit Fake-Dateisystem).
- Keine Plattformaufrufe (P/Invoke, `Mono.Posix`) außerhalb von `TreeUsage.Platform`.
- Löschfunktionen nie ohne Bestätigung und nie ohne Pfadprüfung implementieren.
- Kleine, thematisch saubere Commits (Conventional Commits, z. B. `feat(scanner): add allocated size on linux`).
- Keine neuen NuGet-Pakete ohne kurze Begründung und Lizenzprüfung (nur MIT/Apache/BSD-kompatibel).
- Tests, die Avalonia-Objekte erzeugen (Brushes, Controls, Fenster), laufen mit `[AvaloniaFact]`/`[AvaloniaTheory]`, sonst stören sie parallel laufende Headless-Tests (Fehler `fonts:SystemFonts`).
- Die eingebettete Inter-Schrift kennt kein `FontWeight="Medium"`; nur Normal, SemiBold, Bold verwenden (sonst Fallback auf Systemschriften, Headless-Tests schlagen fehl).
- Render-Tests legen PNGs unter `TestResults/` im Test-Ausgabeordner ab (`main-window.png`, `theme-*.png`) für die Sichtprüfung.

## Befehle
```
dotnet restore
dotnet build -c Release
dotnet test
dotnet run --project src/TreeUsage.App
```
