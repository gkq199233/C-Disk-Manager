using System.Collections.Concurrent;

namespace CDiskManager;

internal static class Program
{
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
}
internal sealed record Item(string Drive,string Type,string Name,string Path,long Bytes,string Purpose,string Risk,string Advice);
internal sealed record Folder(string Drive,string Name,string Path,long Bytes,int Files,string Purpose,int Errors);

internal sealed class MainForm : Form
{
    FlowLayoutPanel drives = new() { Dock=DockStyle.Fill, AutoScroll=true };
    DataGridView files = MakeGrid(("Drive","磁盘",45),("Type","类别",95),("Name","文件名",110),("Path","完整路径",250),("Bytes","大小",65),("Purpose","用途说明",180),("Risk","风险",90),("Advice","建议",110));
    DataGridView dirs = MakeGrid(("Drive","磁盘",45),("Name","文件夹",90),("Path","完整路径",240),("Bytes","占用",65),("Files","文件数",60),("Purpose","用途识别",200),("Errors","错误",55));
    Label status = new() { AutoSize=true, Text="就绪。C盘默认勾选，其他磁盘请自行选择。" };
    ProgressBar bar = new() { Width=180, Height=18 };
    Button scan = new() { Text="开始扫描", Width=110, Height=32 };
    Button cancel = new() { Text="取消扫描", Width=110, Height=32, Enabled=false };
    CheckBox deepC = new() { Text="C盘深度扫描", Checked=true, AutoSize=true };
    readonly Dictionary<string,CheckBox> checks = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentBag<Item> itemResults = new();
    readonly ConcurrentBag<Folder> folderResults = new();
    CancellationTokenSource? cts;

