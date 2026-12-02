// Module "AVIX Wind" v2 : reproduit SimHub ShakeIt Wind (vent au repos, vent base sur la vitesse, courbure, vent force, correction).
//  Mode Serie : pilote l'Arduino AVIX Wind v2 (firmware/AVIX_Wind) : G = D9, D = D10, C = D3 (PWM 25 kHz).
//  Mode "Firmware SimHub standard" : aucun port ouvert, seules les proprietes Gauche / Centre / Droite sont publiees.
// Proprietes (prefixe AviX.Wind.) : Gauche, Centre, Droite (%), Consigne, Connecte, Port, Mode, Raison, Active,
//   Force, VitesseMaxMesuree, VitesseMaxUtilisee.
// Actions : ToggleWind, ToggleForce (= BoostMaintenu, BoostOn, BoostOff : vent force).
using System;
using System.Diagnostics;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;
using Avix.Wind.Core;

namespace Avix.Wind
{
    public class AvixWind : AvixModuleBase
    {
        const string SettingsKey = "Settings";
        public WindSettings Settings;
        public WindEngine Engine;
        internal WindLink Link;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        long _lastFrameMs = -100000;
        long _lastSaveMs;
        int _errCount;

        public override string Id { get { return "Wind"; } }
        public override string Title { get { return "Wind"; } }
        public override string Description { get { return "Ventilation comme SimHub ShakeIt Wind : vent base sur la vitesse, courbure, vent force. Pilote l'Arduino AVIX Wind."; } }
        public override Type LegacyType { get { return null; } }
        public override string LegacyAssemblyName { get { return null; } }

        public double Now { get { return _clock.Elapsed.TotalSeconds; } }
        public string LinkStatus { get { return Settings.Mode == WindOutputMode.SimHubStandard ? "Mode firmware SimHub standard : aucun port ouvert." : (Link != null ? Link.Status : ""); } }
        public string Firmware { get { return Link != null ? Link.Firmware : ""; } }
        public bool IsConnected { get { return Settings.Mode == WindOutputMode.Serial && Link != null && Link.Connected; } }

        public override System.Windows.Controls.Control CreateSettingsView() { return new WindSettingsView(this); }

        public override void Init(PluginManager pluginManager)
        {
            // Reglages v1 : memes cle et fichier ; WindSettings.Sanitize() migre (valeurs de vent par defaut v2, Enabled / Mode / Port conserves).
            Settings = this.ReadCommonSettings<WindSettings>(SettingsKey, () => new WindSettings());
            if (Settings == null) Settings = new WindSettings();
            Settings.Sanitize();
            Engine = new WindEngine(Settings);
            Link = new WindLink(() => Settings, () => { var o = Engine.Output; return new[] { o.Left, o.Center, o.Right }; },
                () => (_clock.ElapsedMilliseconds - System.Threading.Interlocked.Read(ref _lastFrameMs)) / 1000.0);

            this.AttachDelegate("Gauche", () => Math.Round(Engine.Output.Left, 1));
            this.AttachDelegate("Centre", () => Math.Round(Engine.Output.Center, 1));
            this.AttachDelegate("Droite", () => Math.Round(Engine.Output.Right, 1));
            this.AttachDelegate("Consigne", () => Math.Round(Engine.Output.Target, 1));
            this.AttachDelegate("Connecte", () => IsConnected);
            this.AttachDelegate("Port", () => Link.PortName);
            this.AttachDelegate("Mode", () => Settings.Mode == WindOutputMode.Serial ? "Serie" : "SimHub");
            this.AttachDelegate("Raison", () => Engine.Output.Reason);
            this.AttachDelegate("Active", () => Settings.Enabled && Engine.Output.Reason == "");
            this.AttachDelegate("Force", () => Settings.ForcedEnabled);
            this.AttachDelegate("VitesseMaxMesuree", () => Math.Round(Engine.Output.MeasuredMax, 1));
            this.AttachDelegate("VitesseMaxUtilisee", () => Math.Round(Engine.Output.UsedMax, 1));

            this.AddAction("ToggleWind", (a, b) => { Settings.Enabled = !Settings.Enabled; Save(); });
            Action<PluginManager, string> toggleForce = (a, b) => { Settings.ForcedEnabled = !Settings.ForcedEnabled; Save(); };
            this.AddAction("ToggleForce", toggleForce);
            this.AddAction("BoostMaintenu", toggleForce);     // nom de la v1 : meme effet (vent force)
            this.AddAction("BoostOn", (a, b) => { Settings.ForcedEnabled = true; Save(); });
            this.AddAction("BoostOff", (a, b) => { Settings.ForcedEnabled = false; Save(); });

            _lastSaveMs = _clock.ElapsedMilliseconds;
            ApplyMode();
        }

        /// <summary>Demarre ou arrete la liaison serie selon le mode.</summary>
        public void ApplyMode()
        {
            if (Settings.Mode == WindOutputMode.Serial) Link.Start(); else Link.Stop();
        }

        public void Reconnect() { if (Link != null) Link.Reconnect(); }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                Engine.Update(WindAdapter.Read(data, Now));
                System.Threading.Interlocked.Exchange(ref _lastFrameMs, _clock.ElapsedMilliseconds);
                // la vitesse max mesuree est enregistree au plus toutes les 30 s
                if (Engine.MeasuredDirty && _clock.ElapsedMilliseconds - _lastSaveMs > 30000) { Engine.MeasuredDirty = false; _lastSaveMs = _clock.ElapsedMilliseconds; Save(); }
            }
            catch (Exception ex) { if (_errCount++ < 5) SimHub.Logging.Current.Error("AVIX Wind DataUpdate : " + ex); }
        }

        public void Save() { try { this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SimHub.Logging.Current.Error("AVIX Wind reglages : " + ex.Message); } }

        public override void End(PluginManager pluginManager)
        {
            if (Link != null) Link.Stop();    // envoie 0 puis ferme le port
            Save();
        }
    }
}
