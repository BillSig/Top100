using ExcelEditorLibrary.Abstractions;
using ExcelEditorLibrary.Models;
using ExcelEditorLibrary.Services;
using NPOI.SS.UserModel;
using Serilog;
using System.Data;
using System.Reflection;
using System.Text.Json;
using System.Web;

namespace ExcelEditor
{
    public partial class FrmMain : Form
    {
        private string excelPath;
        private DataTable table;
        private List<GreatestHitModel> greatestHits = new();
        private bool hasUnsavedChanges = false;
        private AppConfig appConfig;

        public FrmMain()
        {
            InitializeComponent();
        }

        private void FrmMain_Load(object sender, EventArgs e)
        {
            // Read version from Assembly (setup in project file)
            ShowVersion();

            // Read appsettings from file
            ReadConfiguration();

            if (appConfig != null)
            {
                UpdateButtons(false, true);
                UpdateArrows(false);
                EnableProgressPanel(false);
            }
            else
            {
                Close(); // Close app if config cannot be loaded
            }
        }

        private void EnableProgressPanel(bool enable)
        {
            pnlProgress.Visible = enable;
        }

        private void ShowVersion()
        {
            this.Text = $"Excel Editor - {GetDefaultApplicationVersion()}";
            //this.Text = $"Excel Editor - {GetApplicationVersionFromGithub()}";
        }

        private string GetDefaultApplicationVersion()
        {
            // Add the following line in project file in version's PropertyGroup:
            // <IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>

            // For release versions, edit the version in project file in version's PropertyGroup:
            // <InformationalVersion>$(Version)</InformationalVersion>

            // For development versions, edit the version in project file in version's PropertyGroup:
            // <InformationalVersion>$(Version)-dev-$([System.DateTime]::Now.ToString("yyyyMMdd.HHmmss"))</InformationalVersion>
            return Application.ProductVersion;
        }

        private string GetApplicationVersionFromGithub()
        {
            // Include last GitHub commit SHA in version:

            // Add the following line in project file in version's PropertyGroup:
            // <IncludeSourceRevisionInInformationalVersion>true</IncludeSourceRevisionInInformationalVersion>

            string versionStr = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
            return versionStr;
        }

