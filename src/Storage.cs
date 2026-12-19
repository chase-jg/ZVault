using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading;
#if !PORTABLE
using System.Windows;
#endif
partial class Vault
{
#if PORTABLE
    static string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "ZVault", "Data"), path = Path.Combine(dir, "密码库.zvault");
#else
    static string dir = Path.Combine(AppContext.BaseDirectory, "Data"), path = Path.Combine(dir, "密码库.zvault");
#endif
    static byte[] magic = "ZVL1"u8.ToArray();
    static byte[] grouped = "ZVL2"u8.ToArray();
    static bool Known(byte[] b) => b.Length >= 50 && (b.AsSpan(0, 4).SequenceEqual(magic) || b.AsSpan(0, 4).SequenceEqual(grouped));
    record Contents(List<string> Groups, List<string[]> Accounts);
    List<string> groups = new();
    string filterGroup;
    static string GroupOf(string[] a) => a.Length == 4 ? a[3] : "";
    static bool AllowedName(string name) => !string.IsNullOrWhiteSpace(name) && name == name.Trim() && name.Length <= 40 && !name.Any(char.IsControl) && name != "未分组" && name != "全部账号";
    static bool Valid(string p) => p.EnumerateRunes().Count() >= 10 && new[] { "[A-Z]", "[a-z]", "[0-9]", @"[\p{P}\p{S}]" }.Count(t => Regex.IsMatch(p, t)) >= 3;
    static byte[] Derive(string p, byte[] s) => Rfc2898DeriveBytes.Pbkdf2(p, s, 600000, HashAlgorithmName.SHA256, 32);
    static byte[] Seal(byte[] k, byte[] salt, List<string[]> data, List<string> names, bool v2)
    {
        var header = v2 ? grouped : magic;
        var pt = v2 ? JsonSerializer.SerializeToUtf8Bytes(new Contents(names, data)) : JsonSerializer.SerializeToUtf8Bytes(data);
        var b = new byte[48 + pt.Length]; header.CopyTo(b, 0); salt.CopyTo(b, 4); RandomNumberGenerator.Fill(b.AsSpan(20, 12));
        using var aes = new AesGcm(k, 16);
        aes.Encrypt(b.AsSpan(20, 12), pt, b.AsSpan(32, pt.Length), b.AsSpan(32 + pt.Length), header);
        CryptographicOperations.ZeroMemory(pt); return b;
    }
    static Contents Open(byte[] b, byte[] k)
    {
        if (!Known(b)) throw new InvalidDataException();
        using var aes = new AesGcm(k, 16); var pt = new byte[b.Length - 48];
        try
        {
            aes.Decrypt(b.AsSpan(20, 12), b.AsSpan(32, pt.Length), b.AsSpan(b.Length - 16), pt, b.AsSpan(0, 4));
            bool v2 = b.AsSpan(0, 4).SequenceEqual(grouped);
            var a = v2 ? JsonSerializer.Deserialize<Contents>(pt) : new Contents(new(), JsonSerializer.Deserialize<List<string[]>>(pt));
            if (a?.Groups == null || a.Accounts == null || !a.Groups.All(AllowedName) || a.Groups.Distinct(StringComparer.OrdinalIgnoreCase).Count() != a.Groups.Count) throw new InvalidDataException();
            var names = new HashSet<string>(a.Groups);
            foreach (var r in a.Accounts) { if (r == null || !(r.Length == 3 || v2 && r.Length == 4 && names.Contains(r[3])) || r.Any(x => x == null)) throw new InvalidDataException(); if (r[2] != "") Otp(r[2], 0); }
            return a;
        }
        finally { CryptographicOperations.ZeroMemory(pt); }
    }
    static string Otp(string s, long seconds)
    {
        var bytes = new List<byte>(); int n = 0, v = 0;
        foreach (char c in Regex.Replace(s.ToUpperInvariant(), @"\s", "").TrimEnd('='))
        {
            int d = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c); if (d < 0) throw new FormatException();
            v = v << 5 | d; n += 5; if (n >= 8) { n -= 8; bytes.Add((byte)(v >> n)); }
        }
        if (bytes.Count == 0 || n >= 5 || (v & ((1 << n) - 1)) != 0) throw new FormatException();
        Span<byte> t = stackalloc byte[8]; BinaryPrimitives.WriteInt64BigEndian(t, seconds / 30);
        var h = HMACSHA1.HashData(bytes.ToArray(), t); return ((BinaryPrimitives.ReadInt32BigEndian(h.AsSpan(h[19] & 15)) & int.MaxValue) % 1000000).ToString("D6");
    }
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    byte[] key, salt, raw; List<string[]> rows = new(); string[] selected;
    long last = Environment.TickCount64, until;
#if !PORTABLE
    uint clip;
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
#endif
    void Save(List<string[]> next, List<string> names = null)
    {
        Directory.CreateDirectory(dir);
        names ??= groups;
        bool upgrade = names.Count > 0 && raw != null && raw.AsSpan(0, 4).SequenceEqual(magic);
        var buf = Seal(key, salt, next, names, names.Count > 0 || raw != null && raw.AsSpan(0, 4).SequenceEqual(grouped));
        if (raw != null && !File.ReadAllBytes(path).SequenceEqual(raw)) throw new IOException("文件已变更，请重新打开。");
        var tmp = path + "." + Guid.NewGuid() + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) { fs.Write(buf); fs.Flush(true); }
        string backup = null;
        if (upgrade)
        {
            var folder = Path.Combine(Path.GetDirectoryName(dir), "Backups");
            Directory.CreateDirectory(folder);
            backup = Path.Combine(folder, "分组升级前-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N")[..6] + ".zvault");
        }
        if (raw == null) File.Move(tmp, path); else File.Replace(tmp, path, backup);
        raw = buf; rows = next; groups = names;
    }
    void Wipe()
    {
        if (key != null) CryptographicOperations.ZeroMemory(key);
        key = salt = raw = null; rows = new(); groups = new(); filterGroup = null; selected = null; Expire(true);
    }
#if !PORTABLE
    void Expire(bool force)
    {
        if (clip != 0 && (force || Environment.TickCount64 >= until)) try { if (GetClipboardSequenceNumber() == clip) Clipboard.Clear(); clip = 0; } catch { }
    }
    void Copy(string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        var d = new DataObject(); d.SetText(value, TextDataFormat.UnicodeText);
        d.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
        d.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
        Clipboard.SetDataObject(d, true); clip = GetClipboardSequenceNumber(); until = Environment.TickCount64 + 30000; Notify("已复制，30 秒后自动清理剪贴板");
    }


#endif
}
