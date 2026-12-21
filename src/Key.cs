using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;

internal sealed class Key {
    public readonly string Root;
    readonly uint serial;
    readonly string format;

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetVolumeInformation(string path,StringBuilder label,int size,out uint number,
        out uint max,out uint flags,StringBuilder fs,int length);
    [DllImport("kernel32.dll")] public static extern uint GetLogicalDrives();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetDriveType(string root);

    internal Key(string root,uint number,string fs){
        Root=root;
        serial=number;
        format=fs;
    }

    internal static bool Supported(uint kind,string fs){
        return kind==2 && (fs=="FAT" || fs=="FAT32" || fs=="EXFAT");
    }

    static Key Inspect(string root){
        uint number,max,flags;
        var fs=new StringBuilder(32);
        if(GetDriveType(root)!=2 ||
            !GetVolumeInformation(root,null,0,out number,out max,out flags,fs,32))return null;
        string type=fs.ToString().ToUpperInvariant();
        return Supported(2,type)?new Key(root,number,type):null;
    }

    internal bool Same(Key other){
        return other!=null && Root==other.Root && serial==other.serial && format==other.format;
    }

    public bool Present(){return Same(Inspect(Root));}

    internal static Key Select(IEnumerable<Key> drives){
        Key found=null;
        foreach(var drive in drives){
            if(drive==null || !File.Exists(Path.Combine(drive.Root,@"PIONEER\rekordbox\export.pdb")))continue;
            if(found!=null)throw new IOException("Plusieurs exports. Garde une seule clé, puis clique sur Reprendre.");
            found=drive;
        }
        return found;
    }

    public static Key Find(){
        var drives=new List<Key>();
        uint mask=GetLogicalDrives();
        for(int i=0;i<26;i++)
            if((mask&(1u<<i))!=0)drives.Add(Inspect((char)('A'+i)+@":\"));
        return Select(drives);
    }

    public static string FreeLetter(uint mask){
        if(mask!=0)
            foreach(char c in "RSTUVWXYZQPONMLKJIHGFED")
                if((mask&(1u<<(c-'A')))==0)return c+":";
        throw new IOException("Pas de lettre disponible.");
    }
}
