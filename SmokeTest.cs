using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;

class SmokeTest
{
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
    static Type recorder;
    static Form form;

    static T Field<T>(string name)
    {
        return (T)recorder.GetField(name, Flags).GetValue(form);
    }

    static void Call(string name, params object[] args)
    {
        recorder.GetMethod(name, Flags).Invoke(form, args);
    }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        string program = Array.IndexOf(args, "standalone") >= 0 ? "LightScreenRecorder-win-x64.exe" : "轻录屏.exe";
        var assembly = Assembly.LoadFrom(Path.GetFullPath(Path.Combine("bin", program)));
        assembly.GetType("Boot").GetMethod("Install").Invoke(null, null);
        var updates = assembly.GetType("ReleaseUpdate");
        var parse = updates.GetMethod("Parse", BindingFlags.Static | BindingFlags.NonPublic);
        string expected = program.StartsWith("Light") ? program : "LightScreenRecorder-Lite-win-x64.exe";
        var v = assembly.GetName().Version;
        string json = "{'tag_name':'v2.0.0','assets':[{'name':'" + expected +
            "','size':123,'digest':'sha256:" + new string('b',64) + "'}]}";
        if (parse.Invoke(null,new object[]{json,v}) == null ||
            parse.Invoke(null,new object[]{json,new Version(2,0,0,0)}) != null ||
            parse.Invoke(null,new object[]{json,new Version(3,0,0,0)}) != null ||
            parse.Invoke(null,new object[]{json.Replace("'assets'", "'prerelease':true,'assets'"),v}) != null)
            throw new Exception("Release detection failed");
        var notesField = updates.GetField("Notes", BindingFlags.Instance | BindingFlags.NonPublic);
        string body = json.Replace("'assets'", "'body':'## 新功能\\n- 预览更新日志\\n<!-- end-changelog -->\\n附件','assets'");
        var preview = parse.Invoke(null, new object[]{body, v});
        string notes = (string)notesField.GetValue(preview);
        if (!notes.Contains("预览更新日志") || notes.Contains("附件") || notes.Contains("##"))
            throw new Exception("Release notes formatting failed");
        string history = (string)updates.GetMethod("History", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,null);
        if (!history.Contains("v" + v.ToString(3))) throw new Exception("Current changelog missing");
        Console.WriteLine("Update and changelog checks OK: " + expected);
        recorder = assembly.GetType("Recorder");
        string dir = Path.GetFullPath("bin/test-" + Guid.NewGuid().ToString("N"));
        recorder.GetField("config", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, Path.Combine(dir, "save-path.txt"));
        using (form = (Form)Activator.CreateInstance(recorder))
        {
            Call("SaveLocation", dir);
            Field<CheckBox>("sharp").Checked = false;
            Field<NumericUpDown>("custom").Value = 48;
            Call("SelectSize", 0);
            Call("SelectTier", 3);
            Call("SavePreferences");
        }
        form = (Form)Activator.CreateInstance(recorder);
        Call("SelectTier", 2);
        if (Field<CheckBox>("sharp").Checked || Field<int>("fps") != 48 || Field<int>("resolutionIndex") != 0 ||
            Field<string>("dir") != dir || !Field<CheckBox>("sys").Checked || Field<CheckBox>("mic").Checked)
            throw new Exception("Preference regression");
        Console.WriteLine("Preferences OK");
        if (Array.IndexOf(args, "record") < 0) { form.Dispose(); return; }

        var timer = new Timer { Interval = 100 };
        int tick = 0;
        timer.Tick += delegate {
            if (tick == 0 && Array.IndexOf(args, "standalone") < 0 && Field<bool>("checking")) return;
            ++tick;
            if (tick == 1) Call("Begin", new Rectangle(50, 50, 640, 360));
            if (tick == 15)
            {
                if (Field<Button>("updateButton").Enabled) throw new Exception("Update enabled during recording");
                Call("Toggle");
                Call("Toggle");
                if (!form.Text.Contains("正在继续")) throw new Exception("Resume indicated too early");
            }
            if (tick == 35) Call("Stop");
            if (tick > 35 && !Field<bool>("active")) form.Close();
            if (tick > 300) throw new Exception("Timed out");
        };
        timer.Start();
        Application.Run(form);
        if (Directory.GetFiles(dir, "*.mp4").Length != 1 || Field<int>("count") != 2)
            throw new Exception("Segment join failed");
        Console.WriteLine("Recording OK: " + dir);
    }
}
