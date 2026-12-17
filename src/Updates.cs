using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace Shixu {
internal sealed class UpdateChannel {
    const string Latest="https://api.github.com/repositories/1499984478/releases/latest";
    const int Limit=32*1024*1024;
    public static readonly Version Current=new Version(1,2,0);
    static readonly string[] Files={"拾序.exe","ShixuBridge.exe","使用说明.txt"};
    public class Asset {
        public string name {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
    }
    public class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
    }
    public readonly Version Target;
    readonly Uri uri;
    readonly string hash;
    UpdateChannel(Version version,Uri address,string sha){Target=version;uri=address;hash=sha;}
    static byte[] Fetch(Uri address,int limit){
        for(int n=0;n<6;n++){
            string host=address.Host;
            if(address.Scheme!="https"||!address.IsDefaultPort||(host!="api.github.com"&&host!="github.com"&&!host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("下载地址不可信。");
            var req=(HttpWebRequest)WebRequest.Create(address);
            req.UserAgent="Threadmark/"+Current;req.AllowAutoRedirect=false;
            req.Timeout=20000;req.ReadWriteTimeout=20000;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var res=(HttpWebResponse)req.GetResponse()){
                if((int)res.StatusCode>=300&&(int)res.StatusCode<400){
                    address=new Uri(address,res.Headers["Location"]);continue;
                }
                if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>limit)throw new InvalidDataException("更新响应异常。");
                using(var stream=res.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    CopyLimited(stream,buffer,limit);return buffer.ToArray();
                }
            }
        }
        throw new InvalidDataException("更新请求重定向次数过多。");
    }
    static void CopyLimited(Stream input,Stream output,long limit){
        var bytes=new byte[32768];int got;
        while((got=input.Read(bytes,0,bytes.Length))>0){
            if(output.Length+got>limit)throw new InvalidDataException("更新包超过大小限制。");
            output.Write(bytes,0,got);
        }
    }
    public static UpdateChannel Check(){
        return Parse(Encoding.UTF8.GetString(Fetch(new Uri(Latest),1024*1024)),Current);
    }
    internal static UpdateChannel Parse(string json,Version installed){
        var release=new JavaScriptSerializer().Deserialize<Release>(json);
        Version version;
        if(release==null||release.draft||release.prerelease||!Regex.IsMatch(release.tag_name??"",@"^v\d+\.\d+\.\d+$")||
           !Version.TryParse(release.tag_name.Substring(1),out version))throw new InvalidDataException("版本信息无效。");
        if(version<=installed)return null;
        string name="Threadmark-"+version+"-Windows-x64.zip";
        var package=(release.assets??new Asset[0]).SingleOrDefault(x=>x.name==name);
        Uri address;
        if(package==null||!Uri.TryCreate(package.browser_download_url,UriKind.Absolute,out address)||address.Host!="github.com"||
           address.Scheme!="https"||!address.AbsolutePath.EndsWith("/Threadmark/releases/download/v"+version+"/"+name,StringComparison.Ordinal)||
           !Regex.IsMatch(package.digest??"","^sha256:[0-9a-fA-F]{64}$"))
            throw new InvalidDataException("未找到可校验的 Windows 安装包，请稍后重试。");
        return new UpdateChannel(version,address,package.digest.Substring(7));
    }
    public byte[] Download(){return Fetch(uri,Limit);}
    internal void Extract(byte[] data,string stage){
        using(var sha=SHA256.Create()){
            string digest=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
            if(!String.Equals(digest,hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("更新包校验失败，已停止安装。");
        }
        using(var zip=new ZipArchive(new MemoryStream(data,false),ZipArchiveMode.Read)){
            if(zip.Entries.Count!=Files.Length||Files.Any(name=>zip.GetEntry(name)==null)||zip.Entries.Sum(x=>x.Length)>Limit)
                throw new InvalidDataException("安装包内容不完整。");
            foreach(var name in Files){
                var entry=zip.GetEntry(name);
                using(var input=entry.Open())
                using(var output=new FileStream(Path.Combine(stage,name),FileMode.CreateNew,FileAccess.Write)){
                    CopyLimited(input,output,entry.Length);
                    if(output.Length!=entry.Length)throw new InvalidDataException("更新文件长度异常。");
                }
            }
        }
        var app=FileVersionInfo.GetVersionInfo(Path.Combine(stage,Files[0]));
        if(app.ProductName!="Threadmark"||app.FileVersion!=Target+".0")throw new InvalidDataException("安装包版本不匹配。");
    }
    internal void Install(string executable,byte[] data,Action<string,string> launch){
        string root=Path.GetDirectoryName(executable);
        if(!String.Equals(Path.GetFileName(executable),Files[0],StringComparison.OrdinalIgnoreCase))
            throw new IOException("请将程序名恢复为「拾序.exe」后更新。");
        string key=Guid.NewGuid().ToString("N"),stage=Path.Combine(root,".threadmark-"+key);
        Directory.CreateDirectory(stage);
        var moved=new List<string>();var installed=new List<string>();
        try{
            Extract(data,stage);
            // Move the entry point last. Keep backups until the old process exits.
            foreach(string name in Files.Reverse()){
                string dest=Path.Combine(root,name);
                if(File.Exists(dest)){
                    File.Move(dest,Path.Combine(stage,name+".old"));moved.Add(name);
                }
                File.Move(Path.Combine(stage,name),dest);installed.Add(name);
            }
            launch(executable,key);
        }catch{
            foreach(string name in installed)File.Move(Path.Combine(root,name),Path.Combine(stage,name));
            foreach(string name in moved)File.Move(Path.Combine(stage,name+".old"),Path.Combine(root,name));
            Cleanup(stage,false);throw;
        }
    }
    static void Cleanup(string stage,bool previous){
        try{
            foreach(string f in Files)File.Delete(Path.Combine(stage,previous?f+".old":f));
            Directory.Delete(stage,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void Restart(string path,string key){
        var info=new ProcessStartInfo(path,"--after-update "+Process.GetCurrentProcess().Id+" "+key){
            WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false};
        using(var process=Process.Start(info)){
            if(process==null)throw new IOException("无法启动新版程序。");
        }
    }
    internal static void Finish(string[] args,string path){
        int pid;Guid key;
        if(args.Length!=3||args[0]!="--after-update"||!int.TryParse(args[1],out pid)||pid<=0||
           !Guid.TryParseExact(args[2],"N",out key))return;
        string stage=Path.Combine(Path.GetDirectoryName(path),".threadmark-"+key.ToString("N"));
        if(!File.Exists(Path.Combine(stage,Files[0]+".old"))||(File.GetAttributes(stage)&FileAttributes.ReparsePoint)!=0)return;
        try{using(var previous=Process.GetProcessById(pid)){if(!previous.WaitForExit(20000))return;}}
        catch(ArgumentException){}
        Cleanup(stage,true);
    }
}
partial class Desk {
    FrameworkElement UpdatePanel(Window win){
        var panel=G("* Auto");
        string currentLabel="当前版本 "+UpdateChannel.Current;
        var note=T(currentLabel+"　·　手动检查更新",12,Muted,false,true);
        Put(panel,Stack(T("软件更新",15,Ink,true),Space(note,0,4,10)));
        UpdateChannel available=null;Button button=null;
        button=B("检查更新",async ()=>{
            button.IsEnabled=false;
            try{
                if(available==null){
                    note.Text=currentLabel+"　·　正在检查…";
                    available=await Task.Run(()=>UpdateChannel.Check());
                    note.Text=available==null?currentLabel+"，已是最新版本":currentLabel+"　·　发现新版 "+available.Target;
                    button.Content=available==null?"重新检查":"更新并重启";
                    return;
                }
                note.Text="正在下载并校验 "+available.Target+"…";
                var bytes=await Task.Run(()=>available.Download());
                if(!win.IsVisible)return;
                FlushDraft();
                available.Install(exe,bytes,UpdateChannel.Restart);
                win.Close();Close();
            }catch(Exception err){
                available=null;button.Content="重试";
                note.Text=currentLabel+"　·　"+(err is WebException?"无法连接更新服务，请稍后重试。":
                    err is InvalidDataException?err.Message:"更新未完成，请检查目录写入权限及文件占用。");
            }finally{button.IsEnabled=true;}
        },Wash,Blue,12,7);
        button.VerticalAlignment=VerticalAlignment.Center;Put(panel,button,1);
        return Space(Box(panel,Faint,10,13),0,5);
    }
}
}
