using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

class RulePanel : Panel {
    Label status = new Label { Left=18, Top=61, AutoSize=true };
    Button toggle = new Button { Left=393, Top=25, Width=146, Height=38 };
    string next = "read";
    public bool Busy { get { return !toggle.Enabled; } }
    readonly string resource;
    readonly bool isDiscord;
    readonly Button profiles = new Button { Text="Выбрать ALT…",Left=18,Top=96,Width=151,Height=34,Enabled=false,FlatStyle=FlatStyle.Flat };
    readonly Button auto = new Button { Text="Авто",Left=180,Top=96,Width=132,Height=34,Enabled=false,FlatStyle=FlatStyle.Flat };
    System.Threading.CancellationTokenSource scan;
    bool managed;
    public RulePanel(string title, string detail, string script, int top) {
        resource=script; isDiscord=title=="Discord"; Text=title; SetBounds(22,top,560,91);
        BackColor=Color.FromArgb(40,38,44);
        Controls.Add(new Label { Text=title, Left=18, Top=8, Font=new Font("Segoe UI",13,FontStyle.Bold), AutoSize=true });
        Controls.Add(new Label { Text=detail, Left=18, Top=37, ForeColor=Color.Silver, AutoSize=true });
        toggle.FlatStyle=FlatStyle.Flat; toggle.FlatAppearance.BorderColor=Color.FromArgb(102,88,95);
        toggle.BackColor=Color.FromArgb(56,49,55);
        Controls.Add(status); Controls.Add(toggle);
        if (script=="flowseal.ps1") {
            Height=145; toggle.Top=18; Controls.Add(profiles); Controls.Add(auto);
            auto.Click+=async delegate {
                if(scan!=null) { scan.Cancel(); return; }
                scan=new System.Threading.CancellationTokenSource();
                auto.Text="Отменить"; profiles.Enabled=false; toggle.Enabled=false;
                try { await FlowPackage.SelectAuto(s=>status.Text=s,scan.Token); }
                catch(OperationCanceledException) {}
                catch(Exception ex) { MessageBox.Show(ex.Message,Text); }
                finally { scan.Dispose(); scan=null; auto.Text="Авто"; }
                await UpdateRule("read");
            };
            profiles.Click+=async delegate {
                try { FlowPackage.Choose(this); } catch(Exception ex) { MessageBox.Show(ex.Message,Text); }
                await UpdateRule("read");
            };
        }
        toggle.Enabled=false;
        toggle.Click += async delegate {
            if (next=="setup") {
                if(MessageBox.Show(this,"Скачать Flowseal "+FlowPackage.Version+" (около 1,8 МБ) из github.com/Flowseal/zapret-discord-youtube и установить в Program Files? После установки ты сможешь выбрать профиль. При включении профиль запустит сетевой фильтр WinDivert.","Установка Flowseal",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                toggle.Enabled=false; status.Text="Скачиваю и проверяю архив…";
                try { await Task.Run(()=>FlowPackage.Install()); FlowPackage.Choose(this); }
                catch(Exception ex) { MessageBox.Show(ex.Message,Text); }
                await UpdateRule("read");
                return;
            }
            if(managed && next=="on" && FlowPackage.Selected.Length==0) {
                try { if(!FlowPackage.Choose(this)) return; } catch(Exception ex) { MessageBox.Show(ex.Message,Text); return; }
            }
            await UpdateRule(next);
        };
    }
    public async Task UpdateRule(string mode) {
        toggle.Enabled=false; profiles.Enabled=false; toggle.Text="Подожди…"; status.Text="Проверяю правило…";
        try {
            string result = await Task.Run(() => RunRule(resource=="flowseal.ps1" ? "read" : mode));
            managed=resource=="flowseal.ps1" && result=="MISSING" && FlowPackage.Installed;
            auto.Enabled=false;
            if(managed) result=await Task.Run(()=>FlowPackage.Control(mode));
            else if(resource=="flowseal.ps1" && mode!="read" && result!="MISSING") result=await Task.Run(()=>RunRule(mode));
            if (result=="MISSING") {
                next="setup"; status.Text="Flowseal не настроен"; toggle.Text="Установить…"; return;
            }
            if (result=="PENDING") {
                next="read"; status.Text="Служба меняет состояние"; toggle.Text="Обновить"; return;
            }
            bool on = result == "ON";
            if (!on && result != "OFF") throw new Exception(result);
            next = on ? "off" : "on";
            status.ForeColor=on ? Color.FromArgb(156,226,189) : Color.Silver;
            status.Text = on ? "Правило включено" : "Правило выключено";
            if (resource=="flowseal.ps1") status.Text=on ? "Служба запущена" : "Служба остановлена";
            if(managed) {
                var profile=Path.GetFileNameWithoutExtension(FlowPackage.Selected);
                status.Text=(on ? "Включён" : "Выключен")+" · "+(profile.Length>0 ? profile : "Профиль не выбран");
                profiles.Enabled=!on;
                auto.Enabled=true;
            }
            toggle.Text = on ? "Выключить" : "Включить";
        } catch(Exception ex) {
            next="read"; status.Text="Не удалось проверить правило.";
            toggle.Text="Проверить снова"; MessageBox.Show(ex.Message, Text);
        } finally { toggle.Enabled=true; }
    }
    string RunRule(string mode) {
        string script;
        using(var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)))
            script = (isDiscord ? "$service='Discord'\n" : "") + "$mode='" + mode + "'\n" + reader.ReadToEnd();
        var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(ps, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script))) {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, StandardOutputEncoding=Encoding.UTF8
        };
        using(var p=Process.Start(start)) {
            string output=p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit();
            if(p.ExitCode!=0) throw new Exception(output.Length>0 ? output : "Ошибка Windows PowerShell.");
            return output;
        }
    }
}
class ServicesWindow : Form {
    static readonly HttpClient client = new HttpClient { Timeout=TimeSpan.FromSeconds(12) };
    static async Task<string> CheckPage(string name, string url) {
        try {
            using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead)) {
                return name + (response.IsSuccessStatusCode ? " — страница отвечает" : " — ошибка") + " (HTTP " + (int)response.StatusCode + ")";
            }
        } catch (TaskCanceledException) { return name + " — время ожидания истекло"; }
          catch (HttpRequestException) { return name + " — ошибка соединения"; }
    }
    internal ServicesWindow() {
        Text="DNS и доступ к сервисам"; ClientSize=new Size(604,550); AutoScroll=true;
        Font=new Font("Segoe UI",10); StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(24,22,27); ForeColor=Color.WhiteSmoke;
        Controls.Add(new Panel { Left=0,Top=0,Width=604,Height=4,BackColor=Color.FromArgb(239,76,91) });
        Controls.Add(new Label { Text=Text, Left=20,Top=17,AutoSize=true,Font=new Font("Segoe UI",19,FontStyle.Bold) });
        FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        var store=new RulePanel("Магазин Steam", "store.steampowered.com  →  8.8.8.8", "rule.ps1", 66);
        var community=new RulePanel("Сообщество и торговая площадка", "steamcommunity.com  →  118.68.80.196", "community.ps1", 167);
        var discord=new RulePanel("Discord","Сайт, шлюз и медиа  →  8.8.8.8","rule.ps1",268);
        Controls.Add(discord);
        Controls.Add(store); Controls.Add(community);
        var check=new Button { Text="Проверить", Left=22, Top=377, Width=160, Height=40, Enabled=false, FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(167,42,59), ForeColor=Color.White };
        check.FlatAppearance.BorderSize=0;
        var results=new Label { Left=22, Top=429, Width=560, Height=112,ForeColor=Color.Gainsboro };
        Controls.Add(check); Controls.Add(results);
        Shown+=async delegate { await Task.WhenAll(store.UpdateRule("read"),community.UpdateRule("read"),discord.UpdateRule("read")); check.Enabled=true; };
        check.Click+=async delegate {
            if (store.Busy || community.Busy || discord.Busy) { results.Text="Дождись завершения переключения."; return; }
            check.Enabled=false; store.Enabled=false; community.Enabled=false; discord.Enabled=false;
            results.Text="Проверяю соединение…";
            try {
                var pages=Task.WhenAll(CheckPage("Магазин","https://store.steampowered.com/"),
                    CheckPage("Сообщество","https://steamcommunity.com/discussions/"),
                    CheckPage("Площадка","https://steamcommunity.com/market/"),
                    CheckPage("Discord API","https://discord.com/api/v10/gateway"));
                await Task.WhenAll(store.UpdateRule("read"),community.UpdateRule("read"),discord.UpdateRule("read"),pages);
                results.Text=string.Join(Environment.NewLine,await pages);
            } finally { store.Enabled=true; community.Enabled=true; discord.Enabled=true; check.Enabled=true; }
        };
    }
}
class SteamDns : Form {
    SteamDns() {
        Text="Управление подключением"; ClientSize=new Size(604,292);
        Font=new Font("Segoe UI",10); StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        BackColor=Color.FromArgb(24,22,27); ForeColor=Color.WhiteSmoke;
        Controls.Add(new Panel {Width=604,Height=4,BackColor=Color.FromArgb(239,76,91)});
        Controls.Add(new Label {Text="Подключение",Left=20,Top=16,AutoSize=true,Font=new Font("Segoe UI",19,FontStyle.Bold)});
        var flow=new RulePanel("Профиль Flowseal","Автопроверка Discord и YouTube","flowseal.ps1",64);
        var services=new Button {Text="Discord и Steam · DNS и доступ к сервисам",Left=22,Top=230,Width=560,Height=40,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(86,42,55)};
        Controls.Add(flow); Controls.Add(services);
        services.Click+=delegate { using(var f=new ServicesWindow()) f.ShowDialog(this); };
        Shown+=async delegate { await flow.UpdateRule("read"); };
        FormClosing+=delegate(object sender,FormClosingEventArgs e){ if(flow.Busy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true; };
    }
    [STAThread] static void Main() {
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\SteamDiscordConnectUI",out first)) {
            if(!first) { MessageBox.Show("Приложение уже открыто."); return; }
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Application.EnableVisualStyles(); Application.Run(new SteamDns());
        }
    }
}
