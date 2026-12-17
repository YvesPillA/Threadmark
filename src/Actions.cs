using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Diagnostics;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace Shixu {
partial class Desk {
    DispatcherTimer draftTimer;
    Dictionary<string,string> drafts=new Dictionary<string,string>();
    void QueueDraft(string key,string text){
        if(draftTimer==null)draftTimer=Timer(420,FlushDraft);
        drafts[key]=text;draftTimer.Stop();draftTimer.Start();
    }
    void FlushDraft(){
        if(draftTimer!=null)draftTimer.Stop();
        foreach(var r in drafts)db.Pref(r.Key,r.Value);drafts.Clear();
    }
    void DeleteSelection(){
        var ids=trashSelection.ToArray();
        if(ids.Length==0)return;
        string text="将永久删除选中的 "+ids.Length+" 件事项及其进展、图片、附件和草稿，无法撤销。未选中的事项会保留，若其上级被删除，恢复后将成为独立事项。";
        if(!Confirm(this,"删除所选事项？",text,"确认删除"))return;
        FlushDraft();int removed=db.PurgeSelected(ids);
        trashSelection.Clear();previous=null;current=0;Refresh();
        Info("已永久删除 "+removed+" 件事项");
    }
    void DeleteTrash(Item selected){
        bool all=selected==null;
        int count=all?db.Count("trash=1"):1;
        if(count==0)return;
        string title=all?"清空回收站？":"永久删除此事项？";
        string text;
        if(all){
            text="将永久删除回收站中的全部 "+count+" 件事项。";
            if(query!=""||Filtered)text+="包括当前搜索或筛选未显示的事项。";
        }else{
            string name=selected.Title;
            text="将永久删除「"+(name.Length>64?name.Substring(0,64)+"…":name)+"」。";
            if(db.Count("trash=1 and parent="+selected.Id)>0)
                text+="回收站中的后续将保留，恢复后成为独立事项。";
        }
        if(!Confirm(this,title,text+"相关进展、图片、附件和草稿也将删除，无法撤销。",all?"确认清空":"确认删除"))return;
        FlushDraft();
        int removed=db.PurgeTrash(all?(int?)null:selected.Id);
        if(all)trashSelection.Clear();else trashSelection.Remove(selected.Id);
        previous=null;current=0;
        if(all)Go("回收站");else Refresh();
        if(removed==0){Info("没有可删除的事项");return;}
        if(all&&!db.CompactTrash()){Info("已清空回收站，数据库空间将在后续写入时复用");return;}
        Info(all?"回收站已清空，共删除 "+removed+" 件事项":"已永久删除该事项");
    }
    void Undo(){
        if(db.Undo==null){Info("暂时没有可以撤销的操作");return;}
        var act=db.Undo;act();db.Undo=null;Refresh();Info("已撤销上一步操作");
    }
    Window Popup(string title,int width=570){
        var win=new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=width,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,MaxHeight=860,
            ShowInTaskbar=false,Background=C(Paper),Foreground=C(Ink),FontFamily=FontFamily,FontSize=14,UseLayoutRounding=true};
        System.Windows.Media.TextOptions.SetTextFormattingMode(win,System.Windows.Media.TextFormattingMode.Display);
        win.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape){win.Close();e.Handled=true;}};
        return win;
    }
    void Show(Window win,FrameworkElement body,params UIElement[] buttons){
        var g=G("*","Auto * Auto");g.Background=C(Paper);Put(g,Space(T(win.Title,22,Ink,true),24,19,24,8));
        var s=Scroll(Space(body,24,0,24,17));Put(g,s,0,1);
        if(placement!=null)new WindowPlacement(win,s);
        else s.MaxHeight=win.MaxHeight-177;
        var foot=Row(buttons);foot.HorizontalAlignment=H.Right;
        foreach(FrameworkElement b in buttons)b.Margin=M(9);
        Put(g,Stack(Divider(),Space(foot,15,13,23,15)),0,2);win.Content=g;
        #if CHECKUI
        if(displayTest){DisplayDialog(win);return;}else if(test){TestDialog(win);return;}
#endif
        win.ShowDialog();
    }
    FrameworkElement Field(string name,FrameworkElement x){return Stack(Space(T(name,13,Muted,true),0,12,0,6),x);}
    Grid Pair(FrameworkElement a,FrameworkElement b){var g=G("* 14 *");Put(g,a);Put(g,b,2);return g;}
    void EditItem(Item original,Item parent=null){
        bool create=original==null;
        var i=create?new Item():db.Read(original.Id);
        if(parent!=null){i.Client=parent.Client;i.Category=parent.Category;i.Tags=parent.Tags;}
        string draftKey=parent!=null?"child-"+parent.Id:create?"new":"edit-"+i.Id;
        var saved=db.Pref(draftKey);
        if(saved!=""){
            var old=Store.Json.Deserialize<Item>(saved);
            if(create||old.Updated==i.Updated)i=old;
        }
        var win=Popup(parent!=null?"创建后续":create?"新建事项":"编辑事项",610);
        var title=Edit(i.Title);var client=Edit(i.Client);var detail=Edit(i.Detail,3);var notes=Edit(i.Notes,2);
        var cat=Edit(i.Category);var tags=Edit(i.Tags);var follow=DateField(i.Follow);var due=DateField(i.Due);
        var state=Choice(i.State,Store.States.Where(x=>x!="有后续"||i.State=="有后续").ToArray(),s=>i.State=s);
        var priority=Choice(i.Priority,Store.Priorities,s=>i.Priority=s);
        var form=Stack();
        if(parent!=null)form.Children.Add(Box(T("来自  "+parent.Title+"\n有未完成的分支时，上级事项将自动标为「有后续」。",13,Blue,false,true),Wash,9,12));
        if(saved!=""||db.HasDraft(draftKey))form.Children.Add(Space(T("已恢复上次未提交的草稿",12,Muted),0,7));
        form.Children.Add(Field("标题  *",title));if(db.HasChildren(i.Id)){state.IsEnabled=false;state.Content=i.State+" · 根据后续自动更新";}
        form.Children.Add(Pair(Field("状态",state),Field("优先级",priority)));
        form.Children.Add(PictureField(win,"详细情况",detail,draftKey,"detail",i.Id));form.Children.Add(Pair(Field("客户 / 联系人",client),Field("分类",cat)));
        form.Children.Add(Pair(Field("下次跟进",follow),Field("截止日期",due)));
        form.Children.Add(Field("标签  ·  多个标签用空格分隔",tags));form.Children.Add(PictureField(win,"备注",notes,draftKey,"notes",i.Id));
        Action read=()=>{
            i.Title=title.Text.Trim();i.Detail=detail.Text.Trim();i.Client=client.Text.Trim();i.Notes=notes.Text.Trim();i.Category=cat.Text.Trim();i.Tags=tags.Text.Trim();
            i.Follow=DateValue(follow);i.Due=DateValue(due);
        };
        bool committed=false;
        Action save=()=>{
            read();if(i.Title==""){title.Focus();title.BorderBrush=C(Red);return;}
            if(!create&&!db.HasDraft(draftKey)&&Store.Json.Serialize(i)==Store.Json.Serialize(original)){committed=true;win.Close();return;}
            db.Save(i,"",parent==null?0:parent.Id,draftKey);committed=true;win.Close();
            if(create||db.Count(Where()+" and id="+i.Id)==0)Jump(i.Id);else Refresh();
            Info(parent!=null?"已创建后续并关联原事项":create?"已登记事项":"已保存修改");
        };
        var cancel=B("取消",()=>{db.ClearPhotos(draftKey);committed=true;win.Close();},Faint);
        string prior=Store.Json.Serialize(i);
        var draft=Timer(1200,()=>{read();var data=Store.Json.Serialize(i);if(data!=prior){db.Pref(draftKey,data);prior=data;}});
        win.Loaded+=(o,e)=>{if(!test){title.Focus();title.SelectAll();}draft.Start();};
        win.Closing+=(o,e)=>{draft.Stop();read();db.Pref(draftKey,committed||(!create&&Store.Json.Serialize(original)==Store.Json.Serialize(i))||(create&&i.Title==""&&i.Detail==""&&i.Notes==""&&i.Client==""&&i.Tags==""&&i.Category=="")?"":Store.Json.Serialize(i));};
        win.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control&&!notes.IsKeyboardFocused&&!detail.IsKeyboardFocused&&TryPicturePaste(detail)){e.Handled=true;return;}if(e.Key==Key.Enter&&(Keyboard.Modifiers==ModifierKeys.Control||(title.IsKeyboardFocused&&Keyboard.Modifiers==ModifierKeys.None&&!e.ImeProcessedKey.Equals(Key.ImeProcessed)))){e.Handled=true;Safe(save);}};
        Show(win,form,cancel,Primary(parent!=null?"保存并关联":create?"创建事项":"保存修改",save));
    }
    void Change(Item i,string state){
        if(state=="有后续"){EditItem(null,i);return;}if(i.State==state)return;
        var fresh=db.Read(i.Id);fresh.State=state;db.Save(fresh);Refresh();Info("已改为「"+state+"」 · Ctrl + Z 可撤销");
    }
    void FilterDialog(){
        string status=filterStatus==""?"全部状态":filterStatus,prio=filter==""?"全部优先级":filter;
        var win=Popup("筛选事项",500);var client=Edit(clientFilter);
        var begin=DateField(fromDate);var end=DateField(toDate);
        var state=Choice(status,new[]{"全部状态"}.Concat(Store.States).ToArray(),s=>status=s);
        var priority=Choice(prio,new[]{"全部优先级"}.Concat(Store.Priorities).ToArray(),s=>prio=s);
        var form=Stack(T("在当前列表内筛选，留空的条件不限。",13,Muted),Field("客户 / 联系人",client),Pair(Field("状态",state),Field("优先级",priority)),Pair(Field("更新日期从",begin),Field("到",end)));
        Show(win,form,B("清除筛选",()=>{ResetFilters();page=current=0;win.Close();Refresh();},Faint),B("取消",win.Close,Faint),Primary("应用筛选",()=>{
            if(begin.SelectedDate>end.SelectedDate)throw new Exception("开始日期不能晚于结束日期。");
            fromDate=DateValue(begin);toDate=DateValue(end);filterStatus=status=="全部状态"?"":status;
            filter=prio=="全部优先级"?"":prio;clientFilter=client.Text.Trim();page=current=0;win.Close();Refresh();
        }));
    }
    void Snooze(Item i){
        var w=Popup("设置跟进提醒",450);var d=DateField(i.Follow);
        var shortcuts=Row();
        foreach(int offset in new[]{0,1,3,7}){
            int n=offset;shortcuts.Children.Add(Space(B(n==0?"今天":n==1?"明天":n+" 天后",()=>d.SelectedDate=DateTime.Today.AddDays(n),Wash,Blue),0,0,7));
        }
        Show(w,Stack(Space(T(i.Title,14,Muted,false,true),0,2,0,16),shortcuts,Field("跟进日期",d),Space(T("到期后会显示在「今日跟进」，并在打开软件时提醒。",13,Muted,false,true),0,12)),
            B("清除日期",()=>d.SelectedDate=null,Faint),B("取消",w.Close,Faint),Primary("保存",()=>{var f=db.Read(i.Id);f.Follow=DateValue(d);db.Save(f);w.Close();Refresh();}));
    }
    void PickFiles(int id){var d=new OpenFileDialog{Title="添加附件",Multiselect=true};if(d.ShowDialog(this)==true)AddFiles(id,d.FileNames);}
    void AddFiles(int id,string[] names){db.AddFiles(id,names);Refresh();Info("已保存 "+names.Length+" 个附件");}
    void SaveFile(int id,string name){
        var d=new SaveFileDialog{FileName=Path.GetFileName(name),Title="另存附件"};if(d.ShowDialog(this)==true)File.WriteAllBytes(d.FileName,db.Db.Blob(id));
    }
    void DayDialog(string key,string condition){
        var w=Popup(key+" 的安排",550);var list=Stack();
        foreach(var r in db.List(condition,OrderBy(),-1)){
            int id=int.Parse(r[0]);var b=B(T((r[7]==key?"跟进  ":"截止  ")+r[1],14,Blue,false,true),()=>{w.Close();Jump(id);},Wash);b.HorizontalContentAlignment=H.Left;list.Children.Add(Space(b,0,5));}
        Show(w,list,B("关闭",w.Close,Faint));
    }
    void Remind(){
        int n=db.Count(Store.TodayFilter);if(n==0||db.Pref("alert")=="off")return;
        Info("有 "+n+" 件事项到期或需要跟进，请查看「今日跟进」");
    }
    static string BackupDir{get{return Path.Combine(Store.Home,"每日备份");}}
    bool copying;
    string backupDay="";
    void AutoBackup(){
        if(test||copying||backupDay==Store.Today||db.Db.One("select 1 from items limit 1")=="")return;
        string date=Store.Today,dest=Path.Combine(BackupDir,date+".db");
        if(File.Exists(dest)){backupDay=date;return;}
        copying=true;
        System.Threading.Tasks.Task.Run(()=>{
            Directory.CreateDirectory(BackupDir);
            string tmp=dest+".tmp";
            if(File.Exists(tmp))File.Delete(tmp);
            using(var copy=new Store(Store.DefaultFile,true))copy.Backup(tmp);
            File.Move(tmp,dest);
            foreach(var path in Directory.GetFiles(BackupDir,"????-??-??.db").OrderByDescending(s=>s).Skip(7))File.Delete(path);
        }).ContinueWith(task=>{
            copying=false;
            if(task.IsFaulted){Info("每日备份失败，请检查磁盘空间或手动备份。");System.Diagnostics.Debug.WriteLine(task.Exception);}
            else backupDay=date;
        },System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
    }
    void Import(){
        var dlg=new OpenFileDialog{Title="选择 Excel 记录",Filter="Excel 工作簿|*.xlsx"};
        if(dlg.ShowDialog(this)!=true)return;string path=dlg.FileName;
        List<Item> a;
        try{Mouse.OverrideCursor=Cursors.Wait;a=Excel.Load(path);}finally{Mouse.OverrideCursor=null;}
        var win=Popup("确认导入",630);
        var panel=Stack(Space(T(Path.GetFileName(path),14,Muted),0,0,0,14),T(a.Count+" 件事项  ·  "+a.Sum(i=>i.Images.Count)+" 张图片",19,Ink,true),
            Space(T(String.Join("    ",a.GroupBy(i=>i.State).Select(g=>g.Key+" "+g.Count())),14,Blue,false,true),0,8,0,16),
            Box(T("同名事项分别保留，重复导入的原始行会跳过。「在搞」「持续」归入处理中，持续另加标签。空状态归入待处理。未注明的日期留空。",13,Muted,false,true),Faint,10,13));
        panel.Children.Add(Label("待导入记录"));
        foreach(var i in a.Take(100)){var g=G("* Auto");Put(g,T(i.Title,14));Put(g,Badge(i.State),1);panel.Children.Add(Space(g,0,4,0,4));}
        if(a.Count>100)panel.Children.Add(T("仅预览前 100 条",13,Muted));
        Show(win,panel,B("取消",win.Close,Faint),Primary("确认导入",()=>{
            if(db.Count("1=1")>0)SafetyCopy();
            int n=db.Import(a);win.Close();Go("工作台");AutoBackup();Info("已导入 "+n+" 条，跳过 "+(a.Count-n)+" 条重复记录");
        }));
    }
    void SafetyCopy(){
        Directory.CreateDirectory(BackupDir);db.Backup(Path.Combine(BackupDir,"操作前-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".db"));
    }
    void Export(){
        var d=new SaveFileDialog{FileName="拾序事项-"+Store.Today+".xlsx",Filter="Excel 工作簿|*.xlsx"};
        if(d.ShowDialog(this)==true){Excel.Export(db,d.FileName);Info("已导出事项和进展，附件请使用完整备份");}
    }
    void Restore(){
        var d=new OpenFileDialog{Title="选择拾序数据库备份",Filter="拾序备份|*.db",InitialDirectory=BackupDir};
        if(d.ShowDialog(this)!=true)return;
        if(String.Equals(d.FileName,Store.DefaultFile,StringComparison.OrdinalIgnoreCase))throw new Exception("请选择备份副本。");
        int n;
        using(var src=new Store(d.FileName,true)){
            if(src.Db.One("pragma integrity_check")!="ok"||!new[]{"1","2"}.Contains(src.Db.One("pragma user_version")))throw new Exception("备份无效或版本不兼容。");
            n=src.Count();src.Db.One("select count(*) from files");src.Pref("theme");
        }
        if(!Confirm(this,"恢复备份","将恢复 "+n+" 件事项。现有数据会先自动备份，再整体替换。","恢复"))return;
        FlushDraft();SafetyCopy();
        db.RestoreFrom(d.FileName);
        db.Undo=null;ResetFilters();previous=null;section="工作台";view="列表";current=page=0;filter=query="";Rebuild();Info("已恢复备份");
    }
    void Settings(){
        var win=Popup("设置与数据",570);var form=Stack();
        Action<string,string,Action> option=(name,hint,fn)=>{
            var grid=G("* Auto");Put(grid,Stack(T(name.Split('·')[0].Trim(),15,Ink,true),Space(T(hint,12,Muted,false,true),0,4,12)));
            bool toggle=name.Contains("· 已"),on=name.EndsWith("已开");
            if(toggle)Put(grid,SwitchMark(on),1);
            else Put(grid,I("\uE76C",Muted,13),1);
            var b=B(grid,()=>{
                if(toggle&&!name.StartsWith("深色外观")){
                    fn();on=!on;grid.Children.RemoveAt(1);Put(grid,SwitchMark(on),1);
                }else{win.Close();fn();}
            },Faint,null,13,11);b.HorizontalContentAlignment=H.Stretch;form.Children.Add(Space(b,0,5));};
        form.Children.Add(UpdatePanel(win));
        option("深色外观 · "+(dark?"已开":"已关"),"外观偏好仅保存在此电脑",()=>{db.Pref("theme",dark?"light":"dark");Rebuild();});
        option("启动提醒 · "+(db.Pref("alert")=="off"?"已关":"已开"),"打开软件或跨天时提示到期事项",()=>{db.Pref("alert",db.Pref("alert")=="off"?"on":"off");Info("已更新提醒设置");});
        option("AI 只读接口 · "+(db.Pref("bridge")=="on"?"已开":"已关"),"允许本机 MCP 客户端读取事项和进展，附件内容、草稿及回收站除外",()=>{db.Pref("bridge",db.Pref("bridge")=="on"?"off":"on");Info(db.Pref("bridge")=="on"?"已开启只读接口，需另行连接客户端":"已关闭 AI 接口");});
        option("从 Excel 导入","预览第一张工作表的事项、进展与嵌入图片",Import);
        option("导出 Excel","导出非回收站事项、历史进展和关联编号，不含附件",Export);
        option("完整备份","包含事项、附件、回收站和设置",()=>{var d=new SaveFileDialog{FileName="拾序-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".db",Filter="拾序备份|*.db"};if(d.ShowDialog(this)==true){db.Backup(d.FileName);Info("备份已保存");}});
        option("恢复备份","替换前自动保留当前数据库副本",Restore);
        option("打开数据目录","每日保留一份快照，滚动保留最近 7 份",()=>Process.Start("explorer.exe","\""+Store.Home+"\""));
        option("撤销上一步","Ctrl + Z · 支持最近一次事项操作",Undo);
        form.Children.Add(Space(T("Ctrl + Shift + Home 将窗口移回鼠标所在屏幕",12,Muted),0,17));
        Show(win,form,B("完成",win.Close,Wash,Blue));
    }
    void Report(){
        var win=Popup("工作回顾",660);var text=Edit("",15);text.IsReadOnly=true;
        Action<int> render=days=>{
            string start=DateTime.Today.AddDays(1-days).ToString("yyyy-MM-dd");
            var lines=new List<string>{"工作回顾    "+start+" 至 "+Store.Today,""};
            foreach(var group in new[]{new[]{"期间完成","trash=0 and state='已经结束' and ended>='"+start+"'"},new[]{"期间推进",Store.Pending+" and updated>='"+start+"'"},new[]{"待跟进或已逾期",Store.TodayFilter},new[]{"超过 7 天未更新（含日期缺失）",Store.Stale}}){
                var a=db.List(group[1],"updated desc,id desc",100);lines.Add(group[0]+"（"+db.Count(group[1])+"）");
                foreach(var r in a)lines.Add("• "+r[1]+(r[3]==""?"":" · "+r[3])+(r[11]==""?"":"\n   "+r[11].Replace("\n"," ")));
                if(a.Count==100)lines.Add("每组最多展示 100 件，完整数据请导出 Excel。");lines.Add("");
            }text.Text=String.Join("\r\n",lines);text.ScrollToHome();
        };
        render(7);var bar=Row();foreach(int n in new[]{1,7,30}){int days=n;bar.Children.Add(Space(B(n==1?"今天":"近 "+n+" 天",()=>render(days),Wash,Blue),0,0,7));}
        Show(win,Stack(Space(bar,0,5,0,12),text,Space(T("根据本地记录汇总，未注明结束日期的旧记录不计入期间完成。",12,Muted,false,true),0,9)),B("关闭",win.Close,Faint),Primary("复制回顾",()=>{Clipboard.SetText(text.Text);win.Close();Info("已复制工作回顾");}));
    }
}
}
