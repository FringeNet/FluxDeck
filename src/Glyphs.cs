using System.Collections.Generic;

namespace FluxDeck
{
    // One 24-unit drawing per glyph. The picker needs the entire outline in
    // one colour. The LCD renderer can light the detail strokes separately.
    internal static class Glyphs
    {
        internal static readonly Dictionary<string,string> Paths=new Dictionary<string,string>();
        internal static readonly Dictionary<string,string> Accents=new Dictionary<string,string>();

        // A rounded alternative for the most visible symbols. Shared stroke
        // coordinates let the glass, monochrome and jewel families use the
        // same optical size and preserve all existing key assignments.
        internal static readonly Dictionary<string,string> Rounded=new Dictionary<string,string> {
            {"Studio","M6 4 H18 Q22 4 22 8 V16 Q22 20 18 20 H6 Q2 20 2 16 V8 Q2 4 6 4 Z M10 8 L16 12 10 16 Z"},
            {"Desktop","M5 3.5 H19 Q22 3.5 22 6.5 V14 Q22 17 19 17 H5 Q2 17 2 14 V6.5 Q2 3.5 5 3.5 Z M12 17 V21 M8 21 H16"},
            {"Gaming","M8 5 Q12 6 16 5 C20 4 22 12 22 17 Q22 22 16 16 H8 Q2 22 2 17 C2 12 4 4 8 5 Z M5.5 10.5 H10 M7.75 8.25 V12.75 M14.5 11.5 h.1 M17.5 9.5 h.1"},
            {"Blender","M3.3 8 Q3.3 6.9 4.3 6.3 L11 2.6 Q12 2 13 2.6 L19.7 6.3 Q20.7 6.9 20.7 8 V16 Q20.7 17.1 19.7 17.7 L13 21.4 Q12 22 11 21.4 L4.3 17.7 Q3.3 17.1 3.3 16 Z M4 7.5 L12 12 20 7.5 M12 12 V21"},
            {"Browser","M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 M16.5 7.5 L13.5 13.5 7.5 16.5 10.5 10.5 Z"},
            {"AI","M11 3 Q12 0 13 3 C14 9 15 10 21 11 Q24 12 21 13 C15 14 14 15 13 21 Q12 24 11 21 C10 15 9 14 3 13 Q0 12 3 11 C9 10 10 9 11 3 Z M19 2 V6 M17 4 H21"},
            {"Clipboard","M8 4 H7 Q4 4 4 7 V19 Q4 22 7 22 H17 Q20 22 20 19 V7 Q20 4 17 4 H16 M10 2 H14 C17 2 17 6.5 14 6.5 H10 C7 6.5 7 2 10 2 Z M8 12 H16 M8 16 H13"},
            {"Telemetry","M3 9 A9.5 9.5 0 0 1 21 9 M2 13 H7 L10 7 14 17 17 12 H22 M4 17 A9.5 9.5 0 0 0 20 17"},
            {"Library","M4 4 V20 M9 4 V20 M14 5 L20 19"},
            {"FxPads","M2 10 V14 M6 7 V17 M10 3 V21 M14 8 V16 M18 5 V19 M22 10 V14"},
            {"Favourites","M12 21 C9 19 2 14 2 8.5 C2 3 8 1 12 6 C16 1 22 3 22 8.5 C22 14 15 19 12 21 Z"},
            {"Chaos","M14.5 2 L4 14 H11 L9.5 22 20 10 H13 Z"},
            {"Pet","M3 5 Q3 2 8.5 6 Q12 5 15.5 6 Q21 2 21 5 V13 C21 24 3 24 3 13 Z M8 11 V12 M16 11 V12 M10.5 15 L12 16 13.5 15"},
            {"Mic","M8 6 C8 1 16 1 16 6 V10 C16 15 8 15 8 10 Z M5 10 C5 20 19 20 19 10 M12 17.5 V21.5 M9 21.5 H15"},
            {"App","M8 2.5 H16 Q21.5 2.5 21.5 8 V16 Q21.5 21.5 16 21.5 H8 Q2.5 21.5 2.5 16 V8 Q2.5 2.5 8 2.5 Z M8 16 L16 8 M9 8 H16 V15"},
            {"VoicePads","M3 9 V15 M7.5 5 V19 M12 2 V22 M16.5 5 V19 M21 9 V15"},
            {"Robot","M8 6 H16 Q21 6 21 11 V14 Q21 19 16 19 H8 Q3 19 3 14 V11 Q3 6 8 6 Z M12 6 V2 M8.5 11 V13 M15.5 11 V13"}
        };

