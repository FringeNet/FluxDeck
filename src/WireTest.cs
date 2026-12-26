// Offline tests. Compile this file together with Controller.cs and Hid.cs.
// Only Wire is called. No controller is created and no HID functions are invoked.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using FluxDeck;

internal static class WireTest
{
    static int checks, failures;
    static void Check(bool ok, string description)
    {
        checks++;
        if (!ok) throw new Exception(description);
    }

    static void Test(string name, Action run)
    {
        try { run(); Console.WriteLine("PASS  " + name); }
        catch (Exception e) { failures++; Console.WriteLine("FAIL  " + name + " - " + e.Message); }
    }

    // Independent slot formula. Within each physical column, IDs increase downwards.
    static byte KeyId(int index)
    {
        return (byte)(index < 15 ? (4 - index % 5) * 3 + index / 5 + 1 : index + 1);
    }
    static byte[] Event(int key, int state, bool prefix)
    {
        var r = new byte[prefix ? 513 : 512];
        var a = new byte[] { 65, 67, 75, 0, 0, 79, 75, 0, 0, (byte)key, (byte)state };
        a.CopyTo(r, prefix ? 1 : 0);
        return r;
    }
    static void Keys()
    {
        for (int i = 0; i < 18; ++i) Check(Wire.Id[i] == KeyId(i), "slot " + i);
        foreach (bool p in new[] {true, false})
        {
            var held = new bool[15];
            for (int i = 0; i < held.Length; ++i)
            {
                var press = Event(KeyId(i), 1, p);
                var release = Event(KeyId(i), 0, p);
                Check(Wire.Decode(press, held) == i && held[i], "press " + i);
                Check(Wire.Decode(press, held) == -1 && held[i], "repeat " + i);
                Check(Wire.Decode(release, held) == -1 && !held[i], "release " + i);
                Check(Wire.Decode(release, held) == -1 && !held[i], "repeat release " + i);
                Check(Wire.Decode(press, held) == i && held[i], "press again " + i);
            }
            Check(held.All(b => b), "independent held keys");
            Check(Wire.Decode(Event(0, 0, p), held) == -1 && !held.Any(b => b), "release-all");
        }
    }
    static void Ignore(byte[] report)
    {
        var held = new bool[15];
        held[0] = true;
        var expected = (bool[])held.Clone();
        Check(Wire.Decode(report, held) == -1 && held.SequenceEqual(expected),
              "unexpected action or state change for " +
              BitConverter.ToString(report, 0, Math.Min(report.Length, 12)));
    }
    static void Invalid()
    {
        foreach (bool p in new[] {true, false})
        {
            int offset = p ? 1 : 0;
            var good = Event(3, 1, p);
            for (int n = 0; n < offset + 11; n++) Ignore(good.Take(n).ToArray());
            Check(Wire.Decode(good.Take(offset + 11).ToArray(), new bool[15]) == 14, "minimal ACK");
            foreach (int i in new[] {0, 1, 2, 5, 6})
            {
                var bad = (byte[])good.Clone();
                bad[offset + i] ^= 0x80;
                Ignore(bad);
            }
            for (int key = 16; key <= 255; ++key)
            {
                Ignore(Event(key, 0, p));
                Ignore(Event(key, 1, p));
            }
            for (int state = 2; state <= 255; ++state)
            {
                Ignore(Event(3, state, p));
                Ignore(Event(13, state, p));
            }
        }
    }
    static void Commands()
    {
        Packet(Wire.Command("DIS"), new byte[] {0, 67, 82, 84, 0, 0, 68, 73, 83});
        Packet(Wire.Command("CONNECT"), new byte[] {0, 67, 82, 84, 0, 0, 67, 79, 78, 78, 69, 67, 84});
        Packet(Wire.Command("STP"), new byte[] {0, 67, 82, 84, 0, 0, 83, 84, 80});
        Packet(Wire.Command("LIG", 0, 0, 75), new byte[] {0, 67, 82, 84, 0, 0, 76, 73, 71, 0, 0, 75});
        Packet(Wire.Command("CLE", 0, 0, 68, 67), new byte[] {0, 67, 82, 84, 0, 0, 67, 76, 69, 0, 0, 68, 67});
    }
    static void Packet(byte[] packet, byte[] prefix)
    {
        Check(packet.Length == 1025 && packet.Take(prefix.Length).SequenceEqual(prefix)
            && packet.Skip(prefix.Length).All(x => x == 0), "bad prefix, size or padding");
    }
    static byte[] Payload(int n)
    {
        var b = new byte[n];
        new Random(644 * n).NextBytes(b);
        if (n >= 4) { b[0] = b[n - 2] = 255; b[1] = 216; b[n - 1] = 217; }
        return b;
    }
    static void VerifyTile(int index, byte[] jpg)
    {
        int n = jpg.Length;
        var all = Wire.Tile(index, jpg).ToArray();
        Check(all.Length == 1 + (n + 1023) / 1024, "packet count for " + n);
        Packet(all[0], new byte[] {0, 67, 82, 84, 0, 0, 66, 65, 84, 0, 0,
            (byte)(n / 256), (byte)(n % 256), KeyId(index)});
        for (int i = 1; i < all.Length; ++i)
        {
            var want = new byte[1025];
            int start = (i - 1) * 1024;
            Array.Copy(jpg, start, want, 1, Math.Min(n - start, 1024));
            Check(all[i].SequenceEqual(want), "payload framing or padding for " + n + " packet " + i);
        }
    }
    static void Framing()
    {
        for (int key = 0; key < 18; ++key) VerifyTile(key, Payload(257));
        VerifyTile(0, Payload(4));
        for (int boundary = 1024; boundary <= 10240; boundary += 1024)
            for (int n = boundary - 1; n <= Math.Min(boundary + 1, 10240); n++)
                VerifyTile(17, Payload(n));
    }
    static void Jpeg()
    {
        foreach (int index in new[] {0, 14, 15, 17})
        {
            int w = index < 15 ? 96 : 80;
            using (var img = new Bitmap(w, w, PixelFormat.Format24bppRgb))
            using (var stream = new MemoryStream())
            {
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                        img.SetPixel(x, y, Color.FromArgb((x * 11) % 256, (y * 17) % 256, (x * y) % 256));
                img.RotateFlip(RotateFlipType.Rotate270FlipNone);
                img.Save(stream, ImageFormat.Jpeg);
                VerifyTile(index, stream.ToArray());
            }
        }
    }
    static void Reject(byte[] data)
    {
        bool rejected = false;
        try { Wire.Tile(0, data).First(); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "invalid image accepted");
    }
    static void InvalidJpeg()
    {
        foreach (int n in new[] {0, 1, 2, 3, 10241, 65536}) Reject(Payload(n));
        foreach (int i in new[] {0, 1, 1022, 1023})
        {
            var b = Payload(1024);
            b[i] ^= 0xff;
            Reject(b);
        }
    }
    static int Main()
    {
        Test("command framing", Commands);
        Test("all physical positions, repeated presses, releases", Keys);
        Test("truncated, invalid, non-key and confirmation reports", Invalid);
        Test("malformed release-all leaves shortcuts held", delegate {
            Ignore(Event(0, 255, true)); Ignore(Event(0, 2, false));
        });
        Test("payload sizes and 1024-byte boundaries", Framing);
        Test("actual JPEGs from GDI+", Jpeg);
        Test("invalid image lengths and markers", InvalidJpeg);
        Console.WriteLine("{0} checks, {1} failing groups", checks, failures);
        return failures == 0 ? 0 : 1;
    }
}
