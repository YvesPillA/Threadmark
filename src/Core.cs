using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Shixu {
public class Entry {
    public string Time="",Text="",Kind="进展";
    public Entry(){}
    public Entry(string text,string kind="进展",string time=null){Text=text;Kind=kind;Time=time??Store.Now;}
}
public class Item {
    public int Id,Parent;
    public string Title="",Detail="",Client="",Notes="",Category="",Tags="",State="处理中",Priority="普通",Due="",Follow="",Created="",Updated="",Ended="",Source="",Original="";
    public bool Trash;
    public List<Entry> History=new List<Entry>();
    [ScriptIgnore] public Dictionary<string,byte[]> Images=new Dictionary<string,byte[]>();
    [ScriptIgnore] public string External="",Previous="";
}
internal class Store:IDisposable {
    public static readonly string[] States={"待处理","处理中","等待反馈","有后续","已经结束","暂时搁置","已取消"};
    public static readonly string[] Priorities={"普通","重要","紧急"};
    public static string Now {get{return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");}}
    public static string Today {get{return DateTime.Today.ToString("yyyy-MM-dd");}}
    public static string Home {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shixu");}}
    public static string DefaultFile {get{return Path.Combine(Home,"拾序.db");}}
    public static JavaScriptSerializer Json=new JavaScriptSerializer {MaxJsonLength=67108864};
    internal readonly Sql Db;
    public const string Active="trash=0 and state in ('待处理','处理中','等待反馈','暂时搁置')";
    public const string Pending="trash=0 and state in ('待处理','处理中','等待反馈')";
    public static string OnDate(string d){return "((due<>'' and due<='"+d+"') or (follow<>'' and follow<='"+d+"'))";}
    public static string Late {get{return Active+" and due<>'' and due<'"+Today+"'";}}
    public static string TodayFilter {get{return Active+" and "+OnDate(Today);}}
    public static string Stale {get{return Pending+" and updated<'"+DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd")+"'";}}
    public const string Fields="id,title,state,client,category,priority,due,follow,updated,parent,tags,substr(summary,1,110),created,ended";
    public const string Order="case priority when '紧急' then 0 when '重要' then 1 else 2 end, updated desc,id desc";
    public Action Undo;
    public Store(string path,bool read=false){
        Db=new Sql(path,read);
        if(read)return;
        if(int.Parse(Db.One("pragma user_version"))>1)throw new Exception("请使用新版拾序打开此数据库。");
        Db.Tx(()=>{
            Db.Run("create table if not exists items(id integer primary key autoincrement,title text,state text,client text,category text,priority text,due text,follow text,updated text,parent integer,tags text,summary text,created text,ended text,trash integer,source text,search text,body text)");
            Db.Run("create index if not exists ix_state on items(trash,state,updated)");
            Db.Run("create index if not exists ix_parent on items(parent)");
            Db.Run("create unique index if not exists ix_source on items(source) where source<>''");
            Db.Run("create table if not exists files(id integer primary key,owner integer,name text,data blob)");
            Db.Run("create index if not exists ix_file on files(owner)");
            Db.Run("create table if not exists prefs(k text primary key,v text)");
            Db.Run("pragma user_version=1");
        });
    }
    public string Pref(string k){return Db.One("select v from prefs where k=?",k);}
    public void Pref(string k,string v){Db.Run("insert or replace into prefs values(?,?)",k,v);}
    public Item Read(int id){
        string s=Db.One("select body from items where id=?",id);
        return s==""?null:Json.Deserialize<Item>(s);
    }
    public int Count(string where="trash=0"){return int.Parse(Db.One("select count(*) from items where "+where));}
    public static string Quote(string s){return "'"+s.Replace("'","''")+"'";}
    public static string Match(string s){return "(instr(lower(search),lower("+Quote(s)+"))>0 or id="+Quote(s.TrimStart('#'))+")";}
    public List<string[]> List(string where,string order=Order,int limit=60,int offset=0){
        return Db.Rows("select "+Fields+" from items where "+where+" order by "+order+" limit "+limit+" offset "+offset);
    }
    internal void Write(Item i){
        if(String.IsNullOrWhiteSpace(i.Title))throw new Exception("请填写事项标题。");
        if(!States.Contains(i.State))throw new Exception("未知的事项状态。");
        if(i.Id==0){Db.Run("insert into items(title) values(?)",i.Title);i.Id=Db.Last;}
        var note=i.History.LastOrDefault(e=>e.Kind=="进展");
        string search=String.Join("\n",new[]{i.Title,i.Client,i.Detail,i.Notes,i.Category,i.Tags,i.Original,String.Join("\n",i.History.Select(e=>e.Text))});
        Db.Run(@"update items set title=?,state=?,client=?,category=?,priority=?,due=?,follow=?,updated=?,parent=?,tags=?,summary=?,created=?,ended=?,trash=?,source=?,search=?,body=? where id=?",
            i.Title,i.State,i.Client,i.Category,i.Priority,i.Due,i.Follow,i.Updated,i.Parent,i.Tags,note==null?i.Detail:note.Text,i.Created,i.Ended,i.Trash?1:0,i.Source,search,Json.Serialize(i),i.Id);
    }
    public int Save(Item i,string progress="",int parent=0){
        Item prev=Read(i.Id),origin=Read(parent);
        if(i.Id==0&&i.State=="有后续")throw new Exception("请先登记事项，再创建后续。");
        if(i.State=="有后续" && Count("parent="+i.Id+" and trash=0")==0)throw new Exception("请选择「创建后续」并填写下一件事。");
        if(parent!=0&&(origin==null||origin.Trash||i.Id!=0))throw new Exception("原事项不可用。");
        if(prev!=null&&prev.Trash&&!i.Trash&&i.Parent!=0){
            Item parentItem=Read(i.Parent);
            if(parentItem!=null&&parentItem.Trash)throw new Exception("请先恢复上级事项 #"+i.Parent+"，再恢复这一项。");
        }
        if(i.Trash&&(prev==null||!prev.Trash)){
            if(Count("parent="+i.Id+" and trash=0")>0)throw new Exception("请先处理关联的后续事项，避免丢失关联。");
            Item p=Read(i.Parent);
            if(p!=null&&p.State=="有后续"&&Count("parent="+p.Id+" and trash=0")==1)throw new Exception("这是唯一的后续事项。请先将上级事项调整为其他状态。");
        }
        var now=Now;
        Db.Tx(()=>{
            if(prev==null){i.Created=now;i.Parent=parent;i.History.Add(new Entry("创建事项","登记"));}
            else if(prev.State!=i.State)i.History.Add(new Entry(prev.State+" → "+i.State,"状态"));
            else if(prev.Trash!=i.Trash)i.History.Add(new Entry(i.Trash?"移入回收站":"已恢复","状态"));
            else if(progress.Trim()=="" && Json.Serialize(i)!=Json.Serialize(prev))i.History.Add(new Entry("修改事项信息","编辑"));
            if(progress.Trim()!="")i.History.Add(new Entry(progress.Trim()));
            i.Updated=now;
            if(i.State=="已经结束"||i.State=="已取消"){if(i.Ended=="")i.Ended=now;}else i.Ended="";
            Write(i);
            if(origin!=null){
                var p=Read(parent);p.State="有后续";p.Ended="";p.Updated=now;
                p.History.Add(new Entry("创建后续 #"+i.Id+"  "+i.Title,"关联"));Write(p);
            }
        });
        int id=i.Id;
        Undo=()=>Db.Tx(()=>{if(prev!=null)Write(prev);else{Db.Run("delete from files where owner=?",id);Db.Run("delete from items where id=?",id);}if(origin!=null)Write(origin);});
        return id;
    }
    public void Attach(int id,string name,byte[] data){
        if(data.Length>52428800)throw new Exception("单个附件请控制在 50 MB 内。");
        Db.Run("insert into files(owner,name,data) values(?,?,?)",id,Path.GetFileName(name),data);
    }
    public void AddFiles(int id,string[] names){
        var prev=Read(id);var ids=new List<int>();
        Db.Tx(()=>{var i=Read(id);foreach(string name in names){
            if(new FileInfo(name).Length>52428800)throw new Exception("单个附件请控制在 50 MB 内。");
            Attach(id,name,File.ReadAllBytes(name));ids.Add(Db.Last);
            i.History.Add(new Entry(Path.GetFileName(name),"附件"));
        }i.Updated=Now;Write(i);});
        Undo=()=>Db.Tx(()=>{foreach(var n in ids)Db.Run("delete from files where id=?",n);Write(prev);});
    }
    public int Import(List<Item> items){
        int n=0;var map=new Dictionary<string,int>();var fresh=new List<Item>();
        Db.Tx(()=>{
            foreach(var i in items){
                string existed=Db.One("select id from items where source=?",i.Source);
                if(existed==""){i.Id=0;Write(i);fresh.Add(i);foreach(var b in i.Images)Attach(i.Id,b.Key,b.Value);n++;}else i.Id=int.Parse(existed);
                if(i.External!="")map[i.External]=i.Id;
            }
            foreach(var i in fresh){
                if(i.Previous!=""&&map.ContainsKey(i.Previous))i.Parent=map[i.Previous];
                if(i.Parent!=0){int id=i.Parent;var seen=new HashSet<int>{i.Id};while(id!=0){if(!seen.Add(id))throw new Exception("表中存在循环关联，已取消导入。");id=Read(id).Parent;}}
                if(i.State=="有后续"&&!items.Any(x=>x.Previous!=""&&x.Previous==i.External)){i.State="处理中";i.Notes+="\n原状态为有后续，请补充关联。";}
                Write(i);
            }
        });Undo=null;return n;
    }
    public void Backup(string dest){
        if(File.Exists(dest))throw new Exception("该文件已存在，请另选文件名。");
        Db.Run("vacuum into ?",dest);
    }
    public void RestoreFrom(string path){
        string consent=Pref("bridge");
        Db.Run("attach database ? as recovered",path);
        try{
            Db.Tx(()=>{
                foreach(string table in new[]{"items","files","prefs"}){
                    Db.Run("delete from main."+table);
                    Db.Run("insert into main."+table+" select * from recovered."+table);
                }
                Pref("bridge",consent);
            });
        }finally{Db.Run("detach database recovered");}
        Undo=null;
    }
    public void Dispose(){Db.Dispose();}
}
}
