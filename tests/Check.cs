using Shixu;
using System;
using System.IO;
using System.Linq;

class Check {
    static void Assert(bool ok,string label){
        if(!ok)throw new Exception("FAIL "+label);
        Console.WriteLine("OK "+label);
    }

    static void Main(){
        var dir=Path.Combine(Path.GetTempPath(),"threadmark-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var sheet=Path.Combine(dir,"transfer.xlsx");
            var backup=Path.Combine(dir,"snapshot.db");
            using(var s=new Store(Path.Combine(dir,"source.db"))){
                var a=new Item{Title="Review",Client="Example"};
                s.Save(a,"First review");
                try{s.Save(new Item{Title=" "},"",a.Id);}catch{}
                Assert(s.Read(a.Id).State=="处理中"&&s.Count()==1,"failed follow-up rollback");
                int b=s.Save(new Item{Title="Chapter"},"",a.Id);
                Assert(s.Read(a.Id).State=="有后续"&&s.Read(b).Parent==a.Id,"two-way links");
                s.Undo();
                Assert(s.Read(a.Id).State=="处理中"&&s.Read(b)==null,"atomic undo");
                s.Save(new Item{Title="Chapter"},"",a.Id);
                s.Save(new Item{Title="Chapter",Follow=Store.Today},"",a.Id);
                Assert(s.Count(Store.TodayFilter)==1&&s.Count(Store.Match("First review"))==1,"reminder + history search");
                s.Attach(a.Id,"sample.bin",new byte[]{0,1,2,3});
                s.Backup(backup);
                Excel.Export(s,sheet);
            }
            using(var t=new Store(Path.Combine(dir,"import.db"))){
                Assert(t.Import(Excel.Load(sheet))==3&&t.Count("parent=1")==2&&t.Read(1).State=="有后续","xlsx round trip");
                Assert(t.Import(Excel.Load(sheet))==0&&t.Count()==3,"duplicate import");
                Assert(t.Count(Store.Match("Chapter"))>=2,"same title retained");
            }
            using(var t=new Store(backup,true))
                Assert(t.Count()==3&&t.Db.Blob(1).SequenceEqual(new byte[]{0,1,2,3}),"attachment backup");
            using(var t=new Store(Path.Combine(dir,"restore.db"))){
                t.Save(new Item{Title="Old"});
                t.RestoreFrom(backup);
                Assert(t.Count()==3&&t.Count("parent=1")==2&&t.Db.Blob(1).Length==4,"restore links and attachments");
            }
            Hierarchy(dir);
            Trash(dir);
            BatchAndHistory(dir);
        }finally{
            var folder=Path.Combine(dir,"每日备份");
            if(Directory.Exists(folder)){foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}
            foreach(var file in Directory.GetFiles(dir))File.Delete(file);
            Directory.Delete(dir);
        }
    }
    static void BatchAndHistory(string dir){
        using(var s=new Store(Path.Combine(dir,"batch.db"))){
            var active=s.Save(new Item{Title="Active"});
            int a=s.Save(new Item{Title="Group"});
            int b=s.Save(new Item{Title="Selected"},"",a);
            int c=s.Save(new Item{Title="Keep"},"",a);
            foreach(var id in new[]{b,c,a}){
                var item=s.Read(id);item.Trash=true;s.Save(item);
                s.Attach(id,"sample.bin",new byte[]{4,7,8});
                s.Pref("draft"+id,"pending");
            }
            Assert(s.PurgeSelected(new int[0])==0&&s.Count("trash=1")==3,"empty selection preserves bin");
            s.Db.Run("create temp trigger abort_batch before delete on items begin select raise(abort,'forced'); end");
            bool failed=false;try{s.PurgeSelected(new[]{a,b});}catch{failed=true;}
            s.Db.Run("drop trigger abort_batch");
            Assert(failed&&s.Count("trash=1")==3&&s.Read(c).Parent==a&&s.Db.One("select count(*) from files")=="3","batch failure rolls back every selected item");
            Assert(s.PurgeSelected(new[]{a,b,b,active,-1})==2&&s.Read(active)!=null&&s.Read(a)==null&&s.Read(b)==null,"only distinct selected trash ids are deleted");
            Assert(s.Read(c).Trash&&s.Read(c).Parent==0&&s.Pref("draft"+c)=="pending"&&s.Pref("draft"+b)==""&&s.Db.One("select owner from files")==c.ToString(),"unselected branch keeps files and draft");
            var recover=s.Read(c);recover.Trash=false;s.Save(recover);
            Assert(s.Read(c).Parent==0&&s.Count()==2,"unselected child can be restored");
            Assert(Store.MainRecord(new Entry("Note"))&&Store.MainRecord(new Entry(""){MediaKey="gallery"})&&Store.MainRecord(new Entry("处理中 → 已经结束","状态")),"timeline includes notes, images and closures");
            Assert(new[]{"编辑","关联","登记","附件"}.All(k=>!Store.MainRecord(new Entry("detail",k)))&&!Store.MainRecord(new Entry("已恢复","状态"))&&!Store.MainRecord(new Entry("移入回收站","状态")),"activity details hide administrative events");
        }
    }
    static void Trash(string dir){
        var path=Path.Combine(dir,"trash.db");
        using(var s=new Store(path)){
            int keep=s.Save(new Item{Title="Keep"});
            int parent=s.Save(new Item{Title="Discard"});
            int child=s.Save(new Item{Title="Restore"},"",parent);
            var data=new byte[]{5,1,4};
            s.Attach(keep,"stay.bin",data);
            s.Attach(parent,"delete.bin",data);
            s.Stage("draft"+parent,"progress","photo.png",data,data);
            s.Save(s.Read(parent),"note",0,"draft"+parent);
            foreach(string k in new[]{"draft"+parent,"edit-"+parent,"child-"+parent,"draft"+keep,"new"}){
                s.Stage(k,"detail","pending.png",data,data);s.Pref(k,"text");
            }
            var item=s.Read(child);item.Trash=true;s.Save(item);
            item=s.Read(parent);item.Trash=true;s.Save(item);
            Assert(s.PurgeTrash(keep)==0&&s.Read(keep)!=null&&s.Undo!=null,"refuse permanent deletion of active item");
            s.Db.Run("create temp trigger stop_delete before delete on items begin select raise(abort,'forced'); end");
            bool stopped=false;try{s.PurgeTrash(parent);}catch{stopped=true;}
            s.Db.Run("drop trigger stop_delete");
            Assert(stopped&&s.Read(child).Parent==parent&&s.HasDraft("draft"+parent)&&s.Db.One("select count(*) from files")=="8","purge failure rolls back files, drafts and links");
            Assert(s.PurgeTrash(parent)==1&&s.Read(parent)==null&&s.Undo==null,"delete only selected discarded item and clear undo");
            Assert(s.Read(child).Trash&&s.Read(child).Parent==0&&s.Count("trash=1")==1,"discarded child remains independent");
            Assert(s.Db.One("select count(*) from files")=="3"&&s.Db.One("select count(*) from photos")=="2"&&s.Pref("edit-"+parent)==""&&s.Pref("child-"+parent)=="","delete owned media, thumbnails and pending drafts");
            item=s.Read(child);item.Trash=false;s.Save(item);
            Assert(s.Count()==2&&s.Count("trash=1")==0,"restore child after deleting discarded parent");
            for(int j=0;j<52;j++){
                int id=s.Save(new Item{Title="Discard "+j});
                item=s.Read(id);item.Trash=true;s.Save(item);
                if(j==0)s.Attach(id,"large.bin",new byte[2097152]);
            }
            long before=new FileInfo(path).Length;
            Assert(s.PurgeTrash(null)==52&&s.Count("trash=1")==0&&s.Count()==2,"clear all pages without deleting active items");
            Assert(s.CompactTrash()&&new FileInfo(path).Length<before&&s.Db.One("pragma integrity_check")=="ok","reclaim space and confirm database integrity");
            Console.WriteLine("METRIC trash_before_bytes="+before+" trash_after_bytes="+new FileInfo(path).Length);
            Assert(s.HasDraft("new")&&s.HasDraft("draft"+keep)&&s.Pref("draft"+keep)=="text"&&s.Db.Blob(1).SequenceEqual(data),"keep unrelated files and drafts");
            Assert(s.PurgeTrash(null)==0&&s.PurgeTrash(parent)==0,"repeated cleanup is harmless");
        }
    }
    static void Hierarchy(string dir){
        string path=Path.Combine(dir,"v1.db");
        int root,a,b,c,leaf;
        using(var s=new Store(path)){
            root=s.Save(new Item{Title="Root"});
            a=s.Save(new Item{Title="First"},"",root);
            b=s.Save(new Item{Title="Second"},"",root);
            c=s.Save(new Item{Title="Third"},"",root);
            leaf=s.Save(new Item{Title="Nested"},"",a);
            var other=s.Read(c);other.State="已经结束";s.Save(other);
            Assert(s.Count(Store.Archive)==0,"closed sibling hidden from archive");
            other=s.Read(b);other.State="已经结束";s.Save(other);
            other=s.Read(leaf);other.State="已经结束";s.Save(other);
            Assert(s.Read(root).State=="已经结束"&&s.Read(a).State=="已经结束"&&s.Count(Store.Archive)==1,"cascade and one archived series");
            Assert(s.Read(root).Ended!=""&&s.Read(a).History.Last().Text.Contains("自动结束"),"auto close time and log");
            s.Undo();
            Assert(s.Count(Store.Archive)==0&&s.Read(a).State=="有后续"&&s.Read(leaf).State=="处理中","undo all levels atomically");
            s.Save(other);string sibling=Store.Json.Serialize(s.Read(c));
            int follow=s.Save(new Item{Title="Additional"},"",leaf);
            Assert(new[]{root,a,leaf}.All(x=>s.Read(x).State=="有后续"&&s.Read(x).Ended=="")&&s.Count(Store.Archive)==0,"deep follow-up reactivates every ancestor");
            Assert(Store.Json.Serialize(s.Read(c))==sibling,"reopen leaves sibling intact");
            var invalid=s.Read(root);invalid.State="已经结束";bool rejected=false;
            try{s.Save(invalid);}catch{rejected=true;}
            Assert(rejected&&s.Read(root).State=="有后续","no premature parent close");
            var f=s.Read(follow);f.State="已经结束";s.Save(f);
            Assert(s.Count(Store.Archive)==1&&s.Read(root).History.Count(e=>e.Text.Contains("自动结束"))==2,"repeat close retains previous log");
            f.Trash=true;s.Save(f);
            Assert(s.Count(Store.Archive)==0&&s.Read(leaf).State=="处理中","last follow-up removed");
            f.Trash=false;s.Save(f);Assert(s.Count(Store.Archive)==1,"restoring follow-up rolls up");
            Assert(Store.VisibleLog(new Entry("创建后续 #123  SN #801","关联"))=="创建后续 · SN #801"&&Store.VisibleLog(new Entry("备注 #987"))=="备注 #987","mask generated codes only");
            s.Attach(root,"fixture.bin",new byte[]{10,20,30});
            var old=s.Read(root);old.State="有后续";s.Write(old);
            s.Db.Run("drop table photos");s.Db.Run("pragma user_version=1");
        }
        using(var s=new Store(path)){
            Assert(s.Count(Store.Archive)==1&&s.Db.Blob(1).Length==3,"v1 upgrade recomputes series and keeps file");
            string old=Directory.GetFiles(Path.Combine(dir,"每日备份"),"*.db").Single();
            using(var source=new Store(old,true))Assert(source.Db.One("pragma user_version")=="1"&&source.Read(root).State=="有后续","pre-upgrade snapshot matches v1");
            s.RestoreFrom(old);Assert(s.Count(Store.Archive)==1&&s.Db.Blob(1).Length==3,"restore legacy backup with links");
            var extra=s.Save(new Item{Title="One more"},"",root);
            var active=s.Read(extra);active.State="已取消";s.Save(active);
            Assert(s.Read(root).State=="已经结束"&&s.Read(extra).State=="已取消","cancelled branch is terminal and keeps its status");
            active.State="暂时搁置";s.Save(active);
            Assert(s.Read(root).State=="有后续"&&s.Count(Store.Archive)==0,"paused branch keeps series active");
            var t=System.Diagnostics.Stopwatch.StartNew();
            s.Db.Tx(()=>{for(int j=0;j<10000;j++)s.Write(new Item{Title="Synthetic "+j,Created=Store.Now,Updated=Store.Now});});
            Console.WriteLine("METRIC insert10000_ms="+t.ElapsedMilliseconds);
            t.Restart();var rows=s.List("parent=0 and trash=0",Store.Order,45);int focus=s.Count(Store.Match("Synthetic"));s.Count(Store.TodayFilter);s.Count(Store.Archive);
            Console.WriteLine("METRIC group_query_ms="+t.ElapsedMilliseconds);
            Assert(rows.Count==45&&focus==10000,"10000 records pagination and search");
        }
    }
}
