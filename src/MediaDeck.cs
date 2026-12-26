using System;
using System.Windows;
using System.Windows.Controls;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        static readonly string[] mediaTitles={"YT Music","YouTube","Previous","Play / pause","Next","Vol down","Mute","Vol up","Playlists"};
        static readonly string[] mediaMarks={"Music","VideoFeed","Previous","Play","Next","Quieter","Speaker","Louder","Library"};
        static readonly string[] mediaKinds={"web","web","prev","play","next","quieter","mute","louder","web"};
        static readonly string[] mediaUrls={"https://music.youtube.com/","https://www.youtube.com/","","","","","","","https://music.youtube.com/library/playlists"};
        internal static bool MediaLink(string value){
            Uri uri;
            if(String.IsNullOrWhiteSpace(value) || value.Length>1024 || !Uri.TryCreate(value,UriKind.Absolute,out uri) ||
                uri.Scheme!="https" || !uri.IsDefaultPort || !String.IsNullOrEmpty(uri.UserInfo))return false;
            string h=uri.IdnHost.ToLowerInvariant();
            if(h=="youtu.be")return uri.AbsolutePath.Trim('/').Length>=5;
            if(h!="youtube.com" && h!="www.youtube.com" && h!="m.youtube.com" && h!="music.youtube.com")return false;
            return (uri.AbsolutePath=="/watch" || uri.AbsolutePath=="/playlist") && uri.Query.Length>3 ||
                uri.AbsolutePath.StartsWith("/shorts/",StringComparison.Ordinal) || uri.AbsolutePath.StartsWith("/browse/",StringComparison.Ordinal);
        }
        void MediaTiles(){
            for(int i=0;i<9;i++){
                string name=i==6 && mute==true?"Unmute":mediaTitles[i];
                special[i<5?i:i+5]=Fixed(name,mediaMarks[i],i==0||i==1?4:i==3?6:i==6 && mute==true?4:1);
            }
            for(int i=0;i<5;i++){
                bool set=MediaLink(Config.MediaUrls[i]);
                special[5+i]=Fixed(set?(String.IsNullOrWhiteSpace(Config.MediaNames[i])?"Pin "+(i+1):Config.MediaNames[i]):"Add pin "+(i+1),set?"Bookmark":"Add",set?2:7);
            }
        }
        void EditPin(int i){
#if !FLUXDECK_TEST
            if(i<0 || i>=5 || stopping || testing || recording)return;
            string name=Config.MediaNames[i],url=Config.MediaUrls[i];
            string help="Save a song or playlist from YouTube Music or YouTube. Clear the address to remove this pin.";
            for(;;){
                var p=new Prompt("Media pin "+(i+1),help);
                p.Help("Button name");var captionBox=p.Field(name,12);
                p.Help("YouTube link");var link=p.Field(url,1024);
                if(!p.Show("Save pin"))return;
                name=captionBox.Text.Trim();url=link.Text.Trim();
                if(url.Length==0){name=null;url=null;break;}
                if(MediaLink(url))break;
                help="Paste an HTTPS link to a YouTube song or playlist.";
            }
            var oldName=Config.MediaNames[i];var oldUrl=Config.MediaUrls[i];
            Config.MediaNames[i]=name;Config.MediaUrls[i]=url;
            if(!Persist()){Config.MediaNames[i]=oldName;Config.MediaUrls[i]=oldUrl;}
            Paint(false);
#endif
        }
        void MediaPress(int k){
            current=k;Outline();
            if(k<0 || k>=14)return;
            bool pin=k>=5 && k<10;
            if(pin && !MediaLink(Config.MediaUrls[k-5])){EditPin(k-5);return;}
#if !FLUXDECK_TEST
            int id=k<5?k:k-5;
            string error=pin?Actions.Run("web",Config.MediaUrls[k-5]):Actions.Run(mediaKinds[id],mediaUrls[id]);
            Message(error??special[k].Label,error!=null);
            if(k>=10 && k<13)ReadState();
#endif
            Paint(false);
        }
    }
}
