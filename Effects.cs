using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;

public class Zone {
    public Rectangle Area;
    public bool Blur;
    public override string ToString(){
        return (Blur?"Размытие":"Заливка")+"     "+Area.Width+" × "+Area.Height;
    }
}
public class Preset {
    public bool Blur;
    public int Radius=24, Width, Height;
    public List<Zone> Zones=new List<Zone>();
    public bool Matches(Size size){
        if(size.IsEmpty || Width!=size.Width || Height!=size.Height || Zones==null || Zones.Count==0 || Zones.Count>40)return false;
        foreach(var z in Zones){
            if(z==null)return false;
            var a=z.Area;
            if(a.X<0 || a.Y<0 || a.Width<=0 || a.Height<=0 || a.Width>Width-a.X || a.Height>Height-a.Y)return false;
        }
        return true;
    }
}
public class Preferences {
    public int Active;
    public Preset Discord=new Preset(), OBS=new Preset{Radius=36};
    public static Preferences Load(string path){
        if(!File.Exists(path))return new Preferences();
        using(var file=File.OpenRead(path)){
            var p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(file);
            if(p.Active<0 || p.Active>1 || p.Discord==null || p.OBS==null)throw new InvalidDataException();
            foreach(var item in new[]{p.Discord,p.OBS})
                if(item.Radius<8 || item.Radius>64 || item.Zones==null)throw new InvalidDataException();
            return p;
        }
    }
    public void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp=path+"."+Guid.NewGuid()+".tmp";
        try{
            using(var f=File.Create(temp))new XmlSerializer(typeof(Preferences)).Serialize(f,this);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}

static class Effects {
    // Opaque masks always take priority, including when a blur overlaps them.
    public static void Apply(Bitmap image,Zone[] zones,int radius){
        using(var g=Graphics.FromImage(image))
            foreach(var z in zones)if(!z.Blur)g.FillRectangle(Brushes.Black,z.Area);
        foreach(var z in zones)if(z.Blur)Soften(image,z.Area,radius);
        using(var g=Graphics.FromImage(image))
            foreach(var z in zones)if(!z.Blur)g.FillRectangle(Brushes.Black,z.Area);
    }
    static void Soften(Bitmap image,Rectangle rect,int radius){
        rect.Intersect(new Rectangle(Point.Empty,image.Size));
        if(rect.IsEmpty || rect.Width<1 || rect.Height<1)return;
        int w=Math.Max(1,rect.Width/4),h=Math.Max(1,rect.Height/4);
        using(var small=new Bitmap(w,h,PixelFormat.Format32bppRgb)){
            using(var g=Graphics.FromImage(small)){
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(image,new Rectangle(0,0,w,h),rect,GraphicsUnit.Pixel);
            }
            var data=small.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,small.PixelFormat);
            try{
                var a=new int[w*h]; var b=new int[w*h];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0,a,0,a.Length);
                int r=radius/4;
                for(int pass=0;pass<2;pass++){
                    Box(a,b,w,h,r);
                    Box(b,a,h,w,r);
                }
                System.Runtime.InteropServices.Marshal.Copy(a,0,data.Scan0,a.Length);
            }finally{small.UnlockBits(data);}
            using(var g=Graphics.FromImage(image))
            using(var attr=new ImageAttributes()){
                attr.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode=InterpolationMode.Bilinear;
                g.DrawImage(small,rect,0,0,w,h,GraphicsUnit.Pixel,attr);
            }
        }
    }
    // Sliding window with a transposed output for the vertical pass.
    static void Box(int[] src,int[] dst,int width,int height,int r){
        for(int y=0;y<height;y++){
            int red=0,green=0,blue=0,n=0,offset=y*width;
            for(int x=-r;x<width;x++){
                if(x+r<width){
                    int c=src[offset+x+r];
                    red+=(c>>16)&255;green+=(c>>8)&255;blue+=c&255;n++;
                }
                if(x>r){
                    int c=src[offset+x-r-1];
                    red-=(c>>16)&255;green-=(c>>8)&255;blue-=c&255;n--;
                }
                if(x>=0)dst[x*height+y]=(red/n<<16)|(green/n<<8)|(blue/n);
            }
        }
    }
}
