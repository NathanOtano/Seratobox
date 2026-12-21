using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Info=Fsp.Interop.FileInfo;

internal sealed class MusicDisk : Fsp.FileSystemBase {
    const int Gone=unchecked((int)0xc000009d), Denied=unchecked((int)0xc0000022),
        Missing=unchecked((int)0xc0000034), End=unchecked((int)0xc0000011);
    sealed class Node {
        public MusicDisk Owner;
        public string Name;
        public int Id; public ulong Size;
        public byte[] Meta;public string FileName;public ulong Index;
        public List<Node> Children;
    }
    readonly Dictionary<string,Node> files=new Dictionary<string,Node>(StringComparer.OrdinalIgnoreCase);
    public volatile bool removed;
    void Add(string name, int id, ulong size, byte[] meta=null,string source=null) {
        if(name.Split('\\').Skip(1).Any(x=>x==".." || x=="." || x=="" || x.Contains(":")))
            throw new ArgumentException();
        for(int i=1;i<name.Length;i++)
            if(name[i]=='\\' && !files.ContainsKey(name.Substring(0,i)))
                Add(name.Substring(0,i),-1,0);
        var n=new Node{Owner=this,Name=name,Id=id,Size=size,Meta=meta,FileName=source,Index=(ulong)files.Count+1};
        files.Add(name,n);
        var parent=files[Path.GetDirectoryName(name)];
        if(parent.Children==null)parent.Children=new List<Node>();
        parent.Children.Add(n);
    }
    public long AudioBytes,MetaBytes,SeratoOpens,SeratoCrates,SeratoDb;
    public int Client;
    readonly Key source;
    readonly byte[] security=Security();
    ulong total;
    public MusicDisk(Key key,Library lib,int client) {
        Client=client;source=key;
        files.Add("\\",new Node{Owner=this,Name="\\",Id=-1,Index=1});
        foreach(var t in lib.Songs.Values){
            Add("\\"+t.Virtual.Replace('/','\\'),t.Id,t.Size,null,t.Path);total+=t.Size;
        }
        foreach(var f in lib.Meta){
            Add("\\"+f.Key,0,(ulong)f.Value.Length,f.Value);total+=(ulong)f.Value.Length;
        }
        foreach(var n in files.Values)if(n.Children!=null)n.Children.Sort((x,y)=>StringComparer.OrdinalIgnoreCase.Compare(x.Name,y.Name));
    }
    public override int GetFileInfo(object node,object desc,out Info info) {
        info=new Info();
        Node n=node as Node;
        if(removed || n==null || n.Owner!=this)return Gone;
        info.CreationTime=info.LastAccessTime=info.LastWriteTime=info.ChangeTime=stamp;
        info.IndexNumber=n.Index;
        info.FileAttributes=n.Id<0?16u:1u;
        info.FileSize=n.Size;
        info.AllocationSize=(info.FileSize+4095)&~4095UL;
        return 0;
    }
    public override int Open(string path,uint options,uint access,out object node,out object desc,out Info info,out string norm) {
        Node n;
        node=desc=null;norm=null;info=new Info();
        if(removed)return Gone;
        if(!files.TryGetValue(path,out n))return Missing;
        if((access&6)!=0)return Denied;
        if(GetOperationProcessId()==Client) {
            System.Threading.Interlocked.Increment(ref SeratoOpens);
            if(path.EndsWith(".crate",StringComparison.OrdinalIgnoreCase))System.Threading.Interlocked.Increment(ref SeratoCrates);
            if(path.EndsWith("database V2",StringComparison.OrdinalIgnoreCase))System.Threading.Interlocked.Increment(ref SeratoDb);
        }
        node=n;norm=n.Name;
        return GetFileInfo(n,null,out info);
    }
    public override bool ReadDirectoryEntry(object node,object desc,string pattern,string marker,ref object context,out string name,out Info info) {
        Node parent=(Node)node;
        name=null;info=new Info();
        if(removed || parent.Owner!=this || parent.Id>=0)return false;
        if(parent.Children==null)return false;
        int idx=context==null?0:(int)context;
        if(context==null && marker!=null)
            while(idx<parent.Children.Count && StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(parent.Children[idx].Name),marker)<=0)idx++;
        if(idx>=parent.Children.Count)return false;
        Node child=parent.Children[idx];context=idx+1;name=Path.GetFileName(child.Name);
        return GetFileInfo(child,null,out info)==0;
    }
    [ThreadStatic] static byte[] buffer;
    public override int Read(object node,object desc,IntPtr buf,ulong offset,uint len,out uint done) {
        done=0;Node n=node as Node;
        if(removed || n==null || n.Owner!=this)return Gone;
        if(n.Id<0)return Denied;
        if(offset>=n.Size)return End;
        int count=(int)Math.Min(Math.Min(len,1048576u),n.Size-offset);
        if(n.Meta!=null){
            Marshal.Copy(n.Meta,(int)offset,buf,count);
            System.Threading.Interlocked.Add(ref MetaBytes,count);
        }else try{
            if(!source.Present()){removed=true;return Gone;}
            if(buffer==null)buffer=new byte[1048576];
            using(var f=new FileStream(n.FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.RandomAccess)){
                if((ulong)f.Length!=n.Size)return unchecked((int)0xc0000098);
                f.Position=(long)offset;
                int at=0;
                while(at<count){int got=f.Read(buffer,at,count-at);if(got==0)return Gone;at+=got;}
            }
            if(removed || !source.Present())return Gone;
            Marshal.Copy(buffer,0,buf,count);
            System.Threading.Interlocked.Add(ref AudioBytes,count);
        }catch(IOException){return Gone;}catch(UnauthorizedAccessException){return Denied;}
        done=(uint)count;return 0;
    }
    public readonly ulong stamp=(ulong)DateTime.UtcNow.ToFileTimeUtc();
    public override int GetVolumeInfo(out Fsp.Interop.VolumeInfo v) {
        v=new Fsp.Interop.VolumeInfo();v.TotalSize=total+1048576;v.FreeSize=0;v.SetVolumeLabel("SERATOBOX_"+source.Root[0]);return 0;
    }
    public override int GetSecurityByName(string path,out uint attr,ref byte[] sd) {
        attr=0;Node n;
        if(!files.TryGetValue(path,out n))return Missing;
        attr=n.Id<0?16u:1u;
        if(sd!=null)sd=(byte[])security.Clone();
        return 0;
    }
    static byte[] Security(){
        var s=new System.Security.AccessControl.RawSecurityDescriptor("O:SYG:SYD:P(A;;FRFX;;;WD)");
        var b=new byte[s.BinaryLength];s.GetBinaryForm(b,0);return b;
    }
    public override int GetSecurity(object n,object d,ref byte[] sd){sd=(byte[])security.Clone();return 0;}
    public override int Write(object node,object desc,IntPtr buf,ulong offset,uint len,bool append,bool constrained,out uint done,out Info info) {
        done=0;info=new Info();return Denied;
    }
}
