using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Xml;
namespace Shixu {
internal static class Excel {
    static XDocument Xml(ZipArchive z,string part){
        var e=z.GetEntry(part);if(e==null)return new XDocument();
        using(var f=e.Open())using(var r=XmlReader.Create(f,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64000000}))return XDocument.Load(r);
    }
    static IEnumerable<XElement> All(XContainer x,string name){return x.Descendants().Where(t=>t.Name.LocalName==name);}
    static string Rich(XContainer x){return String.Concat(All(x,"t").Select(t=>t.Value));}
    static string Date(string v){
        if(v=="")return "";
        DateTime t;double num;
        if(DateTime.TryParseExact(v,new[]{"yyyyMMdd","yyyy-MM-dd","yyyy/M/d","yyyy-MM-dd HH:mm:ss","yyyy-MM-dd HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out t)
            ||(v.Length==6&&DateTime.TryParseExact("20"+v,"yyyyMMdd",null,DateTimeStyles.None,out t)))
            return t.ToString(v.Contains(":")?"yyyy-MM-dd HH:mm:ss":"yyyy-MM-dd");
        if(Double.TryParse(v,out num)&&num>20000&&num<90000)return DateTime.FromOADate(num).ToString("yyyy-MM-dd");
        return "";
    }
    static void Progress(Item i,string raw){
        Entry last=null;
        foreach(var line in raw.Replace("\r","").Split('\n')){
            Match m=Regex.Match(line,@"^\s*(\d{8}|\d{6}|\d{4}[-/]\d{1,2}[-/]\d{1,2})(?!\d)[：:\s]*(.*)$");
            string date=m.Success?Date(m.Groups[1].Value):"";
            if(date!=""||last==null){
                last=new Entry(date==""?line:m.Groups[2].Value,"进展",date);i.History.Add(last);
            }else last.Text+="\n"+line;
        }
    }
    static string Key(IEnumerable<string> cells,int order){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(String.Join("\u001f",cells)+"|"+order)));
    }
    static void Pictures(ZipArchive z,Dictionary<int,Item> rows){
        var rel=All(Xml(z,"xl/drawings/_rels/drawing1.xml.rels"),"Relationship").ToDictionary(x=>(string)x.Attribute("Id"),x=>(string)x.Attribute("Target"));
        foreach(var a in Xml(z,"xl/drawings/drawing1.xml").Descendants().Where(e=>e.Name.LocalName.EndsWith("CellAnchor"))){
            var from=All(a,"row").FirstOrDefault();var b=All(a,"blip").FirstOrDefault();if(from==null||b==null)continue;
            string rid=(string)b.Attributes().FirstOrDefault(x=>x.Name.LocalName=="embed");Item i;
            if(rid==null||!rel.ContainsKey(rid)||!rows.TryGetValue((int)from+1,out i))continue;
            string name=Path.GetFileName(rel[rid]);var entry=z.GetEntry("xl/media/"+name);
            if(entry==null||entry.Length>52428800)continue;
            using(var f=entry.Open())using(var ms=new MemoryStream()){f.CopyTo(ms);i.Images[name]=ms.ToArray();}
        }
    }
    public static List<Item> Load(string path){
        using(var z=ZipFile.OpenRead(path)){
            if(z.Entries.Sum(e=>e.Length)>180000000)throw new Exception("此工作簿解压后过大，请分批导入。");
            var ss=All(Xml(z,"xl/sharedStrings.xml"),"si").Select(Rich).ToList();
            var byRow=new Dictionary<int,Item>();var cols=new Dictionary<string,string>();var dup=new Dictionary<string,int>();
            var result=new List<Item>();
            foreach(var row in All(Xml(z,"xl/worksheets/sheet1.xml"),"row")){
                var vals=new Dictionary<string,string>();
                foreach(var c in All(row,"c")){
                    string col=Regex.Replace((string)c.Attribute("r")??"","[0-9]","");
                    string v=(string)All(c,"v").FirstOrDefault()??"",type=(string)c.Attribute("t");
                    if(type=="s"&&v!="")v=ss[int.Parse(v)];else if(type=="inlineStr")v=Rich(c);
                    vals[col]=v.Trim();
                }
                if(cols.Count==0){
                    if(vals.Values.Any(v=>v=="简述"||v=="标题"||v=="事项标题"))foreach(var cell in vals)if(cell.Value!="")cols[cell.Value]=cell.Key;
                    continue;
                }
                Func<string,string> get=names=>{foreach(var k in names.Split('|'))if(cols.ContainsKey(k)&&vals.ContainsKey(cols[k]))return vals[cols[k]];return "";};
                int rn=(int)row.Attribute("r");
                var i=new Item{Title=get("简述|标题|事项标题"),Client=get("客户|联系人"),Detail=get("信息|详细情况|详情"),Notes=get("备注"),Created=Date(get("开始时间|创建时间")),Ended=Date(get("结束时间")),
                    Updated=Date(get("更新时间")),Category=get("分类"),Tags=get("标签"),Priority=get("优先级"),External=get("编号"),Previous=get("上级编号"),Follow=Date(get("跟进日期|下次跟进")),Due=Date(get("截止日期|截止时间")),Original=get("原始状态|状态")};
                var raw=get("进展|处理情况|处理记录");var state=get("状态");
                if(i.Title==""){if(vals.Values.All(String.IsNullOrEmpty))continue;i.Title="未命名事项 · 第 "+rn+" 行";}
                if(!Store.Priorities.Contains(i.Priority))i.Priority="普通";
                i.State=Store.States.Contains(state)?state:(state=="结束"||state=="已结束"||state=="完成")?"已经结束":state==""?"待处理":"处理中";
                if(state=="持续")i.Tags=(i.Tags+" 持续").Trim();
                string events=get("历史数据");
                if(events!=""){i.History=Store.Json.Deserialize<List<Entry>>(events);if(i.History==null||i.History.Any(h=>h==null||h.Time==null||h.Text==null||h.Kind==null))throw new Exception("第 "+rn+" 行历史数据无效。");}
                else if(raw!="")Progress(i,raw);
                if(i.Updated=="")i.Updated=new[]{i.Created,i.Ended,i.History.Select(e=>e.Time).DefaultIfEmpty("").Max()}.Max();
                string key=Key(vals.Values,0);if(!dup.ContainsKey(key))dup[key]=0;
                i.Source=Key(vals.Values,dup[key]++);byRow[rn]=i;result.Add(i);
            }
            if(cols.Count==0)throw new Exception("第一张工作表需包含「简述」或「标题」列。");
            Pictures(z,byRow);return result;
        }
    }
    static void Part(ZipArchive z,string name,string content){using(var w=new StreamWriter(z.CreateEntry(name).Open(),new UTF8Encoding(false)))w.Write(content);}
    static void Row(XmlWriter x,int n,params string[] cells){
        x.WriteStartElement("row");x.WriteAttributeString("r",n.ToString());
        for(int j=0;j<cells.Length;j++){
            string v=cells[j]??"";
            if(v.Length>32767)throw new Exception("第 "+n+" 行内容超过 Excel 的单元格长度限制，请使用完整备份。");
            x.WriteStartElement("c");x.WriteAttributeString("r",((char)('A'+j)).ToString()+n);x.WriteAttributeString("t","inlineStr");x.WriteStartElement("is");x.WriteElementString("t",v);x.WriteEndElement();x.WriteEndElement();
        }x.WriteEndElement();
    }
    public static void Export(Store store,string dest){
        var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
        using(var z=ZipFile.Open(tmp,ZipArchiveMode.Create)){
            const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main",rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships",pkg="http://schemas.openxmlformats.org/package/2006/relationships";
            Part(z,"[Content_Types].xml","<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
            Part(z,"_rels/.rels","<Relationships xmlns='"+pkg+"'><Relationship Id='rId1' Type='"+rel+"/officeDocument' Target='xl/workbook.xml'/></Relationships>");
            Part(z,"xl/workbook.xml","<workbook xmlns='"+ns+"' xmlns:r='"+rel+"'><sheets><sheet name='事项' sheetId='1' r:id='rId1'/></sheets></workbook>");
            Part(z,"xl/_rels/workbook.xml.rels","<Relationships xmlns='"+pkg+"'><Relationship Id='rId1' Type='"+rel+"/worksheet' Target='worksheets/sheet1.xml'/></Relationships>");
            using(var f=z.CreateEntry("xl/worksheets/sheet1.xml").Open())using(var x=XmlWriter.Create(f)){
                x.WriteStartElement("worksheet",ns);x.WriteStartElement("cols");
                int j=0;foreach(int w in new[]{9,36,14,20,40,52,32,21,21,21,18,20,11,16,16,12,15,12}){
                    j++;x.WriteStartElement("col");x.WriteAttributeString("min",j.ToString());x.WriteAttributeString("max",j.ToString());x.WriteAttributeString("width",w.ToString());x.WriteAttributeString("customWidth","1");if(j==18)x.WriteAttributeString("hidden","1");x.WriteEndElement();
                }x.WriteEndElement();x.WriteStartElement("sheetData");
                Row(x,1,"编号","标题","状态","客户","详细情况","进展","备注","创建时间","更新时间","结束时间","分类","标签","优先级","跟进日期","截止日期","上级编号","原始状态","历史数据");
                int n=1;foreach(var r in store.Db.Rows("select body from items where trash=0 order by id")){
                    var i=Store.Json.Deserialize<Item>(r[0]);
                    Row(x,++n,i.Id.ToString(),i.Title,i.State,i.Client,i.Detail,String.Join("\n",i.History.Select(e=>(e.Time+" "+e.Text).Trim())),i.Notes,i.Created,i.Updated,i.Ended,i.Category,i.Tags,i.Priority,i.Follow,i.Due,i.Parent==0?"":i.Parent.ToString(),i.Original,Store.Json.Serialize(i.History));
                }x.WriteEndElement();x.WriteStartElement("autoFilter");x.WriteAttributeString("ref","A1:Q"+n);x.WriteEndElement();x.WriteEndElement();
            }
        }
        if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
}
