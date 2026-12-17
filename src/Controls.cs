using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Flyout=System.Windows.Controls.Primitives.Popup;

namespace Shixu {
partial class Desk {
    Flyout activeFlyout;
    void ApplyHints(){
        var style=new Style(typeof(ToolTip));
        var template=(ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'><Border Background='"+Ink+"' Padding='11,6' CornerRadius='7'><ContentPresenter TextElement.Foreground='"+Paper+"'/></Border></ControlTemplate>");
        style.Setters.Add(new Setter(Control.TemplateProperty,template));
        style.Setters.Add(new Setter(Control.FontFamilyProperty,FontFamily));style.Setters.Add(new Setter(Control.FontSizeProperty,12.0));
        style.Setters.Add(new Setter(Control.ForegroundProperty,C(Paper)));
        Application.Current.Resources[typeof(ToolTip)]=style;
    }
    Border SwitchMark(bool on){
        var toggle=Box(null,on?Blue:dark?"#667287":"#AFB7C5",12);
        toggle.Width=40;toggle.Height=24;toggle.VerticalAlignment=V.Center;
        var dot=Box(null,"White",9);dot.Width=dot.Height=18;dot.HorizontalAlignment=on?H.Right:H.Left;
        toggle.Child=Space(dot,3,0,3);return toggle;
    }
    FrameworkElement Surface(FrameworkElement content){
        var frame=Box(content,Paper,14,6,Line);
        frame.Effect=new DropShadowEffect{BlurRadius=20,ShadowDepth=4,Direction=270,Color=Colors.Black,Opacity=dark?.42:.14,RenderingBias=RenderingBias.Performance};
        var host=Box(Space(frame,13,10,13,16),"Transparent",0);
        TextOptions.SetTextFormattingMode(host,TextFormattingMode.Display);
        host.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);
        host.UseLayoutRounding=true;return host;
    }
    void CloseFlyout(){if(activeFlyout!=null)activeFlyout.IsOpen=false;}
    void OpenSurface(FrameworkElement target,FrameworkElement content,bool atMouse=false){
        CloseFlyout();
        var pop=new Flyout{PlacementTarget=target,Placement=atMouse?PlacementMode.MousePoint:PlacementMode.Bottom,
            HorizontalOffset=-13,VerticalOffset=atMouse?-10:-6,AllowsTransparency=true,
            StaysOpen=false,PopupAnimation=PopupAnimation.Fade,Child=Surface(content)};
        activeFlyout=pop;
        var owner=Window.GetWindow(target);EventHandler close=(a,b)=>pop.IsOpen=false;
        if(owner!=null){owner.LocationChanged+=close;owner.Deactivated+=close;owner.Closed+=close;}
        pop.Closed+=(a,b)=>{
            if(activeFlyout==pop)activeFlyout=null;
            if(owner!=null){owner.LocationChanged-=close;owner.Deactivated-=close;owner.Closed-=close;}
        };
        pop.Child.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Escape){pop.IsOpen=false;target.Focus();e.Handled=true;}
            if(e.Key==Key.Down||e.Key==Key.Up){
                var currentElement=Keyboard.FocusedElement as UIElement;
                if(currentElement!=null)currentElement.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
                e.Handled=true;
            }
        };
        KeyboardNavigation.SetTabNavigation(content,KeyboardNavigationMode.Cycle);
        if(!test)pop.Opened+=(a,b)=>{
            if(pop.IsOpen&&Keyboard.FocusedElement==target&&!target.IsMouseOver)
                content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        };
        pop.IsOpen=true;
    }
    FrameworkElement MenuRows(IEnumerable<string> values,string chosen,Action<string> action,double width){
        var list=Stack();list.Width=Math.Max(174,width-12);
        foreach(string opt in values){
            string name=opt;bool on=name==chosen;
            var line=G("24 * 18");
            if(Store.States.Contains(name)||Store.Priorities.Contains(name)){
                string col=name=="重要"?"#EF9328":name=="紧急"?Red:StateColor(name);
                var dot=Box(null,col,5);dot.Width=dot.Height=9;dot.HorizontalAlignment=H.Left;dot.VerticalAlignment=V.Center;Put(line,Space(dot,2));
            }else{
                var icons=new Dictionary<string,string>{{"列表","\uE8FD"},{"表格","\uE80A"},{"看板","\uE8A9"},{"日历","\uE787"},{"关系树","\uE8AB"},{"添加附件","\uE723"},{"查看关系树","\uE8AB"},{"操作详情","\uE81C"},{"移入回收站","\uE74D"},{"设置跟进提醒","\uEA8F"},{"复制","\uE8C8"},{"粘贴","\uE77F"},{"剪切","\uE8C6"},{"全选","\uE8B3"},{"撤销","\uE7A7"}};
                Put(line,I(icons.ContainsKey(name)?icons[name]:"\uE8CB",name=="移入回收站"?Red:Muted,14));
            }
            Put(line,T(name,14,name=="移入回收站"?Red:on?Blue:Ink,on),1);
            if(on)Put(line,I("\uE73E",Blue,14),2);
            if(name=="移入回收站")list.Children.Add(Space(Divider(),6,4,6,4));
            var btn=B(line,()=>{CloseFlyout();action(name);},on?Wash:null,null,10,0);
            btn.HorizontalContentAlignment=H.Stretch;btn.Height=36;btn.Tag=name;
            list.Children.Add(Space(btn,0,1,0,1));
        }
        return list;
    }
    void Menu(Button b,IEnumerable<string> choices,Action<string> choose,string selected=""){
        OpenSurface(b,MenuRows(choices,selected,choose,b.ActualWidth));
    }
    void TextActions(TextBox field){
        field.ContextMenu=null;
        Action open=()=>{
            var options=new List<string>();
            if(!field.IsReadOnly){if(field.CanUndo)options.Add("撤销");if(field.SelectionLength>0)options.Add("剪切");}
            if(field.SelectionLength>0)options.Add("复制");if(!field.IsReadOnly)options.Add("粘贴");options.Add("全选");
            OpenSurface(field,MenuRows(options,"",name=>{
                field.Focus();
                if(name=="复制")field.Copy();
                else if(name=="粘贴"){if(!TryPicturePaste(field))field.Paste();}
                else if(name=="剪切")field.Cut();
                else if(name=="全选")field.SelectAll();
                else if(name=="撤销")field.Undo();
            },164),true);
        };
        field.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;open();};
        field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Apps||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){open();e.Handled=true;}};
    }
    Grid SelectFace(string label,bool calendar=false){
        var row=G("Auto * 16");
        if(calendar)Put(row,Space(I("\uE787",Muted,15),0,0,9));
        else if(Store.States.Contains(label)||Store.Priorities.Contains(label)){
            var dot=Box(null,label=="重要"?"#EF9328":label=="紧急"?Red:StateColor(label),5);
            dot.Width=dot.Height=9;dot.VerticalAlignment=V.Center;Put(row,Space(dot,1,0,9));
        }
        Put(row,T(label,14,label=="选择日期"?Muted:Ink),1);
        Put(row,I("\uE70D",Muted,11),2);
        return row;
    }
    Button Choice(string value,string[] choices,Action<string> changed){
        Button b=null;
        b=B(SelectFace(value),()=>Menu(b,choices,s=>{value=s;changed(s);b.Content=SelectFace(s);},value),Faint,Ink,12,0);
        b.Height=38;b.HorizontalContentAlignment=H.Stretch;return b;
    }
    sealed class DateControl:Button {
        DateTime? value;
        public Action Refresh;
        public DateTime? SelectedDate {get{return value;}set{this.value=value;if(Refresh!=null)Refresh();}}
    }
    DateControl DateField(string value){
        var p=new DateControl{Template=tpl,Background=C(Faint),BorderThickness=new Thickness(0),Height=38,
            HorizontalContentAlignment=H.Stretch,Padding=new Thickness(12,0,12,0),Cursor=Cursors.Hand,FocusVisualStyle=null};
        p.Refresh=()=>p.Content=SelectFace(p.SelectedDate.HasValue?DateValue(p):"选择日期",true);
        p.SelectedDate=value==""?(DateTime?)null:DateTime.Parse(value);
        p.Click+=(s,e)=>{e.Handled=true;OpenSurface(p,DateMenu(p));};
        return p;
    }
    string DateValue(DateControl p){return p.SelectedDate.HasValue?p.SelectedDate.Value.ToString("yyyy-MM-dd"):"";}
    FrameworkElement DateMenu(DateControl target){
        var panel=Stack();panel.Width=286;
        DateTime monthStart=target.SelectedDate??DateTime.Today;monthStart=monthStart.AddDays(1-monthStart.Day);
        Action render=null;
        render=()=>{
            panel.Children.Clear();var header=G("Auto * Auto");
            Put(header,IconButton("\uE76B","上个月",()=>{monthStart=monthStart.AddMonths(-1);render();}));
            Put(header,T(monthStart.ToString("yyyy 年 M 月"),15,Ink,true),1).HorizontalAlignment=H.Center;
            Put(header,IconButton("\uE76C","下个月",()=>{monthStart=monthStart.AddMonths(1);render();}),2);panel.Children.Add(header);
            var days=G("* * * * * * *","32 34 34 34 34 34 34");
            for(int j=0;j<7;j++)Put(days,T("一二三四五六日"[j].ToString(),12,Muted),j).HorizontalAlignment=H.Center;
            var start=monthStart.AddDays(-(((int)monthStart.DayOfWeek+6)%7));
            for(int j=0;j<42;j++){
                var d=start.AddDays(j);bool selected=target.SelectedDate==d;
                var day=B(T(d.Day.ToString(),13,selected?"White":d==DateTime.Today?Blue:d.Month==monthStart.Month?Ink:Muted,selected||d==DateTime.Today),
                    ()=>{target.SelectedDate=d;CloseFlyout();},selected?"#176EE7":d==DateTime.Today?Wash:null,null,0,0);
                day.Width=32;day.Height=32;Put(days,day,j%7,1+j/7);
            }
            panel.Children.Add(days);panel.Children.Add(Space(Divider(),6,6,6,4));
            var footer=G("* *");Put(footer,B("清除日期",()=>{target.SelectedDate=null;CloseFlyout();},null,Muted));
            Put(footer,B("今天",()=>{target.SelectedDate=DateTime.Today;CloseFlyout();},Wash,Blue),1);panel.Children.Add(footer);
        };render();return panel;
    }
    bool Confirm(Window owner,string heading,string message,string yes){
        bool ok=false;var w=Popup(heading,425);w.Owner=owner;
        Show(w,Space(T(message,14,Muted,false,true),0,5,0,6),B("取消",w.Close,Faint),B(yes,()=>{ok=true;w.Close();},Red,"White",18,9));
        return ok;
    }
    bool reporting;
    void NotifyError(string message){
        if(reporting){Info(message);return;}
        reporting=true;
        try{
            var owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsActive)??this;
            var w=Popup("操作未完成",420);w.Owner=owner;
            Show(w,T(message,14,Muted,false,true),Primary("知道了",w.Close));
        }finally{reporting=false;}
    }
}
}
