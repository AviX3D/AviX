// =====================================================================================================
//  AVIX Drink (drink box) : coeur pur, sans SimHub ni WPF ni port serie (teste sous Linux).
//  Reprend a l'identique la logique de l'appli Windows « AVIX Drink System » v4.0.0 (avix_drink.py) :
//   - 2 modes : une dose par appui (0,5 a 15 s, un 2e appui coupe) / tant que j'appuie (20 s max) ;
//   - debit (firmware V2 : SPD:60..255), amorcer (tant qu'on maintient, 20 s max), purger (3 s a l'envers, puis 10 s d'attente) ;
//   - bouton du capot (la box annonce PUMP:ON (bouton) / PUMP:OFF) ; coupure de securite 20 s cote plugin ET cote box ;
//   - hydratation : calibration en ml (10 s de pompage), compteurs de la session et du jour, rappel « pense a boire ».
//  Protocole firmware (115 200 bauds) : '1' marche, '0' arret, '2' a l'envers, "SPD:150\n", "PING\n" -> "PONG".
//  Le temps est passe en secondes (now) : aucune horloge interne, tout est deterministe.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Avix.Drink.Core
{
    public enum DrinkMode { OnePush = 0, Hold = 1 }
    public enum PumpState { Off, On, Rev }

    /// <summary>Declencheur : bouton d'un volant / button box / pedalier / croix (DirectInput) ou touche du clavier.</summary>
    public class DrinkBinding
    {
        public string Type = "";          // "gamepad" | "keyboard" | "" (aucun)
        public string DeviceGuid = "";    // instance DirectInput (peut changer si on change de port USB)
        public string ProductGuid = "";   // modele DirectInput (identique pour deux boxes du meme modele)
        public string DeviceName = "";
        public int Ordinal = 0;           // rang parmi les peripheriques du meme modele (deux button box identiques)
        public int Button = -1;           // 0..127 = bouton, 128..143 = croix / POV (voir DrinkPads)
        public int Key = 0;               // code de touche virtuelle Windows (VK_*)
        public string KeyName = "";
        public bool IsSet { get { return (Type == "gamepad" && Button >= 0 && Button < DrinkPads.VirtualCount) || (Type == "keyboard" && Key > 0); } }
        public string Text
        {
            get
            {
                if (Type == "gamepad" && Button >= 0) return DrinkPads.ButtonText(Button) + (DeviceName != "" ? " de « " + DeviceName + (Ordinal > 0 ? " #" + (Ordinal + 1) : "") + " »" : "");
                if (Type == "keyboard" && Key > 0) return "Touche " + (KeyName != "" ? KeyName : "code " + Key);
                return "Aucun bouton choisi";
            }
        }
    }

    /// <summary>Un peripherique DirectInput vu par le plugin (sans SharpDX : sert au choix du peripherique, teste sous Linux).</summary>
    public class DrinkPadInfo
    {
        public Guid Instance, Product;
        public string Name = "";
        public int Ordinal;               // rang parmi les peripheriques du meme modele (ordre d'enumeration)
        public int Buttons, Povs;
        public string Kind = "";          // volant, button box, pedalier... (type DirectInput, pour l'affichage)
        public string Label { get { return Name + (Ordinal > 0 ? " #" + (Ordinal + 1) : ""); } }
    }

    /// <summary>
    ///  Boutons « virtuels » d'un peripherique : 0..127 = boutons DirectInput, 128..143 = 4 croix (POV) x 4 directions.
    ///  Lecture en deux temps a chaque cycle : les evenements bufferises (ApplyUpdate, rien ne se perd entre deux lectures :
    ///  impulsions courtes des encodeurs et palettes de button box) puis l'etat courant (SetState). Down(i) = enfonce OU vu
    ///  enfonce depuis le dernier cycle. EndCycle() memorise l'etat pour detecter les nouveaux appuis.
    /// </summary>
    public sealed class DrinkPadButtons
    {
        public readonly bool[] Cur = new bool[DrinkPads.VirtualCount], Prev = new bool[DrinkPads.VirtualCount], Latch = new bool[DrinkPads.VirtualCount];
        readonly int[] _povPressed = { -1, -1, -1, -1 };   // derniere valeur de croix non centree (pour la direction apprise)

        public bool Down(int i) { return i >= 0 && i < Cur.Length && (Cur[i] || Latch[i]); }

        /// <summary>Evenement bufferise DirectInput (JoystickUpdate.RawOffset / Value).</summary>
        public void ApplyUpdate(int rawOffset, int value)
        {
            if (rawOffset >= DrinkPads.ButtonOffset && rawOffset < DrinkPads.ButtonOffset + 128)
            {
                if ((value & 0x80) != 0) Latch[rawOffset - DrinkPads.ButtonOffset] = true;
            }
            else if (rawOffset >= DrinkPads.PovOffset && rawOffset < DrinkPads.PovOffset + 16 && (rawOffset - DrinkPads.PovOffset) % 4 == 0)
            {
                int pov = (rawOffset - DrinkPads.PovOffset) / 4, dirs = DrinkPads.PovDirs(value);
                if (dirs == 0) return;
                _povPressed[pov] = value;
                for (int d = 0; d < 4; d++) if ((dirs & (1 << d)) != 0) Latch[DrinkPads.PovBase + pov * 4 + d] = true;
            }
        }

        /// <summary>Etat courant (JoystickState.Buttons / PointOfViewControllers).</summary>
        public void SetState(bool[] buttons, int[] povs)
        {
            for (int i = 0; i < 128; i++) Cur[i] = buttons != null && i < buttons.Length && buttons[i];
            for (int p = 0; p < 4; p++)
            {
                int v = povs != null && p < povs.Length ? povs[p] : -1, dirs = DrinkPads.PovDirs(v);
                if (dirs != 0) _povPressed[p] = v;
                for (int d = 0; d < 4; d++) Cur[DrinkPads.PovBase + p * 4 + d] = (dirs & (1 << d)) != 0;
            }
        }

        /// <summary>Premier nouvel appui de ce cycle (apprentissage), -1 si aucun. Croix : la direction la plus proche.</summary>
        public int FirstNewPress()
        {
            for (int i = 0; i < 128; i++) if (Down(i) && !Prev[i]) return i;
            for (int p = 0; p < 4; p++)
            {
                bool rose = false;
                for (int d = 0; d < 4; d++) { int i = DrinkPads.PovBase + p * 4 + d; if (Down(i) && !Prev[i]) rose = true; }
                if (!rose) continue;
                int dir = DrinkPads.PovPrimary(_povPressed[p]);
                if (dir >= 0) return DrinkPads.PovBase + p * 4 + dir;
            }
            return -1;
        }

        /// <summary>Fin de cycle : l'etat courant devient la reference, les appuis memorises sont consommes.</summary>
        public void EndCycle() { Array.Copy(Cur, Prev, Cur.Length); Array.Clear(Latch, 0, Latch.Length); }

        /// <summary>Nouvelle reference sans rien declencher (debut d'apprentissage, peripherique (re)branche).</summary>
        public void Baseline() { Array.Copy(Cur, Prev, Cur.Length); Array.Clear(Latch, 0, Latch.Length); }
    }

    public static class DrinkPads
    {
        public const int PovBase = 128, VirtualCount = 144;
        public const int PovOffset = 32, ButtonOffset = 48;                // offsets DIJOYSTATE2 (JoystickUpdate.RawOffset)
        static readonly string[] DirNames = { "haut", "droite", "bas", "gauche" };

        /// <summary>Directions enfoncees d'une croix (bit 0 haut, 1 droite, 2 bas, 3 gauche) ; les diagonales comptent pour les deux.</summary>
        public static int PovDirs(int value)
        {
            if (value < 0 || value >= 36000) return 0;                     // centre (-1 / 0xFFFF / 65535)
            double a = value / 100.0;
            int m = 0;
            if (a >= 292.5 || a <= 67.5) m |= 1;
            if (a >= 22.5 && a <= 157.5) m |= 2;
            if (a >= 112.5 && a <= 247.5) m |= 4;
            if (a >= 202.5 && a <= 337.5) m |= 8;
            return m;
        }

        /// <summary>Direction la plus proche (0 haut, 1 droite, 2 bas, 3 gauche), -1 si centre.</summary>
        public static int PovPrimary(int value)
        {
            if (value < 0 || value >= 36000) return -1;
            return (int)Math.Round(value / 9000.0) % 4;
        }

        public static string ButtonText(int b)
        {
            if (b < PovBase) return "Bouton " + (b + 1);
            int pov = (b - PovBase) / 4, dir = (b - PovBase) % 4;
            return "Croix" + (pov > 0 ? " " + (pov + 1) : "") + " " + DirNames[dir];
        }

        /// <summary>Rang de chaque peripherique parmi ceux du meme modele (meme ProductGuid, sinon meme nom), dans l'ordre d'enumeration.</summary>
        public static void AssignOrdinals(IList<DrinkPadInfo> pads)
        {
            for (int i = 0; i < pads.Count; i++)
            {
                int n = 0;
                for (int j = 0; j < i; j++) if (SameModel(pads[i], pads[j])) n++;
                pads[i].Ordinal = n;
            }
        }

        static bool SameModel(DrinkPadInfo a, DrinkPadInfo b)
        {
            if (a.Product != Guid.Empty && b.Product != Guid.Empty) return a.Product == b.Product;
            return string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        ///  Retrouve le peripherique du declencheur : instance exacte, puis meme modele (rang), puis meme nom (rang), puis nom approchant
        ///  (reglage repris de l'appli Windows, nom SDL). Sans aucune info : seulement s'il n'y a qu'un peripherique. -1 = absent.
        /// </summary>
        public static int Match(DrinkBinding b, IList<DrinkPadInfo> pads)
        {
            if (b == null || pads == null || pads.Count == 0) return -1;
            Guid g;
            if (Guid.TryParse(b.DeviceGuid ?? "", out g) && g != Guid.Empty)
                for (int i = 0; i < pads.Count; i++) if (pads[i].Instance == g) return i;
            if (Guid.TryParse(b.ProductGuid ?? "", out g) && g != Guid.Empty)
            {
                int r = Pick(pads, p => p.Product == g, b.Ordinal);
                if (r >= 0) return r;
            }
            string name = (b.DeviceName ?? "").Trim();
            if (name != "")
            {
                int r = Pick(pads, p => string.Equals(p.Name.Trim(), name, StringComparison.OrdinalIgnoreCase), b.Ordinal);
                if (r >= 0) return r;
                if (name.Length >= 4 && (b.DeviceGuid ?? "") == "" && (b.ProductGuid ?? "") == "")   // nom approchant : reglage de l'appli seulement
                {
                    var loose = new List<int>();
                    for (int i = 0; i < pads.Count; i++)
                    {
                        string n = pads[i].Name.Trim();
                        if (n.Length >= 4 && (n.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)) loose.Add(i);
                    }
                    if (loose.Count == 1) return loose[0];
                }
            }
            // reglage repris de l'ancienne appli (aucun GUID DirectInput) : un seul peripherique branche = c'est lui
            if ((b.DeviceGuid ?? "") == "" && (b.ProductGuid ?? "") == "" && pads.Count == 1) return 0;
            return -1;
        }

        // meme modele : uniquement au meme rang (si la box #2 est debranchee, on ne se rabat pas sur la box #1)
        static int Pick(IList<DrinkPadInfo> pads, Func<DrinkPadInfo, bool> same, int ordinal)
        {
            for (int i = 0; i < pads.Count; i++) if (same(pads[i]) && pads[i].Ordinal == ordinal) return i;
            return -1;
        }
    }

    public class DrinkSettings
    {
        public int Version = 1;
        public DrinkBinding Binding = new DrinkBinding();
        public DrinkMode Mode = DrinkMode.OnePush;
        public int DoseMs = 4000;
        public int Speed = 255;               // firmware V2 uniquement (60..255)
        public double MlPerS = 0;             // calibration (0 = non calibre)
        public string LastPort = "";
        public string ForcedPort = "";        // avance : port impose (ancien firmware sans banniere)
        public int ReminderMin = 0;           // rappel hydratation (0 = desactive)
        public bool ReminderSound = true;     // son Windows avec le rappel
        public string Today = "";
        public double TodayS = 0;             // secondes de pompage aujourd'hui
        public int TodaySips = 0;
        public bool ImportedFromApp = false;  // reglages de l'appli Windows deja repris

        public const int DoseMinMs = 500, DoseMaxMs = 15000;

        public void Sanitize()
        {
            if (Binding == null) Binding = new DrinkBinding();
            if (Binding.Type == null) Binding.Type = "";
            if (Binding.DeviceGuid == null) Binding.DeviceGuid = "";
            if (Binding.ProductGuid == null) Binding.ProductGuid = "";
            if (Binding.Ordinal < 0) Binding.Ordinal = 0;
            if (Binding.DeviceName == null) Binding.DeviceName = "";
            if (Binding.KeyName == null) Binding.KeyName = "";
            DoseMs = Math.Max(DoseMinMs, Math.Min(DoseMaxMs, DoseMs));
            Speed = Math.Max(60, Math.Min(255, Speed));
            if (double.IsNaN(MlPerS) || MlPerS < 0) MlPerS = 0;
            ReminderMin = Math.Max(0, Math.Min(120, ReminderMin));
            if (!Enum.IsDefined(typeof(DrinkMode), Mode)) Mode = DrinkMode.OnePush;
            if (LastPort == null) LastPort = "";
            if (ForcedPort == null) ForcedPort = "";
            if (Today == null) Today = "";
            if (double.IsNaN(TodayS) || TodayS < 0) TodayS = 0;
            if (TodaySips < 0) TodaySips = 0;
        }
    }

    /// <summary>Etat de la pompe et toutes les regles de l'appli. Les commandes a envoyer a la box sortent par Out.</summary>
    public class DrinkController
    {
        public const double HoldMaxS = 20, PurgeS = 3, PurgeCooldownS = 10, PrimeMaxS = 20, CalibS = 10;

        readonly Func<DrinkSettings> _s;
        public readonly Queue<string> Out = new Queue<string>();     // '1', '0', '2', "SPD:x\n"
        public readonly List<string> Events = new List<string>();     // messages pour le journal / l'interface (vide par l'appelant)
        public Action<DrinkSettings> Save = s => { };                 // appele quand les compteurs du jour changent

        public bool Connected;
        public string Firmware = "";          // "v2" | "v1"
        public PumpState Pump = PumpState.Off;
        public string Source = "";            // "app" | "capot" | "prime" | "calib" | "purge"
        public double T0;                     // debut de la marche en cours
        public double DoseEnd = -1, DoseLen;  // dose en cours (barre de progression)
        double _safetyAt = -1, _purgeEnd = -1, _purgeReadyAt = -1, _calibEnd = -1;
        public bool PurgeReady = true;
        public bool CalibWaitingMl;           // 10 s de calibration faites : on attend les ml mesures
        bool _inputDown;
        public double SessionS; public int SessionSips;
        double _lastSip = -1, _lastRemind = -1, _started;
        public double RemindUntil = -1;       // propriete « pense a boire » active jusqu'a cet instant

        public DrinkController(Func<DrinkSettings> settings, double now) { _s = settings; _started = now; }
        DrinkSettings S { get { return _s(); } }

        void Log(string m) { Events.Add(m); }

        // ------------------------------------------------------------------ liaison
        public void OnConnected(string fw, double now)
        {
            Connected = true; Firmware = fw ?? "";
            if (Pump != PumpState.Off) Stopped(now);
            Out.Clear();
            Out.Enqueue("0");                                    // pompe arretee par securite
            if (Firmware == "v2") Out.Enqueue("SPD:" + S.Speed + "\n");
        }

        public void OnLost(double now)
        {
            Connected = false;
            if (Pump != PumpState.Off) Stopped(now);
            Out.Clear();
        }

        public void SetSpeed(int speed)
        {
            S.Speed = Math.Max(60, Math.Min(255, speed));
            if (Connected && Firmware == "v2") Out.Enqueue("SPD:" + S.Speed + "\n");
        }

        /// <summary>Ligne recue de la box (PUMP:ON (bouton), BTN:1, WARN..., banniere AVIX apres redemarrage).</summary>
        public void OnRx(string line, double now)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            string u = line.Trim().ToUpperInvariant();
            if (u.StartsWith("PUMP:"))
            {
                string st = u.Substring(5).Split(' ')[0];
                int a = line.IndexOf('('), b = line.IndexOf(')');
                string src = a >= 0 && b > a ? line.Substring(a + 1, b - a - 1) : "";
                // les echos de nos propres commandes (appli / serie) sont ignores
                if (st == "ON" && Pump == PumpState.Off && src.Contains("bouton")) Started("capot", now);
                else if (st == "OFF" && Pump != PumpState.Off && (Source == "capot" || src.Contains("securite"))) Stopped(now);
                if (src.Contains("securite")) Log("La box a coupé la pompe (sécurité 20 s)");
                return;
            }
            if (u.StartsWith("BTN:")) { Log("Bouton du capot " + (u.EndsWith("1") ? "appuyé" : "relâché")); return; }
            if (u.StartsWith("WARN") || u.StartsWith("ERR")) { Log("Box : " + line.Trim()); return; }
            if (u.Contains("AVIX"))
            {   // la Nano a redemarre toute seule (chute de tension...)
                if (Connected)
                {
                    Log("La box a redémarré");
                    if (Pump != PumpState.Off) Stopped(now);
                    if (Firmware == "v2") Out.Enqueue("SPD:" + S.Speed + "\n");
                }
                return;
            }
            if (u == "PONG" || u.StartsWith("OK:")) return;
            Log("Box → " + line.Trim());
        }

        // ------------------------------------------------------------------ pompe
        void Started(string src, double now)
        {
            Pump = PumpState.On; Source = src; T0 = now;
            _safetyAt = now + HoldMaxS + 0.5;
        }

        void Stopped(double now)
        {
            if (Pump == PumpState.On && Source != "prime" && Source != "calib")
                Count(Math.Min(now - T0, HoldMaxS), now);
            if (_calibEnd >= 0) { _calibEnd = -1; Log("Calibration interrompue, relance-la."); }
            if (Pump == PumpState.Rev) { _purgeEnd = -1; PurgeCooldown(now); }
            Pump = PumpState.Off; Source = ""; DoseEnd = -1; _safetyAt = -1;
        }

        void Count(double secs, double now)
        {
            if (secs < 0.15) return;
            RollDay(now);
            SessionS += secs; SessionSips++;
            S.TodayS += secs; S.TodaySips++;
            _lastSip = now;
            Save(S);
        }

        bool PumpOn(string src, double now)
        {
            if (!Connected) { Log("Branche la box d'abord."); return false; }
            if (Pump == PumpState.Rev) return false;
            if (Pump == PumpState.On) return Source == src;      // deja en marche pour une autre raison
            Out.Enqueue("1");
            Started(src, now);
            Log("Pompe : marche" + (src == "prime" ? " (amorçage)" : src == "calib" ? " (calibration)" : ""));
            return true;
        }

        public void PumpOff(double now, string why = null)
        {
            if (Pump == PumpState.Off) return;
            Out.Enqueue("0");
            Stopped(now);
            Log("Pompe : arrêt" + (why != null ? " (" + why + ")" : ""));
        }

        public void EmergencyStop(double now)
        {
            if (Connected) Out.Enqueue("0");
            if (Pump != PumpState.Off) Stopped(now);
            Log("STOP");
        }

        /// <summary>Bouton « Tester une dose » / action SimHub Boire : une dose, ou arret si une dose coule deja.</summary>
        public void TestDose(double now)
        {
            if (Pump != PumpState.Off) { PumpOff(now, "appui"); return; }
            Dose(S.DoseMs / 1000.0, now);
        }

        void Dose(double secs, double now)
        {
            if (!PumpOn("app", now)) return;
            DoseLen = secs; DoseEnd = now + secs;
        }

        public void Prime(bool down, double now)
        {
            if (down)
            {
                if (Pump != PumpState.Off) return;
                if (PumpOn("prime", now)) { DoseLen = PrimeMaxS; DoseEnd = now + PrimeMaxS; }
            }
            else if (Source == "prime") PumpOff(now);
        }

        public bool Purge(double now)
        {
            if (!Connected) { Log("Branche la box d'abord."); return false; }
            if (!PurgeReady) { Log("Purge disponible dans quelques secondes."); return false; }
            if (Pump == PumpState.On) PumpOff(now);
            Out.Enqueue("2");
            Pump = PumpState.Rev; Source = "purge"; T0 = now; PurgeReady = false;
            _purgeEnd = now + PurgeS;
            Log("Purge : 3 s à l'envers");
            return true;
        }

        void PurgeCooldown(double now) { PurgeReady = false; _purgeReadyAt = now + PurgeCooldownS; }

        public void CalibStart(double now)
        {
            if (Pump != PumpState.Off) return;
            CalibWaitingMl = false;
            if (PumpOn("calib", now)) { _calibEnd = now + CalibS; DoseLen = CalibS; DoseEnd = now + CalibS; }
        }

        /// <summary>Quantite mesuree apres 10 s de pompage (1..1000 ml) -> debit en ml/s. false si la valeur est hors bornes.</summary>
        public bool CalibSave(double ml)
        {
            if (double.IsNaN(ml) || ml < 1 || ml > 1000) return false;
            S.MlPerS = Math.Round(ml / CalibS, 2);
            CalibWaitingMl = false;
            Log("Calibration : " + S.MlPerS.ToString("0.##", CultureInfo.InvariantCulture) + " ml/s");
            Save(S);
            return true;
        }

        // ------------------------------------------------------------------ declencheur (bouton du volant / touche)
        public void OnInput(bool down, double now)
        {
            if (down)
            {
                if (_inputDown) return;                          // repetition / appui maintenu
                _inputDown = true;
                if (Source == "calib" || Source == "prime" || Source == "purge") return;
                if (S.Mode == DrinkMode.OnePush)
                {
                    if (Pump == PumpState.On && Source == "app") PumpOff(now, "appui");
                    else Dose(S.DoseMs / 1000.0, now);
                }
                else PumpOn("app", now);
            }
            else
            {
                bool was = _inputDown;
                _inputDown = false;
                if (was && S.Mode == DrinkMode.Hold && Source == "app") PumpOff(now);
            }
        }

        /// <summary>Bouton tout juste appris et encore enfonce : considere comme tenu, sans declencher de gorgee.</summary>
        public void MarkHeld() { _inputDown = true; }

        /// <summary>Peripherique du declencheur debranche en mode maintien : la pompe s'arrete.</summary>
        public void OnInputLost(double now)
        {
            if (_inputDown && S.Mode == DrinkMode.Hold && Source == "app") PumpOff(now, "volant débranché");
            _inputDown = false;
        }

        // ------------------------------------------------------------------ minuteries (a appeler souvent, ~20 fois/s)
        /// <returns>true quand il faut afficher le rappel « pense a boire ».</returns>
        public bool Tick(double now)
        {
            if (DoseEnd >= 0 && now >= DoseEnd && Pump == PumpState.On && (Source == "app" || Source == "prime"))
                PumpOff(now, Source == "prime" ? "amorçage 20 s max" : null);
            if (_calibEnd >= 0 && now >= _calibEnd)
            {
                _calibEnd = -1;
                PumpOff(now);
                CalibWaitingMl = true;
                Log("Mesure la quantité dans le verre, puis entre-la en ml.");
            }
            if (_safetyAt >= 0 && now >= _safetyAt && Pump == PumpState.On) PumpOff(now, "sécurité 20 s");
            if (_purgeEnd >= 0 && now >= _purgeEnd)
            {
                _purgeEnd = -1;
                Out.Enqueue("0");
                Pump = PumpState.Off; Source = "";
                PurgeCooldown(now);
            }
            if (!PurgeReady && _purgeReadyAt >= 0 && now >= _purgeReadyAt) { PurgeReady = true; _purgeReadyAt = -1; }

            int rm = S.ReminderMin;
            if (rm > 0)
            {
                double refT = Math.Max(_lastSip, Math.Max(_lastRemind, _started));
                if (now - refT > rm * 60)
                {
                    _lastRemind = now;
                    RemindUntil = now + 10;
                    Log("Pense à boire : pas de gorgée depuis " + rm + " min");
                    return true;
                }
            }
            return false;
        }

        public bool Reminding(double now) { return now < RemindUntil; }

        /// <summary>Progression de la dose / amorcage / calibration en cours (0..1), -1 si rien.</summary>
        public double Progress(double now)
        {
            if (Pump == PumpState.Rev) return Math.Min(1, (now - T0) / PurgeS);
            if (Pump != PumpState.On || DoseEnd < 0 || DoseLen <= 0) return -1;
            return Math.Max(0, Math.Min(1, 1 - (DoseEnd - now) / DoseLen));
        }

        // ------------------------------------------------------------------ hydratation
        public Func<DateTime> Clock = () => DateTime.Now;
        public void RollDay(double now)
        {
            string today = Clock().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (S.Today != today) { S.Today = today; S.TodayS = 0; S.TodaySips = 0; Save(S); }
        }

        public void ResetToday() { S.TodayS = 0; S.TodaySips = 0; Save(S); }

        /// <summary>Quantite lisible : en ml si calibre, sinon en secondes de pompage.</summary>
        public static string Qty(double secs, int sips, double mlPerS)
        {
            string g = sips + (sips > 1 ? " gorgées" : " gorgée");
            if (mlPerS > 0) return g + " · " + Math.Round(secs * mlPerS) + " ml";
            return g + " · " + secs.ToString("0.#", CultureInfo.InvariantCulture) + " s de pompage";
        }
    }

    /// <summary>Reprise des reglages de l'appli Windows (%APPDATA%\AVIX3D\drink_settings.json, format v4 et v3).</summary>
    public static class DrinkAppImport
    {
        /// <summary>Remplit s depuis le JSON de l'appli. Renvoie la liste de ce qui a ete repris.</summary>
        public static List<string> Apply(Newtonsoft.Json.Linq.JObject raw, DrinkSettings s)
        {
            var done = new List<string>();
            if (raw == null) return done;
            Func<string, Newtonsoft.Json.Linq.JToken> g = k => raw[k];
            var mode = (string)g("pump_mode");
            if (mode == "hold" || mode == "push_to_drink") { s.Mode = DrinkMode.Hold; done.Add("mode « tant que j'appuie »"); }
            else if (mode == "one_push") { s.Mode = DrinkMode.OnePush; done.Add("mode « une dose par appui »"); }
            if (g("dose_ms") != null && g("dose_ms").Type == Newtonsoft.Json.Linq.JTokenType.Integer) { s.DoseMs = (int)g("dose_ms"); done.Add("durée de dose"); }
            if (g("speed") != null && g("speed").Type == Newtonsoft.Json.Linq.JTokenType.Integer) { s.Speed = (int)g("speed"); done.Add("débit"); }
            if (g("ml_per_s") != null && (g("ml_per_s").Type == Newtonsoft.Json.Linq.JTokenType.Float || g("ml_per_s").Type == Newtonsoft.Json.Linq.JTokenType.Integer) && (double)g("ml_per_s") > 0) { s.MlPerS = (double)g("ml_per_s"); done.Add("calibration"); }
            if (g("reminder_min") != null && g("reminder_min").Type == Newtonsoft.Json.Linq.JTokenType.Integer) { s.ReminderMin = (int)g("reminder_min"); if (s.ReminderMin > 0) done.Add("rappel hydratation"); }
            if (g("last_port") != null && g("last_port").Type == Newtonsoft.Json.Linq.JTokenType.String) s.LastPort = (string)g("last_port");
            if (g("forced_port") != null && g("forced_port").Type == Newtonsoft.Json.Linq.JTokenType.String) { s.ForcedPort = (string)g("forced_port"); done.Add("port impose"); }
            if (g("today") != null && g("today").Type == Newtonsoft.Json.Linq.JTokenType.String)
            {
                s.Today = (string)g("today");
                if (g("today_s") != null) s.TodayS = (double)g("today_s");
                if (g("today_sips") != null) s.TodaySips = (int)g("today_sips");
                done.Add("compteur du jour");
            }
            // declencheur v4 : {"type":"gamepad","guid","name","button"} | {"type":"keyboard","key","scan"} ; v3 : assigned_btn / assigned_key
            var b = g("binding") as Newtonsoft.Json.Linq.JObject;
            if (b == null)
            {
                if ((string)g("input_mode") == "keyboard" && g("assigned_key") != null) b = new Newtonsoft.Json.Linq.JObject { { "type", "keyboard" }, { "key", ((string)g("assigned_key") ?? "").ToLowerInvariant() } };
                else if (g("assigned_btn") != null && g("assigned_btn").Type == Newtonsoft.Json.Linq.JTokenType.Integer) b = new Newtonsoft.Json.Linq.JObject { { "type", "gamepad" }, { "name", "" }, { "button", (int)g("assigned_btn") } };
            }
            if (b != null)
            {
                string t = (string)b["type"];
                if (t == "gamepad" && b["button"] != null && (int)b["button"] >= 0)
                {
                    s.Binding = new DrinkBinding { Type = "gamepad", Button = (int)b["button"], DeviceName = ((string)b["name"] ?? "").Trim() };
                    done.Add("bouton du volant");
                }
                else if (t == "keyboard")
                {
                    int vk = KeyNames.ToVk((string)b["key"]);
                    if (vk > 0) { s.Binding = new DrinkBinding { Type = "keyboard", Key = vk, KeyName = KeyNames.Name(vk) }; done.Add("touche clavier"); }
                }
            }
            s.Sanitize();
            return done;
        }
    }

    /// <summary>Noms de touches (style de la bibliotheque Python « keyboard ») &lt;-&gt; codes de touches virtuelles Windows.</summary>
    public static class KeyNames
    {
        static readonly Dictionary<string, int> Map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "space", 0x20 }, { "espace", 0x20 }, { "enter", 0x0D }, { "entrée", 0x0D }, { "tab", 0x09 }, { "backspace", 0x08 },
            { "shift", 0x10 }, { "ctrl", 0x11 }, { "alt", 0x12 }, { "pause", 0x13 }, { "caps lock", 0x14 },
            { "page up", 0x21 }, { "page down", 0x22 }, { "end", 0x23 }, { "home", 0x24 }, { "left", 0x25 }, { "up", 0x26 }, { "right", 0x27 }, { "down", 0x28 },
            { "insert", 0x2D }, { "delete", 0x2E }, { "suppr", 0x2E },
            { "num 0", 0x60 }, { "num 1", 0x61 }, { "num 2", 0x62 }, { "num 3", 0x63 }, { "num 4", 0x64 }, { "num 5", 0x65 }, { "num 6", 0x66 }, { "num 7", 0x67 }, { "num 8", 0x68 }, { "num 9", 0x69 },
            { "*", 0x6A }, { "+", 0x6B }, { "-", 0x6D }, { "/", 0x6F }, { "scroll lock", 0x91 },
        };

        public static int ToVk(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return 0;
            string k = key.Trim();
            int vk;
            if (Map.TryGetValue(k, out vk)) return vk;
            if (k.Length == 1)
            {
                char c = char.ToUpperInvariant(k[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return c;
            }
            if ((k[0] == 'f' || k[0] == 'F') && int.TryParse(k.Substring(1), out vk) && vk >= 1 && vk <= 24) return 0x70 + vk - 1;
            return 0;
        }

        public static string Name(int vk)
        {
            if ((vk >= 'A' && vk <= 'Z') || (vk >= '0' && vk <= '9')) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
            if (vk >= 0x60 && vk <= 0x69) return "Pavé num. " + (vk - 0x60);
            foreach (var kv in Map) if (kv.Value == vk && !kv.Key.Contains("é")) return kv.Key.Length > 1 ? char.ToUpperInvariant(kv.Key[0]) + kv.Key.Substring(1) : kv.Key;
            return "code " + vk;
        }
    }
}
