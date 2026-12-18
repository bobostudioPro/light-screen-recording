using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.2.2.0")]

internal sealed class ReleaseUpdate
{
    const string Repo = "bobostudioPro/light-screen-recording";
#if STANDALONE
    internal const string AssetName = "LightScreenRecorder-win-x64.exe";
#else
    internal const string AssetName = "LightScreenRecorder-Lite-win-x64.exe";
#endif
    internal static readonly Version Current = typeof(ReleaseUpdate).Assembly.GetName().Version;
    public sealed class Asset
    {
        public string name { get; set; }
        public string digest { get; set; }
        public long size { get; set; }
    }
    public sealed class Release
    {
        public string body { get; set; }
        public string tag_name { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public Asset[] assets { get; set; }
    }

    internal Version Version;
    internal string Notes;
    internal string SizeLabel { get { return asset.size < 1048576 ? (asset.size/1024.0).ToString("0.#")+" KiB" : (asset.size/1048576.0).ToString("0.#")+" MiB"; } }
    Asset asset;
    string url;

    internal static ReleaseUpdate Parse(string json, Version current)
    {
        var release = new JavaScriptSerializer().Deserialize<Release>(json);
        if (release.draft || release.prerelease) return null;
        Version v;
        if (String.IsNullOrEmpty(release.tag_name) || !release.tag_name.StartsWith("v") ||
            !System.Version.TryParse(release.tag_name.Substring(1), out v) || v.Build < 0 ||
            v.Revision >= 0 || release.tag_name != "v" + v)
            throw new InvalidDataException("版本信息格式错误。");
        if (new Version(v.Major,v.Minor,v.Build,0) <= current) return null;
        var file = Array.Find(release.assets, a => a.name == AssetName);
        if (file == null || file.size <= 0 || file.size > 256L*1024*1024 ||
            !System.Text.RegularExpressions.Regex.IsMatch(file.digest ?? "", "^sha256:[a-fA-F0-9]{64}$"))
            throw new InvalidDataException("新版文件或校验值尚未就绪。");
        return new ReleaseUpdate { Version=v, asset=file, Notes=PlainText(release.body),
            url="https://github.com/"+Repo+"/releases/download/"+release.tag_name+"/"+AssetName };
    }

    internal static string PlainText(string source)
    {
        var result = new System.Text.StringBuilder();
        foreach (var line in (source ?? "").Replace("\r","").Split('\n'))
        {
            string text = line.Trim();
            if (text == "<!-- end-changelog -->") break;
            if (text == "# 更新日志") continue;
            if (text.StartsWith("## ")) text = text.Substring(3);
            if (text.StartsWith("- ")) text = "•  " + text.Substring(2);
            result.AppendLine(text.Replace("**","").Replace("`",""));
        }
        string notes = result.ToString().Trim();
        return notes.Length == 0 ? "本次发布未提供更新说明。" : notes;
    }

    internal static string History()
    {
        using (var data = typeof(ReleaseUpdate).Assembly.GetManifestResourceStream("CHANGELOG.md"))
        using (var reader = new StreamReader(data)) return PlainText(reader.ReadToEnd());
    }

    internal static async Task<ReleaseUpdate> Check()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var client = new WebClient())
        {
            client.Encoding = System.Text.Encoding.UTF8;
            client.Headers[HttpRequestHeader.UserAgent] = "LightScreenRecorder/" + Current;
            using (var timeout = new System.Threading.CancellationTokenSource(12000))
            using (timeout.Token.Register(client.CancelAsync))
                return Parse(await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/"+Repo+"/releases/latest")), Current);
        }
    }

    internal void Verify(string path)
    {
        using (var file = File.OpenRead(path))
        using (var sha = SHA256.Create())
        {
            if (file.Length != asset.size ||
                !String.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),
                               asset.digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("文件校验失败，已取消安装。");
        }
        if (AssemblyName.GetAssemblyName(path).Version.ToString(3) != Version.ToString())
            throw new InvalidDataException("文件与发布版本不一致。");
    }

