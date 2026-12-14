using System.Diagnostics;
using System.Security;
using System.Security.Principal;

namespace CDiskManager;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class ScanTarget
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public long Bytes { get; set; }
    public int Files { get; set; }
    public int Errors { get; set; }
    public bool Selected { get; set; } = true;
}

internal sealed class MainForm : Form
{
    private readonly Label diskLabel = new();
    private readonly ProgressBar diskBar = new();
    private readonly DataGridView grid = new();
    private readonly Label status = new();
    private readonly Button scanButton = new();
    private readonly Button cleanButton = new();
    private readonly List<ScanTarget> targets = new();
    private const int OlderThanDays = 7;

    public MainForm()
    {
        Text = "C盘智能管家";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(850, 570);
        Size = new Size(1020, 700);
        Font = new Font("Microsoft YaHei UI", 9F);
        BuildUi();
        RefreshDisk();
    }

    private void BuildUi()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        Controls.Add(layout);

        var titlePanel = new Panel { Dock = DockStyle.Fill };
        var title = new Label
        {
            Text = "C盘智能管家",
            Font = new Font("Microsoft YaHei UI", 20F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(0, 0)
        };
        var subtitle = new Label
        {
            Text = "安全扫描 · 空间分析 · 选择性清理",
            ForeColor = Color.DimGray,
            AutoSize = true,
            Location = new Point(2, 37)
        };
        titlePanel.Controls.Add(title);
        titlePanel.Controls.Add(subtitle);
        layout.Controls.Add(titlePanel, 0, 0);

        var diskGroup = new GroupBox { Text = "C盘空间概览", Dock = DockStyle.Fill, Padding = new Padding(12) };
        diskLabel.SetBounds(14, 24, 900, 28);
        diskLabel.Font = new Font("Microsoft YaHei UI", 10F);
        diskBar.SetBounds(14, 60, 900, 20);
        diskBar.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        diskGroup.Controls.Add(diskLabel);
        diskGroup.Controls.Add(diskBar);
        layout.Controls.Add(diskGroup, 0, 1);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        scanButton.Text = "开始扫描";
        scanButton.Width = 120;
        scanButton.Height = 34;
        scanButton.Click += async (_, _) => await ScanAsync();
        cleanButton.Text = "清理已勾选项目";
        cleanButton.Width = 150;
        cleanButton.Height = 34;
        cleanButton.Enabled = false;
        cleanButton.Click += async (_, _) => await CleanAsync();
        var refresh = new Button { Text = "刷新磁盘信息", Width = 120, Height = 34 };
        refresh.Click += (_, _) => RefreshDisk();
        buttons.Controls.Add(scanButton);
        buttons.Controls.Add(cleanButton);
        buttons.Controls.Add(refresh);
        layout.Controls.Add(buttons, 0, 2);

        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Selected", HeaderText = "选择", FillWeight = 45 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "项目", ReadOnly = true, FillWeight = 110 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Path", HeaderText = "扫描目录", ReadOnly = true, FillWeight = 250 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "预计可清理", ReadOnly = true, FillWeight = 90 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Files", HeaderText = "文件数", ReadOnly = true, FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Errors", HeaderText = "跳过/错误", ReadOnly = true, FillWeight = 70 });
        layout.Controls.Add(grid, 0, 3);

        var footer = new Panel { Dock = DockStyle.Fill };
        status.Text = "就绪。先扫描，再检查结果后决定是否清理。";
        status.AutoSize = true;
        status.Location = new Point(0, 4);
        var safety = new Label
        {
            Text = "安全策略：不碰桌面、文档、下载、游戏、存档、软件安装目录或开发环境；仅处理7天前的缓存/临时文件。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Location = new Point(0, 28)
        };
        footer.Controls.Add(status);
        footer.Controls.Add(safety);
        layout.Controls.Add(footer, 0, 4);
    }

    private static string Human(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double n = Math.Max(0, bytes);
        foreach (var unit in units)
        {
            if (n < 1024 || unit == "TB") return $"{n:0.0} {unit}";
            n /= 1024;
        }
        return $"{n:0.0} TB";
    }

    private void RefreshDisk()
    {
        try
        {
            var d = new DriveInfo("C");
            long total = d.TotalSize;
            long free = d.AvailableFreeSpace;
            long used = total - free;
            double pct = total == 0 ? 0 : used * 100.0 / total;
            diskLabel.Text = $"总容量：{Human(total)}    已使用：{Human(used)}（{pct:0.0}%）    可用：{Human(free)}";
            diskBar.Value = Math.Clamp((int)pct, 0, 100);
        }
        catch (Exception ex) { diskLabel.Text = "读取C盘信息失败：" + ex.Message; }
    }

    private List<ScanTarget> GetTargets()
    {
        string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var candidates = new List<ScanTarget>
        {
            new() { Name = "用户临时文件", Path = Path.GetTempPath() },
            new() { Name = "Windows临时文件", Path = Path.Combine(windir, "Temp") },
            new() { Name = "Windows错误报告队列", Path = Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportQueue") },
            new() { Name = "Windows错误报告存档", Path = Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportArchive") },
            new() { Name = "Edge缓存（默认配置）", Path = Path.Combine(local, "Microsoft", "Edge", "User Data", "Default", "Cache", "Cache_Data") },
            new() { Name = "Chrome缓存（默认配置）", Path = Path.Combine(local, "Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data") }
        };
        return candidates.Where(t => Directory.Exists(t.Path) && IsUnderC(t.Path)).ToList();
    }

    private static bool IsUnderC(string path)
    {
        try { return Path.GetPathRoot(Path.GetFullPath(path))?.Equals(@"C:\", StringComparison.OrdinalIgnoreCase) == true; }
        catch { return false; }
    }

    private static bool IsReparsePoint(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch { return true; }
    }

    private static (long bytes, int files, int errors) ScanFolder(string root, DateTime cutoff)
    {
        long bytes = 0;
        int files = 0, errors = 0;
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(dir))
                {
                    if (!IsReparsePoint(sub)) stack.Push(sub);
                }
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.LastWriteTime < cutoff)
                        {
                            bytes += info.Length;
                            files++;
                        }
                    }
                    catch { errors++; }
                }
            }
            catch { errors++; }
        }
        return (bytes, files, errors);
    }

    private static (long bytes, int files, int errors) CleanFolder(string root, DateTime cutoff)
    {
        long bytes = 0;
        int files = 0, errors = 0;
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(dir))
                    if (!IsReparsePoint(sub)) stack.Push(sub);

                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.LastWriteTime < cutoff)
                        {
                            long len = info.Length;
                            info.Delete();
                            bytes += len;
                            files++;
                        }
                    }
                    catch { errors++; }
                }
            }
            catch { errors++; }
        }
        return (bytes, files, errors);
    }

    private async Task ScanAsync()
    {
        scanButton.Enabled = false;
        cleanButton.Enabled = false;
        grid.Rows.Clear();
        targets.Clear();
        status.Text = "正在扫描…";
        try
        {
            var found = GetTargets();
            DateTime cutoff = DateTime.Now.AddDays(-OlderThanDays);
            foreach (var target in found)
            {
                status.Text = "扫描中：" + target.Name;
                var result = await Task.Run(() => ScanFolder(target.Path, cutoff));
                target.Bytes = result.bytes;
                target.Files = result.files;
                target.Errors = result.errors;
                targets.Add(target);
                grid.Rows.Add(true, target.Name, target.Path, Human(target.Bytes), target.Files, target.Errors);
            }
            long total = targets.Sum(t => t.Bytes);
            status.Text = $"扫描完成：发现约 {Human(total)} 可清理文件。请核对项目并勾选后清理。";
            cleanButton.Enabled = targets.Any(t => t.Bytes > 0);
        }
        catch (Exception ex) { MessageBox.Show("扫描出现问题：" + ex.Message); }
        finally { scanButton.Enabled = true; RefreshDisk(); }
    }

    private async Task CleanAsync()
    {
        var selected = new List<ScanTarget>();
        for (int i = 0; i < targets.Count && i < grid.Rows.Count; i++)
            if (Convert.ToBoolean(grid.Rows[i].Cells["Selected"].Value ?? false) && targets[i].Bytes > 0)
                selected.Add(targets[i]);

        if (selected.Count == 0)
        {
            MessageBox.Show("请先扫描，并勾选至少一个有可清理文件的项目。");
            return;
        }

        long estimate = selected.Sum(t => t.Bytes);
        string details = string.Join(Environment.NewLine, selected.Select(t => $"• {t.Name}：{Human(t.Bytes)}"));
        var answer = MessageBox.Show(
            $"将尝试删除以下目录中超过{OlderThanDays}天的缓存/临时文件：{Environment.NewLine}{Environment.NewLine}{details}{Environment.NewLine}{Environment.NewLine}预计释放：{Human(estimate)}{Environment.NewLine}{Environment.NewLine}不会删除浏览器Cookie、登录态、历史记录、个人文档、游戏或开发环境。是否继续？",
            "确认清理", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;

        scanButton.Enabled = cleanButton.Enabled = false;
        long totalBytes = 0;
        int totalFiles = 0, totalErrors = 0;
        try
        {
            DateTime cutoff = DateTime.Now.AddDays(-OlderThanDays);
            foreach (var target in selected)
            {
                status.Text = "清理中：" + target.Name;
                var result = await Task.Run(() => CleanFolder(target.Path, cutoff));
                totalBytes += result.bytes;
                totalFiles += result.files;
                totalErrors += result.errors;
            }
            MessageBox.Show($"清理结束。{Environment.NewLine}删除文件：{totalFiles} 个{Environment.NewLine}释放空间：{Human(totalBytes)}{Environment.NewLine}跳过/错误：{totalErrors} 项{Environment.NewLine}{Environment.NewLine}建议重新扫描核实。", "清理完成");
            status.Text = $"清理完成：释放约 {Human(totalBytes)}；跳过/错误 {totalErrors} 项。";
        }
        finally
        {
            scanButton.Enabled = true;
            cleanButton.Enabled = false;
            RefreshDisk();
        }
    }
}