        private void ReadConfiguration()
        {
            try
            {
                if (!LoadConfig("appsettings.json", out appConfig))
                {
                    string msg = "Configuration file not found. Using default settings.";
                    Log.Warning(msg);
                    MessageBox.Show(msg,
                        "Configuration Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                string msg = $"Error loading configuration: {ex.Message}";
                Log.Error(msg);
                MessageBox.Show(msg,
                    "Configuration Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private bool LoadConfig(string path, out AppConfig appConfig)
        {
            if (!File.Exists(path))
            {
                appConfig = new AppConfig();
                return false; // return default config if file is missing
            }

            var json = File.ReadAllText(path);
            appConfig = JsonSerializer.Deserialize<AppConfig>(json);

            return true;
        }

        private void btnOpen_Click(object sender, EventArgs e)
        {
            if (hasUnsavedChanges)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Save file first!",
                    "Unsaved Changes",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using var dlg = new OpenFileDialog()
            {
                Filter = "Excel Files|*.xlsx;*.xls",
                Title = "Select an Excel file"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            excelPath = dlg.FileName;
            txtFileName.Text = excelPath;
            if (LoadExcelToGrid(excelPath))
            {
                LoadGreatestHits();
                UpdateButtons(hasUnsavedChanges, false);
            }
        }

        private void LoadGreatestHits()
        {
            greatestHits.Clear();

            foreach (DataRow dr in table.Rows)
            {
                try
                {
                    greatestHits.Add(new GreatestHitModel
                    {
                        Position = dr[0] == DBNull.Value || string.IsNullOrWhiteSpace(dr[0].ToString()) ? 0 : Convert.ToInt32(dr[0]),
                        BandName = dr[1].ToString(),
                        SongTitle = dr[2].ToString(),
                        VideoLink = dr[3].ToString(),
                        IsLocked = dr[4] != DBNull.Value && Convert.ToInt32(dr[4]) == 1,
                        FilePath = dr[5] is string s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null
                    });
                }
                catch (Exception ex)
                {
                    string msg = $"There was an error while parsing excel file in line {dr[0].ToString()}. Fix the file and reopen! Error: {ex.Message}";
                    Log.Error(msg, ex);
                    MessageBox.Show(msg, "Error", MessageBoxButtons.OK);
                }
            }
        }

        private bool LoadExcelToGrid(string excelPath)
        {
            IWorkbook wb;
            using (var fs = new FileStream(excelPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                // WorkbookFactory auto-detects .xls vs .xlsx
                wb = WorkbookFactory.Create(fs);
            }

            var sheet = wb.GetSheetAt(0);
            if (!ValidateSheet(sheet, out var errors))
            {
                MessageBox.Show(string.Join(Environment.NewLine, errors), "Invalid Format", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            var dt = new DataTable(sheet.SheetName);

            // Header row
            var headerRow = sheet.GetRow(sheet.FirstRowNum);
            if (headerRow == null)
            {
                MessageBox.Show("Header row not found.", "Invalid Format", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            // Map source Excel column indexes -> DataTable column indexes
            var sourceColumnIndexes = new List<int>();

            for (int c = headerRow.FirstCellNum; c < headerRow.LastCellNum; c++)
            {
                var headerCell = headerRow.GetCell(c, MissingCellPolicy.RETURN_BLANK_AS_NULL);
                var headerText = headerCell?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(headerText))
                {
                    continue;
                }

                // Stop when helper/generated "Column..." headers begin
                if (headerText.Contains("Column", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                // Set the first column ("Position") as int, others as string
                if (dt.Columns.Count == 0)
                {
                    dt.Columns.Add(headerText, typeof(int)); // Position
                }
                else
                {
                    dt.Columns.Add(headerText, typeof(string));
                }

                sourceColumnIndexes.Add(c);

                // TODO: hard-limit to configured expected columns
                //if (dt.Columns.Count >= appConfig.ColumnsCounter)
                //{
                //    break;
                //}
            }

            if (dt.Columns.Count < appConfig.ColumnsCounter)
            {
                MessageBox.Show(
                    $"The header row must contain at least {appConfig.ColumnsCounter} usable columns.",
                    "Invalid Format",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return false;
            }

            // Data rows
            for (int r = sheet.FirstRowNum + 1; r <= sheet.LastRowNum; r++)
            {
                var row = sheet.GetRow(r);
                if (row == null)
                {
                    continue; // skip empty row object
                }

                bool isEmpty = true;
                var dr = dt.NewRow();

                for (int i = 0; i < sourceColumnIndexes.Count; i++)
                {
                    int sourceCol = sourceColumnIndexes[i];
                    var cell = row.GetCell(sourceCol, MissingCellPolicy.RETURN_BLANK_AS_NULL);

                    if (cell != null && !string.IsNullOrWhiteSpace(cell.ToString()))
                    {
                        isEmpty = false;
                    }

                    if (cell == null)
                    {
                        continue;
                    }

                    if (i == 0)
                    {
                        // Parse as int for the "Position" column
                        if (int.TryParse(cell.ToString(), out int pos))
                        {
                            dr[i] = pos;
                        }
                        else
                        {
                            dr[i] = DBNull.Value;
                        }
                    }
                    else
                    {
                        dr[i] = cell.ToString();
                    }
                }

                if (!isEmpty)
                {
                    dt.Rows.Add(dr);
                }
            }

            table = dt;
            grdMain.DataSource = table;
            return true;
        }

        private bool ValidateSheet(ISheet sheet, out string[] errors)
        {
            var errorList = new List<string>();

            if (sheet == null)
            {
                string msg = "The selected Excel file does not contain any sheets.";
                Log.Warning("Operation: {function} {msg}", nameof(ValidateSheet), msg);
                errorList.Add(msg);
            }
            else
            {
                var headerRow = sheet.GetRow(sheet.FirstRowNum);

                if (headerRow == null)
                {
                    string msg = "The selected Excel file does not contain a header row. Please select a valid file.";
                    Log.Warning("Operation: {function} {msg}", nameof(ValidateSheet), msg);
                    errorList.Add(msg);
                }
                else
                {
                    if (headerRow.LastCellNum < appConfig.ColumnsCounter)
                    {
                        string msg = $"The header row must contain at least {appConfig.ColumnsCounter} columns.";
                        Log.Warning("Operation: {function} {msg}", nameof(ValidateSheet), msg);
                        errorList.Add(msg);
                    }
                }

                if (sheet.Count() > appConfig.MaxGreatestHitsCounter)
                {
                    string msg = $"The selected Excel file contains more than {appConfig.MaxGreatestHitsCounter} rows.";
                    Log.Warning("Operation: {function} {msg}", nameof(ValidateSheet), msg);
                    errorList.Add(msg);
                }
            }

            errors = errorList.ToArray();
            return errors.Length == 0;
        }

        private void Grid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            EditRow(sender, e);
        }

        private void EditRow(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return; // header

            ///// Get selected row directly from in-memory excel file
            //GreatestHitModel currentGreatestHit = GetSelectedGreatestHit(e.RowIndex);

            //// Get selected row from the list (no filter)
            ////GreatestHitModel currentGreatestHit = greatestHits[e.RowIndex];

            // Get the actual DataRow from either DataTable or DataView
            DataRow dataRow = GetDataRowFromGrid(e.RowIndex);
            if (dataRow == null) return;

            // Get position to find the correct item in greatestHits list
            // It is named oldPosition because it may be changed by the user
            int oldPosition = dataRow[0] == DBNull.Value || string.IsNullOrWhiteSpace(dataRow[0].ToString())
                ? 0
                : Convert.ToInt32(dataRow[0]);

            if (oldPosition <= 0 || oldPosition > greatestHits.Count)
            {
                MessageBox.Show("Invalid position value.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            GreatestHitModel currentGreatestHit = greatestHits[oldPosition - 1];

            // show edit form
            using var editForm = new FrmEditRow(currentGreatestHit, appConfig.UpdatePosition, greatestHits.Count);
            var result = editForm.ShowDialog();
            if (result == DialogResult.OK)
            {
                int newPosition = currentGreatestHit.Position;
                bool positionChanged = appConfig.UpdatePosition && newPosition != oldPosition;

                // Update the underlying DataTable row (not the filtered view index)
                int tableRowIndex = table.Rows.IndexOf(dataRow);
                table.Rows[tableRowIndex][0] = currentGreatestHit.Position;
                table.Rows[tableRowIndex][1] = currentGreatestHit.BandName;
                table.Rows[tableRowIndex][2] = currentGreatestHit.SongTitle;
                table.Rows[tableRowIndex][3] = currentGreatestHit.VideoLink;
                table.Rows[tableRowIndex][4] = currentGreatestHit.IsLocked ? 1 : 0;
                table.Rows[tableRowIndex][5] = string.IsNullOrWhiteSpace(currentGreatestHit.FilePath) ? null : currentGreatestHit.FilePath;

                if (positionChanged)
                {
                    MoveGreatestHit(oldPosition, newPosition);
                    RebuildTableFromGreatestHits();
                }
                else
                {
                    UpdateTableRowFromGreatestHit(oldPosition - 1, currentGreatestHit);
                }

                hasUnsavedChanges = true;

                // Save Excel file depending on global parameter
                if (appConfig.SaveToExcelInstantly)
                {
                    if (SaveRow(tableRowIndex, out var error))
                    {
                        hasUnsavedChanges = false;
                    }
                }

                //UpdateUIRow(e.RowIndex, hasUnsavedChanges);

                UpdateButtons(hasUnsavedChanges, false);
                MarkChangedRange(Math.Min(oldPosition, newPosition) - 1, Math.Max(oldPosition, newPosition) - 1, hasUnsavedChanges);
                grdMain.Refresh();
            }
        }

        private void MoveGreatestHit(int oldPosition, int newPosition)
        {
            if (oldPosition == newPosition) return;

            var moved = greatestHits[oldPosition - 1];
            greatestHits.RemoveAt(oldPosition - 1);
            greatestHits.Insert(newPosition - 1, moved);

            if (oldPosition < newPosition)
            {
                for (int i = oldPosition; i < newPosition; i++)
                {
                    greatestHits[i - 1].Position = i;
                }
            }
            else
            {
                for (int i = oldPosition; i > newPosition; i--)
                {
                    greatestHits[i - 1].Position = i;
                }
            }

        }

        private void RebuildTableFromGreatestHits()
        {
            table.Rows.Clear();

            foreach (var hit in greatestHits)
            {
                var row = table.NewRow();
                row[0] = hit.Position;
                row[1] = hit.BandName;
                row[2] = hit.SongTitle;
                row[3] = hit.VideoLink;
                row[4] = hit.IsLocked ? 1 : 0;
                row[5] = string.IsNullOrWhiteSpace(hit.FilePath) ? null : hit.FilePath;
                table.Rows.Add(row);
            }
        }

        private void UpdateTableRowFromGreatestHit(int tableRowIndex, GreatestHitModel hit)
        {
            table.Rows[tableRowIndex][0] = hit.Position;
            table.Rows[tableRowIndex][1] = hit.BandName;
            table.Rows[tableRowIndex][2] = hit.SongTitle;
            table.Rows[tableRowIndex][3] = hit.VideoLink;
            table.Rows[tableRowIndex][4] = hit.IsLocked ? 1 : 0;
            table.Rows[tableRowIndex][5] = string.IsNullOrWhiteSpace(hit.FilePath) ? null : hit.FilePath;
        }

        private void MarkChangedRange(int startRowIndex, int endRowIndex, bool changed)
        {
            int start = Math.Max(0, startRowIndex);
            int end = Math.Min(grdMain.Rows.Count - 1, endRowIndex);

            for (int i = start; i <= end; i++)
            {
                grdMain.Rows[i].DefaultCellStyle.BackColor = changed ? Color.LightYellow : Color.White;
            }
        }

        private DataRow GetDataRowFromGrid(int gridRowIndex)
        {
            if (grdMain.DataSource is DataView dataView)
            {
                // When filtered, DataSource is a DataView
                return dataView[gridRowIndex].Row;
            }
            else if (grdMain.DataSource is DataTable dataTable)
            {
                // When not filtered, DataSource is a DataTable
                return dataTable.Rows[gridRowIndex];
            }

            return null;
        }

        private void UpdateUIRow(int rowIndex, bool recordhasChanged)
        {
            hasUnsavedChanges = recordhasChanged;
            UpdateButtons(recordhasChanged, false);
            if (recordhasChanged)
            {
                grdMain.Rows[rowIndex].DefaultCellStyle.BackColor = Color.LightYellow;
            }
            else
            {
                grdMain.Rows[rowIndex].DefaultCellStyle.BackColor = Color.White;
            }
        }

        private GreatestHitModel GetSelectedGreatestHit(int rowIndex)
        {
            // grab current values
            var selectedRow = table.Rows[rowIndex]
                                   .ItemArray
                                   .Select(o => o?.ToString() ?? "")
                                   .ToList();
            GreatestHitModel currentGreatestHit = new GreatestHitModel()
            {
                Position = int.Parse(selectedRow[0]),
                BandName = selectedRow[1],
                SongTitle = selectedRow[2],
                VideoLink = selectedRow[3],
                IsLocked = int.Parse(selectedRow[4]) == 1
            };

            return currentGreatestHit;
        }

        private bool SaveRow(int rowIndex, out string error)
        {
            bool result = false;
            error = string.Empty;

            try
            {
                IWorkbook wb;
                using (var fs = new FileStream(excelPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    wb = WorkbookFactory.Create(fs);

                var sheet = wb.GetSheetAt(0);
                int hdrRow = sheet.FirstRowNum;
                int sheetRow = hdrRow + 1 + rowIndex;

                // Get row from sheet or create a new one
                var row = sheet.GetRow(sheetRow) ?? sheet.CreateRow(sheetRow);

                // Update cells of the row.
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    // Set the cell of the row with the value of the in-memory cell value.

                    //// If the cell doesn't exist, nothing happens.
                    //row.GetCell(c)?.SetCellValue(table.Rows[rowIndex][c]?.ToString() ?? "");

                    // If the cell doesn't exist it is first created
                    var cell = row.GetCell(c) ?? row.CreateCell(c);
                    cell.SetCellValue(table.Rows[rowIndex][c]?.ToString() ?? "");
                }

                // overwrite file
                using var outFs = new FileStream(excelPath, FileMode.Create, FileAccess.Write);
                wb.Write(outFs);

                result = true;
            }
            catch (Exception ex)
            {
                string msg = $"File was not saved: {ex.Message}";
                Log.Error(msg, ex);
                error = msg;
            }

            return result;
        }

        private bool SaveGridToExcel(string path)
        {
            bool result = false;

            try
            {
                IWorkbook wb;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    wb = WorkbookFactory.Create(fs);

                var sheet = wb.GetSheetAt(0);
                if (!ValidateSheet(sheet, out var errors))
                {
                    MessageBox.Show(string.Join(Environment.NewLine, errors), "Invalid Format", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                int rowCount = table.Rows.Count;

                // Clear out existing data rows (but keep header)
                for (int r = sheet.LastRowNum; r > sheet.FirstRowNum; r--)
                    sheet.RemoveRow(sheet.GetRow(r));

                // Write updated rows
                for (int i = 0; i < rowCount; i++)
                {
                    var dr = table.Rows[i];
                    var row = sheet.CreateRow(i + sheet.FirstRowNum + 1);
                    for (int c = 0; c < table.Columns.Count; c++)
                        row.CreateCell(c).SetCellValue(dr[c]?.ToString() ?? "");
                }

                // Overwrite file
                using var outFs = new FileStream(path, FileMode.Create, FileAccess.Write);
                wb.Write(outFs);
                result = true;
            }
            catch (Exception ex)
            {
                string msg = $"Error while saving excel file: {ex.Message}";
                Log.Error(msg, ex);
                MessageBox.Show(msg);
            }

            return result;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            SaveGridToExcel(excelPath, false);
        }

        private bool SaveGridToExcel(string excelPath, bool mute)
        {
            bool result = false;
            if (SaveGridToExcel(excelPath))
            {
                if (!mute)
                {
                    MessageBox.Show("Excel file saved successfully!", "Success", MessageBoxButtons.OK);
                }

                UpdateButtons(false, false);
                foreach (DataGridViewRow row in grdMain.Rows)
                {
                    row.DefaultCellStyle.BackColor = Color.White;
                }

                result = true;
            }

            return result;
        }

        private void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (hasUnsavedChanges)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Do you want to save before exiting?",
                    "Unsaved Changes",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Warning);

                if (result == DialogResult.Yes)
                {
                    if (!SaveGridToExcel(excelPath))
                    {
                        // If save failed, cancel closing
                        e.Cancel = true;
                    }
                }
                else if (result == DialogResult.Cancel)
                {
                    e.Cancel = true;
                }

                // If No, just close without saving
            }
        }

        private void btnDiscard_Click(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                    "Are you sure that you want to discard unsaved changes? This action cannot be undone.",
                    "Unsaved Changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                LoadExcelToGrid(excelPath);
                UpdateButtons(false, false);
            }
        }

        private void UpdateButtons(bool hasChanges, bool isFirstRun)
        {
            hasUnsavedChanges = hasChanges;
            btnSave.Enabled = hasChanges;
            btnDiscard.Enabled = hasChanges;

            txtBand.Enabled = !isFirstRun;
            txtSong.Enabled = !isFirstRun;
            chkIsLocked.Enabled = !isFirstRun;
            btnFilter.Enabled = !isFirstRun;
            btnClear.Enabled = !isFirstRun;
            btnAdd.Enabled = !isFirstRun;
            btnDelete.Enabled = !isFirstRun;
            btnUpdateFilepaths.Enabled = !isFirstRun;
            btnRenameFiles.Enabled = !isFirstRun;
        }

        private void UpdateArrows(bool isRowSelected)
        {
            btnMoveDown.Enabled = isRowSelected;
            btnMoveUp.Enabled = isRowSelected;
        }

        private void grdMain_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            bool isRowSelected = e.RowIndex >= 0;
            UpdateArrows(isRowSelected);

            // Also enable/disable Delete button based on selection
            btnDelete.Enabled = isRowSelected && !string.IsNullOrEmpty(excelPath);
        }

        private void btnMoveUp_Click(object sender, EventArgs e)
        {
            if (IsFiltered())
            {
                MessageBox.Show("Cannot move rows while filter is active. Please clear filters first.",
                    "Filter Active", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (grdMain.CurrentCell == null) return;
            int rowIndex = grdMain.CurrentCell.RowIndex;

            // Only allow moving if not header and not the first data row
            if (rowIndex < 1) return;

            SwapRowData(rowIndex, rowIndex - 1);

            // Swap in greatestHits except Position
            SwapGreatestHitData(rowIndex, rowIndex - 1);

            UpdateUIRow(rowIndex, hasUnsavedChanges);
            UpdateUIRow(rowIndex - 1, hasUnsavedChanges);

            grdMain.ClearSelection();
            grdMain.Rows[rowIndex - 1].Selected = true;
            grdMain.CurrentCell = grdMain.Rows[rowIndex - 1].Cells[0];

            // Save Excel file depending on global parameter
            // rowIndex should be underlying DataTable row (not the filtered view index)
            if (appConfig.SaveToExcelInstantly)
            {
                if (SaveRow(rowIndex, out var error))
                {
                    if (SaveRow(rowIndex - 1, out var error2))
                    {
                        hasUnsavedChanges = false;
                        UpdateUIRow(rowIndex, hasUnsavedChanges);
                        UpdateUIRow(rowIndex - 1, hasUnsavedChanges);
                    }
                }
            }

            UpdateButtons(hasUnsavedChanges, false);
        }

        private void btnMoveDown_Click(object sender, EventArgs e)
        {
            if (IsFiltered())
            {
                MessageBox.Show("Cannot move rows while filter is active. Please clear filters first.",
                    "Filter Active", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (grdMain.CurrentRow == null) return;
            int rowIndex = grdMain.CurrentRow.Index;

            // Only allow moving if not header and not the last row
            if (rowIndex < 0 || rowIndex >= table.Rows.Count - 1) return;

            SwapRowData(rowIndex, rowIndex + 1);

            // Swap in greatestHits except Position
            SwapGreatestHitData(rowIndex, rowIndex + 1);

            hasUnsavedChanges = true;
            UpdateUIRow(rowIndex, hasUnsavedChanges);
            UpdateUIRow(rowIndex + 1, hasUnsavedChanges);

            grdMain.ClearSelection();
            grdMain.Rows[rowIndex + 1].Selected = true;
            grdMain.CurrentCell = grdMain.Rows[rowIndex + 1].Cells[0];

            // Save Excel file depending on global parameter
            // rowIndex should be underlying DataTable row (not the filtered view index)
            if (appConfig.SaveToExcelInstantly)
            {
                if (SaveRow(rowIndex, out var error))
                {
                    if (SaveRow(rowIndex + 1, out var error2))
                    {
                        hasUnsavedChanges = false;
                        UpdateUIRow(rowIndex, hasUnsavedChanges);
                        UpdateUIRow(rowIndex + 1, hasUnsavedChanges);
                    }
                }
            }

            UpdateButtons(hasUnsavedChanges, false);
        }

        // Swap all columns except the first (Position)
        private void SwapRowData(int rowA, int rowB)
        {
            for (int col = 1; col <= 5; col++)
            {
                var temp = table.Rows[rowA][col];
                table.Rows[rowA][col] = table.Rows[rowB][col];
                table.Rows[rowB][col] = temp;
            }
        }

        // Swap GreatestHitModel data except Position
        private void SwapGreatestHitData(int indexA, int indexB)
        {
            var tempBand = greatestHits[indexA].BandName;
            var tempSong = greatestHits[indexA].SongTitle;
            var tempVideo = greatestHits[indexA].VideoLink;
            var tempLocked = greatestHits[indexA].IsLocked;
            var tempFilePath = greatestHits[indexA].FilePath;

            greatestHits[indexA].BandName = greatestHits[indexB].BandName;
            greatestHits[indexA].SongTitle = greatestHits[indexB].SongTitle;
            greatestHits[indexA].VideoLink = greatestHits[indexB].VideoLink;
            greatestHits[indexA].IsLocked = greatestHits[indexB].IsLocked;
            greatestHits[indexA].FilePath = greatestHits[indexB].FilePath;

            greatestHits[indexB].BandName = tempBand;
            greatestHits[indexB].SongTitle = tempSong;
            greatestHits[indexB].VideoLink = tempVideo;
            greatestHits[indexB].IsLocked = tempLocked;
            greatestHits[indexB].FilePath = tempFilePath;
        }

        private void btnFilter_Click(object sender, EventArgs e)
        {
            if (!hasUnsavedChanges)
            {
                FilterTable(txtBand.Text, txtSong.Text, chkIsLocked.CheckState);
            }
            else
            {
                MessageBox.Show(
                    "You have unsaved changes. Save file first!",
                    "Unsaved Changes",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            if (!hasUnsavedChanges)
            {
                ClearFilters();
            }
            else
            {
                MessageBox.Show(
                    "You have unsaved changes. Save file first!",
                    "Unsaved Changes",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void ClearFilters()
        {
            txtBand.Text = string.Empty;
            txtSong.Text = string.Empty;
            chkIsLocked.CheckState = CheckState.Indeterminate;

            FilterTable(txtBand.Text, txtSong.Text, chkIsLocked.CheckState);
        }

        private void FilterTable(string band, string song, CheckState isLockedState)
        {
            var filters = new List<string>();

            if (!string.IsNullOrWhiteSpace(band))
                filters.Add($"Band LIKE '%{band.Replace("'", "''")}%'");

            if (!string.IsNullOrWhiteSpace(song))
                filters.Add($"Song LIKE '%{song.Replace("'", "''")}%'");

            if (isLockedState == CheckState.Checked)
                filters.Add("[Locked] = 1");
            else if (isLockedState == CheckState.Unchecked)
                filters.Add("[Locked] = 0");

            string filterString = string.Join(" AND ", filters);

            DataView view = table.DefaultView;
            view.RowFilter = filterString;

            grdMain.DataSource = view;
        }

        private bool IsFiltered()
        {
            return grdMain.DataSource is DataView dataView && !string.IsNullOrEmpty(dataView.RowFilter);
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (IsFiltered())
            {
                MessageBox.Show("Cannot add rows while filter is active. Please clear filters first.", "Filter Active", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(excelPath) || table == null || table.Rows.Count == 0)
            {
                MessageBox.Show("Please open an Excel file first.", "No File Open", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Get the insertion position from selected row
            int insertPosition;
            if (grdMain.CurrentRow != null && grdMain.CurrentRow.Index >= 0)
            {
                DataRow selectedRow = GetDataRowFromGrid(grdMain.CurrentRow.Index);
                if (selectedRow == null) return;

                insertPosition = selectedRow[0] == DBNull.Value || string.IsNullOrWhiteSpace(selectedRow[0].ToString())
                    ? 0
                    : Convert.ToInt32(selectedRow[0]);
            }
            else
            {
                // If no row selected, add at the end
                insertPosition = greatestHits.Count + 1;
            }

            if (insertPosition <= 0)
            {
                MessageBox.Show("Invalid position value.", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Check if we're at max capacity
            if (table.Rows.Count >= appConfig.MaxGreatestHitsCounter)
            {
                MessageBox.Show($"Cannot add more rows. Maximum of {appConfig.MaxGreatestHitsCounter} rows allowed.",
                    "Maximum Rows Reached", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Create new empty GreatestHitModel at the insertion position
            var newHit = new GreatestHitModel
            {
                Position = insertPosition,
                BandName = string.Empty,
                SongTitle = string.Empty,
                VideoLink = string.Empty,
                IsLocked = false
            };

            // Show edit form for the new row
            using var editForm = new FrmEditRow(newHit, appConfig.UpdatePosition, greatestHits.Count + 1);
            var result = editForm.ShowDialog();

            if (result == DialogResult.OK)
            {
                // Insert into greatestHits list at position (list is 0-based)
                greatestHits.Insert(insertPosition - 1, newHit);

                // Renumber all subsequent positions in greatestHits
                for (int i = insertPosition; i < greatestHits.Count; i++)
                {
                    greatestHits[i].Position = i + 1;
                }

                // Create and insert new DataRow at the correct position
                var newDataRow = table.NewRow();
                newDataRow[0] = newHit.Position;
                newDataRow[1] = newHit.BandName;
                newDataRow[2] = newHit.SongTitle;
                newDataRow[3] = newHit.VideoLink;
                newDataRow[4] = newHit.IsLocked ? 1 : 0;

                table.Rows.InsertAt(newDataRow, insertPosition - 1);

                // Update positions in DataTable for all subsequent rows
                for (int i = insertPosition; i < table.Rows.Count; i++)
                {
                    table.Rows[i][0] = i + 1;
                }

                hasUnsavedChanges = true;

                // Refresh the grid to reflect changes
                grdMain.Refresh();

                // Save Excel file depending on global parameter
                if (appConfig.SaveToExcelInstantly)
                {
                    if (SaveGridToExcel(excelPath))
                    {
                        hasUnsavedChanges = false;
                        MessageBox.Show("New row added and saved successfully!", "Success",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show("Row added but save failed. Please save manually.", "Warning",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                else
                {
                    MessageBox.Show($"New row inserted at position {insertPosition}. Don't forget to save!",
                        "Row Added", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                UpdateButtons(hasUnsavedChanges, false);

                // Highlight and select the newly inserted row
                if (insertPosition - 1 < grdMain.Rows.Count)
                {
                    grdMain.ClearSelection();
                    grdMain.Rows[insertPosition - 1].Selected = true;
                    grdMain.CurrentCell = grdMain.Rows[insertPosition - 1].Cells[0];
                    grdMain.FirstDisplayedScrollingRowIndex = Math.Max(0, insertPosition - 2);
                    UpdateUIRow(insertPosition - 1, hasUnsavedChanges);
                }
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (IsFiltered())
            {
                MessageBox.Show("Cannot delete rows while filter is active. Please clear filters first.",
                    "Filter Active", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(excelPath) || table == null || table.Rows.Count == 0)
            {
                MessageBox.Show("Please open an Excel file first.", "No File Open",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (grdMain.CurrentRow == null || grdMain.CurrentRow.Index < 0)
            {
                MessageBox.Show("Please select a row to delete.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int gridRowIndex = grdMain.CurrentRow.Index;

            // Get the DataRow to find position
            DataRow dataRow = GetDataRowFromGrid(gridRowIndex);
            if (dataRow == null) return;

            int position = dataRow[0] == DBNull.Value || string.IsNullOrWhiteSpace(dataRow[0].ToString())
                ? 0
                : Convert.ToInt32(dataRow[0]);

            if (position <= 0 || position > greatestHits.Count)
            {
                MessageBox.Show("Invalid position value.", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Confirm deletion with row details
            var confirmResult = MessageBox.Show(
                $"Are you sure you want to delete row {position}?\n\n" +
                $"Band: {dataRow[1]}\n" +
                $"Song: {dataRow[2]}\n\n" +
                $"This action will renumber all rows below position {position}.",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirmResult == DialogResult.Yes)
            {
                // Remove from greatestHits list (0-based index)
                greatestHits.RemoveAt(position - 1);

                // Renumber all subsequent positions in greatestHits
                for (int i = position - 1; i < greatestHits.Count; i++)
                {
                    greatestHits[i].Position = i + 1;
                }

                // Get the actual DataTable row index
                int tableRowIndex = table.Rows.IndexOf(dataRow);

                // Remove from DataTable
                table.Rows.RemoveAt(tableRowIndex);

                // Update positions in DataTable for all subsequent rows
                for (int i = tableRowIndex; i < table.Rows.Count; i++)
                {
                    table.Rows[i][0] = i + 1;
                }

                hasUnsavedChanges = true;

                // Refresh the grid to reflect changes
                grdMain.Refresh();

                // Save Excel file depending on global parameter
                if (appConfig.SaveToExcelInstantly)
                {
                    if (SaveGridToExcel(excelPath))
                    {
                        hasUnsavedChanges = false;
                        MessageBox.Show($"Row {position} deleted and file saved successfully!", "Success",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show("Row deleted but save failed. Please save manually.", "Warning",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                else
                {
                    MessageBox.Show($"Row {position} deleted. Don't forget to save!",
                        "Row Deleted", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                UpdateButtons(hasUnsavedChanges, false);

                // Select the row that now occupies the deleted row's position (if exists)
                if (table.Rows.Count > 0)
                {
                    grdMain.ClearSelection();
                    int newSelectedIndex = Math.Min(gridRowIndex, grdMain.Rows.Count - 1);
                    if (newSelectedIndex >= 0)
                    {
                        grdMain.Rows[newSelectedIndex].Selected = true;
                        grdMain.CurrentCell = grdMain.Rows[newSelectedIndex].Cells[0];
                    }
                }
            }
        }

        private async void btnUpdateFilepaths_Click(object sender, EventArgs e)
        {
            bool userAlreadySavedExcelFile = false;

            if (greatestHits.Count == 0)
            {
                MessageBox.Show("There are no loaded items to update.", "Nothing to Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var folderDlg = new FolderBrowserDialog
            {
                Description = "Select the folder containing the video/audio files."
            };
            if (folderDlg.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            // Excel file should be saved before procedure is launched.
            if (hasUnsavedChanges)
            {
                if (MessageBox.Show("Excel is not saved! It will be saved before the procedure starts!",
                    "Excel is not saved",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question) == DialogResult.OK)
                {
                    SaveGridToExcel(excelPath, true);
                    userAlreadySavedExcelFile = true;
                }
                else
                {
                    // User decided to cancel the procedure
                    return;
                }
            }

            // Only greatest hits that are not locked, participate in FilePath Updating
            var viewedHits = greatestHits.Where(hit => !hit.IsLocked).ToList();
            if (viewedHits.Count == 0)
            {
                MessageBox.Show("There are no items marked as viewed to update.", "Nothing to Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var matchableItems = viewedHits
                .OfType<IHasSearchableFilePath>()
                .ToList();

            if (matchableItems.Count == 0)
            {
                MessageBox.Show("Loaded items do not support file path matching.", "Not Supported", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetUpdateFilepathsUiState(true, matchableItems.Count, "Updating file paths...");

            // Progress<T> is constructed on the UI thread (inside the click handler, before Task.Run) and it captures the current SynchronizationContext.
            // When Report() is called from the background thread inside FilePathMatcher,
            // the callback is automatically marshaled back onto the UI thread:
            // no manual Invoke/BeginInvoke needed, and no risk of cross-thread control access exceptions.
            var progress = new Progress<int>(processedCount =>
            {
                pgbUpdateFilepaths.Value = Math.Min(processedCount, pgbUpdateFilepaths.Maximum);
                lblProgressStatus.Text = $"Updating file paths... ({processedCount}/{matchableItems.Count})";
            });

            FilePathMatchResult result;
            try
            {
                // Task.Run offloads the matching work (FilePathMatcher.UpdateFilePaths, which does file-system enumeration + comparisons) to a thread-pool thread,
                // keeping the UI thread free to repaint the progress bar and stay responsive
                // async/await instead of raw BackgroundWorker keeps the method readable as a linear sequence
                // and avoids the extra event-wiring boilerplate BackgroundWorker requires, while still achieving the same non-blocking behavior. 
                var matcher = new FilePathMatcher();
                result = await Task.Run(() =>
                    matcher.UpdateFilePaths(matchableItems, folderDlg.SelectedPath, progress));
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error while updating file paths from folder {Folder}", folderDlg.SelectedPath);
                MessageBox.Show($"An error occurred while updating file paths: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetUpdateFilepathsUiState(false, 0, null);
                return;
            }

            // Reuses the existing in-memory list -> DataTable sync mechanism.
            RebuildTableFromGreatestHits();
            grdMain.Refresh();

            if (result.MatchedCount > 0 && !userAlreadySavedExcelFile)
            {
                hasUnsavedChanges = true;
            }

            SetUpdateFilepathsUiState(false, 0, "Updating file paths...");
            UpdateButtons(hasUnsavedChanges, false);

            string summary = $"File path update completed.{Environment.NewLine}" +
                              $"Matched: {result.MatchedCount}{Environment.NewLine}" +
                              $"Unmatched: {result.UnmatchedCount}";

            MessageBox.Show(summary, "Update File Paths", MessageBoxButtons.OK, result.UnmatchedCount > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private void SetUpdateFilepathsUiState(bool isRunning, int total, string? statusText)
        {
            pnlProgress.Visible = isRunning;
            pgbUpdateFilepaths.Minimum = 0;
            pgbUpdateFilepaths.Maximum = Math.Max(total, 1);
            pgbUpdateFilepaths.Value = 0;
            lblProgressStatus.Text = isRunning ? statusText : string.Empty;

            // Prevent other mutating actions while the background operation runs.
            btnOpen.Enabled = !isRunning;
            btnSave.Enabled = !isRunning && hasUnsavedChanges;
            btnDiscard.Enabled = !isRunning && hasUnsavedChanges;
            btnAdd.Enabled = !isRunning;
            btnDelete.Enabled = !isRunning;
            btnFilter.Enabled = !isRunning;
            btnClear.Enabled = !isRunning;
            btnMoveUp.Enabled = !isRunning && btnMoveUp.Enabled;
            btnMoveDown.Enabled = !isRunning && btnMoveDown.Enabled;
            btnUpdateFilepaths.Enabled = !isRunning;
            btnRenameFiles.Enabled = !isRunning;
            grdMain.Enabled = !isRunning;
        }

        private async void btnRenameFiles_Click(object sender, EventArgs e)
        {
            var renamable = greatestHits
                .Where(h => h.IsLocked && !string.IsNullOrWhiteSpace(h.FilePath))
                .Cast<IHasRenamableFilePath>()
                .ToList();

            if (renamable.Count == 0)
            {
                MessageBox.Show("There are no locked items with an associated file.", "Nothing to Rename", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show($"{renamable.Count} file(s) will be renamed on disk and the Excel file will be saved. Continue?",
                    "Rename Files", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            // Excel must be saved before the procedure starts
            if (hasUnsavedChanges && !SaveGridToExcel(excelPath, true))
                return;

            SetUpdateFilepathsUiState(true, renamable.Count, "Renaming files...");
            var progress = new Progress<int>(n =>
            {
                pgbUpdateFilepaths.Value = Math.Min(n, pgbUpdateFilepaths.Maximum);
                lblProgressStatus.Text = $"Renaming files... ({n}/{renamable.Count})";
            });

            FileRenameResult result;
            try
            {
                var renamer = new FilePathRenamer();
                result = await Task.Run(() => renamer.RenameFiles(renamable, progress));
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error while renaming files");
                MessageBox.Show($"An error occurred while renaming files: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetUpdateFilepathsUiState(false, 0, null);
                return;
            }

            foreach (var failure in result.Failures)
                Log.Warning("Rename failed: {Failure}", failure);

            RebuildTableFromGreatestHits();
            grdMain.Refresh();

            // Disk has changed: persist immediately so Excel never points to old names
            if (result.RenamedCount > 0 && !SaveGridToExcel(excelPath, true))
            {
                hasUnsavedChanges = true;
                MessageBox.Show("Files were renamed but the Excel file could not be saved. Save it before closing!", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            SetUpdateFilepathsUiState(false, 0, "Updating file paths...");
            UpdateButtons(hasUnsavedChanges, false);

            MessageBox.Show(
                $"Renamed: {result.RenamedCount}{Environment.NewLine}" +
                $"Already named correctly: {result.AlreadyNamedCount}{Environment.NewLine}" +
                $"Failed: {result.Failures.Count} (see log)",
                "Rename Files", MessageBoxButtons.OK,
                result.Failures.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
    }
}
