using System;
using System.IO;
using System.Text;
class OfflineMock {
    static int Main(string[] args) {
        string piped;
        using(var reader = new StreamReader(Console.OpenStandardInput(),Encoding.UTF8)) piped=reader.ReadToEnd();
        if (!piped.EndsWith("TEST \"with quotes\" £ < > | ; &&")) return 70;
        if (String.Join(" ",args).IndexOf("--sandbox read-only")<0) return 71;
        if (args[args.Length-1]!="-") return 72;
        bool image=Array.IndexOf(args,"--image=window.png")>=0;
        if(image != File.Exists("window.png")) return 73;
        if(image && File.ReadAllText("window.png")!="123") return 74;
        if(Array.IndexOf(args,"--ephemeral")<0 || Array.IndexOf(args,"--no-subagents")<0) return 75;
        if(String.Join(" ",args).Contains("TEST")) return 76;
        File.WriteAllText("answer.txt", image ? "Synthetic ✓" : "Plain ✓", Encoding.UTF8);
        return 0;
    }
}
