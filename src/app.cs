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
    public RulePanel(string title, string detail, string script, int top) {
        resource=script; isDiscord=title=="Discord"; Text=title; SetBounds(22,top,560,91);
        BackColor=Color.FromArgb(40,38,44);
        Controls.Add(new Label { Text=title, Left=18, Top=8, Font=new Font("Segoe UI",13,FontStyle.Bold), AutoSize=true });
        Controls.Add(new Label { Text=detail, Left=18, Top=37, ForeColor=Color.Silver, AutoSize=true });
        toggle.FlatStyle=FlatStyle.Flat; toggle.FlatAppearance.BorderColor=Color.FromArgb(102,88,95);
        toggle.BackColor=Color.FromArgb(56,49,55);
        Controls.Add(status); Controls.Add(toggle);
        toggle.Enabled=false;
        toggle.Click += async delegate { await UpdateRule(next); };
    }
    public async Task UpdateRule(string mode) {
        toggle.Enabled=false; toggle.Text="Подожди…"; status.Text="Проверяю правило…";
        try {
            string result = await Task.Run(() => RunRule(mode));
            bool on = result == "ON";
            if (!on && result != "OFF") throw new Exception(result);
            next = on ? "off" : "on";
            status.ForeColor=on ? Color.FromArgb(156,226,189) : Color.Silver;
            status.Text = on ? "Правило включено" : "Правило выключено";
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
class SteamDns : Form {
    static readonly HttpClient client = new HttpClient { Timeout=TimeSpan.FromSeconds(12) };
    static async Task<string> CheckPage(string name, string url) {
        try {
            using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead)) {
                return name + (response.IsSuccessStatusCode ? " — страница отвечает" : " — ошибка") + " (HTTP " + (int)response.StatusCode + ")";
            }
        } catch (TaskCanceledException) { return name + " — время ожидания истекло"; }
          catch (HttpRequestException) { return name + " — ошибка соединения"; }
    }
    SteamDns() {
        Text="Steam и Discord"; ClientSize=new Size(604,556);
        Font=new Font("Segoe UI",10); StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(24,22,27); ForeColor=Color.WhiteSmoke;
        Controls.Add(new Panel { Left=0,Top=0,Width=604,Height=4,BackColor=Color.FromArgb(239,76,91) });
        Controls.Add(new Label { Text="Настройки подключения", Left=20,Top=17,AutoSize=true,Font=new Font("Segoe UI",19,FontStyle.Bold) });
        FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        var store=new RulePanel("Магазин Steam", "store.steampowered.com  →  8.8.8.8", "rule.ps1", 66);
        var community=new RulePanel("Сообщество и торговая площадка", "steamcommunity.com  →  118.68.80.196", "community.ps1", 167);
        var discord=new RulePanel("Discord","Сайт, шлюз и медиа  →  8.8.8.8","rule.ps1",268);
        Controls.Add(discord);
        Controls.Add(store); Controls.Add(community);
        var check=new Button { Text="Проверить", Left=22, Top=375, Width=160, Height=40, Enabled=false, FlatStyle=FlatStyle.Flat, BackColor=Color.FromArgb(167,42,59), ForeColor=Color.White };
        check.FlatAppearance.BorderSize=0;
        var results=new Label { Left=22, Top=427, Width=560, Height=125,ForeColor=Color.Gainsboro };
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
    [STAThread] static void Main() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; Application.EnableVisualStyles(); Application.Run(new SteamDns()); }
}
