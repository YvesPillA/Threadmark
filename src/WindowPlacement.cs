using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;

namespace Shixu {
// Work area and SetWindowPos always use physical desktop coordinates.
// WPF sizes and constraints use the DPI of the destination monitor.
internal sealed class WindowPlacement {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Area {
        internal int Left,Top,Right,Bottom;
        internal int Width {get{return Right-Left;}}
        internal int Height {get{return Bottom-Top;}}
    }
    [StructLayout(LayoutKind.Sequential)] struct Info {internal int size;internal Area bounds,work;internal int flags;}
    [StructLayout(LayoutKind.Sequential)] struct Pt {internal int x,y;}
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt pt);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Pt point,int flags);
    [DllImport("user32.dll")] internal static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref Info info);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd,out Area rect);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    internal static Area Work(IntPtr monitor){
        Info m=new Info{size=Marshal.SizeOf(typeof(Info))};
        if(!GetMonitorInfo(monitor,ref m))throw new InvalidOperationException("无法读取显示器工作区");
        return m.work;
    }
    internal static double Scale(IntPtr monitor){
        uint x,y;return GetDpiForMonitor(monitor,0,out x,out y)==0&&x>0?x/96.0:1;
    }
    static IntPtr PointerMonitor(){Pt pt;GetCursorPos(out pt);return MonitorFromPoint(pt,2);}
    readonly Window win;
    readonly ScrollViewer scroll;
    readonly double dialogWidth;
    readonly IntPtr owner;
    IntPtr handle,firstMonitor;
    bool moving,pending,closed,placing;
    internal WindowPlacement(Window w,ScrollViewer body=null){
        win=w;scroll=body;dialogWidth=w.Width;
        owner=body==null?IntPtr.Zero:new WindowInteropHelper(w.Owner).Handle;
        firstMonitor=owner==IntPtr.Zero?PointerMonitor():MonitorFromWindow(owner,2);
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Left=0;w.Top=0;
        ApplyLimits(firstMonitor);
        if(scroll==null){
            var a=Work(firstMonitor);double scale=Scale(firstMonitor);
            w.Width=Math.Min(1320,Math.Floor(a.Width*.90/scale));
            w.Height=Math.Min(870,Math.Floor(a.Height*.90/scale));
        }
        w.SourceInitialized+=(s,e)=>{
            handle=new WindowInteropHelper(w).Handle;
            HwndSource.FromHwnd(handle).AddHook(Messages);
            Fit(firstMonitor,true);
        };
        w.Loaded+=(s,e)=>{
            if(closed)return;
            Fit(firstMonitor,true);
            // Windows can post its initial WM_DPICHANGED after Loaded. Reconcile
            // once after WPF has consumed that rectangle, before interaction.
            w.Dispatcher.BeginInvoke(new Action(()=>{
                if(!closed&&!moving)Fit(firstMonitor,true);
            }),DispatcherPriority.ContextIdle);
        };
        w.Closed+=(s,e)=>closed=true;
    }
    void ApplyLimits(IntPtr m){
        var area=Work(m);double scale=Scale(m);
        if(scroll==null){
            win.MinWidth=Math.Min(980,Math.Max(1,Math.Floor(area.Width/scale)-32));
            win.MinHeight=Math.Min(590,Math.Max(1,Math.Floor(area.Height/scale)-32));
        }else{
            win.Width=Math.Min(dialogWidth,Math.Max(1,Math.Floor(area.Width/scale)-32));
            win.MaxHeight=Math.Min(860,Math.Max(1,Math.Floor(area.Height/scale)-28));
            scroll.MaxHeight=Math.Max(1,win.MaxHeight-177);
        }
    }
    internal void Reset(){ResetTo(PointerMonitor());}
    internal void ResetTo(IntPtr m){
        if(win.WindowState!=WindowState.Normal)win.WindowState=WindowState.Normal;
        Fit(m,true);
        win.Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&!moving)Fit(m,true);}),DispatcherPriority.Loaded);
    }
    void Fit(IntPtr m,bool center){
        if(closed||moving||placing||handle==IntPtr.Zero||win.WindowState!=WindowState.Normal)return;
        placing=true;
        try{
            var area=Work(m);double scale=Scale(m);ApplyLimits(m);
            Area r;if(!GetWindowRect(handle,out r))return;
            int w=r.Width,h=r.Height,x=r.Left,y=r.Top;
            int margin=(int)Math.Round(10*scale);
            if(center&&scroll==null){
                w=(int)Math.Round(Math.Min(1320*scale,area.Width*.90));
                h=(int)Math.Round(Math.Min(870*scale,area.Height*.90));
                w=Math.Max(w,(int)Math.Ceiling(win.MinWidth*scale));h=Math.Max(h,(int)Math.Ceiling(win.MinHeight*scale));
            }
            if(!center&&x>=area.Left-margin&&y>=area.Top-margin&&r.Right<=area.Right+margin&&r.Bottom<=area.Bottom+margin)return;
            w=Math.Min(w,area.Width);h=Math.Min(h,area.Height);
            if(center){
                Area anchor=area,parent;
                if(owner!=IntPtr.Zero&&GetWindowRect(owner,out parent))anchor=parent;
                x=anchor.Left+(anchor.Width-w)/2;y=anchor.Top+(anchor.Height-h)/2;
            }
            x=Math.Max(area.Left,Math.Min(x,area.Right-w));
            y=Math.Max(area.Top,Math.Min(y,area.Bottom-h));
            if(x!=r.Left||y!=r.Top||w!=r.Width||h!=r.Height)
                SetWindowPos(handle,IntPtr.Zero,x,y,w,h,0x14);
        }finally{placing=false;}
    }
    void QueueCheck(){
        if(pending||closed||moving)return;
        pending=true;
        win.Dispatcher.BeginInvoke(new Action(()=>{
            pending=false;
            if(!closed&&!moving)Fit(MonitorFromWindow(handle,2),false);
        }),DispatcherPriority.ContextIdle);
    }
    IntPtr Messages(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        // WPF consumes WM_DPICHANGED and applies the native suggested rectangle.
        // Keep the title bar accessible after the user releases the pointer.
        switch(msg){
            case 0x231:moving=true;break;
            case 0x232:moving=false;QueueCheck();break;
            case 0x2e0:case 0x7e:QueueCheck();break;
            case 0x1a:if(wp.ToInt64()==47)QueueCheck();break;
        }
        return IntPtr.Zero;
    }
}
}
