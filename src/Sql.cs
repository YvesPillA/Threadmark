using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Shixu {
internal sealed class Sql : IDisposable {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int len,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_bind_text16(IntPtr stmt,int n,[MarshalAs(UnmanagedType.LPWStr)] string text,int len,IntPtr d);
    [DllImport(Lib)] static extern int sqlite3_bind_blob(IntPtr stmt,int n,byte[] data,int len,IntPtr d);
    [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_blob(IntPtr stmt,int i);
    [DllImport(Lib)] static extern int sqlite3_column_bytes(IntPtr stmt,int i);
    [DllImport(Lib)] static extern long sqlite3_last_insert_rowid(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    IntPtr db;
    public Sql(string path,bool read=false) {
        Check(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,read?1:6,IntPtr.Zero));
        Check(sqlite3_busy_timeout(db,2500));
        Run("pragma trusted_schema=OFF"); Run("pragma cache_size=-2048");
    }
    void Check(int n){if(n!=0)throw new Exception(Marshal.PtrToStringUni(sqlite3_errmsg16(db))+" ("+n+")");}
    public int Last {get{return (int)sqlite3_last_insert_rowid(db);}}
    void Each(string sql,object[] p,Action<IntPtr> f) {
        IntPtr st;Check(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero));
        try{
            for(int i=0;i<p.Length;i++){
                var b=p[i] as byte[];
                Check(b==null?sqlite3_bind_text16(st,i+1,Convert.ToString(p[i]),-1,new IntPtr(-1)):sqlite3_bind_blob(st,i+1,b,b.Length,new IntPtr(-1)));
            }
            int n;while((n=sqlite3_step(st))==100)if(f!=null)f(st);
            if(n!=101)Check(n);
        }finally{sqlite3_finalize(st);}
    }
    public void Run(string sql,params object[] p){Each(sql,p,null);}
    public List<string[]> Rows(string sql,params object[] p){
        var list=new List<string[]>();
        Each(sql,p,st=>{var a=new string[sqlite3_column_count(st)];for(int i=0;i<a.Length;i++)a[i]=Marshal.PtrToStringUni(sqlite3_column_text16(st,i))??"";list.Add(a);});
        return list;
    }
    public string One(string sql,params object[] p){var a=Rows(sql,p);return a.Count==0?"":a[0][0];}
    public byte[] Blob(int id,bool thumb=false){
        byte[] data=null;Each(thumb?"select thumb from photos where id=?":"select data from files where id=?",new object[]{id},st=>{data=new byte[sqlite3_column_bytes(st,0)];if(data.Length>0)Marshal.Copy(sqlite3_column_blob(st,0),data,0,data.Length);});return data;
    }
    public void Tx(Action a){Run("begin immediate");try{a();Run("commit");}catch{Run("rollback");throw;}}
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
}
