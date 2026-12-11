using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal interface IBackdrop { void DrawBackdrop(Graphics g); }
internal static class Art {
    internal static void Gradient(Graphics g,Rectangle bounds) {
        using(var brush=new LinearGradientBrush(bounds,Color.FromArgb(91,166,169),Color.FromArgb(25,74,106),65f))
            g.FillRectangle(brush,bounds);
    }
    internal static GraphicsPath Round(RectangleF r,float radius) {
        float d=radius*2;
        var p=new GraphicsPath();
        p.AddArc(r.Left,r.Top,d,d,180,90); p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure(); return p;
    }
    internal static void Box(Graphics g,RectangleF r,float radius,Color color) {
        using(var p=Round(r,radius)) using(var brush=new SolidBrush(color)) g.FillPath(brush,p);
    }
    internal static void Words(Graphics g,string text,Font font,Color color,Rectangle r,bool center=false) {
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g,text,font,r,color,flags|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
}
internal class SurfaceButton : Button {
    internal bool Round,Switch,Checked;
    internal string Hint="";
    internal string ServerStatus="";
    internal bool? Reachable;
    readonly Font bold=new Font("Segoe UI",12,FontStyle.Bold),small=new Font("Segoe UI",9);
    internal SurfaceButton() {
        FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Cursor=Cursors.Hand;
    }
    protected override void Dispose(bool disposing) { if(disposing) {bold.Dispose();small.Dispose();} base.Dispose(disposing); }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        var dashboard=Parent as IBackdrop;
        if(dashboard!=null) {
            var saved=g.Save();
            try {
                g.TranslateTransform(-Left,-Top);
                dashboard.DrawBackdrop(g);
            } finally { g.Restore(saved); }
        } else { g.Clear(SystemColors.Control); }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        bool hover=Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color ink=Enabled ? Color.White : Color.FromArgb(179,211,213);
        if(Round) {
            var r=new Rectangle(8,8,Width-17,Height-17);
            using(var fill=new LinearGradientBrush(r,Color.FromArgb(126,204,202),Color.FromArgb(31,102,128),72f))
            using(var pen=new Pen(Color.FromArgb(231,255,250),3)) {
                g.FillEllipse(fill,r); g.DrawEllipse(pen,r);
                using(var glow=new Pen(Color.FromArgb(hover?140:66,210,255,244),2)) g.DrawEllipse(glow,2,2,Width-5,Height-5);
                using(var amber=new Pen(Color.FromArgb(255,202,125),5)) g.DrawArc(amber,r,58,65);
                using(var power=new Pen(ink,3)) {
                    power.StartCap=power.EndCap=LineCap.Round;
                    g.DrawArc(power,Width/2-12,42,24,24,308,284); g.DrawLine(power,Width/2,38,Width/2,53);
                }
            }
            Art.Words(g,Text,bold,ink,new Rectangle(0,73,Width,32),true);
            Art.Words(g,Hint,small,ink,new Rectangle(0,108,Width,21),true);
        } else {
            Art.Box(g,new RectangleF(1,1,Width-2,Height-2),12,Color.FromArgb(hover?110:80,9,67,85));
            bool hasResult=Switch && ServerStatus.Length>0;
            Art.Words(g,Text,Switch?bold:Font,ink,new Rectangle(Switch?18:0,0,Width-(Switch?75:0),hasResult?27:Height),!Switch);
            if(hasResult) {
                var color=Reachable==true?Color.FromArgb(173,255,206):Reachable==false?Color.FromArgb(255,211,169):ink;
                Art.Words(g,ServerStatus,small,color,new Rectangle(18,25,Width-85,20));
            }
            if(Switch) {
                Art.Box(g,new RectangleF(Width-64,Height/2-12,46,24),12,Checked?Color.FromArgb(146,224,208):Color.FromArgb(64,103,119));
                using(var b=new SolidBrush(Checked?Color.FromArgb(19,83,90):Color.WhiteSmoke))
                    g.FillEllipse(b,Width-(Checked?39:61),Height/2-9,18,18);
            }
        }
        if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6),ink,Color.Transparent);
    }
}
internal class SteamDns : Form, IBackdrop {
    readonly SurfaceButton power=new SurfaceButton {Round=true},manual=new SurfaceButton(),settings=new SurfaceButton();
    readonly SurfaceButton[] switches=new SurfaceButton[3];
    readonly Services[] values={Services.Steam,Services.Youtube,Services.Discord};
    readonly Label state=new Label(), activeProfile=new Label();
    bool busy,external,running,ready;
    CancellationTokenSource scan;
    CancellationTokenSource verification;
    static Color white=Color.FromArgb(241,255,253);
    SteamDns() {
        Text="Flowseal · Подключение"; Font=new Font("Segoe UI",10); ClientSize=new Size(670,444);
        BackColor=Color.FromArgb(36,101,121); ForeColor=white;
        StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false; DoubleBuffered=true; AutoScaleMode=AutoScaleMode.None;
        Caption("Подключение",32,21,390,39,21,true);
        Caption("Flowseal",500,29,136,25,11,false).TextAlign=ContentAlignment.MiddleRight;
        Caption("Сервисы профиля",350,109,240,30,14,true);
        Add(power,"Включить",90,94,160,160);
        Add(manual,"Выбрать ALT вручную",57,310,226,40);
        for(int i=0;i<switches.Length;i++) {
            var value=values[i]; var b=new SurfaceButton {Switch=true}; switches[i]=b;
            Add(b,new[]{"Steam","YouTube","Discord"}[i],350,153+60*i,258,49);
            b.Click+=async delegate { await Execute(()=>ChangeServices(value)); };
        }
        SetupLabel(state,30,259,281,24);
        SetupLabel(activeProfile,30,283,281,21);
        Add(settings,"DNS и проверка доступности  ›",350,343,258,38);
        settings.Click+=delegate {using(var f=new ServicesWindow()) f.ShowDialog(this);};
        power.Click+=async delegate {
            if(scan!=null) {scan.Cancel();return;}
            await Execute(()=>Activate(false));
        };
        manual.Click+=async delegate {await Execute(()=>Activate(true));};
        Shown+=async delegate {await Execute(async delegate {
            var s=await Task.Run(()=>RulePanel.RunRule("flowseal.ps1","read"));
            external=s!="MISSING"; running=external ? s=="ON" : FlowPackage.Control("read")=="ON"; ready=true;
        });};
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {if(busy && e.CloseReason==CloseReason.UserClosing) {if(scan!=null) scan.Cancel(); e.Cancel=true;} else ClearChecks();};
        PaintState();
    }
    void SetupLabel(Label l,int x,int y,int w,int h) {
        l.SetBounds(x,y,w,h); l.BackColor=Color.Transparent; l.TextAlign=ContentAlignment.MiddleCenter;
        l.AutoEllipsis=true; Controls.Add(l);
    }
    Label Caption(string text,int x,int y,int w,int h,float size,bool bold) {
        var l=new Label {Text=text,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        l.SetBounds(x,y,w,h);Controls.Add(l);return l;
    }
    void Add(SurfaceButton b,string text,int x,int y,int w,int h) {
        b.Text=text;b.SetBounds(x,y,w,h);Controls.Add(b);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        DrawBackdrop(e.Graphics);
    }
    public void DrawBackdrop(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Art.Gradient(g,ClientRectangle);
        Art.Box(g,new RectangleF(20,80,300,315),25,Color.FromArgb(47,190,242,230));
        Art.Box(g,new RectangleF(332,80,308,315),25,Color.FromArgb(70,22,81,98));
        using(var p=new Pen(Color.FromArgb(35,218,255,243),1)) {
            for(int i=0;i<4;i++) g.DrawEllipse(p,84-i*6,89-i*3,172+i*12,172+i*9);
            for(int i=0;i<167;i++) {
                double h=3+Math.Abs(Math.Sin(i*.087)*Math.Cos(i*.31))*13;
                g.DrawLine(p,i*4,419-(int)h,i*4,419+(int)h);
            }
        }
    }
    void PaintState() {
        Services scope=Scope.Selected;
        for(int i=0;i<switches.Length;i++) {
            var b=switches[i];b.Checked=scope.HasFlag(values[i]);b.Enabled=ready&&!external&&!busy;
            b.AccessibleName=b.Text+" · "+(b.Checked?"выбран":"выключен");b.Invalidate();
        }
        power.Text=scan!=null?"Отменить":running?"Выключить":"Включить";
        power.Hint=scan!=null?"Идёт подбор":external?"Служба":running?"Профиль активен":"Автоподбор ALT";
        power.Enabled=scan!=null || (ready&&!busy&&(running||external||scope!=Services.None));power.Invalidate();
        manual.Enabled=ready&&!external&&!busy&&scope!=Services.None;settings.Enabled=!busy;
        if(!busy) {
            state.Text=external?"Внешняя служба zapret":running?"Профиль запущен":scope==Services.None?"Выбери сервис справа":"Готово к подключению";
            activeProfile.Text=external ? "Сервисы задаёт профиль службы" : Path.GetFileNameWithoutExtension(FlowPackage.Selected);
        }
    }
    void ClearChecks() {
        if(verification!=null) { verification.Cancel(); verification=null; }
        foreach(var b in switches) { b.ServerStatus=""; b.Reachable=null; b.AccessibleDescription=""; b.Invalidate(); }
    }
    // Return null only after the expected HTTPS endpoint responds successfully.
    internal static async Task<string> Probe(HttpClient client,string url,CancellationToken token) {
        try {
            using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)) {
                int code=(int)response.StatusCode;
                int expected=url.EndsWith("/generate_204")?204:200;
                return code==expected?null:"HTTP "+code;
            }
        } catch(OperationCanceledException) { token.ThrowIfCancellationRequested(); return "Время истекло"; }
          catch(HttpRequestException) { return "Ошибка соединения"; }
    }
    async Task VerifyRow(HttpClient client,int i,CancellationToken token) {
        var urls=Scope.Targets(values[i]).ToList();
        if(values[i]==Services.Steam) urls.Add("https://steamcommunity.com/market/");
        var checks=await Task.WhenAll(urls.Select(url=>Probe(client,url,token)));
        token.ThrowIfCancellationRequested();
        int failure=Array.FindIndex(checks,result=>result!=null);
        var b=switches[i]; b.Reachable=failure<0;
        string label=values[i]!=Services.Steam?"":failure==0?"Магазин · ":"Площадка · ";
        b.ServerStatus=failure<0?"✓ Сервер отвечает":"× "+label+checks[failure];
        b.AccessibleDescription=b.ServerStatus; b.Invalidate();
    }
    async Task VerifyConnection() {
        if(!running || IsDisposed) return;
        using(var source=new CancellationTokenSource())
        using(var client=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseCookies=false }) {Timeout=TimeSpan.FromSeconds(10)}) {
            verification=source;
            var selected=external?Services.All:Scope.Selected;
            var rows=Enumerable.Range(0,values.Length).Where(i=>selected.HasFlag(values[i])).ToArray();
            foreach(int i in rows) {switches[i].ServerStatus="Проверяю…";switches[i].Invalidate();}
            state.Text="Проверяю доступ к серверам…";
            try {
                await Task.WhenAll(rows.Select(i=>VerifyRow(client,i,source.Token)));
                if(!source.IsCancellationRequested)
                    state.Text="Сервисы доступны · "+rows.Count(i=>switches[i].Reachable==true)+" из "+rows.Length;
            } catch(OperationCanceledException) {}
            finally {if(verification==source) verification=null;}
        }
    }
    async Task Execute(Func<Task> work) {
        if(busy)return;busy=true;ClearChecks();PaintState();
        try { await work(); }
        catch(OperationCanceledException) {}
        catch(Exception ex) {MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}
        finally {if(ready&&!external) running=FlowPackage.Control("read")=="ON";busy=false;PaintState();}
        if(ready) await VerifyConnection();
    }
    async Task Activate(bool choose) {
        if(external) { running=(await Task.Run(()=>RulePanel.RunRule("flowseal.ps1",running?"off":"on")))=="ON";return; }
        if(running&&!choose) {await Task.Run(()=>FlowPackage.Control("off"));return;}
        if(!FlowPackage.Installed) {
            if(MessageBox.Show(this,"Скачать Flowseal "+FlowPackage.Version+" (1,8 МБ) из github.com/Flowseal/zapret-discord-youtube и установить в Program Files? Профиль использует драйвер WinDivert.","Установка Flowseal",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            state.Text="Скачиваю и проверяю архив…";await Task.Run(()=>FlowPackage.Install());
        }
        if(choose) {
            string old=FlowPackage.Selected;
            if(!FlowPackage.Choose(this))return;
            try {await Task.Run(()=>{FlowPackage.Control("off");FlowPackage.Control("on");});}
            catch {FlowPackage.Restore(old,running);throw;}
            return;
        }
        scan=new CancellationTokenSource();PaintState();
        try {await FlowPackage.SelectAuto(s=>state.Text=s,scan.Token);}
        finally {scan.Dispose();scan=null;}
    }
    async Task ChangeServices(Services value) {
        var old=Scope.Selected;var updated=old^value;
        if(running) await Task.Run(()=>FlowPackage.Control("off"));
        Scope.Selected=updated;
        try {if(running && updated!=Services.None) await Task.Run(()=>FlowPackage.Control("on"));}
        catch {Scope.Selected=old;if(running) FlowPackage.Control("on");throw;}
    }
    [STAThread] static void Main() {
        bool first;
        using(var mutex=new Mutex(true,@"Local\SteamDiscordConnectUI",out first)) {
            if(!first) {MessageBox.Show("Приложение уже открыто.");return;}
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();Application.Run(new SteamDns());
        }
    }
}
