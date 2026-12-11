using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class FlowPackage {
    internal const string Version = "2.0.0";
    const string Folder = "zapret-discord-youtube-" + Version;
    const string Url = "https://github.com/Flowseal/zapret-discord-youtube/releases/download/" + Version + "/" + Folder + ".zip";
    const string Digest = "D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70";
    static readonly string parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Steam-Discord Connect");
    static readonly string root = Path.Combine(parent,Folder);
    static readonly string engine = Path.Combine(root,"bin","winws2.exe");
    const string Key = @"HKEY_CURRENT_USER\Software\SteamDiscordConnect";
    internal static bool Installed { get { return File.Exists(engine); } }
    internal static string Selected { get { return Registry.GetValue(Key,"Profile","") as string ?? ""; } }
    static bool ProfileName(string name) {
        return Regex.IsMatch(name,@"^general(?: \([A-Za-z0-9 -]+\))?\.bat\z",RegexOptions.IgnoreCase);
    }
    internal static string[] Profiles(string directory) {
        return Directory.GetFiles(directory,"general*.bat").Select(Path.GetFileName).Where(ProfileName)
            .OrderBy(n => n.Equals("general.bat") ? "" : Regex.Replace(n,@"\d+",m=>m.Value.PadLeft(4,'0'))).ToArray();
    }
    internal static void Unpack(string archive,string stage) {
        using(var hash=SHA256.Create()) using(var stream=File.OpenRead(archive))
            if(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","")!=Digest)
                throw new InvalidDataException("Контрольная сумма архива не совпала.");
        ZipFile.ExtractToDirectory(archive,stage);
        var dir=Path.Combine(stage,Folder);
        if(!File.Exists(Path.Combine(dir,"bin","winws2.exe")) || Profiles(dir).Length==0)
            throw new InvalidDataException("В архиве отсутствуют профили или движок.");
    }
    internal static void Install() {
        if(Installed) return;
        Directory.CreateDirectory(parent);
        string stage=Path.Combine(parent,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try {
            var zip=Path.Combine(stage,"release.zip");
            using(var web=new WebClient()) { web.Headers["User-Agent"]="SteamDiscordConnect"; web.DownloadFile(Url,zip); }
            Unpack(zip,stage);
            Directory.Move(Path.Combine(stage,Folder),root);
        } finally { Directory.Delete(stage,true); }
    }
    internal static bool Choose(IWin32Window owner) {
        var names=Profiles(root);
        using(var f=new Form {Text="Профиль Flowseal",ClientSize=new System.Drawing.Size(365,105),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}) {
            var list=new ComboBox {Left=16,Top=14,Width=332,DropDownStyle=ComboBoxStyle.DropDownList};
            list.Items.AddRange(names.Select(n=>Path.GetFileNameWithoutExtension(n)).ToArray());
            if(names.Length==0) throw new InvalidDataException("Нет доступных профилей.");
            list.SelectedIndex=Math.Max(0,Array.IndexOf(names,Selected));
            var save=new Button {Text="Выбрать",Left=246,Top=59,Width=101,DialogResult=DialogResult.OK};
            f.Controls.Add(list); f.Controls.Add(save); f.AcceptButton=save;
            if(f.ShowDialog(owner)!=DialogResult.OK) return false;
            Registry.SetValue(Key,"Profile",names[list.SelectedIndex]); return true;
        }
    }
    static Process FindEngine() {
        foreach(var p in Process.GetProcessesByName("winws2")) {
            try { if(string.Equals(p.MainModule.FileName,engine,StringComparison.OrdinalIgnoreCase)) return p; }
            catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
            p.Dispose();
        }
        return null;
    }
    internal static string Control(string mode) {
        using(var proc=FindEngine()) {
            if(proc!=null) {
                if(mode!="off") return "ON";
                proc.Kill(); if(!proc.WaitForExit(5000)) throw new IOException("Не удалось остановить профиль.");
                return "OFF";
            }
        }
        if(mode!="on") return "OFF";
        var name=Selected;
        if(!ProfileName(name) || !File.Exists(Path.Combine(root,name))) throw new IOException("Сначала выбери профиль.");
        var cmd=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        using(Process.Start(new ProcessStartInfo(cmd,"/d /c \"\""+Path.Combine(root,name)+"\"\"") {WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true})) {}
        for(int i=0;i<24;i++) {
            Thread.Sleep(250);
            using(var p=FindEngine()) { if(p!=null) return "ON"; }
        }
        throw new IOException("Профиль не запустился. Проверь, не запущена ли другая копия zapret.");
    }
}
