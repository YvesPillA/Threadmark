using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Shixu {
partial class Desk {
    Action<Window> runDialog;
    Exception testError;
    static IEnumerable<T> Desc<T>(DependencyObject x) where T:DependencyObject{
        for(int n=0;n<VisualTreeHelper.GetChildrenCount(x);n++){
            var ch=VisualTreeHelper.GetChild(x,n);if(ch is T)yield return (T)ch;
            foreach(var y in Desc<T>(ch))yield return y;
        }
    }
    static Button Find(DependencyObject w,string name){return Desc<Button>(w).First(b=>(b.Content as string)==name||Desc<TextBlock>(b).Any(t=>t.Text==name));}
    void Click(DependencyObject w,string name){Find(w,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    void TestDialog(Window w){
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-18000;w.Top=-18000;
        w.ContentRendered+=(o,e)=>Dispatcher.BeginInvoke(new Action(()=>{
            try{if(runDialog!=null)runDialog(w);}
            catch(Exception ex){testError=ex;}
            finally{if(w.IsVisible)w.Close();}
        }),DispatcherPriority.ApplicationIdle);
    }
    void CheckTest(bool ok,string name){if(testError!=null)throw testError;if(!ok)throw new Exception("test failed "+name);File.AppendAllText(probe+".txt","\nOK "+name);}
    void Exercise(){
        int n=db.Count();
        if(n==0){
            db.Save(new Item{Title="预订下周出差的车票",Category="个人",State="待处理",Priority="重要",Due=Store.Today},"下午确认出发时间，预留换乘时间。");
            db.Save(new Item{Title="整理本月费用报销",Category="工作",State="已经结束"},"已提交报销单和发票。");
            db.Save(new Item{Title="更新共享文件夹里的培训资料",Category="工作",Tags="培训",State="处理中"},"已整理文档，正在核对最新版的截图。");
            db.Save(new Item{Title="跟进样品寄送进度",Client="物流组",Category="工作",State="处理中",Follow=DateTime.Today.AddDays(1).ToString("yyyy-MM-dd")},"快递已揽收，明天确认签收情况。");
            db.Save(new Item{Title="安排周五的客户回访",Client="服务组",Category="工作",State="处理中",Follow=Store.Today},"已收集上次反馈，待确认回访名单。");
            n=db.Count();
        }
        runDialog=w=>{
            var fields=Desc<TextBox>(w).Where(x=>x.GetType()==typeof(TextBox)).ToList();
            fields[0].Text="整理冬季项目交付清单";fields[1].Text="核实最后一批样品的到货情况，和团队确认交接时间。";
            fields[2].Text="项目组";fields[3].Text="工作";w.UpdateLayout();Snap(probe+"-editor.png",w);Click(w,"创建事项");
        };
        EditItem(null);CheckTest(db.Count()==n+1,"create via form");int id=current;
        UpdateLayout();var draft=Desc<TextBox>(details).Last(x=>!x.IsReadOnly);draft.Text="已核对到货清单，等待确认交接日期。";Click(details,"添加进展");
        CheckTest(db.Read(id).History.Count==2,"submit progress");
        runDialog=w=>Click(w,"取消");UpdateLayout();Click(details,"创建后续");CheckTest(db.Count()==n+1&&db.Read(id).State=="处理中","cancel follow");
        runDialog=w=>{Desc<TextBox>(w).First().Text="和项目组确认交接时间";Click(w,"保存并关联");};
        UpdateLayout();Click(details,"创建后续");CheckTest(db.Count()==n+2&&db.Read(id).State=="有后续"&&db.Read(current).Parent==id,"create linked follow");
        var child=db.Read(current);child.Follow=Store.Today;child.State="等待反馈";db.Save(child,"已发送交接时间建议，明天上午再次确认。");
        Go("工作台","",child.Id);toast.Visibility=Visibility.Collapsed;UpdateLayout();Snap(probe+"-demo.png");
        runDialog=w=>Snap(probe+"-tree.png",w);TreeDialog(id);
        runDialog=w=>Snap(probe+"-settings.png",w);Settings();
        runDialog=w=>Snap(probe+"-report.png",w);Report();
        runDialog=w=>{Click(w,"3 天后");Click(w,"保存");};Snooze(child);
        CheckTest(db.Read(child.Id).Follow==DateTime.Today.AddDays(3).ToString("yyyy-MM-dd"),"reminder dialog");
        Go("全部事项","",child.Id);UpdateLayout();Click(details,"结束事项");CheckTest(db.Read(child.Id).State=="已经结束","finish follow");
        Undo();CheckTest(db.Read(child.Id).State=="等待反馈","undo via UI");
        runDialog=w=>{Desc<TextBox>(w).First().Text="项目组";Click(w,"应用筛选");};FilterDialog();
        CheckTest(db.Count(Where())==2,"client filter");
        Jump(id);previous();CheckTest(Filtered&&db.Count(Where())==2,"back preserves filter");
        var item=db.Read(id);item.State="处理中";db.Save(item);
        item=db.Read(child.Id);item.Trash=true;db.Save(item);CheckTest(db.Read(child.Id).Trash,"recycle");
        item=db.Read(child.Id);item.Trash=false;db.Save(item);CheckTest(!db.Read(child.Id).Trash,"recover");
        db.Pref("bridge","on");Go("全部事项");UpdateLayout();
    }
}
}
