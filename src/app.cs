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

class RulePanel : Panel, IBackdrop {
    Label status = new Label { Left=18, Top=61, AutoSize=true };
    SurfaceButton toggle = new SurfaceButton { Left=432, Top=25, Width=146, Height=40 };
    string next = "read";
    public bool Busy { get { return !toggle.Enabled; } }
    readonly string resource;
    readonly bool isDiscord;
    public RulePanel(string title, string detail, string script, int top) {
        resource=script; isDiscord=title=="Discord"; Text=title; SetBounds(22,top,600,91);
        DoubleBuffered=true;status.BackColor=Color.Transparent;
        Controls.Add(new Label { Text=title, Left=18, Top=8, BackColor=Color.Transparent,Font=new Font("Segoe UI",13,FontStyle.Bold), AutoSize=true });
        Controls.Add(new Label { Text=detail, Left=18, Top=37, BackColor=Color.Transparent,ForeColor=Color.FromArgb(225,245,244), AutoSize=true });
        Controls.Add(status); Controls.Add(toggle);
        toggle.Enabled=false;
        toggle.Click+=async delegate {await UpdateRule(next);};
    }
    protected override void OnPaintBackground(PaintEventArgs e) { DrawBackdrop(e.Graphics); }
    public void DrawBackdrop(Graphics g) {
        var parent=Parent as IBackdrop;
        if(parent!=null) {
            var saved=g.Save();
            try {g.TranslateTransform(-Left,-Top);parent.DrawBackdrop(g);} finally {g.Restore(saved);}
        } else {g.Clear(Color.Teal);}
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Art.Box(g,ClientRectangle,17,Color.FromArgb(120,16,69,86));
    }
    public async Task UpdateRule(string mode) {
        toggle.Enabled=false; toggle.Text="Подожди…"; status.Text="Проверяю правило…";
        try {
            string result=await Task.Run(()=>RunRule(resource,mode,isDiscord));
            bool on = result == "ON";
            if (!on && result != "OFF") throw new Exception(result);
            next = on ? "off" : "on";
            status.ForeColor=on ? Color.FromArgb(173,255,206) : Color.FromArgb(218,230,233);
            status.Text = on ? "Правило включено" : "Правило выключено";
            toggle.Text = on ? "Выключить" : "Включить";
        } catch(Exception ex) {
            next="read"; status.Text="Не удалось проверить правило.";
            toggle.Text="Проверить снова"; MessageBox.Show(ex.Message, Text);
        } finally { toggle.Enabled=true; }
    }
    internal static string RunRule(string resource,string mode,bool isDiscord=false) {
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
class ServicesWindow : Form, IBackdrop {
    public void DrawBackdrop(Graphics g) { Art.Gradient(g,ClientRectangle); }
    protected override void OnPaintBackground(PaintEventArgs e) {DrawBackdrop(e.Graphics);}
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
        Text="DNS и доступ к сервисам"; ClientSize=new Size(644,438); AutoScroll=true;
        Font=new Font("Segoe UI",10); StartPosition=FormStartPosition.CenterParent;
        DoubleBuffered=true; BackColor=Color.FromArgb(36,101,121); ForeColor=Color.White;
        Controls.Add(new Label { Text=Text, Left=22,Top=15,BackColor=Color.Transparent,AutoSize=true,Font=new Font("Segoe UI",20,FontStyle.Bold) });
        FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        var store=new RulePanel("Магазин Steam", "store.steampowered.com  →  8.8.8.8", "rule.ps1", 66);
        var community=new RulePanel("Сообщество и торговая площадка", "steamcommunity.com  →  118.68.80.196", "community.ps1", 167);
        var discord=new RulePanel("Discord","Сайт, шлюз и медиа  →  8.8.8.8","rule.ps1",268);
        Controls.Add(discord);
        Controls.Add(store); Controls.Add(community);
        var check=new SurfaceButton { Text="Проверить доступ", Left=22, Top=377, Width=180, Height=40, Enabled=false };
        var results=new Label { Left=32, Top=428, Width=580, Height=90,BackColor=Color.Transparent,ForeColor=Color.White,Visible=false };
        Controls.Add(check); Controls.Add(results);
        Shown+=async delegate { await Task.WhenAll(store.UpdateRule("read"),community.UpdateRule("read"),discord.UpdateRule("read")); check.Enabled=true; };
        check.Click+=async delegate {
            ClientSize=new Size(644,526);results.Visible=true;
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
