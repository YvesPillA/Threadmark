using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Shixu;

class Branches {
    static void Check(bool ok,string name){
        Console.WriteLine((ok?"PASS ":"FAIL ")+name);
        if(!ok)throw new Exception(name);
    }
    static string Body(Store s,int id){return Store.Json.Serialize(s.Read(id));}
    static void Main(){
        var file=Path.Combine(Path.GetTempPath(),"Threadmark-branches-"+Guid.NewGuid().ToString("N")+".db");
        Console.WriteLine("Threadmark / "+Store.Now+" / 临时数据库 · 模拟数据");
        try{
            int root,a,b,c;
            using(var s=new Store(file)){
                root=s.Save(new Item{Title="并行校对三个章节",Client="示例项目",Category="校对"});
                a=s.Save(new Item{Title="第一章",Follow=Store.Today},"已收到 A 的记录",root);
                var before=Body(s,a);
                b=s.Save(new Item{Title="第二章",Follow=DateTime.Today.AddDays(1).ToString("yyyy-MM-dd")},"等待 B 的记录",root);
                c=s.Save(new Item{Title="第三章",Follow=DateTime.Today.AddDays(3).ToString("yyyy-MM-dd")},"已登记 C",root);
                Check(s.Read(root).State=="有后续"&&s.Count("parent="+root+" and trash=0")==3,"原事项保留「有后续」，直接分支数为 3");
                Check(s.Read(root).History.Count(e=>e.Kind=="关联")==3&&new[]{a,b,c}.All(id=>s.Read(id).Parent==root)&&new[]{a,b,c}.Distinct().Count()==3,"三个独立编号均可追溯到同一个上级");
                Check(before==Body(s,a),"创建第二、第三个分支时，第一条内容保持不变");
                var it=s.Read(b);it.State="等待反馈";s.Save(it,"仅 B 等待进一步反馈");
                var b0=Body(s,b);var c0=Body(s,c);
                it=s.Read(a);it.State="已经结束";s.Save(it,"A 已结案");
                Check(Body(s,b)==b0&&Body(s,c)==c0,"结束 A 后，B、C 的全部字段和进展逐字保持不变");
                Check(s.Read(b).State=="等待反馈"&&s.Read(c).State=="处理中"&&s.Read(root).State=="有后续","A 结束后，B 等待反馈，C 处理中，原事项仍有后续");
                var a0=Body(s,a);it=s.Read(c);it.Follow=DateTime.Today.AddDays(7).ToString("yyyy-MM-dd");s.Save(it,"仅 C 改为七天后跟进");
                Check(Body(s,b)==b0&&Body(s,a)==a0&&s.Count(Store.Match("仅 C 改为"))==1,"更改 C 的跟进日并追加进展，A、B 未变且进展搜索只匹配 C");
                Check(s.Count(Store.TodayFilter)==0,"今天原本需跟进的 A 已结案，B、C 未提前进入今天");
            }
            using(var s=new Store(file)){
                Check(s.Count("parent="+root)==3&&s.Read(c).Follow==DateTime.Today.AddDays(7).ToString("yyyy-MM-dd")&&s.Read(a).State=="已经结束"&&s.Read(b).State=="等待反馈","关闭并重开测试库后，关系、状态和提醒完整保留");
                foreach(int id in new[]{root,a,b,c}){
                    Item i=s.Read(id);Console.WriteLine(Store.Json.Serialize(new{id=i.Id,parent=i.Parent,title=i.Title,state=i.State,follow=i.Follow,logs=i.History.Count}));
                }
            }
        } finally {if(File.Exists(file))File.Delete(file);}
    }
}
