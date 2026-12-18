using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

[assembly:System.Reflection.AssemblyVersion("1.0.1.0")]
[assembly:System.Reflection.AssemblyProduct("轻录屏")]
[assembly:System.Reflection.AssemblyTitle("轻录屏 · 轻量版")]
internal static class EncoderSetup
{
    const string Url =
        "https://files.pythonhosted.org/packages/2c/c6/fa760e12a2483469e2bf5058c5faff664acf66cadb4df2ad6205b016a73d/" +
        "imageio_ffmpeg-0.6.0-py3-none-win_amd64.whl";
    const string PackageHash = "02FA47C83703C37DF6BFE4896AAB339013F62BF02C5EBF2DCE6DA56AF04FFC0A";
    const string ExeHash = "2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3";
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string Folder = Path.Combine(Local, "轻录屏", "runtime", ExeHash.Substring(0, 12));
    internal static readonly string Target = Path.Combine(Folder, "ffmpeg.exe");

    static bool Verified(string file, string expected)
    {
        using (var hash = SHA256.Create()) using (var data = File.OpenRead(file)) return BitConverter
                .ToString(hash.ComputeHash(data))
                .Replace("-", "") == expected;
    }

    static bool Works(string file)
    {
        if (!File.Exists(file))
            return false;
        try
        {
            if (String.Equals(file, Target, StringComparison.OrdinalIgnoreCase) && !Verified(file, ExeHash))
                return false;
            using (var proc = Process.Start(new ProcessStartInfo(file, "-version") { UseShellExecute = false,
                                                                                     CreateNoWindow = true,
                                                                                     RedirectStandardOutput = true }))
            {
                var result = proc.StandardOutput.ReadToEndAsync();
                if (!proc.WaitForExit(4000))
                {
                    proc.Kill();
                    return false;
                }
                return proc.ExitCode == 0 && result.Wait(500) && result.Result.StartsWith("ffmpeg version ");
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static string Find()
    {
        string search = Application.StartupPath + ";" + Path.Combine(Local, @"Microsoft\WinGet\Links") + ";" + Folder +
                        ";" + Environment.GetEnvironmentVariable("PATH");
        foreach (string entry in search.Split(';'))
        {
            string dir = entry.Trim().Trim('"');
            if (dir.Length < 3 || dir[1] != ':' || dir[2] != '\\')
                continue;
            try
            {
                string file = Path.GetFullPath(Path.Combine(dir, "ffmpeg.exe"));
                if (Works(file))
                    return file;
            }
            catch (ArgumentException)
            {
            }
            catch (NotSupportedException)
            {
            }
            catch (IOException)
            {
            }
        }
        return null;
    }

    static void Extract(string zip, string temp, string target)
    {
        if (!Verified(zip, PackageHash))
            throw new InvalidDataException("下载文件校验失败，请重试。");
        using (var data = File.OpenRead(zip)) using (var archive = new ZipArchive(data, ZipArchiveMode.Read)) using (
            var input = archive.GetEntry("imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe")
                            .Open()) using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            input.CopyTo(output);
        if (!Verified(temp, ExeHash))
            throw new InvalidDataException("编码器校验失败，请重试。");
        if (File.Exists(target))
            File.Replace(temp, target, null);
        else
            File.Move(temp, target);
    }

    internal static async Task Install(WebClient client, CancellationToken cancel)
    {
        Directory.CreateDirectory(Folder);
        string temp = Path.Combine(Folder, Guid.NewGuid().ToString("N"));
        string zip = temp + ".zip";
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            await client.DownloadFileTaskAsync(new Uri(Url), zip);
            cancel.ThrowIfCancellationRequested();
            await Task.Run(() => Extract(zip, temp, Target));
            if (!await Task.Run(() => Works(Target)))
                throw new IOException("无法启动 FFmpeg，请检查运行权限。");
        }
        finally
        {
            File.Delete(zip);
            File.Delete(temp);
        }
    }
}

partial class Recorder
{
    bool checking;
    async Task CheckEncoder()
    {
        if (checking || active)
            return;
        checking = true;
        full.Enabled = part.Enabled = false;
        try
        {
            exe = await Task.Run(() => EncoderSetup.Find());
            if (IsDisposed || exe != null)
                return;
            using (var dialog = new Form {
                Text = "轻录屏 · 录制组件", BackColor = Ink.Base, ForeColor = Color.White, Font = Font,
                ClientSize = new Size(410, 201), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MaximizeBox = false,
                MinimizeBox = false
            }) using (var client = new WebClient()) using (var cancel = new CancellationTokenSource())
            {
                var label = new Label { Text = "未检测到可用的 FFmpeg", Bounds = new Rectangle(22, 18, 370, 28),
                                        Font = new Font(Font.FontFamily, 12, FontStyle.Bold) };
                var info =
                    new Label { Text = "下载约 30 MB，安装到当前用户目录。\n无需管理员权限，也可自行安装后重新检测。",
                                ForeColor = Color.Silver, Bounds = new Rectangle(22, 54, 369, 52) };
                var install =
                    new Ink { Text = "一键安装", BackColor = Ink.Red, Bounds = new Rectangle(20, 135, 180, 46) };
                var retry =
                    new Ink { Text = "重新检测", BackColor = Ink.Gray, Bounds = new Rectangle(210, 135, 180, 46) };
                var progress = new ProgressBar { Bounds = new Rectangle(23, 108, 364, 6), Visible = false };
                dialog.Controls.AddRange(new Control[] { label, info, progress, install, retry });
                bool busy = false;
                client.DownloadProgressChanged += (s, e) =>
                {
                    if (dialog.IsDisposed || !busy)
                        return;
                    progress.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
                    label.Text =
                        progress.Value == 100 ? "正在校验并安装…" : "正在下载 FFmpeg   " + progress.Value + "%";
                };
                dialog.FormClosing += (s, e) =>
                {
                    if (busy)
                    {
                        e.Cancel = true;
                        cancel.Cancel();
                        client.CancelAsync();
                    }
                };
                retry.Click += async delegate
                {
                    if (busy)
                    {
                        dialog.Close();
                        return;
                    }
                    retry.Enabled = install.Enabled = false;
                    exe = await Task.Run(() => EncoderSetup.Find());
                    if (dialog.IsDisposed)
                        return;
                    if (exe != null)
                        dialog.Close();
                    else
                    {
                        label.Text = "仍未找到可用的 FFmpeg";
                        retry.Enabled = install.Enabled = true;
                    }
                };
                install.Click += async delegate
                {
                    busy = true;
                    retry.Text = "取消";
                    install.Enabled = false;
                    progress.Visible = true;
                    progress.Value = 0;
                    label.Text = "正在连接下载源…";
                    info.Text = "来源：PyPI · imageio-ffmpeg 0.6.0\n仅提取 FFmpeg 7.1，并校验 SHA-256。";
                    try
                    {
                        await EncoderSetup.Install(client, cancel.Token);
                        exe = EncoderSetup.Target;
                    }
                    catch (Exception ex)
                    {
                        label.Text = "安装未完成";
                        info.Text = ex.Message;
                    }
                    finally
                    {
                        busy = false;
                        if (exe != null || cancel.IsCancellationRequested)
                            dialog.Close();
                        else
                        {
                            progress.Visible = false;
                            install.Enabled = true;
                            install.Text = "重试安装";
                            retry.Text = "重新检测";
                        }
                    }
                };
                dialog.ShowDialog(this);
            }
        }
        finally
        {
            checking = false;
            if (!IsDisposed)
            {
                full.Enabled = part.Enabled = true;
                if (exe == null)
                    status.Text = "缺少 FFmpeg · 点击录制安装";
                else
                    Summary();
            }
        }
    }
}
