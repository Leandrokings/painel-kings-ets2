// Load/save of an ETS2 game.sii: handles the encrypted "ScsC" wrapper
// (AES-256-CBC + zlib + BSII) and plain-text SiiNunit saves.
// Writing back is always plain text: the game accepts it and re-encrypts
// on its next save (proven on Leandro's real save).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PainelKings.Core
{
    public sealed class SiiSaveFile
    {
        private static readonly Encoding Latin1 = Encoding.Latin1;

        // Fixed public SCS AES-256 key (hex), from the game binary / ets2-decrypt.
        private static readonly byte[] AesKey = Convert.FromHexString(
            "2a5fcb1791d22fb60245b3d8369ed0b2c27371563fbf1f3c9edf6b11825a5d0a");

        public string Path { get; private set; }
        public string Text { get; private set; }
        public bool WasEncrypted { get; private set; }

        private SiiSaveFile() { }

        public static bool GameIsRunning()
        {
            try { return Process.GetProcessesByName("eurotrucks2").Length > 0; }
            catch { return false; }
        }

        /// <summary>Find candidate autosave game.sii files, most recently modified first.</summary>
        public static List<string> FindSaveCandidates()
        {
            var found = new List<string>();
            var roots = new List<string>();
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(pf86)) roots.Add(System.IO.Path.Combine(pf86, "Steam", "userdata"));
            if (!string.IsNullOrEmpty(pf)) roots.Add(System.IO.Path.Combine(pf, "Steam", "userdata"));
            foreach (string root in roots)
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string f in Directory.EnumerateFiles(root,
                        "game.sii", SearchOption.AllDirectories))
                    {
                        // ...\userdata\<id>\227300\remote\profiles\<profile>\save\autosave\game.sii
                        if (f.Contains(@"\227300\remote\profiles\") &&
                            f.EndsWith(@"\save\autosave\game.sii", StringComparison.OrdinalIgnoreCase))
                            found.Add(f);
                    }
                }
                catch { /* ignore unreadable roots */ }
            }
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string profilesDir = System.IO.Path.Combine(docs, "Euro Truck Simulator 2", "profiles");
                if (Directory.Exists(profilesDir))
                {
                    foreach (string f in Directory.EnumerateFiles(profilesDir,
                        "game.sii", SearchOption.AllDirectories))
                    {
                        if (f.EndsWith(@"\save\autosave\game.sii", StringComparison.OrdinalIgnoreCase))
                            found.Add(f);
                    }
                }
            }
            catch { /* ignore */ }
            return found
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(f => { try { return File.GetLastWriteTime(f); } catch { return DateTime.MinValue; } })
                .ToList();
        }

        public static SiiSaveFile Load(string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            var result = new SiiSaveFile { Path = path };
            result.Text = DecodeBytes(raw, out bool encrypted);
            result.WasEncrypted = encrypted;
            return result;
        }

        private static bool StartsWith(byte[] raw, string magic)
        {
            if (raw.Length < magic.Length) return false;
            for (int i = 0; i < magic.Length; i++)
                if (raw[i] != (byte)magic[i]) return false;
            return true;
        }

        public static string DecodeBytes(byte[] raw, out bool wasEncrypted)
        {
            wasEncrypted = false;
            if (StartsWith(raw, "SiiNunit"))
                return Latin1.GetString(raw);
            if (StartsWith(raw, "BSII"))
                return BsiiDecoder.Decode(raw);
            if (raw.Length >= 56 && StartsWith(raw, "ScsC"))
            {
                wasEncrypted = true;
                byte[] iv = new byte[16];
                Array.Copy(raw, 36, iv, 0, 16);
                // raw[52..56] = decompressed size (sanity only, not needed)
                byte[] cipher = new byte[raw.Length - 56];
                Array.Copy(raw, 56, cipher, 0, cipher.Length);
                byte[] compressed;
                using (var aes = Aes.Create())
                {
                    aes.Key = AesKey;
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (var dec = aes.CreateDecryptor())
                        compressed = dec.TransformFinalBlock(cipher, 0, cipher.Length);
                }
                byte[] plain;
                using (var ms = new MemoryStream(compressed))
                using (var zs = new ZLibStream(ms, CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    zs.CopyTo(outMs);
                    plain = outMs.ToArray();
                }
                if (StartsWith(plain, "BSII"))
                    return BsiiDecoder.Decode(plain);
                if (StartsWith(plain, "SiiNunit"))
                    return Latin1.GetString(plain);
                throw new InvalidDataException("conteúdo descriptografado não é BSII nem SiiNunit");
            }
            throw new InvalidDataException("formato de save não reconhecido (nem ScsC, BSII ou SiiNunit)");
        }

        /// <summary>Make a timestamped backup next to the save; returns the backup path.</summary>
        public string Backup()
        {
            string dir = System.IO.Path.GetDirectoryName(Path);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string backup = System.IO.Path.Combine(dir, $"game.sii.bak-painel-{stamp}");
            int n = 1;
            while (File.Exists(backup))
                backup = System.IO.Path.Combine(dir, $"game.sii.bak-painel-{stamp}-{n++}");
            File.Copy(Path, backup);
            return backup;
        }

        public static List<string> ListBackups(string savePath)
        {
            string dir = System.IO.Path.GetDirectoryName(savePath);
            if (!Directory.Exists(dir)) return new List<string>();
            return Directory.EnumerateFiles(dir, "game.sii.bak-painel-*")
                .OrderByDescending(f => { try { return File.GetLastWriteTime(f); } catch { return DateTime.MinValue; } })
                .ToList();
        }

        /// <summary>Atomically replace the save file with the given text (temp file + replace).</summary>
        public void WriteText(string newText)
        {
            string dir = System.IO.Path.GetDirectoryName(Path);
            string tmp = System.IO.Path.Combine(dir, "game.sii.tmp-painel");
            File.WriteAllBytes(tmp, Latin1.GetBytes(newText));
            if (File.Exists(Path))
                File.Replace(tmp, Path, null);
            else
                File.Move(tmp, Path);
            Text = newText;
        }

        /// <summary>Re-read the file from disk and decode it (for post-write verification).</summary>
        public SiiSaveFile Reload()
        {
            return Load(Path);
        }
    }
}
