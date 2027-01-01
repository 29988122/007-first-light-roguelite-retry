// SPDX-License-Identifier: GPL-3.0-or-later
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

static class L {
    public static bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    public static string T(string en, string zh) { return Chinese ? zh : en; }
}

// Discover the running user's Steam library. Never pick an arbitrary userdata folder.
static class Game {
    public const string App="3768760", ExeName="007FirstLight.exe";
    public const string Build="11825F3EF0821C8D527968CAF129C7527C3E6F18C13AABD487DF387678860E9E";
    public const string Loader="4232C2BE0D0F3FF610836BD41201AF988D67E828B584ED23AA37EF5C21F4A9BD";
    public const string Api="E082BF5C9F881C822B1540A76B74F9D15E18019A73EBD206A559595BADCB7F65";
    public static string Root, Retail, Remote, History;
    public static uint Account;
    public static string Exe { get { return Path.Combine(Retail,ExeName); } }
    public static string Log { get { return Path.Combine(Root,"arena.tsv"); } }
    public static string Header { get { return "Roguelite Retry / 1 / "+App+" / "+Account.ToString(CultureInfo.InvariantCulture)+" / 1.4.1.0"; } }
    public static string SteamPath() {
        var path=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","") as string;
        if (String.IsNullOrEmpty(path)||!Path.IsPathRooted(path)) throw new IOException(L.T("Open Steam first.","請先啟動 Steam。"));
        return Path.GetFullPath(path);
    }
    public static uint ActiveUser() {
        object v=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0);
        return v is int ? unchecked((uint)(int)v) : 0;
    }
    public static void RequireUser() {
        if (Account==0||ActiveUser()!=Account || !String.Equals(Remote,SavePath(SteamPath(),Account),StringComparison.OrdinalIgnoreCase))
            throw new IOException(L.T("Steam account changed. Restart the manager.","Steam 帳號已變更，請重開管理器。"));
    }
    public static string SavePath(string steam,uint id) {
        if (id==0) throw new IOException(L.T("Sign in to Steam and reopen the manager.","請登入 Steam 後重開管理器。"));
        return Path.Combine(steam,"userdata",id.ToString(CultureInfo.InvariantCulture),App,"remote");
    }
    public static IEnumerable<string> Libraries(string steam) {
        yield return steam;
        string config=Path.Combine(steam,"steamapps","libraryfolders.vdf");
        if (!File.Exists(config)) yield break;
        foreach(string line in File.ReadLines(config)) {
            var match=Regex.Match(line,"^\\s*\"path\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase);
            if (!match.Success) continue;
            string path=match.Groups[1].Value.Replace(@"\\",@"\");
            if (Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")) yield return Path.GetFullPath(path);
        }
    }
    public static string FindRetail(string steam) {
        foreach (string path in Libraries(steam).Distinct(StringComparer.OrdinalIgnoreCase)) {
            string acf=Path.Combine(path,"steamapps","appmanifest_"+App+".acf");
            if (!File.Exists(acf)) continue;
            var m=Regex.Match(File.ReadAllText(acf),"\"installdir\"\\s+\"([^\"/:\\\\]+)\"",RegexOptions.IgnoreCase);
            if (!m.Success || m.Groups[1].Value.Trim('.',' ').Length==0) continue;
            string dir=Path.Combine(path,"steamapps","common",m.Groups[1].Value,"Retail");
            if (File.Exists(Path.Combine(dir,ExeName))) return dir;
        }
        throw new IOException(L.T("Steam installation not found. Check the game library.","找不到 Steam 遊戲安裝，請確認收藏庫。"));
    }
    public static void Discover() {
        string steam=SteamPath();
        Retail=FindRetail(steam);
        Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LobbyRetry");
        Account=ActiveUser();
        Remote=SavePath(steam,Account);
        History=Path.Combine(Root,App,Account.ToString(CultureInfo.InvariantCulture),"History");
    }
    public static string HashFile(string file) {
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    public static bool Matches(string file,string hash) {
        return File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0 && HashFile(file)==hash;
    }
    public static bool Compatible() {
        return File.Exists(Exe) && (File.GetAttributes(Exe)&FileAttributes.ReparsePoint)==0;
    }
    public static bool ReferenceBuild() {
        return File.Exists(Exe)&&FileVersionInfo.GetVersionInfo(Exe).FileVersion=="1.4.1.0" && Matches(Exe,Build);
    }
    public static int Pid() {
        var p=Process.GetProcessesByName("007FirstLight");
        try {
            if (p.Length==0) return 0;
            if (p.Length!=1) return -1;
            return String.Equals(p[0].MainModule.FileName,Exe,StringComparison.OrdinalIgnoreCase) ? p[0].Id : -1;
        } finally { foreach(var process in p) process.Dispose(); }
    }
    public static DateTime Start(int pid) {
        if(pid<=0) return DateTime.MaxValue;
        using(var p=Process.GetProcessById(pid)) return p.StartTime.AddMilliseconds(-1);
    }
}

static class Install {
    public static readonly string[] Names={"ZKntSdk.dll","dinput8.dll"};
    public static readonly string[] Hashes={BuildInfo.Guest,Game.Loader};
    public static bool Valid(string dir) {
        return Game.Matches(Path.Combine(dir,Names[0]),Hashes[0]) &&
               Game.Matches(Path.Combine(dir,Names[1]),Hashes[1]);
    }
    public static bool Any(string dir) { return Names.Any(n=>File.Exists(Path.Combine(dir,n))); }
    public static void Apply(bool disable) {
        if(Game.Pid()!=0)throw new IOException(L.T("Close the game first.","請先關閉遊戲。"));
        string src=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Payload");
        if(!disable && (!Game.Compatible() || !Valid(src)))throw new IOException(L.T("Game or package mismatch.","遊戲版本或模組封包不符。"));
        ChangeFiles(src,Game.Retail,disable);
    }
    // Install the guest first and the loader last. Disable in reverse order.
    // Never overwrite another mod. A failed second operation rolls the first one back.
    public static void ChangeFiles(string source,string target,bool disable) {
        if ((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Retail is a link.");
        if (disable ? !Valid(target) : Any(target)||!Valid(source))
            throw new IOException(L.T("Conflicting or incomplete files. Nothing was replaced.","檔案衝突或不完整，未覆蓋任何檔案。"));
        string suffix=".RogueliteRetry-"+Guid.NewGuid().ToString("N").Substring(0,10)+".off";
        var changed=new Stack<int>();
        try{
            foreach(int i in disable ? new[]{1,0} : new[]{0,1}) {
                string dest=Path.Combine(target,Names[i]);
                if (disable) {
                    if (!Game.Matches(dest,Hashes[i]))throw new IOException("Unexpected file");
                    File.Move(dest,dest+suffix);
                } else File.Copy(Path.Combine(source,Names[i]),dest,false);
                changed.Push(i);
                if (!Game.Matches(disable?dest+suffix:dest,Hashes[i]))throw new IOException("Copy verification failed");
            }
        } catch {
            while(changed.Count>0) {
                int i=changed.Pop();string dest=Path.Combine(target,Names[i]);
                if (disable && Game.Matches(dest+suffix,Hashes[i]) && !File.Exists(dest)) File.Move(dest+suffix,dest);
                if (!disable && Game.Matches(dest,Hashes[i])) File.Move(dest,dest+suffix);
            }
            throw;
        }
    }
}
