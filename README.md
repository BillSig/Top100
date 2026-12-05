# Excel Editor - Top 100 Greatest Hits Manager

A WinForms application for managing and editing an Excel file containing your personal "Greatest Hits" song collection. This tool provides an intuitive interface for CRUD operations, row reordering, filtering, and linking each song to its media file on disk.

[![.NET](https://img.shields.io/badge/.NET-8.0-blue)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

## 📋 Overview

Excel Editor is a desktop application designed to manage a curated list of favorite songs stored in an Excel file. It provides a user-friendly grid interface with full CRUD functionality, row reordering, and advanced filtering options. Each song can be linked to an audio or video file, and those files can be renamed in bulk so that their names always follow the list.

## ✨ Features

### Current Version (v2.2.1)
- ✅ **Full CRUD Operations**: Create, Read, Update, and Delete records
- ✅ **Row Reordering**: Move songs up/down with visual feedback
- ✅ **Advanced Filtering**: Filter by band name, song title, and locked status
- ✅ **Instant or Manual Save**: Configurable save behavior via `appsettings.json`
- ✅ **Unsaved Changes Tracking**: Visual indicators (yellow highlight) for modified rows
- ✅ **Data Validation**: Configurable row limit enforcement with user warnings
- ✅ **Excel Format Support**: Compatible with `.xls` and `.xlsx` files
- ✅ **Logging**: Integrated Serilog for debugging and error tracking
- ✅ **Splash Screen**: Professional startup experience
- ✅ **File Path per Greatest Hit**: Link each song to its audio/video file
- ✅ **Match filepaths against a preselected folder**: Select a folder with songs and match them with the Greatest Hits list
- ✅ **Rename files**: Rename the linked files in bulk to `<Position> <Band> - <Song>`, keeping their extension
- ✅ **Unit Tests**: xUnit test project for the library (matching, renaming, file name rules, model)

### Data Model
Each record contains:
- **Position** (Integer): Row number/ranking
- **Band Name** (String): Artist or band name
- **Song Title** (String): Song name
- **Video Link** (String): URL to video (e.g., YouTube)
- **Locked** (Boolean): Generic flag indicating if the greatest hit row has been locked (correctly up to date). Set automatically to true when a file is matched to the song.
- **File Path** (String): Full path of the audio/video file linked to the song (optional)

Two names are computed from each record (they are not stored in Excel):
- **DisplayName**: `<Position> <Band> - <Song>`, with the position padded to three digits (e.g. `007 AC/DC - T.N.T.`)
- **TargetFileName**: the DisplayName made safe for a Windows file name. Characters Windows does not allow (`< > : " / \ | ? *` and control characters) are replaced with `_`, and trailing dots and spaces are removed (e.g. `007 AC_DC - T.N.T`)

## 🚀 Getting Started

### Prerequisites
- .NET 8.0 Runtime or SDK
- Windows OS (WinForms application)
- Excel file with the following structure:
  - First row: Header with column names
  - Columns: Position | Band | Song | Video Link | Locked | File Path
  - Maximum number of rows set by `MaxGreatestHitsCounter` (excluding header)

### Installation and Deployment

1. **Clone the repository**

2. **Build the solution**

3. **Run the application**

### Configuration

Edit `appsettings.json` to customize application behavior:

**Configuration Options:**
- `MaxGreatestHitsCounter`: Maximum allowed rows (default: 500)
- `ColumnsCounter`: Minimum number of columns expected in the header (default: 6)
- `SaveToExcelInstantly`: 
  - `true`: Auto-save after each operation
  - `false`: Manual save required (Save button)
- `UpdatePosition`: Allows the Position to be changed from the edit dialog

## 📖 Usage

### Loading an Excel File
1. Click **Load Excel file** button
2. Select your `.xlsx` or `.xls` file
3. The grid will display all records from the first sheet

### Editing a Record
1. **Double-click** any row to open the edit dialog
2. Modify fields (including Position since v2.0)
3. Click **OK** to stage changes or **Cancel** to discard
4. Modified rows appear with **yellow background**
5. Click **Save file** to save or **Discard Changes** to revert

### Adding a New Record
1. Select a row (new record will insert at this position)
2. Click **+** button
3. Fill in the details in the dialog
4. Click **OK** to insert the record
5. All subsequent rows will be automatically renumbered

### Deleting a Record
1. Select the row to delete
2. Click **-** button
3. Confirm the deletion
4. All subsequent rows will be automatically renumbered

### Reordering Records
1. Select a row
2. Use **Up** ↑ or **Down** ↓ arrow buttons
3. Rows swap positions (Position column remains sequential)
4. Click **Save file** to save changes
5. Alternatively, open a row by double clicking on it and change the Position.
6. When records are reordered, the user needs to perform a "Rename Files" procedure to update the associated filepaths. Check section "Renaming files (Bulk)" for details.

### Filtering Records
1. Enter search terms in:
   - **Band** textbox (partial match)
   - **Song** textbox (partial match)
   - **Filepath is locked** checkbox (Checked/Unchecked/Indeterminate)
2. Click **Filter** to apply
3. Click **Clear** to reset filters

### Associating file path to Greatest Hit
1. Open a Greatest Hit by double clicking on it.
2. Click on File Path to select a media file and click OK
3. Click **OK** to update the record

### Associating file path to Greatest Hit (Bulk)
1. Load an excel file
2. Click on **Update filepaths** button
3. Select a path where audio and video files exist and click **OK**
4. If the Excel file has unsaved changes, it is saved before the procedure starts
5. Application will search the selected folder (and its subfolders) and match the files with **Band** and **Song Title** of the Greatest Hits
6. Only Greatest Hits that are **not locked** take part. Every matched Greatest Hit gets its File Path and is marked as **locked**
7. A summary shows how many items were matched and unmatched

### Renaming files (Bulk)
1. Load an excel file
2. Click on **Rename files** button
3. Confirm the number of files that will be renamed
4. If the Excel file has unsaved changes, it is saved before the procedure starts
5. Every Greatest Hit that is **locked** and has a **File Path** has its file renamed to its **TargetFileName**. The file stays in the same folder and keeps its extension (e.g. `acdc tnt.mp4` → `007 AC_DC - T.N.T.mp4`)
6. The File Path of each renamed Greatest Hit is updated and the Excel file is **saved automatically**, so it never points to the old file names
7. A summary shows how many files were renamed, how many already had the correct name and how many failed. Details of each failure are written to the log

Things to know about renaming:
- Files can safely swap names (e.g. after moving a song up or down), because every file is first moved to a temporary name and then to its final name
- A file is **not** renamed, and is reported as a failure, when:
  - the file no longer exists
  - another file that is not part of the procedure already has the target name
  - two Greatest Hits would end up with the same file name
  - the file is in use (e.g. open in a media player)
- If a file cannot take its final name, it is moved back to its original name
- The first rename after upgrading to v2.2.0 renames every linked file, because positions are now padded to three digits (`1 ABBA - SOS` → `001 ABBA - SOS`)

> **Note:** Editing, reordering, adding, and deleting are disabled while filters are active. Clear filters first.

### Key Features Implementation

#### Change Tracking
- In-memory `DataTable` for grid operations
- `List<GreatestHitModel>` for business logic
- Visual feedback with yellow row highlighting
- Enable/disable Save button based on state

#### Excel Operations
- Read: Load entire first sheet into `DataTable`
- Write: Overwrite Excel file with current `DataTable` state
- Validation: Row count, header presence, column count
- Format Support: Auto-detection of `.xls` vs `.xlsx`
- Update File Path column of rows based on specified folder that contains audio and video files

#### File Operations
- `FilePathMatcher` (service): scans the selected folder once, then matches each item whose search tokens (Band, Song Title) are all found in a file name
- `FilePathRenamer` (service): renames the linked files in two phases (source → temporary name → target), with rollback on failure
- `FileNameSanitizer` (utility): the single place that turns a name into a valid Windows file name
- `IHasSearchableFilePath` / `IHasRenamableFilePath` (abstractions): the services work through these interfaces and do not depend on `GreatestHitModel`
- Both procedures run on a background thread (`Task.Run`) and report progress to a progress bar, so the window stays responsive. Other actions are disabled while they run

#### Data Integrity
- Position column auto-renumbering on insert/delete
- Row swapping maintains sequential positions
- Filter state prevents conflicting operations
- Unsaved changes prompt on file load and application exit
- Excel file is saved before and after renaming, so the file paths in Excel always match the files on disk

### Project Structure
- **ExcelEditor**: WinForms application (forms, configuration, logging)
- **ExcelEditorLibrary**: UI-independent code
  - `Abstractions`: `IHasSearchableFilePath`, `IHasRenamableFilePath`
  - `Models`: `GreatestHitModel`
  - `Services`: `FilePathMatcher`, `FilePathRenamer`
  - `Utilities`: `FileNameSanitizer`
- **ExcelEditorLibrary.Tests**: xUnit tests for the library

## 🧪 Testing

Run all tests from the solution folder:

```
dotnet test
```

or from Visual Studio's **Test Explorer**.

| Test class | Covers |
|---|---|
| `FilePathMatcherTests` | Matching files by Band and Song Title, unmatched items, progress reporting |
| `FilePathRenamerTests` | Renaming and keeping extensions, already-named files, case-only renames, name swaps and chains, conflicts, missing and locked files, rollback, progress reporting |
| `FileNameSanitizerTests` | Replacing invalid characters, trimming, valid names left unchanged, empty names |
| `GreatestHitModelTests` | Position padding, DisplayName and TargetFileName |

Tests create their files in a temporary folder that is deleted afterwards. The tests that lock files only run on Windows.

## 📚 Version History

### v2.2.0 (Current)
**Rename files**: The user can run a batch procedure that renames the files linked to the Greatest Hits to `<Position> <Band> - <Song>`, keeping each file's extension. The procedure runs only for the Greatest Hits that are associated with a file and are set to Locked. Files that swap names are handled safely, failures are reported and logged, and the Excel file is saved automatically afterwards.
- **Padded positions**: Positions in file names are padded to three digits (`001`, `042`) so files sort correctly in Windows Explorer
- **Valid file names**: Characters Windows does not allow in file names are replaced with `_`
- **Unit tests**: Tests added for renaming, file name rules and the Greatest Hit model

### v2.1.4
**A file path is associated to a Greatest Hit**, so that a link can be made to the actual video file (if provided by the user)
**Procedure to match filepaths against a preselected folder.** User can now select a folder with music songs and videos and match the name of the songs against the list of Greatest Hits. As a result the filepath is associated with the greatest hit and it is considered as locked.

### v1.2.0
**User can update row position of a track**: Editing the row of a row causes affected rows to be updated as well

### v1.1.0
**Major Feature Addition: Full CRUD Support**
- ➕ **Add Record**: Insert new records at any position with automatic renumbering
- 🗑️ **Delete Record**: Remove records with confirmation and automatic renumbering
- 🔍 **Advanced Filtering**: Multi-criteria filtering by band, song, and viewed status
- 🎨 **UX Improvements**: Visual feedback for unsaved changes (yellow highlight)
- ⚙️ **Configurable Auto-Save**: Toggle instant save vs. manual save mode
- 🔒 **Filter Safety**: Prevent editing operations while filters are active
- 📝 **Logging Integration**: Comprehensive Serilog implementation

**Breaking Changes:**
- Configuration now required in `appsettings.json`
- `SaveToExcelInstantly` parameter added

### v1.0.0 (Initial Release)
**Core Functionality**
- 📂 **Load Excel File**: Open `.xlsx` and `.xls` files
- ✏️ **Edit Records**: Double-click to edit, with OK/Cancel dialog
- 🔄 **Reorder Rows**: Move records up/down with arrow buttons
- 💾 **Manual Save**: Update button to commit all changes
- ❌ **Discard Changes**: Revert all unsaved modifications
- ⚠️ **Validation**: 500-row limit enforcement
- 🔔 **Unsaved Changes Warning**: Alerts on file load and app exit

**Technical Stack (v1.0.0):**
- WinForms on .NET 8
- NPOI for Excel operations
- Manual save workflow
- Basic grid display with row selection

**Limitations (v1.0.0):**
- No add/delete functionality
- No filtering or search capabilities
- Manual save only (no auto-save option)
- Limited validation and error handling

## 🔮 Roadmap

### Planned Features
- [X] **Precise Row Upsertion**: Insert or update at exact position with UI input
  ~~- Fix bug: click on position 1 -> Press +, add new file at position 10. ~~
- [X] **Associate physical path with GreatestHit**
  -	Update Greatest Hit model
	- Set path for videos
	- Search video path with Band and Song Title to see if there is such a video and link it
- [X] **Batch procedure**: Rename physical files according to GreatestHit
	- Excel should be saved first
- [ ] **Export Options**: Export to CSV, JSON formats
- [ ] **Import from URL**: Auto-fetch video metadata from URLs
- [ ] **Dark Mode**: Theme support
- [ ] **Database Backend**: Option to save data to SQL database instead of Excel
- [ ] **Undo/Redo**: Operation history management
- [ ] **Bulk Operations**: Multi-row selection and batch editing

### Known Issues
- Filters must be cleared before CRUD operations
- Large files (more rows than `MaxGreatestHitsCounter`) are rejected entirely (no partial load)
- Renamed files cannot be renamed back from within the application

## 🤝 Contributing

Contributions are welcome! Please follow these guidelines:
1. Fork the repository
2. Create a feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

## 📄 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## 🙏 Acknowledgments

- [NPOI](https://github.com/nissl-lab/npoi) - .NET Excel library
- [Serilog](https://serilog.net/) - Logging framework
- README file developed with assistance from ChatGPT

## 📧 Contact

**Project Maintainer**: BillSig  
**Repository**: [https://github.com/BillSig/Top100](https://github.com/BillSig/Top100)

---

**Note**: This application is designed for personal use to manage a curated music collection. Excel file location references and video storage paths are configured for local development environments.
