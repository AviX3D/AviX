// Module "Drink" : la box AVIX Drink (pompe a boisson) pilotee directement par SimHub, sans l'appli Windows.
//  Meme comportement que « AVIX Drink System » v4.0.0 : une dose par appui / tant que j'appuie, debit, amorcer, purger, STOP,
//  calibration en ml, compteurs d'hydratation, rappel « pense a boire », bouton du capot. Reglages de l'appli repris au 1er lancement.
// Firmware de la box (firmware/AVIX_Drink_V2) embarque dans la DLL : mis a jour ou installe sur une Nano neuve depuis l'onglet, sans Arduino IDE.
// Proprietes (prefixe AviX.Drink.) : Connecte, Port, Firmware, Pompe (Arret / Marche / Purge), Source, Mode, DoseS, Progression (0-1),
//   GorgeesSession, MlSession, GorgeesJour, MlJour, SecondesJour, PenseABoire, Declencheur.
// Actions : Boire (une dose, ou arret si ca coule), Stop, Purger.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using GameReaderCommon;
using Newtonsoft.Json.Linq;
using SimHub.Plugins;
using Avix.Suite;
using Avix.Drink.Core;

namespace Avix.Drink
{
    public class AvixDrink : AvixModuleBase
    {
        const string SettingsKey = "Settings";
        public DrinkSettings Settings;
        internal DrinkController Ctl;
        internal DrinkLink Link;
        internal DrinkInput Input;
        readonly object _lock = new object();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        Thread _thread;
        volatile bool _run;
        public string ImportReport = "";
        // ---- firmware de la box
        const string FirmwareResource = "Avix.Drink.AVIX_Drink.hex";
        public FirmwareImage Firmware;                 // embarque dans la DLL (null si illisible)
        public string FlashMessage = "";               // resultat du dernier envoi
        public bool FlashFailed;
        readonly System.Collections.Generic.List<string> _log = new System.Collections.Generic.List<string>();
        public event Action<DrinkBinding> Learned = b => { };
        public event Action LearnCancelled = () => { };

        public override string Id { get { return "Drink"; } }
        public override string Title { get { return "Drink"; } }
        public override string Description { get { return "Box AVIX Drink : boire en roulant avec un bouton du volant, dose, débit, purge, compteur d'hydratation."; } }
        public override Type LegacyType { get { return null; } }
        public override string LegacyAssemblyName { get { return null; } }

        public double Now { get { return _clock.Elapsed.TotalSeconds; } }

        public override System.Windows.Controls.Control CreateSettingsView() { return new DrinkSettingsView(this); }

        public static string AppSettingsPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AVIX3D", "drink_settings.json"); }
        }

