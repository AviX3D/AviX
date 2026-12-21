// Televersement du firmware de la drink box (Modules/Drink/Core/NanoFlasher.cs) contre un faux bootloader Arduino (STK500v1).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Avix.Drink.Core;

static class DrinkFirmwareTests
{
    /// <summary>Nano dont le bootloader ne repond qu'apres une impulsion DTR et a sa vitesse.</summary>
    sealed class FakeNano
    {
        public int Baud = 57600, Resets, Writes, BadReads, DieAt = -1;
        public byte[] Sig = { 0x1E, 0x95, 0x0F };
        public string Banner = "";
        public bool Dead, Boot, Asked;
        public readonly byte[] Flash = Enumerable.Repeat((byte)0xFF, 32768).ToArray();
        int _addr;

        public INanoPort Open(string dev, int baud) { if (Dead) throw new IOException("absent"); return new Port(this, baud); }

        sealed class Port : INanoPort
        {
            readonly FakeNano _n; readonly int _baud; bool _dtr; readonly Queue<byte> _out = new Queue<byte>();
            public Port(FakeNano n, int baud) { _n = n; _baud = baud; }
            public void SetDtrRts(bool on) { if (on && !_dtr) { _n.Resets++; _n.Boot = true; _pending = _n.Banner; } _dtr = on; }
            string _pending = "";
            public void DiscardInput() { _out.Clear(); if (_baud == 115200) foreach (var b in Encoding.ASCII.GetBytes(_pending)) _out.Enqueue(b); _pending = ""; }
            public void Dispose() { }
            public int Read(byte[] buffer, int offset, int count, int timeoutMs)
            {
                int n = 0;
                while (n < count && _out.Count > 0) buffer[offset + n++] = _out.Dequeue();
                if (n == 0) System.Threading.Thread.Sleep(Math.Min(timeoutMs, 20));
                return n;
            }
            void Ok(params byte[] d) { _out.Enqueue(0x14); foreach (var b in d) _out.Enqueue(b); _out.Enqueue(0x10); }
            public void Write(byte[] m)
            {
                if (_n.Dead) throw new IOException("debranchee");
                if (m[0] == (byte)'?') { _n.Asked = true; return; }
                if (!_n.Boot || _baud != _n.Baud) return;
                if (m[m.Length - 1] != 0x20) return;
                switch (m[0])
                {
                    case 0x30: case 0x50: Ok(); break;
                    case 0x51: Ok(); _n.Boot = false; break;
                    case 0x75: Ok(_n.Sig); break;
                    case 0x55: _n._addr = (m[1] | m[2] << 8) * 2; Ok(); break;
                    case 0x64:
                        if (++_n.Writes == _n.DieAt) { _n.Dead = true; return; }
                        Array.Copy(m, 4, _n.Flash, _n._addr, m[1] << 8 | m[2]); Ok(); break;
                    case 0x74:
                        var r = new byte[m[1] << 8 | m[2]]; Array.Copy(_n.Flash, _n._addr, r, 0, r.Length);
                        if (_n.BadReads > 0) { _n.BadReads--; r[3] ^= 1; }
                        Ok(r); break;
                }
            }
        }
    }

