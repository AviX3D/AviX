// Televersement d'un firmware dans une Arduino Nano (ATmega328P), sans Arduino IDE ni avrdude.
//  Port C# de avix_flash.py (appli Windows « AVIX Drink System » v4.2.0) : protocole STK500v1 du bootloader Arduino.
//   - 115200 bauds : bootloader recent (Optiboot) ; 57600 : « Old Bootloader » (la plupart des clones CH340). Essayes tout seuls.
//   - chaque page ecrite est relue et comparee ; le bootloader et l'EEPROM (sens de la pompe) ne sont jamais touches.
//  Coeur pur : le port serie passe par INanoPort (teste sous Linux avec un faux bootloader).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Avix.Drink.Core
{
    /// <summary>Port serie vu par le televersement. Une coupure leve IOException / InvalidOperationException / UnauthorizedAccessException.</summary>
    public interface INanoPort : IDisposable
    {
        void SetDtrRts(bool on);
        void DiscardInput();
        void Write(byte[] data);
        /// <summary>Lit au plus count octets ; 0 si rien n'arrive dans le delai.</summary>
        int Read(byte[] buffer, int offset, int count, int timeoutMs);
    }

    /// <summary>Erreur expliquee en clair, affichable telle quelle.</summary>
    public class FlashException : Exception
    {
        public bool OpenFailed;                                 // port absent ou occupe
        public FlashException(string message) : base(message) { }
    }

    /// <summary>Firmware compile (.hex Intel) et sa version, lue dans sa banniere.</summary>
    public sealed class FirmwareImage
    {
        public const int Page = 128, MaxSize = 30720;          // 32 Ko - 2 Ko : tient quel que soit le bootloader
        public readonly byte[] Data;
        public readonly Version Version;                        // null si la banniere n'en contient pas

        FirmwareImage(byte[] data) { Data = data; Version = BannerVersion(Encoding.GetEncoding("ISO-8859-1").GetString(data)); }

        /// <summary>« === AVIX DRINK SYSTEM V2.1 - pret === » -> 2.1 ; null si la version n'est pas ecrite.</summary>
        public static Version BannerVersion(string text)
        {
            var m = Regex.Match(text ?? "", @"AVIX DRINK SYSTEM V(\d{1,4})(?:\.(\d{1,4}))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Success ? new Version(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 0) : null;
        }

        public static string Text(Version v) { return v == null ? "version inconnue" : "V" + v.Major + "." + v.Minor; }

        public static FirmwareImage Parse(string hex)
        {
            var mem = new SortedDictionary<int, byte>();
            int bas = 0; bool ended = false;
            var lines = (hex ?? "").Split('\n');
            for (int n = 0; n < lines.Length && !ended; n++)
            {
                string l = lines[n].Trim();
                if (l == "") continue;
                byte[] b = Line(l);
                if (b == null) throw new FlashException("Fichier firmware abîmé (ligne " + (n + 1) + "). Réinstalle le plugin AviX.");
                int addr = (b[1] << 8) | b[2];
                switch (b[3])
                {
                    case 0: for (int i = 0; i < b[0]; i++) mem[bas + addr + i] = b[4 + i]; break;
                    case 1: ended = true; break;
                    case 2: if (b[0] == 2) bas = ((b[4] << 8) | b[5]) << 4; break;
                    case 4: if (b[0] == 2) bas = ((b[4] << 8) | b[5]) << 16; break;
                }
            }
            if (mem.Count == 0 || !ended) throw new FlashException("Fichier firmware incomplet. Réinstalle le plugin AviX.");
            int size = 0;
            foreach (var a in mem.Keys) size = Math.Max(size, a + 1);
            if (size > MaxSize) throw new FlashException("Firmware trop gros pour la Nano.");
            var img = new byte[(size + Page - 1) / Page * Page];
            for (int i = 0; i < img.Length; i++) img[i] = 0xFF;
            foreach (var kv in mem) img[kv.Key] = kv.Value;
            return new FirmwareImage(img);
        }

        static byte[] Line(string l)
        {
            if (l[0] != ':' || l.Length < 11 || l.Length % 2 == 0) return null;
            var b = new byte[(l.Length - 1) / 2];
            int sum = 0;
            for (int i = 0; i < b.Length; i++)
            {
                if (!byte.TryParse(l.Substring(1 + 2 * i, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out b[i])) return null;
                sum += b[i];
            }
            return b.Length == b[0] + 5 && (sum & 0xFF) == 0 ? b : null;
        }
    }

    public enum FlashStage { Check, Connect, Write, Verify }

    public sealed class NanoFlasher
    {
        static readonly int[] Bauds = { 115200, 57600 };
        // autres produits AVIX a base d'Arduino : on refuse de les ecraser
        static readonly string[,] Others = { { "AVIXWIND", "un AviX Wind" }, { "AVIXLIGHTBOX", "une AviX LightBox" }, { "AVIXBB", "une Button Box AviX" },
            { "BUTTON", "une Button Box AviX" }, { "TRACKMAP", "une AviX Track Map" } };

        readonly Func<string, int, INanoPort> _open;           // leve FileNotFoundException / IOException (absent), UnauthorizedAccessException (occupe)
        public Action<FlashStage, double> Progress = (s, f) => { };
        public Action<string> Log = m => { };
        public int BusyPatienceMs = 5000;                       // SimHub peut tester le port pendant une seconde ou deux

        public NanoFlasher(Func<string, int, INanoPort> open) { _open = open; }

        /// <summary>Reponse inattendue du bootloader : on recommence depuis le reset.</summary>
        sealed class ResyncException : Exception { public ResyncException(string m) : base(m) { } }

        static bool IsPortError(Exception e) { return e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException; }

        INanoPort Open(string dev, int baud)
        {
            int t0 = Environment.TickCount;
            while (true)
            {
                try { return _open(dev, baud); }
                catch (Exception e)
                {
                    if (!IsPortError(e) && !(e is ArgumentException)) throw;
                    bool busy = e is UnauthorizedAccessException;
                    if (unchecked(Environment.TickCount - t0) < (busy ? BusyPatienceMs : Math.Min(1000, BusyPatienceMs))) { Thread.Sleep(250); continue; }
                    if (busy) throw new FlashException("Le port " + dev + " est utilisé par un autre programme. Ferme l'appli AVIX Drink System, l'Arduino IDE ou tout autre logiciel qui utilise la box, puis réessaie.") { OpenFailed = true };
                    throw new FlashException("Aucune carte sur " + dev + ". Rebranche la box puis réessaie.") { OpenFailed = true };
                }
            }
        }

        /// <summary>Meme impulsion DTR/RTS que l'Arduino IDE : la Nano redemarre dans son bootloader.</summary>
        static void Reset(INanoPort p)
        {
            p.SetDtrRts(false);
            Thread.Sleep(250);
            p.SetDtrRts(true);
            Thread.Sleep(50);
            p.DiscardInput();
        }

        static void Close(INanoPort p) { try { p.Dispose(); } catch (Exception) { } }

        /// <summary>Laisse la carte se presenter : nom d'un autre produit AVIX, "drink", ou null (carte neuve / inconnue).</summary>
        public string Identify(string dev, int listenMs = 2600)
        {
            var p = Open(dev, 115200);
            try
            {
                Reset(p);
                var got = new StringBuilder();
                var b = new byte[256];
                int t0 = Environment.TickCount; bool asked = false;
                while (unchecked(Environment.TickCount - t0) < listenMs + 600)
                {
                    int n = p.Read(b, 0, b.Length, 100);
                    if (n > 0) got.Append(Encoding.ASCII.GetString(b, 0, n));
                    string u = got.ToString().ToUpperInvariant();
                    if (u.Contains("AVIX DRINK")) return "drink";
                    if (u.Contains("AVIX")) for (int i = 0; i < Others.GetLength(0); i++) if (u.Contains(Others[i, 0])) return Others[i, 1];
                    if (!asked && unchecked(Environment.TickCount - t0) > listenMs) { asked = true; p.Write(new[] { (byte)'?', (byte)'\n' }); }   // la LightBox ne se presente que si on lui demande
                }
                return null;
            }
            catch (Exception e) { if (!IsPortError(e)) throw; return null; }        // la suite donnera une erreur precise
            finally { Close(p); }
        }

        // ---------------------------------------------------------------- bootloader (STK500v1)
        static int ReadAll(INanoPort p, byte[] buf, int timeoutMs)
        {
            int got = 0, t0 = Environment.TickCount;
            while (got < buf.Length)
            {
                int left = timeoutMs - unchecked(Environment.TickCount - t0);
                if (left <= 0) break;
                got += p.Read(buf, got, buf.Length - got, left);
            }
            return got;
        }

        static byte[] Cmd(INanoPort p, byte[] data, int answer = 0, int timeoutMs = 1500)
        {
            var m = new byte[data.Length + 1];
            Array.Copy(data, m, data.Length); m[data.Length] = 0x20;
            p.Write(m);
            var r = new byte[answer + 2];
            int n = ReadAll(p, r, timeoutMs);
            if (n != r.Length || r[0] != 0x14 || r[r.Length - 1] != 0x10) throw new ResyncException("commande 0x" + data[0].ToString("X2") + " : " + n + " octet(s) reçu(s)");
            var o = new byte[answer];
            Array.Copy(r, 1, o, 0, answer);
            return o;
        }

        static bool Sync(INanoPort p)
        {
            var r = new byte[2];
            for (int i = 0; i < 5; i++)
            {
                p.DiscardInput();
                p.Write(new byte[] { 0x30, 0x20 });
                if (ReadAll(p, r, 250) == 2 && r[0] == 0x14 && r[1] == 0x10)
                {
                    Thread.Sleep(30);                                  // reponses en retard : on repart propre
                    p.DiscardInput();
                    Cmd(p, new byte[] { 0x30 });
                    return true;
                }
            }
            return false;
        }

        static void Address(INanoPort p, int a) { int w = a >> 1; Cmd(p, new[] { (byte)0x55, (byte)w, (byte)(w >> 8) }); }

        void Program(INanoPort p, byte[] img)
        {
            const int page = FirmwareImage.Page;
            var sig = Cmd(p, new byte[] { 0x75 }, 3);
            // ATmega328P, 328 et 328PB : meme memoire, le firmware y tourne tel quel
            if (sig[0] != 0x1E || sig[1] != 0x95 || (sig[2] != 0x0F && sig[2] != 0x14 && sig[2] != 0x16))
                throw new FlashException("Cette carte n'est pas une Arduino Nano ATmega328P (puce " + BitConverter.ToString(sig).Replace("-", "") + "). Rien n'a été modifié.");
            Cmd(p, new byte[] { 0x50 });
            for (int a = 0; a < img.Length; a += page)
            {
                Address(p, a);
                var m = new byte[4 + page];
                m[0] = 0x64; m[1] = page >> 8; m[2] = page & 0xFF; m[3] = (byte)'F';
                Array.Copy(img, a, m, 4, page);
                Cmd(p, m);
                Progress(FlashStage.Write, (a + page) / (double)img.Length);
            }
            for (int a = 0; a < img.Length; a += page)
            {
                Address(p, a);
                var r = Cmd(p, new[] { (byte)0x74, (byte)(page >> 8), (byte)(page & 0xFF), (byte)'F' }, page);
                for (int i = 0; i < page; i++) if (r[i] != img[a + i]) throw new ResyncException("relecture différente à 0x" + (a + i).ToString("X4"));
                Progress(FlashStage.Verify, (a + page) / (double)img.Length);
            }
            try { Cmd(p, new byte[] { 0x51 }); }                       // fin : la box redemarre sur le nouveau firmware
            catch (ResyncException) { }                                // tout est deja ecrit et verifie
        }

        /// <summary>Envoie le firmware ; renvoie la vitesse du bootloader. FlashException (message pret a afficher) en cas d'echec.</summary>
        public int Flash(string dev, FirmwareImage image, bool checkBoard)
        {
            if (checkBoard)
            {
                Progress(FlashStage.Check, 0);
                string who = Identify(dev);
                if (who != null && who != "drink")
                    throw new FlashException("La carte sur " + dev + " est " + who + ", pas une drink box. Rien n'a été modifié : choisis un autre port.");
            }
            Progress(FlashStage.Connect, 0);
            bool talked = false;                                       // le bootloader a deja repondu au moins une fois
            try
            {
                for (int attempt = 1; attempt <= 3; attempt++)
                    foreach (int baud in Bauds)
                    {
                        var p = Open(dev, baud);
                        try
                        {
                            Reset(p);
                            if (!Sync(p)) continue;
                            talked = true;
                            Log("bootloader trouvé à " + baud + " bauds");
                            Program(p, image.Data);
                            return baud;
                        }
                        catch (ResyncException e)
                        {
                            Log("essai " + attempt + " à " + baud + " bauds : " + e.Message);
                            Progress(FlashStage.Connect, 0);
                        }
                        finally { Close(p); }
                    }
            }
            catch (Exception e)
            {
                var fe = e as FlashException;
                if (fe != null ? !(fe.OpenFailed && talked) : !IsPortError(e)) throw;
                Log("port perdu : " + e.Message);
                throw new FlashException("La liaison avec la box a été coupée pendant l'envoi. Rebranche le câble USB et recommence : la carte n'est pas abîmée.");
            }
            if (talked) throw new FlashException("L'envoi a échoué plusieurs fois. Essaie un autre câble ou un autre port USB (sans hub), puis recommence.");
            throw new FlashException("La carte sur " + dev + " ne répond pas. Vérifie que c'est bien la box (Arduino Nano), débranche-la, rebranche-la, puis réessaie.");
        }
    }
}
