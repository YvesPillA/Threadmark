using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using Microsoft.Win32;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace Shixu {
partial class Desk {
    sealed class PictureInput {
        public string Draft,Slot;
        public Action Refresh;
    }
    static readonly string[] ImageTypes={".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"};
    static bool ImageFile(string name){return ImageTypes.Contains(Path.GetExtension(name).ToLowerInvariant());}
    static byte[] Encode(BitmapSource image){
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using(var stream=new MemoryStream()){encoder.Save(stream);return stream.ToArray();}
    }
    static BitmapImage Decode(byte[] data,int limit=0){
        using(var stream=new MemoryStream(data,false)){
            var image=new BitmapImage();
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
            image.StreamSource=stream;
            if(limit!=0){
                var header=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                if((long)header.PixelWidth*header.PixelHeight>120000000)throw new Exception("图片像素过大，请缩小后再插入。");
                if(Math.Max(header.PixelWidth,header.PixelHeight)>limit){
                    if(header.PixelWidth>=header.PixelHeight)image.DecodePixelWidth=limit;else image.DecodePixelHeight=limit;
                }
                stream.Position=0;
            }
            image.EndInit();image.Freeze();return image;
        }
    }
    void StageImage(PictureInput input,string name,byte[] data){
        if(data.Length>52428800)throw new Exception("请使用不超过 50 MB 的单张图片。");
        byte[] small;
        try{small=Encode(Decode(data,200));}catch(Exception ex){throw new Exception("无法插入图片「"+name+"」。请确认图片完整且格式受支持。",ex);}
        db.Stage(input.Draft,input.Slot,name,data,small);
    }
    bool AcceptPictures(TextBox target,IDataObject data){
        var input=target.Tag as PictureInput;if(data==null||input==null)return false;
        if(data.GetDataPresent(DataFormats.FileDrop)){
            var paths=(string[])data.GetData(DataFormats.FileDrop);
            if(paths==null||paths.Length==0||!paths.All(ImageFile))return false;
            ImportPhotos(input,paths);return true;
        }
        byte[] bytes=null;
        if(data.GetDataPresent("PNG")){
            var png=data.GetData("PNG");
            if(png is byte[])bytes=(byte[])png;
            else if(png is MemoryStream)bytes=((MemoryStream)png).ToArray();
        }
        if(bytes==null&&data.GetDataPresent(DataFormats.Bitmap)){
            var bitmap=data.GetData(DataFormats.Bitmap) as BitmapSource;
            if(bitmap!=null)bytes=Encode(bitmap);
        }
        if(bytes==null)return false;
        db.Db.Tx(()=>StageImage(input,"图片-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".png",bytes));
        input.Refresh();return true;
    }
    bool TryPicturePaste(TextBox target){
        if(!(target.Tag is PictureInput))return false;
        if(AcceptPictures(target,Clipboard.GetDataObject()))return true;
        if(!Clipboard.ContainsImage())return false;
        var image=Clipboard.GetImage();if(image==null)return false;
        return AcceptPictures(target,new DataObject(DataFormats.Bitmap,image));
    }
    void ImportPhotos(PictureInput input,string[] names){
        db.Db.Tx(()=>{
            foreach(var name in names){
                if(new FileInfo(name).Length>52428800)throw new Exception("每张图片需小于 50 MB。");
                StageImage(input,Path.GetFileName(name),File.ReadAllBytes(name));
            }
        });input.Refresh();
    }
    void BindPhotos(TextBox field,string key,string slot,StackPanel tray){
        var input=new PictureInput{Draft=key,Slot=slot};
        field.Tag=input;
        input.Refresh=()=>{
            tray.Children.Clear();
            var photos=db.Photos(0,slot,key);
            if(photos.Count>0)tray.Children.Add(Gallery(photos,true,input.Refresh,true));
        };
        field.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control)e.Handled=TryPicturePaste(field);
        };
        field.AllowDrop=true;
        field.PreviewDragOver+=(o,e)=>{
            if(e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.Bitmap)){
                e.Effects=DragDropEffects.Copy;e.Handled=true;
            }
        };
        field.PreviewDrop+=(o,e)=>{e.Handled=AcceptPictures(field,e.Data);};
        input.Refresh();
    }
    Button PicturePicker(Window owner,TextBox field){
        return IconButton("\uEB9F","插入图片 · 可直接粘贴或拖入",()=>{
            var pick=new OpenFileDialog{Title="插入图片",Filter="图片|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff",Multiselect=true};
            if(pick.ShowDialog(owner)==true)ImportPhotos((PictureInput)field.Tag,pick.FileNames);
        });
    }
    FrameworkElement PictureField(Window w,string label,TextBox field,string key,string slot,int owner){
        var tray=Stack();BindPhotos(field,key,slot,tray);
        var head=G("* Auto");
        Put(head,T(label,13,Muted,true));
        Put(head,Row(T("粘贴或拖入图片",12,Muted),Space(PicturePicker(w,field),3)),1);
        var saved=owner==0?null:db.Photos(owner,slot);
        return Stack(Space(head,0,6),field,saved!=null&&saved.Count>0?Gallery(saved,false,()=>{},false):null,tray);
    }
    void AddGallery(StackPanel panel,int id,string slot,bool editable,string heading=null){
        var photos=db.Photos(id,slot);
        if(photos.Count==0)return;
        if(heading!=null)panel.Children.Add(Label(heading));
        panel.Children.Add(Gallery(photos,false,Detail,editable));
    }
    // Keep the small persisted thumbnail. Only visible timeline pictures need a sharper copy.
    readonly System.Threading.SemaphoreSlim previewSlots=new System.Threading.SemaphoreSlim(1);
    void TimelinePreview(Image image,int id,BitmapSource thumb){
        ScrollViewer viewport=null;
        bool busy=false,failed=false,scheduled=false;
        Func<bool> visible=()=>{
            if(viewport==null||!image.IsLoaded||!image.IsVisible||!viewport.IsAncestorOf(image))return false;
            var bounds=image.TransformToAncestor(viewport).TransformBounds(new Rect(image.RenderSize));
            return bounds.IntersectsWith(new Rect(viewport.RenderSize));
        };
        Action update=async ()=>{
            if(!visible()){image.Source=thumb;return;}
            if(busy||failed||image.Source!=thumb)return;
            busy=true;
            await previewSlots.WaitAsync();
            try{
                if(!visible())return;
                var data=db.Db.Blob(id);
                var next=await System.Threading.Tasks.Task.Run(()=>Decode(data,544));
                if(visible())image.Source=next;
            }catch(Exception){failed=true;}
            finally{busy=false;previewSlots.Release();}
        };
        // Read the final viewport after layout and resume decoding on the UI dispatcher.
        Action schedule=()=>{
            if(scheduled)return;
            scheduled=true;
            image.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                new Action(()=>{scheduled=false;update();}));
        };
        ScrollChangedEventHandler changed=(o,e)=>{if(e.OriginalSource==viewport)schedule();};
        image.Loaded+=(o,e)=>{
            DependencyObject parent=VisualTreeHelper.GetParent(image);
            while(parent!=null&&!(parent is ScrollViewer))parent=VisualTreeHelper.GetParent(parent);
            viewport=parent as ScrollViewer;
            if(viewport!=null){viewport.ScrollChanged+=changed;schedule();}
        };
        image.Unloaded+=(o,e)=>{
            if(viewport!=null)viewport.ScrollChanged-=changed;
            viewport=null;image.Source=thumb;
        };
    }
    FrameworkElement Gallery(List<string[]> photos,bool pending,Action refresh,bool editable,bool timeline=false){
        var tray=Stack();int offset=0;
        Action render=null;
        render=()=>{
            tray.Children.Clear();var row=new WrapPanel();
            int count=pending?4:8;
            foreach(var record in photos.Skip(offset).Take(count)){
                var r=record;int index=photos.IndexOf(r);int fid=int.Parse(r[0]);
                var tile=G();tile.Width=pending?62:88;tile.Height=pending?52:72;
                var image=new Image{Stretch=timeline?Stretch.Uniform:Stretch.UniformToFill};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                BitmapSource thumb=null;
                try{thumb=Decode(db.Db.Blob(fid,true));}catch{ /* Keep the original accessible. */ }
                image.Source=thumb;
                if(timeline){
                    double width=photos.Count==1?272:184,height=photos.Count==1?204:148;
                    if(thumb!=null){
                        double ratio=(double)thumb.PixelWidth/thumb.PixelHeight;
                        tile.Width=Math.Max(48,Math.Round(Math.Min(width,height*ratio)));
                        tile.Height=Math.Max(42,Math.Round(Math.Min(height,width/ratio)));
                        if(Math.Max(thumb.PixelWidth,thumb.PixelHeight)>=200)TimelinePreview(image,fid,thumb);
                    }else{tile.Width=width;tile.Height=height;}
                }
                image.Clip=new RectangleGeometry(new Rect(0,0,tile.Width,tile.Height),8,8);
                var b=B(image,()=>PreviewPhotos(Window.GetWindow(tray)??this,photos,index,refresh,editable),Faint,null,0,0);
                b.HorizontalContentAlignment=H.Stretch;b.ToolTip=r[1];Put(tile,b);
                if(pending){
                    var remove=B(I("\uE711","White",10),()=>{db.DeletePicture(fid);refresh();},"#CF1D293B",null,5,5);
                    remove.HorizontalAlignment=H.Right;remove.VerticalAlignment=V.Top;
                    Put(tile,Space(remove,0,2,2));
                }
                row.Children.Add(Space(tile,0,6,7,2));
            }
            tray.Children.Add(row);
            if(photos.Count>count){
                var prev=IconButton("\uE76B","上一组",()=>{offset-=count;render();});
                var next=IconButton("\uE76C","下一组",()=>{offset+=count;render();});
                prev.IsEnabled=offset>0;next.IsEnabled=offset+count<photos.Count;
                tray.Children.Add(Row(prev,T((offset+1)+" – "+Math.Min(offset+count,photos.Count)+" / "+photos.Count,12,Muted),next));
            }
        };
        render();return tray;
    }
    void PreviewPhotos(Window owner,List<string[]> photos,int index,Action refresh,bool editable){
        var w=Popup("图片预览",850);w.Owner=owner;
        var image=new Image{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
        var viewport=new ScrollViewer{Content=image,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,Background=C(Ground),Height=Math.Max(190,Math.Min(505,owner.ActualHeight-256)),PanningMode=PanningMode.Both};
        var caption=T("",13,Muted);var counter=T("",13,Muted,true);var percent=T("",13,Muted);
        double zoom=1;
        Action<double> fit=value=>{
            zoom=Math.Max(.25,Math.Min(8,value));percent.Text=zoom.ToString("P0");
            var pic=image.Source as BitmapSource;if(pic==null)return;
            var scale=Math.Min(Math.Max(100,viewport.ActualWidth-16)/pic.PixelWidth,(viewport.Height-16)/pic.PixelHeight);
            image.Width=pic.PixelWidth*scale*zoom;image.Height=pic.PixelHeight*scale*zoom;
        };
        Action<int> show=n=>{
            index=(n+photos.Count)%photos.Count;
            caption.Text=photos[index][1];counter.Text=(index+1)+" / "+photos.Count;
            image.Source=Decode(db.Db.Blob(int.Parse(photos[index][0])),4096);
            fit(1);viewport.ScrollToTop();viewport.ScrollToLeftEnd();
        };
        viewport.SizeChanged+=(o,e)=>fit(zoom);
        viewport.PreviewMouseWheel+=(o,e)=>{fit(zoom*(e.Delta>0?1.2:1/1.2));e.Handled=true;};
        Point start=new Point();double dx=0,dy=0;
        image.MouseLeftButtonDown+=(o,e)=>{start=e.GetPosition(viewport);dx=viewport.HorizontalOffset;dy=viewport.VerticalOffset;image.CaptureMouse();e.Handled=true;};
        image.MouseMove+=(o,e)=>{if(image.IsMouseCaptured){var p=e.GetPosition(viewport);viewport.ScrollToHorizontalOffset(dx+start.X-p.X);viewport.ScrollToVerticalOffset(dy+start.Y-p.Y);}};
        image.MouseLeftButtonUp+=(o,e)=>image.ReleaseMouseCapture();
        w.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Left||e.Key==Key.Right){show(index+(e.Key==Key.Left?-1:1));e.Handled=true;}};
        var bar=G("* Auto");Put(bar,caption);Put(bar,counter,1);
        var nav=Row(IconButton("\uE76B","上一张",()=>show(index-1)),IconButton("\uE76C","下一张",()=>show(index+1)),Space(IconButton("\uE738","缩小",()=>fit(zoom/1.2)),14),percent,IconButton("\uE710","放大",()=>fit(zoom*1.2)),B("适应窗口",()=>fit(1),Faint,Blue));
        nav.HorizontalAlignment=H.Center;
        var actions=new List<UIElement>();
        if(editable)actions.Add(B("删除图片",()=>{
            if(!Confirm(w,"删除这张图片？","删除后将无法从此记录中恢复原图。","删除"))return;
            db.DeletePicture(int.Parse(photos[index][0]));w.Close();refresh();
        },Faint,Red));
        actions.Add(B("复制",()=>{Clipboard.SetImage(Decode(db.Db.Blob(int.Parse(photos[index][0]))));caption.Text="已复制到剪贴板";},Faint,Blue));
        actions.Add(B("另存为",()=>{var d=new SaveFileDialog{FileName=Path.GetFileName(photos[index][1])};if(d.ShowDialog(w)==true)File.WriteAllBytes(d.FileName,db.Db.Blob(int.Parse(photos[index][0])));},Faint,Blue));
        actions.Add(Primary("完成",w.Close));show(index);
        Show(w,Stack(Space(bar,0,0,0,9),Box(viewport,Ground,12,4),Space(nav,0,12)),actions.ToArray());
    }
}
}
