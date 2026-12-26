using System;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using FluxDeck;
class CheckActions {
    static int checks;
    static void Check(bool success, string message) {
        if (!success) throw new Exception(message);
        ++checks;
    }
    static void Valid(string kind, string target, bool valid) {
        string err = Actions.Validate(kind, target);
        Check((err == null) == valid, kind+" / "+target+" / "+err);
    }
    [STAThread] static void Main() {
        foreach (var k in "none mic mute louder quieter play next prev sound mixer spotify".Split(' ')) Valid(k,null,true);
        Valid("garbage",null,false); Valid(null,null,false);
        string path = Path.Combine(Layout.DataDir, "Synthetic files ü");
        Directory.CreateDirectory(path);
        Environment.SetEnvironmentVariable("FLUXDECK_FIXTURES",path);
        string fake = Path.Combine(path,"Test.exe");
        string link = Path.Combine(path,"Demo.lnk");
        File.WriteAllBytes(fake,new byte[0]);
        File.WriteAllBytes(link,new byte[0]);
        foreach (var x in new [] { fake,link,@"%FLUXDECK_FIXTURES%\Test.exe","\""+fake+"\"" }) Valid("app",x,true);
        foreach (var x in new [] { fake+" /p",fake+":extra.exe",fake+@"\bad.exe","https://example.invalid/file.exe",
            @"\\invalid\share\file.exe",null,"Test.exe",Path.Combine(path,"demo.bat"),
            Path.Combine(path,"missing.exe"),@"..\demo.exe","file:///Test.exe" }) Valid("app",x,false);
        foreach (var x in new [] { path,"%FLUXDECK_FIXTURES%",path.Replace('\\','/'),Layout.DataDir }) Valid("folder",x,true);
        foreach (var x in new [] { fake,null,".:folder","relative",@".",@"\\invalid\share\folder","file:///Test","%FLUXDECK_FIXTURES%"+"\0" }) Valid("folder",x,false);
        foreach (var x in new [] { "https://example.com", "http://127.0.0.1:8000/player?game=x#stream", "https://example.invalid/stream", "https://example.com/a%20b" }) Valid("web",x,true);
        foreach (var x in new [] { "file:///Test.exe", "javascript:void(0)", "http:", "ftp://test", "mailto:joe", null, "example.com", "https://example.com\na", "http://example .com", "ssh://example.com" }) Valid("web",x,false);
        foreach (var x in new [] { "Win+Shift+S", "Win+D", "Win+Tab", "Ctrl+Shift+Esc", "Ctrl+Alt+F13", "Ctrl + Shift + f8", "Return", "ctrl+DOWN", "Ctrl+Win+Alt+Shift+F24", "0", "7" }) Valid("key",x,true);
        foreach (var x in new [] { "Win+Shift", "Ctrl+", "Ctrl++Shift+F5", "Ctrl+Ctrl+B", "ctrl+CONTROL+B", "1+2", "Key.Bad", "F0", "F25", "", null, "1234", "A,B", "+", "Win+Ctrl+Alt+Shift+Win+Z" }) Valid("key",x,false);
        Check(Actions.Chord(Key.Escape, ModifierKeys.Shift | ModifierKeys.Control)=="Ctrl+Shift+Esc","Esc");
        Check(Actions.Chord(Key.F8, ModifierKeys.Shift | ModifierKeys.Control)=="Ctrl+Shift+F8","F8");
        Check(Actions.Chord(Key.S, ModifierKeys.Windows | ModifierKeys.Shift)=="Win+Shift+S","Win+Shift+S");
        Check(Actions.Chord(Key.D9, ModifierKeys.Alt)=="Alt+9","D9");
        Check(Actions.Chord(Key.Down, ModifierKeys.None)=="Down","Down");
        foreach (Key k in new Key[]{ Key.None, Key.LeftCtrl, Key.RightCtrl, Key.LeftAlt, Key.RightAlt, Key.LeftShift, Key.RightShift, Key.LWin, Key.RWin, Key.System }) Check(Actions.Chord(k, ModifierKeys.Control)==null, k.ToString());
        int supported=0;
        foreach (Key k in Enum.GetValues(typeof(Key))) {
            for (int i=0; i<16; i++) {
                string name = Actions.Chord(k, (ModifierKeys)i);
                if (name!=null) {
                    Valid("key",name,true);
                    ++supported;
                }
            }
        }
        var flags=BindingFlags.NonPublic|BindingFlags.Static;
        var t=typeof(Actions);
        var input=t.GetNestedType("Input",BindingFlags.NonPublic);
        Check(Marshal.SizeOf(input)==40,"input size");
        Check(Marshal.OffsetOf(input,"Keyboard").ToInt32()==8,"input keyboard offset");
        ushort[] parsed=(ushort[])t.GetMethod("Parse",flags).Invoke(null,new object[]{"Win+Shift+S"});
        Array ev=(Array)t.GetMethod("Sequence",flags).Invoke(null,new object[]{parsed});
        ushort[] expected={0x5B, 0x10, 0x53, 0x53, 0x10, 0x5B};
        uint[] expectedFlags={1,0,0,2,2,3};
        Check(ev.Length==6,"event count");
        for (int i=0;i<6;i++) {
            object row=ev.GetValue(i);
            object key=input.GetField("Keyboard").GetValue(row);
            Check((uint)input.GetField("Type").GetValue(row)==1,"keyboard type");
            Check((ushort)key.GetType().GetField("VirtualKey").GetValue(key)==expected[i],"vk key");
            Check((uint)key.GetType().GetField("Flags").GetValue(key)==expectedFlags[i],"vk flags");
        }
        Console.WriteLine("{0} assertions passed, {1} keyboard capture round trips, native INPUT {2} bytes.",checks,supported, Marshal.SizeOf(input));
    }
}
