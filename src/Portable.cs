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
    Fsp.FileSystemHost host;
    MusicDisk disk;
    readonly bool preview;
    string current="Seratobox";
    Key source;
    uint letters;
    int lastClient=-1,iteration;
    bool paused,done;
    public Session(string[] args){
        if(args.Length>1 || (args.Length==1 && args[0]!="/full"))
            throw new ArgumentException("Expected /full or no arguments.");
        preview=args.Length==0;
        {
            tray=new NotifyIcon{Icon=SystemIcons.Application,Text="Seratobox",Visible=true};
            var menu=new ContextMenuStrip();
            menu.Items.Add("État",null,(s,e)=>MessageBox.Show(current,"Seratobox"));
            menu.Items.Add("À propos",null,(s,e)=>MessageBox.Show(
                "Seratobox 0.1.0-alpha.1\nWinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos\nhttps://github.com/winfsp/winfsp","Seratobox"));
            menu.Items.Add("Déconnecter et suspendre",null,(s,e)=>{paused=true;Unmount();Status("Suspendu. Décharge les pistes avant tout retrait.");});
            menu.Items.Add("Reprendre / actualiser",null,(s,e)=>{if(host==null){paused=false;lastClient=-1;Tick();}else Status("Décharge les pistes puis suspends avant actualisation.");});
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
        current=text;
        if(tray!=null){
            tray.Text=text.Substring(0,Math.Min(text.Length,60));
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
    void Tick(){
        if(done)return;
        try{
            int client=Client();
            timer.Interval=client==0?12000:3000;
            uint now=Key.GetLogicalDrives();
            if(host!=null){
                if(!source.Present()||disk.removed||client!=lastClient){
                    Unmount();lastClient=-1;
                    Status("Volume retiré. En attente du support Rekordbox et de Serato.");
                }
                return;
            }
            if(paused || (lastClient==client && letters==now && ++iteration%10!=0))return;
            letters=now;lastClient=client;
            if(client==0){
                if(current!="En attente de Serato DJ Pro.")Status("En attente de Serato DJ Pro.");
                return;
            }
            source=Key.Find();
            if(source==null){
                const string waiting="En attente d'une clé Rekordbox compatible.";
                if(current!=waiting)Status(waiting);
                return;
            }
            string letter=Key.FreeLetter(now);
            var lib=new Library(source.Root,preview);
            disk=new MusicDisk(source,lib,client);
            if(!source.Present()||Client()!=client)throw new IOException("La clé ou Serato a changé.");
            host=new Fsp.FileSystemHost(disk);
            host.FileSystemName="Seratobox";host.SectorSize=512;host.SectorsPerAllocationUnit=8;
            host.CasePreservedNames=true;host.UnicodeOnDisk=true;
            host.VolumeCreationTime=disk.stamp;host.VolumeSerialNumber=(uint)disk.stamp;
            int rc=host.Mount(letter,null,false,4);
            if(rc<0)throw new IOException("Montage refusé : "+rc.ToString("X8"));
            Status(String.Format(letter+(preview?" Aperçu":" Complet")+" • Titres : {0} • Playlists : {1} • BPM absents : {2}",lib.Songs.Count,lib.Lists,lib.MissingTempo));

        }catch(Exception e){
            Unmount();paused=true;
            Status("En pause. "+e.Message);
        }
    }
    void Unmount(){
        if(host!=null){
            host.Unmount();host.Dispose();host=null;
        }
        disk=null;
    }
    void Finish(){
        if(done)return;done=true;timer.Stop();Unmount();if(known!=null)known.Dispose();
        if(tray!=null){tray.Visible=false;tray.Dispose();}
        ExitThread();
    }
}
