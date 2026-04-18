using System;
using System.IO;
using System.Windows.Forms;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

namespace TempCleaner
{
    public partial class TempCleanerForm : Form
    {
        private List<FolderInfo> folders = new List<FolderInfo>();
        private DataGridView dgvFolders;
        private Button btnFind;
        private Button btnDelete;
        private ProgressBar progressBar;
        private Label lblStatus;

        public TempCleanerForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            string iconPath = Path.Combine(Application.StartupPath, "app.ico");
if (File.Exists(iconPath))
    this.Icon = new System.Drawing.Icon(iconPath);
            this.Text = "TempCleaner GUI";
            this.Size = new System.Drawing.Size(800, 600);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;

            // Статус
            lblStatus = new Label { Text = "Готов", Location = new System.Drawing.Point(10, 10), Size = new System.Drawing.Size(760, 25), TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
            this.Controls.Add(lblStatus);

            // Кнопка поиска
            btnFind = new Button { Text = "🔍 Поиск Temp папок", Location = new System.Drawing.Point(10, 40), Size = new System.Drawing.Size(150, 35) };
            btnFind.Click += BtnFind_Click;
            this.Controls.Add(btnFind);

            // Кнопка удаления
            btnDelete = new Button { Text = "🗑️ Удалить выбранное", Location = new System.Drawing.Point(170, 40), Size = new System.Drawing.Size(150, 35), Enabled = false };
            btnDelete.Click += BtnDelete_Click;
            this.Controls.Add(btnDelete);

            // DataGridView
            dgvFolders = new DataGridView
            {
                Location = new System.Drawing.Point(10, 85),
                Size = new System.Drawing.Size(760, 400),
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                BackgroundColor = System.Drawing.Color.White
            };
            dgvFolders.Columns.Add("User", "Пользователь");
            dgvFolders.Columns.Add("Path", "Путь");
            dgvFolders.Columns.Add("Size", "Размер");
            dgvFolders.Columns["Size"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvFolders.CellDoubleClick += DgvFolders_CellDoubleClick;
            this.Controls.Add(dgvFolders);
            
            // ProgressBar
            progressBar = new ProgressBar { Location = new System.Drawing.Point(10, 495), Size = new System.Drawing.Size(760, 25) };
            this.Controls.Add(progressBar);
        }

        private void DgvFolders_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
{
    if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
    {
        try
        {
            string path = folders[e.RowIndex].Path;
            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true,
                    Verb = "open"
                });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось открыть папку:\n" + ex.Message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

        private async void BtnFind_Click(object sender, EventArgs e)
        {
            btnFind.Enabled = false;
            folders.Clear();
            dgvFolders.Rows.Clear();
            progressBar.Value = 0;
            lblStatus.Text = "Сканирование...";

            await Task.Run(() => ScanTempFolders());

            lblStatus.Text = $"Готово! Найдено {folders.Count} папок";
            btnFind.Enabled = true;
            btnDelete.Enabled = folders.Count > 0;
            FillGrid();
        }

        private void ScanTempFolders()
        {
            try
            {
                string usersDir = @"C:\Users";
                if (!Directory.Exists(usersDir)) return;

                string[] userDirs = Directory.GetDirectories(usersDir);
                progressBar.Maximum = userDirs.Length * 2 + 1;

                foreach (string userPath in userDirs)
                {
                    string user = Path.GetFileName(userPath);
                    string[] tempPaths = {
                        Path.Combine(userPath, "Temp"),
                        Path.Combine(userPath, "AppData", "Local", "Temp")
                    };

                    foreach (string tempPath in tempPaths)
                    {
                        if (Directory.Exists(tempPath))
                        {
                            long size = GetFolderSize(tempPath);
                            if (size > 0)
                            {
                                folders.Add(new FolderInfo { User = user, Path = tempPath, Size = size });
                            }
                        }
                        if (this.InvokeRequired)
                            this.Invoke(new Action(() => progressBar.Value++));
                    }
                }

                // Системная
                string sysTemp = @"C:\Windows\Temp";
                if (Directory.Exists(sysTemp))
                {
                    long size = GetFolderSize(sysTemp);
                    if (size > 0)
                        folders.Add(new FolderInfo { User = "SYSTEM", Path = sysTemp, Size = size });
                }
              // Prefetch с полным путём
                string prefetch = @"C:\Windows\Prefetch";
                if (Directory.Exists(prefetch))
                {
                    long size = GetFolderSize(prefetch);
                    if (size > 0)
                        folders.Add(new FolderInfo { User = "SYSTEM", Path = prefetch, Size = size });
                }
            }

            catch { }
        }

        private void FillGrid()
        {
            dgvFolders.Rows.Clear();
            foreach (var f in folders.OrderByDescending(x => x.Size))
            {
                dgvFolders.Rows.Add(f.User, f.Path, FormatSize(f.Size));
            }
        }

        private async void BtnDelete_Click(object sender, EventArgs e)
        {
            if (dgvFolders.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите папки для удаления", "Инфо");
                return;
            }

            var result = MessageBox.Show($"Очистить {dgvFolders.SelectedRows.Count} папок?", 
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            
            if (result == DialogResult.Yes)
            {
                btnDelete.Enabled = false;
                await Task.Run(() => DeleteSelected());
                MessageBox.Show("Готово!", "Успех");
                BtnFind_Click(null, null); // Обновить
            }
        }

        private void DeleteSelected()
        {
            foreach (DataGridViewRow row in dgvFolders.SelectedRows.Cast<DataGridViewRow>().ToList())
            {
                int index = row.Index;
                if (index < folders.Count)
                {
                    try
                    {
                        EmptyFolderContents(folders[index].Path);
                    }
                    catch { }
                }
            }
        }

        private long GetFolderSize(string path)
        {
            try
            {
                return new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories)
                    .Sum(file => file.Length);
            }
            catch { return 0; }
        }

        private void EmptyFolderContents(string path)
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    File.Delete(file);

                foreach (string dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories))
                    Directory.Delete(dir, true);
            }
            catch { }
        }

        private string FormatSize(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB" };
            double size = bytes;
            int i = 0;
            while (size >= 1024 && i < suffixes.Length - 1)
            {
                size /= 1024;
                i++;
            }
            return $"{size:F1} {suffixes[i]}";
        }
    }

    public class FolderInfo
    {
        public string User { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TempCleanerForm());
        }
    }
}