    internal async Task Install(WebClient client)
    {
        string current = Application.ExecutablePath;
        string temp = Path.Combine(Path.GetDirectoryName(current), Guid.NewGuid().ToString("N") + ".tmp");
        string backup = current + ".v" + Current.ToString(3) + ".bak";
        try
        {
            await client.DownloadFileTaskAsync(new Uri(url), temp);
            await Task.Run(() => Verify(temp));
            if (File.Exists(backup)) backup += "." + Guid.NewGuid().ToString("N");
            File.Move(current, backup);
            try
            {
                File.Move(temp, current);
                try
                {
                    Process.Start(new ProcessStartInfo(current) {
                        UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(current) });
                }
                catch { File.Move(current, temp); throw; }
            }
            catch { File.Move(backup, current); throw; }
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}

internal sealed class NotesBanner : Control
{
    readonly string title, detail;
    readonly Image logo;
    public NotesBanner(string title, string detail)
    {
        this.title=title;
        this.detail=detail;
        DoubleBuffered=true;
        Bounds=new Rectangle(20,16,444,96);
        using(var data=typeof(Recorder).Assembly.GetManifestResourceStream("Recorder.png"))
        using(var image=Image.FromStream(data)) logo=new Bitmap(image);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) logo.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Ink.Round(1,1,Width-3,Height-3,28))
        using(var bg=new LinearGradientBrush(ClientRectangle,Color.FromArgb(66,21,40),Color.FromArgb(14,34,59),10f))
        using(var edge=new Pen(Color.FromArgb(72,89,118)))
        {
            g.FillPath(bg,path);
            g.SetClip(path);
            for(int i=0;i<19;i++)
            using(var p=new Pen(Color.FromArgb(65+i*3,82,201,255),0.85f))
                g.DrawBezier(p,256,107+i*2,339,29+i*3,383,84-i*4,460,20+i*2);
            for(int x=309;x<Width;x+=10)
            for(int y=10;y<Height;y+=10)
            using(var dot=new SolidBrush(Color.FromArgb(45,133,211,255)))g.FillEllipse(dot,x,y,1.4f,1.4f);
            g.ResetClip();
            g.DrawPath(edge,path);
        }
        g.DrawImage(logo,19,24,48,48);
        using(var heading=new Font(Font.FontFamily,15,FontStyle.Bold))
        using(var sub=new Font(Font.FontFamily,9))
        {
            TextRenderer.DrawText(g,title,heading,new Point(79,18),Color.White);
            TextRenderer.DrawText(g,detail,sub,new Point(81,56),Color.FromArgb(198,210,232));
        }
    }
}

