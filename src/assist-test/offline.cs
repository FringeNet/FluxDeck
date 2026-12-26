using System;
using System.IO;
using System.Reflection;
using System.Threading;
using FluxDeck;
class OfflineTest {
    static void Main() {
        string folder=Layout.DataDir;
        string mock=Path.Combine(folder,"OfflineMock.exe");
        if(!File.Exists(mock)) throw new Exception("Test helper is missing.");
        if(!String.Equals(Path.GetTempPath().TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Unsafe temporary directory.");
        var request=typeof(Assist).GetMethod("Request",BindingFlags.NonPublic|BindingFlags.Static);
        foreach (bool image in new bool[]{false,true}) {
            object[] payload={ mock,"TEST \"with quotes\" £ < > | ; &&",image ? new byte[]{49,50,51} : null,CancellationToken.None };
            string result=(string)request.Invoke(null,payload);
            if(result!=(image?"Synthetic ✓":"Plain ✓")) throw new Exception("Wrong response");
        }
        if(Directory.GetDirectories(folder,"FluxDeck-*").Length!=0) throw new Exception("Cleanup incomplete");
        Console.WriteLine("Mock text, attachment and cleanup checks passed.");
    }
}
