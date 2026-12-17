using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Collections.Generic;
using System.Windows.Input;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace Shixu {
partial class Desk:Window {
    bool dark;
    string Ink,Muted,Paper,Ground,Side,Line,Faint,Blue,Wash,Red;
    ControlTemplate tpl,editTpl;
    Style slim;
    static Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
    static Brush C(string s){
        Brush b;if(!palette.TryGetValue(s,out b)){b=(Brush)new BrushConverter().ConvertFromString(s);b.Freeze();palette[s]=b;}return b;
    }
    static LinearGradientBrush Grad(string a,string b){
        return new LinearGradientBrush(((SolidColorBrush)C(a)).Color,((SolidColorBrush)C(b)).Color,55);
    }
    void Theme(){
        dark=db.Pref("theme")=="dark";
        Ink=dark?"#EDF0F7":"#1E2431";Muted=dark?"#A7B0C2":"#687285";Paper=dark?"#22262F":"#FFFFFF";
        Ground=dark?"#181B22":"#F7F8FB";Side=dark?"#1D2129":"#EFF2F7";Line=dark?"#363D4B":"#E6E9EF";Faint=dark?"#2C323D":"#F2F4F8";
        Blue=dark?"#7CB5FF":"#1769DD";Wash=dark?"#243B56":"#E6F0FF";Red=dark?"#FF948E":"#CA453E";
        Foreground=C(Ink);Background=C(Ground);ApplyHints();
        string ns=" xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' ";
        slim=(Style)XamlReader.Parse("<Style "+ns+@" TargetType='ScrollBar'>
          <Style.Triggers><Trigger Property='Orientation' Value='Vertical'>
          <Setter Property='Width' Value='9'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent' Margin='0,3,0,3'><Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='4' Background='#608493A8' Width='5' HorizontalAlignment='Right' Margin='0,0,2,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
          </Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger>
          <Trigger Property='Orientation' Value='Horizontal'>
          <Setter Property='Height' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent' Margin='3,0,3,0'><Track Name='PART_Track' Orientation='Horizontal'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#808493A8' Height='6' VerticalAlignment='Bottom' Margin='0,0,0,1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
          </Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>");
        tpl=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+ns+@" TargetType='Button'>
          <Grid><Border Background='{TemplateBinding Background}' CornerRadius='9' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>
          <Border Name='over' CornerRadius='9' Background='Transparent'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Grid>
          <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='over' Property='Background' Value='#127390B6'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='over' Property='BorderBrush' Value='#569AFF'/><Setter TargetName='over' Property='BorderThickness' Value='2'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='over' Property='Background' Value='#2544729C'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.48'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        editTpl=(ControlTemplate)XamlReader.Parse("<ControlTemplate "+ns+@" TargetType='TextBox'><Border Name='bd' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'><ScrollViewer x:Name='PART_ContentHost' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'/></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#5196F9'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    }
    static Thickness M(double x,double y=0,double r=0,double b=0){return new Thickness(x,y,r,b);}
    static T Space<T>(T x,double l=0,double t=0,double r=0,double b=0)where T:FrameworkElement{x.Margin=M(l,t,r,b);return x;}
    static Grid G(string cols="*",string rows="*"){
        var g=new Grid();var conv=new GridLengthConverter();
        foreach(var v in cols.Split(' '))g.ColumnDefinitions.Add(new ColumnDefinition{Width=(GridLength)conv.ConvertFromInvariantString(v)});
        foreach(var v in rows.Split(' '))g.RowDefinitions.Add(new RowDefinition{Height=(GridLength)conv.ConvertFromInvariantString(v)});
        return g;
    }
    static T Put<T>(Grid g,T x,int col=0,int row=0,int span=1) where T:UIElement{Grid.SetColumn(x,col);Grid.SetRow(x,row);Grid.SetColumnSpan(x,span);g.Children.Add(x);return x;}
    static StackPanel Stack(params UIElement[] a){var s=new StackPanel();foreach(var x in a)if(x!=null)s.Children.Add(x);return s;}
    static StackPanel Row(params UIElement[] a){var s=Stack(a);s.Orientation=Orientation.Horizontal;s.VerticalAlignment=V.Center;return s;}
    TextBlock T(string value,double size=14,string color=null,bool bold=false,bool wrap=false){
        return new TextBlock{Text=value,FontSize=size,Foreground=C(color??Ink),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=V.Center,
          TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=wrap?TextTrimming.None:TextTrimming.CharacterEllipsis};
    }
    TextBlock I(string code,string color=null,double size=16){var i=T(code,size,color);i.FontFamily=new FontFamily("Segoe MDL2 Assets");i.TextAlignment=TextAlignment.Center;i.Width=Math.Ceiling(size+2);i.Height=Math.Ceiling(size*1.12);i.LineHeight=i.Height;i.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;i.TextTrimming=TextTrimming.None;return i;}
    Border Box(UIElement x,string bg=null,double rad=12,double pad=0,string line=null){
        return new Border{Child=x,Background=C(bg??Paper),CornerRadius=new CornerRadius(rad),Padding=new Thickness(pad),BorderThickness=new Thickness(line==null?0:1),BorderBrush=C(line??"Transparent")};
    }
    Border Divider(){return new Border{Height=1,Background=C(Line)};}
    ScrollViewer Scroll(UIElement x){var sv=new ScrollViewer{Content=x,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};sv.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=slim;return sv;}
    Button B(object content,Action fn,string bg=null,string fg=null,double pad=12,double py=8){
        var btn=new Button{Template=tpl,Background=C(bg??"Transparent"),Foreground=C(fg??Ink),BorderThickness=new Thickness(0),Content=content,Padding=new Thickness(pad,py,pad,py),FontSize=14,FocusVisualStyle=null,Cursor=Cursors.Hand,HorizontalContentAlignment=H.Center};
        btn.MinHeight=content is string?34:0;btn.Click+=(o,e)=>{e.Handled=true;Safe(fn);};return btn;
    }
    Button Primary(string title,Action fn,string icon=null){
        return B(icon==null?(object)title:Row(I(icon,"White",15),Space(T(title,14,"White",true),7)) ,fn,"#176EE7","White",16,10);
    }
    Button IconButton(string glyph,string tip,Action fn){var b=B(I(glyph,Muted,16),fn,null,null,9,9);b.ToolTip=tip;return b;}
    TextBox Edit(string text="",int lines=1){
        var e=new TextBox{Text=text??"",Foreground=C(Ink),CaretBrush=C(Blue),Background=C(Paper),BorderBrush=C(Line),Template=editTpl,FontSize=14,Padding=new Thickness(10,8,10,8),VerticalContentAlignment=lines==1?V.Center:V.Top,
            AcceptsReturn=lines>1,TextWrapping=lines>1?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=lines>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
        if(lines>1)e.Height=lines*23+18;
        e.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=slim;
        TextActions(e);return e;
    }
    string StateColor(string status){
        switch(status){
            case "处理中":return Blue;
            case "已经结束":return dark?"#6DD7AC":"#14835D";
            case "有后续":return dark?"#BCA4FB":"#7C50C6";
            case "等待反馈":return dark?"#FFC477":"#AF6504";
            case "暂时搁置":return dark?"#FC9FC0":"#BB557D";
            default:return Muted;
        }
    }
    string Tint(string color){return (dark?"#26":"#14")+color.Substring(1);}
    Border Badge(string state){var color=StateColor(state);var b=Box(Space(T(state,12,color,true),8,3,8,3),Tint(color),6);b.HorizontalAlignment=H.Right;return b;}
    // Vector illustrations scale with display DPI, no external image requests.
    FrameworkElement Art(int k,double width){
        var cv=new Canvas{Width=112,Height=90};
        Action<string,string,string> shape=(d,a,b)=>cv.Children.Add(new Path{Data=Geometry.Parse(d),Fill=b==null?C(a):Grad(a,b)});
        Action<string,string,double> stroke=(d,a,w)=>cv.Children.Add(new Path{Data=Geometry.Parse(d),Stroke=C(a),StrokeThickness=w,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        Action<double,double,double,double,string,string,double> rect=(x,y,w,h,a,b,r)=>{var el=new Rectangle{Width=w,Height=h,Fill=b==null?C(a):Grad(a,b),RadiusX=r,RadiusY=r};Canvas.SetLeft(el,x);Canvas.SetTop(el,y);cv.Children.Add(el);};
        if(k==0){
            cv.RenderTransform=new RotateTransform(9,56,45);
            rect(21,20,72,61,"#85B9FF","#518BF2",13);rect(20,16,72,61,"#FFFFFF","#EBF4FF",13);
            shape("M20,36 L20,29 Q20,16 33,16 L79,16 Q92,16 92,29 L92,36 Z","#6BACFF","#2873E7");
            stroke("M38,10 V23 M74,10 V23","#FFFFFF",6);
            for(int j=0;j<6;j++)rect(33+(j%3)*18,44+(j/3)*14,10,8,j==4?"#4387F5":"#B2CFF6",null,3);
        }else if(k==1){
            cv.RenderTransform=new RotateTransform(-11,56,45);
            rect(33,12,58,67,"#C3A4FF","#825ADD",10);rect(20,9,58,67,"#FFFFFF","#F6F1FF",10);
            stroke("M32,29 H64 M32,41 H54 M32,53 H47","#AF8CE9",5);
            rect(58,44,37,37,"#B393FF","#7853E3",19);
            stroke("M77,53 V63 L84,67","White",4);
        }else if(k==2){
            shape("M44,54 Q40,67 57,72 L73,72 L88,81 L86,70 C106,65 108,31 80,30 L57,30 Q38,33 44,54","#FFC46C","#F5993C");
            shape("M12,37 Q12,11 40,11 L56,11 Q82,11 82,36 Q82,60 56,60 H41 L23,72 L25,57 Q12,52 12,37","White","#FFF7DC");
            for(int j=0;j<3;j++)rect(27+j*16,31,8,8,"#F4A942",null,4);
        }else if(k==3){
            rect(23,13,68,68,"#77DDBF","#2DAB8B",34);rect(21,8,68,68,"#FFFFFF","#D7FFF0",34);
            stroke("M37,42 L50,55 L74,30","#2EB58C",8);
        }else{
            shape("M8,30 Q8,23 15,23 H42 L51,31 H94 Q100,31 100,39 L94,75 H12 Z","#86BBFF","#4C8AE7");
            rect(24,11,62,58,"White","#EAF2FF",8);stroke("M36,24 H71 M36,34 H60","#B0CCF5",4);
            shape("M8,44 Q6,39 14,39 H99 Q106,39 104,46 L97,74 Q96,80 89,80 H21 Q14,80 13,74 Z","#9DD6FF","#408AFF");
            stroke("M46,58 L53,65 L66,51","White",5);
        }
        return new Viewbox{Width=width,Height=width*90/112,Child=cv,Stretch=Stretch.Uniform,VerticalAlignment=V.Center};
    }
}
}