internal sealed class UpgradeBanner : Control
{
    readonly string version, caption;
    internal UpgradeBanner(ReleaseUpdate release, string edition)
    {
        DoubleBuffered=true;
        Bounds=new Rectangle(20,16,444,138);
        version="v"+release.Version;
        caption=edition+"    ·    下载 "+release.SizeLabel;
        AccessibleName="发现新版本 "+version+"，"+caption;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var ice=Color.FromArgb(96,218,255);
        var red=Color.FromArgb(255,85,110);
        using(var shape=Ink.Round(1,1,Width-3,Height-3,32))
        using(var gradient=new LinearGradientBrush(ClientRectangle,Color.FromArgb(76,20,40),Color.FromArgb(10,45,77),9f))
        using(var edge=new Pen(Color.FromArgb(80,96,130)))
        {
            gradient.InterpolationColors=new ColorBlend {
                Colors=new[]{Color.FromArgb(79,22,42),Color.FromArgb(24,22,41),Color.FromArgb(12,49,79)},
                Positions=new[]{0f,.53f,1f}};
            g.FillPath(gradient,shape);
            g.SetClip(shape);
            using(var dot=new SolidBrush(Color.FromArgb(45,ice)))
            for(int x=235;x<Width;x+=10)
            for(int y=8;y<Height;y+=10)g.FillEllipse(dot,x,y,1.5f,1.5f);
            for(int i=0;i<20;i++)
            {
                using(var p=new Pen(Color.FromArgb(50+i*3,ice),.9f))
                    g.DrawBezier(p,197,142+i*2,301,120-i*5,378,103+i*3,456,16+i*3);
                using(var p=new Pen(Color.FromArgb(36+i*2,red),.85f))
                    g.DrawBezier(p,-10,110+i*2,98,166+i,225,158-i*3,332,51+i*3);
            }
            int cx=359,cy=68;
            for(int r=52;r>=32;r-=5)
            using(var ring=new Pen(Color.FromArgb(60,ice),1))
                g.DrawArc(ring,cx-r,cy-r,r*2,r*2,r*11,265);
            using(var disk=new SolidBrush(Color.FromArgb(12,32,54)))
                g.FillEllipse(disk,cx-32,cy-32,64,64);
            using(var circle=new Pen(ice,1.6f))g.DrawEllipse(circle,cx-32,cy-32,64,64);
            for(int y=0;y<=12;y+=12)
            using(var arrow=new Pen(y==0?Color.White:ice,4)){
                arrow.StartCap=arrow.EndCap=LineCap.Round;
                arrow.LineJoin=LineJoin.Round;
                g.DrawLines(arrow,new[]{new Point(cx-12,cy-2+y),new Point(cx,cy-14+y),new Point(cx+12,cy-2+y)});
            }
            g.ResetClip();g.DrawPath(edge,shape);
        }
        using(var title=new Font(Font.FontFamily,16,FontStyle.Bold))
        using(var label=new Font(Font.FontFamily,10))
        using(var number=new Font("Consolas",13,FontStyle.Bold))
        {
            TextRenderer.DrawText(g,"发现新版本",title,new Point(19,15),Color.White);
            TextRenderer.DrawText(g,"v"+ReleaseUpdate.Current.ToString(3),number,new Point(19,57),Color.FromArgb(203,202,219));
            using(var p=new Pen(red,1.7f)){
                g.DrawLine(p,106,68,130,68);
                g.DrawLines(p,new[]{new Point(124,62),new Point(130,68),new Point(124,74)});
            }
            TextRenderer.DrawText(g,version,number,new Point(144,57),ice);
            TextRenderer.DrawText(g,caption,label,new Point(20,95),Color.FromArgb(210,217,236));
        }
    }
}

internal sealed class NotesBody : Panel
{
    [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr handle,string app,string id);
    readonly RichTextBox text;
    readonly Font heading, body;
    public NotesBody(string content)
    {
        DoubleBuffered=true;
        Bounds=new Rectangle(20,126,444,275);
        BackColor=Ink.Base;
        body=new Font("Microsoft YaHei UI",10);
        heading=new Font(body.FontFamily,11,FontStyle.Bold);
        text=new RichTextBox{ReadOnly=true, DetectUrls=false, BorderStyle=BorderStyle.None,
            BackColor=Color.FromArgb(21,25,36), ForeColor=Color.FromArgb(212,222,239),
            Font=body, Bounds=new Rectangle(17,14,417,246), ScrollBars=RichTextBoxScrollBars.Vertical,
            AccessibleName="更新内容", HideSelection=true};
        text.HandleCreated+=delegate { SetWindowTheme(text.Handle,"DarkMode_Explorer",null); };
        Controls.Add(text);
        bool first=true;
        var lines=content.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        foreach(string line in lines)
        {
            bool version=System.Text.RegularExpressions.Regex.IsMatch(line,@"^v\d+\.\d+");
            bool section=version||line=="更新内容"||line=="本次更新";
            if(section && text.TextLength>0) text.AppendText("\n");
            text.SelectionFont=section?heading:body;
            text.SelectionColor=section?(first?Color.FromArgb(255,101,122):Color.FromArgb(103,207,255)):text.ForeColor;
            if(section)first=false;
            text.SelectionIndent=0;
            text.SelectionHangingIndent=line.StartsWith("•")?18:0;
            text.AppendText(line+"\n");
        }
        text.Select(0,0);
        text.ScrollToCaret();
    }
    internal int FitContent()
    {
        int end=text.GetPositionFromCharIndex(text.TextLength).Y;
        if(end<=0)return 0;
        int shrink=Math.Max(0,text.Height-Math.Max(100,end+body.Height+10));
        text.Height-=shrink;
        Height-=shrink;
        return shrink;
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){heading.Dispose();body.Dispose();}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Ink.Round(1,1,Width-3,Height-3,26))
        using(var brush=new SolidBrush(text.BackColor))
        using(var pen=new Pen(Color.FromArgb(50,61,82))){
            e.Graphics.FillPath(brush,path);
            e.Graphics.DrawPath(pen,path);
        }
    }
}

