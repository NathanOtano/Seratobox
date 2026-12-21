using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Threading;

internal static class Program {
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        try {
            string lib=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"WinFsp\bin\winfsp-msil.dll");
            if(!File.Exists(lib))throw new FileNotFoundException("WinFsp est requis sur ce PC. Installer WinFsp avec la prise en charge .NET.");
            var adapter=Assembly.LoadFrom(lib);
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>new AssemblyName(e.Name).Name=="winfsp-msil"?adapter:null;
            if(args.Length==1 && args[0]=="--self-test")return CheckRuntime();
            return Start(args);
        }catch(Exception e){
            if(args.Length==0 || args[0]!="--self-test")
                MessageBox.Show(e.Message,"Seratobox",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CheckRuntime(){
        using(var mutex=new Mutex(false,InstanceName))
            return typeof(Fsp.FileSystemHost).Assembly.GetName().Name=="winfsp-msil"?0:1;
    }
    const string InstanceName=@"Local\Seratobox";
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Start(string[] args){
        bool first;
        using(var mutex=new Mutex(true,InstanceName,out first)){
            if(!first){MessageBox.Show("Déjà ouvert. Regarde près de l’horloge.","Seratobox");return 2;}
            using(var app=new Session(args))Application.Run(app);
            return 0;
        }
    }
}
internal sealed class Session:ApplicationContext {
    NotifyIcon tray;
    System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Fleet fleet;
    readonly bool preview;
    string current="Seratobox";
    bool paused,done,busy;
    public Session(string[] args){
        if(args.Length>1 || (args.Length==1 && args[0]!="/full"))
            throw new ArgumentException("Expected /full or no arguments.");
        preview=args.Length==0;
        fleet=new Fleet(CreateVolume);
        {
            tray=new NotifyIcon{Icon=SystemIcons.Application,Text="Seratobox",Visible=true};
            var menu=new ContextMenuStrip();
            menu.Items.Add("État",null,(s,e)=>MessageBox.Show(current,"Seratobox"));
            menu.Items.Add("À propos",null,(s,e)=>MessageBox.Show(
                "Seratobox 0.1.0-alpha.2\nWinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos\nhttps://github.com/winfsp/winfsp","Seratobox"));
            var disconnect=new ToolStripMenuItem("Déconnecter une clé");
            menu.Items.Add(disconnect);
            menu.Opening+=(s,e)=>{
                while(disconnect.DropDownItems.Count>0)disconnect.DropDownItems[0].Dispose();
                foreach(var item in fleet.Slots){
                    var slot=item;
                    disconnect.DropDownItems.Add(slot.Key.Root+" "+slot.Key.Label+" → "+slot.Letter,null,(sender,ev)=>{
                        try{fleet.Suspend(slot);Tick();}
                        catch(Exception ex){Status(ex.Message);}
                    });
                }
                disconnect.Enabled=disconnect.DropDownItems.Count>0;
            };
            menu.Items.Add("Suspendre toutes les clés",null,(s,e)=>{paused=true;Tick();});
            menu.Items.Add("Reprendre",null,(s,e)=>{paused=false;fleet.Resume();Tick();});
            menu.Items.Add("Quitter",null,(s,e)=>Finish());
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=(s,e)=>MessageBox.Show(current,"Seratobox");
        }
        timer.Interval=3000;
        timer.Tick+=(s,e)=>Tick();
        timer.Start();
        Application.Idle+=First;
    }
    void First(object sender,EventArgs e){Application.Idle-=First;Tick();}
    void Status(string text){
        if(current==text)return;
        current=text;
        if(tray!=null){
            tray.Text="Seratobox • "+fleet.Slots.Length+" clé(s)";
            tray.ShowBalloonTip(3000,"Seratobox",text,ToolTipIcon.Info);
        }
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Entry {
        public uint Size,Usage,Id; public IntPtr Heap;
        public uint Module,Threads,Parent; public int Priority; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
    }
    [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr snapshot,ref Entry e);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr snapshot,ref Entry e);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    Process known;
    int Client(){
        if(known!=null){
            if(!known.HasExited)return known.Id;
            known.Dispose();known=null;
        }
        IntPtr snapshot=CreateToolhelp32Snapshot(2,0);
        if(snapshot==new IntPtr(-1))return 0;
        try{
            var entry=new Entry{Size=(uint)Marshal.SizeOf(typeof(Entry))};
            if(Process32FirstW(snapshot,ref entry))do{
                if(String.Equals(entry.Name,"Serato DJ Pro.exe",StringComparison.OrdinalIgnoreCase)){
                    try{
                        using(var me=Process.GetCurrentProcess()){
                            var other=Process.GetProcessById((int)entry.Id);
                            if(other.SessionId==me.SessionId && !other.HasExited){known=other;return known.Id;}
                            other.Dispose();
                        }
                    }catch(ArgumentException){}
                }
            }while(Process32NextW(snapshot,ref entry));
        }finally{CloseHandle(snapshot);}
        return 0;
    }
    sealed class Mounted : IVolume {
        public MusicDisk Disk;
        public Fsp.FileSystemHost Host;
        public bool Removed { get {return Disk.removed;} }
        public string Summary { get; set; }
        public void Dispose(){
            Disk.removed=true;
            Host.Unmount();
            Host.Dispose();
        }
    }

    IVolume CreateVolume(Key key,string letter,int client){
        var lib=new Library(key.Root,preview,key.Label);
        var disk=new MusicDisk(key,lib,client);
        if(!key.Present() || Client()!=client)throw new IOException("La clé ou Serato a changé.");
        var host=new Fsp.FileSystemHost(disk);
        try {
            host.FileSystemName="Seratobox";host.SectorSize=512;host.SectorsPerAllocationUnit=8;
            host.CasePreservedNames=true;host.UnicodeOnDisk=true;
            host.VolumeCreationTime=disk.stamp;
            host.VolumeSerialNumber=((uint)disk.stamp & 0xffffff00u) | key.Root[0];
            int rc=host.Mount(letter,null,false,4);
            if(rc<0)throw new IOException("Montage refusé : "+rc.ToString("X8"));
            return new Mounted{Disk=disk,Host=host,Summary=String.Format(
                "{0} • {1} • Titres : {2} • Playlists : {3} • BPM absents : {4}",
                key.Label,preview?"Aperçu":"Complet",lib.Songs.Count,lib.Lists,lib.MissingTempo)};
        }catch{host.Dispose();throw;}
    }

    void Tick(){
        if(done || busy)return;
        busy=true;
        try{
            int client=paused?0:Client();
            timer.Interval=client==0?12000:3000;
            uint mask=Key.GetLogicalDrives();
            if(client!=0 && mask==0){Status("Lecture des volumes indisponible.");return;}
            var keys=client==0?new System.Collections.Generic.List<Key>():Key.Find(mask);
            string result=fleet.Update(keys,mask,client);
            Status(paused && fleet.Slots.Length==0?"Toutes les clés sont suspendues.":result);
        }catch(Exception e){Status(e.Message);}
        finally{busy=false;}
    }

    void Finish(){
        if(done)return;done=true;timer.Stop();fleet.Update(new Key[0],0,0);if(known!=null)known.Dispose();
        if(tray!=null){tray.Visible=false;tray.Dispose();}
        ExitThread();
    }
}