    static string Err(Action a) { try { a(); return ""; } catch (FlashException e) { return e.Message; } }
    static NanoFlasher F(FakeNano n) { return new NanoFlasher(n.Open) { BusyPatienceMs = 300 }; }

    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "firmware", "AVIX_Drink_V2"))) d = d.Parent;
        return d == null ? null : d.FullName;
    }

    public static void Run()
    {
        string dir = Path.Combine(Root(), "firmware", "AVIX_Drink_V2"), hex = File.ReadAllText(Path.Combine(dir, "AVIX_Drink.hex"));
        var img = FirmwareImage.Parse(hex);
        string ino = File.ReadAllText(Path.Combine(dir, "AVIX_Drink_V2.ino"));
        T.Ok(img.Version != null && img.Version.Equals(FirmwareImage.BannerVersion(ino.Substring(ino.IndexOf("Serial.println(F(\"=== AVIX", StringComparison.Ordinal)))), "firmware drink : le .hex correspond a la version du .ino");
        T.Ok(FirmwareImage.BannerVersion("=== AVIX DRINK SYSTEM V2 - pret ===").Equals(new Version(2, 0)) && FirmwareImage.BannerVersion("AVIXWIND,2") == null, "firmware drink : version de la banniere");
        T.Ok(FirmwareImage.Text(new Version(2, 1)) == "V2.1", "firmware drink : texte de version");

        foreach (int baud in new[] { 115200, 57600 })
        {
            var n = new FakeNano { Baud = baud }; var stages = new List<FlashStage>(); double last = 0;
            var f = F(n); f.Progress = (s, p) => { if (stages.Count == 0 || stages[stages.Count - 1] != s) stages.Add(s); last = p; };
            int got = f.Flash("COM5", img, false);
            T.Ok(got == baud && n.Flash.Take(img.Data.Length).SequenceEqual(img.Data) && !n.Boot, "firmware drink : envoi exact a " + baud + " bauds, box relancee");
            T.Ok(stages.SequenceEqual(new[] { FlashStage.Connect, FlashStage.Write, FlashStage.Verify }) && last == 1, "firmware drink : etapes dans l'ordre");
        }
        var x = new FakeNano { BadReads = 1 }; F(x).Flash("COM5", img, false);
        T.Ok(x.Flash.Take(img.Data.Length).SequenceEqual(img.Data) && x.Writes == 2 * img.Data.Length / FirmwareImage.Page, "firmware drink : relecture fausse, tout est renvoye");
        x = new FakeNano { BadReads = 99 }; T.Ok(Err(() => F(x).Flash("COM5", img, false)).Contains("échoué plusieurs fois"), "firmware drink : relecture toujours fausse");
        x = new FakeNano { Sig = new byte[] { 0x1E, 0x94, 0x06 } }; T.Ok(Err(() => F(x).Flash("COM5", img, false)).Contains("Rien n'a été modifié") && x.Writes == 0, "firmware drink : mauvaise puce refusee");
        foreach (var other in new[] { "AVIXWIND,2\r\n", "AVIXLIGHTBOX,1,128\n", "AVIXBB,1\r\n" })
        {
            x = new FakeNano { Banner = other }; T.Ok(Err(() => F(x).Flash("COM5", img, true)).Contains("pas une drink box") && x.Writes == 0, "firmware drink : " + other.Trim() + " jamais ecrase");
        }
        x = new FakeNano { Banner = "=== AVIX DRINK SYSTEM V2 - pret ===\r\n" }; F(x).Flash("COM5", img, true); T.Ok(x.Flash.Take(img.Data.Length).SequenceEqual(img.Data) && !x.Asked, "firmware drink : ancienne box mise a jour");
        x = new FakeNano(); F(x).Flash("COM5", img, true); T.Ok(x.Asked && x.Flash.Take(img.Data.Length).SequenceEqual(img.Data), "firmware drink : carte neuve programmee");
        x = new FakeNano { DieAt = 10 }; T.Ok(Err(() => F(x).Flash("COM5", img, false)).Contains("coupée"), "firmware drink : debranchee en plein envoi");
        x = new FakeNano { Baud = 9600 }; T.Ok(Err(() => F(x).Flash("COM5", img, false)).Contains("ne répond pas"), "firmware drink : carte muette");
        x = new FakeNano { Dead = true }; T.Ok(Err(() => F(x).Flash("COM5", img, false)).Contains("Aucune carte"), "firmware drink : port absent");
        T.Ok(Err(() => new NanoFlasher((d, b) => { throw new UnauthorizedAccessException(); }) { BusyPatienceMs = 300 }.Flash("COM5", img, false)).Contains("autre programme"), "firmware drink : port occupe");
        foreach (var bad in new[] { "", ":10", hex.Substring(0, 4000), hex.Replace(":10001", ":10002") })
            T.Ok(Err(() => FirmwareImage.Parse(bad)).Contains("Fichier firmware"), "firmware drink : fichier abime refuse");
    }
}
