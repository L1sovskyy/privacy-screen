using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
    static Color tile=Color.FromArgb(25,29,41), edge=Color.FromArgb(50,56,74),purple=Color.FromArgb(184,161,255);
    static Font Face(float n,bool bold=false){return new Font("Segoe UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    static GraphicsPath Round(Rectangle r,int d){
        var p=new GraphicsPath();
        p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    class Chip:Button {
        public Chip(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Font=Face(14,true);Cursor=Cursors.Hand;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent.BackColor); g.SmoothingMode=SmoothingMode.AntiAlias;
            Color bg=!Enabled?panel:ClientRectangle.Contains(PointToClient(MousePosition))?ControlPaint.Light(BackColor,.18f):BackColor;
            using(var path=Round(new Rectangle(0,0,Width-1,Height-1),16))
            using(var b=new SolidBrush(bg))g.FillPath(b,path);
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(129,137,156),TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10));
        }
    }
    static void Add(Control parent,Control c,int x,int y,int w,int h){
        c.SetBounds(x,y,w,h);parent.Controls.Add(c);
    }
    static Label Caption(Control parent,string text,int x,int y,int w,int h,int font,Color color,bool bold=false){
        var l=new Label{Text=text,ForeColor=color,Font=Face(font,bold),TextAlign=ContentAlignment.MiddleLeft};
        Add(parent,l,x,y,w,h);return l;
    }
    static Button Btn(Control parent,string text,int x,int y,int w,int h,EventHandler click){
        var b=new Chip{Text=text,BackColor=edge,ForeColor=Color.White}; b.Click+=click;
        Add(parent,b,x,y,w,h);return b;
    }
    static void Mark(Button b,bool on,Color color){
        b.BackColor=on?color:edge; b.ForeColor=on?ink:Color.White;
    }
    Preferences prefs=new Preferences();
    Preset Profile {get{return prefs.Active==0?prefs.Discord:prefs.OBS;}}
    string path;
    Panel side=new Panel{BackColor=tile},stage=new Panel{BackColor=tile};
    Button discord,obs,solid,blur,restore,save,open,refresh;
    Label advice,strength,notice,resolution,zoneTitle,emptyZones;
    TrackBar slider=new TrackBar{Minimum=8,Maximum=64,TickStyle=TickStyle.None,AutoSize=false};
    ListBox zones=new ListBox{BackColor=ink,ForeColor=Color.White,BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=30};
    bool loading;
    Studio(bool check=false){
        path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Privacy Screen","settings.xml");
        Text="Privacy Screen   /   Управление";
        Font=Face(14); BackColor=ink;ForeColor=Color.White;DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(1160,764);MinimumSize=new Size(980,710);
        Caption(this,"Privacy Screen",68,13,220,38,25,Color.White,true);
        Caption(this,"ЗАЩИТА ТРАНСЛЯЦИИ",70,49,220,17,11,muted,true);
        state.Font=Face(13,true);state.TextAlign=ContentAlignment.MiddleRight;
        Controls.Add(state);
        open=Btn(this,"Окно зрителя  ↗",0,21,162,40,delegate{ShowViewer();});
        Controls.Add(stage); Controls.Add(side);
        Caption(stage,"Источник",18,11,140,26,15,Color.White,true);
        sources.DropDownStyle=ComboBoxStyle.DropDownList;
        sources.BackColor=edge;sources.ForeColor=Color.White;sources.FlatStyle=FlatStyle.Flat;sources.Font=Face(16);
        sources.DrawMode=DrawMode.OwnerDrawFixed; sources.ItemHeight=25;
        sources.DrawItem+=delegate(object sender,DrawItemEventArgs e){
            if(e.Index<0)return;
            bool on=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
            using(var bg=new SolidBrush(on?purple:edge))e.Graphics.FillRectangle(bg,e.Bounds);
            TextRenderer.DrawText(e.Graphics,sources.Items[e.Index].ToString(),Font,e.Bounds,on?ink:Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        stage.Controls.Add(sources);
        sources.SelectedIndexChanged+=delegate{ChangeSource(sources.SelectedItem as Source);};
        refresh=Btn(stage,"Обновить",0,40,112,32,delegate{Reload();});
        Caption(stage,"ПРЕДПРОСМОТР",18,84,180,22,11,muted,true);
        resolution=Caption(stage,"",0,84,190,22,12,muted);
        resolution.TextAlign=ContentAlignment.MiddleRight;
        preview.BackColor=Color.FromArgb(12,14,22);preview.Cursor=Cursors.Cross;
        preview.Paint+=Draw;preview.MouseDown+=StartMask;preview.MouseMove+=MoveMask;preview.MouseUp+=EndMask;
        preview.MouseCaptureChanged+=delegate{if(!preview.Capture && anchor.HasValue && MouseButtons!=MouseButtons.None){anchor=null;preview.Invalidate();UpdateStatus();}};
        stage.Controls.Add(preview);
        hint.Font=Face(13);hint.ForeColor=muted;hint.TextAlign=ContentAlignment.MiddleLeft;stage.Controls.Add(hint);
        live=Btn(this,"Начать показ",0,0,170,46,delegate{StartLive();});Mark(live,true,mint);
        panic=Btn(this,"Скрыть показ",0,0,222,46,delegate{Stop();});Mark(panic,true,Color.FromArgb(255,144,158));
        notice=Caption(this,"",0,0,300,46,13,muted);
        Caption(side,"Профиль",18,12,260,28,17,Color.White,true);
        discord=Btn(side,"Discord",18,48,136,36,delegate{Switch(0);});
        obs=Btn(side,"OBS Studio",162,48,136,36,delegate{Switch(1);});
        advice=Caption(side,"",18,89,282,60,13,muted);
        Caption(side,"Новая область",18,154,260,28,17,Color.White,true);
        solid=Btn(side,"Заливка",18,190,136,36,delegate{SetTool(false);});
        blur=Btn(side,"Размытие",162,190,136,36,delegate{SetTool(true);});
        strength=Caption(side,"",18,234,280,24,14,Color.White);
        Add(side,slider,12,264,292,30);
        slider.ValueChanged+=delegate{
            if(loading)return;
            Stop(); ClearFrame(); Profile.Radius=slider.Value; Sync(); Persist();
        };
        Caption(side,"Для паролей и кодов выбирай заливку.",18,295,286,26,13,muted);
        zoneTitle=Caption(side,"",18,334,175,32,16,Color.White,true);
        undo=Btn(side,"Удалить",202,334,96,32,delegate{
            int i=zones.SelectedIndex;if(i<0)return;
            Stop();masks.RemoveAt(i);ClearFrame();Rebuild();UpdateStatus();
        });
        emptyZones=Caption(side,"Нет выделенных областей",18,378,280,60,13,muted);
        emptyZones.BackColor=ink;emptyZones.TextAlign=ContentAlignment.MiddleCenter;
        side.Controls.Add(zones);
        zones.DrawItem+=delegate(object o,DrawItemEventArgs e){
            if(e.Index<0 || e.Index>=masks.Count)return;
            var z=masks[e.Index]; bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(selected?edge:ink))e.Graphics.FillRectangle(b,e.Bounds);
            TextRenderer.DrawText(e.Graphics,(e.Index+1).ToString("00")+"    "+z,Font,new Point(9,e.Bounds.Top+5),z.Blur?purple:mint);
        };
        zones.SelectedIndexChanged+=delegate{UpdateStatus();preview.Invalidate();};
        save=Btn(side,"Сохранить",0,0,136,38,delegate{
            Profile.Zones=new List<Zone>(masks);Profile.Width=size.Width;Profile.Height=size.Height;
            Persist();UpdateStatus();
        });
        restore=Btn(side,"Применить",0,0,136,38,delegate{
            if(!Profile.Matches(size))return;
            Stop();ClearFrame();masks=new List<Zone>(Profile.Zones);resetNotice=false;Rebuild();UpdateStatus();
        });
        viewer.Text="Privacy Screen — Зритель"; viewer.ClientSize=new Size(800,450);
        viewer.BackColor=Color.Black;
        output.Dock=DockStyle.Fill;output.SizeMode=PictureBoxSizeMode.Zoom;viewer.Controls.Add(output);
        viewer.FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true; Stop(); viewer.Hide();}
        };
        if(!check)try{prefs=Preferences.Load(path);}catch{notice.Text="Не удалось загрузить настройки";}
        Sync(); UpdateStatus(); Arrange();
        Resize+=delegate{if(WindowState!=FormWindowState.Minimized)Arrange();};
        if(!check)Shown+=delegate{
            hotkey=RegisterHotKey(Handle,1,0x4003,(uint)Keys.F10);
            panic.Text=hotkey?"Скрыть   Ctrl + Alt + F10":"Скрыть  ·  клавиши заняты";
            Reload(); timer.Start();
        };
        timer.Tick+=delegate{TickCapture();};
        FormClosed+=delegate{timer.Stop();Stop();ClearFrame();viewer.Dispose();if(hotkey)UnregisterHotKey(Handle,1);};
    }

    void Arrange(){
        int w=ClientSize.Width,h=ClientSize.Height;
        state.SetBounds(w-498,20,292,40);open.Left=w-186;
        side.SetBounds(w-340,84,316,h-108);
        stage.SetBounds(24,84,w-382,h-170);
        refresh.Left=stage.Width-130;sources.SetBounds(19,43,stage.Width-164,30);
        resolution.Left=stage.Width-208;
        preview.SetBounds(18,112,stage.Width-36,stage.Height-158);
        hint.SetBounds(16,stage.Height-43,stage.Width-30,39);
        live.Location=new Point(24,h-70);panic.Location=new Point(206,h-70);
        notice.SetBounds(440,h-70,w-796,46);
        zones.SetBounds(18,378,280,side.Height-450);
        emptyZones.Bounds=zones.Bounds;
        save.Location=new Point(18,side.Height-54);restore.Location=new Point(162,side.Height-54);
        if(anchor.HasValue){anchor=null;preview.Capture=false;UpdateStatus();}
        preview.Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(mint))g.FillPolygon(b,new[]{new Point(24,26),new Point(41,20),new Point(58,26),new Point(56,44),new Point(50,53),new Point(41,59),new Point(32,53),new Point(26,44)});
        using(var p=new Pen(ink,3))g.DrawLines(p,new[]{new Point(33,38),new Point(39,44),new Point(49,33)});
    }
    void Empty(Graphics g){
        int w=preview.Width,h=preview.Height,x=w/2,y=h/2-36;
        using(var b=new SolidBrush(Color.FromArgb(36,40,54)))
            for(int i=14;i<w;i+=22)for(int j=14;j<h;j+=22)g.FillRectangle(b,i,j,2,2);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(mint,3)){
            using(var r=Round(new Rectangle(x-32,y-23,64,43),10))g.DrawPath(p,r);
            g.DrawLine(p,x,y+20,x,y+29);g.DrawLine(p,x-14,y+29,x+14,y+29);
        }
        var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter;
        using(var f=Face(21,true))TextRenderer.DrawText(g,source==null?"Выбери окно для показа":"Ожидание кадра",f,new Rectangle(0,y+44,w,34),Color.White,flags);
        TextRenderer.DrawText(g,source==null?"Зрители увидят изображение только после запуска показа":"Проверь, что окно открыто и поддерживает захват",Font,new Rectangle(0,y+80,w,34),muted,flags);
    }
    void Persist(){
        try{prefs.Save(path);notice.Text="Настройки сохранены";}
        catch{notice.Text="Ошибка сохранения";}
    }
    void Switch(int index){
        if(index==prefs.Active)return;
        Stop();ClearFrame();anchor=null;preview.Capture=false;masks.Clear();Rebuild();
        prefs.Active=index;resetNotice=false;Sync();Persist();UpdateStatus();
    }
    void SetTool(bool useBlur){
        if(Profile.Blur==useBlur)return;
        Stop();Profile.Blur=useBlur;Sync();Persist();UpdateStatus();
    }
    void Sync(){
        loading=true;
        Mark(discord,prefs.Active==0,purple);Mark(obs,prefs.Active==1,purple);
        Mark(solid,!Profile.Blur,mint);Mark(blur,Profile.Blur,mint);
        slider.Value=Profile.Radius;
        strength.Text="Радиус размытия     "+Profile.Radius+" пикс.";
        advice.Text=prefs.Active==0?"В Discord выбери демонстрацию окна «Privacy Screen — Зритель».":"В OBS добавь «Захват окна» и выбери «Privacy Screen — Зритель».";
        timer.Interval=prefs.Active==0?100:67;
        loading=false;
    }
    void Rebuild(){
        zones.Items.Clear();
        foreach(var z in masks)zones.Items.Add(z);
        if(zones.Items.Count>0)zones.SelectedIndex=zones.Items.Count-1;
    }
    void UpdateStatus(){
        state.Text=broadcasting?"●   ПОКАЗ ВКЛЮЧЁН":"●   ИЗОБРАЖЕНИЕ СКРЫТО";
        state.ForeColor=broadcasting?mint:muted;
        hint.Text=resetNotice?"Маски сброшены. Проверь расположение областей.":masks.Count>=40?"Достигнут предел в 40 областей.":broadcasting?"Идёт показ. Изменение областей остановит показ.":"Выдели мышью область на кадре. Зрителю показывай только окно «Зритель».";
        resolution.Text=size.IsEmpty?"":size.Width+" × "+size.Height+"    /    до "+(prefs.Active==0?"10":"15")+" к/с";
        live.Enabled=!broadcasting && frame!=null && !anchor.HasValue;
        undo.Enabled=zones.SelectedIndex>=0 && !anchor.HasValue;
        emptyZones.Visible=masks.Count==0; zones.Visible=masks.Count>0;
        zoneTitle.Text="Области  ·  "+masks.Count;
        save.Enabled=!size.IsEmpty && !anchor.HasValue && (masks.Count>0 || Profile.Zones.Count>0);
        save.Text=masks.Count==0 && Profile.Zones.Count>0?"Стереть схему":"Сохранить";
        restore.Enabled=Profile.Matches(size) && !anchor.HasValue;
        restore.Text=Profile.Zones.Count==0?"Применить":restore.Enabled?"Применить ("+Profile.Zones.Count+")":Profile.Width+" × "+Profile.Height;
    }
}
