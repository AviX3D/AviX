// Module "LightBox" : afficheur LED 16 x 8 (deux matrices WS2812B 8x8) - rapport + shift lights, drapeaux, spotter, pit limiter, zone rouge.
//  Mode "Appareil SimHub" (LightBox deja vendues, firmware SimHub d'origine) : AviX n'ouvre aucun port, la LightBox reste pilotee
//    par son profil LED SimHub ; AviX publie seulement les proprietes ci-dessous (utilisables dans ce profil).
//  Mode "Firmware AviX" : AviX dessine l'image et l'envoie a la carte (firmware/AVIX_LightBox) ; l'appareil SimHub doit etre desactive.
// Proprietes (prefixe AviX.LightBox.) : Scene, Rapport, ShiftLeds (0-8), Drapeau, CouleurDrapeau, SpotterGauche, SpotterDroite,
//   PitLimiter, ZoneRouge, Connecte, Port, Mode.
// Actions : ToggleLightBox, Test (mire de test 5 s), Perso1..Perso8 (boutons des scenes perso du studio).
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
        // studio : boutons perso (actions Perso1..8), proprietes lues pour les regles / textes, apercu d'une creation
        readonly bool[] _slotOn = new bool[LbIds.Buttons + 1];
        readonly double[] _slotUntil = new double[LbIds.Buttons + 1], _slotSince = new double[LbIds.Buttons + 1];
        System.Collections.Generic.Dictionary<string, object> _props = new System.Collections.Generic.Dictionary<string, object>();
        System.Collections.Generic.List<string> _needed = new System.Collections.Generic.List<string>();
        double _neededAt = -10;
        LbCreation _preview; double _previewUntil = -1, _previewStart;
        volatile LightBoxFrame _lastFrame;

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
            for (int i = 1; i <= LbIds.Buttons; i++) { int k = i; this.AddAction("Perso" + k, (a, b) => PressButton(k)); }
            ApplyMode();
        }

        public void ApplyMode()
        {
            if (Settings.Mode == LightBoxMode.AviXFirmware) Link.Start(); else Link.Stop();
        }

        public void Reconnect() { if (Link != null) Link.Reconnect(); }

        public void StartTest() { _testUntil = Now + 5; }

        /// <summary>Bouton perso n (action AviX.LightBox.Perso n) : allume les scenes perso liees a ce bouton.</summary>
        public void PressButton(int n)
        {
            if (n < 1 || n > LbIds.Buttons) return;
            double now = Now, dur = -1;
            foreach (var r in Settings.Rules) if (r.Enabled && r.Trigger == LbTrigger.Button && r.Button == n) dur = Math.Max(dur, r.Duration);
            if (dur < 0) return;
            if (dur == 0) { _slotOn[n] = !_slotOn[n]; _slotUntil[n] = 0; }
            else { _slotOn[n] = false; _slotUntil[n] = now + dur; }
            _slotSince[n] = now;
        }

        public bool ButtonActive(int n) { return n >= 1 && n <= LbIds.Buttons && (_slotOn[n] || Now < _slotUntil[n]); }

        /// <summary>Montre une creation sur la LightBox (et l'apercu) pendant quelques secondes.</summary>
        public void PreviewCreation(LbCreation c, double seconds) { _preview = c == null ? null : c.Clone(); _previewStart = Now; _previewUntil = c == null ? -1 : Now + seconds; }
        public bool PreviewRunning { get { return _preview != null && Now < _previewUntil; } }

        LightBoxFrame Compute()
        {
            if (TestRunning) return LightBoxRenderer.TestPattern(Settings, Now);
            var inp = _input;
            // donnees perimees (SimHub ne tourne plus ou jeu ferme) : rien d'affiche
            if (_clock.ElapsedMilliseconds - System.Threading.Interlocked.Read(ref _lastDataMs) > 1000) inp = new LightBoxInput();
            inp.Time = Now;
            inp.Props = _props;
            inp.Clock = DateTime.Now;
            var slots = new bool[LbIds.Buttons + 1];
            for (int i = 1; i <= LbIds.Buttons; i++) slots[i] = ButtonActive(i);
            inp.Slots = slots; inp.SlotSince = (double[])_slotSince.Clone();
            // le studio peut modifier les reglages pendant le calcul (autre fil) : en cas d'accroc, on garde l'image precedente
            try
            {
                var f = PreviewRunning ? LightBoxRenderer.RenderCreation(_preview, inp, Settings, _previewStart) : LightBoxRenderer.Render(inp, Settings);
                _lastFrame = f;
                return f;
            }
            catch (Exception) { return _lastFrame ?? new LightBoxFrame(Settings.Width, LightBoxSettings.Height); }
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                _input = LightBoxAdapter.Read(data, Now);
                ReadProps(pluginManager);
                System.Threading.Interlocked.Exchange(ref _lastDataMs, _clock.ElapsedMilliseconds);
            }
            catch (Exception ex) { if (_errCount++ < 5) SimHub.Logging.Current.Error("AVIX LightBox DataUpdate : " + ex); }
        }

        /// <summary>Lit les proprietes SimHub dont les regles et les textes du studio ont besoin (liste recalculee chaque seconde).</summary>
        void ReadProps(PluginManager pm)
        {
            if (pm == null) return;
            if (Now - _neededAt > 1) { _needed = LbProps.Needed(Settings); _neededAt = Now; }
            if (_needed.Count == 0) { if (_props.Count > 0) _props = new System.Collections.Generic.Dictionary<string, object>(); return; }
            var d = new System.Collections.Generic.Dictionary<string, object>();
            foreach (var n in _needed) { try { d[n] = pm.GetPropertyValue(n); } catch (Exception) { d[n] = null; } }
            _props = d;
        }

        /// <summary>Valeur actuelle d'une propriete SimHub (pour l'editeur de regles).</summary>
        public object PropertyNow(string name)
        {
            try { return PluginManager == null ? null : PluginManager.GetPropertyValue(LbProps.Resolve(name)); } catch (Exception) { return null; }
        }

        public void Save() { try { Settings.Sanitize(); this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SimHub.Logging.Current.Error("AVIX LightBox reglages : " + ex.Message); } }

        public override void End(PluginManager pluginManager)
        {
            if (Link != null) Link.Stop();
            Save();
        }
    }
}
