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
        }finally{
            foreach(var file in Directory.GetFiles(dir))File.Delete(file);
            Directory.Delete(dir);
        }
    }
}
