using System.Text;

namespace WallpaperForge;

internal sealed class PkgEntry
{
    public string Name = "";
    public long Offset;
    public long Size;

    public string Extension => Path.GetExtension(Name).ToLowerInvariant();

    public override string ToString() => $"{Name} ({Size:N0} B)";
}

/// <summary>
/// Reader for Wallpaper Engine package files (.pkg / .mpkg).
/// Layout: uint32 &lt;8&gt; | "PKGM" | version(4 chars, e.g. "0014") | uint32 fileCount
///         then per entry: uint32 nameLen | name(UTF8) | uint32 offset | uint32 size
/// Entry offsets are relative to the end of the entry table.
/// </summary>
internal sealed class PkgArchive : IDisposable
{
    private readonly FileStream _fs;
    private readonly long _dataBase;

    public string FilePath { get; }
    public string Version { get; }
    public IReadOnlyList<PkgEntry> Entries { get; }

    private PkgArchive(string path, FileStream fs, string version, List<PkgEntry> entries, long dataBase)
    {
        FilePath = path;
        _fs = fs;
        Version = version;
        Entries = entries;
        _dataBase = dataBase;
    }

    public static bool LooksLikePkg(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[12];
            if (fs.Read(buf, 0, 12) < 12) return false;
            return Encoding.ASCII.GetString(buf, 4, 4) is "PKGM" or "PKGV";
        }
        catch { return false; }
    }

    public static PkgArchive Open(string path)
    {
        var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (fs.Length < 16) throw new InvalidDataException("文件太小，不是有效的壁纸包。");

            var head = new byte[12];
            fs.ReadExactly(head, 0, 12);
            string magic = Encoding.ASCII.GetString(head, 4, 4);

            if (magic == "PKGV")
                throw new InvalidDataException("这是一个 Wallpaper Engine 工程文件（PKGV），不是壁纸包。请拖入 .mpkg 或 .pkg 壁纸包。");
            if (magic != "PKGM")
                throw new InvalidDataException("不是 Wallpaper Engine 壁纸包（缺少 PKGM 标识）。");

            string version = Encoding.ASCII.GetString(head, 8, 4);

            using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);
            uint count = br.ReadUInt32();
            if (count == 0 || count > 200_000)
                throw new InvalidDataException($"壁纸包索引异常（文件项数 {count}）。");

            var raw = new List<(string Name, uint A, uint B)>();
            for (int i = 0; i < count; i++)
            {
                uint nameLen = br.ReadUInt32();
                if (nameLen > 8192) throw new InvalidDataException("壁纸包索引损坏（文件名长度异常）。");
                string name = Encoding.UTF8.GetString(br.ReadBytes((int)nameLen));
                uint a = br.ReadUInt32();
                uint b = br.ReadUInt32();
                raw.Add((name, a, b));
            }

            long dataBase = fs.Position;
            long fileLen = fs.Length;

            // Some package revisions store (size, offset) or absolute offsets. Pick the
            // interpretation under which every entry fits inside the file.
            var candidates = new List<(Func<uint, uint, long, (long off, long size)> map, string label)>
            {
                ((a, b, db) => (db + a, b), "relative/offset-size"),
                ((a, b, db) => (db + b, a), "relative/size-offset"),
                ((a, b, db) => (a, b), "absolute/offset-size"),
                ((a, b, db) => (b, a), "absolute/size-offset"),
            };

            foreach (var (map, label) in candidates)
            {
                long cursor = dataBase;
                bool ok = true;
                long total = 0;
                foreach (var (_, a, b) in raw)
                {
                    var (off, size) = map(a, b, dataBase);
                    if (off < 0 || size < 0 || off + size > fileLen) { ok = false; break; }
                    if (off < dataBase && label.StartsWith("relative")) { ok = false; break; }
                    total += size;
                    cursor = Math.Max(cursor, off + size);
                }
                if (!ok || total > fileLen + 64) continue;

                var entries = raw.Select(r =>
                {
                    var (off, size) = map(r.A, r.B, dataBase);
                    return new PkgEntry { Name = r.Name.Replace('\\', '/'), Offset = off, Size = size };
                }).ToList();

                // Reject interpretations that leave the payload overlapping the header heavily.
                if (entries.Sum(e => e.Size) == 0) continue;

                return new PkgArchive(path, fs, version, entries, dataBase);
            }

            throw new InvalidDataException("无法识别该壁纸包的索引结构。");
        }
        catch
        {
            fs.Dispose();
            throw;
        }
    }

    public byte[] ReadAll(PkgEntry entry)
    {
        if (entry.Size == 0) return Array.Empty<byte>();
        if (entry.Size > int.MaxValue) throw new InvalidDataException("单个文件过大。");
        var data = new byte[entry.Size];
        lock (_fs)
        {
            _fs.Position = entry.Offset;
            _fs.ReadExactly(data, 0, data.Length);
        }
        return data;
    }

    /// <summary>
    /// Extracts every entry below <paramref name="targetDir"/>; nested packages are expanded
    /// into a sibling folder so their media can be discovered too.
    /// </summary>
    public static List<string> ExtractRecursive(string pkgPath, string targetDir, int depth = 0)
    {
        var produced = new List<string>();
        Directory.CreateDirectory(targetDir);

        using var archive = Open(pkgPath);
        foreach (var entry in archive.Entries)
        {
            if (entry.Size == 0) continue;

            string rel = SanitizeRelPath(entry.Name);
            if (rel.Length == 0) continue;
            string dest = Path.Combine(targetDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

            using (var src = new FileStream(pkgPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                src.Position = entry.Offset;
                using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None);
                CopyRange(src, dst, entry.Size);
            }
            produced.Add(dest);
        }

        if (depth < 3)
        {
            foreach (var file in produced.ToList())
            {
                if (!file.EndsWith(".pkg", StringComparison.OrdinalIgnoreCase) &&
                    !file.EndsWith(".mpkg", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!LooksLikePkg(file)) continue;

                string nestedDir = file + "_";
                try
                {
                    var inner = ExtractRecursive(file, nestedDir, depth + 1);
                    produced.AddRange(inner);
                }
                catch
                {
                    // A broken nested package must not abort the whole extraction.
                }
            }
        }

        return produced.Where(File.Exists).ToList();
    }

    private static string SanitizeRelPath(string name)
    {
        var parts = name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var safe = new List<string>();
        foreach (var part in parts)
        {
            if (part is "." or "..") continue;
            var cleaned = new string(part.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            if (cleaned.Length > 0) safe.Add(cleaned);
        }
        return string.Join(Path.DirectorySeparatorChar, safe);
    }

    private static void CopyRange(Stream src, Stream dst, long length)
    {
        var buffer = new byte[1024 * 512];
        long remaining = length;
        while (remaining > 0)
        {
            int want = (int)Math.Min(buffer.Length, remaining);
            int read = src.Read(buffer, 0, want);
            if (read <= 0) break;
            dst.Write(buffer, 0, read);
            remaining -= read;
        }
    }

    public void Dispose() => _fs.Dispose();
}
