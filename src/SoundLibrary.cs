namespace FluxDeck
{
    internal static class SoundLibrary
    {
        internal static readonly string[] Categories=new[]{"Reactions","Classic FX","Memes","Arcade","Battle","Sci-fi","Horror","Critters","Mayhem","Retro tech","Machines","Game memes"};
        internal static readonly string[] Symbols=new[]{"VoicePads","FxPads","Laugh","Gaming","Sword","Rocket","Skull","Paw","Chaos","Radio","Car","GG"};
        internal static readonly int[] Order={0,1,2,3,4,11,5,6,7,8,9,10};
        internal static int Next(int bank,int delta){
            int pos=System.Array.IndexOf(Order,bank);
            return Order[(pos+Order.Length+delta)%Order.Length];
        }
        internal static readonly string[][] Labels={
            new[]{"Clutch","Good game","Disaster","One more?","Skill issue","Reboot","Mic muted","Sword?","Ping curse","Run!"},
            new[]{"Air horn","Whistle","Drum hit","Boing","Impact","Laser","Cheer","Stutter","Slow clap","Cash"},
            new[]{"Big laugh","Crowd Oof","Womp womp","Glitch LOL","Side eye","The goat","Sigh","Sure!","Snicker","Awkward"},
            new[]{"Coin up","Bubbles","Power up","Rev up","Extra life","Shield hit","Level up","Pinball","Item get","Game over"},
            new[]{"Loot drop","Hit marker","Armor hit","Clash","Blast","Footsteps","Blade out","Spell","War cry","Charge"},
            new[]{"Warp jump","Beep boop","Zap","Pew pew","Airlock","Scan","Force field","Droid","Jetpack","Launch"},
            new[]{"Snap","Whispers","Scream","Knock x2","Rattle","Monster","Heartbeat","Ghost","Doom","Panting"},
            new[]{"Meow","Quack","Hoots","Squeaks","Snort","Ruff","Bark","Feral","Roar","Howl"},
            new[]{"Shatter","Springs","Bonk","Splash","Trash cans","Slap","Skid","Click spam","Smash","Jackhammer"},
            new[]{"Dial up","Calling","Key smash","Ding!","Rewind","Tick tock","Unlock","Typewriter","Fax","Bad signal"},
            new[]{"Crash","Rumble","Siren","Ratchet","Engine","Whistle","Bell","Clunk","Gear shift","Switch"},
            new[]{"Bass drop","Rage quit","Sad loot","Horn spam","KO!","Clown car","Duck raid","Slow mo","GG EZ","Lag spike"}
        };
        internal static readonly string[][] Icons={
            new[]{"Trophy","GG","Oops","Game","Laugh","Robot","Mic","Sword","Spark","Rocket"},
            new[]{"AirHorn","Crickets","Drumroll","Boing","Impact","Laser","Crowd","Glitch","SlowClap","Cash"},
            new[]{"Laugh","Crowd","Boing","Glitch","Oops","Paw","Mic","GG","Spark","SlowClap"},
            new[]{"Cash","Blocks","Rocket","Car","Heart","Glitch","Trophy","Spark","Star","Boing"},
            new[]{"Cube","Impact","Alert","Sword","Rocket","History","Spark","Portal","Crowd","Bolt"},
            new[]{"Portal","Robot","Laser","Ship","Switch","Search","Orbit","AI","Rocket","Bolt"},
            new[]{"Glitch","Mic","Alert","Impact","Drumroll","Skull","Heart","Portal","Rocket","Paw"},
            new[]{"Pet","Paw","Crickets","Laugh","Boing","Paw","Pet","Skull","Impact","AirHorn"},
            new[]{"Impact","Boing","Rimshot","Flask","Chaos","SlowClap","Alert","Keyboard","Skull","Glitch"},
            new[]{"Network","Comms","Keyboard","Alert","History","Pulse","Switch","Clipboard","Radio","Glitch"},
            new[]{"Impact","Car","Alert","Glitch","Ship","AirHorn","Spark","Blocks","Rocket","Switch"},
            new[]{"Impact","Keyboard","Cash","AirHorn","Skull","Car","Paw","History","GG","Glitch"}
        };
        internal static string FileName(int id) {
            string prefix=id<10?"v":id<20?"f":"b"+(id/10).ToString("00")+"_";
            return prefix+(id%10+1).ToString("00")+".wav";
        }
    }
}
