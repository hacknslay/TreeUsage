# UI-Bereiche von TreeUsage

Feste Bezeichnungen für alle Bereiche der Oberfläche. Bei Änderungswünschen das Kürzel nennen
(z. B. „in **D2b** den Up-Button nach links“), dann ist eindeutig, was gemeint ist.
Die Spalte „Im Code“ nennt den `x:Name` in `src/TreeUsage.App/Views/MainWindow.axaml` (bzw. das genannte Fenster).

![Hauptfenster mit Chart-Tab](images/ui-bereiche-chart.png)

![Hauptfenster mit Details-Tab](images/ui-bereiche-details.png)

## Hauptfenster

| Kürzel | Name | Inhalt | Im Code |
|---|---|---|---|
| **A** | Werkzeugleiste | Die eine Zeile ganz oben | `Toolbar` |
| A1 | Pfadfeld | „Path“, Eingabefeld und Browse… | `PathBox`, `BrowseButton` |
| A2 | Scan-Steuerung | Scan, Stop | `ScanButton`, `StopButton` |
| A3 | Größen-Schalter | Allocated size / Logical size | `SizeModeSwitch` |
| A4 | Laufwerke aktualisieren | Refresh drives | `RefreshDrivesButton` |
| A5 | Optionen | Öffnet den Optionsdialog (**O**) | `OptionsButton` |
| **B** | Verzeichnisbaum | Linke Seite oben | `LeftPanel` (oberer Teil) |
| B1 | Spaltenkopf | NAME, SIZE, Balken, % PARENT, FILES mit Ziehgriffen | `TreeHeader` |
| B2 | Baumliste | Zeilen mit Ordnern und Dateien, Kontextmenü „Move to trash“ | `TreeList` |
| **C** | Laufwerksliste | „DRIVES“ unten links | `DrivePanel`, `DriveList` |
| S1 | Laufwerks-Trenner | Waagerechter Trenner zwischen **B** und **C** | `DriveSplitter` |
| S2 | Haupttrenner | Senkrechter Trenner zwischen links und **D** | `MainSplitter` |
| **D** | Analysebereich | Rechte Seite mit Tabs | `AnalysisPanel`, `InfoTabs` |
| D1 | Tab-Leiste | Chart, Details, Extensions, Age of Files, Top Files, History | `InfoTabs` |
| **E** | Statusleiste | Unterste Zeile mit Scan-Status und Meldungen | `StatusBar` |

## Analysebereich (D) – Tabs

| Kürzel | Name | Inhalt | Im Code |
|---|---|---|---|
| **D2** | Chart-Tab | Diagramme | – |
| D2a | Ansichts-Umschalter | Pie, Bar, Treemap | `ChartViewSwitch` |
| D2b | Diagramm-Aktionen | Export PNG, Up | `ExportButton`, `UpButton` |
| D2c | Treemap-Färbung | Folders, File types (nur Treemap) | `TreemapColorSwitch` |
| D2d | Diagrammfläche | Kreis (`Pie`), Balken (`BarList`) oder Treemap (`Treemap`), jeweils mit Titelzeile darüber | `PieView`, `BarView`, `TreemapView` |
| D2e | Hover-Zeile | Pfad und Größe der Kachel unter der Maus (nur Treemap) | `TreemapHoverText` |
| D2f | Legende | Farben mit Namen und Größen (Pie: Liste unten, Treemap: Zeilen unten) | `Legend`, `TreemapLegend` |
| **D3** | Details-Tab | Eckdaten und Einträge des Ordners | – |
| D3a | Kennzahlen-Kacheln | Size, Allocated, Files, Folders, Last change, … | `DetailsSummary` |
| D3b | Details-Tabelle | Direkte Einträge des Ordners | `DetailsGrid` |
| **D4** | Extensions-Tab | Tabelle nach Dateiendung | `ExtensionsGrid` |
| **D5** | Age-of-Files-Tab | Altersklassen mit Balken | `AgeList` |
| **D6** | Top-Files-Tab | Tabelle der größten Dateien | `TopFilesGrid` |
| **D7** | History-Tab | Gespeicherte Scans und ihr Vergleich | `HistoryView` |
| D7a | Pfad-Auswahl | Pfad, dessen gespeicherte Scans gezeigt werden | `HistoryRootBox` |
| D7b | Scan-Liste | Gespeicherte Scans mit Datum, Größe als Balken (Verlauf), Dateien, Dauer | `HistoryScansGrid` |
| D7c | Vergleichsauswahl | „Compare … with …“ und die Zusammenfassung darunter | `HistoryOlderBox`, `HistoryNewerBox` |
| D7d | Änderungstabelle | Ordner mit BEFORE, AFTER, CHANGE, % (orange = mehr belegt, grün = frei geworden) | `HistoryChangesGrid` |

## Dialoge

| Kürzel | Name | Inhalt | Im Code |
|---|---|---|---|
| **O** | Optionsdialog | Fenster hinter **A5** | `Views/OptionsWindow.axaml` |
| O1 | Appearance | Theme, Textgröße (Grundgröße 11–18 px) | `ThemeBox`, `FontSizeSlider` |
| O2 | Charts | Pie-Schwellwert, Anzahl Balken | `ThresholdBox`, `BarCountBox` |
| O3 | Scan | Parallelität, ausgeschlossene Ordner | `ParallelismBox`, `ExcludedPathBox`, `ExcludedList` |
| O4 | History | Jeden Scan speichern, Anzahl Scans pro Pfad, Ort der Datenbank | `SaveEveryScanBox`, `HistoryKeepBox` |
| **L** | Lösch-Bestätigung | „Move to trash?“ | `Views/ConfirmDeleteWindow.axaml` |
| **F** | Fehlerdialog | „Something went wrong“ bei unerwarteten Fehlern: Meldung, Pfad der Log-Datei, Continue/Quit | `Views/ErrorWindow.axaml` (`ErrorMessageText`, `LogPathText`, `ContinueButton`, `QuitButton`) |

## Begriffe innerhalb der Bereiche

- **Zeile** = ein Eintrag in **B2**, **C** oder einer Tabelle (D3b, D4, D6, D7b, D7d).
- **Spalte** wird mit dem Kopftext benannt, z. B. „B1/SIZE“ oder „D6/FOLDER“.
- **Kachel** = ein Rechteck der Treemap in **D2d**; **Segment** = ein Kreisstück im Pie; **Balken** = eine Zeile im Bar-Diagramm.
- **Größenart** = der Zustand von **A3** (belegt oder logisch); alle Größen, Balken und Prozente richten sich danach.

Die Bilder werden mit Testdaten im unsichtbaren Testfenster (1600 × 1000) erzeugt. Kommen Bereiche dazu oder ändern sich,
bitte diese Datei und die Bilder mit aktualisieren.
