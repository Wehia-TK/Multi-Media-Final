using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SceneSpeak.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SceneSpeak.App
{
    /// <summary>
    /// Records one utterance per press, shows the microphone level, stops by itself after a pause, and has the
    /// recording transcribed offline by Whisper (a companion process, see Tools/SpeechHelper). Without Whisper the Windows
    /// recogniser answers instead, with several candidates so the app can pick the one that makes sense as a command.
    /// </summary>
    public sealed class VoiceInput : MonoBehaviour
    {
        public enum Phase { Idle, Waiting, Hearing, Thinking }

        /// <summary>Candidate transcripts, most likely first.</summary>
        public event Action<List<string>> Heard;
        public event Action<string> Failed;
        public event Action<Phase> Changed;
        public Phase State { get; private set; }
        /// <summary>A few words the next command is likely to contain; they help the recogniser with names.</summary>
        public Func<string> Hint;
        /// <summary>Microphone level from 0 to 1, for the meter.</summary>
        public float Level => State == Phase.Waiting || State == Phase.Hearing ? gate.Level : 0;

        const int Rate = 16000, MaxSeconds = 14;
        const float Pause = 1.1f, GiveUp = 7f;
        AudioClip clip; string device; int read; float started, lastLoud; readonly SpeechGate gate = new SpeechGate(); readonly List<float> samples = new List<float>(); readonly float[] block = new float[Rate / 50];
        Process helper; volatile bool ready; volatile string broken; readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>(); float asked;

        void Set(Phase p) { if (State == p) return; State = p; Changed?.Invoke(p); }
        void Fail(string m) { Set(Phase.Idle); Failed?.Invoke(m); }

        // Started early because loading the recogniser takes a moment.
        void Start() => Launch();

        void Launch()
        {
            var exe = Path.Combine(Application.streamingAssetsPath, "SpeechHelper.exe");
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) { broken = "Voice input needs Windows."; return; }
            if (!File.Exists(exe)) { broken = "The speech helper is missing. Run Tools/SpeechHelper/build.cmd."; return; }
            try
            {
                broken = null; ready = false;
                var words = Path.Combine(Application.temporaryCachePath, "vocabulary.txt"); File.WriteAllLines(words, Lexicon.Vocabulary().Concat(Lexicon.SpeechNames()));
                helper = new Process { StartInfo = new ProcessStartInfo(exe, "\"" + words + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 } };
                helper.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    if (e.Data == "READY") ready = true; else if (!ready && e.Data.StartsWith("ERROR")) broken = e.Data.Substring(6); else lines.Enqueue(e.Data);
                };
                helper.Start(); helper.BeginOutputReadLine();
            }
            catch (Exception e) { broken = "Voice input couldn't start: " + e.Message; }
        }

        /// <summary>Starts listening; pressed again, stops and transcribes what it has so far.</summary>
        public void Toggle()
        {
            if (State == Phase.Idle) Listen();
            else if (State != Phase.Thinking) Finish();
        }

        float[] recording; // set while a WAV file stands in for the microphone

        /// <summary>
        /// Listens to a 16 kHz mono 16-bit WAV file instead of the microphone, in real time and through the same
        /// detection, cleaning and recognition. Used by demo scripts (@hear), so that a demo can be repeated exactly.
        /// </summary>
        public void Play(string wav)
        {
            if (State != Phase.Idle) return;
            if (helper == null || helper.HasExited) Launch();
            if (broken != null) { Fail(broken); return; }
            var b = File.ReadAllBytes(wav); int at = 12;
            while (Encoding.ASCII.GetString(b, at, 4) != "data") at += 8 + BitConverter.ToInt32(b, at + 4);
            at += 8; recording = new float[(b.Length - at) / 2];
            for (int i = 0; i < recording.Length; i++) recording[i] = BitConverter.ToInt16(b, at + i * 2) / 32768f;
            samples.Clear(); read = 0; gate.Reset(); started = lastLoud = Time.realtimeSinceStartup; Set(Phase.Waiting);
        }

        void Listen()
        {
            if (helper == null || helper.HasExited) Launch();
            if (broken != null) { Fail(broken + " You can still type commands."); return; }
            if (Microphone.devices.Length == 0) { Fail("No microphone was found. You can still type commands."); return; }
            device = Microphone.devices[0]; // Windows lists its default input first
            clip = Microphone.Start(device, false, MaxSeconds + 1, Rate);
            if (clip == null) { Fail("Windows didn't let the app open \"" + device + "\"."); return; }
            samples.Clear(); read = 0; gate.Reset(); started = lastLoud = Time.realtimeSinceStartup;
            Set(Phase.Waiting);
        }

        void Update()
        {
            if (State == Phase.Thinking) { Answer(); return; }
            if (State == Phase.Idle) return;
            float now = Time.realtimeSinceStartup;
            int at = recording == null ? Microphone.GetPosition(device) : Mathf.Min(recording.Length, (int)((now - started) * Rate));
            while (read + block.Length <= at)
            {
                if (recording == null) clip.GetData(block, read); else Array.Copy(recording, read, block, 0, block.Length);
                read += block.Length;
                samples.AddRange(block);
                if (gate.Feed(block)) { lastLoud = now; if (State == Phase.Waiting) Set(Phase.Hearing); }
            }
            if (at == 0 && now - started > 2) { Stop(); Fail("\"" + device + "\" isn't sending any sound. Another program may be using it."); return; }
            if (State == Phase.Hearing && now - lastLoud > Pause || now - started > MaxSeconds) Finish();
            else if (State == Phase.Waiting && now - started > GiveUp) { Stop(); Fail(gate.Peak < 0.00005f ? "\"" + device + "\" is silent. Check that it isn't muted in Windows sound settings." : "I didn't hear anyone speak. Press Speak, then talk close to the microphone."); }
        }

        void Finish()
        {
            Stop();
            if (samples.Count < Rate / 3) { Fail("That was too short. Press Speak, then say the whole command."); return; }
            Transcribe(samples);
        }

        /// <summary>Boosts a quiet recording, writes it as a WAV file and hands it to the recogniser.</summary>
        void Transcribe(List<float> data)
        {
            data = SpeechGate.Trim(SpeechGate.Denoise(data), Rate);
            float max = 1e-4f, mean = 0; foreach (var x in data) mean += x; mean /= data.Count;
            foreach (var x in data) max = Mathf.Max(max, Mathf.Abs(x - mean));
            float gain = Mathf.Min(0.8f / max, 250);
            var path = Path.Combine(Application.temporaryCachePath, "speech.wav");
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = data.Count * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var x in data) w.Write((short)(Mathf.Clamp((x - mean) * gain, -1, 1) * 32767));
            }
            while (lines.TryDequeue(out _)) { }
            asked = Time.realtimeSinceStartup;
            try { helper.StandardInput.WriteLine(path + "\t" + (Hint?.Invoke() ?? "").Replace('\t', ' ').Replace('\n', ' ')); helper.StandardInput.Flush(); Set(Phase.Thinking); }
            catch (Exception e) { helper = null; Fail("The speech recogniser stopped: " + e.Message); }
        }

        void Answer()
        {
            if (!lines.TryDequeue(out var line))
            {
                if (broken != null) Fail(broken);
                else if (Time.realtimeSinceStartup - asked > 20) { Kill(); Fail("The speech recogniser took too long. Please try again."); }
                return;
            }
            TryDelete(Path.Combine(Application.temporaryCachePath, "speech.wav"));
            if (line.StartsWith("ERROR")) { Debug.LogWarning(line); Fail("The speech recogniser had a problem: " + line.Substring(5)); return; }
            var texts = line.Split('\t').Select(x => x.Substring(x.IndexOf('|') + 1).Trim()).Where(x => x != "").ToList();
            if (texts.Count == 0) { Fail("I heard you but couldn't make out any words. Please try again, a little closer."); return; }
            Set(Phase.Idle); Heard?.Invoke(texts);
        }

        static void TryDelete(string p) { try { File.Delete(p); } catch (IOException) { } }
        void Stop() { recording = null; if (device != null) Microphone.End(device); if (clip != null) Destroy(clip); clip = null; }
        void Kill() { try { if (helper != null && !helper.HasExited) helper.Kill(); } catch (InvalidOperationException) { } helper = null; }
        void OnDestroy() { Stop(); Kill(); }
    }
}
