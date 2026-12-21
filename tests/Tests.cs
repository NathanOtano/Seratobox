using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;

class Tests {
    static int checks;
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK "+label);
        checks++;
    }

    static void Reject(Action test,string label){
        try {test();}
        catch(IOException){Check(true,label);return;}
        catch(InvalidDataException){Check(true,label);return;}
        throw new Exception(label);
    }

    // Small synthetic catalog. Each table fits in one page with one row group.
    static byte[] data;
    static void Int(int p,int n){BitConverter.GetBytes(n).CopyTo(data,p);}
    static void Short(int p,int n){BitConverter.GetBytes((ushort)n).CopyTo(data,p);}
    static void Text(int p,string s){
        byte[] bytes=Encoding.Unicode.GetBytes(s);
        data[p]=144;
        Short(p+1,bytes.Length+4);
        bytes.CopyTo(data,p+4);
    }

    static int Row(int page,int type,int index){
        int table=28+(page-1)*16;
        Int(table,type);Int(table+8,page);Int(table+12,page);
        int start=4096*page,end=start+4096;
        Int(start+8,type);Short(start+24,index+1);
        Short(end-4,(2<<index)-1);Short(end-6-index*2,512*index);
        return start+40+index*512;
    }

    static void Fixture(string root,string path){
        data=new byte[4096*6];
        Int(4,4096);Int(8,5);
        for(int i=0;i<4;i++){
            int p=Row(1,0,i);
            Int(p+72,71+i);Int(p+68,1);Int(p+32,9);
            Int(p+56,i==3?0:12345);Int(p+16,16);
            Short(p+128,152);Short(p+134,220);
            Text(p+152,"Été "+i);Text(p+220,path+i+".mp3");
        }
        int a=Row(2,2,0);Int(a+4,1);data[a+9]=12;Text(a+12,"Demo");
        int k=Row(3,5,0);Int(k,9);Text(k+8,"Am");
        int f=Row(4,7,0);Int(f+12,1);Int(f+16,1);Text(f+20,"Folder");
        int playlist=Row(4,7,1);Int(playlist,1);Int(playlist+12,2);Text(playlist+20,"Set");
        for(int i=0;i<2;i++){
            int p=Row(5,8,i);
            Int(p,2-i);Int(p+4,71+i);Int(p+8,2);
        }
        var dir=Directory.CreateDirectory(Path.Combine(root,"PIONEER","rekordbox"));
        File.WriteAllBytes(Path.Combine(dir.FullName,"export.pdb"),data);
    }

    sealed class FakeVolume : IVolume {
        public bool Removed {get;set;}
        public bool Closed;
        public string Summary { get {return "ok";} }
        public void Dispose(){Closed=true;}
    }

    static void TestFleet(){
        var a=new Key("first",1,"FAT32","DJ");
        var b=new Key("second",1,"FAT32","DJ");
        var bad=new Key("bad",3,"EXFAT");
        uint mask=0x7f;
        var fleet=new Fleet((key,letter,pid)=>{
            if(key==bad)throw new IOException("invalid export");
            return new FakeVolume();
        });
        fleet.Update(new[]{a},mask,42);
        var first=fleet.Slots.Single();
        string report=fleet.Update(new[]{a,bad,b},mask,42);
        var second=fleet.Slots.Single(x=>x.Key==b);
        Check(report.Contains("invalid export") && fleet.Slots.Length==2,"bad export isolated");
        Check(first.Letter!=second.Letter && fleet.Slots.Contains(first),"hot add with matching labels");
        fleet.Update(new[]{b,a},mask,42);
        Check(fleet.Slots.Contains(second) && fleet.Slots.Contains(first),"stable across reorder");
        fleet.Suspend(first);
        fleet.Update(new[]{a,b},mask,42);
        Check(fleet.Slots.Single()==second && ((FakeVolume)first.Volume).Closed,"per-drive disconnect");
        fleet.Update(new[]{b},mask,42);
        fleet.Update(new[]{a,b},mask,42);
        Check(fleet.Slots.Length==2 && fleet.Slots.Contains(second),"reconnect");
        fleet.Update(new[]{b},mask,42);
        Check(fleet.Slots.Single()==second && !((FakeVolume)second.Volume).Closed,"neighbor stays mounted");
        fleet.Update(new[]{a,b},uint.MaxValue,42);
        Check(fleet.Slots.Single()==second,"letter exhaustion preserves existing drive");
        var replacement=new Key(b.Root,99,"EXFAT");
        fleet.Update(new[]{replacement},mask,42);
        Check(((FakeVolume)second.Volume).Closed && fleet.Slots.Single().Key==replacement,"replacement");
        var previous=(FakeVolume)fleet.Slots[0].Volume;
        previous.Removed=true;
        fleet.Update(new[]{replacement,a},mask,42);
        Check(previous.Closed && fleet.Slots.Length==2,"read failure recovery");
        fleet.Update(new Key[0],mask,0);
        Check(fleet.Slots.Length==0,"client exit");
    }

    static void Run(string temp){
        string one=Path.Combine(temp,"one"),two=Path.Combine(temp,"two");
        var a=new Key(one,11,"FAT32");
        var b=new Key(two,14,"EXFAT");
        Check(Key.Supported(2,"FAT") && Key.Supported(2,"FAT32") && Key.Supported(2,"EXFAT"),"removable formats");
        Check(!Key.Supported(3,"FAT32") && !Key.Supported(2,"NTFS"),"other drives ignored");
        Check(Key.Select(new[]{a,b}).Count==0,"no classic export");
        Fixture(two,"/Contents/demo");
        Check(Key.Select(new[]{a,b}).Single()==b,"second drive");
        Fixture(one,"/Contents/demo");
        Check(Key.Select(new[]{a,b}).Count==2,"both exports accepted");
        TestFleet();
        Check(!a.Same(null) && !a.Same(new Key(one,12,"FAT32")) && a.Same(new Key(one,11,"FAT32")),"removal and replacement");
        Check(Key.FreeLetter(1u<<17)=="S:","occupied drive");
        Reject(()=>Key.FreeLetter(uint.MaxValue),"all letters taken");
        var preview=new Library(one,true);
        Check(preview.Songs.Count==3 && preview.Entries==3,"preview");
        var lib=new Library(one,false);
        Check(lib.Songs.Count==4 && lib.MissingTempo==1,"full catalog without audio reads");
        string db=Encoding.BigEndianUnicode.GetString(lib.Meta[@"_Serato_\database V2"]);
        Check(db.Contains("123.45") && db.Contains("Été 0") && db.Contains("Demo") && db.Contains("Am"),"Unicode and BPM");
        string crate=lib.Crates[2];
        Check(crate.EndsWith("%%Folder%%Set.crate"),"nesting");
        string list=Encoding.BigEndianUnicode.GetString(lib.Meta[crate]);
        Check(list.IndexOf("/72/")>=0 && list.IndexOf("/72/")<list.IndexOf("/71/"),"playlist order");
        Fixture(two,"/Contents/../");
        Reject(()=>new Library(two,false),"non-canonical path");
        File.WriteAllBytes(Path.Combine(two,"PIONEER","rekordbox","export.pdb"),new byte[20]);
        Reject(()=>new Library(two,false),"truncated export");
    }

    static void Main(){
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try {Run(temp.FullName);Console.WriteLine("{0} checks passed",checks);}
        finally {temp.Delete(true);}
    }
}
