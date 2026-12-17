using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;

namespace Shixu {
internal partial class Store {
    public const string Archive="trash=0 and parent=0 and state='已经结束'";
    public static bool Terminal(string state){return state=="已经结束"||state=="已取消";}
    public static bool MainRecord(Entry e){
        return e.Kind=="进展"||(e.Kind=="状态"&&e.Text!="移入回收站"&&e.Text!="已恢复");
    }
    public static string VisibleLog(Entry e){
        return e.Kind=="关联"?Regex.Replace(e.Text,@"^创建后续 #\d+\s+","创建后续 · "):e.Text;
    }
    public bool HasChildren(int id){return id>0&&Db.One("select 1 from items where trash=0 and parent=? limit 1",id)!="";}
    public List<string[]> Children(int id){
        return Db.Rows("select id,title,state from items where parent=? and trash=0 order by id",id);
    }
    // Recalculate direct dependencies, bottom up. The caller owns the transaction.
    void Derive(int id,Dictionary<int,Item> before,string link="",bool lostLast=false){
        var node=Read(id);
        if(node==null||node.Trash)return;
        var children=Children(id);
        if(children.Count==0&&!lostLast)return;
        var target=children.Count==0?"处理中":children.All(r=>Terminal(r[2]))?"已经结束":"有后续";
        if(node.State==target&&link=="")return;
        if(before!=null&&!before.ContainsKey(id))before[id]=Read(id);
        if(link!="")node.History.Add(new Entry("创建后续 · "+link,"关联"));
        if(node.State!=target){
            string why=target=="已经结束"?"所有后续已完结，自动结束":children.Count==0?"已移除最后一条后续，恢复处理":
                Terminal(node.State)?"出现未完成的后续，重新激活":"有待处理的后续";
            node.History.Add(new Entry(node.State+" → "+target+"  ·  "+why,"状态"));
            node.State=target;node.Ended=target=="已经结束"?Now:"";
        }
        node.Updated=Now;Write(node);
    }
    void Reconcile(){
        var parents=new Dictionary<int,int>();
        var pending=new Dictionary<int,int>();
        foreach(var r in Db.Rows("select id,parent from items where trash=0")){
            int id=int.Parse(r[0]),up=int.Parse(r[1]);parents[id]=up;
            if(up!=0)pending[up]=(pending.ContainsKey(up)?pending[up]:0)+1;
        }
        var q=new Queue<int>(parents.Keys.Where(id=>!pending.ContainsKey(id)));
        int visited=0;
        while(q.Count>0){
            int id=q.Dequeue();visited++;
            if(pending.ContainsKey(id))Derive(id,null);
            int parent=parents[id];
            if(parent!=0&&parents.ContainsKey(parent)&&--pending[parent]==0)q.Enqueue(parent);
        }
        if(visited!=parents.Count)throw new Exception("检测到循环关联，已取消更改。");
    }
    public int Save(Item item,string progress="",int parent=0,string draft=""){
        var i=Json.Deserialize<Item>(Json.Serialize(item));
        var prior=Read(i.Id);
        if(i.Id!=0&&prior==null)throw new Exception("找不到原事项。");
        if(parent!=0&&(prior!=null||Db.One("select 1 from items where id=? and trash=0",parent)==""))
            throw new Exception("原事项不可用。");
        if(prior!=null)i.Parent=prior.Parent;
        if(i.State=="有后续"&&!HasChildren(i.Id))throw new Exception("请先创建一条后续。");
        if(prior!=null&&HasChildren(i.Id)){
            if(i.Trash)throw new Exception("请先处理关联的后续事项。");
            if(i.State!=prior.State)throw new Exception("该事项的状态由后续自动决定，请先处理相应分支。");
        }
        if(prior!=null&&prior.Trash&&!i.Trash&&i.Parent!=0&&Db.One("select 1 from items where id=? and trash=0",i.Parent)=="")
            throw new Exception("请先恢复上级事项，再恢复这一项。");
        var snapshots=new Dictionary<int,Item>();
        if(prior!=null)snapshots[i.Id]=prior;
        var added=new List<int>();
        bool transfer=draft!=""&&HasDraft(draft);
        string key=transfer&&draft.StartsWith("draft")?Guid.NewGuid().ToString("N"):"";
        var now=Now;
        Db.Tx(()=>{
            if(prior==null){i.Created=now;i.Parent=parent;i.History.Add(new Entry("创建事项","登记"));}
            else if(prior.State!=i.State)i.History.Add(new Entry(prior.State+" → "+i.State,"状态"));
            else if(prior.Trash!=i.Trash)i.History.Add(new Entry(i.Trash?"移入回收站":"已恢复","状态"));
            else if(progress.Trim()==""&&key==""&&(transfer||Json.Serialize(i)!=Json.Serialize(prior)))i.History.Add(new Entry("修改事项信息","编辑"));
            if(progress.Trim()!=""||key!="")i.History.Add(new Entry(progress.Trim()){MediaKey=key});
            i.Updated=now;
            if(Terminal(i.State)){if(i.Ended=="")i.Ended=now;}else i.Ended="";
            Write(i);
            if(transfer){
                foreach(var f in Db.Rows("select id,slot from photos where draft=?",draft)){
                    int fid=int.Parse(f[0]);added.Add(fid);
                    Db.Run("update files set owner=? where id=?",i.Id,fid);
                    Db.Run("update photos set draft='',slot=? where id=?",key==""?f[1]:key,fid);
                }
            }
            if(draft!="")Pref(draft,"");
            var seen=new HashSet<int>{i.Id};
            for(int p=i.Parent;p!=0;){
                if(!seen.Add(p))throw new Exception("发现循环关联。");
                Item a=Read(p);if(a==null||a.Trash)break;
                Derive(p,snapshots,p==parent?i.Title:"",p==i.Parent&&i.Trash);
                p=a.Parent;
            }
        });
        item.Id=i.Id;item.Parent=i.Parent;item.History=i.History;item.Created=i.Created;item.Ended=i.Ended;item.Updated=i.Updated;
        Undo=()=>Db.Tx(()=>{
            foreach(int f in added)DropPhoto(f);
            if(prior==null){Db.Run("delete from files where owner=?",i.Id);Db.Run("delete from items where id=?",i.Id);}
            foreach(var old in snapshots.Values)Write(old);
        });
        return i.Id;
    }
    // A null id means the entire recycle bin, regardless of list filters.
    public int PurgeTrash(int? id){
        return id.HasValue?PurgeSelected(new[]{id.Value}):PurgeWhere("trash=1",false);
    }
    public int PurgeSelected(IEnumerable<int> selection){
        if(selection==null)throw new ArgumentNullException("selection");
        var ids=selection.Where(x=>x>0).Distinct().ToArray();
        if(ids.Length==0)return 0;
        return PurgeWhere("trash=1 and id in ("+String.Join(",",ids)+")",true);
    }
    int PurgeWhere(string target,bool partialDelete){
        string ids="select id from items where "+target;
        int count=0;
        Db.Tx(()=>{
            count=Count(target);
            if(count==0)return;
            if(Count("trash=0 and parent in ("+ids+")")!=0)
                throw new Exception("仍有关联的在用事项，已取消删除。");
            if(partialDelete){
                // Other discarded branches must remain independently restorable.
                foreach(var r in Db.Rows("select id from items where trash=1 and parent in ("+ids+") and id not in ("+ids+")")){
                    var child=Read(int.Parse(r[0]));child.Parent=0;Write(child);
                }
            }
            string keys=String.Join(" union all ",new[]{"draft","edit-","child-"}.Select(k=>"select '"+k+"' || id from items where "+target));
            Db.Run("create temp table purge_files(id integer primary key)");
            Db.Run("insert into purge_files select id from files where owner in ("+ids+")");
            Db.Run("insert or ignore into purge_files select p.id from photos p join files f on f.id=p.id where f.owner=0 and p.draft in ("+keys+")");
            Db.Run("delete from photos where id in (select id from purge_files)");
            Db.Run("delete from files where id in (select id from purge_files)");
            Db.Run("drop table temp.purge_files");
            Db.Run("delete from prefs where k in ("+keys+")");
            Db.Run("delete from items where "+target);
        });
        if(count>0)Undo=null;
        return count;
    }
    public bool CompactTrash(){
        try{
            if(Db.One("pragma freelist_count")!="0")Db.Run("vacuum");
            return true;
        }catch(Exception){return false;} // The deletion has already committed.
    }
    public bool HasDraft(string draft){return draft!=""&&Db.One("select 1 from photos where draft=? limit 1",draft)!="";}
    public void Stage(string draft,string slot,string name,byte[] data,byte[] thumb){
        if(string.IsNullOrEmpty(draft))throw new ArgumentException("图片需要归属草稿。");
        Attach(0,name,data);
        Db.Run("insert into photos(id,slot,draft,thumb) values(?,?,?,?)",Db.Last,slot,draft,thumb);
    }
    public List<string[]> Photos(int owner,string slot,string draft=""){
        return Db.Rows("select f.id,f.name from files f join photos p on p.id=f.id where f.owner=? and p.slot=? and p.draft=? order by f.id",owner,slot,draft);
    }
    internal void DropPhoto(int id){
        Db.Run("delete from photos where id=?",id);Db.Run("delete from files where id=?",id);
    }
    public void ClearPhotos(string draft){
        if(draft=="")return;
        Db.Tx(()=>{Db.Run("delete from files where owner=0 and id in (select id from photos where draft=?)",draft);
            Db.Run("delete from photos where draft=?",draft);});
    }
    public void DeletePicture(int id){
        string owner=Db.One("select owner from files where id=?",id);
        Db.Tx(()=>DropPhoto(id));
        if(owner!="0")Undo=null;
    }
    public List<string[]> Ancestors(int id){
        var result=new List<string[]>();var seen=new HashSet<int>();
        while(id!=0&&seen.Add(id)){
            var row=Db.Rows("select id,title,state,parent from items where id=? and trash=0",id).FirstOrDefault();
            if(row==null)break;
            result.Add(row);id=int.Parse(row[3]);
        }
        result.Reverse();return result;
    }
}
}
