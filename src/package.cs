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
using System.Net.Http;
using System.Threading.Tasks;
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
    internal static string Selected {
        get {
            var stored=Registry.GetValue(Key,"Profile","") as string;
            return ProfileName(stored) ? stored : "";
        }
    }
    static bool ProfileName(string name) {
        return !string.IsNullOrEmpty(name) && Regex.IsMatch(name,@"^general(?: \(ALT(?:[2-9]|1[0-4])?\))?\.bat\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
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
    internal static void Restore(string previous,bool running) {
        Control("off"); Registry.SetValue(Key,"Profile",previous);
        if(running) Control("on");
    }
    static async Task<bool> Answers(HttpClient http,string url,CancellationToken cancel) {
        try {
            using(var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,cancel))
                return response.IsSuccessStatusCode;
        } catch(HttpRequestException) { return false; }
          catch(TaskCanceledException) { cancel.ThrowIfCancellationRequested(); return false; }
    }
    internal static async Task SelectAuto(Action<string> progress,CancellationToken cancel) {
        var targets=Scope.Targets(Scope.Selected);
        if(targets.Length==0) throw new IOException("Выбери хотя бы один сервис.");
        string previous=Selected, winner=null;
        bool running=Control("read")=="ON";
        int best=0; long shortest=long.MaxValue;
        var names=Profiles(root);
        try {
            for(int i=0;i<names.Length;i++) {
                cancel.ThrowIfCancellationRequested();
                var name=names[i];
                progress((i+1)+"/"+names.Length+" · "+Path.GetFileNameWithoutExtension(name));
                await Task.Run(()=>Control("off"));
                Registry.SetValue(Key,"Profile",name);
                try { await Task.Run(()=>Control("on")); } catch(IOException) {continue;}
                using(var http=new HttpClient {Timeout=TimeSpan.FromSeconds(5)}) {
                    var clock=Stopwatch.StartNew();
                    var replies=await Task.WhenAll(targets.Select(url=>Answers(http,url,cancel)));
                    int score=replies.Count(x=>x);
                    if(Control("read")=="ON" && score>0 && (score>best || (score==best && clock.ElapsedMilliseconds<shortest))) {
                        winner=name; best=score; shortest=clock.ElapsedMilliseconds;
                    }
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(winner==null) throw new IOException("Ни один профиль не прошёл проверку выбранных сервисов.");
            await Task.Run(()=>Control("off")); Registry.SetValue(Key,"Profile",winner);
            await Task.Run(()=>Control("on"));
        } catch {
            Control("off"); Registry.SetValue(Key,"Profile",previous);
            if(running) Control("on");
            throw;
        }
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
        if(name.Length==0) {name="general.bat"; Registry.SetValue(Key,"Profile",name);}
        if(!ProfileName(name) || !File.Exists(Path.Combine(root,name))) throw new IOException("Сначала выбери профиль.");
        var start=new ProcessStartInfo(engine,Scope.Arguments(root,name,Scope.Selected)) {
            WorkingDirectory=Path.GetDirectoryName(engine),UseShellExecute=false,CreateNoWindow=true
        };
        using(var p=Process.Start(start)) {
            if(!p.WaitForExit(700)) return "ON";
            throw new IOException("Движок Flowseal завершился при запуске. Код "+p.ExitCode);
        }
    }
}
