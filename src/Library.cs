using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

internal sealed class Library {
    public sealed class Audio {
        public int Id,Tempo,Duration;
        public string Name,Artist,Key,Path,Virtual;
        public uint Size;
    }
    sealed class ListRow {
        internal int Id,Parent,Position;
        internal string Name;
        internal bool Folder;
        internal List<KeyValuePair<int,int>> Items=new List<KeyValuePair<int,int>>();
    }
    public Dictionary<int,Audio> Songs=new Dictionary<int,Audio>();
    public Dictionary<string,byte[]> Meta=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int,string> Crates=new Dictionary<int,string>();
    public int Folders,Lists,Empty,Entries,MissingTempo,Renamed;
    public string Hash;
    byte[] data;
    int U(int pos){return BitConverter.ToInt32(data,pos);}
    int H(int pos){return BitConverter.ToUInt16(data,pos);}
    string Text(int p){
        int flag=data[p];
        if((flag&1)!=0)return Encoding.ASCII.GetString(data,p+1,(flag>>1)-1);
        return (flag==144?Encoding.Unicode:Encoding.GetEncoding(28591)).GetString(data,p+4,H(p+1)-4).TrimEnd('\0');
    }
    IEnumerable<int> Rows(int type){
        if(U(4)!=4096 || U(8)<1 || U(8)>100)throw new InvalidDataException("Catalogue non compatible.");
        for(int i=0;i<U(8);i++){
            int t=28+i*16;
            if(U(t)!=type)continue;
            int page=U(t+8),last=U(t+12);
            var seen=new HashSet<int>();
            for(;;){
                if(!seen.Add(page)||page<1||page>=data.Length/4096)throw new InvalidDataException("Page invalide.");
                int p=page*4096;
                if(U(p+8)!=type)throw new InvalidDataException("Incorrect page type.");
                if((data[p+27]&64)==0){
                    int count=H(p+24)&8191;
                    if(count>1808)throw new InvalidDataException("Trop de lignes.");
                    for(int j=0;j<count;j++){
                        int end=p+4096-36*(j/16);
                        if((H(end-4)&(1<<(j%16)))==0)continue;
                        int off=40+H(end-6-2*(j%16));
                        if(off>=4096-36*((count+15)/16))throw new InvalidDataException("Décalage invalide.");
                        yield return p+off;
                    }
                }
                if(page==last)break;
                page=U(p+12);
            }
        }
    }
    static string Safe(string name,int max){
        string s=Regex.Replace(name,@"[\\/:*?""<>|\x00-\x1f]"," ").Replace("%%","% %").Trim(' ','.');
        if(s.Length>max)s=s.Substring(0,Char.IsHighSurrogate(s[max-1])?max-1:max).TrimEnd(' ','.');
        if(s.Length==0)s="Sans titre";
        if(Regex.IsMatch(s,@"^(CON|AUX|PRN|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))s="_"+s;
        return s;
    }
    static byte[] BE(uint n){return new byte[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n};}
    static void Block(BinaryWriter w,string tag,byte[] b){
        w.Write(Encoding.ASCII.GetBytes(tag)); w.Write(BE((uint)b.Length)); w.Write(b);
    }
    static void Field(BinaryWriter w,string tag,string s){
        if(!String.IsNullOrEmpty(s))Block(w,tag,Encoding.BigEndianUnicode.GetBytes(s));
    }
    static byte[] Record(Action<BinaryWriter> fill){
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){fill(w);return m.ToArray();}
    }
    static byte[] Track(Audio a){
        return Record(w=>{
            Field(w,"ttyp",System.IO.Path.GetExtension(a.Virtual).Substring(1));
            Field(w,"pfil",a.Virtual);
            Field(w,"tsng",a.Name);Field(w,"tart",a.Artist);
            if(a.Tempo>0)Field(w,"tbpm",(a.Tempo/100m).ToString("F2",CultureInfo.InvariantCulture));
            Field(w,"tkey",a.Key);
            Field(w,"tlen",String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}.00",a.Duration/60,a.Duration%60));
            Block(w,"ufsb",BE(a.Size));
        });
    }
    static byte[] Crate(IEnumerable<byte[]> rows){
        return Record(w=>{Field(w,"vrsn","1.0/Serato ScratchLive Crate");foreach(var b in rows)Block(w,"otrk",b);});
    }
    public Library(string root,bool small,string label=""){
        string drive=Path.GetFullPath(root).Substring(0,1).ToUpperInvariant();
        // Only classic exports. Reject oversized catalogs before allocating memory.
        string pdb=Path.Combine(root,@"PIONEER\rekordbox\export.pdb");
        var fi=new FileInfo(pdb);
        if(fi.Length<4096||fi.Length>134217728)throw new InvalidDataException("Taille du catalogue inattendue.");
        using(var f=new FileStream(pdb,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            data=new BinaryReader(f).ReadBytes((int)fi.Length);
            if(data.Length!=fi.Length)throw new IOException("Catalogue interrompu.");
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                var hash=sha.ComputeHash(data);
                f.Position=0;
                if(!hash.SequenceEqual(sha.ComputeHash(f)))throw new IOException("Export en cours. Réessayer après la synchronisation.");
                Hash=BitConverter.ToString(hash).Replace("-","");
            }
        }
        var artist=Rows(2).ToDictionary(p=>U(p+4),p=>Text(p+(H(p)==100?H(p+10):data[p+9])));
        var keys=Rows(5).ToDictionary(p=>U(p),p=>Text(p+8));
        var all=new Dictionary<int,ListRow>();
        foreach(int p in Rows(7)){
            var row=new ListRow{Id=U(p+12),Parent=U(p),Position=U(p+8),Folder=U(p+16)!=0,Name=Text(p+20)};
            if(all.Count>=20000)throw new InvalidDataException("Too many playlists.");
            all.Add(row.Id,row);
        }
        var sample=new List<int>();
        foreach(int p in Rows(0)){
            int id=U(p+72);
            if(small && sample.Count==3)break;
            if(id<=0)throw new InvalidDataException("Invalid track ID.");
            string title=Text(p+H(p+128)),path=Text(p+H(p+134));
            if(path.Length>250 || !path.StartsWith("/Contents/",StringComparison.OrdinalIgnoreCase)||path.Split('/').Skip(1).Any(x=>Regex.IsMatch(x,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)( *\.|$)",RegexOptions.IgnoreCase)||x.Length==0||x.EndsWith(".")||x.EndsWith(" ")||x.IndexOfAny(Path.GetInvalidFileNameChars())>=0))
                throw new InvalidDataException("Chemin invalide : "+id);
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(!new[]{".aiff",".aif",".wav",".mp3",".flac",".m4a"}.Contains(ext))throw new InvalidDataException("Format inconnu : "+id);
            string who,key;
            artist.TryGetValue(U(p+68),out who);keys.TryGetValue(U(p+32),out key);
            if(title=="")title=Path.GetFileNameWithoutExtension(path);
            var a=new Audio{Id=id,Tempo=U(p+56),Duration=H(p+84),Size=(uint)U(p+16),Name=title,Artist=who,Key=key,
                Path=Path.Combine(root,path.Substring(1).Replace('/','\\')),
                Virtual="Contents/"+drive+"/"+Hash.Substring(0,12)+"/"+id+"/"+Safe((String.IsNullOrEmpty(who)?"":who+" - ")+title,100)+ext};
            if(a.Size==0)a.Size=checked((uint)new FileInfo(a.Path).Length);
            if(a.Tempo==0)MissingTempo++;
            if(Songs.Count>=100000)throw new InvalidDataException("Too many tracks.");
            Songs.Add(id,a);
            if(small)sample.Add(id);
        }
        if(Songs.Count==0)throw new InvalidDataException("Catalogue vide.");
        if(small){
            all.Clear();var row=new ListRow{Id=1,Name="Preview"};
            foreach(int id in sample)row.Items.Add(new KeyValuePair<int,int>(row.Items.Count,id));
            all.Add(1,row);
        }else foreach(int p in Rows(8)){
            if(++Entries>1000000)throw new InvalidDataException("Too many playlist entries.");
            all[U(p+8)].Items.Add(new KeyValuePair<int,int>(U(p),U(p+4)));
        }
        Entries=0;
        data=null;
        Meta.Add(@"_Serato_\database V2",Record(w=>{
            Field(w,"vrsn","2.0/Serato Scratch LIVE Database");
            foreach(var a in Songs.Values)Block(w,"otrk",Track(a));
        }));
        var paths=Songs.ToDictionary(x=>x.Key,x=>Record(w=>Field(w,"ptrk",x.Value.Virtual)));
        const string prefix=@"_Serato_\Subcrates\";
        string parent=(small?"Preview ":"Seratobox ")+drive+" "+Safe(String.IsNullOrWhiteSpace(label)?"USB":label,20)+" "+Hash.Substring(0,8);
        Meta.Add(prefix+parent+".crate",Crate(new byte[0][]));
        var resolved=new Dictionary<int,string>{{0,parent}};
        var taken=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var order=new List<string>();
        foreach(var x in all.Values.OrderBy(x=>x.Position).ThenBy(x=>x.Id)){
            var stack=new Stack<ListRow>();var cur=x;
            while(!resolved.ContainsKey(cur.Id)){
                stack.Push(cur);
                if(stack.Count>64)throw new InvalidDataException("Cycle de dossiers.");
                if(cur.Parent==0)break;
                cur=all[cur.Parent];
            }
            while(stack.Count>0){
                var r=stack.Pop();string head=resolved[r.Parent]+"%%";
                int max=200-head.Length;
                if(max<12)throw new InvalidDataException("Arborescence trop longue.");
                string name=head+Safe(r.Name,max);
                if(!taken.Add(name)){
                    name=head+Safe(r.Name,max-11)+"-"+r.Id;
                    if(!taken.Add(name))throw new InvalidDataException("Collision de playlists.");
                }
                if(name!=head+r.Name)Renamed++;
                resolved.Add(r.Id,name);
            }
            string file=prefix+resolved[x.Id]+".crate";
            var ids=x.Items.OrderBy(y=>y.Key).Select(y=>y.Value).ToArray();
            if(x.Folder)Folders++;else{Lists++;if(ids.Length==0)Empty++;}
            Entries+=ids.Length;
            Meta.Add(file,Crate(ids.Select(id=>paths[id])));
            Crates.Add(x.Id,file);
        }
    }
}
