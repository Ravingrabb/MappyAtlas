using System;
using System.IO;
using System.Linq;

class CheckProfiles {
    static void Require(bool ok) { if (!ok) throw new Exception("Test failed"); }
    static void Main() {
        string dir=Path.Combine(Path.GetTempPath(),"AtlasTest-"+Guid.NewGuid().ToString("N"));
        var p=new Profiles(dir);
        try {
            Require(!p.Ready && !p.Testing);
            Directory.CreateDirectory(Path.Combine(p.Live,"nested"));
            File.WriteAllText(Path.Combine(p.Live,"System.config.json"),"original");
            File.WriteAllText(Path.Combine(p.Live,"nested","flags"),"data");
            p.Start();
            Require(!Directory.Exists(p.Live) && p.Testing);
            Directory.CreateDirectory(p.Live);
            File.WriteAllText(Path.Combine(p.Live,"System.config.json"),"test");
            try { p.Start(); throw new Exception("Re-entry allowed"); } catch(IOException) {}
            new Profiles(dir).Restore();
            Require(!p.Testing && File.ReadAllText(Path.Combine(p.Live,"System.config.json"))=="original");
            Require(File.ReadAllText(Path.Combine(p.Live,"nested","flags"))=="data");
            Require(Directory.GetFiles(p.Root,"System.config.json",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x)=="test"));
            Require(Directory.GetFiles(p.Root,"System.config.json",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x)=="original"));
            p.Start();
            p.Restore();
            Require(p.Ready && !p.Testing);
            Console.WriteLine("Passed: backup, clean start, duplicate prevention, restart, restore, test archive, empty test.");
        } finally {
            if (Directory.Exists(dir) && Path.GetDirectoryName(dir).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\') && Path.GetFileName(dir).StartsWith("AtlasTest-"))
                Directory.Delete(dir,true);
        }
    }
}
