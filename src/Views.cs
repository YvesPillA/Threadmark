using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace Shixu {
partial class Desk{
    DateTime month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
    FrameworkElement Tools(int n,bool compact){
        var grid=G("* Auto");var left=Row(T(compact?(section=="工作台"&&query==""?"待推进":"事项"):"事项",16,Ink,true),Space(T(n.ToString(),14,Muted),7));
        if(section=="回收站"){
            var clear=B("清空回收站",()=>DeleteTrash(null),Faint,Red,10,6);
            clearBin=clear;clear.IsEnabled=db.Count("trash=1")>0&&trashSelection.Count==0;
            left=Row(clear);if(!compact)left.Children.Add(Space(T(n.ToString(),13,Muted),6));
        }
        Put(grid,left);
        Button modes=null,sorter=null,filters=null;
        string[] views=section=="回收站"?new[]{"列表","表格","看板","日历"}:new[]{"列表","表格","看板","日历","关系树"};
        modes=B(Row(I("\uE8FD",Blue,14),Space(T(view,13,Blue),6),Space(I("\uE70D",Blue,10),6)),()=>Menu(modes,views,v=>{view=v;page=0;Refresh();},view),Wash,Blue,9,7);
        sorter=IconButton("\uE8CB","排序 · "+sort,()=>Menu(sorter,new[]{"最近更新","新建时间","优先级","临近日期"},s=>{sort=s;current=page=0;Refresh();},sort));
        filters=IconButton("\uE71C","按客户、状态、优先级及更新日期筛选",FilterDialog);
        if(Filtered){filters.Background=C(Wash);filters.Content=T("已筛选",12,Blue);}
        var buttons=Row();
        if(!compact)foreach(var v in views){var val=v;buttons.Children.Add(B(v,()=>{view=val;page=0;Refresh();},v==view?Wash:null,v==view?Blue:Muted,12,6));}
        else buttons.Children.Add(modes);
        buttons.Children.Add(Space(sorter,3));buttons.Children.Add(filters);
        Put(grid,buttons,1);return Space(grid,16,11,10,11);
    }
    string When(string[] r){
        if(r[2]=="已经结束"||r[2]=="已取消"||r[2]=="有后续")return "";
        if(r[6]!=""&&String.Compare(r[6],Store.Today)<0)return "已逾期";
        if(r[7]!="")return r[7]==Store.Today?"今天跟进":r[7].Substring(5)+" 跟进";
        return r[6]==""?"":r[6].Substring(5)+" 截止";
    }
    FrameworkElement Pager(int n){
        var p=Row(B("上一页",()=>{page--;current=0;Refresh();},null,Blue),T((page+1)+" / "+((n+Size-1)/Size),12,Muted),B("下一页",()=>{page++;current=0;Refresh();},null,Blue));
        p.Children[0].IsEnabled=page>0;p.Children[2].IsEnabled=(page+1)*Size<n;p.HorizontalAlignment=H.Center;return p;
    }
    readonly HashSet<int> trashSelection=new HashSet<int>();
    string trashScope="";
    Button clearBin;
    void ListView(string w,int n){
        var grid=G("39* 14 61*");grid.ColumnDefinitions[0].MinWidth=291;Put(work,grid);
        if(section=="回收站")grid.ColumnDefinitions[0].MinWidth=308;
        var left=G("*","Auto Auto * Auto");Put(grid,Box(left,Paper,16,0,Line));
        var toolbar=Stack(Tools(n,true));Put(left,toolbar);Put(left,Divider(),0,1);
        details=G();Put(grid,Box(details,Paper,16,0,Line),2);
        var rows=db.List(w,OrderBy(),Size,page*Size);
        if(current==0)current=int.Parse(rows[0][0]);
        var items=Stack();Button chosen=null;
        var checks=new Dictionary<int,Button>();
        Action sync=null;
        if(section=="回收站"){
            var bar=G("Auto * Auto");
            var pageIds=rows.Select(r=>int.Parse(r[0])).ToArray();
            var mark=Put(bar,B("全选本页",()=>{
                bool all=pageIds.All(trashSelection.Contains);
                if(all)trashSelection.ExceptWith(pageIds);else trashSelection.UnionWith(pageIds);
                sync();
            },null,Blue,5,5));
            var reset=Put(bar,B("取消选择",()=>{trashSelection.Clear();sync();},null,Muted,4,5),1);
            var remove=Put(bar,B("删除所选",DeleteSelection,Faint,Red,8,5),2);
            sync=()=>{
                int count=trashSelection.Count;
                mark.Content=pageIds.All(trashSelection.Contains)?"取消本页":"全选本页";
                reset.Visibility=count==0?Visibility.Hidden:Visibility.Visible;
                remove.IsEnabled=count>0;remove.Content="删除所选"+(count==0?"":" ("+count+")");
                clearBin.IsEnabled=count==0;
                foreach(var pair in checks){
                    bool on=trashSelection.Contains(pair.Key);
                    var markBox=Box(on?I("\uE73E","White",12):null,on?"#176EE7":Paper,5,0,on?"#176EE7":Muted);
                    markBox.Width=markBox.Height=18;pair.Value.Content=markBox;
                    pair.Value.ToolTip=on?"取消勾选":"勾选事项";
                    System.Windows.Automation.AutomationProperties.SetItemStatus(pair.Value,on?"已选中":"未选中");
                }
            };
            toolbar.Children.Add(Space(bar,10,0,10,9));
        }
        foreach(var r in rows){
            int id=int.Parse(r[0]);var cell=G("* Auto","Auto Auto Auto");
            var title=Put(cell,T(r[1],15,Ink,true));title.ToolTip=r[1];Space(title,0,0,6);
            Put(cell,Badge(r[2]),1);
            string snippet=r[11].Replace("\n"," ").Replace("\r"," ").Trim();
            if(snippet=="")snippet=r[3]!=""?r[3]:"尚未添加进展";
            Put(cell,Space(T(snippet,13,Muted),0,6),0,1,2);
            string due=When(r);string info=String.Join("  ·  ",new[]{r[5]=="普通"?"":r[5],r[3],r[4],r[10]}.Where(v=>v!=""));
            if(info=="")info=r[9]!="0"?"后续事项":"";
            Put(cell,Space(T(info,12,r[5]=="普通"?Muted:Red),0,8,4),0,2);
            Put(cell,Space(T(due!=""?due:r[8].Length>=10?r[8].Substring(0,10):"",12,due=="已逾期"?Red:due!=""?Blue:Muted),0,8),1,2);
            Button btn=null;
            btn=B(cell,()=>{
                if(chosen!=null)chosen.Background=C("Transparent");current=id;chosen=btn;btn.Background=C(Wash);Detail();
            },id==current?Wash:null,null,13,12);btn.HorizontalContentAlignment=H.Stretch;
            if(id==current)chosen=btn;
            if(section=="回收站"){
                var row=G("32 *");
                var check=B(null,()=>{
                    if(!trashSelection.Add(id))trashSelection.Remove(id);sync();
                },null,null,4,6);
                check.VerticalAlignment=V.Center;checks[id]=check;
                System.Windows.Automation.AutomationProperties.SetName(check,"选择 "+r[1]);
                Put(row,check);Put(row,btn,1);items.Children.Add(Space(row,0,2,0,2));
            }else items.Children.Add(Space(btn,0,2,0,2));
        }
        if(sync!=null)sync();
        var sc=Put(left,Scroll(Space(items,9,5,9,7)),0,2);
        if(chosen!=null)sc.Loaded+=(o,e)=>chosen.BringIntoView();
        if(n>Size)Put(left,Pager(n),0,3);Detail();
    }
    TextBlock Label(string s){return Space(T(s,13,Muted,true),0,17,0,7);}
    TextBox CopyText(string text){
        var t=Edit(text);t.IsReadOnly=true;t.BorderBrush=C("Transparent");t.Padding=new Thickness(0);t.AcceptsReturn=true;t.TextWrapping=TextWrapping.Wrap;t.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;t.Focusable=true;t.IsReadOnlyCaretVisible=false;return t;
    }
    void Timeline(StackPanel panel,Item i,List<Entry> records){
        int amount=0;var log=Stack();panel.Children.Add(log);
        Button more=null;
        Action load=()=>{foreach(var e in records.Skip(amount).Take(25)){
            var line=G("18 *");var dot=Box(null,e.Kind=="进展"?Blue:Muted,4);dot.Width=dot.Height=7;dot.HorizontalAlignment=H.Left;dot.VerticalAlignment=V.Top;
            Put(line,Space(dot,1,6));
            string time=e.Time.Length>16?e.Time.Substring(0,16):e.Time==""?"未注明日期":e.Time;
            var entry=Stack(T(time+"   "+e.Kind,12,Muted));
            if(!String.IsNullOrEmpty(e.Text))entry.Children.Add(Space(CopyText(Store.VisibleLog(e)),0,4));
            if(!String.IsNullOrEmpty(e.MediaKey)){
                var photos=db.Photos(i.Id,e.MediaKey);
                if(photos.Count>0)entry.Children.Add(Gallery(photos,false,Detail,!i.Trash));
                else if(String.IsNullOrEmpty(e.Text))entry.Children.Add(Space(T("图片已删除",13,Muted),0,4));
            }
            Put(line,entry,1);
            log.Children.Add(Space(line,0,4,0,11));amount++;
        }more.Visibility=amount<records.Count?Visibility.Visible:Visibility.Collapsed;};
        more=B("加载较早的记录",load,Faint,Blue);load();panel.Children.Add(more);
    }
    void Detail(){
        FlushDraft();details.Children.Clear();var i=db.Read(current);if(i==null)return;
        var grid=G("*","Auto * Auto");Put(details,grid);
        var head=G("* Auto");var meta=Row(Badge(i.State));
        if(i.Priority!="普通")meta.Children.Add(Space(T(i.Priority,12,Red,true),9));
        if(previous!=null)meta.Children.Insert(0,Space(IconButton("\uE72B","返回原视图  Alt + ←",previous),0,0,5));
        Put(head,meta);
        var tools=Row();
        if(i.Trash){
            tools.Children.Add(B("永久删除",()=>DeleteTrash(i),Faint,Red,10,6));
            tools.Children.Add(Space(B("恢复事项",()=>{var restored=db.Read(i.Id);restored.Trash=false;db.Save(restored);Jump(restored.Id);},Wash,Blue,10,6),7));
        }
        else{
            Button menu=null;
            menu=IconButton("\uE712","更多操作",()=>Menu(menu,new[]{"设置跟进提醒","添加附件","查看关系树","移入回收站"},v=>{
                if(v=="移入回收站"){i.Trash=true;try{db.Save(i);}catch{i.Trash=false;throw;}current=0;Refresh();Info("已移入回收站，可按 Ctrl + Z 撤销");}
                if(v=="添加附件")PickFiles(i.Id);
                if(v=="设置跟进提醒")Snooze(i);
                if(v=="查看关系树")TreeDialog(i.Id);
            }));
            tools.Children.Add(B("编辑",()=>EditItem(i),null,Blue,9,6));tools.Children.Add(menu);
        }
        Put(head,tools,1);Put(grid,Space(head,22,13,14,0));
        var content=Stack(Space(T(i.Title,22,Ink,true,true),0,6,0,7));
        string extra=String.Join("   ·   ",new[]{i.Client,i.Category,i.Tags}.Where(v=>v!=""));
        if(extra!="")content.Children.Add(Space(T(extra,13,Blue,false,true),0,0,0,7));
        var times=new[]{i.Follow!=""?"跟进  "+i.Follow:"",i.Due!=""?"截止  "+i.Due:"",i.Ended!=""?"结束  "+i.Ended.Substring(0,10):""};
        if(times.Any(v=>v!=""))content.Children.Add(Space(T(String.Join("     ",times.Where(v=>v!="")),13,Muted,false,true),0,2,0,8));
        if(!i.Trash){
            bool derived=db.HasChildren(i.Id);
            Button status=null;
            status=B(Row(T("更改状态",13,Ink),Space(I("\uE70D",Muted,10),8)),()=>Menu(status,Store.States,s=>Change(i,s),i.State),Faint,Ink,10,8);
            var bar=new WrapPanel();status.Height=36;status.Padding=M(11,0,11);if(!derived)bar.Children.Add(Space(status,0,2,6,2));
            if(!derived&&i.State!="已经结束"&&i.State!="已取消")bar.Children.Add(Space(B("结束事项",()=>Change(i,"已经结束"),Faint,Ink,11,7),0,2,6,2));
            bar.Children.Add(Space(B("创建后续",()=>EditItem(null,i),Wash,Blue,11,7),0,2,6,2));
            if(!derived)bar.Children.Add(IconButton("\uEA8F","设置跟进提醒",()=>Snooze(i)));
            foreach(FrameworkElement control in bar.Children){control.Height=36;control.VerticalAlignment=V.Center;}
            content.Children.Add(Space(bar,0,5,0,2));
        }
        var children=db.Db.Rows("select id,title,state from items where parent=? and trash=0 order by id",i.Id);
        if(i.Parent!=0||children.Count>0){
            var g=G("* Auto");Put(g,T("关联事项",13,Muted,true));Put(g,B("查看关系树",()=>TreeDialog(i.Id),null,Blue,0,5),1);
            content.Children.Add(Space(g,0,12));
            Action<string,int,string> link=(s,id,title)=>{
                var btn=B(T(s+"   "+title,13,Blue,false,true),()=>Jump(id),Wash,null,10,7);btn.HorizontalContentAlignment=H.Left;content.Children.Add(Space(btn,0,3));};
            if(i.Parent!=0){var p=db.Read(i.Parent);if(p!=null)link("来自",p.Id,p.Title);}
            int shown=0;Button next=null;Action showLinks=null;showLinks=()=>{
                if(next!=null)content.Children.Remove(next);
                foreach(var c in children.Skip(shown).Take(8)){
                    link("后续",int.Parse(c[0]),c[1]+"  ·  "+c[2]);shown++;
                }
                if(shown<children.Count){
                    next=B("更多后续  ·  还剩 "+(children.Count-shown)+" 件",showLinks,Faint,Blue);
                    content.Children.Add(Space(next,0,4));
                }
            };
            showLinks();
        }
        if(i.Detail!=""){content.Children.Add(Label("详细情况"));content.Children.Add(CopyText(i.Detail));}
        AddGallery(content,i.Id,"detail",!i.Trash,i.Detail==""?"详情图片":null);
        if(i.Notes!=""){content.Children.Add(Label("备注"));content.Children.Add(Box(T(i.Notes,14,Ink,false,true),Faint,8,11));}
        AddGallery(content,i.Id,"notes",!i.Trash,i.Notes==""?"备注图片":null);
        var files=db.Db.Rows("select id,name,length(data) from files where owner=? and id not in (select id from photos)",i.Id);
        if(files.Count>0){
            content.Children.Add(Label("附件  ·  "+files.Count));
            var pictures=files.Where(f=>ImageFile(f[1])).ToList();
            foreach(var f in files){
                var r=f;var row=G("* Auto");int index=pictures.IndexOf(f);
                var btn=B(T(r[1]+"     "+Math.Max(1,int.Parse(r[2])/1024)+" KB",13,Blue),()=>{
                    if(index<0)SaveFile(int.Parse(r[0]),r[1]);
                    else PreviewPhotos(this,pictures,index,Detail,false);
                },Faint);
                btn.HorizontalContentAlignment=H.Stretch;btn.ToolTip=index<0?"另存附件":"预览图片";
                Put(row,btn);if(index>=0)Put(row,IconButton("\uE896","另存附件",()=>SaveFile(int.Parse(r[0]),r[1])),1);
                content.Children.Add(Space(row,0,3));
            }
        }
        content.Children.Add(Space(Divider(),0,18,0,0));
        var main=i.History.Where(Store.MainRecord).Reverse().ToList();
        var other=i.History.Where(e=>!Store.MainRecord(e)).Reverse().ToList();
        content.Children.Add(Label("处理记录  ·  "+main.Count));
        if(main.Count==0)content.Children.Add(Space(T("暂无进展或状态变更",13,Muted),0,5,0,9));
        else Timeline(content,i,main);
        if(other.Count>0){
            var rest=Stack();rest.Visibility=Visibility.Collapsed;
            Button toggle=null;
            Func<bool,StackPanel> face=open=>Row(I(open?"\uE70D":"\uE76C",Muted,11),Space(T("操作详情  ·  "+other.Count,13,Muted,true),7));
            toggle=B(face(false),()=>{
                bool open=rest.Visibility!=Visibility.Visible;
                if(open&&rest.Children.Count==0)Timeline(rest,i,other);
                rest.Visibility=open?Visibility.Visible:Visibility.Collapsed;toggle.Content=face(open);
            },Faint,Muted,10,8);
            toggle.HorizontalContentAlignment=H.Left;
            content.Children.Add(Space(toggle,0,6,0,2));content.Children.Add(Space(rest,8,9));
        }
        content.Children.Add(Space(T((i.Created==""?"":"创建于 "+i.Created+"    ·    ")+"事项编号  #"+i.Id.ToString("D4"),12,Muted),0,10,0,4));
        var scroll=Scroll(Space(content,22,0,20,15));Put(grid,scroll,0,1);
        if(i.Trash)return;
        var draft=Edit(db.Pref("draft"+i.Id),2);draft.Height=65;draft.Padding=new Thickness(10,8,10,8);
        var tray=Stack();string progressKey="draft"+i.Id;BindPhotos(draft,progressKey,"progress",tray);
        var editor=G("*","Auto Auto Auto");Put(editor,tray,0,1);Put(editor,draft);
        var hint=Put(editor,Space(T("记录进展，或粘贴图片…",14,Muted),12,9));hint.VerticalAlignment=V.Top;hint.IsHitTestVisible=false;
        hint.Visibility=draft.Text==""?Visibility.Visible:Visibility.Hidden;
        draft.TextChanged+=(o,e)=>{hint.Visibility=draft.Text==""?Visibility.Visible:Visibility.Hidden;QueueDraft("draft"+i.Id,draft.Text);};
        var bottom=G("Auto * Auto");
        Put(bottom,Row(PicturePicker(this,draft),IconButton("\uE723","添加附件",()=>PickFiles(i.Id))));
        Put(bottom,T("Ctrl + Enter",12,Muted),1);
        Action submit=()=>{if(draft.Text.Trim()==""&&!db.HasDraft(progressKey)){draft.Focus();return;}db.Save(i,draft.Text,0,progressKey);QueueDraft("draft"+i.Id,"");FlushDraft();Refresh();Info("已添加进展");};
        Put(bottom,Primary("添加进展",submit),2);Put(editor,Space(bottom,0,7),0,2);
        draft.KeyDown+=(o,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){Safe(submit);e.Handled=true;}};
        Put(grid,Stack(Divider(),Space(editor,18,12,18,13)),0,2);
        grid.AllowDrop=true;grid.PreviewDragOver+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
        grid.PreviewDrop+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Handled=true;Safe(()=>{if(!AcceptPictures(draft,e.Data))AddFiles(i.Id,(string[])e.Data.GetData(DataFormats.FileDrop));});}};
    }
    FrameworkElement OtherView(string w,int n){
        if(view=="日历")return CalendarView(w);
        if(view=="看板"){
            var lanes=Row();lanes.VerticalAlignment=V.Stretch;
            foreach(var name in Store.States){
                var condition=w+" and state="+Store.Quote(name);int count=db.Count(condition);if(count==0)continue;
                var col=G("*","Auto *");col.Width=234;
                Put(col,Space(Row(Badge(name),Space(T(count.ToString(),13,Muted),9)),10,10,0,6));
                var stack=Stack();int shown=0;Button more=null;Action load=()=>{
                    foreach(var r in db.List(condition,OrderBy(),30,shown)){
                        var id=int.Parse(r[0]);var card=Stack(T(r[1],14,Ink,true,true),Space(T((r[3]+"   "+When(r)).Trim(),12,Muted),0,8));
                        var btn=B(card,()=>Jump(id),Paper,null,12,12);btn.HorizontalContentAlignment=H.Stretch;stack.Children.Add(Space(btn,0,0,0,7));shown++;
                    }more.Visibility=shown<count?Visibility.Visible:Visibility.Collapsed;
                };more=B("加载更多",load,null,Blue);load();Put(col,Scroll(Space(Stack(stack,more),9,3,9,8)),0,1);
                lanes.Children.Add(Space(Box(col,Faint),0,0,10));
            }
            var board=new ScrollViewer{Content=lanes,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
            board.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=slim;
            return Space(board,16,0,16,14);
        }
        var grid=G("*","* Auto");var list=Stack();var data=db.List(w,OrderBy(),Size,page*Size);
        {
            Action<string[],bool> row=(cells,header)=>{
                var g=G("2.4* 1.1* 95 75 105 105");
                for(int j=1;j<cells.Length;j++)Put(g,Space(T(cells[j],13,header?Muted:j==3?StateColor(cells[j]):Ink,header),0,0,6),j-1);
                var b=B(g,()=>Jump(int.Parse(cells[0])),header?Faint:null,null,10,11);b.IsHitTestVisible=!header;b.HorizontalContentAlignment=H.Stretch;list.Children.Add(b);list.Children.Add(Divider());
            };
            row(new[]{"","事项标题","客户","状态","优先级","跟进日期","截止日期"},true);
            foreach(var r in data)row(new[]{r[0],r[1],r[3],r[2],r[5],r[7],r[6]},false);
        }
        Put(grid,Scroll(list));if(n>Size)Put(grid,Pager(n),0,1);return Space(grid,14,0,14,12);
    }
    FrameworkElement CalendarView(string w){
        var g=G("*","Auto Auto *");var bar=Row(B(I("\uE76B",Muted,14),()=>{month=month.AddMonths(-1);Refresh();},Faint),Space(T(month.ToString("yyyy 年 M 月"),17,Ink,true),14,0,14),B(I("\uE76C",Muted,14),()=>{month=month.AddMonths(1);Refresh();},Faint),Space(B("本月",()=>{month=DateTime.Today.AddDays(1-DateTime.Today.Day);Refresh();},Wash,Blue),10),Space(T("按跟进日和截止日显示",13,Muted),14));Put(g,bar);
        var header=G("* * * * * * *");for(int j=0;j<7;j++)Put(header,Space(T("周"+"一二三四五六日"[j],13,Muted),8,9,0,9),j);Put(g,header,0,1);
        var days=G("* * * * * * *","* * * * * *");var start=month.AddDays(-(((int)month.DayOfWeek+6)%7));
        for(int j=0;j<42;j++){
            var d=start.AddDays(j);string key=d.ToString("yyyy-MM-dd");
            string condition=w+" and (due='"+key+"' or follow='"+key+"')";var a=db.List(condition,OrderBy(),2);
            var cell=Stack(T(d.Day.ToString(),13,key==Store.Today?Blue:d.Month==month.Month?Ink:Muted,true));
            if(a.Count>0)cell.Children.Add(Space(T((a.Count>1?db.Count(condition)+" 件 · ":"")+a[0][1],12,Blue),0,4));
            var btn=B(cell,()=>DayDialog(key,condition),key==Store.Today?Wash:Faint,null,8,3);btn.IsEnabled=a.Count>0;btn.HorizontalContentAlignment=H.Stretch;
            if(a.Count==0){btn.IsEnabled=true;btn.IsHitTestVisible=false;btn.Focusable=false;}
            Put(days,Space(btn,2,2,2,2),j%7,j/7);
        }Put(g,days,0,2);return Space(g,16,0,16,16);
    }
}
}