        static void Add(string name,string outline,string detail) {
            Paths.Add(name,detail.Length==0?outline:outline+" "+detail);
            Accents.Add(name,detail);
        }

        static Glyphs() {
            // Launcher. Keep page identities distinct from the actions in them.
            Add("Studio",
                "M2 9 L2 5 20 2 21 6 Z M2 9 H22 V18 L19 21 H2 Z M8 4 L6 8 M14 3 L12 7",
                "M10 12 L15 15 10 18 Z");
            Add("Desktop",
                "M2 15 V5 L4 3 H22 V15 L20 17 H2 Z M12 17 V21 M7 21 H17",
                "M6 7 L9 10 6 13 M12 13 H17");
            Add("Gaming",
                "M2 16 L4 8 7 5 H17 L20 8 22 16 21 19 H18 L15 15 H9 L6 19 H3 Z M6 10 H10 M8 8 V12",
                "M14 11 L14.5 10.5 M17 9 L17.5 8.5");
            Add("Blender",
                "M12 3 L20 7.5 V16.5 L12 21 4 16.5 V7.5 Z M4 7.5 L12 12 20 7.5 M12 12 V21",
                "M1.5 6 V3 H4.5 M19.5 21 H22.5 V18 M9.5 7.5 L12 6 14.5 7.5 12 9 Z");
            Add("Browser",
                "M11 21 A9.5 9.5 0 1 1 21 11 M2 11.5 H11 M11 2 C6.5 6 6.5 17 11 21 M12 2 Q15 5 15 8",
                "M12 12 L22 15.5 17.5 17.5 15.5 22 Z M18 18 L21.5 21.5");
            Add("AI",
                "M4 13 V8 L7 5 H17 L20 8 V16 L17 19 H7 L4 16 Z M12 5 V2 H15 M1.5 10 V14 M22.5 10 V14",
                "M8 10 V12 M16 10 V12 M10 15 H14");
            Add("Clipboard",
                "M8 5 H4 V22 H17 L20 19 V5 H16 M8 12 H16 M8 16 H13",
                "M8 7 V4 L10 2 H14 L16 4 V7 Z");
            Add("Telemetry",
                "M3 9 V7 L12 2 21 7 V9 M3 16 V17 L12 22 21 17 V15",
                "M1.5 13 H7 L10 7 13 17 16 11 18 13 H22.5");
            Add("Home",
                "M2 11 L12 2 22 11 M4.5 9 V19 L6.5 21 H17.5 L19.5 19 V9",
                "M9 21 V14 L11 12 H15 V21");
            Add("Tesla",
                "M3.5 10 L7 5 H17 L20.5 10 M2 13 L4.5 10 H19.5 L22 13 V19 H18 V17 H6 V19 H2 Z",
                "M5 13 L9 14 M19 13 L15 14");
            Add("Soundboard",
                "M2 8 V5 L4 3 H9 M15 3 H22 V8 M2 16 V21 H9 M15 21 H20 L22 19 V16 M4 11 V14 M20 10 V13",
                "M8 8 V17 M12 6 V13 M16 9 V17");
            Add("Voices",
                "M9 5 L11 3 H15 V11 L13 13 H9 Z M6 11 L7 15 10 17 H14 L17 15 18 11 M12 17 V21 M9 21 H15",
                "M2 7 V12 M5 5 V7 M19 5 V7 M22 7 V12");
            Add("Discord",
                "M3 12 V9 L6 5 9 3 H15 L18 5 21 9 V12 M2 12 L4 10 H7 V18 H4 L2 16 Z M17 10 H20 L22 12 V16 L20 18 H17 Z",
                "M19 18 L16 21 H11 V19 H13");
            Add("Chaos",
                "M7 4 L3 8 V12 M2 18 L6 21 H8 M17 20 L21 16 V12 M16 3 H19 L22 6",
                "M14 2 L5 13 H11 L9 22 19 10 H13 Z");
            Add("Pet",
                "M3 5 L9 8 H15 L21 5 V16 L17 20 H7 L3 16 Z M1.5 12 H3 M21 12 H22.5 M10.5 16 L12 17 13.5 16",
                "M7 12 L9 13 M17 12 L15 13");

            // Device controls and media transport.
            Add("Broadcast",
                "M5 4 L2 8 V14 L5 18 M19 4 L22 8 V14 L19 18 M8 7 Q4 11 8 15 M16 7 Q20 11 16 15",
                "M12 9 L14 11 12 13 10 11 Z M12 13 V21");
            Add("Music",
                "M9 17 V5 L21 2 V14 M9 9 L21 6",
                "M9 17 C9 21 2 22 2 18 S9 13 9 17 M21 14 C21 18 14 19 14 15 S21 10 21 14");
            Add("Previous",
                "M19 4 L8 11 V13 L19 20 Z",
                "M4 5 V19");
            Add("Play",
                "M3 4 L13 11 V13 L3 20 Z",
                "M17 6 V18 M21 6 V18");
            Add("Next",
                "M5 4 L16 11 V13 L5 20 Z",
                "M20 5 V19");
            Add("Stop",
                "M4 8 L8 4 H20 V16 L16 20 H4 Z",
                "M9 9 H15 V15 H9 Z");
            Add("Mixer",
                "M4 3 V12 M4 17 V21 M12 3 V7 M12 12 V21 M20 3 V14 M20 19 V21",
                "M2 12 H6 V17 H2 Z M10 7 H14 V12 H10 Z M18 14 H22 V19 H18 Z");
            Add("Mic",
                "M8.5 5 L11.5 2 H15.5 V11 L13 13.5 H8.5 Z M5 11 V14 L9 18 H15 L19 14 V11 M12 18 V22 M8 22 H16",
                "M12.5 6 H15 M12.5 9 H15");
            Add("Mic off",
                "M9 4.5 L11.5 2 H15.5 V10 M13 13.5 H8.5 V9 M5 11 V14 L9 18 H14 M19 11 V14 M12 18 V22 M8 22 H16",
                "M2.5 2.5 L21.5 21.5");
            const string driver="M2 10 L4 8 H6 L12 3.5 V20.5 L6 16 H2 Z";
            Add("Quieter",driver,"M16 12 H22");
            Add("Louder",driver,"M16 12 H22 M19 9 V15");
            Add("Speaker",driver,"M16 9 Q19 12 16 15 M19 5 Q25 12 19 19");
            Add("Muted",driver,"M16 9 L22 15 M22 9 L16 15");
            Add("Sound",
                "M2 10 V14 M5.5 6 V18 M18.5 6 V18 M22 10 V14",
                "M9 9 V15 M12 2 V22 M15 7 V17");
            Add("Video",
                "M2 8 L5 5 H15 V16 L12 19 H2 Z",
                "M15 10 L22 6 V18 L15 14");
            Add("Record",
                "M10 2 H6 L2 6 V10 M14 2 H22 V10 M22 14 V18 L18 22 H14 M10 22 H2 V14",
                "M17 12 A5 5 0 1 1 7 12 A5 5 0 1 1 17 12");
            Add("Camera",
                "M2 7 H7 L9 4 H15 L17 7 H22 V17 L19 20 H2 Z M5 10 H6",
                "M16 13 A4 4 0 1 1 8 13 A4 4 0 1 1 16 13");

            // Keyboard, file and window actions.
            Add("Switch",
                "M2 10 L5 7 H21 L17 3",
                "M22 14 L19 17 H3 L7 21");
            Add("Folder",
                "M2 18 V4 H9 L12 7 H21 V10 M2 18 L5 10 H22 L19 20 H4 Z",
                "M12 16 H16");
            Add("Crop",
                "M3 8 V5 L5 3 H8 M16 3 H21 V8 M21 16 V19 L19 21 H16 M8 21 H3 V16",
                "M8 8 H16 V16 H8 Z");
            Add("Copy",
                "M5 16 H3 V5 L5 3 H16 V5 M8 11 L11 8 H21 V18 L18 21 H8 Z",
                "M12 13 H17 M12 16 H15");
            Add("Scissors",
                "M8 8 L21 20 M8 16 L21 4",
                "M9 6 A3 3 0 1 1 3 6 A3 3 0 1 1 9 6 M9 18 A3 3 0 1 1 3 18 A3 3 0 1 1 9 18");
            Add("Undo",
                "M3 10 H16 L21 15 V20",
                "M9 4 L3 10 9 16");
            Add("Redo",
                "M21 10 H8 L3 15 V20",
                "M15 4 L21 10 15 16");
            Add("Add",
                "M2 9 V5 L5 2 H9 M15 22 H19 L22 19 V15",
                "M6 12 H18 M12 6 V18");
            Add("Search",
                "M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M7 10 L10 7",
                "M15 15 L21 21");
            Add("Windows",
                "M2 11 L5 8 H16 V18 L13 21 H2 Z",
                "M8 4 H22 V15 H20");
            Add("Monitor",
                "M2 6 L5 3 H22 V14 L19 17 H2 Z M12 17 V21 M7 21 H17",
                "M6 12 L10 8 M11 12 L15 8");
            Add("Pulse",
                "M2 13 H6 L9 3 14 21 17 10 19 13 H22",
                "M16 4 H21 M3 19 H8");
            Add("Download",
                "M3 15 V21 H18 L21 18 V15",
                "M12 3 V16 M7 11 L12 16 17 11");
            Add("App",
                "M3 6 L6 3 H10 V10 H3 Z M3 14 H10 V21 H3 Z M14 14 H21 V18 L18 21 H14 Z",
                "M17.5 2 L22 6.5 17.5 11 13 6.5 Z");
            Add("Globe",
                "M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M12 2 Q4 12 12 22 Q20 12 12 2",
                "M3 9 H21 M3 15 H21");
            Add("Keyboard",
                "M2 8 L5 5 H22 V16 L19 19 H2 Z M6 9 H7 M11 9 H13 M17 9 H18 M6 12 H7 M11 12 H13 M17 12 H18",
                "M8 15 H16");
            Add("Chat",
                "M2 7 L6 3 H22 V13 L18 17 H12 L6 21 V17 H2 Z",
                "M7 9 V11 M12 9 V11 M17 9 V11");
            Add("PictureFrame",
                "M2 7 L5 4 H22 V17 L19 20 H2 Z M15 8 H17",
                "M2 17 L9 10 15 16 18 13 21 16");
            Add("Picture",
                "M2 7 L5 4 H22 V17 L19 20 H2 Z M2 17 L9 10 15 16 18 13 21 16",
                "M15 8 H17");

            // Games, effects and alternate layouts.
            Add("Car",
                "M2 16 V11 L5 10 9 5 H14 L18 10 22 12 V16 H20 M9 16 H15 M6 10 H18",
                "M9 16 A2.5 2.5 0 1 1 4 16 A2.5 2.5 0 1 1 9 16 M20 16 A2.5 2.5 0 1 1 15 16 A2.5 2.5 0 1 1 20 16");
            Add("Game",
                "M3 10 L6 6 H18 L21 10 22 17 20 19 15 15 H9 L4 19 2 17 Z M6 11 H10 M8 9 V13",
                "M14 12 L14.5 11.5 M17 10 L17.5 9.5");
            Add("Paw",
                "M5 17 L10 11 H14 L19 17 V20 L16 21 12 19 8 21 5 20 Z",
                "M2 9 L3 12 M8 4 L9 7 M16 4 L15 7 M22 9 L21 12");
            Add("Spark",
                "M10 3 L13 10 19 13 13 16 10 22 7 16 1.5 13 7 10 Z",
                "M19 2 V8 M16 5 H22 M19 19 L21 21");
            Add("Ship",
                "M6 13 L14 4 21 3 20 10 11 18 Z M9 10 H5 L2 15 7 14 M14 15 V19 L9 22 10 17",
                "M14 9 L15 10 M6 18 L3 21");
            Add("Sword",
                "M7 13 L17 3 22 2 21 7 11 17 M3 21 L8 16",
                "M3 11 L13 21 M12 12 L16 8");
            Add("Cube",
                "M3 7 L12 2 21 7 V17 L12 22 3 17 Z M3 7 L12 12 21 7 M12 12 V22",
                "M7.5 4.5 L16.5 9.5 V14");
            Add("Star",
                "M12 2 L15 8 22 9 17 14 18 21 12 18 6 21 7 14 2 9 9 8 Z",
                "M10 12 L12 10 14 12 12 14 Z");
            Add("Bolt",
                "M15 2 L4 13 H11 L9 22 20 10 H13 Z",
                "M3 8 L7 4 M17 20 L21 16");

            // Personal shortcuts and library pages. Original symbols, not logos.
            Add("Grok",
                "M4 16 A9 9 0 0 1 16 4 M20 8 A9 9 0 0 1 8 20 M7 11 L11 7 M13 17 L17 13",
                "M3 21 L21 3");
            Add("Mail",
                "M2 7 L5 4 H22 V17 L19 20 H2 Z M2 19 L8 13 M16 13 L21 18",
                "M3 6 L12 14 22 5");
            Add("VideoFeed",
                "M2 8 L5 5 H22 V16 L19 19 H2 Z",
                "M9 8 L16 12 9 16 Z");
            Add("Mods",
                "M3 6 H8 C6 0 16 0 14 6 H18 V10 C24 8 24 18 18 16 V21 H13 M8 21 H3 V16",
                "M3 16 C9 18 9 9 3 11 V6 M8 21 C6 15 15 15 13 21");
            Add("Bookmark",
                "M5 5 L8 2 H19 V22 L12 17 5 22 Z",
                "M9 7 H15 M9 11 H13");
            Add("Library",
                "M2 4 H7 V20 H2 Z M10 3 H15 V20 H10 Z M17 5 L22 19",
                "M3 8 H6 M11 15 H14 M18 8 L21 7");
            Add("Steam",
                "M13 14 A5 5 0 1 1 3 14 A5 5 0 1 1 13 14 M8 9 V7 M8 19 V21 M3 14 H1.5 M13 14 H15 M4.5 10.5 L3 9 M11.5 17.5 L13 19 M4.5 17.5 L3 19 M8 13 V15",
                "M21 7 A3.5 3.5 0 1 1 14 7 A3.5 3.5 0 1 1 21 7 M17.5 3.5 V2 M17.5 10.5 V12 M14 7 H12.5 M21 7 H22.5");
            Add("Orbit",
                "M5 14 A7.5 7.5 0 1 1 19 14 M7 18 Q12 22 17 17",
                "M4 11 C-5 18 9 17 18 12 Q26 7 19 7");
            Add("Rocket",
                "M8 16 V9 L10 5 12 2 14 5 16 9 V16 Z M8 11 L4 15 V20 L8 16 M16 11 L20 15 V20 L16 16",
                "M12 9 V11 M10 19 L12 22 14 19");
            Add("Colony",
                "M2 20 H22 M3 20 V13 L7 9 H17 L21 13 V20 M7 9 L9 20 M17 9 L15 20 M12 9 V3",
                "M12 3 H19 L17 5 19 7 H12 M11 20 V16 H13 V20");
            Add("Flask",
                "M8 3 H16 M10 3 V9 L3 19 5 21 H19 L21 19 14 9 V3",
                "M7 14 C9 12 15 17 17 14 M12 17 V17.5");
            Add("School",
                "M2 9 L12 4 22 9 12 14 Z M6 12 V17 L12 20 18 17 V12",
                "M12 9 L21 13 V18 M20 20 H22");
            Add("Blocks",
                "M2 7 H22 V21 H2 Z M7 7 V3 H17 V7 M6 18 H8 M16 16 H18",
                "M2 11 H6 V14 H10 V11 H15 V13 H19 V11 H22");
            Add("VR",
                "M2 9 L5 6 H19 L22 9 V16 L20 18 H16 L13 15 H11 L8 18 H4 L2 16 Z M8 3 H16",
                "M6 13 L9 10 M15 13 L18 10");
            Add("Favourites",
                "M4 5 L7 2 H20 V22 L12 18 4 22 Z",
                "M12 5 L13.5 8.5 17 9 14.5 11.5 15 15 12 13 9 15 9.5 11.5 7 9 10.5 8.5 Z");
            Add("Compass",
                "M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M12 2 V4 M12 20 V22",
                "M17 7 L14 14 7 17 10 10 Z");
            Add("Network",
                "M9 2 H15 V8 H9 Z M2 16 H8 V22 H2 Z M16 16 H22 V22 H16 Z",
                "M5 16 V12 H19 V16 M12 8 V12");
            Add("Headset",
                "M3 14 V9 C3 1 21 1 21 9 V14 M2 13 L4 11 H7 V20 H4 L2 18 Z M17 11 H20 L22 13 V18 L20 20 H17 Z",
                "M10 12 V16 M14 10 V18");
            Add("Launcher",
                "M11 4 H5 L3 6 V21 H18 L20 19 V13",
                "M10 14 L21 3 M13 3 H21 V11");
            Add("History",
                "M3 10 A9 9 0 1 1 5 18 M2 5 L3 10 8 9",
                "M12 7 V12 L16 15");

            // Comms and reaction pads. The silhouettes stay readable without colour.
            Add("Comms",
                "M4 10 L6 8 H14 V19 L12 21 H4 Z M7 8 V2 M8 12 H11 M8 16 H10",
                "M16 6 Q20 9 17 13 M19 3 Q25 8 20 16");
            Add("Trophy",
                "M6 3 H18 V10 L14 15 H10 L6 10 Z M6 6 H2 V9 L5 12 H7 M18 6 H22 V9 L19 12 H17 M12 15 V21 M7 21 H17",
                "M10 8 L12 10 14 8");
            Add("GG",
                "M10 8 V6 H5 L2 9 V18 H8 L10 16 V12 H7",
                "M22 8 V6 H17 L14 9 V18 H20 L22 16 V12 H19");
            Add("Oops",
                "M13 2 H8 L2 8 V16 L8 22 H16 L22 16 V12 M7 10 L9 9 M14 10 L16 11 M8 17 L15 15",
                "M19 2 L16.5 6 Q16 9 19 9 Q22 9 21.5 6 Z");
            Add("AFK",
                "M2 17 V9 L4.5 6 7 9 V17 M2 12 H7 M10.5 17 V6 H15 M11 11 H14 M17.5 6 V17 M22 6 L17.5 11 22 17",
                "M3 21 H16 M19 21 H21");
            Add("Skull",
                "M3 8 L8 3 H16 L21 8 V15 L17 17 V21 H7 V17 L3 15 Z M10 18 V21 M14 18 V21",
                "M6 10 L10 12 7 13 Z M18 10 L14 12 17 13 Z");
            Add("Laugh",
                "M8 2 H16 L22 8 V16 L16 22 H8 L2 16 V8 Z M6 11 L9 9 6 7 M18 7 L15 9 18 11",
                "M7 14 H17 Q12 23 7 14 Z");
            Add("Heart",
                "M12 21 L2 11 V7 L5 4 H9 L12 7 15 4 H19 L22 7 V11 Z",
                "M7 12 H10 L12 9 14 15 16 12 H18");
            Add("SlowClap",
                "M3 16 L7 20 13 21 18 16 21 10 Q22 7 19 8 L15 13 M19 8 Q18 5 16 7 L12 11 M16 7 Q15 4 13 6 L7 12 8 9 Q8 6 6 8 L3 13 Z",
                "M4 4 L5 5 M9 2 V4 M15 1.5 L14 3");
            Add("Crickets",
                "M3 15 L7 11 15 12 18 9 21 11 V15 H15 L12 17 H5 Z M17 15 L20 20 M18 9 L17 4 M20 9 L22 5",
                "M2 20 L8 7 13 14 10 20");
            Add("Rimshot",
                "M2 11 L8 9 10 7 H14 L16 9 22 11 Z M12 11 V18 L7 22 M12 18 L17 22",
                "M3 5 L5 7 M12 2 V4 M21 5 L19 7");
            Add("AirHorn",
                "M3 6 H9 L16 3 V14 L9 11 H3 Z M5 11 V21 H11 V13 M5 15 H10",
                "M19 5 L21 3 M19 8.5 H22 M19 12 L21 14");
            Add("Laser",
                "M2 18 L7 13 11 17 6 22 Z M9 15 L18 6",
                "M12 4 L14 5 M17 2 V3 M21 3 L22 2 M21 7 H22 M19 10 L20 12");
            Add("Boing",
                "M5 9 L18 12 Q22 14 18 15 L6 12 Q2 13 6 15 L18 18 Q22 20 18 21 L5 18",
                "M12 9 V2 M8 6 L12 2 16 6");
            Add("Glitch",
                "M2 13 H6 V7 H10 V10 M10 14 V21 H14 V15 H18 V10 H22 M14 9 V3 H18 V6",
                "M3 3 H7 M8 12 H15 M17 19 H21");
            Add("Crowd",
                "M2 19 V16 L5 13 H7 M17 13 H19 L22 16 V19 M3 9 L5 7 7 9 5 11 Z M17 9 L19 7 21 9 19 11 Z",
                "M12 4 L15 7 V10 L12 12 9 10 V7 Z M7 21 V17 L10 15 H14 L17 17 V21");
            Add("Drumroll",
                "M3 10 H21 V20 H3 Z M4 11 L8 19 12 11 16 19 20 11",
                "M4 3 L11 7 M20 3 L13 7");
            Add("Alert",
                "M11 3 H13 L22 18 V21 H2 V18 Z",
                "M12 9 V13 M12 16.5 V17");
            Add("Cash",
                "M2 6 H22 V18 H2 Z M2 10 L6 6 M18 18 L22 14",
                "M15 9 H10 L9 11 15 13 14 15 H9 M12 7 V9 M12 15 V17");
            Add("Impact",
                "M2 11 L7 10 5 4 11 7 15 2 16 8 22 7 18 13 22 17 15 16 13 22 9 17 3 19 6 14 Z",
                "M10 13 L14 10");
            Add("Portal",
                "M17 3 C9 -1 1 18 8 21 C14 24 24 7 17 3 Z M4 15 H1 M23 9 H20",
                "M11 17 Q7 16 13 8 Q18 5 15 13 Z");
            Add("VoicePads",
                "M2 8 V5 L5 2 H9 M15 2 H22 V8 M22 16 V19 L19 22 H15 M9 22 H2 V16",
                "M5 10 V14 M8.5 7 V17 M12 5 V19 M15.5 9 V15 M19 10 V14");
            Add("FxPads",
                "M2 8 V5 L5 2 H9 M15 2 H22 V8 M22 16 V19 L19 22 H15 M9 22 H2 V16",
                "M6 17 V7 H11 M6 12 H9 M13 7 L19 17 M19 7 L13 17");
            Add("Robot",
                "M4 6 H20 V15 L16 20 H8 L4 15 Z M7 6 L5 2 M17 6 L19 2 M1.5 9 V13 M22.5 9 V13 M10 16 H14",
                "M8 10 H16 V13 H8 Z");
            Add("ArrowBack",
                "M11 4 L3 12 11 20 M3 12 H21",
                "M16 5 L12 9 M12 15 L16 19");
            Add("Radio",
                "M2 11 L5 8 H22 V20 H2 Z M5 8 L18 2 M11 14 A3 3 0 1 1 5 14 A3 3 0 1 1 11 14",
                "M15 12 H19 M15 16 H18");
            Add("Surprise",
                "M3 10 H21 V14 H3 Z M5 14 V21 H19 V14 M12 10 V21",
                "M12 10 Q2 8 6 5 Q10 3 12 10 Q14 3 18 5 Q22 8 12 10 M12 2 V4");
            Add("Grokbot","M4 8 L8 4 H16 L20 8 V16 L16 20 H8 L4 16 Z M2 11 V14 M22 11 V14",
                "M8 13 L12 9 M11 16 L16 11");
            Add("Brave","M3 6 L8 3 H16 L21 6 19 16 12 22 5 16 Z","M7 9 L10 12 8 15 M17 9 L14 12 16 15");
            Add("Epic","M4 3 H20 V18 L12 22 4 18 Z","M15 7 H9 V15 H15 M9 11 H14");
            Add("GOG","M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12","M18 12 A6 6 0 1 1 6 12 A6 6 0 1 1 18 12");
            Add("Blank","","");
        }
    }
}
