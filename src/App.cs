using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Path=System.IO.Path;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyProduct("Threadmark")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
namespace Shixu {
partial class Desk:Window {
    Store db;
    Grid body,top,side,work,details;
    TextBox search;
    TextBlock toast;
    DispatcherTimer typing,notice,tick;
    string fromDate="",toDate="",filterStatus="",clientFilter="";
    Action previous;
    bool Filtered {get{return filter!=""||filterStatus!=""||clientFilter!=""||fromDate!=""||toDate!="";}}
    void ResetFilters(){filter=filterStatus=clientFilter=fromDate=toDate="";}
    string section="工作台",view="列表",sort="最近更新",filter="",category="",query="",day=Store.Today;
    int current,page;
    const int Size=45;
    Dictionary<string,int> stats=new Dictionary<string,int>();
    readonly bool test;
    static Stopwatch clock=Stopwatch.StartNew();
    static string probe="";
    WindowPlacement placement;
    static string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
    [STAThread] public static void Main(string[] args){
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        AppContext.SetSwitch("Switch.System.Windows.DoNotUsePresentationDpiCapabilityTier2OrGreater",false);
        UpdateChannel.Finish(args,exe);
        clock.Restart();
        bool testing=false;
#if CHECKUI
        displayTest=args.Length==2&&args[0]=="--displays";
        testing=displayTest||(args.Length==2&&args[0]=="--inspect");
#endif
        if(testing)probe=Path.GetFullPath(args[1]);
        bool first;
        using(var mutex=new Mutex(true,testing?Guid.NewGuid().ToString():"Local\\Shixu.Desktop.v1",out first)){
            if(!first){foreach(var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))if(p.Id!=Process.GetCurrentProcess().Id&&p.MainWindowHandle!=IntPtr.Zero){ShowWindow(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);break;}return;}
            try{
                Directory.CreateDirectory(Store.Home);
                System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var app=new Application();
                using(var store=new Store(testing?probe+".db":Store.DefaultFile)){
                    var win=new Desk(store,testing);
                    app.DispatcherUnhandledException+=(o,e)=>{e.Handled=true;win.Fail(e.Exception);};
                    app.Run(win);
                }
            }catch(Exception e){if(testing)File.WriteAllText(probe+".error",e.ToString());else MessageBox.Show(e.Message,"拾序 · 无法启动");}
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int mode);
    void Safe(Action a){try{a();}catch(Exception e){Fail(e);}}
    void Fail(Exception e){if(test){File.WriteAllText(probe+".error",e.ToString());Close();}else NotifyError(e.Message);}
    void Info(string s){toast.Text=s;toast.Visibility=Visibility.Visible;notice.Stop();notice.Start();}
    DispatcherTimer Timer(int ms,Action f){var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=(o,e)=>Safe(f);return t;}
    Desk(Store store,bool inspect){
        db=store;test=inspect;
        Title="拾序 · Threadmark";FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);UseLayoutRounding=true;SnapsToDevicePixels=true;
        bool isolated=test;
#if CHECKUI
        if(displayTest){isolated=false;Opacity=0;ShowInTaskbar=false;ShowActivated=false;}
#endif
        if(isolated){ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-20000;Top=-20000;Width=1320;Height=860;}
        else placement=new WindowPlacement(this);
        notice=Timer(3400,()=>{notice.Stop();toast.Visibility=Visibility.Collapsed;});
        typing=Timer(190,()=>{typing.Stop();query=search.Text.Trim();current=page=0;Refresh();});
        tick=Timer(60000,()=>{if(day!=Store.Today){day=Store.Today;Rebuild();Remind();}AutoBackup();});
        KeyDown+=(o,e)=>{
            if(e.Key==Key.Home&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&placement!=null){
                placement.Reset();e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control){
                if(e.Key==Key.N){EditItem(null);e.Handled=true;}
                if(e.Key==Key.K||e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}
                if(e.Key==Key.Z&&!(Keyboard.FocusedElement is TextBox)){Undo();e.Handled=true;}
            }
            if(e.SystemKey==Key.Left&&Keyboard.Modifiers==ModifierKeys.Alt&&previous!=null){previous();e.Handled=true;}
            if(e.Key==Key.Escape&&search.Text!=""){search.Clear();e.Handled=true;}
        };
        Rebuild();
        ContentRendered+=(o,e)=>{
            #if CHECKUI
            if(displayTest){RunDisplayTests();return;}
            if(test){long loaded=clock.ElapsedMilliseconds;Dispatcher.BeginInvoke(new Action(()=>Safe(()=>Probe(loaded))),DispatcherPriority.ApplicationIdle);}
            else
#endif
            {tick.Start();Dispatcher.BeginInvoke(new Action(()=>Safe(()=>{Remind();AutoBackup();})),DispatcherPriority.ApplicationIdle);}
        };
        Closing+=(o,e)=>{FlushDraft();typing.Stop();notice.Stop();tick.Stop();};
    }
#if CHECKUI
    void Probe(long ms){
        var p=Process.GetCurrentProcess();
        File.WriteAllText(probe+".txt","first render ms="+ms+" working MB="+p.WorkingSet64/1048576+" private MB="+p.PrivateMemorySize64/1048576);
        Snap(probe+".png");
#if CHECKUI
        Exercise();
#endif
        if(db.Count()>0){
            foreach(var v in new[]{"表格","看板","日历","关系树"}){view=v;Refresh();UpdateLayout();}
            view="列表";Go("已经结束");UpdateLayout();Snap(probe+"-detail.png");
            db.Pref("theme","dark");Rebuild();UpdateLayout();Snap(probe+"-dark.png");
            db.Pref("theme","light");Width=1030;Height=650;Rebuild();UpdateLayout();Snap(probe+"-small.png");
        }
        Close();
    }
    void Snap(string path,Window target=null){
        var x=(FrameworkElement)(target??this).Content;x.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)x.ActualWidth,(int)x.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(x);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(path))enc.Save(f);
    }