partial class Recorder
{
    Button updateButton;
    ReleaseUpdate available;
    bool updating, looking, reading;
    readonly ToolTip updateTip = new ToolTip();

    string VersionCaption { get { return "v" + ReleaseUpdate.Current.ToString(3) + " · 日志"; } }

    void SetUpUpdates()
    {
        updateButton = Make(VersionCaption, 164, 10, 126, Ink.Gray);
        updateButton.Height = 32;
        updateTip.SetToolTip(updateButton,"查看更新日志和检查新版本");
        updateButton.Click += async delegate {
            if (active || updating || reading) return;
            reading=true;
            try { await ShowNotes(); }
            finally { reading=false; }
        };
        Shown += delegate { pendingCheck=FindUpdate(false); };
        FormClosing += (s,e) => { if (updating) e.Cancel=true; };
        FormClosed += delegate { updateTip.Dispose(); };
    }

    async Task ShowNotes()
    {
        var release = available;
        bool newer = release != null;
        using (var d = new Form {
            Text=newer?"轻录屏 · 版本更新":"轻录屏 · 更新日志", Icon=Icon, Font=Font, BackColor=Ink.Base, ForeColor=Color.White,
            FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false, MaximizeBox=false, MinimizeBox=false, ClientSize=new Size(484,508) })
        {
            int dark=1, color=ColorTranslator.ToWin32(Ink.Base);
            d.HandleCreated += delegate {
                DwmSetWindowAttribute(d.Handle,20,ref dark,4);
                DwmSetWindowAttribute(d.Handle,35,ref color,4);
            };
            string edition=ReleaseUpdate.AssetName.Contains("Lite")?"轻量版":"独立版";
            Control header=newer ? (Control)new UpgradeBanner(release,edition) :
                new NotesBanner("更新日志","当前 v"+ReleaseUpdate.Current.ToString(3)+"  ·  "+edition);
            var content=newer?release.Notes:ReleaseUpdate.History();
            if(newer && !content.StartsWith("更新内容") && !content.StartsWith("本次更新"))
                content="本次更新\n"+content;
            var panel=new NotesBody(content);
            var hint=new Label { Text=newer?"更新后自动重启，保留设置和旧版备份。":"启动时自动检查更新，离线也能查看历史记录。",
                Font=new Font(Font.FontFamily,9),ForeColor=Color.FromArgb(158,177,205),
                TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(20,403,444,36) };
            var later=new Ink { Text=newer?"稍后再说":"关闭", BackColor=Ink.Gray, ForeColor=Color.White,
                Bounds=new Rectangle(20,441,214,48), DialogResult=DialogResult.Cancel, Cursor=Cursors.Hand };
            var go=new Ink { Text=newer?"立即更新":"检查更新", BackColor=Ink.Red, ForeColor=Color.White,
                Bounds=new Rectangle(246,441,218,48), DialogResult=DialogResult.OK, Cursor=Cursors.Hand };
            d.Controls.AddRange(new Control[]{header,panel,hint,later,go});
            if(newer)
            {
                panel.Top=header.Bottom+14;
                go.Text="↓   立即更新";
                go.Font=new Font(Font.FontFamily,10,FontStyle.Bold);
                int shrink=panel.FitContent()-(panel.Top-126);
                hint.Top-=shrink;
                later.Top-=shrink;
                go.Top-=shrink;
                d.Height-=shrink;
            }
            d.CancelButton=later;
            d.Shown+=delegate { later.Focus(); };
            if (d.ShowDialog(this)!=DialogResult.OK || active || updating) return;
        }
        if (newer) { await ApplyUpdate(); return; }
        if (looking) await pendingCheck;
        if (IsDisposed || active) return;
        if (available==null) await FindUpdate(true);
        if (!IsDisposed && !active && available!=null) await ShowNotes();
    }

