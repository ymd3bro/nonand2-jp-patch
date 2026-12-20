// 『存在/しない逐夢者：銀葱の森』 日本語化パッチ 適用ツール
//
// ゲーム本体のファイル（resources.assets / sharedassets0.assets）に、同梱の差分データを
// 当てて日本語版のファイルを作ります。差分データに入っているのは書き換えた部分（翻訳テキストと
// 日本語にした画像）だけで、元のファイルと同じ部分は手元のゲームのファイルからコピーします。
// 元のファイルは必ずバックアップしてから置き換えます。
//
// 使い方:  Nonand2JP.exe                     … メニューを表示
//          Nonand2JP.exe install [ゲームのフォルダ] [--yes]
//          Nonand2JP.exe restore [ゲームのフォルダ] [--yes]
//          Nonand2JP.exe status  [ゲームのフォルダ]
// テスト用: --patch <ファイル>  --stream-dir <フォルダ>
//
// C# 5（Windows 標準の csc.exe）でビルドできるように書いてあります。build.ps1 を参照。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

static class Program
{
    const string DataDirName = "project_nonmp_Data";
    const string SteamDirName = "nonand2";
    const string BackupExt = ".jp-backup";
    static readonly string[] BackupExts = { ".jp-backup", ".bak", ".orig" };

    sealed class Op { public byte Kind; public long Off; public int Len; public int DataPos; }
    sealed class Obj { public int OrigLen, NewLen; public Op[] Ops; }
    sealed class PFile
    {
        public string Name, StreamName;
        public long OrigSize, NewSize, TablePos;
        public byte[] OrigSha, NewSha;
        public int ObjCount;
        public Dictionary<long, Obj> Objs = new Dictionary<long, Obj>();
    }
    sealed class Patch { public string Title, Version, Build; public List<PFile> Files = new List<PFile>(); public byte[] Body; }

    enum State { Original, Japanese, Unknown, Missing }
    sealed class Plan { public PFile F; public string Path; public State State; public string Backup; }

    static bool assumeYes;
    static string streamDir;