#endif
    void Rebuild(){
        Theme();var root=G("202 *");root.Background=C(Ground);Content=root;
        side=Put(root,G("*","Auto * Auto"));side.Background=C(Side);
        body=Put(root,G("*","Auto Auto *"),1);body.Margin=M(24,20,24,20);
        top=Put(body,G("* Auto Auto"));work=Put(body,G(),0,2);
        top.Background=Brushes.Transparent;
        top.MouseLeftButtonDown+=(o,e)=>{
            if(e.GetPosition(top).X>=top.ColumnDefinitions[0].ActualWidth)return;
            if(e.ClickCount==2)WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
            else if(e.LeftButton==MouseButtonState.Pressed&&WindowState==WindowState.Normal)DragMove();
            e.Handled=true;
        };
        var searchFrame=G("Auto * Auto");searchFrame.Width=242;
        Put(searchFrame,Space(I("\uE721",Muted,15),10));
        search=Put(searchFrame,Edit(query),1);search.BorderBrush=C("Transparent");search.Height=36;
        var ph=Put(searchFrame,Space(T("搜索事项、客户、进展",13,Muted),10),1);ph.IsHitTestVisible=false;ph.Visibility=query==""?Visibility.Visible:Visibility.Hidden;
        search.TextChanged+=(o,e)=>{ph.Visibility=search.Text==""?Visibility.Visible:Visibility.Hidden;typing.Stop();typing.Start();};
        Put(searchFrame,Space(IconButton("\uE711","清空搜索",()=>search.Clear()),0,0,3),2);
        Put(top,Space(Box(searchFrame,Paper,10,0,Line),0,0,12),1).VerticalAlignment=V.Center;
        var add=Put(top,Primary("新建事项",()=>EditItem(null),"\uE710"),2);add.ToolTip="Ctrl + N";add.VerticalAlignment=V.Center;
        toast=T("",14,"White",true);toast.IsHitTestVisible=false;toast.Background=C("Transparent");toast.Padding=new Thickness(18,10,18,10);toast.Visibility=Visibility.Collapsed;toast.HorizontalAlignment=H.Center;toast.VerticalAlignment=V.Bottom;
        var flash=Box(toast,"#F2253043",11);flash.HorizontalAlignment=H.Center;flash.VerticalAlignment=V.Bottom;flash.IsHitTestVisible=false;Put(root,Space(flash,0,0,0,24),0,0,2);
        Refresh();
    }
    void Go(string dest,string cat="",int id=0){
        previous=null;ResetFilters();section=dest;category=cat;filter=query="";search.Text="";typing.Stop();page=0;current=id;
        if(id!=0||dest=="回收站"||dest=="已经结束"||dest=="全部事项")view="列表";
        Refresh();
    }
    void Jump(int id){
        var item=db.Read(id);if(item==null)return;
        string dest=section,cat=category,v=view,q=query,prio=filter,f=fromDate,t=toDate,st=filterStatus,cl=clientFilter;
        int old=current,p=page;
        Go(item.Trash?"回收站":"全部事项","",id);
        previous=()=>{previous=null;section=dest;category=cat;view=v;query=q;search.Text=q;typing.Stop();filter=prio;fromDate=f;toDate=t;filterStatus=st;clientFilter=cl;current=old;page=p;Refresh();};
        if(details!=null)Detail();
    }
    string Where(){
        string w="trash=0";
        if(section=="回收站")w="trash=1";
        else if(query!="")w+=" and "+Store.Match(query);
        else if(section=="工作台")w=Store.Pending;
        else if(section=="今日跟进")w=Store.TodayFilter;
        else if(section=="已逾期")w=Store.Late;
        else if(section=="久未更新")w=Store.Stale;
        else if(section=="分类")w+=" and category="+Store.Quote(category);
        else if(section=="已经结束")w=Store.Archive;
        else if(Store.States.Contains(section))w+=" and state="+Store.Quote(section);
        if(section=="回收站"&&query!="")w+=" and "+Store.Match(query);
        if(filterStatus!="")w+=" and state="+Store.Quote(filterStatus);
        if(clientFilter!="")w+=" and instr(lower(client),lower("+Store.Quote(clientFilter)+"))>0";
        if(fromDate!="")w+=" and updated>="+Store.Quote(fromDate);
        if(toDate!="")w+=" and updated<>'' and updated<="+Store.Quote(toDate+" 23:59:59");
        if(filter!="")w+=" and priority="+Store.Quote(filter);
        return w;
    }
    string OrderBy(){return sort=="优先级"?Store.Order:sort=="临近日期"?"min(coalesce(nullif(due,''),'9999'),coalesce(nullif(follow,''),'9999')),id desc":sort=="新建时间"?"created desc,id desc":"updated desc,id desc";}
    void Refresh(){
        FlushDraft();
        stats.Clear();foreach(var r in db.Db.Rows("select state,count(*) from items where trash=0 group by state"))stats[r[0]]=int.Parse(r[1]);
        int total=stats.Values.Sum();stats["已经结束"]=db.Count(Store.Archive);stats["全部事项"]=total;stats["今日跟进"]=db.Count(Store.TodayFilter);stats["已逾期"]=db.Count(Store.Late);stats["久未更新"]=db.Count(Store.Stale);
        Sidebar();
        var old=top.Children.OfType<StackPanel>().FirstOrDefault();if(old!=null)top.Children.Remove(old);
        var head=query!=""?"搜索结果":section=="分类"?category:section;
        if(section=="回收站"&&query=="")head+="  ·  "+db.Count("trash=1");
        var title=T(head,27,Ink,true);title.MaxWidth=280;title.ToolTip=head;
        var h=Put(top,Stack(title,T(DateTime.Now.ToString("yyyy年M月d日  dddd",new System.Globalization.CultureInfo("zh-CN")),12,Muted)));h.HorizontalAlignment=H.Left;
        var cards=body.Children.OfType<Grid>().FirstOrDefault(x=>Grid.GetRow(x)==1);if(cards!=null)body.Children.Remove(cards);
        if(section=="工作台"&&query==""&&view=="列表")Cards();else Put(body,Space(G(),0,16),0,1);
        work.Children.Clear();details=null;
        string w=Where();int n=db.Count(w);
        string scope=section=="回收站"&&view=="列表"?w:"";
        if(trashScope!=scope||n==0){trashSelection.Clear();trashScope=scope;}
        if(n>0&&OutlineMode){OutlineView(w,n);return;}
        if(current>0&&db.Count(w+" and id="+current)==0)current=0;
        if(view=="列表"&&current!=0) {
            var pos=db.Db.One("select rn from (select id,row_number() over(order by "+OrderBy()+")-1 rn from items where "+w+") where id=?",current);
            if(pos!="")page=int.Parse(pos)/Size;
        }
        if(page*Size>=n)page=0;
        if(view=="列表"&&n>0)ListView(w,n);
        else{
            var all=G("*","Auto *");Put(work,Box(all,Paper,16,0,Line));
            Put(all,Tools(n,false));if(n==0)Put(all,Empty(total==0&&section!="回收站"),0,1);else Put(all,OtherView(w,n),0,1);
        }
    }
    int Count(string k){return stats.ContainsKey(k)?stats[k]:0;}
    static readonly Lazy<BitmapSource> BrandMark=new Lazy<BitmapSource>(()=>{
        using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("brand.ico")){
            var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            var frame=decoder.Frames.OrderByDescending(f=>f.PixelWidth).First();
            frame.Freeze();
            return frame;
        }
    });
    void Sidebar(){
        side.Children.Clear();
        var logo=new Image{Source=BrandMark.Value,Width=36,Height=36};
        RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
        Put(side,Space(Row(logo,Space(Stack(T("拾序",19,Ink,true),T("Threadmark",11,Muted,true)),10)),22,24,12,20));
        var nav=Stack();
        Action<string,string,int,string> item=(name,icon,n,cat)=>{
            bool on=query==""&&(cat==""?section==name:section=="分类"&&category==cat);
            var row=G("31 * Auto");
            Put(row,I(icon,on?Blue:Muted,16)).HorizontalAlignment=H.Left;Put(row,T(name,14,on?Blue:Ink,on),1);
            if(n>0)Put(row,T(n.ToString(),12,on?Blue:Muted),2);
            var button=B(row,()=>Go(cat==""?name:"分类",cat),on?Paper:null,null,13,8);button.HorizontalContentAlignment=H.Stretch;
            nav.Children.Add(Space(button,0,1,0,1));
        };
        item("工作台","\uE80F",0,"");item("全部事项","\uE8FD",Count("全部事项"),"");item("今日跟进","\uE787",Count("今日跟进"),"");item("已逾期","\uE823",Count("已逾期"),"");item("久未更新","\uE81C",Count("久未更新"),"");
        nav.Children.Add(Space(T("事项状态",12,Muted,true),12,20,0,7));
        string[] glyphs={"\uEA3A","\uE895","\uE8BD","\uE8AB","\uE73E","\uE769","\uE711"};
        for(int j=0;j<Store.States.Length;j++)item(Store.States[j],glyphs[j],Count(Store.States[j]),"");
        var cats=db.Db.Rows("select category,count(*) from items where category<>'' and trash=0 group by category order by 2 desc");
        if(cats.Count>0)nav.Children.Add(Space(T("我的分类",12,Muted,true),12,18,0,6));
        foreach(var r in cats)item(r[0],"\uE8B7",int.Parse(r[1]),r[0]);
        Put(side,Scroll(Space(nav,12,0,12,5)),0,1);
        var foot=Stack(Space(Divider(),6,5,6,9));
        Action<string,string,Action> link=(s,ic,fn)=>{var b=B(Row(I(ic,Muted,16),Space(T(s,14),11)),fn,null,null,13,9);b.HorizontalContentAlignment=H.Left;foot.Children.Add(b);};
        link("工作回顾","\uE9D2",Report);link("回收站","\uE74D",()=>Go("回收站"));link("设置与数据","\uE713",Settings);
        Put(side,Space(foot,12,0,12,14),0,2);
    }
    void Cards(){
        var grid=G("* * * *");Space(grid,0,19,0,18);Put(body,grid,0,1);
        string[] labels={"今日跟进","处理中","等待反馈","已经结束"};
        string[] a=dark?new[]{"#253E5D","#393253","#49392A","#1F423D"}:new[]{"#E6F1FF","#F0EAFF","#FFF2D8","#DBF6EF"};
        string[] z=dark?new[]{"#2A4667","#423663","#564432","#234C45"}:new[]{"#CFE4FF","#E2D8FF","#FFE6B5","#C3EEDF"};
        for(int j=0;j<4;j++){
            var name=labels[j];var row=G("* 45*");row.ColumnDefinitions[0].Width=new GridLength(55,GridUnitType.Star);
            var left=Stack(T(name,14,Ink,true),Space(T(Count(name).ToString(),31,Ink,true),0,4));left.VerticalAlignment=V.Center;
            Put(row,left);var art=Art(j,82);art.Width=double.NaN;art.Height=double.NaN;art.MaxHeight=68;art.MaxWidth=84;Put(row,art,1);
            var b=B(row,()=>Go(name),null,null,16,10);b.HorizontalContentAlignment=H.Stretch;b.Height=102;
            var frame=Box(b,null,16);frame.Background=Grad(a[j],z[j]);Put(grid,Space(frame,j==0?0:6,0,j==3?0:6),j);
        }
    }
    FrameworkElement Empty(bool first){
        if(section=="回收站"&&!Filtered&&query==""){
            var empty=Stack(I("\uE74D",Muted,34),Space(T("回收站是空的",19,Ink,true),0,12));
            empty.HorizontalAlignment=H.Center;empty.VerticalAlignment=V.Center;return empty;
        }
        var message=Filtered?"没有符合筛选条件的事项":first?"从第一件事开始":query!=""?"没有找到匹配事项":section=="工作台"?"手头的事都处理好了":"这里还没有事项";
        var block=Stack(Art(4,124),Space(T(message,21,Ink,true),0,15,0,8),T(first?"只写标题就能登记，也可以导入已有的 Excel 记录。":query!=""?"换个关键词，或清除筛选条件。":"换个视图查看，或登记一件新事。",14,Muted));
        var actions=Row(Primary(Filtered?"清除筛选":first?"新建事项":"查看全部",()=>{if(Filtered){ResetFilters();Refresh();}else if(first)EditItem(null);else Go("全部事项");},first?"\uE710":null));
        if(first)actions.Children.Add(Space(B("从 Excel 导入",Import,Wash,Blue,15,10),10));
        block.Children.Add(Space(actions,0,22));foreach(FrameworkElement el in block.Children)el.HorizontalAlignment=H.Center;
        block.HorizontalAlignment=H.Center;block.VerticalAlignment=V.Center;return block;
    }
}
}
