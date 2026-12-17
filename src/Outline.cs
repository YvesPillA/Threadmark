using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace Shixu {
partial class Desk {
    // The tree stores only small relationship records. Item snippets are loaded
    // in batches for visible nodes, and never for the whole database.
    sealed class Branch {
        public int Id,Up,Depth,Total=1,Done;
        public bool Last,Closed;
        public List<Branch> Nodes=new List<Branch>();
    }
    bool ArchiveMode {get{return section=="已经结束"&&query=="";}}
    bool OutlineMode {get{return section!="回收站"&&(view=="关系树"||(view=="列表"&&(section=="全部事项"||ArchiveMode||query!="")));}}
    string RootFilter(string condition){
        if(!Filtered&&query==""&&(section=="全部事项"||ArchiveMode))return condition+" and parent=0";
        return "trash=0 and parent=0 and id in (with recursive up(id,parent) as (select id,parent from items where "+condition+
            " union select i.id,i.parent from items i join up u on i.id=u.parent where i.trash=0) select id from up where parent=0)";
    }
    int Root(int id){var path=db.Ancestors(id);return path.Count==0?id:int.Parse(path[0][0]);}
    void OutlineView(string condition,int matches){
        string roots=RootFilter(condition);int total=db.Count(roots);
        if(total==0){current=0;Put(work,Empty(false));return;}
        if(current!=0){
            int id=Root(current);
            string rank=db.Db.One("select rn from (select id,row_number() over(order by "+OrderBy()+")-1 rn from items where "+roots+") where id=?",id);
            if(rank=="")current=0;else page=int.Parse(rank)/Size;
        }
        if(page*Size>=total)page=0;
        var group=db.List(roots,OrderBy(),Size,page*Size).Select(r=>int.Parse(r[0])).ToList();
        bool explicitSelection=current!=0;
        bool find=query!=""||Filtered||(!ArchiveMode&&section!="全部事项");
        if(current==0)current=find?int.Parse(db.List(condition,OrderBy(),1)[0][0]):group[0];
        if(find&&!explicitSelection&&!group.Contains(Root(current)))current=group[0];
        bool wide=view=="关系树";
        var g=wide?G():G("43* 14 57*");Put(work,g);
        if(!wide)g.ColumnDefinitions[0].MinWidth=302;
        var panel=G("*","Auto * Auto");Put(g,Box(panel,Paper,16,0,Line));
        Put(panel,Tools(matches,!wide));
        if(!wide){details=G();Put(g,Box(details,Paper,16,0,Line),2);}
        Put(panel,Outline(group,find?condition:"",wide,wide?(Action<int>)Jump:id=>{current=id;Detail();},false),0,1);
        if(total>Size)Put(panel,Pager(total),0,2);
        if(!wide)Detail();
    }
    FrameworkElement Outline(List<int> roots,string matched,bool wide,Action<int> select,bool dialog){
        string rootIds=String.Join(",",roots);
        string queryTree="with recursive family(id) as (select id from items where id in ("+rootIds+") union select t.id from items t join family f on t.parent=f.id where t.trash=0) ";
        var raw=db.Db.Rows(queryTree+"select id,parent,state from items where id in (select id from family)");
        var nodes=raw.ToDictionary(r=>int.Parse(r[0]),r=>new Branch{Id=int.Parse(r[0]),Up=int.Parse(r[1]),Closed=Store.Terminal(r[2])});
        var hits=new HashSet<int>();
        if(matched!="")foreach(var r in db.Db.Rows(queryTree+"select id from items where id in (select id from family) and "+matched))hits.Add(int.Parse(r[0]));
        var order=new List<Branch>();
        foreach(var b in nodes.Values.OrderBy(x=>x.Id)){
            Branch p;if(nodes.TryGetValue(b.Up,out p)){p.Nodes.Add(b);if(b.Closed)p.Done++;}
        }
        foreach(int id in roots)order.Add(nodes[id]);
        for(int n=0;n<order.Count;n++){
            var b=order[n];
            foreach(var child in b.Nodes){child.Depth=b.Depth+1;child.Last=child==b.Nodes.Last();order.Add(child);}
        }
        foreach(var b in order.AsEnumerable().Reverse())b.Total=1+b.Nodes.Sum(x=>x.Total);
        string pref=ArchiveMode&&!dialog?"archive-fold":"list-fold";
        var config=db.Pref(pref);
        bool defaultOpen=config==""?!ArchiveMode:config.StartsWith("+");
        var inverse=new HashSet<int>();
        foreach(string val in config.Split(',')){int id;if(int.TryParse(val,out id))inverse.Add(id);}
        if(dialog){defaultOpen=true;inverse.Clear();}
        bool temporary=dialog||matched!="";
        Func<int,bool> opened=id=>defaultOpen!=inverse.Contains(id);
        Action<int,bool> set=(id,value)=>{if(value==defaultOpen)inverse.Remove(id);else inverse.Add(id);};
        Action remember=()=>{if(!temporary)db.Pref(pref,(defaultOpen?"+":"-")+","+String.Join(",",inverse));};
        foreach(int id in hits.Concat(new[]{current})){
            Branch b;if(!nodes.TryGetValue(id,out b))continue;
            while(nodes.TryGetValue(b.Up,out b))set(b.Id,true);
        }
        var host=G("*","Auto *");var list=Stack();var sv=Scroll(Space(list,9,4,9,8));
        Put(host,sv,0,1);
        var strip=G("* Auto Auto");
        var label=Put(strip,T("",12,Muted,true));
        var selected=current;
        int max=90,chunkOffset=0;
        var visible=new List<Branch>();Action draw=null;
        Action<bool> all=open=>{
            chunkOffset=0;defaultOpen=open;inverse.Clear();remember();
            if(!open&&nodes.ContainsKey(selected)&&nodes[selected].Depth>0){
                selected=Root(selected);if(!wide)select(selected);
            }
            draw();
        };
        Put(strip,B("全部展开",()=>all(true),null,Blue,7,6),1);
        Put(strip,B("收起",()=>all(false),null,Muted,7,6),2);
        bool nested=order.Count>roots.Count;
        Put(host,nested?Stack(Divider(),Space(strip,16,3,9,3),Divider()):Stack(Divider()));
        Button highlighted=null;
        Func<Branch,string[],FrameworkElement> render=(b,r)=>{
            var outer=G("Auto *");
            int indent=Math.Min(wide?12:5,b.Depth)*15;
            if(indent>0){
                var wire=G();wire.Width=indent;
                string color=dark?"#515B70":"#CED6E2";
                var segment=G("*","* *");
                Func<int,Border> rail=left=>Space(new Border{Width=1,HorizontalAlignment=H.Left,Background=C(color)},left);
                Put(segment,rail(indent-3));
                if(!b.Last)Put(segment,rail(indent-3),0,1);
                Put(wire,segment);
                var ancestor=b;
                for(int pos=indent-18;pos>=0&&nodes.TryGetValue(ancestor.Up,out ancestor);pos-=15)
                    if(!ancestor.Last)Put(wire,rail(pos));
                Put(wire,Space(new Border{Width=9,Background=C(color),Height=1,VerticalAlignment=V.Center,HorizontalAlignment=H.Left},indent-3,0,-7));
                Put(outer,wire);
            }
            var row=G(nested?"26 *":"0 *");
            Put(outer,row,1);
            var desc=G("* Auto","Auto Auto");var title=Put(desc,Space(T(r[1],b.Depth==0?15:14,Ink,b.Depth==0||hits.Contains(b.Id)),0,0,5));
            title.ToolTip=r[1];Put(desc,Badge(r[2]),1);
            var parts=new List<string>();
            if(b.Nodes.Count>0){
                parts.Add(b.Done+" / "+b.Nodes.Count+" 完结");
                if(b.Depth==0)parts.Add("共 "+b.Total+" 件");
            }
            if(r[3]!="")parts.Add(r[3]);if(r[5]!="普通")parts.Add(r[5]);
            if(When(r)!="")parts.Add(When(r));
            if(parts.Count==0&&r[11]!="")parts.Add(r[11].Replace("\r"," ").Replace("\n"," "));
            if(parts.Count==0&&r[8].Length>=10)parts.Add(r[8].Substring(0,10));
            if(parts.Count>0)Put(desc,Space(T(String.Join("  ·  ",parts),12,When(r)=="已逾期"?Red:Muted),0,5),0,1,2);
            Button btn=null;
            btn=B(desc,()=>{
                if(highlighted!=null)highlighted.Background=C("Transparent");
                highlighted=btn;btn.Background=C(Wash);selected=b.Id;select(b.Id);
            },b.Id==selected?Wash:null,null,9,9);
            btn.HorizontalContentAlignment=H.Stretch;Put(row,Space(btn,0,2,0,2),1);if(b.Id==selected)highlighted=btn;
            if(b.Nodes.Count>0){
                bool open=opened(b.Id);
                var expand=B(I(open?"\uE70D":"\uE76C",Muted,12),()=>{
                    double y=sv.VerticalOffset;set(b.Id,!open);remember();
                    if(open&&nodes.ContainsKey(selected)){
                        var x=nodes[selected];
                        while(x.Up!=0&&nodes.ContainsKey(x.Up)){if(x.Up==b.Id){selected=b.Id;if(!wide)select(b.Id);break;}x=nodes[x.Up];}
                    }
                    draw();sv.ScrollToVerticalOffset(y);
                },null,null,5,8);
                expand.ToolTip=open?"收起分支":"展开分支";expand.VerticalAlignment=V.Center;Put(row,expand);
            }else if(nested){
                var dot=Box(null,b.Closed?StateColor("已经结束"):Muted,3);dot.Width=dot.Height=5;dot.Opacity=.63;Put(row,dot);
            }
            return outer;
        };
        bool first=true;
        draw=()=>{
            list.Children.Clear();visible.Clear();highlighted=null;
            var todo=new Stack<Branch>(roots.AsEnumerable().Reverse().Select(id=>nodes[id]));
            while(todo.Count>0){
                var b=todo.Pop();visible.Add(b);
                if(opened(b.Id))foreach(var child in b.Nodes.AsEnumerable().Reverse())todo.Push(child);
            }
            label.Text=dialog?"共 "+order.Count+" 件":matched!=""?hits.Count+" 个匹配":roots.Count+" 组";
            int start=first?Math.Max(0,visible.FindIndex(b=>b.Id==selected)/max*max):Math.Min(chunkOffset,Math.Max(0,(visible.Count-1)/max*max));
            first=false;
            Action<int> chunk=null;
            chunk=offset=>{
                chunkOffset=offset;list.Children.Clear();
                var batch=visible.Skip(offset).Take(max).ToList();
                var data=db.Db.Rows("select "+Store.Fields+" from items where id in ("+String.Join(",",batch.Select(x=>x.Id))+")").ToDictionary(r=>int.Parse(r[0]));
                if(offset>0)list.Children.Add(B("查看上一段",()=>chunk(Math.Max(0,offset-max)),Faint,Blue));
                foreach(var b in batch)list.Children.Add(render(b,data[b.Id]));
                if(offset+max<visible.Count)list.Children.Add(B("查看下一段",()=>chunk(offset+max),Faint,Blue));
                sv.ScrollToTop();
            };
            chunk(start);
        };
        draw();
        if(!dialog&&highlighted!=null)sv.Loaded+=(s,e)=>{if(highlighted!=null)highlighted.BringIntoView();};
        return host;
    }
    void TreeDialog(int id){
        var w=Popup("事项关系",660);
        var tree=Outline(new List<int>{Root(id)},"",true,x=>{w.Close();Jump(x);},true);
        tree.MaxHeight=Math.Min(520,w.MaxHeight-195);
        Show(w,tree,B("关闭",w.Close,Faint));
    }
}
}