    void ShowUpdateStatus(string title, string message)
    {
        using(var dialog=new Form {
            Text="轻录屏 · 版本检查", Icon=Icon, Font=Font, ForeColor=Color.White,
            BackColor=Ink.Base, FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterParent, ShowInTaskbar=false,
            MaximizeBox=false, MinimizeBox=false, ClientSize=new Size(484,180) })
        {
            int dark=1, color=ColorTranslator.ToWin32(Ink.Base);
            dialog.HandleCreated+=delegate {
                DwmSetWindowAttribute(dialog.Handle,20,ref dark,4);
                DwmSetWindowAttribute(dialog.Handle,35,ref color,4);
            };
            bool error=!String.IsNullOrEmpty(message);
            var header=new NotesBanner(title,"当前 v"+ReleaseUpdate.Current.ToString(3)+"  ·  "+
                (ReleaseUpdate.AssetName.Contains("Lite")?"轻量版":"独立版"));
            var ok=new Ink { Text="知道了", BackColor=Ink.Gray, ForeColor=Color.White,
                Bounds=new Rectangle(20,126,444,38), DialogResult=DialogResult.Cancel, Cursor=Cursors.Hand };
            if(error){
                var details=new NotesBody(message);
                dialog.Controls.Add(details);
                details.FitContent();
                ok.Top=details.Bottom+14;
                dialog.ClientSize=new Size(484,ok.Bottom+16);
            }
            dialog.Controls.AddRange(new Control[]{header,ok});
            dialog.CancelButton=ok;
            dialog.ShowDialog(this);
        }
    }

    Task pendingCheck;
    async Task FindUpdate(bool manual)
    {
        looking = true;
        if (manual) updateButton.Text="正在检查…";
        try
        {
            available = await ReleaseUpdate.Check();
            if (IsDisposed) return;
            if (available != null)
            {
                updateButton.Text="新版 v" + available.Version;
                updateButton.BackColor=Ink.Red;
                updateTip.SetToolTip(updateButton,"点击查看本次更新内容");
            }
            else if (manual) ShowUpdateStatus("已是最新版本",null);
        }
        catch (Exception ex)
        {
            if (manual && !IsDisposed) ShowUpdateStatus("检查更新失败","请检查网络后重试。\n"+ex.Message);
        }
        finally
        {
            looking=false;
            if (!IsDisposed && available==null) updateButton.Text=VersionCaption;
        }
    }

    async Task ApplyUpdate()
    {
        if (active || updating) return;
#if !STANDALONE
        if (checking) return;
#endif
        updating=true;
        full.Enabled=part.Enabled=settings.Enabled=updateButton.Enabled=false;
        updateButton.Text="下载中…";
        using (var client = new WebClient())
        {
            client.DownloadProgressChanged += (s,e) => {
                if (updating) updateButton.Text=e.ProgressPercentage==100?"校验中…":"下载 "+e.ProgressPercentage+"%";
            };
            try
            {
                using (var timeout = new System.Threading.CancellationTokenSource(300000))
                using (timeout.Token.Register(client.CancelAsync))
                    await available.Install(client);
            }
            catch (Exception ex)
            {
                updating=false;
                full.Enabled=part.Enabled=settings.Enabled=updateButton.Enabled=true;
                updateButton.Text="重试更新";
                ShowUpdateStatus("更新失败","请检查网络及程序目录写入权限。\n"+ex.Message);
                return;
            }
        }
        updating=false;
        Close();
    }
}
