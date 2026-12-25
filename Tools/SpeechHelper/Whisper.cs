// Runs whisper.cpp's local server beside the helper and sends it recordings. Nothing leaves this computer:
// the server only listens on 127.0.0.1, on a port that was free when it started.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

sealed class Whisper
{
    readonly string address; readonly Process server;

    /// <summary>Null when Whisper isn't installed or doesn't start; the caller then uses the Windows recogniser.</summary>
    public static Whisper Start(string folder)
    {
        var exe = Path.Combine(folder, "whisper-server.exe"); var model = Path.Combine(folder, "ggml-small.en-q5_1.bin");
        if (!File.Exists(exe) || !File.Exists(model)) return null;
        try
        {
            var w = new Whisper(exe, model, folder);
            for (int i = 0; i < 200 && !w.server.HasExited; i++) { if (w.Alive()) return w; Thread.Sleep(100); }
            if (!w.server.HasExited) w.server.Kill();
        }
        catch (Exception) { }
        return null;
    }

    Whisper(string exe, string model, string folder)
    {
        var free = new TcpListener(IPAddress.Loopback, 0); free.Start(); int port = ((IPEndPoint)free.LocalEndpoint).Port; free.Stop();
        address = "http://127.0.0.1:" + port;
        int threads = Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2 - 2));
        server = Process.Start(new ProcessStartInfo(exe, "-m \"" + model + "\" -t " + threads + " -l en -nt -sns --host 127.0.0.1 --port " + port) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true });
        server.OutputDataReceived += (s, e) => { }; server.ErrorDataReceived += (s, e) => { }; server.BeginOutputReadLine(); server.BeginErrorReadLine();
        Tie(server);
    }

    HttpWebRequest Request(string path) { var r = (HttpWebRequest)WebRequest.Create(address + path); r.Proxy = null; r.Timeout = r.ReadWriteTimeout = 18000; r.ServicePoint.Expect100Continue = false; return r; }

    bool Alive() { try { using (Request("/").GetResponse()) return true; } catch (WebException) { return false; } }

    /// <summary>
    /// The hint is text in the style of what is about to be said, with the names of the things in the scene. Whisper continues it,
    /// so it expects "kiosks" instead of an ordinary English word that sounds alike. When it only repeats the hint, the hint is dropped.
    /// </summary>
    public string Transcribe(string wav, string hint)
    {
        var text = Ask(wav, hint); if (hint == "" || text == "") return text;
        string a = Letters(text), b = Letters(hint); return b.Contains(a) && a.Length > 12 || a.Contains(b) ? Ask(wav, "") : text;
    }

    static string Letters(string s) { return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", ""); }

    string Ask(string wav, string hint)
    {
        var audio = File.ReadAllBytes(wav); double seconds = (audio.Length - 44) / 32000.0;
        // Whisper normally looks at 30 seconds (1500 steps). A command is far shorter, and a smaller window is three times as fast.
        int window = seconds < 9 ? 512 : seconds < 14 ? 768 : 1500;
        const string line = "\r\n", mark = "----scenespeak"; var head = new StringBuilder();
        foreach (var f in new[] { "response_format|json", "temperature|0", "audio_ctx|" + window, "prompt|" + Regex.Replace(hint, "[^A-Za-z0-9 ,.']+", " ") }) { var p = f.Split('|'); head.Append("--" + mark + line + "Content-Disposition: form-data; name=\"" + p[0] + "\"" + line + line + p[1] + line); }
        head.Append("--" + mark + line + "Content-Disposition: form-data; name=\"file\"; filename=\"speech.wav\"" + line + "Content-Type: audio/wav" + line + line);
        var r = Request("/inference"); r.Method = "POST"; r.ContentType = "multipart/form-data; boundary=" + mark;
        byte[] a = Encoding.ASCII.GetBytes(head.ToString()), z = Encoding.ASCII.GetBytes(line + "--" + mark + "--" + line); r.ContentLength = a.Length + audio.Length + z.Length;
        using (var o = r.GetRequestStream()) { o.Write(a, 0, a.Length); o.Write(audio, 0, audio.Length); o.Write(z, 0, z.Length); }
        string json; using (var reply = r.GetResponse()) using (var i = new StreamReader(reply.GetResponseStream(), Encoding.UTF8)) json = i.ReadToEnd();
        var m = Regex.Match(json, "\"text\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""); if (!m.Success) return "";
        var text = Regex.Replace(Regex.Unescape(m.Groups[1].Value), @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", " "); // "[BLANK_AUDIO]", "(music)"
        text = Regex.Replace(text, @"\s+", " ").Trim().TrimEnd('.', '!', ' ');
        return Regex.IsMatch(text, @"[A-Za-z0-9]") ? text : "";
    }

    // ---- closes the server together with this process, even when this process is killed ----

    [StructLayout(LayoutKind.Sequential)] struct Limits { public long A, B; public uint Flags; public UIntPtr C, D; public uint E; public UIntPtr F; public uint G, H; public ulong I, J, K, L, M, N; public UIntPtr O, P, Q, R; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits limits, int size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    static void Tie(Process p)
    {
        var job = CreateJobObject(IntPtr.Zero, null); var l = new Limits { Flags = 0x2000 }; // KILL_ON_JOB_CLOSE
        SetInformationJobObject(job, 9, ref l, Marshal.SizeOf(typeof(Limits))); AssignProcessToJobObject(job, p.Handle);
    }
}