    public MainForm()
    {
        Text="C盘智能管家 V2.0（扫描预览版）"; StartPosition=FormStartPosition.CenterScreen;
        Size=new Size(1240,820); MinimumSize=new Size(1000,650); Font=new Font("Microsoft YaHei UI",9);
        var root=new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(14), ColumnCount=1, RowCount=5 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,60)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,120));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,48)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,35)); Controls.Add(root);
        var head=new Panel { Dock=DockStyle.Fill };
        head.Controls.Add(new Label { Text="C盘智能管家 V2.0", Font=new Font("Microsoft YaHei UI",19,FontStyle.Bold), AutoSize=true });
        head.Controls.Add(new Label { Text="扫描、识别、解释；本版本只分析，不执行删除。", ForeColor=Color.DimGray, AutoSize=true, Top=38 });
        root.Controls.Add(head,0,0);
        var group=new GroupBox { Text="选择扫描磁盘（C盘默认勾选，其他磁盘由你决定）", Dock=DockStyle.Fill };
        var inner=new TableLayoutPanel { Dock=DockStyle.Fill, RowCount=2, ColumnCount=1 };
        inner.RowStyles.Add(new RowStyle(SizeType.Percent,100)); inner.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
        inner.Controls.Add(drives,0,0);
        inner.Controls.Add(new Label { Text="其他磁盘只有勾选后才会扫描；扫描结果不会自动删除任何文件。", AutoSize=true, ForeColor=Color.DimGray },0,1);
        group.Controls.Add(inner); root.Controls.Add(group,0,1);
        var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false };
        scan.Click+=async (_,_)=>await ScanAsync(); cancel.Click+=(_,_)=>cts?.Cancel();
        buttons.Controls.Add(scan); buttons.Controls.Add(cancel); buttons.Controls.Add(deepC); buttons.Controls.Add(bar);
        root.Controls.Add(buttons,0,2);
        var tabs=new TabControl { Dock=DockStyle.Fill };
        var t1=new TabPage("C盘文件识别"); var t2=new TabPage("磁盘文件夹分析");
        t1.Controls.Add(files); t2.Controls.Add(dirs); tabs.TabPages.Add(t1); tabs.TabPages.Add(t2); root.Controls.Add(tabs,0,3);
        root.Controls.Add(status,0,4);
        LoadDrives();
    }

    static DataGridView MakeGrid(params (string key,string title,int weight)[] cols)
    {
        var g=new DataGridView { Dock=DockStyle.Fill, ReadOnly=true, AllowUserToAddRows=false, AllowUserToDeleteRows=false,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible=false, SelectionMode=DataGridViewSelectionMode.FullRowSelect };
        foreach(var c in cols) g.Columns.Add(new DataGridViewTextBoxColumn { Name=c.key, HeaderText=c.title, FillWeight=c.weight });
        return g;
    }
    void LoadDrives()
    {
        foreach(var d in DriveInfo.GetDrives().Where(x=>x.IsReady))
        {
            string text=d.Name;
            try { text += $" {d.VolumeLabel} ({Fmt(d.TotalSize-d.AvailableFreeSpace)}/{Fmt(d.TotalSize)})"; } catch {}
            var cb=new CheckBox { Text=text, Tag=d.Name, AutoSize=true, Checked=d.Name.Equals(@"C:\",StringComparison.OrdinalIgnoreCase), Margin=new Padding(8) };
            checks[d.Name]=cb; drives.Controls.Add(cb);
        }
    }
    static string Fmt(long n)
    {
        string[] u={"B","KB","MB","GB","TB"}; double x=Math.Max(0,n);
        foreach(var a in u) { if(x<1024 || a=="TB") return $"{x:0.0} {a}"; x/=1024; } return $"{x:0.0} TB";
    }
    static bool Reparse(string p) { try{return (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0;}catch{return true;} }
    static string FolderPurpose(string name,string path)
    {
        string s=(name+" "+path).ToLowerInvariant();
        if(s.Contains("steamapps")||s.Contains("steamlibrary")) return "Steam游戏库/游戏文件";
        if(s.Contains("epic games")||s.Contains("epicgames")) return "Epic游戏或启动器";
        if(s.Contains("battle.net")||s.Contains("battlenet")) return "战网游戏/启动器";
        if(s.Contains("wechat")||s.Contains("weixin")) return "微信程序或用户数据（需区分）";
        if(s.Contains("nvidia")) return "NVIDIA驱动/组件/缓存（需核实）";
        if(s.Contains("adobe")) return "Adobe软件/组件/更新（需核实）";
        if(s.Contains("program files")) return "已安装软件目录";
        if(s.Contains("windows")||s.Contains("system volume information")) return "Windows系统目录（保护）";
        if(s.Contains("users")||s.Contains("documents")||s.Contains("desktop")) return "用户个人资料";
        if(s.Contains("download")) return "下载目录（需人工判断）";
        if(s.Contains("game")) return "可能是游戏目录";
        if(s.Contains("mod")) return "可能是Mod/游戏扩展文件";
        if(s.Contains("project")||s.Contains("workspace")||s.Contains("source")) return "可能是工作项目/源码";
        return "用途未知（需根据内部内容判断）";
    }
    static (string,string,string,string) Classify(string p)
    {
        string s=p.ToLowerInvariant(), n=Path.GetFileName(s);
        if(s.StartsWith(@"c:\windows\system32")||s.StartsWith(@"c:\windows\winsxs")||s.StartsWith(@"c:\windows\boot")||s.StartsWith(@"c:\program files\windowsapps"))
            return ("系统保护","Windows核心组件或受保护程序文件","极高：禁止清理","不提供删除操作");
        if(s.Contains(@"\windows\softwaredistribution\download"))
            return ("Windows更新缓存","Windows Update下载缓存；清理后可能重新下载","中：需确认","仅分析");
        if(s.Contains(@"\windows\temp")||s.Contains(@"\appdata\local\temp"))
            return ("临时文件","程序运行产生的临时文件，可能被占用","低至中","检查时间及占用状态");
        if(s.Contains(@"\nvidia")&&(s.Contains("download")||s.Contains("installer")||s.Contains("cache")))
            return ("NVIDIA安装/缓存","可能是驱动下载包或安装缓存，不代表所有NVIDIA文件都可删","中至高","核实具体目录");
        if((s.Contains(@"\adobe"))&&(s.Contains("cache")||s.Contains("temp")||s.Contains("install")||s.Contains("update")))
            return ("Adobe缓存/更新","可能是Adobe缓存或更新安装文件，需区分运行组件","中至高","核实具体产品");
        if((s.Contains("wechat")||s.Contains("weixin")||s.Contains(@"\tencent"))&&(s.Contains("cache")||s.Contains("temp")||s.Contains("update")||s.Contains("log")))
            return ("微信缓存/日志","可能是微信缓存或日志；聊天记录和附件不得误删","中至高","确认不是用户数据");
        if((s.Contains(@"\google\chrome")||s.Contains(@"\microsoft\edge"))&&(s.Contains(@"\cache")||s.Contains("code cache")||s.Contains("gpu cache")))
            return ("浏览器缓存","网页/代码/GPU缓存；不包括Cookie、密码和历史记录","低至中","可进一步核实");
        if(s.Contains(@"\crashdumps")||s.EndsWith(".dmp")) return ("崩溃转储","程序崩溃诊断文件","中","确认不再需要故障诊断");
        if(s.Contains(@"\wer\report")) return ("Windows错误报告","Windows程序错误诊断资料","低至中","确认无需排障");
        if(s.Contains(@"\logs\")||n.EndsWith(".log")) return ("日志文件","软件运行或诊断日志","中","按软件和日期判断");
        if(s.Contains(@"\$recycle.bin")) return ("回收站","已删除但尚未清空的文件","高","先确认原始文件");
        return ("普通文件","未识别为明确缓存；可能是软件、个人或工作数据","未知：建议保留","不建议清理");
    }
    async Task ScanAsync()
    {
        var selected=checks.Values.Where(x=>x.Checked).Select(x=>(string)x.Tag!).ToList();
        if(selected.Count==0){MessageBox.Show("请至少选择一个磁盘。");return;}
        if(!selected.Contains(@"C:\",StringComparer.OrdinalIgnoreCase) && MessageBox.Show("未选择C盘，仍只扫描所选磁盘？","确认",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        files.Rows.Clear(); dirs.Rows.Clear(); while(itemResults.TryTake(out _)){} while(folderResults.TryTake(out _)){}
        bool deepScanC = deepC.Checked;
        scan.Enabled=false; cancel.Enabled=true; cts=new CancellationTokenSource(); bar.Style=ProgressBarStyle.Marquee;
        try
        {
            foreach(string drive in selected)
            {
                status.Text=$"正在扫描 {drive} …";
                await Task.Run(()=>ScanDrive(drive,cts.Token,deepScanC));
                Render();
            }
            status.Text=$"扫描完成：文件识别 {itemResults.Count} 条，文件夹汇总 {folderResults.Count} 条。本版本不执行删除。";
        }
        catch(OperationCanceledException){status.Text="扫描已取消，已完成的结果保留。";}
        catch(Exception ex){MessageBox.Show("扫描出错："+ex.Message);status.Text="扫描异常结束。";}
        finally{bar.Style=ProgressBarStyle.Blocks;scan.Enabled=true;cancel.Enabled=false;cts.Dispose();cts=null;}
    }
    void ScanDrive(string drive,CancellationToken token,bool deepScanC)
    {
        var roots=Directory.EnumerateDirectories(drive).Where(x=>!Reparse(x)).ToList();
        foreach(string dir in roots)
        {
            token.ThrowIfCancellationRequested();
            folderResults.Add(MeasureFolder(drive,dir,token));
        }
        if(drive.Equals(@"C:\",StringComparison.OrdinalIgnoreCase) && deepScanC)
        {
            var stack=new Stack<string>(roots);
            while(stack.Count>0)
            {
                token.ThrowIfCancellationRequested(); string dir=stack.Pop();
                try
                {
                    foreach(string sub in Directory.EnumerateDirectories(dir)) if(!Reparse(sub))stack.Push(sub);
                    foreach(string file in Directory.EnumerateFiles(dir))
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            var info=new FileInfo(file); var c=Classify(file);
                            if(c.Item1!="普通文件") itemResults.Add(new Item("C:",c.Item1,info.Name,file,info.Length,c.Item2,c.Item3,c.Item4));
                        }catch{}
                    }
                }catch{}
            }
        }
        else if(!drive.Equals(@"C:\",StringComparison.OrdinalIgnoreCase))
        {
            // 其他盘只在用户勾选后扫描：对根目录文件做只读列示，文件夹做空间统计与用途初判。
            try { foreach(string file in Directory.EnumerateFiles(drive)){token.ThrowIfCancellationRequested();try{var f=new FileInfo(file);itemResults.Add(new Item(drive[..2],"根目录文件",f.Name,file,f.Length,"其他磁盘根目录文件，需按名称和类型判断","未知","只读展示"));}catch{}} } catch{}
        }
    }
    static Folder MeasureFolder(string drive,string root,CancellationToken token)
    {
        long bytes=0;int count=0,errors=0;var stack=new Stack<string>();stack.Push(root);
        while(stack.Count>0)
        {
            token.ThrowIfCancellationRequested();string dir=stack.Pop();
            try
            {
                foreach(string sub in Directory.EnumerateDirectories(dir))if(!Reparse(sub))stack.Push(sub);
                foreach(string file in Directory.EnumerateFiles(dir)){try{var f=new FileInfo(file);bytes+=f.Length;count++;}catch{errors++;}}
            }catch{errors++;}
        }
        string name=Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar));
        return new Folder(drive[..2],name,root,bytes,count,FolderPurpose(name,root),errors);
    }
    void Render()
    {
        if(InvokeRequired){BeginInvoke(Render);return;}
        files.Rows.Clear();dirs.Rows.Clear();
        foreach(var x in itemResults.OrderByDescending(x=>x.Bytes))files.Rows.Add(x.Drive,x.Type,x.Name,x.Path,Fmt(x.Bytes),x.Purpose,x.Risk,x.Advice);
        foreach(var x in folderResults.OrderByDescending(x=>x.Bytes))dirs.Rows.Add(x.Drive,x.Name,x.Path,Fmt(x.Bytes),x.Files,x.Purpose,x.Errors);
    }
}
