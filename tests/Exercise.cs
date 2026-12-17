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
        w.ShowActivated=false;w.ShowInTaskbar=false;
        w.Show();w.UpdateLayout();
        {
            try{if(runDialog!=null)runDialog(w);}
            catch(Exception ex){testError=ex;}
            finally{if(w.IsVisible)w.Close();}
        }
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
        var item=db.Read(child.Id);item.Trash=true;db.Save(item);CheckTest(db.Read(child.Id).Trash,"recycle");
        item=db.Read(child.Id);item.Trash=false;db.Save(item);CheckTest(!db.Read(child.Id).Trash,"recover");
        db.Pref("bridge","on");Go("全部事项");UpdateLayout();
        InspectUpdate();
    }
    System.Windows.Media.Imaging.BitmapSource TestImage(int k){
        var a=Box(Art(k,180),k==1?"#E7E0FF":k==2?"#FFF1CF":"#DAF5EA",0,20);
        a.Measure(new Size(280,200));a.Arrange(new Rect(0,0,280,200));a.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(560,400,192,192,PixelFormats.Pbgra32);
        bitmap.Render(a);bitmap.Freeze();return bitmap;
    }
    void ControlSheet(string name){
        var fields=Stack(T("更改状态",14,Muted,true),Surface(MenuRows(Store.States,"处理中",x=>{},186)));
        var priority=Stack(T("优先级",14,Muted,true),Surface(MenuRows(Store.Priorities,"普通",x=>{},202)),
            T("更多操作",14,Muted,true),Surface(MenuRows(ItemActions,"",x=>{},202)));
        var dates=Stack(T("跟进日期",14,Muted,true),Surface(DateMenu(DateField(Store.Today))));
        var g=G("218 234 338");Put(g,fields);Put(g,priority,1);Put(g,dates,2);
        var host=Box(g,Ground,0,24);host.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);
        host.Measure(new Size(838,520));host.Arrange(new Rect(0,0,838,520));host.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(838,520,96,96,PixelFormats.Pbgra32);
        bitmap.Render(host);
        var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using(var f=File.Create(probe+"-"+name+".png"))enc.Save(f);
        var heads=Desc<Button>(host).Where(x=>x.Tag is string).ToList();
        CheckTest(heads.Count==15&&heads.All(b=>b.ActualHeight==36&&b.ActualWidth>=165),"consistent flyout rows "+name);
        double drift=0;
        foreach(var b in heads){
            foreach(var block in Desc<TextBlock>(b)){
                var center=block.TranslatePoint(new Point(0,block.ActualHeight/2),b);
                drift=Math.Max(drift,Math.Abs(center.Y-b.ActualHeight/2));
            }
        }
        File.AppendAllText(probe+".txt","\nMETRIC "+name+" maxCenterOffset="+drift);
        CheckTest(drift<=1.5,"menu text and icon center "+name);
    }
    void InspectUpdate(){
        var img=TestImage(1);var drop=new DataObject();
        var imageFile=probe+"-test-image.png";File.WriteAllBytes(imageFile,Encode(TestImage(2)));
        drop.SetData(DataFormats.FileDrop,new[]{imageFile,imageFile});
        var payload=new DataObject();payload.SetData(DataFormats.Bitmap,img);
        var png=new DataObject();png.SetData("PNG",new MemoryStream(Encode(TestImage(3))));
        var root=db.Save(new Item{Title="冬季画册校对",Category="工作",Client="设计组",Detail="按章节分别记录进度，全部校对完毕后交付。"});
        var first=db.Save(new Item{Title="封面与版式",State="已经结束"},"已确认",root);
        var second=db.Save(new Item{Title="内页插图",Priority="重要"},"",root);
        var third=db.Save(new Item{Title="确认印刷样张",State="等待反馈"},"等待样张",root);
        runDialog=w=>{
            var fields=Desc<TextBox>(w).Where(t=>t.Tag is PictureInput).ToArray();
            Desc<TextBox>(w).First().Text="补充产品图";
            CheckTest(fields.Length==2&&AcceptPictures(fields[0],payload),"bitmap paste payload in follow-up detail");
            CheckTest(AcceptPictures(fields[1],drop),"two file drop payloads in notes");
            w.UpdateLayout();Snap(probe+"-picture-editor.png",w);Click(w,"保存并关联");
        };
        EditItem(null,db.Read(second));int leaf=current;
        CheckTest(db.Photos(leaf,"detail").Count==1&&db.Photos(leaf,"notes").Count==2,"detail and note image ownership");
        UpdateLayout();var draft=Desc<TextBox>(details).Last(x=>!x.IsReadOnly);
        CheckTest(AcceptPictures(draft,png)&&AcceptPictures(draft,payload),"multiple progress image payloads");
        Click(details,"添加进展");UpdateLayout();
        var e=db.Read(leaf).History.Last();var images=db.Photos(leaf,e.MediaKey);
        CheckTest(e.Text==""&&e.MediaKey!=""&&images.Count==2,"image-only progress with separate gallery");
        draft=Desc<TextBox>(details).Last(x=>!x.IsReadOnly);draft.Text="插图已替换，待复核。";AcceptPictures(draft,drop);Click(details,"添加进展");UpdateLayout();
        var last=db.Read(leaf).History.Last();
        CheckTest(last.MediaKey!=e.MediaKey&&db.Photos(leaf,last.MediaKey).Count==2,"text and pictures on another entry");
        var fid=int.Parse(images[0][0]);
        CheckTest(Decode(db.Db.Blob(fid,true)).PixelWidth==200&&Decode(db.Db.Blob(fid)).PixelWidth==560,"thumbnail and original sizes");
        runDialog=w=>{
            w.UpdateLayout();Snap(probe+"-preview.png",w);
            Action<string> press=tip=>Desc<Button>(w).First(b=>tip.Equals(b.ToolTip)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            press("下一张");w.UpdateLayout();
            CheckTest(Desc<TextBlock>(w).Any(t=>t.Text=="2 / 2"),"preview next image");
            press("上一张");press("放大");w.UpdateLayout();
            CheckTest(Desc<TextBlock>(w).Any(t=>t.Text=="1 / 2")&&Desc<TextBlock>(w).Any(t=>t.Text.Contains("120")),"preview previous and zoom");
            Click(w,"适应窗口");CheckTest(Desc<TextBlock>(w).Any(t=>t.Text.Contains("100")),"preview fit");
            Click(w,"完成");
        };
        PreviewPhotos(this,images,0,Detail,true);
        CheckTest(testError==null,"preview opens and closes");
        string backup=probe+"-backup.db";db.Backup(backup);
        using(var snap=new Store(backup,true))CheckTest(snap.Photos(leaf,e.MediaKey).Count==2&&snap.Db.Blob(fid).SequenceEqual(db.Db.Blob(fid)),"backup preserves exact bytes and slot");
        db.DeletePicture(fid);CheckTest(db.Photos(leaf,e.MediaKey).Count==1&&db.Photos(leaf,"notes").Count==2,"picture delete limited to selected image");
        db.RestoreFrom(backup);CheckTest(db.Photos(leaf,e.MediaKey).Count==2,"restore picture associations");
        runDialog=w=>{var box=Desc<TextBox>(w).First(t=>t.Tag is PictureInput);AcceptPictures(box,payload);Click(w,"取消");};
        EditItem(null);CheckTest(!db.HasDraft("new"),"cancel removes staged pictures");
        runDialog=w=>{var box=Desc<TextBox>(w).First(t=>t.Tag is PictureInput);AcceptPictures(box,payload);Desc<TextBox>(w).First().Text="图片草稿";};
        EditItem(null);
        runDialog=w=>{CheckTest(Desc<TextBox>(w).First().Text=="图片草稿"&&Desc<Image>(w).Count()==1,"new draft recovers photo and title");Click(w,"创建事项");};
        EditItem(null);int newly=current;
        CheckTest(db.Photos(newly,"detail").Count==1&&!db.HasDraft("new"),"new form commits photos");
        runDialog=w=>{
            CheckTest(Desc<Image>(w).Count()==1,"editor shows existing image");
            var box=Desc<TextBox>(w).Last(t=>t.Tag is PictureInput);AcceptPictures(box,png);Click(w,"保存修改");
        };
        EditItem(db.Read(newly));CheckTest(db.Photos(newly,"notes").Count==1,"edit appends notes photo");
        db.Undo();db.Undo=null;
        CheckTest(db.Photos(newly,"notes").Count==0&&db.Photos(newly,"detail").Count==1,"edit undo preserves original image");
        Go("全部事项","",leaf);toast.Visibility=Visibility.Collapsed;UpdateLayout();
        Snap(probe+"-outline.png");
        CheckTest(!Desc<TextBlock>(details).Any(t=>t.Text.StartsWith("操作详情"))&&ItemActions.Contains("操作详情"),"activity only in item menu");
        CheckTest(Desc<TextBox>(details).Any(t=>t.Text=="插图已替换，待复核。"&&t.FontSize==16),"larger progress body");
        runDialog=w=>{
            CheckTest(w.Title=="操作详情"&&Desc<TextBox>(w).Any(x=>x.Text=="创建事项")&&!Desc<TextBox>(w).Any(x=>x.Text=="插图已替换，待复核。"),"secondary events only in activity dialog");
            Click(w,"完成");
        };
        ItemAction(db.Read(leaf),"操作详情");
        var codes=Desc<TextBlock>(work).Where(t=>System.Text.RegularExpressions.Regex.IsMatch(t.Text,@"#\d+")).ToList();
        CheckTest(codes.Count==1&&codes[0].Text.Contains("事项编号")&&Desc<TextBlock>(details).Contains(codes[0]),"only detail footer shows code");
        var sc=Desc<ScrollViewer>(details).First(s=>s.Content is StackPanel);
        sc.ScrollToEnd();UpdateLayout();Snap(probe+"-history.png");
        Click(work,"收起");UpdateLayout();CheckTest(!Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图"),"collapse hides nested branch");
        Go("全部事项");UpdateLayout();CheckTest(!Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图"),"collapse preference persists");
        query="补充产品图";current=0;Refresh();UpdateLayout();
        CheckTest(Desc<TextBlock>(work).Any(t=>t.Text=="冬季画册校对")&&Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图"),"search reveals ancestors");
        Go("全部事项","",root);UpdateLayout();Click(work,"全部展开");UpdateLayout();
        CheckTest(Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图"),"expand all reveals nested branch");
        foreach(var theme in new[]{"light","dark"}){
            db.Pref("theme",theme);Rebuild();Go("全部事项","",leaf);UpdateLayout();Snap(probe+"-"+theme+"-tree.png");
            ControlSheet(theme+"-controls");
            var date=DateField(Store.Today);var menu=DateMenu(date);
            Action<FrameworkElement> layout=x=>{x.Measure(new Size(360,500));x.Arrange(new Rect(0,0,360,500));x.UpdateLayout();};layout(menu);
            Click(menu,"清除日期");CheckTest(!date.SelectedDate.HasValue,"clear date "+theme);
            Click(menu,"今天");CheckTest(date.SelectedDate==DateTime.Today,"today date "+theme);
            string chosen="";var options=MenuRows(Store.Priorities,"普通",v=>chosen=v,200);
            layout(options);Click(options,"紧急");CheckTest(chosen=="紧急","select priority "+theme);
            foreach(var mode in new[]{"表格","看板","日历","关系树"}){
                view=mode;Refresh();UpdateLayout();
                CheckTest(!Desc<TextBlock>(work).Any(t=>System.Text.RegularExpressions.Regex.IsMatch(t.Text,@"#\d+")),"no visible item codes "+theme+" "+mode);
                Snap(probe+"-"+theme+"-"+mode+".png");
            }
            Go("全部事项","",leaf);UpdateLayout();
            runDialog=w=>{Snap(probe+"-"+theme+"-filter.png",w);Click(w,"取消");};FilterDialog();
            runDialog=w=>Snap(probe+"-"+theme+"-prefs.png",w);Settings();
            runDialog=w=>{Snap(probe+"-"+theme+"-new.png",w);Click(w,"取消");};EditItem(null);
            CheckTest(testError==null,"dialogs "+theme);
        }
        db.Pref("theme","light");Rebuild();
        var done=db.Read(leaf);done.State="已经结束";db.Save(done);
        done=db.Read(third);done.State="已经结束";db.Save(done);
        Go("已经结束");UpdateLayout();Snap(probe+"-archive.png");
        CheckTest(db.Read(root).State=="已经结束"&&!Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图"),"archived series collapsed by default");
        Click(work,"全部展开");UpdateLayout();
        CheckTest(Desc<TextBlock>(work).Any(t=>t.Text=="补充产品图")&&db.Count(Store.Archive)==2,"archive expands full series without duplicate roots");
        Snap(probe+"-expanded.png");
        var reopened=db.Save(new Item{Title="新版插图确认"},"",leaf);
        CheckTest(db.Read(root).State=="有后续"&&db.Read(first).State=="已经结束"&&db.Read(reopened).State=="处理中","reopen at depth three");
        Refresh();UpdateLayout();
        CheckTest(db.Count(Store.Archive)==1&&!Desc<TextBlock>(work).Any(t=>t.Text=="冬季画册校对"),"reopened series leaves archive");
        Go("全部事项","",leaf);Width=1000;Height=650;UpdateLayout();Snap(probe+"-narrow.png");
        var extra=db.Save(new Item{Title="检查包含很长文字的分支标题和提示信息，确保右侧状态、折叠按钮和背景框互不遮挡",Priority="紧急"},"",leaf);
        Go("全部事项","",extra);UpdateLayout();Snap(probe+"-long.png");
        var selectedTitle=Desc<TextBlock>(work).First(t=>t.Text==db.Read(extra).Title&&t.ToolTip!=null);
        CheckTest(selectedTitle.ActualWidth>45&&selectedTitle.TextTrimming==TextTrimming.CharacterEllipsis&&selectedTitle.ToolTip.Equals(db.Read(extra).Title),"long title preserves full tooltip in narrow tree");
        Width=1320;Height=860;UpdateLayout();
        var batch=new PictureInput{Draft="load",Slot="detail"};
        var bytes=Encode(img);var sw=System.Diagnostics.Stopwatch.StartNew();
        db.Db.Tx(()=>{for(int n=0;n<120;n++)StageImage(batch,"sample.png",bytes);});
        var album=db.Save(new Item{Title="测试画册"},"",0,"load");
        long elapsed=sw.ElapsedMilliseconds;sw.Restart();Go("全部事项","",album);UpdateLayout();
        File.AppendAllText(probe+".txt","\nMETRIC images120_ms="+elapsed+" firstGallery_ms="+sw.ElapsedMilliseconds);
        CheckTest(db.Photos(album,"detail").Count==120&&Desc<Image>(details).Count()==8,"120 images page loads eight thumbnails");
        int wideRoot=db.Save(new Item{Title="多条并行分支"});
        db.Db.Tx(()=>{for(int j=0;j<112;j++)db.Write(new Item{Title="Branch "+j,Parent=wideRoot,Created=Store.Now,Updated=Store.Now});});
        var parentNode=db.Read(wideRoot);parentNode.State="有后续";db.Write(parentNode);
        Go("全部事项","",wideRoot);UpdateLayout();
        CheckTest(Desc<Button>(details).Count()<40&&Desc<TextBlock>(details).Any(t=>t.Text.Contains("还剩 104 件")),"wide tree limits initial related links");
        Click(work,"查看下一段");UpdateLayout();
        CheckTest(Desc<TextBlock>(work).Any(t=>t.Text=="Branch 111"),"wide tree can reach final branch");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        db.Db.Tx(()=>{for(int j=0;j<10000;j++)db.Write(new Item{Title="Synthetic "+j,Updated=Store.Now,Created=Store.Now});});
        watch.Restart();Go("全部事项");UpdateLayout();
        File.AppendAllText(probe+".txt","\nMETRIC outline10000_ms="+watch.ElapsedMilliseconds);
        CheckTest(db.Count("parent=0")>=10000&&Desc<Button>(work).Count()<200,"large list limits live controls");
    }


}
}
