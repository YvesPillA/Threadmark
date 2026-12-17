using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using Screen=System.Windows.Forms.Screen;
namespace Shixu {
partial class Desk {
    static bool displayTest;
    bool runningDisplays;
    int caseNumber;
    IntPtr expected;
    string dialogCase;
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point p,int flags);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    static IntPtr Hwnd(Window w){return new WindowInteropHelper(w).Handle;}
    static WindowPlacement.Area RectOf(Window w){
        WindowPlacement.Area rect;
        if(!WindowPlacement.GetWindowRect(Hwnd(w),out rect))throw new Exception("no window");
        return rect;
    }
    static int Hit(Window w,int x,int y){return (int)SendMessage(Hwnd(w),0x84,IntPtr.Zero,new IntPtr((y<<16)|(x&65535)));}
    void Capture(Window target,string label,double dpi){
        var root=(FrameworkElement)target.Content;
        root.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Round(root.ActualWidth*dpi),(int)Math.Round(root.ActualHeight*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);
        bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(probe+"-"+label+".png"))encoder.Save(f);
    }
    void Measure(Window w,string testName,IntPtr goal,string shot="",bool maximize=false){
        w.UpdateLayout();
        var hwnd=Hwnd(w);var m=WindowPlacement.MonitorFromWindow(hwnd,2);var a=WindowPlacement.Work(goal);var r=RectOf(w);
        double scale=WindowPlacement.Scale(goal);var dpi=GetDpiForWindow(hwnd);
        var vis=VisualTreeHelper.GetDpi(w).DpiScaleX;
        var topLeft=((FrameworkElement)w.Content).PointToScreen(new Point(0,0));
        int probeY=(int)topLeft.Y-(int)(13*scale);
        int hit=Hit(w,(r.Left+r.Right)/2,probeY);
        int border=Hit(w,r.Right-2,(r.Top+r.Bottom)/2);
        bool inside=r.Left>=a.Left&&r.Top>=a.Top&&r.Right<=a.Right&&r.Bottom<=a.Bottom;
        bool sizeOK=maximize?IsZoomed(hwnd)&&topLeft.X>=a.Left-1&&topLeft.Y>=a.Top-1&&topLeft.X+((FrameworkElement)w.Content).ActualWidth*vis<=a.Right+1&&topLeft.Y+((FrameworkElement)w.Content).ActualHeight*vis<=a.Bottom+1:inside;
        bool ok=goal==m&&Math.Abs(vis-scale)<.001&&dpi==Math.Round(scale*96)&&sizeOK&&hit==2&&probeY>=a.Top&&probeY<a.Bottom&&(maximize||w!=this||border==11);
        if(testName=="launch"||testName=="center"||testName=="restore"||testName=="pointer-reset"){
            ok=ok&&Math.Abs(r.Width-Math.Min(1320*scale,a.Width*.9))<=2&&Math.Abs(r.Height-Math.Min(870*scale,a.Height*.9))<=2
                &&Math.Abs(r.Left+r.Right-a.Left-a.Right)<=3&&Math.Abs(r.Top+r.Bottom-a.Top-a.Bottom)<=3;
        }
        if(testName.StartsWith("cross-")||testName=="resize")ok=ok&&Math.Abs(r.Width-1030*scale)<=2&&Math.Abs(r.Height-650*scale)<=2;
        if(shot!="")Capture(w,shot,vis);
        var row=new {n=++caseNumber,at=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),scenario=testName,screen=Screen.FromHandle(hwnd).DeviceName,work=new[]{a.Left,a.Top,a.Right,a.Bottom},rect=new[]{r.Left,r.Top,r.Right,r.Bottom},width=r.Width,height=r.Height,monitorDpi=scale*96,windowDpi=dpi,wpfScale=vis,logicalW=Math.Round(w.ActualWidth,1),logicalH=Math.Round(w.ActualHeight,1),titleY=probeY,titleHit=hit,edgeHit=border,boundsOK=sizeOK,screenOK=goal==m,shot=shot,status=ok?"PASS":"FAIL"};
        File.AppendAllText(probe+".jsonl",Store.Json.Serialize(row)+"\n");
    }
    void DisplayDialog(Window w){
        w.Opacity=0;w.ShowActivated=false;
        w.Show();w.UpdateLayout();
        var frame=new DispatcherFrame();var timer=Timer(140,()=>frame.Continue=false);timer.Start();
        Dispatcher.PushFrame(frame);timer.Stop();
        try{Measure(w,dialogCase,expected,dialogCase+"-"+(int)(WindowPlacement.Scale(expected)*100));}finally{w.Close();}
    }
    async void RunDisplayTests(){
        if(runningDisplays)return;runningDisplays=true;
        try{
            var monitors=Screen.AllScreens.OrderByDescending(s=>s.Primary).Select(s=>MonitorFromPoint(s.Bounds.Location,2)).ToArray();
            if(monitors.Length<2)throw new Exception("requires two displays");
            await Task.Delay(180);
            var start=MonitorFromPoint(System.Windows.Forms.Cursor.Position,2);Measure(this,"launch",start,"launch");
            int root=db.Save(new Item{Title="画册交付"});
            db.Save(new Item{Title="确认封面",State="已经结束"},"",root);
            int child=db.Save(new Item{Title="校对内页"},"",root);
            var input=new PictureInput{Draft="display",Slot="detail"};
            db.Db.Tx(()=>StageImage(input,"sample.png",Encode(TestImage(1))));
            int leaf=db.Save(new Item{Title="检查插图",Detail="核对更新后的插图与版面。"},"",child,input.Draft);
            var photos=db.Photos(leaf,"detail");
            foreach(var m in monitors){
                Go("工作台");
                expected=m;
                string tag=(WindowPlacement.Scale(m)*100).ToString();
                placement.ResetTo(m);await Task.Delay(200);Measure(this,"center",m,"home-"+tag);
                WindowState=WindowState.Maximized;await Task.Delay(190);Measure(this,"maximize",m,"max-"+tag,true);
                WindowState=WindowState.Normal;await Task.Delay(220);Measure(this,"restore",m);
                Go("全部事项","",leaf);UpdateLayout();await Task.Delay(90);Measure(this,"outline",m,"tree-"+tag);
                dialogCase="preview";PreviewPhotos(this,photos,0,Detail,true);
                dialogCase="follow";EditItem(null,db.Read(leaf));
                dialogCase="editor";EditItem(null);
                dialogCase="settings";Settings();
                var a=WindowPlacement.Work(m);double sc=WindowPlacement.Scale(m);
                SendMessage(Hwnd(this),0x231,IntPtr.Zero,IntPtr.Zero);
                WindowPlacement.SetWindowPos(Hwnd(this),IntPtr.Zero,a.Left+30,a.Top+30,(int)(1030*sc),(int)(650*sc),0x14);
                SendMessage(Hwnd(this),0x232,IntPtr.Zero,IntPtr.Zero);
                await Task.Delay(160);Measure(this,"resize",m,"small-"+tag);
                SendMessage(Hwnd(this),0x231,IntPtr.Zero,IntPtr.Zero);
                WindowPlacement.SetWindowPos(Hwnd(this),IntPtr.Zero,a.Left+120,a.Top-160,0,0,0x15);
                SendMessage(Hwnd(this),0x232,IntPtr.Zero,IntPtr.Zero);await Task.Delay(200);
                Measure(this,"offscreen-recovery",m);
            }
            for(int k=0;k<10;k++){
                var dest=monitors[k%2];var a=WindowPlacement.Work(dest);
                var r=RectOf(this);
                // Move an existing HWND without prescribing its new size or DPI.
                SendMessage(Hwnd(this),0x231,IntPtr.Zero,IntPtr.Zero);
                WindowPlacement.SetWindowPos(Hwnd(this),IntPtr.Zero,a.Left+(a.Width-r.Width)/2,a.Top+(a.Height-r.Height)/2,0,0,0x15);
                await Task.Delay(90);
                SendMessage(Hwnd(this),0x232,IntPtr.Zero,IntPtr.Zero);
                await Task.Delay(160);
                Measure(this,"cross-"+(k+1),dest,k<2?"cross-"+(k+1):"");
            }
            placement.Reset();await Task.Delay(180);
            Measure(this,"pointer-reset",MonitorFromPoint(System.Windows.Forms.Cursor.Position,2));
            File.WriteAllText(probe+".done",caseNumber.ToString());
        }catch(Exception ex){File.WriteAllText(probe+".error",ex.ToString());}
        Close();
    }
}
}
