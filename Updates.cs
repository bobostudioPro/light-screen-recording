using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.2.0.0")]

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
            Text="轻录屏 · 更新日志", Icon=Icon, Font=Font, BackColor=Ink.Base, ForeColor=Color.White,
            FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false, MaximizeBox=false, MinimizeBox=false, ClientSize=new Size(462,398) })
        {
            int dark=1, color=ColorTranslator.ToWin32(Ink.Base);
            d.HandleCreated += delegate {
                DwmSetWindowAttribute(d.Handle,20,ref dark,4);
                DwmSetWindowAttribute(d.Handle,35,ref color,4);
            };
            var header=new Label { Text=newer?"发现新版本  v"+release.Version:"更新日志",
                Font=new Font(Font.FontFamily,15,FontStyle.Bold), Bounds=new Rectangle(20,14,420,34) };
            string edition=ReleaseUpdate.AssetName.Contains("Lite")?"轻量版":"独立版";
            var detail=new Label { Text="当前 v"+ReleaseUpdate.Current.ToString(3)+"   ·   "+edition+
                (newer?"   ·   下载 "+release.SizeLabel:""),ForeColor=Color.FromArgb(163,191,223),
                Bounds=new Rectangle(22,53,424,24) };
            var panel=new Panel { Bounds=new Rectangle(22,86,418,204), BackColor=Ink.Gray };
            var notes=new RichTextBox { ReadOnly=true, DetectUrls=false, BorderStyle=BorderStyle.None,
                BackColor=Ink.Gray, ForeColor=Color.WhiteSmoke, Font=Font, Bounds=new Rectangle(14,12,392,180),
                Text=newer?release.Notes:ReleaseUpdate.History(), ScrollBars=RichTextBoxScrollBars.Vertical };
            panel.Controls.Add(notes);
            var hint=new Label { Text=newer?"更新后自动重启，保留设置和旧版备份。":"启动时自动检查，离线也能查看本地日志。",
                ForeColor=Color.Silver, Bounds=new Rectangle(22,302,420,25) };
            var later=new Ink { Text=newer?"稍后再说":"关闭", BackColor=Ink.Gray, ForeColor=Color.White,
                Bounds=new Rectangle(22,335,198,44), DialogResult=DialogResult.Cancel, Cursor=Cursors.Hand };
            var go=new Ink { Text=newer?"立即更新":"检查更新", BackColor=Ink.Red, ForeColor=Color.White,
                Bounds=new Rectangle(232,335,208,44), DialogResult=DialogResult.OK, Cursor=Cursors.Hand };
            d.Controls.AddRange(new Control[]{header,detail,panel,hint,later,go});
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
            else if (manual) MessageBox.Show(this,"已是最新正式版。","轻录屏");
        }
        catch (Exception ex)
        {
            if (manual && !IsDisposed) MessageBox.Show(this,"检查更新失败，请稍后重试。\n"+ex.Message,"轻录屏");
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
                MessageBox.Show(this,"更新失败，请检查网络及程序目录写入权限。\n"+ex.Message,"轻录屏");
                return;
            }
        }
        updating=false;
        Close();
    }
}
