using System;
using System.IO;
using System.Linq;

namespace FluxDeck
{
    // Text only. A menu entry can select an existing page or leave a key blank.
    internal static class MenuOrder
    {
        internal static string[] Read(string file) {
            string[] menu;
            return TryRead(file,out menu)?menu:(string[])Layout.Menu.Clone();
        }
        internal static bool TryRead(string file,out string[] menu) {
            menu=null;
            try {
                if(File.Exists(file) && new FileInfo(file).Length<=16384) {
                    var names=File.ReadAllLines(file).Select(line=>line.Trim())
                        .Where(line=>line.Length>0 && !line.StartsWith("#"))
                        .Select(line=>line=="-" ? "-" : Layout.Sections.Skip(1).Concat(new[]{"Grok"}).FirstOrDefault(
                            page=>String.Equals(line,page,StringComparison.OrdinalIgnoreCase))).ToArray();
                    if(names.Length==15 && !names.Contains(null)){menu=names;return true;}
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return false;
        }
    }
}
