using System;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Threading;
using FluxDeck;

// The runner is compiled only by test.ps1. Isolate WPF and static fields per suite.
internal static class TestRunner
{
    [STAThread] static int Main(string[] args)
    {
        try {
            string root = Environment.GetEnvironmentVariable("FLUXDECK_TEST_DIR");
            if (String.IsNullOrEmpty(root) || !Path.IsPathRooted(root) ||
                !String.Equals(Path.GetFullPath(root), AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
                !Path.GetFileName(root).StartsWith("FluxDeck-tests-",StringComparison.Ordinal) ||
                !String.Equals(Path.GetFullPath(root),Path.GetFullPath(Layout.DataDir),StringComparison.OrdinalIgnoreCase))
                throw new Exception("Test storage is not isolated. Use test.ps1.");
            Directory.SetCurrentDirectory(root);
            Environment.SetEnvironmentVariable("TEMP",root);
            Environment.SetEnvironmentVariable("TMP",root);
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
            var classes = new Type[]{typeof(WireTest),typeof(CheckActions),typeof(Verify),typeof(CheckAudio),
                typeof(ArcadeTest),typeof(Test),typeof(Check),typeof(OfflineTest)};
            Type suite = Array.Find(classes, x => args.Length==1 && x.Name==args[0]);
            if (suite==null) throw new Exception("Unknown offline suite.");
            var main=suite.GetMethod("Main",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            object result=main.Invoke(null,null);
            return result is int ? (int)result : 0;
        } catch(Exception ex) {
            Console.WriteLine("Failed. "+ex.GetBaseException().Message);
            return 1;
        }
    }
}
