using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
class DisplayCheck {
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point pt, int flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out R r);
 struct R {public int L,T,Ri,B;}
 static void Main(){
 foreach(var s in Screen.AllScreens){
  var h=MonitorFromPoint(s.Bounds.Location,2);uint x,y;GetDpiForMonitor(h,0,out x,out y);
  Console.WriteLine("{0} box={1} work={2} dpi={3} primary={4}",s.DeviceName,s.Bounds,s.WorkingArea,x,s.Primary);
 }
 Console.WriteLine("cursor screen="+Screen.FromPoint(Cursor.Position).DeviceName);
 foreach(var p in Process.GetProcessesByName("拾序")){
  var h=p.MainWindowHandle;R r;GetWindowRect(h,out r);
  Console.WriteLine("pid={0} handle={1} window={2},{3},{4},{5} dpi={6} screen={7}",p.Id,h,r.L,r.T,r.Ri,r.B,GetDpiForWindow(h),Screen.FromHandle(h).DeviceName);
 }
 }
}
