using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

partial class Studio : Form {
    delegate bool Visit(IntPtr h, IntPtr param);
    [DllImport("user32")] static extern bool EnumWindows(Visit cb,IntPtr data);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Bounds4 b);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    struct Bounds4 { public int x,y,r,b; }
    class Source {
        public IntPtr handle;
        public uint pid;
        public string title;
        public override string ToString(){return title;}
        public Size Measure(){
            uint owner; Bounds4 b;
            if(GetWindowThreadProcessId(handle,out owner)==0 || owner!=pid ||
                IsIconic(handle) || !IsWindowVisible(handle) || !GetWindowRect(handle,out b)) return Size.Empty;
            int w=b.r-b.x,h=b.b-b.y;
            return w>0 && h>0 && (long)w*h<=20000000 ? new Size(w,h) : Size.Empty;
        }
    }

    static Color ink=Color.FromArgb(17,19,27), panel=Color.FromArgb(33,37,50),
        mint=Color.FromArgb(109,235,199), muted=Color.FromArgb(177,185,208);
    ComboBox sources=new ComboBox();
    PictureBox preview=new PictureBox(), output=new PictureBox();
    Form viewer=new Form();
    Label state=new Label(), hint=new Label();
    Button live,panic,undo;
    Timer timer=new Timer{Interval=100};
    List<Zone> masks=new List<Zone>();
    Source source;
    Size size;
    Point? anchor;
    Rectangle selection;
    bool broadcasting,busy,hotkey,resetNotice;
    int generation;
    DateTime lastFrame;
    Bitmap frame;
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312 && m.WParam.ToInt32()==1){Stop();return;}
        base.WndProc(ref m);
    }
    void ShowViewer(){
        if(!viewer.Visible)viewer.Show();
        if(viewer.WindowState==FormWindowState.Minimized)viewer.WindowState=FormWindowState.Normal;
    }
    void Reload(){
        ChangeSource(null); sources.Items.Clear(); sources.Items.Add("Выбери одно окно для показа");
        uint me=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            uint pid; GetWindowThreadProcessId(h,out pid);
            if(pid!=me && IsWindowVisible(h)){
                var s=new StringBuilder(512);
                if(GetWindowText(h,s,s.Capacity)>0)sources.Items.Add(new Source{handle=h,pid=pid,title=s.ToString()});
            }
            return true;
        },IntPtr.Zero);
        sources.SelectedIndex=0;
    }
    void ChangeSource(Source next){
        if(next!=source)resetNotice=false;
        Stop(); ClearFrame(); masks.Clear(); Rebuild(); anchor=null; preview.Capture=false; source=next;
        size=next==null?Size.Empty:next.Measure(); UpdateStatus();
    }
    void ClearFrame(){
        generation++; output.Image=null;
        if(frame!=null){frame.Dispose();frame=null;}
        preview.Invalidate();
    }
    void Stop(){
        broadcasting=false; output.Image=null; output.Refresh(); UpdateStatus();
    }
    void StartLive(){
        if(frame==null || anchor.HasValue || source==null || source.Measure()!=size ||
           (DateTime.UtcNow-lastFrame).TotalSeconds>1)return;
        ShowViewer(); broadcasting=true; output.Image=frame; UpdateStatus();
    }
    Rectangle View(){
        if(size.IsEmpty)return Rectangle.Empty;
        double scale=Math.Min((double)preview.Width/size.Width,(double)preview.Height/size.Height);
        int w=(int)(size.Width*scale),h=(int)(size.Height*scale);
        return new Rectangle((preview.Width-w)/2,(preview.Height-h)/2,w,h);
    }
    void Draw(object sender,PaintEventArgs e){
        if(frame==null){Empty(e.Graphics);
            return;
        }
        e.Graphics.DrawImage(frame,View());
        int index=zones.SelectedIndex;
        if(!broadcasting && !anchor.HasValue && index>=0 && index<masks.Count){
            var v=View();var z=masks[index];var a=z.Area;
            float sx=(float)v.Width/size.Width,sy=(float)v.Height/size.Height;
            using(var p=new Pen(z.Blur?purple:mint,2))
                e.Graphics.DrawRectangle(p,v.X+a.X*sx,v.Y+a.Y*sy,a.Width*sx,a.Height*sy);
        }
        if(anchor.HasValue){
            using(var brush=new SolidBrush(Color.FromArgb(95,mint)))e.Graphics.FillRectangle(brush,selection);
            using(var pen=new Pen(mint,2))e.Graphics.DrawRectangle(pen,selection);
        }
    }
    void StartMask(object sender,MouseEventArgs e){
        if(masks.Count>=40 || e.Button!=MouseButtons.Left || frame==null || !View().Contains(e.Location))return;
        Stop(); anchor=e.Location; selection=Rectangle.Empty; preview.Capture=true; UpdateStatus();
    }
    void MoveMask(object sender,MouseEventArgs e){
        if(!anchor.HasValue)return;
        var a=anchor.Value;
        selection=Rectangle.Intersect(View(),Rectangle.FromLTRB(Math.Min(a.X,e.X),Math.Min(a.Y,e.Y),Math.Max(a.X,e.X),Math.Max(a.Y,e.Y)));
        preview.Invalidate();
    }
    void EndMask(object sender,MouseEventArgs e){
        if(!anchor.HasValue)return;
        MoveMask(sender,e);
        anchor=null; preview.Capture=false;
        var v=View(); var s=selection;
        if(s.Width>1 && s.Height>1 && v.Width>0 && v.Height>0){
            double x=(double)size.Width/v.Width,y=(double)size.Height/v.Height;
            var rect=Rectangle.FromLTRB((int)((s.Left-v.Left)*x),(int)((s.Top-v.Top)*y),
                (int)Math.Ceiling((s.Right-v.Left)*x),(int)Math.Ceiling((s.Bottom-v.Top)*y));
            rect.Inflate(2,2);
            resetNotice=false; rect.Intersect(new Rectangle(Point.Empty,size)); masks.Add(new Zone{Area=rect,Blur=Profile.Blur}); Rebuild(); ClearFrame();
        }
        preview.Invalidate(); UpdateStatus();
    }
    static Bitmap ReadFrame(Source window,Size expected,Zone[] blocks,int radius){
        Bitmap img=null;
        try{
            if(window.Measure()!=expected)return null;
            img=new Bitmap(expected.Width,expected.Height,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(img)){
                g.Clear(Color.Black);
                var dc=g.GetHdc();
                bool ok;
                try{ok=PrintWindow(window.handle,dc,2);}finally{g.ReleaseHdc(dc);}
                if(!ok || window.Measure()!=expected)throw new InvalidOperationException();

            }
            Effects.Apply(img,blocks,radius);return img;
        }catch{if(img!=null)img.Dispose();return null;}
    }
    void TickCapture(){
        if(source==null)return;
        Size current=source.Measure();
        if(current!=size){
            if(masks.Count>0)resetNotice=true;
            ChangeSource(source);
            return;
        }
        if(frame!=null && (DateTime.UtcNow-lastFrame).TotalSeconds>1){
            Stop(); ClearFrame(); UpdateStatus();
        }
        if(busy || current.IsEmpty)return;
        busy=true;
        var window=source; int ticket=generation; var blocks=masks.ToArray();int radius=Profile.Radius;
        DateTime started=DateTime.UtcNow;
        Task.Run(delegate{return ReadFrame(window,current,blocks,radius);}).ContinueWith(task=>{
            busy=false;
            Bitmap next=task.Result;
            if(IsDisposed || generation!=ticket){if(next!=null)next.Dispose();return;}
            if(next==null || window.Measure()!=current || (DateTime.UtcNow-started).TotalSeconds>1){
                if(next!=null)next.Dispose();
                Stop(); ClearFrame(); UpdateStatus(); return;
            }
            var old=frame; frame=next; lastFrame=DateTime.UtcNow;
            output.Image=broadcasting?frame:null;
            preview.Invalidate();
            if(old!=null)old.Dispose();
            UpdateStatus();
        },TaskScheduler.FromCurrentSynchronizationContext());
    }

    static int Check(){
        using(var test=new Studio(true))
        using(var sample=new Form{BackColor=Color.Red,FormBorderStyle=FormBorderStyle.None,
            StartPosition=FormStartPosition.Manual,Location=new Point(24,24),ClientSize=new Size(220,160),ShowInTaskbar=false}){
            sample.Show(); sample.Refresh();
            for(int i=0;i<20;i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
            uint pid; GetWindowThreadProcessId(sample.Handle,out pid);
            var src=new Source{handle=sample.Handle,pid=pid};
            test.ChangeSource(src);
            if(test.size==Size.Empty)return 1;
            var job=Task.Run(delegate{return ReadFrame(src,test.size,new[]{new Zone{Area=new Rectangle(0,0,60,60)}},24);});
            while(!job.IsCompleted){Application.DoEvents(); System.Threading.Thread.Sleep(5);}
            test.frame=job.Result;
            if(test.frame==null)return 20;if(test.frame.GetPixel(10,10).R!=0)return 21;if(test.frame.GetPixel(100,100).R<200)return 22;
            test.lastFrame=DateTime.UtcNow;
            if(test.output.Image!=null)return 3;
            test.StartLive();
            if(test.output.Image==null)return 4;
            test.Stop();
            if(test.output.Image!=null)return 5;
            test.StartLive(); sample.Width+=40; test.TickCapture();
            if(test.output.Image!=null || test.broadcasting || test.frame!=null)return 6;
            test.viewer.Dispose();
            using(var img=new Bitmap(200,100,PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(img)){g.Clear(Color.White);g.FillRectangle(Brushes.Black,0,0,100,100);}
                Effects.Apply(img,new[]{new Zone{Area=new Rectangle(60,0,90,100),Blur=true},new Zone{Area=new Rectangle(130,0,10,40)}},16);
                int pixel=img.GetPixel(99,50).R;
                if(pixel==0 || pixel==255 || img.GetPixel(134,20).R!=0 || img.GetPixel(170,50).R!=255)return 7;
            }
            test.path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".xml");
            try{
                test.prefs.Discord.Zones.Add(new Zone{Area=new Rectangle(20,25,60,20),Blur=true});
                test.prefs.Discord.Width=200; test.prefs.Discord.Height=150;
                test.SetTool(true);test.Switch(1);test.slider.Value=42;
                var copy=Preferences.Load(test.path);
                if(copy.Active!=1 || !copy.Discord.Blur || copy.OBS.Blur || copy.OBS.Radius!=42 || copy.OBS.Zones.Count!=0 ||
                    !copy.Discord.Matches(new Size(200,150)) || copy.Discord.Matches(new Size(201,150)) || !copy.Discord.Zones[0].Blur)return 8;
            }finally{System.IO.File.Delete(test.path);}
            return 0;
        }
    }
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware(); Application.EnableVisualStyles();
        if(Array.IndexOf(args,"--check")>=0)return Check();
        if(Array.IndexOf(args,"--layout")>=0){using(var ui=new Studio(true)){ui.sources.Items.Add("Выбери одно окно для показа");ui.sources.SelectedIndex=0;
        using(var b=new Bitmap(ui.ClientSize.Width,ui.ClientSize.Height)){ui.FormBorderStyle=FormBorderStyle.None;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-5000,-5000);ui.Show();ui.Refresh();ui.DrawToBitmap(b,ui.ClientRectangle);b.Save("layout.png",ImageFormat.Png);} }return 0;}
        Application.Run(new Studio()); return 0;
    }
}