    static int Main(string[] args)
    {
        bool interactive = false;
        int code;
        try
        {
            SetupConsole();
            string mode = null, gameArg = null, patchPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--yes" || a == "-y") assumeYes = true;
                else if (a == "--patch" && i + 1 < args.Length) patchPath = args[++i];
                else if (a == "--stream-dir" && i + 1 < args.Length) streamDir = args[++i];
                else if (a == "install" || a == "restore" || a == "status") mode = a;
                else if (a == "--help" || a == "-h" || a == "/?") { Usage(); return 0; }
                else if (gameArg == null) gameArg = a;
                else throw new UserError("引数が分かりません: " + a);
            }
            interactive = mode == null;
            Patch p = LoadPatch(patchPath);
            Body = p.Body;
            Console.WriteLine(p.Title + "  v" + ToolVersion + (p.Version == ToolVersion ? "" : "（翻訳データ v" + p.Version + "）"));
            Console.WriteLine("対応するゲームのバージョン: Steam ビルド " + p.Build);
            Console.WriteLine();
            string data = FindDataDir(gameArg, interactive);
            Console.WriteLine("ゲームのフォルダ: " + Path.GetDirectoryName(data));
            Console.WriteLine("ファイルを確認しています…");
            List<Plan> plans = Inspect(p, data);
            foreach (Plan pl in plans) Console.WriteLine("  " + pl.F.Name + " : " + Describe(pl));
            Console.WriteLine();
            if (interactive)
            {
                Console.WriteLine("  1 : 日本語化する (install)");
                Console.WriteLine("  2 : 元に戻す (restore)");
                Console.WriteLine("  0 : 何もしないで終了 (quit)");
                Console.Write("番号を入力して Enter > ");
                string s = (Console.ReadLine() ?? "").Trim();
                Console.WriteLine();
                mode = s == "1" ? "install" : s == "2" ? "restore" : "status";
            }
            if (mode == "install") code = Install(p, data, plans);
            else if (mode == "restore") code = Restore(plans);
            else code = 0;
        }
        catch (UserError e) { Console.WriteLine(); Console.WriteLine("中止しました: " + e.Message); code = 1; }
        catch (IOException e) { Console.WriteLine(); Console.WriteLine("中止しました（ファイルを読み書きできません）: " + e.Message); Console.WriteLine("ゲームを起動している場合は終了してから、もう一度実行してください。"); code = 1; }
        catch (UnauthorizedAccessException e) { Console.WriteLine(); Console.WriteLine("中止しました（書き込みが許可されていません）: " + e.Message); code = 1; }
        if (interactive)
        {
            Console.WriteLine();
            Console.Write("Enter キーで終了します。 (Press Enter to close.) ");
            Console.ReadLine();
        }
        RestoreConsole();
        return code;
    }

    // ---------------------------------------------------------------- console

    const string ToolVersion = "1.0.2";   // 配布物のバージョン。翻訳データ（patch.n2jp）のバージョンとは別に持ちます。
    static Encoding savedOut, savedIn;

    // 日本語版でない Windows（システム ロケールが英語など）では、コンソールのコードページが日本語を
    // 表示できず、文字がすべて「?」になります。その場合はこのツールが動いている間だけ UTF-8 に切り替えます。
    static void SetupConsole()
    {
        try
        {
            if (Console.IsOutputRedirected) { Console.OutputEncoding = new UTF8Encoding(false); return; }
            int cp = Console.OutputEncoding.CodePage;
            if (cp == 932 || cp == 65001) return;
            Encoding o = Console.OutputEncoding;
            Console.OutputEncoding = new UTF8Encoding(false);
            savedOut = o;
            if (!Console.IsInputRedirected)
            {
                Encoding i = Console.InputEncoding;
                Console.InputEncoding = new UTF8Encoding(false);
                savedIn = i;
            }
        }
        catch (Exception) { }
    }

    static void RestoreConsole()
    {
        try { if (savedIn != null) Console.InputEncoding = savedIn; } catch (Exception) { }
        try { if (savedOut != null) { Console.Out.Flush(); Console.OutputEncoding = savedOut; } } catch (Exception) { }
    }

    sealed class UserError : Exception { public UserError(string m) : base(m) { } }

    static void Usage()
    {
        Console.WriteLine("Nonand2JP.exe                               メニューを表示");
        Console.WriteLine("Nonand2JP.exe install [ゲームのフォルダ] [--yes]  日本語化する");
        Console.WriteLine("Nonand2JP.exe restore [ゲームのフォルダ] [--yes]  元に戻す");
        Console.WriteLine("Nonand2JP.exe status  [ゲームのフォルダ]          状態を表示するだけ");
    }

    // ---------------------------------------------------------------- patch data

    static Patch LoadPatch(string path)
    {
        byte[] raw;
        if (path != null) raw = File.ReadAllBytes(path);
        else
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("patch.n2jp"))
            {
                if (s == null) throw new UserError("パッチデータが入っていません（--patch でファイルを指定してください）。");
                raw = new byte[s.Length];
                ReadFully(s, raw, 0, raw.Length);
            }
        }
        if (raw.Length < 12 || raw[0] != 'N' || raw[1] != '2' || raw[2] != 'J' || raw[3] != 'P' || BitConverter.ToUInt32(raw, 4) != 1)
            throw new UserError("パッチデータの形式が違います。");
        byte[] body = new byte[BitConverter.ToInt32(raw, 8)];
        using (DeflateStream z = new DeflateStream(new MemoryStream(raw, 12, raw.Length - 12), CompressionMode.Decompress))
            ReadFully(z, body, 0, body.Length);
        Patch p = new Patch();
        p.Body = body;
        using (BinaryReader r = new BinaryReader(new MemoryStream(body)))
        {
            p.Title = Str(r); p.Version = Str(r); p.Build = Str(r);
            int nFiles = r.ReadInt32();
            for (int i = 0; i < nFiles; i++)
            {
                PFile f = new PFile();
                f.Name = Str(r);
                f.OrigSize = r.ReadInt64(); f.OrigSha = r.ReadBytes(32);
                f.NewSize = r.ReadInt64(); f.NewSha = r.ReadBytes(32);
                f.StreamName = Str(r);
                f.TablePos = r.ReadInt64(); f.ObjCount = r.ReadInt32();
                int changed = r.ReadInt32();
                for (int j = 0; j < changed; j++)
                {
                    long id = r.ReadInt64();
                    Obj o = new Obj();
                    o.OrigLen = r.ReadInt32(); o.NewLen = r.ReadInt32();
                    o.Ops = new Op[r.ReadInt32()];
                    for (int k = 0; k < o.Ops.Length; k++)
                    {
                        Op op = new Op();
                        op.Kind = r.ReadByte();
                        if (op.Kind == 0) { op.Len = r.ReadInt32(); op.DataPos = (int)r.BaseStream.Position; r.BaseStream.Position += op.Len; }
                        else if (op.Kind == 1) { op.Off = r.ReadUInt32(); op.Len = r.ReadInt32(); }
                        else if (op.Kind == 2) { op.Off = r.ReadInt64(); op.Len = r.ReadInt32(); }
                        else throw new UserError("パッチデータが壊れています。");
                        o.Ops[k] = op;
                    }
                    f.Objs.Add(id, o);
                }
                p.Files.Add(f);
            }
        }
        return p;
    }

    static string Str(BinaryReader r) { return Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())); }

    static void ReadFully(Stream s, byte[] buf, int off, int len)
    {
        while (len > 0)
        {
            int n = s.Read(buf, off, len);
            if (n <= 0) throw new UserError("データが途中で終わっています。");
            off += n; len -= n;
        }
    }

    // ---------------------------------------------------------------- finding the game

    static string DataDirOf(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        try
        {
            dir = dir.Trim().Trim('"');
            if (File.Exists(dir)) dir = Path.GetDirectoryName(dir);
            if (!Directory.Exists(dir)) return null;
            if (string.Equals(Path.GetFileName(dir.TrimEnd('\\', '/')), DataDirName, StringComparison.OrdinalIgnoreCase)) return Path.GetFullPath(dir).TrimEnd('\\', '/');
            string d = Path.Combine(dir, DataDirName);
            return Directory.Exists(d) ? Path.GetFullPath(d) : null;
        }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    static string FindDataDir(string arg, bool interactive)
    {
        if (arg != null)
        {
            string d = DataDirOf(arg);
            if (d == null) throw new UserError("指定したフォルダに " + DataDirName + " がありません: " + arg);
            return d;
        }
        List<string> tries = new List<string>();
        string here = AppDomain.CurrentDomain.BaseDirectory;
        tries.Add(here);
        tries.Add(Path.GetDirectoryName(here.TrimEnd('\\')));
        foreach (string lib in SteamLibraries()) tries.Add(Path.Combine(lib, "steamapps", "common", SteamDirName));
        foreach (string t in tries)
        {
            string d = DataDirOf(t);
            if (d != null) return d;
        }
        if (!interactive) throw new UserError("ゲームのフォルダが見つかりません。フォルダを引数で指定してください。");
        Console.WriteLine("ゲームのフォルダが見つかりませんでした。");
        Console.WriteLine("Steam のライブラリでゲームを右クリック →「管理」→「ローカルファイルを閲覧」で開くフォルダを、");
        Console.WriteLine("この画面にドラッグ＆ドロップして Enter を押してください。");
        Console.Write("> ");
        string typed = DataDirOf(Console.ReadLine());
        if (typed == null) throw new UserError("そのフォルダに " + DataDirName + " がありません。");
        return typed;
    }

    static List<string> SteamLibraries()
    {
        List<string> libs = new List<string>();
        List<string> roots = new List<string>();
        try { roots.Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string); } catch (Exception) { }
        try { roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string); } catch (Exception) { }
        try { roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string); } catch (Exception) { }
        foreach (string r0 in roots)
        {
            if (string.IsNullOrEmpty(r0)) continue;
            string r = r0.Replace('/', '\\');
            if (!libs.Contains(r)) libs.Add(r);
            try
            {
                string vdf = Path.Combine(r, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                foreach (string line in File.ReadAllLines(vdf))
                {
                    string t = line.Trim();
                    if (!t.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase)) continue;
                    int b = t.LastIndexOf('"');
                    int a = b > 0 ? t.LastIndexOf('"', b - 1) : -1;
                    if (a < 6) continue;
                    string path = t.Substring(a + 1, b - a - 1).Replace("\\\\", "\\");
                    if (!libs.Contains(path)) libs.Add(path);
                }
            }
            catch (Exception) { }
        }
        return libs;
    }

    // ---------------------------------------------------------------- state of the game files

    static byte[] Sha(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            return sha.ComputeHash(fs);
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static List<Plan> Inspect(Patch p, string data)
    {
        List<Plan> plans = new List<Plan>();
        foreach (PFile f in p.Files)
        {
            Plan pl = new Plan();
            pl.F = f;
            pl.Path = Path.Combine(data, f.Name);
            if (!File.Exists(pl.Path)) pl.State = State.Missing;
            else
            {
                long len = new FileInfo(pl.Path).Length;
                byte[] h = len == f.OrigSize || len == f.NewSize ? Sha(pl.Path) : null;
                pl.State = h != null && Same(h, f.OrigSha) ? State.Original : h != null && Same(h, f.NewSha) ? State.Japanese : State.Unknown;
            }
            // a copy of the original file, if there is one
            foreach (string ext in BackupExts)
            {
                string b = pl.Path + ext;
                if (File.Exists(b) && new FileInfo(b).Length == f.OrigSize && Same(Sha(b), f.OrigSha)) { pl.Backup = b; break; }
            }
            plans.Add(pl);
        }
        return plans;
    }

    static string Describe(Plan pl)
    {
        string b = pl.Backup != null ? "（元のファイルの控えあり: " + Path.GetFileName(pl.Backup) + "）" : "";
        switch (pl.State)
        {
            case State.Original: return "元のファイル (original)" + b;
            case State.Japanese: return "日本語化済み（このバージョン） (Japanese)" + b;
            case State.Missing: return "ファイルがありません (missing)";
            default: return "このパッチが知らない内容です (unknown)" + b;
        }
    }

    static bool Confirm(string question)
    {
        if (assumeYes) return true;
        Console.Write(question + " [y/N] > ");
        string s = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
        return s == "y" || s == "yes";
    }

    // ---------------------------------------------------------------- install

    static int Install(Patch p, string data, List<Plan> plans)
    {
        bool anyUnknownWithBackup = false;
        foreach (Plan pl in plans)
        {
            if (pl.State == State.Missing) throw new UserError(pl.F.Name + " がありません。ゲームのフォルダが正しいか確認してください。");
            if (pl.State == State.Unknown && pl.Backup == null)
                throw new UserError(pl.F.Name + " が、このパッチの対応バージョン（Steam ビルド " + p.Build + "）と違います。\n" +
                    "ゲームが更新されたか、別の MOD が入っています。別の MOD を入れている場合は、Steam の\n" +
                    "「インストール済みファイルの整合性を確認」で元に戻してから実行してください。\n" +
                    "ゲームが更新された場合は、新しいバージョンに対応したパッチが必要です。");
            if (pl.State == State.Unknown) anyUnknownWithBackup = true;
        }
        if (anyUnknownWithBackup)
        {
            Console.WriteLine("今のファイルはこのパッチが知らない内容ですが、元のファイルの控えが見つかりました。");
            Console.WriteLine("別の日本語化 MOD や古いパッチを入れている場合は、控えから作り直せます。");
            Console.WriteLine("ただし、ゲームが更新された直後の場合は古い控えから作ると起動しなくなります。");
            if (!Confirm("控えのファイルを元にして日本語化しますか？")) throw new UserError("何も変更していません。");
        }
        bool todo = false;
        foreach (Plan pl in plans) if (pl.State != State.Japanese) todo = true;
        if (!todo) { Console.WriteLine("すでに日本語化されています。変更はありません。"); return 0; }

        // 1) build every new file next to the old one and check it, before anything is replaced
        List<string> built = new List<string>();
        try
        {
            foreach (Plan pl in plans)
            {
                if (pl.State == State.Japanese) { built.Add(null); continue; }
                string src = pl.State == State.Original ? pl.Path : pl.Backup;
                string tmp = pl.Path + ".jp-new";
                Console.WriteLine(pl.F.Name + " を作成しています…");
                Build(pl.F, src, tmp, streamDir ?? data);
                if (new FileInfo(tmp).Length != pl.F.NewSize || !Same(Sha(tmp), pl.F.NewSha))
                    throw new UserError(pl.F.Name + " を正しく作れませんでした（" + (pl.F.StreamName.Length > 0 ? pl.F.StreamName + " が対応バージョンと違う可能性があります" : "検証に失敗") + "）。何も変更していません。");
                built.Add(tmp);
            }
        }
        catch (Exception)
        {
            foreach (Plan pl in plans) TryDelete(pl.Path + ".jp-new");
            throw;
        }
        // 2) keep the originals, then swap the new files in
        for (int i = 0; i < plans.Count; i++)
        {
            Plan pl = plans[i];
            if (built[i] == null) continue;
            if (pl.Backup == null)
            {
                string b = pl.Path + BackupExt;
                Console.WriteLine("元の " + pl.F.Name + " を " + Path.GetFileName(b) + " として保存しています…");
                File.Copy(pl.Path, b, false);
                if (!Same(Sha(b), pl.F.OrigSha)) throw new UserError("控えを正しく保存できませんでした。ゲームのファイルは変更していません。");
                pl.Backup = b;
            }
        }
        for (int i = 0; i < plans.Count; i++)
        {
            if (built[i] == null) continue;
            File.Copy(built[i], plans[i].Path, true);
            File.Delete(built[i]);
        }
        Console.WriteLine();
        Console.WriteLine("日本語化が完了しました。 (Done.)");
        Console.WriteLine("ゲームを起動し、英語や繁體中文で表示される場合は、設定の表示言語で「日本語」を選んでください。");
        Console.WriteLine("元に戻すときは、このツールをもう一度実行して 2 を選びます。");
        return 0;
    }

    static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { } }

    static long BE64(byte[] d, int p)
    {
        long v = 0;
        for (int i = 0; i < 8; i++) v = (v << 8) | d[p + i];
        return v;
    }

    /// Rebuilds the asset file: every object in its original order, aligned to 8 bytes, with the
    /// objects named in the patch replaced. The object table and the file size are updated.
    static void Build(PFile f, string src, string dst, string streamFolder)
    {
        byte[] o = File.ReadAllBytes(src);
        if (o.Length != f.OrigSize) throw new UserError(Path.GetFileName(src) + " の大きさが想定と違います。");
        long dataOffset = BE64(o, 32);
        int n = f.ObjCount;
        long table = f.TablePos;
        if (table <= 0 || table + (long)n * 24 > dataOffset || dataOffset > o.Length) throw new UserError("ファイルの構造が想定と違います。");
        long[] start = new long[n];
        int[] order = new int[n];
        for (int i = 0; i < n; i++) { start[i] = BitConverter.ToInt64(o, (int)table + i * 24 + 8); order[i] = i; }
        long[] keys = (long[])start.Clone();
        Array.Sort(keys, order);
        long first = dataOffset + start[order[0]];
        byte[] head = new byte[first];
        Buffer.BlockCopy(o, 0, head, 0, (int)first);
        byte[] zeros = new byte[8];
        byte[] buf = new byte[1 << 16];
        FileStream stream = null;
        int used = 0;
        try
        {
            using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                fs.Write(head, 0, head.Length);
                long pos = first;
                foreach (int i in order)
                {
                    int e = (int)table + i * 24;
                    long id = BitConverter.ToInt64(o, e);
                    long off = dataOffset + start[i];
                    int size = (int)BitConverter.ToUInt32(o, e + 16);
                    if (off < 0 || off + size > o.Length) throw new UserError("ファイルの構造が想定と違います。");
                    int pad = (int)((8 - ((pos - dataOffset) % 8)) % 8);
                    fs.Write(zeros, 0, pad);
                    pos += pad;
                    int len;
                    Obj ob;
                    if (f.Objs.TryGetValue(id, out ob))
                    {
                        if (ob.OrigLen != size) throw new UserError("ファイルの中身が想定と違います。");
                        used++;
                        len = 0;
                        foreach (Op op in ob.Ops)
                        {
                            if (op.Kind == 0) fs.Write(Body, op.DataPos, op.Len);
                            else if (op.Kind == 1)
                            {
                                if (op.Off + op.Len > size) throw new UserError("パッチデータが壊れています。");
                                fs.Write(o, (int)(off + op.Off), op.Len);
                            }
                            else
                            {
                                if (stream == null)
                                {
                                    string sp = Path.Combine(streamFolder, f.StreamName);
                                    if (!File.Exists(sp)) throw new UserError(f.StreamName + " がありません。");
                                    stream = new FileStream(sp, FileMode.Open, FileAccess.Read, FileShare.Read);
                                }
                                stream.Position = op.Off;
                                int left = op.Len;
                                while (left > 0)
                                {
                                    int got = stream.Read(buf, 0, Math.Min(left, buf.Length));
                                    if (got <= 0) throw new UserError(f.StreamName + " が想定より短いです。");
                                    fs.Write(buf, 0, got);
                                    left -= got;
                                }
                            }
                            len += op.Len;
                        }
                        if (len != ob.NewLen) throw new UserError("パッチデータが壊れています。");
                    }
                    else
                    {
                        fs.Write(o, (int)off, size);
                        len = size;
                    }
                    Buffer.BlockCopy(BitConverter.GetBytes(pos - dataOffset), 0, head, e + 8, 8);
                    Buffer.BlockCopy(BitConverter.GetBytes((uint)len), 0, head, e + 16, 4);
                    pos += len;
                }
                for (int i = 0; i < 8; i++) head[24 + i] = (byte)(pos >> (56 - 8 * i));
                fs.Position = 0;
                fs.Write(head, 0, head.Length);
            }
        }
        finally { if (stream != null) stream.Dispose(); }
        if (used != f.Objs.Count) throw new UserError("ファイルの中身が想定と違います。");
    }

    static byte[] Body;   // decompressed patch data, set in Main()

    // ---------------------------------------------------------------- restore

    static int Restore(List<Plan> plans)
    {
        bool did = false;
        foreach (Plan pl in plans)
        {
            if (pl.State == State.Original) { Console.WriteLine(pl.F.Name + " : すでに元のファイルです。"); continue; }
            if (pl.Backup == null)
            {
                Console.WriteLine(pl.F.Name + " : 元のファイルの控えがありません。Steam の「インストール済みファイルの整合性を確認」で戻せます。");
                continue;
            }
            if (pl.State == State.Unknown || pl.State == State.Missing)
            {
                Console.WriteLine(pl.F.Name + " : 今のファイルはこのパッチで作ったものではありません（ゲームの更新や別の MOD の可能性）。");
                if (!Confirm("それでも控え（" + Path.GetFileName(pl.Backup) + "）で上書きしますか？")) { Console.WriteLine("  → 変更しませんでした。"); continue; }
            }
            File.Copy(pl.Backup, pl.Path, true);
            if (!Same(Sha(pl.Path), pl.F.OrigSha)) throw new UserError(pl.F.Name + " を正しく戻せませんでした。");
            Console.WriteLine(pl.F.Name + " : 元に戻しました。");
            did = true;
        }
        Console.WriteLine();
        Console.WriteLine(did ? "完了しました。控えのファイル（" + BackupExt + " など）は残してあります。" : "変更はありません。");
        return 0;
    }
}
