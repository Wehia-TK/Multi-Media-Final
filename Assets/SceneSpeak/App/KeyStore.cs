using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SceneSpeak.App
{
    /// <summary>
    /// Keeps the user's API key in their own app-data folder, encrypted by Windows so that only this Windows account can read it.
    /// It is never part of the project or of a build.
    /// </summary>
    static class KeyStore
    {
        static string File => Path.Combine(Application.persistentDataPath, "claude.key");

        [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public IntPtr Data; }
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref Blob input, string about, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptUnprotectData(ref Blob input, IntPtr about, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        const int NoPrompt = 1;

        static byte[] Crypt(byte[] data, bool protect)
        {
            var input = new Blob { Size = data.Length, Data = Marshal.AllocHGlobal(data.Length) }; var output = new Blob();
            try
            {
                Marshal.Copy(data, 0, input.Data, data.Length);
                if (!(protect ? CryptProtectData(ref input, "SceneSpeak", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, out output) : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, out output))) return null;
                var result = new byte[output.Size]; Marshal.Copy(output.Data, result, 0, output.Size); return result;
            }
            finally { Marshal.FreeHGlobal(input.Data); if (output.Data != IntPtr.Zero) LocalFree(output.Data); }
        }

        /// <summary>False when it couldn't be stored; the key then only lasts until the app closes.</summary>
        public static bool Save(string key)
        {
            try { var locked = Crypt(Encoding.UTF8.GetBytes(key), true); if (locked == null) return false; System.IO.File.WriteAllBytes(File, locked); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is DllNotFoundException) { return false; }
        }

        /// <summary>Null when there is none, or when it was saved by another Windows account.</summary>
        public static string Load()
        {
            try { if (!System.IO.File.Exists(File)) return null; var open = Crypt(System.IO.File.ReadAllBytes(File), false); return open == null ? null : Encoding.UTF8.GetString(open); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is DllNotFoundException) { return null; }
        }

        public static void Forget() { try { System.IO.File.Delete(File); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    }
}
