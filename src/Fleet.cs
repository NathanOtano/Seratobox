using System;
using System.Collections.Generic;
using System.Linq;

// One lifetime per physical drive. Never rebuild a healthy neighbor on arrival or removal.
internal interface IVolume : IDisposable {
    bool Removed { get; }
    string Summary { get; }
}

internal sealed class Fleet {
    internal sealed class Slot {
        public Key Key;
        public string Letter;
        public IVolume Volume;
    }
    readonly Dictionary<string,Slot> active=new Dictionary<string,Slot>();
    readonly Dictionary<string,Key> suspended=new Dictionary<string,Key>();
    readonly Func<Key,string,int,IVolume> mount;
    int client;

    public Fleet(Func<Key,string,int,IVolume> create){ mount=create; }
    public Slot[] Slots { get { return active.Values.ToArray(); } }

    void Drop(Slot slot){
        slot.Volume.Dispose();
        active.Remove(slot.Key.Root);
    }

    public void Suspend(Slot slot){
        Slot current;
        if(!active.TryGetValue(slot.Key.Root,out current) || current!=slot)return;
        suspended[slot.Key.Root]=slot.Key;
        Drop(slot);
    }

    public void Resume(){suspended.Clear();}

    public string Update(IEnumerable<Key> keys,uint mask,int process){
        var present=keys.ToDictionary(k=>k.Root);
        var lines=new List<string>();
        foreach(var k in suspended.Values.ToArray())
            if(!present.ContainsKey(k.Root) || !k.Same(present[k.Root]))suspended.Remove(k.Root);
        foreach(var slot in Slots){
            try {
                Key current;
                if(process!=client || !present.TryGetValue(slot.Key.Root,out current) ||
                   !slot.Key.Same(current) || slot.Volume.Removed)Drop(slot);
            } catch(Exception e){lines.Add(slot.Key.Root+" retrait : "+e.Message);}
        }
        client=process;
        if(process!=0){
            // Reserve letters immediately, even before Windows refreshes the drive mask.
            foreach(var slot in Slots)mask|=1u<<(slot.Letter[0]-'A');
            foreach(var key in present.Values){
                if(suspended.ContainsKey(key.Root)){lines.Add(key.Root+" suspendue");continue;}
                if(active.ContainsKey(key.Root))continue;
                try {
                    string letter=Key.FreeLetter(mask);
                    var volume=mount(key,letter,process);
                    active.Add(key.Root,new Slot{Key=key,Letter=letter,Volume=volume});
                    mask|=1u<<(letter[0]-'A');
                } catch(Exception e){lines.Add(key.Root+" "+e.Message);}
            }
        }
        foreach(var slot in Slots)
            lines.Add(slot.Key.Root+" → "+slot.Letter+" "+slot.Volume.Summary);
        if(lines.Count==0)return process==0?"En attente de Serato DJ Pro.":"En attente de clés Rekordbox.";
        return String.Join(Environment.NewLine,lines);
    }
}
