// Module "LightBox" : afficheur LED 16 x 8 (deux matrices WS2812B 8x8) - rapport + shift lights, drapeaux, spotter, pit limiter, zone rouge.
//  Mode "Appareil SimHub" (LightBox deja vendues, firmware SimHub d'origine) : AviX n'ouvre aucun port, la LightBox reste pilotee
//    par son profil LED SimHub ; AviX publie seulement les proprietes ci-dessous (utilisables dans ce profil).
//  Mode "Firmware AviX" : AviX dessine l'image et l'envoie a la carte (firmware/AVIX_LightBox) ; l'appareil SimHub doit etre desactive.
// Proprietes (prefixe AviX.LightBox.) : Scene, Rapport, ShiftLeds (0-8), Drapeau, CouleurDrapeau, SpotterGauche, SpotterDroite,
//   PitLimiter, ZoneRouge, Connecte, Port, Mode.
// Actions : ToggleLightBox, Test (mire de test 5 s).
using System;
using System.Diagnostics;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;
using Avix.LightBox.Core;

namespace Avix.LightBox
{
    public class AvixLightBox : AvixModuleBase
    {
        const string SettingsKey = "Settings";
        public LightBoxSettings Settings;
        internal LightBoxLink Link;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        LightBoxInput _input = new LightBoxInput();
        long _lastDataMs = -100000;
        double _testUntil = -1;
        int _errCount;

        public override string Id { get { return "LightBox"; } }
        public override string Title { get { return "LightBox"; } }
        public override string Description { get { return "Afficheur LED : rapport et shift lights, drapeaux, spotter, pit limiter, zone rouge."; } }
        public override Type LegacyType { get { return null; } }
        public override string LegacyAssemblyName { get { return null; } }

        public double Now { get { return _clock.Elapsed.TotalSeconds; } }
        public bool TestRunning { get { return Now < _testUntil; } }
        public bool IsConnected { get { return Settings.Mode == LightBoxMode.AviXFirmware && Link != null && Link.Connected; } }
        public string LinkStatus
        {
            get
            {
                if (Settings.Mode == LightBoxMode.SimHubDevice) return "Mode Appareil SimHub : la LightBox garde son firmware et son profil LED SimHub, AviX n'ouvre aucun port.";
                return Link != null ? Link.Status : "";
            }
        }

        /// <summary>Derniere image calculee (copie sure pour l'apercu).</summary>
        public LightBoxFrame CurrentFrame { get { return Compute(); } }

        public override System.Windows.Controls.Control CreateSettingsView() { return new LightBoxSettingsView(this); }

        public override void Init(PluginManager pluginManager)
        {
            Settings = this.ReadCommonSettings<LightBoxSettings>(SettingsKey, () => new LightBoxSettings()) ?? new LightBoxSettings();
            Settings.Sanitize();
            Link = new LightBoxLink(() => Settings, () => LightBoxLayout.ToWire(Compute(), Settings));

            this.AttachDelegate("Scene", () => CurrentFrame.Scene.ToString());
            this.AttachDelegate("Rapport", () => LightBoxRenderer.GearChar(_input.Gear).ToString());
            this.AttachDelegate("ShiftLeds", () => LightBoxRenderer.ShiftLevel(_input.RpmPct, Settings));
            this.AttachDelegate("Drapeau", () => LightBoxRenderer.CurrentFlag(_input));
            this.AttachDelegate("CouleurDrapeau", () => { var f = LightBoxRenderer.CurrentFlag(_input); return f == "" ? "#000000" : LightBoxRenderer.FlagColor(f, Settings).Hex; });
            this.AttachDelegate("SpotterGauche", () => _input.SpotterLeft);
            this.AttachDelegate("SpotterDroite", () => _input.SpotterRight);
            this.AttachDelegate("PitLimiter", () => _input.PitLimiter);
            this.AttachDelegate("ZoneRouge", () => _input.GameRunning && _input.RpmPct >= Settings.RedlinePct);
            this.AttachDelegate("Connecte", () => IsConnected);
            this.AttachDelegate("Port", () => Link.PortName);
            this.AttachDelegate("Mode", () => Settings.Mode == LightBoxMode.AviXFirmware ? "AviX" : "SimHub");

            this.AddAction("ToggleLightBox", (a, b) => { Settings.Enabled = !Settings.Enabled; Save(); });
            this.AddAction("Test", (a, b) => StartTest());
            ApplyMode();
        }

        public void ApplyMode()
        {
            if (Settings.Mode == LightBoxMode.AviXFirmware) Link.Start(); else Link.Stop();
        }

        public void Reconnect() { if (Link != null) Link.Reconnect(); }

        public void StartTest() { _testUntil = Now + 5; }

        LightBoxFrame Compute()
        {
            if (TestRunning) return LightBoxRenderer.TestPattern(Settings, Now);
            var inp = _input;
            // donnees perimees (SimHub ne tourne plus ou jeu ferme) : rien d'affiche
            if (_clock.ElapsedMilliseconds - System.Threading.Interlocked.Read(ref _lastDataMs) > 1000) inp = new LightBoxInput();
            inp.Time = Now;
            return LightBoxRenderer.Render(inp, Settings);
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                _input = LightBoxAdapter.Read(data, Now);
                System.Threading.Interlocked.Exchange(ref _lastDataMs, _clock.ElapsedMilliseconds);
            }
            catch (Exception ex) { if (_errCount++ < 5) SimHub.Logging.Current.Error("AVIX LightBox DataUpdate : " + ex); }
        }

        public void Save() { try { Settings.Sanitize(); this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SimHub.Logging.Current.Error("AVIX LightBox reglages : " + ex.Message); } }

        public override void End(PluginManager pluginManager)
        {
            if (Link != null) Link.Stop();
            Save();
        }
    }
}