        public override void Init(PluginManager pluginManager)
        {
            Settings = this.ReadCommonSettings<DrinkSettings>(SettingsKey, () => new DrinkSettings()) ?? new DrinkSettings();
            Settings.Sanitize();
            if (!Settings.ImportedFromApp) ImportFromApp(false);

            Ctl = new DrinkController(() => Settings, Now) { Save = s => SaveSoon() };
            Ctl.RollDay(Now);

            Link = new DrinkLink(() => Settings.LastPort, () => Settings.ForcedPort);
            Link.Connected = (port, fw) => { lock (_lock) { Ctl.OnConnected(fw, Now); if (Settings.LastPort != port) { Settings.LastPort = port; SaveSoon(); } Flush(); } };
            Link.Lost = why => { lock (_lock) { Ctl.OnLost(Now); Flush(); } if (!Link.Flashing) FlashMessage = ""; };
            Link.Rx = line => { lock (_lock) { Ctl.OnRx(line, Now); Flush(); } };
            Link.FlashLog = m => AddLog(m);
            Link.FlashDone = (ok, message) => { FlashFailed = !ok; FlashMessage = message; AddLog((ok ? "" : "Firmware : ") + message); };
            LoadFirmware();
            Link.NextCommand = () => { lock (_lock) return Ctl.Out.Count > 0 ? Ctl.Out.Dequeue() : null; };

            Input = new DrinkInput();
            Input.Learned = b => { lock (_lock) { Settings.Binding = b; SaveSoon(); AddLog("Déclencheur : " + b.Text); } Learned(b); };
            Input.LearnCancelled = () => LearnCancelled();

            this.AttachDelegate("Connecte", () => Link.IsConnected);
            this.AttachDelegate("Port", () => Link.Port);
            this.AttachDelegate("Firmware", () => Link.Firmware);
            this.AttachDelegate("Pompe", () => Ctl.Pump == PumpState.On ? "Marche" : Ctl.Pump == PumpState.Rev ? "Purge" : "Arret");
            this.AttachDelegate("Source", () => Ctl.Source);
            this.AttachDelegate("Mode", () => Settings.Mode == DrinkMode.Hold ? "Maintien" : "Dose");
            this.AttachDelegate("DoseS", () => Settings.DoseMs / 1000.0);
            this.AttachDelegate("Progression", () => Math.Max(0, Ctl.Progress(Now)));
            this.AttachDelegate("GorgeesSession", () => Ctl.SessionSips);
            this.AttachDelegate("MlSession", () => Settings.MlPerS > 0 ? Math.Round(Ctl.SessionS * Settings.MlPerS) : 0);
            this.AttachDelegate("GorgeesJour", () => Settings.TodaySips);
            this.AttachDelegate("MlJour", () => Settings.MlPerS > 0 ? Math.Round(Settings.TodayS * Settings.MlPerS) : 0);
            this.AttachDelegate("SecondesJour", () => Math.Round(Settings.TodayS, 1));
            this.AttachDelegate("PenseABoire", () => Ctl.Reminding(Now));
            this.AttachDelegate("Declencheur", () => Settings.Binding.Text);

            this.AddAction("Boire", (a, b) => Do(c => c.TestDose(Now)));
            this.AddAction("Stop", (a, b) => Do(c => c.EmergencyStop(Now)));
            this.AddAction("Purger", (a, b) => Do(c => c.Purge(Now)));

            Link.Start();
            _run = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "AvixDrink-input" };
            _thread.Start();
        }

        /// <summary>Reprend les reglages de l'appli Windows (au 1er lancement, ou bouton « Reprendre »).</summary>
        public bool ImportFromApp(bool manual)
        {
            try
            {
                string p = AppSettingsPath;
                if (!File.Exists(p)) { if (manual) ImportReport = "Aucun réglage de l'appli AVIX Drink System trouvé sur ce PC."; Settings.ImportedFromApp = true; return false; }
                var raw = JObject.Parse(File.ReadAllText(p));
                var done = DrinkAppImport.Apply(raw, Settings);
                Settings.ImportedFromApp = true;
                ImportReport = done.Count > 0 ? "Repris de l'appli AVIX Drink System : " + string.Join(", ", done) + "." : "Réglages de l'appli lus : rien à reprendre.";
                SuiteLog.Info("Drink : " + ImportReport);
                Save();
                return done.Count > 0;
            }
            catch (Exception ex) { ImportReport = "Réglages de l'appli illisibles (" + ex.Message + ")."; Settings.ImportedFromApp = true; return false; }
        }

        void LoadFirmware()
        {
            try
            {
                using (var st = typeof(AvixDrink).Assembly.GetManifestResourceStream(FirmwareResource))
                using (var r = new StreamReader(st)) Firmware = FirmwareImage.Parse(r.ReadToEnd());
            }
            catch (Exception ex) { Firmware = null; SuiteLog.Error("Drink : firmware embarqué illisible (" + ex.Message + ")"); }
        }

        /// <summary>La box connectee a un firmware plus ancien que celui du plugin.</summary>
        public bool FirmwareOutdated
        {
            get
            {
                if (Firmware == null || Firmware.Version == null || !Link.IsConnected) return false;
                var v = Link.Version;
                return v != null ? v < Firmware.Version : Link.Firmware == "v1";
            }
        }

        /// <summary>Envoie le firmware embarque sur ce port (pompe arretee d'abord). La suite arrive dans FlashMessage.</summary>
        public void StartFlash(string port)
        {
            if (Firmware == null || Link.Flashing || string.IsNullOrEmpty(port)) return;
            Do(c => c.PumpOff(Now, "mise à jour"));
            FlashMessage = ""; FlashFailed = false;
            AddLog("Firmware " + FirmwareImage.Text(Firmware.Version) + " : envoi sur " + port);
            Link.Flash(port, Firmware);
        }

        /// <summary>L'appli Windows tourne encore ? (elle garde le port de la box)</summary>
        public static bool AppRunning
        {
            get
            {
                try
                {
                    foreach (var n in new[] { "AVIX Drink System", "AVIX_Drink_System", "AvixDrink", "avix_drink" })
                        if (Process.GetProcessesByName(n).Length > 0) return true;
                }
                catch (Exception) { }
                return false;
            }
        }

        internal void Do(Action<DrinkController> a)
        {
            lock (_lock) { a(Ctl); Flush(); }
        }

        void Flush()
        {
            foreach (var m in Ctl.Events) AddLog(m);
            Ctl.Events.Clear();
        }

        void AddLog(string m)
        {
            lock (_log)
            {
                _log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + m);
                if (_log.Count > 60) _log.RemoveAt(0);
            }
        }

        public string[] LogLines { get { lock (_log) return _log.ToArray(); } }

        public void StartLearn() { lock (_lock) Input.StartLearn(Now); }
        public void CancelLearn() { lock (_lock) Input.CancelLearn(); }
        public bool Learning { get { return Input != null && Input.Learning; } }
        public bool TriggerDown { get { return Input != null && Input.LastDown; } }
        public bool TriggerMissing { get { return Input != null && Input.DeviceMissing; } }

        public void Reconnect() { if (Link != null) Link.Retarget(); }

        // ---------------------------------------------------------------- boucle : declencheur 100 fois/s, minuteries
        void Loop()
        {
            bool wasMissing = false;
            while (_run)
            {
                try
                {
                    lock (_lock)
                    {
                        double now = Now;
                        bool learning = Input.Learning;
                        bool down = Input.Poll(Settings.Binding, now);
                        if (!learning && !Input.Learning)
                        {
                            if (Input.DeviceMissing && !wasMissing) Ctl.OnInputLost(now);
                            else if (!Input.DeviceMissing) Ctl.OnInput(down, now);
                        }
                        else if (learning && !Input.Learning && down) Ctl.MarkHeld();   // bouton appris encore enfonce : marque comme tenu, sans boire
                        wasMissing = Input.DeviceMissing;
                        if (Ctl.Tick(now) && Settings.ReminderSound) { try { System.Media.SystemSounds.Asterisk.Play(); } catch (Exception) { } }
                        Ctl.RollDay(now);
                        Flush();
                    }
                    if (_saveAt > 0 && Now >= _saveAt) { _saveAt = 0; Save(); }
                }
                catch (Exception ex) { SuiteLog.Error("Drink : " + ex.Message); Thread.Sleep(200); }
                Thread.Sleep(10);
            }
        }

        double _saveAt;
        void SaveSoon() { if (_saveAt <= 0) _saveAt = Now + 2; }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data) { }

        public void Save()
        {
            try { lock (_lock) { Settings.Sanitize(); this.SaveCommonSettings(SettingsKey, Settings); } }
            catch (Exception ex) { SuiteLog.Error("Drink réglages : " + ex.Message); }
        }

        public override void End(PluginManager pluginManager)
        {
            _run = false;
            try { if (_thread != null) _thread.Join(1000); } catch (Exception) { }
            lock (_lock) { if (Ctl.Pump != PumpState.Off) Ctl.EmergencyStop(Now); }
            if (Link != null) Link.Stop();           // envoie '0' et ferme le port
            if (Input != null) Input.Dispose();
            Save();
        }
    }
}
