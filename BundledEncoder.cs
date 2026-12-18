using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Reflection;

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyProduct("轻录屏")]
[assembly: AssemblyTitle("轻录屏 Windows x64")]

internal static class BundledEncoder
{
    const string Digest = "2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3";

    static bool Valid(string path)
    {
        if (!File.Exists(path)) return false;
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") == Digest;
    }

    static Stream Resource(string name)
    {
        return typeof(BundledEncoder).Assembly.GetManifestResourceStream(name);
    }

    internal static string Resolve()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                "轻录屏", "runtime", Digest.Substring(0, 12));
        var target = Path.Combine(root, "ffmpeg.exe");
        Directory.CreateDirectory(root);
        if (Valid(target)) return target;

        string temp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var input = new GZipStream(Resource("encoder.gz"), CompressionMode.Decompress))
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                input.CopyTo(output);
            if (!Valid(temp)) throw new InvalidDataException("编码器校验失败，请重新下载轻录屏。");
            foreach (string name in new[]{"NAudio-LICENSE.txt", "FFmpeg-GPLv3.txt", "NOTICE.txt"})
            {
                using (var input = Resource(name))
                using (var output = File.Create(Path.Combine(root, name)))
                    input.CopyTo(output);
            }
            if (File.Exists(target)) File.Replace(temp, target, null);
            else File.Move(temp, target);
        }
        catch (IOException)
        {
            if (!Valid(target)) throw;
        }
        finally { File.Delete(temp); }
        return target;
    }
}
