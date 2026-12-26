using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace FluxDeck
{
    // All legacy profiles are read-only sources. Only an explicit choice imports one.
    internal static class Personal
    {
        internal sealed class Source {
            internal string Name,Directory,FileName;
            internal bool Classic;
            public override string ToString(){return Name;}
        }
        static readonly string[] NeonMenu={"Categories","Discord","Grok Bot","Gaming","Library",
            "Desktop","Browser","Favourites","Studio","Blender","AI","Media","Monitor","Play","Tools"};

        internal static List<Source> Discover(string root) {
            var options=new List<Source>();
            string neon=Path.Combine(root,"Neon");
            foreach(var item in new[]{
                new Source{Name="Neon 2.5",Directory=neon,FileName="layout.audio.json"},
                new Source{Name="Earlier Neon",Directory=neon,FileName="layout.json"},
                new Source{Name="Classic",Directory=root,FileName="layout.json",Classic=true}
            }){
                string path=Path.Combine(item.Directory,item.FileName);
                if(File.Exists(path)||File.Exists(path+".bak"))options.Add(item);
            }
            return options;
        }
        internal static Layout Begin(string directory,out string warning) {
            warning=null;
            var options=Discover(Path.GetDirectoryName(directory));
            if(options.Count==0)return Create(directory,null,null,out warning);
            options.Add(new Source{Name="Start fresh"});
            var prompt=new Prompt("Bring your keys to FluxDeck 3",
                "Choose a layout to copy into a new profile on this PC. Your previous app and its files stay unchanged.");
            var pick=new ComboBox {ItemsSource=options,SelectedIndex=0,Margin=new Thickness(0,8,0,9),Height=36};
            prompt.Box.Children.Add(pick);
            var menu=new Button {Content="Choose previous Menu.txt…",Padding=new Thickness(12,7,12,7)};
            var info=new TextBlock {TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,12),Foreground=Art.Brush("#AFCAED")};
            prompt.Box.Children.Add(info);
            menu.HorizontalAlignment=HorizontalAlignment.Left;
            menu.Margin=new Thickness(0,0,0,8);
            prompt.Box.Children.Add(menu);
            string[] custom=null;
            Action refresh=delegate{
                custom=null;
                var source=pick.SelectedItem as Source;
                bool import=source!=null && source.Directory!=null;
                menu.Visibility=import?Visibility.Visible:Visibility.Collapsed;
                menu.Content="Choose previous Menu.txt…";
                info.Text=import?"Copies shortcuts, pictures, snippets, game and sound links, voice pad assignments and the jar total. If you edited Menu.txt beside the old app, select it below.":"Use the new menu and detect local apps. No old files will be imported.";
            };
            pick.SelectionChanged+=delegate{refresh();};
            refresh();
            menu.Click+=delegate{
                var dialog=new OpenFileDialog{Title="Choose a trusted FluxDeck menu",Filter="Menu files|*.txt",CheckFileExists=true};
                if(dialog.ShowDialog(Window.GetWindow(menu))!=true)return;
                string[] entries;
                if(!MenuOrder.TryRead(dialog.FileName,out entries)){
                    MessageBox.Show(Window.GetWindow(menu),"Choose a text file with 15 valid FluxDeck page names or dashes.","Cannot load menu");
                    return;
                }
                custom=entries;
                menu.Content="Menu selected   ·   "+Path.GetFileName(dialog.FileName);
            };
            prompt.Help("Private voice models and extensions stay with the old app. Live audio and connected services start off. You can enable services separately.");
            if(!prompt.Show("Create profile"))return null;
            var selected=(Source)pick.SelectedItem;
            return Create(directory,selected.Directory==null?null:selected,custom,out warning);
        }
        internal static Layout Create(string directory,Source source,string[] menu,out string warning) {
            warning=null;
            string dest=Path.Combine(directory,"layout.json");
            if(File.Exists(dest)||File.Exists(dest+".bak"))throw new IOException("A FluxDeck 3 profile already exists. Restart to open it.");
            Layout cfg;
            if(source==null){
                cfg=Layout.Default();
            }else{
                string from=Path.Combine(source.Directory,source.FileName);
                cfg=Layout.Candidate(from);
                if(cfg==null){
                    cfg=Layout.Candidate(from+".bak");
                    if(cfg==null)throw new InvalidDataException("This layout uses unsupported settings or is unreadable. The old files are unchanged. Reopen FluxDeck and choose another source or Start fresh.");
                    warning="Used the previous profile's backup. The original files are unchanged.";
                }
                // Classic's Voices page used to open Cast. Neon uses it for Voice Studio.
                if(source.Classic){
                    cfg.StripX=0;
                    cfg.ClockOnly=true;
                    cfg.StillIcons=true;
                    cfg.SymbolsOnly=true;
                    cfg.IconStyle=5;
                    cfg.Theme=8;
                    foreach(var t in cfg.Pages.Concat(cfg.Extras).SelectMany(p=>p))
                        if(t.Kind=="jump" && t.Target=="Voices")t.Target="Cast";
                }
                var keys=menu??cfg.TopKeys??(source.Classic?Layout.Menu:NeonMenu);
                cfg.TopKeys=keys.Select(x=>source.Classic && x=="Voices"?"Cast":x=="Grok"?"Grok Bot":x).ToArray();
                if(cfg.TopKeys.Length!=15 || cfg.TopKeys.Any(x=>x!="-" && (x=="Menu" || !Layout.Sections.Contains(x))))
                    throw new InvalidDataException("Unsupported menu. Choose a valid Menu.txt or start fresh. Previous files are unchanged.");
            }
            cfg.SkinVersion=1;
            // Publish the layout once. Never copy a connection config, a token or a model.
            cfg.CreateProfile(directory);
            if(source!=null)foreach(string name in new[]{"voices.json","swear-jar.txt"}){
                try{
                    string from=Path.Combine(source.Directory,name),to=Path.Combine(directory,name);
                    if(!File.Exists(from)||File.Exists(to))continue;
                    var info=new FileInfo(from);
                    if(info.Length>1024*1024 || (info.Attributes & FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Unexpected file.");
                    File.Copy(from,to,false);
                }catch(Exception e){
                    if(!(e is IOException || e is UnauthorizedAccessException))throw;
                    warning=(warning+" Could not copy "+name+". The original was kept.").Trim();
                }
            }
            return cfg;
        }
    }
}
